using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class SteeringWallComponent : EntityComponent, ISteeringWallProvider
{
    public SteeringWallComponent()
    {
    }

    private SteeringWallComponent(SteeringWallComponent other)
        : base(other)
    {
        LocalStart = other.LocalStart;
        LocalEnd = other.LocalEnd;
        Thickness = other.Thickness;
    }

    [SerializedProperty("local_start")]
    public Vector2 LocalStart { get; set; }

    [SerializedProperty("local_end")]
    public Vector2 LocalEnd { get; set; }

    [SerializedProperty("thickness")]
    public float Thickness { get; set; } = 8.0f;

    Vector2 ISteeringWallProvider.SteeringWallStart => Transform(LocalStart);

    Vector2 ISteeringWallProvider.SteeringWallEnd => Transform(LocalEnd);

    Vector2 ISteeringWallProvider.SteeringWallNormal
    {
        get
        {
            Vector2 start = Transform(LocalStart);
            Vector2 end = Transform(LocalEnd);
            Vector2 direction = end - start;
            if (direction.LengthSquared() <= float.Epsilon)
            {
                return Vector2.UnitY;
            }

            direction.Normalize();
            return new Vector2(-direction.Y, direction.X);
        }
    }

    float ISteeringWallProvider.SteeringWallThickness => Thickness;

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

    public override EntityComponent Clone()
    {
        return new SteeringWallComponent(this);
    }

    private Vector2 Transform(Vector2 localPoint)
    {
        if (Owner?.RootComponent == null)
        {
            return localPoint;
        }

        var point = new Vector3(localPoint, 0.0f);
        var matrix = Owner.RootComponent.PhysicsWorldMatrix;

        // Under a mirroring parent the body of a collision root has its own turn and mirrored fixtures (ADR-0461).
        if (Owner.RootComponent is PhysicsBaseComponent { Bodies.Count: > 0 } physics
            && SpriteCollisionHelper.HasMirroringParent(physics))
        {
            point *= physics.BodyMirrorSigns;
            matrix = physics.Bodies[0].WorldTransform;
        }

        Vector3 worldPoint = Vector3.Transform(point, matrix);
        return new Vector2(worldPoint.X, worldPoint.Y);
    }
}