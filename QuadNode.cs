using Godot;
using Godot.Collections;
using System.Linq;

// one tile of a cube-sphere quadtree; subclasses decide what surface it shows
public abstract class QuadNode
{
	private const float SplitRange = 3f;
	private const float MergeRange = 3.6f;
	private const float SkirtDepth = 0.1f;

	private static readonly int[][] Faces =
	{
		new[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 },
		new[] { -1, 0, 0, 0, 0, 1, 0, 1, 0 },
		new[] { 0, 1, 0, 0, 0, 1, 1, 0, 0 },
		new[] { 0, -1, 0, 1, 0, 0, 0, 0, 1 },
		new[] { 0, 0, 1, 1, 0, 0, 0, 1, 0 },
		new[] { 0, 0, -1, 0, 1, 0, 1, 0, 0 }
	};

	protected readonly PlanetGenerator Gen;
	protected readonly int Face, Level, X, Y;
	protected readonly double Size;
	protected readonly float Span;
	public readonly Vector3 Center;

	private QuadNode[] _kids;
	private MeshInstance3D _mesh;
	private bool _uploaded;
	protected volatile bool Dead;
	protected long Task;
	private double _radius;

	protected Vector3[] Verts;
	protected int[] Indices;
	protected int GridIndexCount;
	private Vector3[] _normals;
	private Color[] _colors;

	protected QuadNode(PlanetGenerator gen, int face, int level, int x, int y)
	{
		Gen = gen;
		Face = face;
		Level = level;
		X = x;
		Y = y;
		Size = 2.0 / (1 << level);
		Span = (float) (Size * PlanetGenerator.Radius);
		Center = Surface(-1 + (x + 0.5) * Size, -1 + (y + 0.5) * Size, out _);

		Task = WorkerThreadPool.AddTask(Callable.From(Build));
	}

	public bool HasMesh => _uploaded;

	protected abstract QuadNode CreateChild(int x, int y);

	// distance of the surface above the planet radius
	protected abstract double Elevation(in TerrainSample sample);

	protected abstract Color GetColor(in TerrainSample sample, double slope);

	protected abstract Material Material { get; }

	// skirts hide cracks between LOD levels, but show through see-through surfaces
	protected virtual bool HasSkirts => true;

	// keeps Verts and Indices after upload, for colliders
	protected virtual bool KeepsGeometry => false;

	// false leaves the tile without a mesh, it still takes part in the LOD
	protected virtual bool HasSurface(TerrainSample[] samples) => true;

	// worker thread, after the mesh data is ready
	protected virtual void OnBuilt() {}

	// main thread, extra vertex data for the mesh
	protected virtual void AddArrays(Array arrays, int vertexCount) {}

	// main thread, after the mesh is added
	protected virtual void OnUploaded() {}

	protected virtual void OnUpdate(Vector3 player, bool draw) {}

	protected virtual void OnFree() {}

	private Vector3 Surface(double u, double v, out TerrainSample sample)
	{
		var b = Faces[Face];
		var dir = new Vector3(
			b[0] + b[3] * u + b[6] * v,
			b[1] + b[4] * u + b[7] * v,
			b[2] + b[5] * u + b[8] * v).Normalized();

		sample = TerrainGenerator.Sample(dir);
		return dir * (PlanetGenerator.Radius + Elevation(sample));
	}

	// s and t go from 0 to 1 across the tile, the result is relative to Center
	public Vector3 SamplePoint(double s, double t, out TerrainSample sample)
	{
		return Surface(-1 + (X + s) * Size, -1 + (Y + t) * Size, out sample) - Center;
	}

	private void Build()
	{
		int n = PlanetGenerator.GridQuads, w = n + 1, m = n + 3;
		double step = Size / n, u0 = -1 + X * Size, v0 = -1 + Y * Size;

		var grid = new Vector3[m * m];
		var samples = new TerrainSample[m * m];
		for (int j = 0; j < m; j++)
		{
			for (int i = 0; i < m; i++)
			{
				grid[j * m + i] = Surface(u0 + (i - 1) * step, v0 + (j - 1) * step, out samples[j * m + i]) - Center;
			}
		}

		if (HasSurface(samples))
		{
			BuildMesh(grid, samples);
		}

		OnBuilt();
		Gen.Built.Enqueue(this);
	}

	private void BuildMesh(Vector3[] grid, TerrainSample[] samples)
	{
		int n = PlanetGenerator.GridQuads, w = n + 1, m = n + 3;
		var verts = new Vector3[w * w + 4 * w];
		var normals = new Vector3[verts.Length];
		var colors = new Color[verts.Length];
		var indices = new int[n * n * 6 + 4 * n * 6];

		double radius = 0;
		for (int j = 0; j < w; j++)
		{
			for (int i = 0; i < w; i++)
			{
				int g = (j + 1) * m + i + 1;
				var normal = (grid[g + 1] - grid[g - 1]).Cross(grid[g + m] - grid[g - m]).Normalized();
				verts[j * w + i] = grid[g];
				normals[j * w + i] = normal;
				colors[j * w + i] = GetColor(samples[g], 1 - normal.Dot((grid[g] + Center).Normalized()));
				radius = Mathf.Max(radius, grid[g].Length());
			}
		}

		int t = 0;
		for (int j = 0; j < n; j++)
		{
			for (int i = 0; i < n; i++)
			{
				int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
				indices[t++] = a;
				indices[t++] = c;
				indices[t++] = b;
				indices[t++] = b;
				indices[t++] = c;
				indices[t++] = d;
			}
		}
		GridIndexCount = t;

		float drop = Span * SkirtDepth;
		int s = w * w, prev = 0;
		for (int e = 0; e < 4; e++)
		{
			for (int k = 0; k < w; k++)
			{
				int src = e switch { 0 => k, 1 => k * w + n, 2 => n * w + n - k, _ => (n - k) * w };
				verts[s] = verts[src] - (verts[src] + Center).Normalized() * drop;
				normals[s] = normals[src];
				colors[s] = colors[src];

				if (k > 0)
				{
					indices[t++] = prev;
					indices[t++] = src;
					indices[t++] = s;
					indices[t++] = prev;
					indices[t++] = s;
					indices[t++] = s - 1;
				}

				prev = src;
				s++;
			}
		}

		if (!HasSkirts)
			indices = indices[..GridIndexCount];

		Verts = verts;
		_normals = normals;
		_colors = colors;
		Indices = indices;
		_radius = radius;
	}

	public void Upload()
	{
		WorkerThreadPool.WaitForTaskCompletion(Task);
		if (Dead) return;

		if (Verts != null)
		{
			var arrays = new Array();
			arrays.Resize((int) Mesh.ArrayType.Max);
			arrays[(int) Mesh.ArrayType.Vertex] = Verts;
			arrays[(int) Mesh.ArrayType.Normal] = _normals;
			arrays[(int) Mesh.ArrayType.Color] = _colors;
			arrays[(int) Mesh.ArrayType.Index] = Indices;
			AddArrays(arrays, Verts.Length);

			var mesh = new ArrayMesh();
			mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
			_mesh = new MeshInstance3D { Mesh = mesh, MaterialOverride = Material, Position = Center, Visible = false };
			Gen.AddChild(_mesh);
		}

		_normals = null;
		_colors = null;
		if (!KeepsGeometry)
		{
			Verts = null;
			Indices = null;
		}

		_uploaded = true;
		OnUploaded();
	}

	public void Update(Vector3 cam, Vector3 player, bool draw)
	{
		if (!_uploaded) return;

		double dist = Distance(cam);
		if (_kids == null && Level < PlanetGenerator.MaxDepth && dist < Span * SplitRange)
			Split();
		else if (_kids != null && dist > Span * MergeRange)
			Merge();

		bool covered = _kids != null && _kids.All(k => k.HasMesh);
		if (_mesh != null)
			_mesh.Visible = draw && !covered;

		if (_kids != null)
		{
			foreach (var kid in _kids)
				kid.Update(cam, player, draw && covered);
		}

		OnUpdate(player, draw);
	}

	protected double Distance(Vector3 point) => Mathf.Max(0, point.DistanceTo(Center) - _radius);

	private void Split()
	{
		_kids = new QuadNode[4];
		for (int i = 0; i < 4; i++)
			_kids[i] = CreateChild(X * 2 + (i & 1), Y * 2 + (i >> 1));
	}

	private void Merge()
	{
		foreach (var kid in _kids)
			kid.Free();

		_kids = null;
	}

	private void Free()
	{
		Dead = true;
		_mesh?.QueueFree();
		OnFree();

		if (_kids == null) return;
		foreach (var kid in _kids)
			kid.Free();
	}
}
