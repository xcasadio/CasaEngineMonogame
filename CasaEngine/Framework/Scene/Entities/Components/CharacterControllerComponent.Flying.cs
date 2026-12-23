using CasaEngine.Framework.Physics;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Flying mode of the character controller (<see cref="CharacterMovementMode.Flying"/>, ADR-0402).
/// </summary>
/// <remarks>
/// <para>In this mode the move intent has three dimensions and nothing else moves the character: no gravity, no ground, no snap,
/// no step, no moving platform. The velocity goes in a straight line to the intent times
/// <see cref="CharacterControllerSettings.MaxFlyingSpeed"/>, at <see cref="CharacterControllerSettings.FlyingAcceleration"/>, or at
/// <see cref="CharacterControllerSettings.FlyingDeceleration"/> without intent.</para>
/// <para>An update integrates that motion exactly, so the position does not depend on the update rate while the intent is
/// constant. An intent that changes all the time (a curve around a target) needs the fixed step of the character motion system
/// and its <c>BeforeStep</c> event.</para>
/// </remarks>
public partial class CharacterControllerComponent
{
    // Up component of the move intent, whose horizontal part is _moveIntent. Only the flying mode reads it.
    private float _moveIntentUp;

    /// <summary>
    /// How the controller moves its entity: a state, like <see cref="ControlMode"/>, changed by <see cref="SetMovementMode"/> and
    /// loaded from <c>movement_mode</c>.
    /// </summary>
    public CharacterMovementMode MovementMode { get; private set; } = CharacterMovementMode.Walking;

    /// <summary>
    /// The current move intent as a direction of the world, of length 1 at most. <see cref="MoveIntent"/> is its horizontal part.
    /// Walking does not use its up component.
    /// </summary>
    public Vector3 WorldMoveIntent
    {
        get
        {
            GetMotionAxes(out var up, out var h1, out var h2);
            return h1 * _moveIntent.X - h2 * _moveIntent.Y + up * _moveIntentUp;
        }
    }

    /// <summary>
    /// Changes the movement mode. The position, the velocity, the control mode and the move intent are kept; a pending jump, a dash
    /// and an external move are cancelled.
    /// </summary>
    /// <remarks>
    /// To <see cref="CharacterMovementMode.Flying"/>, the character leaves the ground. To <see cref="CharacterMovementMode.Walking"/>, it
    /// falls until it finds the ground; in the heading mode (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>) its next update puts
    /// it on the triangle below, however far.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a movement mode.</exception>
    public void SetMovementMode(CharacterMovementMode mode)
    {
        if (mode != CharacterMovementMode.Walking && mode != CharacterMovementMode.Flying)
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown character movement mode.");
        }

        if (mode == MovementMode)
        {
            return;
        }

        // The heading mode may have other axes than the simulation space: the intent is kept in the world.
        var intent = WorldMoveIntent;

        CancelExternalMove();
        _jumpRequested = false;
        _jumpBufferRemainingSeconds = 0f;
        _coyoteTimeRemainingSeconds = 0f;
        AbandonDash();
        _currentTriangleId = GroundSample.NoTriangle;
        _requestedTriangleId = GroundSample.NoTriangle;
        _fieldTriangle = -1;
        SetGroundInfo(CharacterControllerGroundInfo.None);

        MovementMode = mode;
        StoreWorldMoveIntent(intent);

        if (ControlMode != CharacterControlMode.Disabled)
        {
            MovementState = mode == CharacterMovementMode.Flying ? CharacterMovementState.Flying : CharacterMovementState.Falling;
        }
    }

    /// <summary>
    /// Sets the move intent as a direction of the world; a length above 1 is brought back to 1. Walking uses its horizontal part only.
    /// </summary>
    public void SetMoveIntent(Vector3 direction)
    {
        SetMoveIntent(direction, MoveIntentSource.Other);
    }

    /// <summary>Same as <see cref="SetMoveIntent(Vector3)"/>, and remembers where the intent comes from (see <see cref="SetMoveIntent(Vector2, MoveIntentSource)"/>).</summary>
    public void SetMoveIntent(Vector3 direction, MoveIntentSource source)
    {
        if (ControlMode == CharacterControlMode.Disabled)
        {
            SetMoveIntent(Vector2.Zero, source);
            return;
        }

        if (direction.LengthSquared() > 1f)
        {
            direction.Normalize();
        }

        _moveIntentSource = source;
        StoreWorldMoveIntent(direction);
    }

    private void StoreWorldMoveIntent(Vector3 direction)
    {
        GetMotionAxes(out var up, out var h1, out var h2);
        _moveIntent = new Vector2(Vector3.Dot(direction, h1), -Vector3.Dot(direction, h2));
        _moveIntentUp = Vector3.Dot(direction, up);
    }

    // The mode changes: a requested dash is forgotten, a running one ends and its cooldown starts.
    private void AbandonDash()
    {
        if (IsDashing)
        {
            _dashCooldownRemainingSeconds = _settings.DashCooldownSeconds;
        }

        _dashRequested = false;
        _dashRequestedDirection = Vector2.Zero;
        _dashDirection = Vector2.Zero;
        _dashRemainingSeconds = 0f;
    }

    private void UpdateFlying(SceneComponent rootComponent, float elapsedTime)
    {
        _settings.Validate();
        MovementState = CharacterMovementState.Flying;
        _dashCooldownRemainingSeconds = Math.Max(0f, _dashCooldownRemainingSeconds - elapsedTime);

        var up = ResolveUp();
        var (h1, h2) = ResolveHorizontalAxes(up);
        var intent = h1 * _moveIntent.X - h2 * _moveIntent.Y + up * _moveIntentUp;

        var velocity = Velocity;
        var displacement = IntegrateFlight(ref velocity, intent, elapsedTime);

        var actualDisplacement = MoveWithCollisions(rootComponent, displacement, up, h1, h2, out var h1Curtailed, out var h2Curtailed, out var sweepHit, out var h1Obstacle, out var h2Obstacle);

        _lastRequestedDisplacement = displacement;
        _lastActualDisplacement = actualDisplacement;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(displacement, up), Vector3.Dot(displacement, h1), Vector3.Dot(displacement, h2),
            Vector3.Dot(actualDisplacement, up), Vector3.Dot(actualDisplacement, h1), Vector3.Dot(actualDisplacement, h2),
            h1Curtailed, h2Curtailed, sweepHit, h1Obstacle, h2Obstacle);
        Velocity = velocity;
    }

    /// <summary>
    /// Displacement of <paramref name="time"/> seconds of flight: a constant acceleration from <paramref name="velocity"/> to the
    /// velocity of the intent, then that velocity. Exact, so splitting the time gives the same end.
    /// </summary>
    private Vector3 IntegrateFlight(ref Vector3 velocity, Vector3 intent, float time)
    {
        var target = intent * _settings.MaxFlyingSpeed;
        var acceleration = intent == Vector3.Zero ? _settings.FlyingDeceleration : _settings.FlyingAcceleration;
        var change = target - velocity;
        var changeLength = change.Length();

        // Without acceleration the velocity never changes, as in the walking modes.
        if (changeLength <= 0f || acceleration <= 0f)
        {
            return velocity * time;
        }

        var direction = change / changeLength;
        var timeToTarget = changeLength / acceleration;
        if (timeToTarget > time)
        {
            var accelerated = velocity * time + direction * (0.5f * acceleration * time * time);
            velocity += direction * (acceleration * time);
            return accelerated;
        }

        var displacement = velocity * timeToTarget
            + direction * (0.5f * acceleration * timeToTarget * timeToTarget)
            + target * (time - timeToTarget);
        velocity = target;
        return displacement;
    }
}
