using Godot;
using System;

public class GrassLayer : ScatterLayer
{
	private const int Blades = 9;
	private const float ClumpRadius = 0.25f;

	public override int Depth => 20;
	public override int Candidates => 160;
	public override bool CastsShadows => false;

	public override Mesh Mesh { get; } = MakeClump();

	private static ArrayMesh MakeClump()
	{
		var rng = new Random(1);
		var tool = new SurfaceTool();
		tool.Begin(Mesh.PrimitiveType.Triangles);
		tool.SetNormal(Vector3.Up);

		for (int i = 0; i < Blades; i++)
		{
			float angle = Range(rng, 0, (float) Mathf.Tau);
			var root = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Range(rng, 0, ClumpRadius);
			var side = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 0.025f;
			var lean = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Range(rng, 0.05f, 0.2f);
			float height = Range(rng, 0.3f, 0.6f);

			tool.SetUV(new Vector2(0, 0));
			tool.AddVertex(root - side);
			tool.SetUV(new Vector2(1, 0));
			tool.AddVertex(root + side);
			tool.SetUV(new Vector2(0.5f, 1));
			tool.AddVertex(root + lean + Vector3.Up * height);
		}

		var mesh = tool.Commit();
		mesh.SurfaceSetMaterial(0, new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/grass.gdshader") });
		return mesh;
	}

	protected override double Density(in TerrainSample sample)
	{
		double density = sample.Biome switch
		{
			Biome.Plains => 1,
			Biome.Savanna => 0.8,
			Biome.Tundra => 0.6,
			Biome.Forest => 0.55,
			Biome.Rainforest => 0.5,
			Biome.Taiga => 0.35,
			Biome.Beach => 0.03,
			_ => 0
		};
		return density * Clumping(sample, -0.5f, 0.1f);
	}

	protected override Vector3 GetScale(in TerrainSample sample, Random rng)
	{
		float size = Range(rng, 0.7f, 1.3f) * (sample.Biome == Biome.Tundra ? 0.4f : 1);
		return Vector3.One * size;
	}

	protected override Color GetColor(in TerrainSample sample, Random rng)
	{
		return Vary(TerrainGenerator.GetColor(sample, 0), rng, 0.12f);
	}
}
