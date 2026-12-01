using Godot;
using System;
using System.Collections.Generic;

// the instances of one scatter layer on one terrain tile
public class ScatterPatch
{
	private readonly ScatterLayer _layer;
	private readonly List<Transform3D> _transforms = new();
	private readonly List<Color> _colors = new();
	private readonly List<float> _phases = new();
	private MultiMeshInstance3D _instance;

	public ScatterPatch(ScatterLayer layer)
	{
		_layer = layer;
	}

	public bool Visible
	{
		set
		{
			if (_instance != null) _instance.Visible = value;
		}
	}

	// worker thread
	public void Build(QuadNode node, int seed)
	{
		var rng = new Random(seed);
		for (int i = 0; i < _layer.Candidates; i++)
		{
			var pos = node.SamplePoint(rng.NextDouble(), rng.NextDouble(), out var sample);
			if (sample.Height < sample.WaterLevel) continue;
			if (!_layer.TryPlace(sample, rng, out var basis, out var color)) continue;

			var up = (pos + node.Center).Normalized();
			_transforms.Add(new Transform3D(AlignUp(up) * basis, pos));
			_colors.Add(color);
			_phases.Add((float) rng.NextDouble());
		}
	}

	private static Basis AlignUp(Vector3 up)
	{
		var side = Mathf.Abs(up.Y) < 0.9 ? Vector3.Up : Vector3.Right;
		var x = side.Cross(up).Normalized();
		return new Basis(x, up, x.Cross(up));
	}

	public void Upload(Node parent, Vector3 center)
	{
		if (_transforms.Count == 0) return;

		var multimesh = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseColors = true,
			UseCustomData = true,
			Mesh = _layer.Mesh,
			InstanceCount = _transforms.Count
		};

		for (int i = 0; i < _transforms.Count; i++)
		{
			multimesh.SetInstanceTransform(i, _transforms[i]);
			multimesh.SetInstanceColor(i, _colors[i]);
			multimesh.SetInstanceCustomData(i, new Color(_phases[i], 0, 0));
		}

		_instance = new MultiMeshInstance3D
		{
			Multimesh = multimesh,
			Position = center,
			Visible = false,
			CastShadow = _layer.CastsShadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(_instance);

		_transforms.Clear();
		_colors.Clear();
		_phases.Clear();
	}

	public void Free()
	{
		_instance?.QueueFree();
	}
}
