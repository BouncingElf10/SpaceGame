using Godot;
using System;

// one kind of object scattered over the terrain tiles of a single quadtree level
public abstract class ScatterLayer
{
	// quadtree level the instances live on, which also sets how far from the camera they show
	public abstract int Depth { get; }

	// random points tried per tile
	public abstract int Candidates { get; }

	public abstract Mesh Mesh { get; }

	public virtual bool CastsShadows => true;

	// chance a candidate point gets an instance
	protected abstract double Density(in TerrainSample sample);

	protected abstract Vector3 GetScale(in TerrainSample sample, Random rng);

	protected abstract Color GetColor(in TerrainSample sample, Random rng);

	public bool TryPlace(in TerrainSample sample, Random rng, out Basis basis, out Color color)
	{
		basis = Basis.Identity;
		color = Colors.White;
		if (rng.NextDouble() >= Density(sample)) return false;

		basis = new Basis(Vector3.Up, rng.NextDouble() * Mathf.Tau) * Basis.FromScale(GetScale(sample, rng));
		color = GetColor(sample, rng);
		return true;
	}

	// thins the layer out into patches using the terrain tint noise
	protected static double Clumping(in TerrainSample sample, float from, float to)
	{
		return Mathf.SmoothStep(from, to, (float) sample.Tint);
	}

	protected static float Range(Random rng, float min, float max) => Mathf.Lerp(min, max, (float) rng.NextDouble());

	protected static Color Vary(Color color, Random rng, float amount)
	{
		color *= 1 + Range(rng, -amount, amount);
		color.A = 1;
		return color;
	}

	protected static ArrayMesh Combine(params (PrimitiveMesh Part, Vector3 Offset, Material Material)[] parts)
	{
		var mesh = new ArrayMesh();
		foreach (var (part, offset, material) in parts)
		{
			var tool = new SurfaceTool();
			tool.AppendFrom(part, 0, new Transform3D(Basis.Identity, offset));
			tool.Commit(mesh);
			mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
		}

		return mesh;
	}

	// takes the per-instance colour as albedo
	protected static StandardMaterial3D Tinted() => new() { AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true };
}
