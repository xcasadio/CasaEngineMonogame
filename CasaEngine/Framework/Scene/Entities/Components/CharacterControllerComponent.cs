using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

[DisplayName("Character controller")]
public partial class CharacterControllerComponent : EntityComponent, IEntityPolicyDefaultsProvider, IWorldSystemDrivenComponent
{
    private const int MaxSweepIterations = 3;
    private const float MinSweepShapeSize = 0.001f;
    private const int ContactBisectionIterations = 24;
    private const int ContactRecheckStepBacks = 4;

    // ADR-0168: a change of a horizontal amount by the triangle field beyond this counts as curtailed.
    private const float TriangleFieldCurtailTolerance = 1e-5f;

    private CharacterControllerSettings _settings = new();

    private float MinMoveDistanceSquared => _settings.MinMoveDistance * _settings.MinMoveDistance;
    private Vector2 _moveIntent;
    private MoveIntentSource _moveIntentSource;
    private bool _jumpRequested;
    private float _jumpBufferRemainingSeconds;
    private float _coyoteTimeRemainingSeconds;
    private bool _dashRequested;
    private Vector2 _dashRequestedDirection;
    private Vector2 _dashDirection;
    private float _dashRemainingSeconds;
    private float _dashCooldownRemainingSeconds;
    private CharacterControllerGroundInfo _groundInfo = CharacterControllerGroundInfo.None;
    private HitResult _lastCollisionHit;
    private HitResult _stepSupportHit;
    private bool _hasStepSupportHit;
    private Vector3 _lastRequestedDisplacement;
    private Vector3 _lastActualDisplacement;
    private CharacterControllerContactReport _lastContact;
    private float _externalVerticalDisplacement;
    private PhysicsQueryShape _sweepShape;
    private bool _sweepShapeIsBox;
    private Vector3 _sweepShapeBoxSize;
    private float _sweepShapeRadius;
    private float _sweepShapeCylinderHeight;

    // ADR-0168: triangle returned by the last ITriangleFieldMover query, and the field it belongs to.
    private int _fieldTriangle = -1;
    private ITriangleFieldMover _fieldTriangleOwner;

    // ADR-0326: whether the log already said that FieldGroundSelection has no effect.
    private bool _groundSelectionNoticeLogged;

    public CharacterControllerComponent()
    {
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    public CharacterControllerComponent(Guid id) : base(id)
    {
    }

    public CharacterControllerComponent(CharacterControllerComponent other) : base(other)
    {
        _settings = other._settings.Clone();
        _moveIntent = other._moveIntent;
        _moveIntentUp = other._moveIntentUp;
        _jumpRequested = other._jumpRequested;
        _jumpBufferRemainingSeconds = other._jumpBufferRemainingSeconds;
        _coyoteTimeRemainingSeconds = other._coyoteTimeRemainingSeconds;
        _dashRequested = other._dashRequested;
        _dashRequestedDirection = other._dashRequestedDirection;
        _dashRequestedDirectionUp = other._dashRequestedDirectionUp;
        _dashDirection = other._dashDirection;
        _dashDirectionUp = other._dashDirectionUp;
        _flyingContactNormal = other._flyingContactNormal;
        _dashRemainingSeconds = other._dashRemainingSeconds;
        _dashCooldownRemainingSeconds = other._dashCooldownRemainingSeconds;
        _groundInfo = other._groundInfo;
        _lastCollisionHit = other._lastCollisionHit;
        _stepSupportHit = other._stepSupportHit;
        _hasStepSupportHit = other._hasStepSupportHit;
        _lastRequestedDisplacement = other._lastRequestedDisplacement;
        _lastActualDisplacement = other._lastActualDisplacement;
        _lastContact = other._lastContact.WithoutWalkMeshObstacles();
        // _externalVerticalDisplacement is intentionally NOT copied: the copy constructor resets
        // the latch to 0, consistent with Stop()/RestoreStateSnapshot also clearing it.
        IsVerticalOwnedExternally = other.IsVerticalOwnedExternally;
        ControlMode = other.ControlMode;
        MovementMode = other.MovementMode;
        MovementState = other.MovementState;
        Velocity = other.Velocity;
        CurrentHeading = other.CurrentHeading;
    }

    public CharacterControllerSettings Settings
    {
        get => _settings;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _settings = value.Clone();
        }
    }

    public CharacterControlMode ControlMode { get; private set; } = CharacterControlMode.Player;

    /// <summary>
    /// When true, the owner (not the controller) is responsible for this entity's vertical motion
    /// for every rendered <see cref="Update"/>: gravity, vertical velocity integration and the
    /// grounded down-clamp in <c>ApplyVerticalVelocity</c> are skipped, the up-axis component is
    /// excluded from the velocity-driven displacement, and ground resolution in
    /// <c>UpdateGround</c> treats a positive <see cref="SetExternalVerticalDisplacement"/> latch as
    /// airborne. Ground resolution for <see cref="IsGrounded"/>, the downward snap, support and
    /// stairs on non-rising ticks are unaffected. Default <c>false</c>: no behavior change for
    /// existing users. Port target: lets a scripted-motion owner (e.g. an Alundra NPC driven by its
    /// own tick-quantized <c>ForceZ</c>) declare vertical displacement without the controller's
    /// per-render-frame gravity fighting a per-logic-tick value.
    /// </summary>
    public bool IsVerticalOwnedExternally { get; set; }

    public CharacterMovementState MovementState { get; private set; } = CharacterMovementState.Falling;

    public Vector3 Velocity { get; private set; }

    public float JumpBufferRemainingSeconds => _jumpBufferRemainingSeconds;

    public float CoyoteTimeRemainingSeconds => _coyoteTimeRemainingSeconds;

    public bool IsDashing => _dashRemainingSeconds > 0f;

    public float DashRemainingSeconds => _dashRemainingSeconds;

    public float DashCooldownRemainingSeconds => _dashCooldownRemainingSeconds;

    public bool IsGrounded => _groundInfo.IsGrounded;

    public Vector3 GroundNormal => _groundInfo.Normal;

    public PhysicsBaseComponent GroundCollider => _groundInfo.Collider;

    public Vector3 GroundVelocity => _groundInfo.Collider?.Velocity ?? Vector3.Zero;

    public float GroundSlopeAngle => _groundInfo.SlopeAngle;

    public HitResult LastCollisionHit => _lastCollisionHit;

    public Vector3 LastRequestedDisplacement => _lastRequestedDisplacement;

    public Vector3 LastActualDisplacement => _lastActualDisplacement;

    /// <summary>
    /// Per-axis contact report of the last collision resolution: requested vs. resolved
    /// displacement (projected on up/h1/h2), which axes were curtailed, whether the sweep path
    /// hit something, and the ground state as of the last <see cref="Update"/>. See
    /// <see cref="CharacterControllerContactReport"/> for the exact freshness and per-path
    /// semantics contract - additive and coexists with <see cref="LastRequestedDisplacement"/>,
    /// <see cref="LastActualDisplacement"/>, <see cref="LastCollisionHit"/> and
    /// <see cref="GroundCollider"/>, which it decomposes rather than replaces.
    /// </summary>
    public CharacterControllerContactReport LastContact => _lastContact;

    public Vector2 MoveIntent => _moveIntent;

    public CharacterControllerDebugSnapshot DebugSnapshot => new(
        ControlMode,
        MovementState,
        Velocity,
        MoveIntent,
        IsGrounded,
        GroundNormal,
        GroundCollider,
        GroundVelocity,
        GroundSlopeAngle,
        LastCollisionHit,
        LastRequestedDisplacement,
        LastActualDisplacement,
        MovementMode,
        WorldMoveIntent,
        Vector3.Dot(Velocity, ResolveUp()),
        IsDashing);

    public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults)
    {
        defaults.Apply(EntityPolicySet.DynamicTransformAnimated);
    }

    public event EventHandler JumpStarted;

    public event EventHandler<CharacterControllerGroundInfo> Landed;

    public event EventHandler<CharacterControllerGroundInfo> GroundChanged;

    public override CharacterControllerComponent Clone()
    {
        return new CharacterControllerComponent(this);
    }

    // The motion system drives a controller only while it is active (ADR-0256, ADR-0257).
    protected override void OnEnable()
    {
        base.OnEnable();
        Owner?.World?.CharacterMotion.Register(this);
    }

    protected override void OnDisable()
    {
        Owner?.World?.CharacterMotion.Unregister(this);
        base.OnDisable();
    }

    public override void Detach()
    {
        _externalMove = null;
        _sweepShape?.Dispose();
        _sweepShape = null;
        base.Detach();
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        // M2 reset contract: the displacement half of the contact report is zeroed at the ENTRY
        // of every Update, including every early-return path below - the ground half (last
        // resolved by a previous Update) is preserved.
        _lastContact = _lastContact.WithDisplacementReset();
        _segmentStepValid = false;

        if (elapsedTime <= 0f)
        {
            _lastRequestedDisplacement = Vector3.Zero;
            _lastActualDisplacement = Vector3.Zero;
            return;
        }

        if (ControlMode == CharacterControlMode.Disabled)
        {
            MovementState = CharacterMovementState.Disabled;
            _lastRequestedDisplacement = Vector3.Zero;
            _lastActualDisplacement = Vector3.Zero;
            return;
        }

        var rootComponent = Owner?.RootComponent;
        if (rootComponent == null)
        {
            _lastRequestedDisplacement = Vector3.Zero;
            _lastActualDisplacement = Vector3.Zero;
            return;
        }

        if (MovementMode == CharacterMovementMode.Flying)
        {
            UpdateFlying(rootComponent, elapsedTime);
            return;
        }

        ReportIgnoredGroundSelection();

        var headingField = ResolveHeadingField();
        if (headingField != null)
        {
            UpdateOnWalkMesh(rootComponent, headingField, elapsedTime);
            return;
        }

        var up = ResolveUp();
        var (h1, h2) = ResolveHorizontalAxes(up);

        _settings.Validate();
        UpdateTimedState(elapsedTime);
        TryStartDash();

        var velocity = Velocity;
        var inheritedGroundDisplacement = GetGroundDisplacement(elapsedTime);
        if (IsDashing)
        {
            ApplyDashVelocity(ref velocity, elapsedTime, up, h1, h2);
        }
        else
        {
            ApplyHorizontalVelocity(ref velocity, elapsedTime, up, h1, h2);
        }

        ApplyVerticalVelocity(ref velocity, elapsedTime, up);

        var footUpBeforeStep = ResolveFootUpCoordinate(rootComponent, up, h1, h2);

        // M2 composition rule: this step can resolve up to two displacements (inherited ground
        // displacement, then velocity-driven displacement) - the contact report's curtailed-axis
        // flags and sweep-hit indicator are the OR of both calls, exactly like
        // LastRequestedDisplacement/LastActualDisplacement publish their SUM rather than only the
        // second call.
        //
        // ADR-0047: the obstacle published for an axis is the one of the velocity call when that call shortened
        // the axis, otherwise the one of the ground call (a moving ground is not covered by a test: the Alundra
        // port has none).
        bool h1Curtailed = false;
        bool h2Curtailed = false;
        bool sweepHit = false;
        Entity h1Obstacle = null;
        Entity h2Obstacle = null;

        var actualGroundDisplacement = Vector3.Zero;
        if (inheritedGroundDisplacement.LengthSquared() > MinMoveDistanceSquared)
        {
            actualGroundDisplacement = MoveWithCollisions(rootComponent, inheritedGroundDisplacement, up, h1, h2, out var groundH1Curtailed, out var groundH2Curtailed, out var groundSweepHit, out var groundH1Obstacle, out var groundH2Obstacle);
            h1Curtailed |= groundH1Curtailed;
            h2Curtailed |= groundH2Curtailed;
            sweepHit |= groundSweepHit;
            h1Obstacle = groundH1Obstacle;
            h2Obstacle = groundH2Obstacle;
        }

        var requestedDisplacement = velocity * elapsedTime;
        if (IsVerticalOwnedExternally)
        {
            // The up-axis component is excluded so a residual vertical velocity (e.g. after a
            // step's recomputation below, an external SetVerticalVelocity call, or a restored
            // snapshot) can never produce engine-side vertical motion while the owner is external.
            requestedDisplacement -= up * Vector3.Dot(requestedDisplacement, up);
        }

        bool appliedRequestedDisplacement = requestedDisplacement.LengthSquared() > MinMoveDistanceSquared;
        var actualDisplacement = Vector3.Zero;
        if (appliedRequestedDisplacement)
        {
            actualDisplacement = MoveWithCollisions(rootComponent, requestedDisplacement, up, h1, h2, out var velocityH1Curtailed, out var velocityH2Curtailed, out var velocitySweepHit, out var velocityH1Obstacle, out var velocityH2Obstacle);
            h1Curtailed |= velocityH1Curtailed;
            h2Curtailed |= velocityH2Curtailed;
            sweepHit |= velocitySweepHit;
            if (velocityH1Curtailed)
            {
                h1Obstacle = velocityH1Obstacle;
            }

            if (velocityH2Curtailed)
            {
                h2Obstacle = velocityH2Obstacle;
            }
        }

        _lastRequestedDisplacement = inheritedGroundDisplacement + requestedDisplacement;
        _lastActualDisplacement = actualGroundDisplacement + actualDisplacement;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(_lastRequestedDisplacement, up), Vector3.Dot(_lastRequestedDisplacement, h1), Vector3.Dot(_lastRequestedDisplacement, h2),
            Vector3.Dot(_lastActualDisplacement, up), Vector3.Dot(_lastActualDisplacement, h1), Vector3.Dot(_lastActualDisplacement, h2),
            h1Curtailed, h2Curtailed, sweepHit, h1Obstacle, h2Obstacle);

        if (elapsedTime > 0f && appliedRequestedDisplacement)
        {
            velocity = actualDisplacement / elapsedTime;
        }

        UpdateGround(rootComponent, ref velocity, up, h1, h2, footUpBeforeStep);

        Velocity = velocity;
        UpdatePostMovementTimers(elapsedTime);
    }

    private Vector3 GetGroundDisplacement(float elapsedTime)
    {
        if (elapsedTime <= 0f || !IsGrounded || _jumpRequested)
        {
            return Vector3.Zero;
        }

        return GroundVelocity * elapsedTime;
    }

    public void ValidateDependencies()
    {
        var owner = Owner;
        if (owner == null)
        {
            throw new InvalidOperationException("Character controller must be attached to an entity.");
        }

        if (owner.RootComponent == null)
        {
            throw new InvalidOperationException("Character controller requires an owner root component.");
        }

        var collisionComponent = owner.GetComponent<CollisionComponent>();
        if (collisionComponent == null || !TryFindCharacterFixture(collisionComponent, out _, out _))
        {
            throw new InvalidOperationException("Character controller requires a CollisionComponent with a box or capsule fixture on the owner entity.");
        }

        if (owner.World == null)
        {
            throw new InvalidOperationException("Character controller requires an owner world.");
        }

        if (owner.World.PhysicsWorld == null)
        {
            throw new InvalidOperationException("Character controller requires a physics world context.");
        }

        _settings.Validate();
    }

    public void SetMoveIntent(Vector2 direction)
    {
        SetMoveIntent(direction, MoveIntentSource.Other);
    }

    /// <summary>
    /// Sets the move intent and remembers where it comes from: in walk mesh mode, only an intent from
    /// <see cref="MoveIntentSource.Player"/> is turned by <see cref="CharacterControllerSettings.InputHeadingOffset"/>.
    /// </summary>
    public void SetMoveIntent(Vector2 direction, MoveIntentSource source)
    {
        _moveIntentUp = 0f;

        if (ControlMode == CharacterControlMode.Disabled)
        {
            _moveIntent = Vector2.Zero;
            _moveIntentSource = MoveIntentSource.Other;
            return;
        }

        _moveIntentSource = source;

        if (direction.LengthSquared() > 1f)
        {
            direction.Normalize();
        }

        _moveIntent = direction;
    }

    /// <summary>Requests a jump. Ignored while the control mode is <see cref="CharacterControlMode.Disabled"/> or the character flies.</summary>
    public void RequestJump()
    {
        if (ControlMode == CharacterControlMode.Disabled || MovementMode == CharacterMovementMode.Flying)
        {
            return;
        }

        _jumpRequested = true;
        _jumpBufferRemainingSeconds = Math.Max(0f, _settings.JumpBufferSeconds);
    }

    /// <summary>
    /// Requests a horizontal dash; a zero direction means the move intent, then the velocity. In flight, this is
    /// <see cref="RequestDash(Vector3)"/> with a horizontal direction.
    /// </summary>
    /// <returns>False when the dash is refused.</returns>
    public bool RequestDash(Vector2 direction)
    {
        if (MovementMode == CharacterMovementMode.Flying)
        {
            GetMotionAxes(out _, out var h1, out var h2);
            return RequestDash(h1 * direction.X - h2 * direction.Y);
        }

        if (!CanRequestDash())
        {
            return false;
        }

        if (direction.LengthSquared() <= 0f)
        {
            direction = _moveIntent;
        }

        if (direction.LengthSquared() <= 0f)
        {
            direction = new Vector2(Velocity.X, -Velocity.Z);
        }

        if (direction.LengthSquared() <= 0f)
        {
            return false;
        }

        if (direction.LengthSquared() > 1f)
        {
            direction.Normalize();
        }

        _dashRequested = true;
        _dashRequestedDirection = direction;
        return true;
    }

    /// <summary>Stops the character at once: velocity, move intent, jump and dash are cleared. The movement mode is kept: a flying character hovers.</summary>
    public void Stop()
    {
        _moveIntent = Vector2.Zero;
        _moveIntentUp = 0f;
        _moveIntentSource = MoveIntentSource.Other;
        _jumpRequested = false;
        _jumpBufferRemainingSeconds = 0f;
        _coyoteTimeRemainingSeconds = 0f;
        _dashRequested = false;
        _dashRequestedDirection = Vector2.Zero;
        _dashRequestedDirectionUp = 0f;
        _dashDirection = Vector2.Zero;
        _dashDirectionUp = 0f;
        _flyingContactNormal = Vector3.Zero;
        _dashRemainingSeconds = 0f;
        _dashCooldownRemainingSeconds = 0f;
        Velocity = Vector3.Zero;
        _lastRequestedDisplacement = Vector3.Zero;
        _lastActualDisplacement = Vector3.Zero;
        _lastContact = default;
        _externalVerticalDisplacement = 0f;
    }

    public Vector3 Move(Vector3 requestedDisplacement)
    {
        // M2 reset contract: same as Update - the displacement half is zeroed at entry, on every
        // early-return path, keeping the ground half (last resolved by Update, unaffected by
        // Move) unchanged.
        _lastContact = _lastContact.WithDisplacementReset();

        var flying = MovementMode == CharacterMovementMode.Flying;
        if (ControlMode == CharacterControlMode.Disabled || (!flying && requestedDisplacement.LengthSquared() <= MinMoveDistanceSquared))
        {
            _lastRequestedDisplacement = requestedDisplacement;
            _lastActualDisplacement = Vector3.Zero;
            return Vector3.Zero;
        }

        var rootComponent = Owner?.RootComponent;
        if (rootComponent == null)
        {
            _lastRequestedDisplacement = requestedDisplacement;
            _lastActualDisplacement = Vector3.Zero;
            return Vector3.Zero;
        }

        _settings.Validate();
        var up = ResolveUp();
        var (h1, h2) = ResolveHorizontalAxes(up);
        if (flying)
        {
            var unusedVelocity = Vector3.Zero;
            var flightContactNormal = _flyingContactNormal;
            var flownDisplacement = MoveFlying(rootComponent, requestedDisplacement, ref unusedVelocity, up, h1, h2);
            if (_flyingContactNormal == Vector3.Zero)
            {
                // This move did not push: the contact of the flight itself is still to be looked for.
                _flyingContactNormal = flightContactNormal;
            }

            return flownDisplacement;
        }

        var actualDisplacement = MoveWithCollisions(rootComponent, requestedDisplacement, up, h1, h2, out var h1Curtailed, out var h2Curtailed, out var sweepHit, out var h1Obstacle, out var h2Obstacle);
        _lastRequestedDisplacement = requestedDisplacement;
        _lastActualDisplacement = actualDisplacement;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(requestedDisplacement, up), Vector3.Dot(requestedDisplacement, h1), Vector3.Dot(requestedDisplacement, h2),
            Vector3.Dot(actualDisplacement, up), Vector3.Dot(actualDisplacement, h1), Vector3.Dot(actualDisplacement, h2),
            h1Curtailed, h2Curtailed, sweepHit, h1Obstacle, h2Obstacle);
        return actualDisplacement;
    }

    /// <summary>
    /// Replaces the vertical component of the controller's velocity (the projection onto the
    /// resolved up axis, see <see cref="ResolveUp"/>) with <paramref name="velocityAlongUp"/>,
    /// leaving the two horizontal components strictly unchanged. No-op when <see cref="ControlMode"/>
    /// is <see cref="CharacterControlMode.Disabled"/> (same gate as <see cref="Move"/>).
    /// <para>
    /// Additive API: lets gameplay code apply an arbitrary signed vertical impulse (port target:
    /// Alundra opcode 0x1B "Fly") without touching ground-state bookkeeping directly. Liftoff for a
    /// positive impulse still comes from the existing upward-velocity gate at the head of
    /// <c>UpdateGround</c> on the next <see cref="Update"/>, exactly as it does for a jump.
    /// </para>
    /// <para>
    /// While <see cref="IsVerticalOwnedExternally"/> is true, the vertical component set here is
    /// no longer integrated into displacement by <see cref="Update"/>: it is still stored on
    /// <see cref="Velocity"/>, but the up-axis component of the velocity-driven displacement is
    /// excluded, and <c>ApplyVerticalVelocity</c> does not touch it either. Use
    /// <see cref="SetExternalVerticalDisplacement"/> to drive vertical motion instead.
    /// </para>
    /// </summary>
    public void SetVerticalVelocity(float velocityAlongUp)
    {
        if (ControlMode == CharacterControlMode.Disabled)
        {
            return;
        }

        var up = ResolveUp();
        Velocity = Velocity - up * Vector3.Dot(Velocity, up) + up * velocityAlongUp;
    }

    /// <summary>
    /// Declares this tick's vertical displacement along the resolved up axis (see
    /// <see cref="ResolveUp"/>), consumed by <see cref="Update"/> only while
    /// <see cref="IsVerticalOwnedExternally"/> is true. The value is LATCHED: it persists across
    /// every subsequent <see cref="Update"/> call - including render frames that carry no matching
    /// logic tick - until the next call to this method. <see cref="Update"/> never clears it.
    /// <para>
    /// <see cref="Stop"/> (and therefore <see cref="Teleport"/> and <see cref="SetControlMode"/>
    /// with <see cref="CharacterControlMode.Disabled"/>), the copy constructor, and
    /// <see cref="RestoreStateSnapshot"/> reset the latch to 0 - the same places that already wipe
    /// the rest of the motion state.
    /// </para>
    /// <para>
    /// Additive API: port target for Alundra's tick-quantized <c>ForceZ</c> for scripted NPCs,
    /// replacing a symbolic near-zero <c>SetVerticalVelocity</c> signal that only worked around
    /// <c>UpdateGround</c>'s upward-velocity gate.
    /// </para>
    /// </summary>
    public void SetExternalVerticalDisplacement(float displacementAlongUp)
    {
        _externalVerticalDisplacement = displacementAlongUp;
    }

    public CharacterControllerInputSnapshot CaptureInputSnapshot()
    {
        return new CharacterControllerInputSnapshot(
            _moveIntent,
            _jumpRequested,
            _dashRequested,
            _dashRequestedDirection,
            _moveIntentUp,
            _dashRequestedDirectionUp);
    }

    public void ApplyInputSnapshot(CharacterControllerInputSnapshot inputSnapshot)
    {
        SetMoveIntent(inputSnapshot.MoveIntent, MoveIntentSource.Player);
        GetMotionAxes(out var up, out var h1, out var h2);
        if (inputSnapshot.MoveIntentUp != 0f)
        {
            SetMoveIntent(WorldMoveIntent + up * inputSnapshot.MoveIntentUp, MoveIntentSource.Player);
        }

        if (inputSnapshot.JumpRequested)
        {
            RequestJump();
        }

        if (inputSnapshot.DashRequested)
        {
            if (inputSnapshot.DashDirectionUp != 0f)
            {
                RequestDash(h1 * inputSnapshot.DashDirection.X - h2 * inputSnapshot.DashDirection.Y + up * inputSnapshot.DashDirectionUp);
            }
            else
            {
                RequestDash(inputSnapshot.DashDirection);
            }
        }
    }

    public CharacterControllerStateSnapshot CaptureStateSnapshot()
    {
        var rootComponent = Owner?.RootComponent;

        return new CharacterControllerStateSnapshot(
            rootComponent?.Position ?? Vector3.Zero,
            rootComponent?.Orientation ?? Quaternion.Identity,
            ControlMode,
            MovementState,
            Velocity,
            _moveIntent,
            _jumpRequested,
            _jumpBufferRemainingSeconds,
            _coyoteTimeRemainingSeconds,
            _dashRequested,
            _dashRequestedDirection,
            _dashDirection,
            _dashRemainingSeconds,
            _dashCooldownRemainingSeconds,
            IsGrounded,
            GroundNormal,
            GroundSlopeAngle,
            _lastRequestedDisplacement,
            _lastActualDisplacement,
            _currentTriangleId,
            CurrentHeading,
            _moveIntentSource,
            MovementMode,
            _moveIntentUp,
            _dashRequestedDirectionUp,
            _dashDirectionUp,
            _flyingContactNormal);
    }

    public void RestoreStateSnapshot(CharacterControllerStateSnapshot stateSnapshot)
    {
        var rootComponent = Owner?.RootComponent;
        if (rootComponent != null)
        {
            rootComponent.Position = stateSnapshot.Position;
            rootComponent.Orientation = stateSnapshot.Orientation;
        }

        ControlMode = stateSnapshot.ControlMode;
        MovementMode = stateSnapshot.MovementMode;
        _flyingContactNormal = stateSnapshot.FlyingContactNormal;
        MovementState = stateSnapshot.MovementState;
        Velocity = stateSnapshot.Velocity;
        RestoreDirection(stateSnapshot.MoveIntent, stateSnapshot.MoveIntentUp, out _moveIntent, out _moveIntentUp);
        _moveIntentSource = stateSnapshot.MoveIntentSource;
        _jumpRequested = stateSnapshot.JumpRequested;
        _jumpBufferRemainingSeconds = Math.Max(0f, stateSnapshot.JumpBufferRemainingSeconds);
        _coyoteTimeRemainingSeconds = Math.Max(0f, stateSnapshot.CoyoteTimeRemainingSeconds);
        _dashRequested = stateSnapshot.DashRequested;
        RestoreDirection(stateSnapshot.DashRequestedDirection, stateSnapshot.DashRequestedDirectionUp, out _dashRequestedDirection, out _dashRequestedDirectionUp);
        RestoreDirection(stateSnapshot.DashDirection, stateSnapshot.DashDirectionUp, out _dashDirection, out _dashDirectionUp);
        _dashRemainingSeconds = Math.Max(0f, stateSnapshot.DashRemainingSeconds);
        _dashCooldownRemainingSeconds = Math.Max(0f, stateSnapshot.DashCooldownRemainingSeconds);
        _groundInfo = stateSnapshot.IsGrounded
            ? new CharacterControllerGroundInfo(true, NormalizeGroundNormal(stateSnapshot.GroundNormal, ResolveUp()), null, Math.Max(0f, stateSnapshot.GroundSlopeAngle))
            : CharacterControllerGroundInfo.None;
        _lastCollisionHit = default;
        _hasStepSupportHit = false;
        _stepSupportHit = default;
        _lastRequestedDisplacement = stateSnapshot.LastRequestedDisplacement;
        _lastActualDisplacement = stateSnapshot.LastActualDisplacement;
        _lastContact = default;
        _externalVerticalDisplacement = 0f;
        CurrentHeading = stateSnapshot.CurrentHeading;
        //  The region memberships are not part of the snapshot: they are rebuilt, with an entry, at the next evaluation.
        GroundRegionMemberships.Clear();
        AcquireWalkMeshTriangleAfterPlacement(stateSnapshot.CurrentTriangleId);
        _fieldTriangle = -1;
    }

    public void Teleport(Vector3 position)
    {
        Teleport(position, -1);
    }

    /// <summary>
    /// Triangle the controller stood on after its last move on a triangle field in
    /// <see cref="CharacterFieldMoveMode.TriangleMover"/> mode; -1 when unknown (ADR-0168).
    /// </summary>
    public int FieldTriangle => _fieldTriangle;

    public void SetControlMode(CharacterControlMode mode)
    {
        ControlMode = mode;

        if (ControlMode == CharacterControlMode.Disabled)
        {
            Stop();
            MovementState = CharacterMovementState.Disabled;
            return;
        }

        if (MovementState == CharacterMovementState.Disabled)
        {
            MovementState = MovementMode == CharacterMovementMode.Flying
                ? CharacterMovementState.Flying
                : IsGrounded ? CharacterMovementState.Grounded : CharacterMovementState.Falling;
        }
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        if (element["settings"] is JObject settingsElement)
        {
            Settings.Load(settingsElement);
        }

        SetMovementMode(CharacterControllerSettings.ReadMovementMode(element, "movement_mode", MovementMode));

        if (element.ContainsKey("control_mode"))
        {
            SetControlMode(element["control_mode"]!.GetEnum<CharacterControlMode>());
        }
    }

    protected bool ConsumeJumpRequest()
    {
        var result = _jumpRequested;
        _jumpRequested = false;
        _jumpBufferRemainingSeconds = 0f;
        return result;
    }

    protected void SetVelocity(Vector3 velocity)
    {
        Velocity = velocity;
    }

    protected void SetMovementState(CharacterMovementState movementState)
    {
        MovementState = movementState;
    }

    protected void SetLastCollisionHit(HitResult hitResult)
    {
        _lastCollisionHit = hitResult;
    }

    protected void MarkJumpStarted()
    {
        _jumpRequested = false;
        _jumpBufferRemainingSeconds = 0f;
        _coyoteTimeRemainingSeconds = 0f;
        MovementState = CharacterMovementState.Jumping;
        JumpStarted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Sets the resolved ground state. <paramref name="surfaceTag"/> feeds
    /// <see cref="LastContact"/>'s ground half (<see cref="CharacterControllerContactReport.GroundSurfaceTag"/>);
    /// it defaults to <c>null</c>, which is correct for every call site except the field-path
    /// ground resolution (<see cref="TryUpdateGroundFromField"/>), which passes the tag of the
    /// max-height footprint corner.
    /// </summary>
    protected void SetGroundInfo(CharacterControllerGroundInfo groundInfo, string surfaceTag = null)
    {
        var previousGroundInfo = _groundInfo;
        _groundInfo = groundInfo;
        _lastContact = _lastContact.WithGround(groundInfo.IsGrounded, groundInfo.Normal, surfaceTag, groundInfo.Collider);

        if (GroundHasChanged(previousGroundInfo, groundInfo))
        {
            GroundChanged?.Invoke(this, groundInfo);
        }

        if (!previousGroundInfo.IsGrounded && groundInfo.IsGrounded)
        {
            MovementState = CharacterMovementState.Grounded;
            Landed?.Invoke(this, groundInfo);
        }
    }

    /// <summary>
    /// Elevation axis the controller moves along: the owner world's simulation space policy, or
    /// Y-up when the controller has no world (matches the physics backend's native convention).
    /// </summary>
    private Vector3 ResolveUp()
    {
        return Owner?.World?.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up;
    }

    /// <summary>
    /// The two horizontal axes for <paramref name="up"/>, in X -&gt; Y -&gt; Z order (skipping
    /// <paramref name="up"/>'s own axis). For Y-up this is exactly (X, Z), the base's previous
    /// fixed-axis behaviour.
    /// </summary>
    private static (Vector3 H1, Vector3 H2) ResolveHorizontalAxes(Vector3 up)
    {
        var upAxis = AxisIndexOf(up);
        Span<int> horizontal = stackalloc int[2];
        var count = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            if (axis != upAxis)
            {
                horizontal[count++] = axis;
            }
        }

        return (AxisVector(horizontal[0]), AxisVector(horizontal[1]));
    }

    private static int AxisIndexOf(Vector3 up)
    {
        if (up == Vector3.UnitX || up == -Vector3.UnitX)
        {
            return 0;
        }

        if (up == Vector3.UnitZ || up == -Vector3.UnitZ)
        {
            return 2;
        }

        // Unknown/non-axis-aligned up: default to Y, matching the base policy and every known
        // simulation space policy that is not explicitly X or Z up.
        return 1;
    }

    internal static Vector3 AxisVector(int axis) => axis switch
    {
        0 => Vector3.UnitX,
        2 => Vector3.UnitZ,
        _ => Vector3.UnitY,
    };

    private void ApplyHorizontalVelocity(ref Vector3 velocity, float elapsedTime, Vector3 up, Vector3 h1, Vector3 h2)
    {
        var verticalComponent = Vector3.Dot(velocity, up);
        var horizontalVelocity = velocity - up * verticalComponent;
        var desiredHorizontalVelocity = GetDesiredHorizontalVelocity(h1, h2);
        var horizontalAcceleration = _moveIntent == Vector2.Zero ? _settings.Deceleration : _settings.Acceleration;

        horizontalVelocity = MoveTowards(horizontalVelocity, desiredHorizontalVelocity, horizontalAcceleration * elapsedTime);

        velocity = horizontalVelocity + up * verticalComponent;
    }

    private void ApplyDashVelocity(ref Vector3 velocity, float elapsedTime, Vector3 up, Vector3 h1, Vector3 h2)
    {
        var dashTime = Math.Min(elapsedTime, _dashRemainingSeconds);
        var dashScale = elapsedTime > 0f ? dashTime / elapsedTime : 0f;
        var dashVelocity = (h1 * _dashDirection.X - h2 * _dashDirection.Y) * _settings.DashSpeed * dashScale;
        var verticalComponent = Vector3.Dot(velocity, up);

        velocity = dashVelocity + up * verticalComponent;
        _dashRemainingSeconds = Math.Max(0f, _dashRemainingSeconds - elapsedTime);
        if (_dashRemainingSeconds <= 0f)
        {
            _dashDirection = Vector2.Zero;
            _dashCooldownRemainingSeconds = _settings.DashCooldownSeconds;
        }
    }

    private void ApplyVerticalVelocity(ref Vector3 velocity, float elapsedTime, Vector3 up)
    {
        if (IsVerticalOwnedExternally)
        {
            // No gravity, no vertical velocity integration, no grounded down-clamp: the owner
            // drives vertical motion via SetExternalVerticalDisplacement instead.
            return;
        }

        var vertical = Vector3.Dot(velocity, up);

        if (HasBufferedJump() && CanStartJump())
        {
            vertical = _settings.JumpSpeed;
            velocity = velocity - up * Vector3.Dot(velocity, up) + up * vertical;
            SetGroundInfo(CharacterControllerGroundInfo.None);
            MarkJumpStarted();
        }

        if (IsGrounded)
        {
            if (vertical < 0f)
            {
                velocity -= up * vertical;
            }

            MovementState = CharacterMovementState.Grounded;
            return;
        }

        vertical -= _settings.Gravity * elapsedTime;

        if (_settings.MaxFallSpeed > 0f && vertical < -_settings.MaxFallSpeed)
        {
            vertical = -_settings.MaxFallSpeed;
        }

        velocity = velocity - up * Vector3.Dot(velocity, up) + up * vertical;

        if (MovementState != CharacterMovementState.Jumping || vertical <= 0f)
        {
            MovementState = CharacterMovementState.Falling;
        }
    }

    private void UpdateTimedState(float elapsedTime)
    {
        if (_dashCooldownRemainingSeconds > 0f)
        {
            _dashCooldownRemainingSeconds = Math.Max(0f, _dashCooldownRemainingSeconds - elapsedTime);
        }

        if (IsGrounded)
        {
            _coyoteTimeRemainingSeconds = _settings.CoyoteTimeSeconds;
        }
    }

    private void UpdatePostMovementTimers(float elapsedTime)
    {
        if (!IsGrounded && _coyoteTimeRemainingSeconds > 0f)
        {
            _coyoteTimeRemainingSeconds = Math.Max(0f, _coyoteTimeRemainingSeconds - elapsedTime);
        }

        if (!_jumpRequested)
        {
            return;
        }

        if (_settings.JumpBufferSeconds <= 0f)
        {
            _jumpRequested = false;
            _jumpBufferRemainingSeconds = 0f;
            return;
        }

        _jumpBufferRemainingSeconds = Math.Max(0f, _jumpBufferRemainingSeconds - elapsedTime);
        if (_jumpBufferRemainingSeconds <= 0f)
        {
            _jumpRequested = false;
        }
    }

    private void TryStartDash()
    {
        if (!_dashRequested || IsDashing || _dashCooldownRemainingSeconds > 0f)
        {
            return;
        }

        _dashRequested = false;
        _dashDirection = _dashRequestedDirection;
        _dashDirectionUp = _dashRequestedDirectionUp;
        _dashRequestedDirection = Vector2.Zero;
        _dashRequestedDirectionUp = 0f;
        _dashRemainingSeconds = _settings.DashDurationSeconds;
    }

    private bool HasBufferedJump()
    {
        return _jumpRequested && (_settings.JumpBufferSeconds <= 0f || _jumpBufferRemainingSeconds > 0f);
    }

    private bool CanStartJump()
    {
        return IsGrounded || _coyoteTimeRemainingSeconds > 0f;
    }

    // A direction of the snapshot, brought back to length 1 when it is longer.
    private static void RestoreDirection(Vector2 horizontal, float vertical, out Vector2 restoredHorizontal, out float restoredVertical)
    {
        if (vertical == 0f)
        {
            if (horizontal.LengthSquared() > 1f)
            {
                horizontal.Normalize();
            }
        }
        else
        {
            var direction = new Vector3(horizontal, vertical);
            if (direction.LengthSquared() > 1f)
            {
                direction.Normalize();
                horizontal = new Vector2(direction.X, direction.Y);
                vertical = direction.Z;
            }
        }

        restoredHorizontal = horizontal;
        restoredVertical = vertical;
    }

    private static Vector3 NormalizeGroundNormal(Vector3 normal, Vector3 up)
    {
        if (normal.LengthSquared() <= 0f)
        {
            return up;
        }

        normal.Normalize();
        return normal;
    }

    /// <summary>Up-coordinate of the character's foot (bottom of its fixture), or the root's own
    /// up-coordinate when no character fixture can be resolved.</summary>
    private float ResolveFootUpCoordinate(SceneComponent rootComponent, Vector3 up, Vector3 h1, Vector3 h2)
    {
        if (TryResolveCollisionDependencies(out _, out var collisionComponent, out var fixture, out var isCapsule))
        {
            ResolveFootprint(rootComponent, collisionComponent, fixture, isCapsule, up, h1, h2, out var footUpOffset, out _);
            return Vector3.Dot(rootComponent.Position, up) + footUpOffset;
        }

        return Vector3.Dot(rootComponent.Position, up);
    }

    /// <summary>
    /// Horizontal footprint of the character's fixture: a world position whose component along
    /// <c>up</c> is zero (only its h1/h2 components are meaningful — combine with a probe's own
    /// up-coordinate to get a full 3d corner), plus the fixture's half-extents on each horizontal
    /// axis and the fixture kind (box footprint = 4 corners, capsule footprint = 4 radius points).
    /// </summary>
    private readonly struct CharacterFootprint
    {
        public CharacterFootprint(Vector3 footHorizontalCenter, float halfExtentH1, float halfExtentH2, bool isCapsule)
        {
            FootHorizontalCenter = footHorizontalCenter;
            HalfExtentH1 = halfExtentH1;
            HalfExtentH2 = halfExtentH2;
            IsCapsule = isCapsule;
        }

        public Vector3 FootHorizontalCenter { get; }

        public float HalfExtentH1 { get; }

        public float HalfExtentH2 { get; }

        public bool IsCapsule { get; }

        /// <summary>
        /// E3.c-bis: a collision box defined in 16.16 fixed point as
        /// <c>[Pos + Mod, Pos + Mod + size - 1/65536)</c>, where <c>Width = (size &lt;&lt; 16) - 1</c>,
        /// has a far edge on each axis that is
        /// exclusive by exactly one 16.16 fixed-point unit, at ANY magnitude, because fixed-point
        /// spacing is constant. Float32 spacing is not constant: it grows with magnitude (its ULP), so a
        /// fixed subtraction like <c>size - 1/65536f</c> is only exclusive near zero - at map coordinates
        /// up to roughly 928 px the float32 ULP is about 6.1e-5, larger than
        /// <c>1/65536f</c> (about 1.53e-5), and <c>928f - 1/65536f</c> rounds straight back to <c>928f</c>:
        /// the far edge silently becomes inclusive again. The faithful float translation of "one
        /// representable unit below the boundary" is one ULP below, via <see cref="MathF.BitDecrement"/> -
        /// and it must be applied to the FINAL far-corner coordinate, i.e. <c>centre + half-extent</c>,
        /// not to the half-extent before the addition: decrementing the half-extent first can be
        /// completely absorbed by the rounding of the later addition (the very same failure mode this
        /// fix exists to avoid), whereas decrementing the already-rounded sum always yields the exact
        /// float below it. This stays exclusive at any magnitude. Near corners (negative half-extent)
        /// are unchanged.
        /// </summary>
        public void GetCorners(Vector3 center, Vector3 h1, Vector3 h2, Span<(float H1, float H2)> corners)
        {
            var centerH1 = Vector3.Dot(center, h1);
            var centerH2 = Vector3.Dot(center, h2);

            var nearH1 = centerH1 - HalfExtentH1;
            var nearH2 = centerH2 - HalfExtentH2;
            var farH1 = MathF.BitDecrement(centerH1 + HalfExtentH1);
            var farH2 = MathF.BitDecrement(centerH2 + HalfExtentH2);

            if (IsCapsule)
            {
                corners[0] = (farH1, centerH2);
                corners[1] = (nearH1, centerH2);
                corners[2] = (centerH1, farH2);
                corners[3] = (centerH1, nearH2);
            }
            else
            {
                corners[0] = (farH1, farH2);
                corners[1] = (farH1, nearH2);
                corners[2] = (nearH1, farH2);
                corners[3] = (nearH1, nearH2);
            }
        }
    }

    /// <summary>
    /// Resolves the character's footprint from its collider fixture, expressed in the root's local
    /// space (fixture local position composed with the collision component's own offset from the
    /// root). Capsule: foot = center - Height/2, footprint = 4 points at Radius. Box: foot = center
    /// - half-extent along up, footprint = the 4 corners of the box (full fixture, not shrunk by
    /// skin width).
    /// </summary>
    private CharacterFootprint ResolveFootprint(
        SceneComponent rootComponent,
        CollisionComponent collisionComponent,
        ColliderFixture fixture,
        bool isCapsule,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        out float footUpOffset,
        out Vector3 fixtureOffsetFromRoot)
    {
        fixtureOffsetFromRoot = (collisionComponent.Position - rootComponent.Position) + fixture.LocalPosition;
        var worldFixtureCenter = rootComponent.Position + fixtureOffsetFromRoot;
        var horizontalCenter = worldFixtureCenter - up * Vector3.Dot(worldFixtureCenter, up);

        if (isCapsule)
        {
            var halfHeight = _settings.Height * 0.5f;
            footUpOffset = Vector3.Dot(fixtureOffsetFromRoot, up) - halfHeight;
            return new CharacterFootprint(horizontalCenter, _settings.Radius, _settings.Radius, true);
        }

        var box = (Box)fixture.Shape;
        var halfSize = box.Size * 0.5f;
        var halfExtentUp = Math.Abs(Vector3.Dot(halfSize, up));
        var halfExtentH1 = Math.Abs(Vector3.Dot(halfSize, h1));
        var halfExtentH2 = Math.Abs(Vector3.Dot(halfSize, h2));
        footUpOffset = Vector3.Dot(fixtureOffsetFromRoot, up) - halfExtentUp;
        return new CharacterFootprint(horizontalCenter, halfExtentH1, halfExtentH2, false);
    }

    /// <summary>
    /// Resolves <paramref name="requestedDisplacement"/> against field and sweep collisions.
    /// <paramref name="h1Curtailed"/>/<paramref name="h2Curtailed"/> are authoritative only for
    /// the field-based horizontal resolution (M2) - they are <c>false</c> whenever neither a field nor a
    /// movement obstacle probe is installed, i.e. on the pure sweep path, which has no per-axis notion of "blocked" and is
    /// reported instead by <paramref name="sweepHit"/> (whether any sweep iteration hit
    /// something). <paramref name="h1Obstacle"/>/<paramref name="h2Obstacle"/> (ADR-0047) are the dynamic
    /// obstacles that shortened each axis on that same field path, <c>null</c> otherwise.
    /// </summary>
    private Vector3 MoveWithCollisions(SceneComponent rootComponent, Vector3 requestedDisplacement, Vector3 up, Vector3 h1, Vector3 h2, out bool h1Curtailed, out bool h2Curtailed, out bool sweepHit, out Entity h1Obstacle, out Entity h2Obstacle)
    {
        _lastCollisionHit = default;
        _hasStepSupportHit = false;
        _stepSupportHit = default;
        h1Curtailed = false;
        h2Curtailed = false;
        sweepHit = false;
        h1Obstacle = null;
        h2Obstacle = null;

        if (requestedDisplacement.LengthSquared() <= MinMoveDistanceSquared
            || !TryResolveCollisionDependencies(out var physicsWorldContext, out var collisionComponent, out var fixture, out var isCapsule))
        {
            rootComponent.Position += requestedDisplacement;
            return requestedDisplacement;
        }

        var startPosition = rootComponent.Position;
        var fieldAdjustedDisplacement = ResolveHorizontalDisplacementAgainstField(
            Owner?.World?.CollisionField, rootComponent, collisionComponent, fixture, isCapsule, requestedDisplacement, up, h1, h2, out h1Curtailed, out h2Curtailed, out h1Obstacle, out h2Obstacle);

        var currentPosition = startPosition;
        var remainingDisplacement = fieldAdjustedDisplacement;
        var sweepShape = GetSweepShape(physicsWorldContext, fixture, isCapsule);

        for (var iteration = 0; iteration < MaxSweepIterations; iteration++)
        {
            if (remainingDisplacement.LengthSquared() <= MinMoveDistanceSquared)
            {
                break;
            }

            var targetPosition = currentPosition + remainingDisplacement;
            if (!Sweep(physicsWorldContext, sweepShape, currentPosition, targetPosition, collisionComponent, out var hitResult))
            {
                currentPosition = targetPosition;
                break;
            }

            _lastCollisionHit = hitResult;
            sweepHit = true;

            if (TryStepMove(physicsWorldContext, collisionComponent, sweepShape, currentPosition, remainingDisplacement, hitResult, up, out var steppedPosition, out var stepSupportHit))
            {
                currentPosition = steppedPosition;
                _hasStepSupportHit = true;
                _stepSupportHit = stepSupportHit;
                _lastCollisionHit = stepSupportHit;
                break;
            }

            var displacementLength = remainingDisplacement.Length();
            if (displacementLength <= 0f)
            {
                break;
            }

            var moveDirection = remainingDisplacement / displacementLength;
            var allowedDistance = Math.Max(0f, hitResult.HitFraction * displacementLength - _settings.SkinWidth);
            currentPosition += moveDirection * allowedDistance;

            var remainingFraction = MathHelper.Clamp(1f - hitResult.HitFraction, 0f, 1f);
            remainingDisplacement *= remainingFraction;
            Slide(ref remainingDisplacement, hitResult.Normal);
        }

        rootComponent.Position = currentPosition;
        return currentPosition - startPosition;
    }

    /// <summary>
    /// C5: resolves the horizontal (h1, h2) part of a requested displacement against
    /// <see cref="World.MovementObstacleProbe"/> then <paramref name="field"/> (the field of the world, null while flying), axis by axis
    /// (h1 then h2). An axis is blocked when the probe reports an obstacle at the candidate root
    /// (asked first: the entity before the cell, ADR-0047), or when any corner of the footprint at
    /// the candidate position has no ground, non-walkable ground, or ground higher than foot + step
    /// height on the field (when one is installed; with a probe alone, only the obstacle blocks).
    /// A blocked axis advances to the contact (ADR-0045): the farthest unblocked position along the
    /// step, found by <see cref="AdvanceBlockedAxisToContact"/>, with no margin on the grid; it is
    /// zero only when the entity already touches the obstacle. The next axis starts from the advanced
    /// position. Passes the displacement through unchanged when neither a field nor a probe is
    /// installed.
    /// <paramref name="h1Curtailed"/>/<paramref name="h2Curtailed"/> (M2) report that the requested
    /// step was shortened on that axis, whether what remains is zero or not, authoritative only
    /// here (the field path) - both are <c>false</c> when neither is installed.
    /// <paramref name="h1Obstacle"/>/<paramref name="h2Obstacle"/> name the obstacle of the last blocked
    /// test of that axis (<c>null</c> when the axis was not shortened or the field blocked last).
    /// </summary>
    private Vector3 ResolveHorizontalDisplacementAgainstField(
        ICollisionField field,
        SceneComponent rootComponent,
        CollisionComponent collisionComponent,
        ColliderFixture fixture,
        bool isCapsule,
        Vector3 requestedDisplacement,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        out bool h1Curtailed,
        out bool h2Curtailed,
        out Entity h1Obstacle,
        out Entity h2Obstacle)
    {
        h1Curtailed = false;
        h2Curtailed = false;
        h1Obstacle = null;
        h2Obstacle = null;

        var probe = Owner?.World?.MovementObstacleProbe;
        if (field == null && probe == null)
        {
            return requestedDisplacement;
        }

        var footprint = ResolveFootprint(rootComponent, collisionComponent, fixture, isCapsule, up, h1, h2, out var footUpOffset, out var fixtureOffsetFromRoot);
        var footUpCoordinate = Vector3.Dot(rootComponent.Position, up) + footUpOffset;
        var rootPosition = rootComponent.Position;

        // ADR-0168: in TriangleMover mode, the probe is still asked axis by axis, then the field
        // moves the circle once; the per-corner field test is skipped.
        var mover = ResolveTriangleMover(field, up);
        if (mover != null)
        {
            field = null;
        }

        var h1Amount = Vector3.Dot(requestedDisplacement, h1);
        var h2Amount = Vector3.Dot(requestedDisplacement, h2);
        var otherComponent = requestedDisplacement - h1 * h1Amount - h2 * h2Amount;

        var footHorizontalCenter = footprint.FootHorizontalCenter;

        if (h1Amount != 0f)
        {
            var candidateCenter = footHorizontalCenter + h1 * h1Amount;
            if (IsCandidateBlocked(probe, field, footprint, rootPosition + h1 * h1Amount, candidateCenter, footUpCoordinate, up, h1, h2, out var stepObstacle))
            {
                h1Amount = AdvanceBlockedAxisToContact(
                    probe, field, footprint, rootPosition, fixtureOffsetFromRoot, footUpCoordinate, up, h1, h2, h1, h1Amount, stepObstacle, out h1Obstacle);
                h1Curtailed = true;
                footHorizontalCenter = FootHorizontalCenterAt(rootPosition + h1 * h1Amount, fixtureOffsetFromRoot, up);
            }
            else
            {
                footHorizontalCenter = candidateCenter;
            }

            rootPosition += h1 * h1Amount;
        }

        if (h2Amount != 0f)
        {
            var candidateCenter = footHorizontalCenter + h2 * h2Amount;
            if (IsCandidateBlocked(probe, field, footprint, rootPosition + h2 * h2Amount, candidateCenter, footUpCoordinate, up, h1, h2, out var stepObstacle))
            {
                h2Amount = AdvanceBlockedAxisToContact(
                    probe, field, footprint, rootPosition, fixtureOffsetFromRoot, footUpCoordinate, up, h1, h2, h2, h2Amount, stepObstacle, out h2Obstacle);
                h2Curtailed = true;
            }
        }

        if (mover != null)
        {
            MoveOnTriangleField(mover, footprint.FootHorizontalCenter + up * footUpCoordinate, h1, h2, ref h1Amount, ref h2Amount, ref h1Curtailed, ref h2Curtailed);
        }

        return h1 * h1Amount + h2 * h2Amount + otherComponent;
    }

    /// <summary>
    /// The field to move on in <see cref="CharacterFieldMoveMode.TriangleMover"/> mode (ADR-0168):
    /// the world's field when the mode is set, the field offers <see cref="ITriangleFieldMover"/>, and
    /// its up axis is the controller's; <c>null</c> otherwise (footprint mode). Forgets the cached
    /// triangle when the field changes.
    /// </summary>
    /// <summary>
    /// ADR-0326: the triangle field whose floor nearest to the foot the footprint corners take, when
    /// <see cref="CharacterControllerSettings.FieldGroundSelection"/> is <see cref="CharacterFieldGroundSelection.NearestToFoot"/>,
    /// the mode is <see cref="CharacterFieldMoveMode.Footprint"/> and the field is a <see cref="TriangleMeshCollisionField"/>;
    /// <c>null</c> otherwise (the probe at or below one step height above the foot).
    /// </summary>
    private TriangleMeshCollisionField ResolveNearestFloorField(ICollisionField field)
        => _settings.FieldGroundSelection == CharacterFieldGroundSelection.NearestToFoot
            && _settings.FieldMoveMode == CharacterFieldMoveMode.Footprint
                ? field as TriangleMeshCollisionField
                : null;

    // ADR-0326: says once in the log that NearestToFoot has no effect with the mode or the field of the world.
    private void ReportIgnoredGroundSelection()
    {
        if (_groundSelectionNoticeLogged || _settings.FieldGroundSelection != CharacterFieldGroundSelection.NearestToFoot)
        {
            return;
        }

        var field = Owner?.World?.CollisionField;
        if (field == null || ResolveNearestFloorField(field) != null)
        {
            return;
        }

        _groundSelectionNoticeLogged = true;
        Logs.WriteWarning(
            $"CharacterControllerComponent '{Owner?.Name}': field ground selection {CharacterFieldGroundSelection.NearestToFoot} has no effect "
            + $"in field move mode {_settings.FieldMoveMode} with a {field.GetType().Name}; it needs the {CharacterFieldMoveMode.Footprint} mode "
            + $"and a {nameof(TriangleMeshCollisionField)}.");
    }

    private ITriangleFieldMover ResolveTriangleMover(ICollisionField field, Vector3 up)
    {
        var mover = _settings.FieldMoveMode == CharacterFieldMoveMode.TriangleMover
            && field is ITriangleFieldMover candidate
            && candidate.Up == up
                ? candidate
                : null;

        if (!ReferenceEquals(mover, _fieldTriangleOwner))
        {
            _fieldTriangleOwner = mover;
            _fieldTriangle = -1;
        }

        return mover;
    }

    /// <summary>
    /// ADR-0168: moves the circle of the controller radius from <paramref name="start"/> (foot centre)
    /// by the horizontal amounts, and replaces them with what the field allows. An axis is curtailed
    /// when the field changed its amount; off the field, both axes are curtailed to zero, as the
    /// footprint mode blocks a move without ground.
    /// </summary>
    private void MoveOnTriangleField(
        ITriangleFieldMover mover,
        Vector3 start,
        Vector3 h1,
        Vector3 h2,
        ref float h1Amount,
        ref float h2Amount,
        ref bool h1Curtailed,
        ref bool h2Curtailed)
    {
        var request = new TriangleFieldMoveRequest(
            start,
            start + h1 * h1Amount + h2 * h2Amount,
            _fieldTriangle,
            _settings.Radius,
            (byte)_settings.WalkabilityMask);
        var result = mover.Move(request);
        _fieldTriangle = result.TriangleIndex;

        switch (result.Status)
        {
            case TriangleFieldMoveStatus.Still:
            case TriangleFieldMoveStatus.Moved:
                return;

            case TriangleFieldMoveStatus.NotOnField:
                h1Curtailed |= h1Amount != 0f;
                h2Curtailed |= h2Amount != 0f;
                h1Amount = 0f;
                h2Amount = 0f;
                return;
        }

        var moved = result.Position - start;
        var movedH1 = Vector3.Dot(moved, h1);
        var movedH2 = Vector3.Dot(moved, h2);
        h1Curtailed |= MathF.Abs(movedH1 - h1Amount) > TriangleFieldCurtailTolerance;
        h2Curtailed |= MathF.Abs(movedH2 - h2Amount) > TriangleFieldCurtailTolerance;
        h1Amount = movedH1;
        h2Amount = movedH2;
    }

    /// <summary>
    /// Horizontal center of the footprint for a root at <paramref name="rootPosition"/>, computed as
    /// <see cref="ResolveFootprint"/> does: the fixture center (root + offset) without its up component.
    /// </summary>
    private static Vector3 FootHorizontalCenterAt(Vector3 rootPosition, Vector3 fixtureOffsetFromRoot, Vector3 up)
    {
        var worldFixtureCenter = rootPosition + fixtureOffsetFromRoot;
        return worldFixtureCenter - up * Vector3.Dot(worldFixtureCenter, up);
    }

    /// <summary>
    /// ADR-0045: the step <paramref name="amount"/> along <paramref name="axis"/> (h1 or h2) is blocked
    /// on the field; returns the largest tested amount of the same sign that is not, 0 when the entity
    /// already touches the obstacle. The search variable is the candidate position of the
    /// ROOT (<c>rootPosition + axis * amount * t</c>, the footprint center recomputed from it), not the
    /// center: the float spacing of the center differs from the root's, and a bisection on the center can
    /// end one or two ULP inside the wall. A pre-probe one ULP away tells an entity that pushes a wall
    /// from one that can still move, then <see cref="ContactBisectionIterations"/> fixed iterations narrow
    /// t in [0, 1] (exact while |amount| * 2^-24 stays under the ULP of the root coordinate). The returned
    /// amount is exactly the tested one, so root + amount falls back on the validated candidate bit for
    /// bit (for axis-aligned h1 and h2). No allocation.
    /// <para>
    /// ADR-0047: every test goes through <see cref="IsCandidateBlocked"/>, the probe candidate being the
    /// root the bisection already builds. <paramref name="obstacle"/> starts as
    /// <paramref name="stepObstacle"/> (the obstacle of the whole-step test) and is replaced only by the
    /// obstacle of one of this method's own blocked tests: at the end it is the obstacle of the last blocked
    /// test, <c>null</c> when that test was blocked by the field.
    /// </para>
    /// </summary>
    private float AdvanceBlockedAxisToContact(
        IMovementObstacleProbe probe,
        ICollisionField field,
        in CharacterFootprint footprint,
        Vector3 rootPosition,
        Vector3 fixtureOffsetFromRoot,
        float footUpCoordinate,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        Vector3 axis,
        float amount,
        Entity stepObstacle,
        out Entity obstacle)
    {
        obstacle = stepObstacle;

        var coordinate = Vector3.Dot(rootPosition, axis);
        var probeCoordinate = amount > 0f ? MathF.BitIncrement(coordinate) : MathF.BitDecrement(coordinate);
        var probeAmount = probeCoordinate - coordinate;
        var probeRoot = rootPosition + axis * probeAmount;
        if (IsCandidateBlocked(probe, field, footprint, probeRoot, FootHorizontalCenterAt(probeRoot, fixtureOffsetFromRoot, up), footUpCoordinate, up, h1, h2, out var probeObstacle))
        {
            obstacle = probeObstacle;
            return 0f;
        }

        var free = 0f;
        var blocked = 1f;
        for (var i = 0; i < ContactBisectionIterations; i++)
        {
            var middle = 0.5f * (free + blocked);
            var candidateRoot = rootPosition + axis * (amount * middle);
            var candidateCenter = FootHorizontalCenterAt(candidateRoot, fixtureOffsetFromRoot, up);
            if (IsCandidateBlocked(probe, field, footprint, candidateRoot, candidateCenter, footUpCoordinate, up, h1, h2, out var bisectionObstacle))
            {
                obstacle = bisectionObstacle;
                blocked = middle;
            }
            else
            {
                free = middle;
            }
        }

        if (free == 0f)
        {
            return probeAmount;
        }

        // Final check from the retained root: step back one ULP at a time, a few times at most (a guard for a
        // fixture whose offset does not follow the root exactly).
        var advance = amount * free;
        for (var i = 0; i < ContactRecheckStepBacks; i++)
        {
            var recheckRoot = rootPosition + axis * advance;
            var center = FootHorizontalCenterAt(recheckRoot, fixtureOffsetFromRoot, up);
            if (!IsCandidateBlocked(probe, field, footprint, recheckRoot, center, footUpCoordinate, up, h1, h2, out var recheckObstacle))
            {
                return advance;
            }

            obstacle = recheckObstacle;
            advance = advance > 0f ? MathF.BitDecrement(advance) : MathF.BitIncrement(advance);
        }

        return advance;
    }

    /// <summary>
    /// ADR-0047: whether the candidate position blocks the mover in the field stage. The probe (when installed) is
    /// asked first with the candidate ROOT, as the original game tests an entity before the terrain cell; the field
    /// (when installed) is asked second with <paramref name="candidateCenter"/>, the center each call site already
    /// computes. <paramref name="obstacle"/> is the probe's obstacle when it blocked, <c>null</c> otherwise (free, or
    /// blocked by the field). Without a probe this is exactly <see cref="IsHorizontalMoveBlocked"/>. No allocation.
    /// </summary>
    private bool IsCandidateBlocked(
        IMovementObstacleProbe probe,
        ICollisionField field,
        in CharacterFootprint footprint,
        Vector3 candidateRoot,
        Vector3 candidateCenter,
        float footUpCoordinate,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        out Entity obstacle)
    {
        if (probe != null && probe.TryFindObstacle(Owner, candidateRoot, out obstacle))
        {
            return true;
        }

        obstacle = null;
        return field != null && IsHorizontalMoveBlocked(field, footprint, candidateCenter, footUpCoordinate, up, h1, h2);
    }

    private bool IsHorizontalMoveBlocked(
        ICollisionField field,
        in CharacterFootprint footprint,
        Vector3 candidateFootHorizontalCenter,
        float footUpCoordinate,
        Vector3 up,
        Vector3 h1,
        Vector3 h2)
    {
        Span<(float H1, float H2)> corners = stackalloc (float, float)[4];
        footprint.GetCorners(candidateFootHorizontalCenter, h1, h2, corners);

        // ADR-0326: with NearestToFoot, each corner takes the floor nearest to the foot, at most one step above it.
        var nearestFloorField = ResolveNearestFloorField(field);
        var probeUpCoordinate = nearestFloorField != null ? footUpCoordinate : footUpCoordinate + _settings.StepHeight;

        for (var i = 0; i < corners.Length; i++)
        {
            var cornerPosition = h1 * corners[i].H1 + h2 * corners[i].H2 + up * probeUpCoordinate;
            GroundSample sample;
            var found = nearestFloorField != null
                ? nearestFloorField.TrySampleNearestGround(cornerPosition, _settings.StepHeight, float.MaxValue, _settings.WalkabilityMask, out sample)
                : field.TrySampleGround(cornerPosition, float.MaxValue, _settings.WalkabilityMask, out sample);

            if (!found)
            {
                return true;
            }

            if (!sample.IsWalkable)
            {
                return true;
            }

            if (sample.GroundHeight > footUpCoordinate + _settings.StepHeight)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryStepMove(
        IPhysicsWorld physicsWorldContext,
        CollisionComponent collisionComponent,
        PhysicsQueryShape sweepShape,
        Vector3 currentPosition,
        Vector3 remainingDisplacement,
        HitResult blockingHit,
        Vector3 up,
        out Vector3 steppedPosition,
        out HitResult stepSupportHit)
    {
        steppedPosition = currentPosition;
        stepSupportHit = default;

        if (_settings.StepHeight <= 0f || !IsGrounded)
        {
            return false;
        }

        var horizontalDisplacement = remainingDisplacement - up * Vector3.Dot(remainingDisplacement, up);
        if (horizontalDisplacement.LengthSquared() <= MinMoveDistanceSquared)
        {
            return false;
        }

        if (TryGetWalkableGround(blockingHit.Normal, up, out _))
        {
            return false;
        }

        var raisedPosition = currentPosition + up * _settings.StepHeight;
        if (Sweep(physicsWorldContext, sweepShape, currentPosition, raisedPosition, collisionComponent, out _))
        {
            return false;
        }

        var forwardPosition = raisedPosition + horizontalDisplacement;
        if (Sweep(physicsWorldContext, sweepShape, raisedPosition, forwardPosition, collisionComponent, out _))
        {
            return false;
        }

        var stepDownDistance = _settings.StepHeight + Math.Max(_settings.GroundSnapDistance, _settings.SkinWidth);
        var downTarget = forwardPosition - up * stepDownDistance;
        if (!Sweep(physicsWorldContext, sweepShape, forwardPosition, downTarget, collisionComponent, out stepSupportHit)
            || !TryGetWalkableGround(stepSupportHit.Normal, up, out _))
        {
            stepSupportHit = default;
            return false;
        }

        var supportDistance = Math.Max(0f, stepSupportHit.HitFraction * stepDownDistance - _settings.SkinWidth);
        steppedPosition = forwardPosition - up * supportDistance;
        return true;
    }

    private void UpdateGround(SceneComponent rootComponent, ref Vector3 velocity, Vector3 up, Vector3 h1, Vector3 h2, float footUpBeforeStep)
    {
        if (IsVerticalOwnedExternally && _externalVerticalDisplacement > 0f)
        {
            // A positive latched declaration means airborne. Evaluated before the
            // _hasStepSupportHit branch below (which would otherwise re-ground and return before
            // reaching this gate), and _hasStepSupportHit is deliberately left untouched here -
            // MoveWithCollisions already resets it on every call, and the owner relies on that
            // branch to keep following stairs on ticks where it does not declare a rise.
            SetGroundInfo(CharacterControllerGroundInfo.None);
            return;
        }

        if (_hasStepSupportHit && TryGetWalkableGround(_stepSupportHit.Normal, up, out var stepSlopeAngle))
        {
            _hasStepSupportHit = false;
            _lastCollisionHit = _stepSupportHit;
            velocity -= up * Vector3.Dot(velocity, up);
            SetGroundInfo(new CharacterControllerGroundInfo(true, _stepSupportHit.Normal, _stepSupportHit.Collider, stepSlopeAngle));
            return;
        }

        _hasStepSupportHit = false;

        if (Vector3.Dot(velocity, up) > 0f)
        {
            SetGroundInfo(CharacterControllerGroundInfo.None);
            return;
        }

        var field = Owner?.World?.CollisionField;
        if (field != null
            && TryResolveCollisionDependencies(out _, out var fieldCollisionComponent, out var fieldFixture, out var fieldIsCapsule))
        {
            if (TryUpdateGroundFromField(rootComponent, ref velocity, up, h1, h2, field, fieldCollisionComponent, fieldFixture, fieldIsCapsule, footUpBeforeStep))
            {
                return;
            }

            SetGroundInfo(CharacterControllerGroundInfo.None);
            if (MovementState != CharacterMovementState.Jumping || Vector3.Dot(velocity, up) <= 0f)
            {
                MovementState = CharacterMovementState.Falling;
            }

            return;
        }

        if (_settings.GroundSnapDistance <= 0f
            || !TryResolveCollisionDependencies(out var physicsWorldContext, out var collisionComponent, out var fixture, out var isCapsule))
        {
            return;
        }

        var sweepShape = GetSweepShape(physicsWorldContext, fixture, isCapsule);
        var startPosition = rootComponent.Position;
        var targetPosition = startPosition - up * _settings.GroundSnapDistance;

        if (!Sweep(physicsWorldContext, sweepShape, startPosition, targetPosition, collisionComponent, out var hitResult)
            || !TryGetWalkableGround(hitResult.Normal, up, out var slopeAngle))
        {
            SetGroundInfo(CharacterControllerGroundInfo.None);
            if (MovementState != CharacterMovementState.Jumping || Vector3.Dot(velocity, up) <= 0f)
            {
                MovementState = CharacterMovementState.Falling;
            }

            return;
        }

        var snapDistance = Math.Max(0f, hitResult.HitFraction * _settings.GroundSnapDistance - _settings.SkinWidth);
        if (snapDistance > 0f)
        {
            rootComponent.Position -= up * snapDistance;
        }

        if (Vector3.Dot(velocity, up) < 0f)
        {
            velocity -= up * Vector3.Dot(velocity, up);
        }

        SetGroundInfo(new CharacterControllerGroundInfo(true, hitResult.Normal, hitResult.Collider, slopeAngle));
    }

    /// <summary>
    /// C4: ground exclusively from <see cref="World.CollisionField"/>, replacing the sweep-based
    /// snap. The probe origin covers the tick's own vertical displacement (so a floor crossed
    /// entirely within one step is still found), and the ground found is accepted when it falls
    /// between (foot after step - GroundSnapDistance) and the probe origin.
    /// </summary>
    private bool TryUpdateGroundFromField(
        SceneComponent rootComponent,
        ref Vector3 velocity,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        ICollisionField field,
        CollisionComponent collisionComponent,
        ColliderFixture fixture,
        bool isCapsule,
        float footUpBeforeStep)
    {
        var footprint = ResolveFootprint(rootComponent, collisionComponent, fixture, isCapsule, up, h1, h2, out var footUpOffset, out _);
        var footUpAfterStep = Vector3.Dot(rootComponent.Position, up) + footUpOffset;

        var verticalDelta = Math.Abs(footUpAfterStep - footUpBeforeStep);
        var origin = footUpBeforeStep + Math.Max(_settings.StepHeight, verticalDelta);
        var maxDropDistance = (origin - footUpAfterStep) + _settings.GroundSnapDistance;

        bool found;
        float groundHeight;
        string groundSurfaceTag;

        if (ResolveTriangleMover(field, up) != null)
        {
            // ADR-0168: one sample under the centre of the circle.
            var centre = footprint.FootHorizontalCenter + up * origin;
            found = field.TrySampleGround(centre, maxDropDistance, _settings.WalkabilityMask, out var sample);
            groundHeight = sample.GroundHeight;
            groundSurfaceTag = sample.SurfaceTag;
        }
        else if (ResolveNearestFloorField(field) is { } nearestFloorField)
        {
            // ADR-0326: each corner takes the floor nearest to the foot after the step, at most one step above it; the band
            // below still applies.
            found = TryProbeFieldNearestGroundHeight(nearestFloorField, footprint, footUpAfterStep, up, h1, h2, out groundHeight, out groundSurfaceTag);
        }
        else
        {
            found = TryProbeFieldMaxGroundHeight(field, footprint, origin, up, h1, h2, maxDropDistance, out groundHeight, out groundSurfaceTag);
        }

        if (!found)
        {
            return false;
        }

        if (groundHeight < footUpAfterStep - _settings.GroundSnapDistance || groundHeight > origin)
        {
            return false;
        }

        var correction = groundHeight - footUpAfterStep;
        if (correction != 0f)
        {
            rootComponent.Position += up * correction;
        }

        if (Vector3.Dot(velocity, up) < 0f)
        {
            velocity -= up * Vector3.Dot(velocity, up);
        }

        SetGroundInfo(new CharacterControllerGroundInfo(true, up, null, 0f), groundSurfaceTag);
        return true;
    }

    /// <summary>
    /// Probes the 4-corner footprint for the maximum ground height, as before M2.
    /// <paramref name="maxGroundSurfaceTag"/> (M2) is the <see cref="GroundSample.SurfaceTag"/> of
    /// whichever corner produced <paramref name="maxGroundHeight"/> - the same explicit
    /// max-height-corner selection rule used for the height itself, so the two are always
    /// consistent with each other. The 4 corners may carry different tags.
    /// </summary>
    private bool TryProbeFieldMaxGroundHeight(
        ICollisionField field,
        in CharacterFootprint footprint,
        float probeUpCoordinate,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        float maxDropDistance,
        out float maxGroundHeight,
        out string maxGroundSurfaceTag)
    {
        Span<(float H1, float H2)> corners = stackalloc (float, float)[4];
        footprint.GetCorners(footprint.FootHorizontalCenter, h1, h2, corners);

        maxGroundHeight = 0f;
        maxGroundSurfaceTag = null;
        var found = false;

        for (var i = 0; i < corners.Length; i++)
        {
            var cornerPosition = h1 * corners[i].H1 + h2 * corners[i].H2 + up * probeUpCoordinate;

            if (!field.TrySampleGround(cornerPosition, maxDropDistance, _settings.WalkabilityMask, out var sample))
            {
                continue;
            }

            if (!found || sample.GroundHeight > maxGroundHeight)
            {
                maxGroundHeight = sample.GroundHeight;
                maxGroundSurfaceTag = sample.SurfaceTag;
            }

            found = true;
        }

        return found;
    }

    /// <summary>
    /// ADR-0326: probes the 4-corner footprint like <see cref="TryProbeFieldMaxGroundHeight"/>, each corner taking the floor
    /// nearest to <paramref name="footUpCoordinate"/>, at most <see cref="CharacterControllerSettings.StepHeight"/> above it and
    /// with no limit below; the highest corner wins, with its surface tag.
    /// </summary>
    private bool TryProbeFieldNearestGroundHeight(
        TriangleMeshCollisionField field,
        in CharacterFootprint footprint,
        float footUpCoordinate,
        Vector3 up,
        Vector3 h1,
        Vector3 h2,
        out float maxGroundHeight,
        out string maxGroundSurfaceTag)
    {
        Span<(float H1, float H2)> corners = stackalloc (float, float)[4];
        footprint.GetCorners(footprint.FootHorizontalCenter, h1, h2, corners);

        maxGroundHeight = 0f;
        maxGroundSurfaceTag = null;
        var found = false;

        for (var i = 0; i < corners.Length; i++)
        {
            var cornerPosition = h1 * corners[i].H1 + h2 * corners[i].H2 + up * footUpCoordinate;

            if (!field.TrySampleNearestGround(cornerPosition, _settings.StepHeight, float.MaxValue, _settings.WalkabilityMask, out var sample))
            {
                continue;
            }

            if (!found || sample.GroundHeight > maxGroundHeight)
            {
                maxGroundHeight = sample.GroundHeight;
                maxGroundSurfaceTag = sample.SurfaceTag;
            }

            found = true;
        }

        return found;
    }

    private bool TryResolveCollisionDependencies(
        out IPhysicsWorld physicsWorldContext,
        out CollisionComponent collisionComponent,
        out ColliderFixture fixture,
        out bool isCapsule)
    {
        physicsWorldContext = null;
        collisionComponent = null;
        fixture = null;
        isCapsule = false;

        var owner = Owner;
        if (owner?.World?.PhysicsWorld == null)
        {
            return false;
        }

        collisionComponent = owner.GetComponent<CollisionComponent>();
        if (collisionComponent == null || !TryFindCharacterFixture(collisionComponent, out fixture, out isCapsule))
        {
            collisionComponent = null;
            return false;
        }

        physicsWorldContext = owner.World.PhysicsWorld;
        return true;
    }

    /// <summary>Capsule fixture takes priority over a box fixture when the owner's
    /// <see cref="CollisionComponent"/> carries both.</summary>
    private static bool TryFindCharacterFixture(CollisionComponent collisionComponent, out ColliderFixture fixture, out bool isCapsule)
    {
        var fixtures = collisionComponent.Fixtures;
        ColliderFixture boxFixture = null;

        for (int i = 0; i < fixtures.Count; i++)
        {
            if (fixtures[i].Shape is Capsule)
            {
                fixture = fixtures[i];
                isCapsule = true;
                return true;
            }

            if (boxFixture == null && fixtures[i].Shape is Box)
            {
                boxFixture = fixtures[i];
            }
        }

        if (boxFixture != null)
        {
            fixture = boxFixture;
            isCapsule = false;
            return true;
        }

        fixture = null;
        isCapsule = false;
        return false;
    }

    /// <summary>
    /// Capsule fixture: unchanged, <see cref="CharacterControllerSettings.Radius"/>/<see cref="CharacterControllerSettings.Height"/>
    /// shrunk by skin width. Box fixture: the fixture's own size, shrunk by skin width on each face.
    /// </summary>
    private PhysicsQueryShape GetSweepShape(IPhysicsWorld physicsWorldContext, ColliderFixture fixture, bool isCapsule)
    {
        if (isCapsule)
        {
            var radius = Math.Max(MinSweepShapeSize, _settings.Radius - _settings.SkinWidth);
            var cylinderHeight = Math.Max(MinSweepShapeSize, _settings.Height - _settings.Radius * 2f);

            if (_sweepShape == null || _sweepShapeIsBox || radius != _sweepShapeRadius || cylinderHeight != _sweepShapeCylinderHeight)
            {
                _sweepShape?.Dispose();
                _sweepShape = physicsWorldContext.CreateQueryShape(new Capsule { Radius = radius, Length = cylinderHeight }, Vector3.One);
                _sweepShapeIsBox = false;
                _sweepShapeRadius = radius;
                _sweepShapeCylinderHeight = cylinderHeight;
            }

            return _sweepShape;
        }

        var box = (Box)fixture.Shape;
        var skin = _settings.SkinWidth * 2f;
        var size = new Vector3(
            Math.Max(MinSweepShapeSize, box.Size.X - skin),
            Math.Max(MinSweepShapeSize, box.Size.Y - skin),
            Math.Max(MinSweepShapeSize, box.Size.Z - skin));

        if (_sweepShape == null || !_sweepShapeIsBox || size != _sweepShapeBoxSize)
        {
            _sweepShape?.Dispose();
            _sweepShape = physicsWorldContext.CreateQueryShape(new Box { Size = size }, Vector3.One);
            _sweepShapeIsBox = true;
            _sweepShapeBoxSize = size;
        }

        return _sweepShape;
    }

    private bool Sweep(
        IPhysicsWorld physicsWorldContext,
        PhysicsQueryShape sweepShape,
        Vector3 startPosition,
        Vector3 targetPosition,
        CollisionComponent collisionComponent,
        out HitResult hitResult)
    {
        var from = Matrix.CreateTranslation(startPosition);
        var to = Matrix.CreateTranslation(targetPosition);
        return physicsWorldContext.ShapeSweep(
            sweepShape,
            from,
            to,
            out hitResult,
            _settings.GetSweepChannelMask(),
            _settings.HitTriggers,
            collisionComponent);
    }

    private bool TryGetWalkableGround(Vector3 normal, Vector3 up, out float slopeAngle)
    {
        slopeAngle = 90f;

        if (normal == Vector3.Zero)
        {
            return false;
        }

        normal.Normalize();
        var upDot = MathHelper.Clamp(Vector3.Dot(normal, up), -1f, 1f);
        slopeAngle = MathHelper.ToDegrees(MathF.Acos(upDot));
        return slopeAngle <= _settings.MaxSlopeAngle;
    }

    private static void Slide(ref Vector3 displacement, Vector3 normal)
    {
        if (normal == Vector3.Zero)
        {
            displacement = Vector3.Zero;
            return;
        }

        normal.Normalize();
        var intoNormal = Vector3.Dot(displacement, normal);
        if (intoNormal < 0f)
        {
            displacement -= normal * intoNormal;
        }
    }

    private Vector3 GetDesiredHorizontalVelocity(Vector3 h1, Vector3 h2)
    {
        return (h1 * _moveIntent.X - h2 * _moveIntent.Y) * _settings.MaxHorizontalSpeed;
    }

    private static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDelta)
    {
        var difference = target - current;
        var distanceSquared = difference.LengthSquared();

        if (distanceSquared == 0f || maxDelta <= 0f)
        {
            return current;
        }

        var maxDeltaSquared = maxDelta * maxDelta;
        if (distanceSquared <= maxDeltaSquared)
        {
            return target;
        }

        difference.Normalize();
        return current + difference * maxDelta;
    }

    private SceneComponent ResolveRootComponent()
    {
        var owner = Owner;
        if (owner == null)
        {
            throw new InvalidOperationException("Character controller must be attached to an entity.");
        }

        if (owner.RootComponent == null)
        {
            throw new InvalidOperationException("Character controller requires an owner root component.");
        }

        return owner.RootComponent;
    }

    private static bool GroundHasChanged(CharacterControllerGroundInfo previousGroundInfo, CharacterControllerGroundInfo groundInfo)
    {
        return previousGroundInfo.IsGrounded != groundInfo.IsGrounded
               || !ReferenceEquals(previousGroundInfo.Collider, groundInfo.Collider)
               || previousGroundInfo.Normal != groundInfo.Normal;
    }
}