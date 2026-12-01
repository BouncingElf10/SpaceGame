using Godot;
using System;

public class RockLayer : ScatterLayer
{
	public override int Depth => 17;
	public override int Candidates => 120;

	public override Mesh Mesh { get; } = Combine(
		(new SphereMesh { Radius = 0.7f, Height = 0.9f, RadialSegments = 7, Rings = 3 }, new Vector3(0, 0.15f, 0), Tinted()));

	protected override double Density(in TerrainSample sample)
	{
		return sample.Biome switch
		{
			Biome.Water or Biome.Beach => 0,
			Biome.Rock => 0.5,
			Biome.Tundra => 0.15,
			Biome.Desert => 0.06,
			_ => 0.03
		};
	}

	protected override Vector3 GetScale(in TerrainSample sample, Random rng)
	{
		float size = Range(rng, 0.3f, 2.5f);
		return new Vector3(size * Range(rng, 0.6f, 1.4f), size * Range(rng, 0.4f, 1), size * Range(rng, 0.6f, 1.4f));
	}

	protected override Color GetColor(in TerrainSample sample, Random rng)
	{
		var color = sample.Biome == Biome.Desert ? new Color(0.6f, 0.48f, 0.35f) : new Color(0.45f, 0.43f, 0.41f);
		return Vary(color, rng, 0.25f);
	}
}
