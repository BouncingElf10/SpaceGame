using Godot;
using System.Collections.Concurrent;

public partial class PlanetGenerator : StaticBody3D
{
	public const double Radius = 6371000.0;
	public const int GridQuads = 32;
	public const int MaxDepth = 22;

	private const int UploadsPerFrame = 8;
	private const int ShapesPerFrame = 2;
	private const float SpawnClearance = 5f;

	// a forest by a lake
	private static readonly Vector3 SpawnDirection = new Vector3(-0.637157, -0.766044, 0.084893).Normalized();

	public readonly ConcurrentQueue<QuadNode> Built = new();
	public readonly ConcurrentQueue<TerrainNode> BuiltShapes = new();

	// created here so their meshes are made on the main thread
	public readonly ScatterLayer[] Scatter = { new ConiferLayer(), new BroadleafLayer(), new RockLayer(), new GrassLayer() };

	private readonly QuadNode[] _roots = new QuadNode[12];
	private Player _player;

	public override void _Ready()
	{
		var planet = GetParent<Planet>();
		planet.SetRadius(Radius);
		_player = (Player) GetTree().Root.FindChild("Player", true, false);

		// put the ground under the player's start position, with the ship level to it
		var spawn = TerrainGenerator.Sample(SpawnDirection);
		double ground = Radius + Mathf.Max(spawn.Height, spawn.WaterLevel);
		var forward = SpawnDirection.Cross(Vector3.Right).Normalized();
		_player.Basis = Basis.LookingAt(forward, SpawnDirection);
		planet.Position = _player.Position - SpawnDirection * (ground + SpawnClearance);

		for (int face = 0; face < 6; face++)
		{
			_roots[face] = new TerrainNode(this, face, 0, 0, 0);
			_roots[face + 6] = new WaterNode(this, face, 0, 0, 0);
		}
	}

	public override void _Process(double delta)
	{
		for (int i = 0; i < UploadsPerFrame && Built.TryDequeue(out var node); i++)
		{
			node.Upload();
		}

		for (int i = 0; i < ShapesPerFrame && BuiltShapes.TryDequeue(out var node); i++)
		{
			node.UploadShape();
		}

		var camera = GetViewport().GetCamera3D();
		if (camera == null) return;

		Vector3 local = ToLocal(camera.GlobalPosition);
		Vector3 player = ToLocal(_player.GlobalPosition);

		foreach (var root in _roots)
		{
			root.Update(local, player, true);
		}
	}
}
