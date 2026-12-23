using CasaEngine.Framework.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

public readonly struct CharacterControllerDebugSnapshot
{
    public CharacterControllerDebugSnapshot(
        CharacterControlMode controlMode,
        CharacterMovementState movementState,
        Vector3 velocity,
        Vector2 moveIntent,
        bool isGrounded,
        Vector3 groundNormal,
        PhysicsBaseComponent groundCollider,
        Vector3 groundVelocity,
        float groundSlopeAngle,
        HitResult lastCollisionHit,
        Vector3 lastRequestedDisplacement,
        Vector3 lastActualDisplacement,
        CharacterMovementMode movementMode = CharacterMovementMode.Walking,
        Vector3 worldMoveIntent = default,
        float verticalSpeed = 0f,
        bool isDashing = false)
    {
        MovementMode = movementMode;
        WorldMoveIntent = worldMoveIntent;
        VerticalSpeed = verticalSpeed;
        IsDashing = isDashing;
        ControlMode = controlMode;
        MovementState = movementState;
        Velocity = velocity;
        MoveIntent = moveIntent;
        IsGrounded = isGrounded;
        GroundNormal = groundNormal;
        GroundCollider = groundCollider;
        GroundVelocity = groundVelocity;
        GroundSlopeAngle = groundSlopeAngle;
        LastCollisionHit = lastCollisionHit;
        LastRequestedDisplacement = lastRequestedDisplacement;
        LastActualDisplacement = lastActualDisplacement;
    }

    public CharacterControlMode ControlMode { get; }

    public CharacterMovementMode MovementMode { get; }

    public CharacterMovementState MovementState { get; }

    public Vector3 Velocity { get; }

    /// <summary>Part of <see cref="Velocity"/> along the up axis of the controller.</summary>
    public float VerticalSpeed { get; }

    public bool IsDashing { get; }

    public Vector2 MoveIntent { get; }

    /// <summary>The move intent as a direction of the world (<see cref="CharacterControllerComponent.WorldMoveIntent"/>).</summary>
    public Vector3 WorldMoveIntent { get; }

    public bool IsGrounded { get; }

    public Vector3 GroundNormal { get; }

    public PhysicsBaseComponent GroundCollider { get; }

    public Vector3 GroundVelocity { get; }

    public float GroundSlopeAngle { get; }

    public HitResult LastCollisionHit { get; }

    public Vector3 LastRequestedDisplacement { get; }

    public Vector3 LastActualDisplacement { get; }
}