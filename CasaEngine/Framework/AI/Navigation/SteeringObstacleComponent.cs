using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class SteeringObstacleComponent : EntityComponent, ISteeringObstacleProvider
{
    public SteeringObstacleComponent()
    {
    }

    private SteeringObstacleComponent(SteeringObstacleComponent other)
        : base(other)
    {
        Radius = other.Radius;
    }

    [SerializedProperty("radius")]
    public float Radius { get; set; }

    // The index registers this provider only while it is active (ADR-0257).
    protected override void OnEnable()
    {
        base.OnEnable();
        UniformGridSteeringSpatialIndex.Of(Owner)?.RegisterProvider(Owner, this);
    }

    protected override void OnDisable()
    {
        UniformGridSteeringSpatialIndex.Of(Owner)?.UnregisterProvider(this);
        base.OnDisable();
    }

    Vector2 ISteeringObstacleProvider.SteeringObstaclePosition => new(Owner?.RootComponent?.Position.X ?? 0.0f, Owner?.RootComponent?.Position.Y ?? 0.0f);

    float ISteeringObstacleProvider.SteeringObstacleRadius => Radius;

    public override EntityComponent Clone()
    {
        return new SteeringObstacleComponent(this);
    }
}