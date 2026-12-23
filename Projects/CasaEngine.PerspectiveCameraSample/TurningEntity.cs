using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;

namespace CasaEngine.PerspectiveCameraSample;

/// <summary>Turns its entity on itself, to the left, around the vertical axis.</summary>
public class TurningEntity : GameplayProxy
{
    /// <summary>Turn of the entity, in radians per second.</summary>
    public const float TurnSpeed = 0.7f;

    private float _yaw;

    public override void InitializeWithWorld(World world)
    {
    }

    public override void Update(float elapsedTime)
    {
        _yaw = MathHelper.WrapAngle(_yaw + TurnSpeed * elapsedTime);
        Owner.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, _yaw);
    }

    public override void Draw()
    {
    }

    public override void OnHit(Collision collision)
    {
    }

    public override void OnHitEnded(Collision collision)
    {
    }

    public override void OnBeginPlay(World world)
    {
    }

    public override void OnEndPlay(World world)
    {
    }

    public override IGameplayProxy Clone()
    {
        return new TurningEntity();
    }
}
