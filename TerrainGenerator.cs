using Godot;

public enum Biome
{
	Water, Beach, Desert, Savanna, Plains, Forest, Rainforest, Taiga, Tundra, Snow, Rock
}

public struct TerrainSample
{
	public double Height, WaterLevel, Temperature, Moisture, Tint;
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
	public const float MoundHeight = 1.5f;
	public const float BumpHeight = 0.25f;
	public const float GrainHeight = 0.04f;

	private const float BeachHeight = 4f;
	private const float LakeRimHeight = 6f;
	private const float SeaThreshold = 0.1f;
	private const float SnowTemperature = 0.15f;
	private const float RockHeight = 3500f;
	private const float LapseRate = 1f / MountainHeight;
	private const float BiomeJitterAmount = 0.05f;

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
	private static readonly FastNoiseLite Mounds = Make(12, Wavelength(25), FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite Bumps = Make(13, Wavelength(3), FastNoiseLite.FractalTypeEnum.Fbm, 3);
	private static readonly FastNoiseLite Grain = Make(14, Wavelength(0.5), FastNoiseLite.FractalTypeEnum.Fbm, 2);
	private static readonly FastNoiseLite TintNoise = Make(15, Wavelength(200), FastNoiseLite.FractalTypeEnum.Fbm, 5);
	private static readonly FastNoiseLite BiomeJitter = Make(16, Wavelength(30000), FastNoiseLite.FractalTypeEnum.Fbm, 7);

	private static FastNoiseLite Make(int seed, float frequency, FastNoiseLite.FractalTypeEnum fractal, int octaves)
	{
		return new FastNoiseLite { Seed = seed, Frequency = frequency, FractalType = fractal, FractalOctaves = octaves };
	}

	// frequency for features about this many meters wide
	private static float Wavelength(double meters) => (float) (PlanetGenerator.Radius / meters);

	public static TerrainSample Sample(Vector3 dir)
	{
		double climate = 1 - dir.Y * dir.Y + TemperatureNoise.GetNoise3Dv(dir) * 0.15f;
		double moisture = MoistureNoise.GetNoise3Dv(dir) * 0.5f + 0.5f;
		double height = GetHeight(dir, climate, moisture, out double waterLevel, out double shoreLevel);
		double temperature = climate - Mathf.Max(height, 0) * LapseRate;

		double jitter = BiomeJitter.GetNoise3Dv(dir) * BiomeJitterAmount;
		return new TerrainSample
		{
			Height = height,
			WaterLevel = waterLevel,
			Temperature = temperature,
			Moisture = moisture,
			Tint = TintNoise.GetNoise3Dv(dir),
			Biome = GetBiome(height, waterLevel, shoreLevel, temperature + jitter, moisture - jitter)
		};
	}

	private static double GetHeight(Vector3 dir, double temperature, double moisture, out double waterLevel, out double shoreLevel)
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

		// lakes sit at the regional height, before mountains and local terrain
		double baseLevel = height;

		double mountain = Mathf.SmoothStep(0.15f, 0.45f, MountainMask.GetNoise3Dv(dir)) * inland;
		double ridge = Ridges.GetNoise3Dv(dir) * 0.5f + 0.5f;
		height += mountain * ridge * ridge * MountainHeight;

		// local terrain: wet land is hillier, cold or rough land gets small ridged mountains, hot dry land gets dunes
		double rough = Mathf.SmoothStep(-0.2f, 0.4f, Roughness.GetNoise3Dv(dir));
		double cold = 1 - Mathf.SmoothStep(0.3f, 0.5f, temperature);
		double hot = Mathf.SmoothStep(0.55f, 0.7f, temperature);
		double dry = 1 - Mathf.SmoothStep(0.25f, 0.4f, moisture);
		double sand = dry * hot;

		double crag = Crags.GetNoise3Dv(dir) * 0.5f + 0.5f;
		double cragMask = Mathf.Clamp(rough * (0.4f + cold) + mountain, 0, 1);
		double dune = Dunes.GetNoise3Dv(dir) * 0.5f + 0.5f;

		// meter and centimeter scale ground, smoother on sand
		double ground = Mounds.GetNoise3Dv(dir) * MoundHeight
			+ Bumps.GetNoise3Dv(dir) * BumpHeight
			+ Grain.GetNoise3Dv(dir) * GrainHeight;

		double local = Hills.GetNoise3Dv(dir) * HillHeight * Mathf.Lerp(0.15f, 1f, moisture * 0.6f + rough * 0.4f)
			+ crag * crag * CragHeight * cragMask
			+ dune * DuneHeight * sand
			+ Detail.GetNoise3Dv(dir) * DetailHeight * (1 + rough * 2)
			+ ground * (0.5f + rough) * (1 - sand * 0.7f);

		// fades out offshore so coasts get islands but the open ocean stays smooth
		height += local * Mathf.SmoothStep(-0.02f, 0.05f, land);

		// a raised rim keeps the lake from spilling into nearby valleys, then the bed is carved below the water
		double lakeNoise = Lakes.GetNoise3Dv(dir);
		double lakeArea = Mathf.SmoothStep(0.15f, 0.3f, land) * (1 - mountain);
		double rim = Mathf.SmoothStep(0.25f, 0.33f, lakeNoise) * lakeArea;
		double lake = Mathf.SmoothStep(0.35f, 0.37f, lakeNoise) * lakeArea;
		height = Mathf.Lerp(height, Mathf.Max(height, baseLevel + LakeRimHeight), rim);
		height = Mathf.Lerp(height, baseLevel - LakeDepth, lake);

		// around lakes the water level follows just under the ground instead of dropping to sea level,
		// so coarse LOD water doesn't slope down through the lake edge
		shoreLevel = lake > 0 ? baseLevel : 0;
		if (rim > 0)
			waterLevel = lake > 0 && height < baseLevel ? baseLevel : Mathf.Min(height - 1, baseLevel);
		else
			waterLevel = 0;
		return height;
	}

	// shoreLevel is the lake or sea surface nearby, waterLevel can sit just under dry ground
	private static Biome GetBiome(double height, double waterLevel, double shoreLevel, double temperature, double moisture)
	{
		if (height < waterLevel) return Biome.Water;
		if (temperature < SnowTemperature) return Biome.Snow;
		if (height < shoreLevel + BeachHeight) return Biome.Beach;
		if (height > RockHeight) return Biome.Rock;

		if (temperature < 0.35f) return moisture < 0.4f ? Biome.Tundra : Biome.Taiga;
		if (temperature < 0.65f) return moisture < 0.35f ? Biome.Plains : Biome.Forest;
		if (moisture < 0.3f) return Biome.Desert;
		return moisture < 0.6f ? Biome.Savanna : Biome.Rainforest;
	}

	// slope is 0 on flat ground and 1 on a vertical wall
	public static Color GetColor(TerrainSample sample, double slope)
	{
		if (sample.Biome == Biome.Water)
		{
			float depth = (float) Mathf.Clamp((sample.WaterLevel - sample.Height) / 50, 0, 1);
			return new Color(0.6f, 0.55f, 0.4f).Lerp(new Color(0.25f, 0.24f, 0.2f), depth);
		}

		var color = sample.Biome switch
		{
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

		color *= 1 + (float) sample.Tint * 0.15f;
		color = color.Lerp(new Color(0.4f, 0.36f, 0.32f), Mathf.SmoothStep(0.25f, 0.45f, (float) slope));
		color.A = 1;
		return color;
	}
}
