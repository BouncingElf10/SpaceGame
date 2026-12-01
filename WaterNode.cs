using Godot;

// sea and lake surface, drawn wherever the water level is above the terrain
public class WaterNode : QuadNode
{
	// wave textures repeat every this many meters, tiles pass their offset into that period to the shader
	private const double WavePeriod = 64;

	private static readonly ShaderMaterial WaterMaterial = new()
	{
		Shader = GD.Load<Shader>("res://Shaders/water.gdshader"),
		RenderPriority = 0
	};

	static WaterNode()
	{
		var waves = new NoiseTexture2D
		{
			Width = 256,
			Height = 256,
			Seamless = true,
			AsNormalMap = true,
			BumpStrength = 4,
			Noise = new FastNoiseLite { Frequency = 0.02f, FractalOctaves = 3 }
		};
		WaterMaterial.SetShaderParameter("waves", waves);
		WaterMaterial.SetShaderParameter("wave_period", (float) WavePeriod);
	}

	public WaterNode(PlanetGenerator gen, int face, int level, int x, int y) : base(gen, face, level, x, y) {}

	protected override QuadNode CreateChild(int x, int y) => new WaterNode(Gen, Face, Level + 1, x, y);

	protected override double Elevation(in TerrainSample sample) => sample.WaterLevel;

	protected override Color GetColor(in TerrainSample sample, double slope) => Colors.White;

	protected override Material Material => WaterMaterial;

	protected override bool HasSurface(TerrainSample[] samples)
	{
		foreach (var sample in samples)
		{
			if (sample.WaterLevel > sample.Height) return true;
		}

		return false;
	}

	protected override void OnMeshCreated(MeshInstance3D mesh)
	{
		var offset = new Vector3(Mod(Center.X), Mod(Center.Y), Mod(Center.Z));
		mesh.SetInstanceShaderParameter("tile_offset", offset);
	}

	private static double Mod(double value) => value - Mathf.Floor(value / WavePeriod) * WavePeriod;
}
