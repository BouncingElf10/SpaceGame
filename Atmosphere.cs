using Godot;

// full screen atmosphere and cloud pass, plus the sky's stars and ambient light
public partial class Atmosphere : MeshInstance3D
{
	// shader cost knobs
	private const int AtmosphereSteps = 16;
	private const int LightSteps = 6;
	private const int CloudSteps = 48;
	private const int CloudLightSteps = 4;

	private const int CoverageWidth = 256;
	private const int CoverageHeight = 128;
	private const float DaylightUpdate = 0.01f;

	private ShaderMaterial _material;
	private ShaderMaterial _sky;
	private Planet _planet;
	private DirectionalLight3D _sun;
	private float _daylight = -1;
	private Vector3 _up;

	public override void _Ready()
	{
		_planet = GetParent<Planet>();
		_sun = (DirectionalLight3D) GetTree().Root.FindChild("DirectionalLight3D", true, false);
		_sky = (ShaderMaterial) GetWorld3D().Environment.Sky.SkyMaterial;

		_material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/atmosphere.gdshader"), RenderPriority = 100 };
		_material.SetShaderParameter("planet_radius", (float) PlanetGenerator.Radius);
		_material.SetShaderParameter("atmosphere_height", (float) (PlanetGenerator.Radius * Planet.AtmosphereHeight));
		_material.SetShaderParameter("atmosphere_steps", AtmosphereSteps);
		_material.SetShaderParameter("light_steps", LightSteps);
		_material.SetShaderParameter("cloud_steps", CloudSteps);
		_material.SetShaderParameter("cloud_light_steps", CloudLightSteps);
		_material.SetShaderParameter("cloud_coverage", ImageTexture.CreateFromImage(BakeCoverage()));
		_material.SetShaderParameter("cloud_noise", new NoiseTexture3D
		{
			Width = 64,
			Height = 64,
			Depth = 64,
			Seamless = true,
			Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, Frequency = 0.08f, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 3 },
			Invert = true
		});

		Mesh = new QuadMesh { Size = new Vector2(2, 2) };
		MaterialOverride = _material;
		CastShadow = ShadowCastingSetting.Off;
		ExtraCullMargin = 16384;
		TopLevel = true;
	}

	// cloudy where it's wet and over the sea, clear over deserts
	private static Image BakeCoverage()
	{
		var image = Image.CreateEmpty(CoverageWidth, CoverageHeight, false, Image.Format.R8);
		for (int y = 0; y < CoverageHeight; y++)
		{
			double lat = Mathf.Pi * (y + 0.5) / CoverageHeight;
			for (int x = 0; x < CoverageWidth; x++)
			{
				// matches the shader's uv: u from atan(x, z), v from acos(y)
				double lon = Mathf.Tau * ((x + 0.5) / CoverageWidth - 0.5);
				var dir = new Vector3(Mathf.Sin(lat) * Mathf.Sin(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Cos(lon));
				var sample = TerrainGenerator.Sample(dir);

				double coverage = 0.15 + sample.Moisture * 0.6 + (sample.Height < 0 ? 0.1 : 0);
				if (sample.Biome == Biome.Desert) coverage -= 0.25;
				image.SetPixel(x, y, new Color((float) Mathf.Clamp(coverage, 0, 1), 0, 0));
			}
		}

		return image;
	}

	public override void _Process(double delta)
	{
		var camera = GetViewport().GetCamera3D();
		if (camera == null) return;

		Vector3 cameraPos = camera.GlobalPosition;
		Vector3 up = (cameraPos - _planet.Position).Normalized();
		Vector3 sunDir = _sun.GlobalBasis.Z;
		GlobalPosition = cameraPos;

		_material.SetShaderParameter("planet_center", _planet.Position - cameraPos);
		_material.SetShaderParameter("camera_height", (float) _planet.GetAltitude(cameraPos));
		_material.SetShaderParameter("sun_dir", sunDir);
		_material.SetShaderParameter("underwater", _planet.IsUnderwater(cameraPos));

		// the sky cubemap only lights the ambient, so it fades with the atmosphere and the sun's height
		float daylight = (float) (_planet.GetAtmosphereEffect(cameraPos) * Mathf.SmoothStep(-0.1, 0.25, up.Dot(sunDir)));
		if (Mathf.Abs(daylight - _daylight) > DaylightUpdate || up.Dot(_up) < 1 - DaylightUpdate)
		{
			_daylight = daylight;
			_up = up;
			_sky.SetShaderParameter("daylight", daylight);
			_sky.SetShaderParameter("up", up);
		}
	}
}
