using Godot;
using System.Collections.Generic;

public class TerrainNode : QuadNode
{
	private const float ColliderRange = 20f;
	private const int ColliderDepth = 20;

	private static readonly StandardMaterial3D TerrainMaterial = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex, AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true };

	private readonly List<ScatterPatch> _patches = new();
	private CollisionShape3D _collider;
	private Vector3[] _faces;
	private bool _colliding;

	public TerrainNode(PlanetGenerator gen, int face, int level, int x, int y) : base(gen, face, level, x, y) {}

	protected override QuadNode CreateChild(int x, int y) => new TerrainNode(Gen, Face, Level + 1, x, y);

	protected override double Elevation(in TerrainSample sample) => sample.Height;

	protected override Color GetColor(in TerrainSample sample, double slope) => TerrainGenerator.GetColor(sample, slope);

	protected override Material Material => TerrainMaterial;

	protected override bool KeepsGeometry => Level == ColliderDepth;

	protected override void OnBuilt()
	{
		for (int i = 0; i < Gen.Scatter.Length; i++)
		{
			var layer = Gen.Scatter[i];
			if (layer.Depth != Level) continue;

			var patch = new ScatterPatch(layer);
			patch.Build(this, unchecked((Face * 73856093 ^ X * 19349663 ^ Y * 83492791) + i * 668265263));
			_patches.Add(patch);
		}
	}

	protected override void OnUploaded()
	{
		foreach (var patch in _patches)
			patch.Upload(Gen, Center);
	}

	protected override void OnUpdate(Vector3 player, bool draw)
	{
		foreach (var patch in _patches)
			patch.Visible = draw;

		if (Level == ColliderDepth)
			UpdateCollider(Distance(player));
	}

	protected override void OnFree()
	{
		foreach (var patch in _patches)
			patch.Free();

		_collider?.QueueFree();
	}

	private void UpdateCollider(double dist)
	{
		if (dist < ColliderRange)
		{
			if (_collider == null && !_colliding && Verts != null)
			{
				_colliding = true;
				Task = WorkerThreadPool.AddTask(Callable.From(BuildShape));
			}
		}
		else if (_collider != null && dist > ColliderRange * 1.25)
		{
			_collider.QueueFree();
			_collider = null;
		}
	}

	private void BuildShape()
	{
		var faces = new Vector3[GridIndexCount];
		for (int i = 0; i < faces.Length; i++)
			faces[i] = Verts[Indices[i]];

		_faces = faces;
		Gen.BuiltShapes.Enqueue(this);
	}

	public void UploadShape()
	{
		WorkerThreadPool.WaitForTaskCompletion(Task);
		if (Dead) return;

		_collider = new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = _faces }, Position = Center };
		Gen.AddChild(_collider);
		_faces = null;
		_colliding = false;
	}
}
