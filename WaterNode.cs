using Godot;
using Godot.Collections;
using System.Linq;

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

	protected override bool HasSkirts => false;

	protected override bool HasSurface(TerrainSample[] samples)
	{
		foreach (var sample in samples)
		{
			if (sample.WaterLevel > sample.Height) return true;
		}

		return false;
	}

	// the tile's offset into the wave period, the same on every vertex
	protected override void AddArrays(Array arrays, int vertexCount)
	{
		arrays[(int) Mesh.ArrayType.TexUV] = Enumerable.Repeat(new Vector2((float) Mod(Center.X), (float) Mod(Center.Y)), vertexCount).ToArray();
		arrays[(int) Mesh.ArrayType.TexUV2] = Enumerable.Repeat(new Vector2((float) Mod(Center.Z), 0), vertexCount).ToArray();
	}

	private static double Mod(double value) => value - Mathf.Floor(value / WavePeriod) * WavePeriod;
}
