using Godot;

public enum Biome
{
	Water, Beach, Desert, Savanna, Plains, Forest, Rainforest, Taiga, Tundra, Snow, Rock
}

public struct TerrainSample
{
	public double Height, Temperature, Moisture;
	public Biome Biome;
}

public static class TerrainGenerator
{
	// heights are in meters above sea level
	public const float OceanDepth = 4000f;
	public const float LakeDepth = 100f;
	public const float PlainsHeight = 400f;
	public const float MountainHeight = 8000f;
	public const float CragHeight = 900f;
	public const float HillHeight = 250f;
	public const float DuneHeight = 25f;
	public const float DetailHeight = 6f;

	private const float BeachHeight = 4f;
	private const float SeaThreshold = 0.1f;
	private const float SnowTemperature = 0.15f;
	private const float RockHeight = 3500f;
	private const float LapseRate = 1f / MountainHeight;

	// noise is sampled on the unit sphere, so features are about Radius / frequency wide (1000 is ~6 km)
	private static readonly FastNoiseLite Continents = Make(1, 0.9f, FastNoiseLite.FractalTypeEnum.Fbm, 6);
	private static readonly FastNoiseLite MountainMask = Make(2, 2.5f, FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite Ridges = Make(3, 25f, FastNoiseLite.FractalTypeEnum.Ridged, 6);
	private static readonly FastNoiseLite Lakes = Make(5, 5f, FastNoiseLite.FractalTypeEnum.Fbm, 2);
	private static readonly FastNoiseLite TemperatureNoise = Make(6, 3f, FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite MoistureNoise = Make(7, 2.5f, FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite Roughness = Make(8, 6f, FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite Crags = Make(9, 400f, FastNoiseLite.FractalTypeEnum.Ridged, 5);
	private static readonly FastNoiseLite Hills = Make(4, 1500f, FastNoiseLite.FractalTypeEnum.Fbm, 5);
	private static readonly FastNoiseLite Dunes = Make(10, 25000f, FastNoiseLite.FractalTypeEnum.Ridged, 2);
	private static readonly FastNoiseLite Detail = Make(11, 20000f, FastNoiseLite.FractalTypeEnum.Fbm, 3);

	private static FastNoiseLite Make(int seed, float frequency, FastNoiseLite.FractalTypeEnum fractal, int octaves)
	{
		return new FastNoiseLite { Seed = seed, Frequency = frequency, FractalType = fractal, FractalOctaves = octaves };
	}

	public static TerrainSample Sample(Vector3 dir)
	{
		double climate = 1 - dir.Y * dir.Y + TemperatureNoise.GetNoise3Dv(dir) * 0.15f;
		double moisture = MoistureNoise.GetNoise3Dv(dir) * 0.5f + 0.5f;
		double height = GetHeight(dir, climate, moisture);
		double temperature = climate - Mathf.Max(height, 0) * LapseRate;

		return new TerrainSample
		{
			Height = height,
			Temperature = temperature,
			Moisture = moisture,
			Biome = GetBiome(height, temperature, moisture)
		};
	}

	private static double GetHeight(Vector3 dir, double temperature, double moisture)
	{
		double land = Continents.GetNoise3Dv(dir) - SeaThreshold;
		double inland = Mathf.SmoothStep(0f, 0.2f, land);
		double height;
		if (land < 0)
		{
			height = -OceanDepth * Mathf.SmoothStep(0f, 0.3f, -land);
		}
		else
		{
			// rises straight away at the coast so beaches stay narrow
			double t = Mathf.Min(land / 0.2f, 1);
			height = PlainsHeight * t * (2 - t);
		}

		double mountain = Mathf.SmoothStep(0.15f, 0.45f, MountainMask.GetNoise3Dv(dir)) * inland;
		double ridge = Ridges.GetNoise3Dv(dir) * 0.5f + 0.5f;
		height += mountain * ridge * ridge * MountainHeight;

		// local terrain: wet land is hillier, cold or rough land gets small ridged mountains, hot dry land gets dunes
		double rough = Mathf.SmoothStep(-0.2f, 0.4f, Roughness.GetNoise3Dv(dir));
		double cold = 1 - Mathf.SmoothStep(0.3f, 0.5f, temperature);
		double hot = Mathf.SmoothStep(0.55f, 0.7f, temperature);
		double dry = 1 - Mathf.SmoothStep(0.25f, 0.4f, moisture);

		double crag = Crags.GetNoise3Dv(dir) * 0.5f + 0.5f;
		double cragMask = Mathf.Clamp(rough * (0.4f + cold) + mountain, 0, 1);
		double dune = Dunes.GetNoise3Dv(dir) * 0.5f + 0.5f;

		double local = Hills.GetNoise3Dv(dir) * HillHeight * Mathf.Lerp(0.15f, 1f, moisture * 0.6f + rough * 0.4f)
			+ crag * crag * CragHeight * cragMask
			+ dune * DuneHeight * dry * hot
			+ Detail.GetNoise3Dv(dir) * DetailHeight * (1 + rough * 2);

		// fades out offshore so coasts get islands but the open ocean stays smooth
		height += local * Mathf.SmoothStep(-0.02f, 0.05f, land);

		double lake = Mathf.SmoothStep(0.35f, 0.45f, Lakes.GetNoise3Dv(dir)) * Mathf.SmoothStep(0.15f, 0.3f, land) * (1 - mountain);
		return Mathf.Lerp(height, -LakeDepth, lake);
	}

	private static Biome GetBiome(double height, double temperature, double moisture)
	{
		if (temperature < SnowTemperature) return Biome.Snow;
		if (height < 0) return Biome.Water;
		if (height < BeachHeight) return Biome.Beach;
		if (height > RockHeight) return Biome.Rock;

		if (temperature < 0.35f) return moisture < 0.4f ? Biome.Tundra : Biome.Taiga;
		if (temperature < 0.65f) return moisture < 0.35f ? Biome.Plains : Biome.Forest;
		if (moisture < 0.3f) return Biome.Desert;
		return moisture < 0.6f ? Biome.Savanna : Biome.Rainforest;
	}

	public static Color GetColor(TerrainSample sample)
	{
		return sample.Biome switch
		{
			Biome.Water => new Color(0.2f, 0.5f, 0.8f).Lerp(new Color(0.05f, 0.15f, 0.4f), (float) Mathf.Clamp(-sample.Height / OceanDepth, 0, 1)),
			Biome.Beach => new Color(0.85f, 0.8f, 0.55f),
			Biome.Desert => new Color(0.9f, 0.75f, 0.45f),
			Biome.Savanna => new Color(0.65f, 0.65f, 0.3f),
			Biome.Plains => new Color(0.4f, 0.7f, 0.25f),
			Biome.Forest => new Color(0.15f, 0.5f, 0.15f),
			Biome.Rainforest => new Color(0.05f, 0.4f, 0.15f),
			Biome.Taiga => new Color(0.2f, 0.4f, 0.3f),
			Biome.Tundra => new Color(0.6f, 0.65f, 0.55f),
			Biome.Snow => new Color(0.95f, 0.97f, 1f),
			_ => new Color(0.45f, 0.42f, 0.4f)
		};
	}
}
