using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

public readonly struct CharacterControllerLocomotionAnimationData
{
    private const float MovementEpsilon = 0.0001f;

    private CharacterControllerLocomotionAnimationData(
        CharacterControlMode controlMode,
        CharacterMovementState movementState,
        Vector3 velocity,
        Vector3 groundVelocity,
        Vector2 moveIntent,
        Vector3 moveDirection,
        float horizontalSpeed,
        float normalizedSpeed,
        bool isMoving,
        bool isStopping,
        bool isGrounded,
        bool isJumping,
        bool isFalling,
        bool isFlying = false,
        bool isDashing = false,
        float speed = 0f,
        float verticalSpeed = 0f)
    {
        IsFlying = isFlying;
        IsDashing = isDashing;
        Speed = speed;
        VerticalSpeed = verticalSpeed;
        ControlMode = controlMode;
        MovementState = movementState;
        Velocity = velocity;
        GroundVelocity = groundVelocity;
        MoveIntent = moveIntent;
        MoveDirection = moveDirection;
        HorizontalSpeed = horizontalSpeed;
        NormalizedSpeed = normalizedSpeed;
        IsMoving = isMoving;
        IsStopping = isStopping;
        IsGrounded = isGrounded;
        IsJumping = isJumping;
        IsFalling = isFalling;
    }

    public static CharacterControllerLocomotionAnimationData Empty { get; } = new(
        CharacterControlMode.Disabled,
        CharacterMovementState.Disabled,
        Vector3.Zero,
        Vector3.Zero,
        Vector2.Zero,
        Vector3.Zero,
        0f,
        0f,
        false,
        false,
        false,
        false,
        false);

    public CharacterControlMode ControlMode { get; }

    public CharacterMovementState MovementState { get; }

    public Vector3 Velocity { get; }

    public Vector3 GroundVelocity { get; }

    public Vector2 MoveIntent { get; }

    /// <summary>Unit direction of the movement, else of the intent, else zero: horizontal when walking, in three dimensions when flying.</summary>
    public Vector3 MoveDirection { get; }

    public float HorizontalSpeed { get; }

    /// <summary>Speed along the up axis: positive when the character rises.</summary>
    public float VerticalSpeed { get; }

    /// <summary>Length of <see cref="Velocity"/>.</summary>
    public float Speed { get; }

    /// <summary>
    /// From 0 to 1: <see cref="HorizontalSpeed"/> over the maximum horizontal speed when walking, <see cref="Speed"/> over the maximum
    /// flying speed when flying.
    /// </summary>
    public float NormalizedSpeed { get; }

    public bool IsMoving { get; }

    public bool IsStopping { get; }

    public bool IsGrounded { get; }

    public bool IsJumping { get; }

    public bool IsFalling { get; }

    /// <summary>Whether the character is in <see cref="CharacterMovementMode.Flying"/> mode.</summary>
    public bool IsFlying { get; }

    public bool IsDashing { get; }

    public static CharacterControllerLocomotionAnimationData From(CharacterControllerComponent controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        return From(controller.DebugSnapshot, controller.Settings.MaxHorizontalSpeed, controller.Settings.MaxFlyingSpeed);
    }

    public static CharacterControllerLocomotionAnimationData From(CharacterControllerDebugSnapshot snapshot, float maxHorizontalSpeed, float maxFlyingSpeed = 0f)
    {
        if (snapshot.MovementMode == CharacterMovementMode.Flying)
        {
            return FromFlight(snapshot, maxFlyingSpeed);
        }

        var horizontalVelocity = new Vector3(snapshot.Velocity.X, 0f, snapshot.Velocity.Z);
        var horizontalSpeed = horizontalVelocity.Length();
        var moveDirection = ResolveMoveDirection(horizontalVelocity, snapshot.MoveIntent);
        var normalizedSpeed = maxHorizontalSpeed <= MovementEpsilon
            ? 0f
            : Math.Clamp(horizontalSpeed / maxHorizontalSpeed, 0f, 1f);
        var hasMoveIntent = snapshot.MoveIntent.LengthSquared() > MovementEpsilon;
        var isMoving = horizontalSpeed > MovementEpsilon || hasMoveIntent;
        var isStopping = !hasMoveIntent && horizontalSpeed > MovementEpsilon;

        return new CharacterControllerLocomotionAnimationData(
            snapshot.ControlMode,
            snapshot.MovementState,
            snapshot.Velocity,
            snapshot.GroundVelocity,
            snapshot.MoveIntent,
            moveDirection,
            horizontalSpeed,
            normalizedSpeed,
            isMoving,
            isStopping,
            snapshot.IsGrounded,
            snapshot.MovementState == CharacterMovementState.Jumping,
            snapshot.MovementState == CharacterMovementState.Falling,
            false,
            snapshot.IsDashing,
            snapshot.Velocity.Length(),
            snapshot.VerticalSpeed);
    }

    private static CharacterControllerLocomotionAnimationData FromFlight(in CharacterControllerDebugSnapshot snapshot, float maxFlyingSpeed)
    {
        var speed = snapshot.Velocity.Length();
        var hasMoveIntent = snapshot.WorldMoveIntent.LengthSquared() > MovementEpsilon;
        var isMovingBySpeed = speed > MovementEpsilon;
        var direction = isMovingBySpeed ? snapshot.Velocity : hasMoveIntent ? snapshot.WorldMoveIntent : Vector3.Zero;
        if (direction != Vector3.Zero)
        {
            direction.Normalize();
        }

        return new CharacterControllerLocomotionAnimationData(
            snapshot.ControlMode,
            snapshot.MovementState,
            snapshot.Velocity,
            snapshot.GroundVelocity,
            snapshot.MoveIntent,
            direction,
            MathF.Sqrt(Math.Max(0f, speed * speed - snapshot.VerticalSpeed * snapshot.VerticalSpeed)),
            maxFlyingSpeed <= MovementEpsilon ? 0f : Math.Clamp(speed / maxFlyingSpeed, 0f, 1f),
            isMovingBySpeed || hasMoveIntent,
            !hasMoveIntent && isMovingBySpeed,
            snapshot.IsGrounded,
            false,
            false,
            true,
            snapshot.IsDashing,
            speed,
            snapshot.VerticalSpeed);
    }

    private static Vector3 ResolveMoveDirection(Vector3 horizontalVelocity, Vector2 moveIntent)
    {
        if (horizontalVelocity.LengthSquared() > MovementEpsilon)
        {
            horizontalVelocity.Normalize();
            return horizontalVelocity;
        }

        if (moveIntent.LengthSquared() <= MovementEpsilon)
        {
            return Vector3.Zero;
        }

        var direction = new Vector3(moveIntent.X, 0f, -moveIntent.Y);
        direction.Normalize();
        return direction;
    }
}