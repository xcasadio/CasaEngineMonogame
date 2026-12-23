using CasaEngine.Framework.Physics;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Flying mode of the character controller (<see cref="CharacterMovementMode.Flying"/>, ADR-0418).
/// </summary>
/// <remarks>
/// <para>In this mode the move intent has three dimensions and nothing else moves the character: no gravity, no ground, no snap,
/// no step, no moving platform. The velocity goes in a straight line to the intent times
/// <see cref="CharacterControllerSettings.MaxFlyingSpeed"/>, at <see cref="CharacterControllerSettings.FlyingAcceleration"/>, or at
/// <see cref="CharacterControllerSettings.FlyingDeceleration"/> without intent.</para>
/// <para>An update integrates that motion exactly, so the position does not depend on the update rate while the intent is
/// constant. An intent that changes all the time (a curve around a target) needs the fixed step of the character motion system
/// and its <c>BeforeStep</c> event.</para>
/// <para>The volumes the collision profile blocks stop the character, which slides along them, and so does the obstacle probe of the
/// game. The collision field of the world is ignored. The tested volume does not turn with the entity.</para>
/// </remarks>
public partial class CharacterControllerComponent
{
    // Smallest distance kept from a volume: a volume that touches another cannot be swept. It grows with the coordinates, whose
    // rounding could otherwise close the gap.
    private const float MinFlyingContactMargin = 0.001f;
    private const float FlyingContactMarginSteps = 32f;

    // Reach of the search of the last contact, as a share of the contact margin.
    private const float LastContactReach = 1.5f;

    // Below this share of its length, what a contact leaves of a vector is a rounding error.
    private const float ClipRoundingShare = 1e-5f;

    // Tolerance of the test that a direction does not enter a plane.
    private const float ClipPlaneTolerance = 1e-6f;

    // Whether the log already said that the collision field of the world is ignored.
    private bool _flyingFieldNoticeLogged;

    // Up component of the move intent, whose horizontal part is _moveIntent. Only the flying mode reads it.
    private float _moveIntentUp;

    // Up components of the requested and of the running dash, whose horizontal parts are _dashRequestedDirection and _dashDirection.
    private float _dashRequestedDirectionUp;
    private float _dashDirectionUp;

    // Normal of the volume the last displacement of the flight pushed against, or zero. A slide keeps its distance to that volume, and
    // is too parallel to it for a sweep along the movement to see it again: the next displacement looks for it first.
    private Vector3 _flyingContactNormal;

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
        _flyingContactNormal = Vector3.Zero;
        MovementMode = mode;
        StoreWorldMoveIntent(intent);
        SetGroundInfo(CharacterControllerGroundInfo.None);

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

    /// <summary>
    /// Requests a dash in a direction of the world. In flight, the length of the direction does not matter, and a zero direction
    /// means the move intent, then the velocity; the direction does not change until the end of the dash. In
    /// <see cref="CharacterMovementMode.Walking"/>, this is <see cref="RequestDash(Vector2)"/> with the horizontal part of the direction.
    /// </summary>
    /// <returns>
    /// False, and nothing changes, when the dash is disabled by the settings, running or cooling down, when the control mode is
    /// <see cref="CharacterControlMode.Disabled"/>, or when there is no direction.
    /// </returns>
    public bool RequestDash(Vector3 direction)
    {
        GetMotionAxes(out var up, out var h1, out var h2);

        if (MovementMode == CharacterMovementMode.Walking)
        {
            var horizontal = new Vector2(Vector3.Dot(direction, h1), -Vector3.Dot(direction, h2));
            return (horizontal != Vector2.Zero || direction == Vector3.Zero) && RequestDash(horizontal);
        }

        if (!CanRequestDash())
        {
            return false;
        }

        if (direction == Vector3.Zero)
        {
            direction = WorldMoveIntent;
        }

        if (direction == Vector3.Zero)
        {
            direction = Velocity;
        }

        if (direction == Vector3.Zero)
        {
            return false;
        }

        direction.Normalize();
        _dashRequested = true;
        _dashRequestedDirection = new Vector2(Vector3.Dot(direction, h1), -Vector3.Dot(direction, h2));
        _dashRequestedDirectionUp = Vector3.Dot(direction, up);
        return true;
    }

    /// <summary>
    /// Ends the dash of a flying character now: its speed is limited to <see cref="CharacterControllerSettings.FlyingDashExitSpeed"/> and
    /// the cooldown starts. A dash that was requested and has not started yet is forgotten, without a cooldown.
    /// </summary>
    /// <returns>False, and nothing changes, when the character does not fly or has no dash.</returns>
    public bool CancelDash()
    {
        if (MovementMode != CharacterMovementMode.Flying || (!IsDashing && !_dashRequested))
        {
            return false;
        }

        if (IsDashing)
        {
            Velocity = LimitToDashExitSpeed(Velocity);
        }

        AbandonDash();
        return true;
    }

    private bool CanRequestDash()
        => ControlMode != CharacterControlMode.Disabled
            && _settings.DashSpeed > 0f
            && _settings.DashDurationSeconds > 0f
            && !IsDashing
            && _dashCooldownRemainingSeconds <= 0f;

    private Vector3 LimitToDashExitSpeed(Vector3 velocity)
    {
        var speed = velocity.Length();
        return speed > _settings.FlyingDashExitSpeed ? velocity * (_settings.FlyingDashExitSpeed / speed) : velocity;
    }

    // Forgets the dash; a running one starts its cooldown. The velocity is not changed.
    private void AbandonDash()
    {
        if (IsDashing)
        {
            _dashCooldownRemainingSeconds = _settings.DashCooldownSeconds;
        }

        _dashRequested = false;
        _dashRequestedDirection = Vector2.Zero;
        _dashRequestedDirectionUp = 0f;
        _dashDirection = Vector2.Zero;
        _dashDirectionUp = 0f;
        _dashRemainingSeconds = 0f;
    }

    private void UpdateFlying(SceneComponent rootComponent, float elapsedTime)
    {
        _settings.Validate();
        MovementState = CharacterMovementState.Flying;
        _dashCooldownRemainingSeconds = Math.Max(0f, _dashCooldownRemainingSeconds - elapsedTime);
        TryStartDash();

        var up = ResolveUp();
        var (h1, h2) = ResolveHorizontalAxes(up);
        var intent = h1 * _moveIntent.X - h2 * _moveIntent.Y + up * _moveIntentUp;

        var velocity = Velocity;
        var displacement = Vector3.Zero;
        var flightTime = elapsedTime;
        if (IsDashing)
        {
            var dashTime = Math.Min(elapsedTime, _dashRemainingSeconds);
            velocity = (h1 * _dashDirection.X - h2 * _dashDirection.Y + up * _dashDirectionUp) * _settings.DashSpeed;
            displacement = velocity * dashTime;
            _dashRemainingSeconds -= dashTime;
            flightTime -= dashTime;

            if (_dashRemainingSeconds <= 0f)
            {
                // The dash ended flightTime seconds before the end of this update.
                _dashDirection = Vector2.Zero;
                _dashDirectionUp = 0f;
                _dashCooldownRemainingSeconds = Math.Max(0f, _settings.DashCooldownSeconds - flightTime);
                velocity = LimitToDashExitSpeed(velocity);
            }
        }

        if (flightTime > 0f)
        {
            displacement += IntegrateFlight(ref velocity, intent, flightTime);
        }

        MoveFlying(rootComponent, displacement, ref velocity, up, h1, h2);
        Velocity = velocity;
    }

    /// <summary>
    /// Moves the root by <paramref name="displacement"/>, stopped by the volumes and the obstacle probe and sliding along them, and
    /// publishes the contact report. <paramref name="velocity"/> loses its parts directed into what was touched.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="MoveWithCollisions"/>, each sweep looks one contact margin beyond the displacement, so a contact is seen at
    /// every step that pushes, and no displacement is too small to be moved.
    /// </remarks>
    private Vector3 MoveFlying(SceneComponent rootComponent, Vector3 displacement, ref Vector3 velocity, Vector3 up, Vector3 h1, Vector3 h2)
    {
        _lastCollisionHit = default;
        _hasStepSupportHit = false;
        _stepSupportHit = default;
        ReportIgnoredCollisionField();

        var start = rootComponent.Position;
        var position = start;
        var h1Curtailed = false;
        var h2Curtailed = false;
        Entity h1Obstacle = null;
        Entity h2Obstacle = null;
        var contactNormal = Vector3.Zero;
        var hit = false;

        if (displacement != Vector3.Zero)
        {
            if (TryResolveCollisionDependencies(out var physicsWorld, out var collisionComponent, out var fixture, out var isCapsule))
            {
                var allowed = ResolveHorizontalDisplacementAgainstField(
                    null, rootComponent, collisionComponent, fixture, isCapsule, displacement, up, h1, h2, out h1Curtailed, out h2Curtailed, out h1Obstacle, out h2Obstacle);
                if (h1Curtailed)
                {
                    RemoveVelocityTowards(ref velocity, h1 * Vector3.Dot(displacement, h1));
                }

                if (h2Curtailed)
                {
                    RemoveVelocityTowards(ref velocity, h2 * Vector3.Dot(displacement, h2));
                }

                var sweepShape = GetSweepShape(physicsWorld, fixture, isCapsule);
                hit = SweepAndSlide(physicsWorld, collisionComponent, sweepShape, displacement, allowed, ref position, ref velocity, out contactNormal);
            }
            else
            {
                position += displacement;
            }

            rootComponent.Position = position;
        }

        _flyingContactNormal = contactNormal;
        var actual = position - start;
        _lastRequestedDisplacement = displacement;
        _lastActualDisplacement = actual;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(displacement, up), Vector3.Dot(displacement, h1), Vector3.Dot(displacement, h2),
            Vector3.Dot(actual, up), Vector3.Dot(actual, h1), Vector3.Dot(actual, h2),
            h1Curtailed, h2Curtailed, hit, h1Obstacle, h2Obstacle, contactNormal: contactNormal);
        return actual;
    }

    private bool SweepAndSlide(
        IPhysicsWorld physicsWorld,
        CollisionComponent collisionComponent,
        PhysicsQueryShape sweepShape,
        Vector3 requested,
        Vector3 remaining,
        ref Vector3 position,
        ref Vector3 velocity,
        out Vector3 contactNormal)
    {
        contactNormal = Vector3.Zero;
        var margin = Math.Max(_settings.SkinWidth, GetSmallestContactMargin(position));
        Span<Vector3> normals = stackalloc Vector3[MaxSweepIterations + 1];
        var count = 0;
        var mostOpposed = float.MaxValue;

        if (TrySweepLastContact(physicsWorld, sweepShape, requested, margin, collisionComponent, ref position, out var lastContactHit, out var lastContactNormal))
        {
            mostOpposed = Vector3.Dot(requested, lastContactNormal);
            contactNormal = lastContactNormal;
            _lastCollisionHit = lastContactHit;
            normals[count++] = lastContactNormal;
            remaining = ClipToContacts(remaining, normals[..count]);
            velocity = ClipToContacts(velocity, normals[..count]);
        }

        for (var iteration = 0; iteration < MaxSweepIterations; iteration++)
        {
            var length = remaining.Length();
            if (length <= 0f)
            {
                return count > 0;
            }

            var direction = remaining / length;
            var reach = length + margin;
            var touched = Sweep(physicsWorld, sweepShape, position, position + direction * reach, collisionComponent, out var hitResult);
            if (touched && hitResult.Normal == Vector3.Zero)
            {
                touched = SweepFromBesideContact(physicsWorld, sweepShape, direction * reach, collisionComponent, ref position, ref hitResult);
            }

            if (!touched)
            {
                position += remaining;
                return count > 0;
            }

            var normal = hitResult.Normal;
            if (normal == Vector3.Zero)
            {
                // The volume is well inside another one: there is no way out to compute, as in the walking modes.
                _lastCollisionHit = hitResult;
                velocity = Vector3.Zero;
                return true;
            }

            normal.Normalize();
            var opposition = Vector3.Dot(requested, normal);
            if (opposition < mostOpposed)
            {
                mostOpposed = opposition;
                contactNormal = normal;
                _lastCollisionHit = hitResult;
            }

            var allowed = Math.Clamp(hitResult.HitFraction * reach - margin, 0f, length);
            position += direction * allowed;
            normals[count++] = normal;
            var contacts = normals[..count];
            remaining = ClipToContacts(direction * (length - allowed), contacts);
            velocity = ClipToContacts(velocity, contacts);
        }

        return true;
    }

    /// <summary>
    /// Looks for the volume of the last contact, straight along its normal, when the displacement still pushes against it. Without it,
    /// the contact of an oblique push would be lost for a few updates after each slide.
    /// </summary>
    private bool TrySweepLastContact(
        IPhysicsWorld physicsWorld,
        PhysicsQueryShape sweepShape,
        Vector3 requested,
        float margin,
        CollisionComponent collisionComponent,
        ref Vector3 position,
        out HitResult hitResult,
        out Vector3 normal)
    {
        hitResult = default;
        normal = Vector3.Zero;
        // A flight parallel to the volume does not push: what is left is a rounding error.
        var tolerance = ClipPlaneTolerance * requested.Length();
        if (Vector3.Dot(requested, _flyingContactNormal) >= -tolerance)
        {
            return false;
        }

        // A little more than the largest gap a contact leaves.
        var reach = _flyingContactNormal * (-LastContactReach * margin);
        var touched = Sweep(physicsWorld, sweepShape, position, position + reach, collisionComponent, out hitResult);
        if (touched && hitResult.Normal == Vector3.Zero)
        {
            touched = SweepFromBesideContact(physicsWorld, sweepShape, reach, collisionComponent, ref position, ref hitResult);
        }

        if (!touched || hitResult.Normal == Vector3.Zero)
        {
            return false;
        }

        normal = Vector3.Normalize(hitResult.Normal);
        return Vector3.Dot(requested, normal) < -tolerance;
    }

    /// <summary>
    /// A flight along a volume can end touching it, because positions are rounded, and a volume that touches another cannot be swept.
    /// Looks for a free place at the smallest contact margin along the axes and sweeps from there; keeps the position when there is none.
    /// </summary>
    private bool SweepFromBesideContact(
        IPhysicsWorld physicsWorld,
        PhysicsQueryShape sweepShape,
        Vector3 reach,
        CollisionComponent collisionComponent,
        ref Vector3 position,
        ref HitResult hitResult)
    {
        var distance = GetSmallestContactMargin(position);
        for (var i = 0; i < 6; i++)
        {
            var candidate = position + AxisVector(i / 2) * (i % 2 == 0 ? distance : -distance);
            var touched = Sweep(physicsWorld, sweepShape, candidate, candidate + reach, collisionComponent, out var candidateHit);
            if (!touched || candidateHit.Normal != Vector3.Zero)
            {
                position = candidate;
                hitResult = candidateHit;
                return touched;
            }
        }

        return true;
    }

    private static float GetSmallestContactMargin(Vector3 position)
    {
        var largest = Math.Max(MathF.Abs(position.X), Math.Max(MathF.Abs(position.Y), MathF.Abs(position.Z)));
        return Math.Max(MinFlyingContactMargin, (MathF.BitIncrement(largest) - largest) * FlyingContactMarginSteps);
    }

    /// <summary>
    /// What <paramref name="vector"/> becomes along the touched planes: itself when it enters none, else its slide on one plane, else
    /// along the edge of two, else zero.
    /// </summary>
    private static Vector3 ClipToContacts(Vector3 vector, ReadOnlySpan<Vector3> normals)
    {
        var tolerance = ClipPlaneTolerance * vector.Length();
        if (EntersNoPlane(vector, normals, tolerance))
        {
            return vector;
        }

        for (var i = 0; i < normals.Length; i++)
        {
            var into = Vector3.Dot(vector, normals[i]);
            if (into < 0f)
            {
                var slide = vector - normals[i] * into;
                if (EntersNoPlane(slide, normals, tolerance))
                {
                    return WithoutRoundingError(slide, vector);
                }
            }
        }

        for (var i = 0; i < normals.Length; i++)
        {
            for (var j = i + 1; j < normals.Length; j++)
            {
                var edge = Vector3.Cross(normals[i], normals[j]);
                var edgeLengthSquared = edge.LengthSquared();
                if (edgeLengthSquared <= ClipPlaneTolerance)
                {
                    continue;
                }

                var slide = edge * (Vector3.Dot(vector, edge) / edgeLengthSquared);
                if (EntersNoPlane(slide, normals, tolerance))
                {
                    return WithoutRoundingError(slide, vector);
                }
            }
        }

        return Vector3.Zero;
    }

    private static bool EntersNoPlane(Vector3 vector, ReadOnlySpan<Vector3> normals, float tolerance)
    {
        for (var i = 0; i < normals.Length; i++)
        {
            if (Vector3.Dot(vector, normals[i]) < -tolerance)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 WithoutRoundingError(Vector3 clipped, Vector3 original)
        => clipped.LengthSquared() <= ClipRoundingShare * ClipRoundingShare * original.LengthSquared() ? Vector3.Zero : clipped;

    private static void RemoveVelocityTowards(ref Vector3 velocity, Vector3 blocked)
    {
        var into = Vector3.Dot(velocity, blocked);
        if (into > 0f)
        {
            velocity -= blocked * (into / blocked.LengthSquared());
        }
    }

    private void ReportIgnoredCollisionField()
    {
        if (_flyingFieldNoticeLogged || Owner?.World?.CollisionField == null)
        {
            return;
        }

        _flyingFieldNoticeLogged = true;
        Logs.WriteInfo($"CharacterControllerComponent '{Owner.Name}': the collision field of the world is ignored while the character flies; only volumes stop it.");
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
