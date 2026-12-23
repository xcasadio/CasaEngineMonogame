using CasaEngine.Framework.Input;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.PerspectiveCameraSample;

/// <summary>
/// Turns the camera of its entity around the target of its <see cref="OrbitCameraComponent"/>. Up and Down tilt the camera, and
/// the turn stops while Space is held.
/// </summary>
public class TurningCamera : GameplayProxy
{
    /// <summary>Turn around the target, in radians per second.</summary>
    public const float TurnSpeed = 0.4f;

    /// <summary>Change of the pitch per second while a key is held, in radians.</summary>
    public const float PitchSpeed = 0.8f;

    /// <summary>Smallest and largest pitch: from almost straight down to level.</summary>
    public const float MinPitch = -1.4f, MaxPitch = 0f;

    private OrbitCameraComponent _orbit;
    private InputComponent _inputComponent;

    protected override void InitializePrivate()
    {
        base.InitializePrivate();

        _orbit = Owner.GetComponent<OrbitCameraComponent>();
    }

    public override void InitializeWithWorld(World world)
    {
        _inputComponent = world.Game.InputComponent;
    }

    public override void Update(float elapsedTime)
    {
        if (_orbit == null || _inputComponent == null)
        {
            return;
        }

        KeyboardState keyboard = _inputComponent.KeyboardManager.State;
        if (!keyboard.IsKeyDown(Keys.Space))
        {
            _orbit.Yaw = MathHelper.WrapAngle(_orbit.Yaw + TurnSpeed * elapsedTime);
        }

        float pitch = _orbit.Pitch;
        if (keyboard.IsKeyDown(Keys.Up))
        {
            pitch -= PitchSpeed * elapsedTime;
        }

        if (keyboard.IsKeyDown(Keys.Down))
        {
            pitch += PitchSpeed * elapsedTime;
        }

        pitch = MathHelper.Clamp(pitch, MinPitch, MaxPitch);
        if (pitch != _orbit.Pitch)
        {
            _orbit.Pitch = pitch;
        }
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
        return new TurningCamera();
    }
}
