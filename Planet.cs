using Godot;
using System;

public partial class Planet : Node3D
{
	public const float GravityConstant = 3f;
	//public const float GravityConstant = 0f;
	private double _radius = 0;
	
	public override void _Ready()
	{
		
	}
	
	public override void _Process(double delta)
	{
		
	}

	public void SetRadius(double radius)
	{
		_radius = radius;
	}

	public double GetRadius()
	{
		return _radius * Scale.X;
	}

	public const float AtmosphereHeight = 0.0157f;

	public bool IsInAtmosphere(Vector3 playerPos)
	{
		return GetAtmosphereEffect(playerPos) > 0;
	}
	
	public double GetAltitude(Vector3 playerPos)
	{
		return Position.DistanceTo(playerPos) - GetRadius();
	}
	
	public bool IsUnderwater(Vector3 pos)
	{
		// water is never above the plains, so skip the terrain sample when higher
		double altitude = GetAltitude(pos);
		return altitude < TerrainGenerator.PlainsHeight && altitude < TerrainGenerator.Sample((pos - Position).Normalized()).WaterLevel;
	}

	public double GetAtmosphereEffect(Vector3 playerPos)
	{
		double altitude = GetAltitude(playerPos);
		return Math.Clamp(1 - altitude / (GetRadius() * AtmosphereHeight), 0, 1);
	}

	public double GetGravityEffect(Vector3 playerPos)
	{
		double radius = Scale.X * GetNode<Area3D>("Gravity Area").Scale.X;
		double distance = Position.DistanceTo(playerPos);
		return Math.Clamp(1 - distance / radius, 0, 1);
	}

	public Vector3 GetGravityVector(Vector3 playerPos)
	{
		return -GetUp(playerPos) * GetGravityEffect(playerPos) * GravityConstant;
	}

	public Vector3 GetUp(Vector3 playerPos)
	{
		return -(Position - playerPos).Normalized();
	}
	
	public Vector3 GetRight(Vector3 playerPos)
	{
		return Vector3.Forward.Cross(GetUp(playerPos)).Normalized();
	}

	public Vector3 GetBack(Vector3 playerPos)
	{
		return -GetUp(playerPos).Cross(GetRight(playerPos)).Normalized();
	}
}
