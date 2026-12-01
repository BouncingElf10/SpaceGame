using Godot;
using System.Collections.Concurrent;

public partial class PlanetGenerator : StaticBody3D
{
	public const double Radius = 6371000.0;
	public const int GridQuads = 32;
	public const int MaxDepth = 18;

	private const int UploadsPerFrame = 4;
	private const int ShapesPerFrame = 2;
	private const float SpawnClearance = 5f;

	public readonly ConcurrentQueue<QuadNode> Built = new();
	public readonly ConcurrentQueue<QuadNode> BuiltShapes = new();

	private readonly QuadNode[] _roots = new QuadNode[6];
	private Player _player;

	public override void _Ready()
	{
		var planet = GetParent<Planet>();
		planet.SetRadius(Radius);
		_player = (Player) GetTree().Root.FindChild("Player", true, false);

		// put the ground under the player's start position
		double ground = Radius + TerrainGenerator.Sample(Vector3.Back).Height;
		planet.Position = _player.Position + Vector3.Forward * (ground + SpawnClearance);

		for (int face = 0; face < _roots.Length; face++)
		{
			_roots[face] = new QuadNode(this, face, 0, 0, 0);	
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
