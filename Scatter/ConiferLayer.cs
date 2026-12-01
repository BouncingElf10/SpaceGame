using Godot;
using System;

public class ConiferLayer : ScatterLayer
{
	private static readonly Color Needles = new(0.12f, 0.28f, 0.16f);

	public override int Depth => 17;
	public override int Candidates => 300;

	public override Mesh Mesh { get; } = Combine(
		(new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.2f, Height = 3, RadialSegments = 6, Rings = 1 }, new Vector3(0, 0.5f, 0), new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.22f, 0.15f) }),
		(new CylinderMesh { TopRadius = 0, BottomRadius = 1.8f, Height = 4.5f, RadialSegments = 7, Rings = 1 }, new Vector3(0, 3.75f, 0), Tinted()),
		(new CylinderMesh { TopRadius = 0, BottomRadius = 1.2f, Height = 3.5f, RadialSegments = 7, Rings = 1 }, new Vector3(0, 6, 0), Tinted()));

	protected override double Density(in TerrainSample sample)
	{
		double density = sample.Biome switch
		{
			Biome.Taiga => 0.6,
			Biome.Forest => 0.2,
			Biome.Tundra => 0.02,
			_ => 0
		};
		return density * Clumping(sample, -0.35f, 0.1f);
	}

	protected override Vector3 GetScale(in TerrainSample sample, Random rng)
	{
		float size = Range(rng, 0.6f, 1.6f);
		return new Vector3(size * Range(rng, 0.8f, 1.1f), size, size * Range(rng, 0.8f, 1.1f));
	}

	protected override Color GetColor(in TerrainSample sample, Random rng) => Vary(Needles, rng, 0.2f);
}
