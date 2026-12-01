using Godot;
using System;

public class BroadleafLayer : ScatterLayer
{
	private static readonly Material Leaves = Tinted();

	public override int Depth => 17;
	public override int Candidates => 300;

	public override Mesh Mesh { get; } = Combine(
		(new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.25f, Height = 4.5f, RadialSegments = 6, Rings = 1 }, new Vector3(0, 1.25f, 0), new StandardMaterial3D { AlbedoColor = new Color(0.33f, 0.25f, 0.17f) }),
		(new SphereMesh { Radius = 2.4f, Height = 3.6f, RadialSegments = 8, Rings = 4 }, new Vector3(0, 4.6f, 0), Leaves),
		(new SphereMesh { Radius = 1.6f, Height = 2.6f, RadialSegments = 7, Rings = 3 }, new Vector3(1, 5.6f, 0.5f), Leaves));

	protected override double Density(in TerrainSample sample)
	{
		double density = sample.Biome switch
		{
			Biome.Rainforest => 0.9,
			Biome.Forest => 0.4,
			Biome.Savanna => 0.04,
			Biome.Plains => 0.03,
			_ => 0
		};
		return density * Clumping(sample, -0.35f, 0.1f);
	}

	protected override Vector3 GetScale(in TerrainSample sample, Random rng)
	{
		float size = Range(rng, 0.7f, 1.4f) * (sample.Biome == Biome.Rainforest ? 1.4f : 1);
		return new Vector3(size, size * Range(rng, 0.85f, 1.2f), size);
	}

	protected override Color GetColor(in TerrainSample sample, Random rng)
	{
		var color = sample.Biome switch
		{
			Biome.Rainforest => new Color(0.08f, 0.36f, 0.1f),
			Biome.Savanna => new Color(0.38f, 0.42f, 0.16f),
			_ => new Color(0.2f, 0.44f, 0.14f)
		};
		return Vary(color, rng, 0.2f);
	}
}
