using CasaEngine.Core.Serialization;

using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class SteeringPhysicsBridgeComponent : EntityComponent, IWorldSystemDrivenComponent
{
    private const float ForceEpsilon = 0.0001f;
    private SteeringAgentComponent _agentComponent;
    private PhysicsBaseComponent _physicsComponent;
    private SceneComponent _sceneComponent;

    [SerializedProperty("auto_orient")]
    public bool AutoOrient { get; set; } = true;

    [SerializedProperty("minimum_facing_speed")]
    public float MinimumFacingSpeed { get; set; } = 0.05f;

    [SerializedProperty("idle_braking_factor")]
    public float IdleBrakingFactor { get; set; } = 1.0f;

    [SerializedProperty("minimum_linear_speed")]
    public float MinimumLinearSpeed { get; set; } = 0.01f;

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ResolveDependencies();
    }

    // The motion system drives this component only while it is active (ADR-0256, ADR-0257).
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

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ResolveDependencies();
    }

    public override void Update(float elapsedTime)
    {
        ResolveDependencies();

        if (_agentComponent == null || _physicsComponent == null)
        {
            return;
        }

        SteeringCommand command = _agentComponent.CurrentCommand;
        Vector3 desiredVelocity = command.OutputMode switch
        {
            SteeringOutputMode.DesiredVelocity => command.DesiredVelocity.Truncate(_agentComponent.Settings.MaxSpeed),
            _ => ComputeVelocityFromForce(command.LinearForce, elapsedTime),
        };

        desiredVelocity.Z = 0.0f;

        // A kept command was already given to the body: writing it again would erase a velocity the game gave the body
        // since (a recoil, a hit). In the force mode the velocity is computed from the one of the body, at every update.
        if (command.OutputMode != SteeringOutputMode.DesiredVelocity || !_agentComponent.KeptItsCommand)
        {
            _physicsComponent.Velocity = desiredVelocity;
        }

        if (AutoOrient)
        {
            ApplyOrientation(command.DesiredFacing, desiredVelocity, elapsedTime);
        }

        _physicsComponent.AdvanceKinematic(elapsedTime);
    }

    public override EntityComponent Clone()
    {
        return new SteeringPhysicsBridgeComponent
        {
            AutoOrient = AutoOrient,
            MinimumFacingSpeed = MinimumFacingSpeed,
            IdleBrakingFactor = IdleBrakingFactor,
            MinimumLinearSpeed = MinimumLinearSpeed,
        };
    }

    private Vector3 ComputeVelocityFromForce(Vector3 force, float elapsedTime)
    {
        if (_agentComponent == null || _physicsComponent == null)
        {
            return Vector3.Zero;
        }

        float mass = MathF.Max(_agentComponent.Settings.Mass, 0.0001f);
        if (force.LengthSquared() <= ForceEpsilon)
        {
            // The factor is what remains of the velocity after one sixtieth of a second (ADR-0589).
            float remaining = MathF.Pow(Math.Clamp(IdleBrakingFactor, 0.0f, 1.0f), Math.Max(0.0f, elapsedTime) * 60.0f);
            Vector3 slowedVelocity = _physicsComponent.Velocity * remaining;
            slowedVelocity.Z = 0.0f;

            if (slowedVelocity.LengthSquared() <= MinimumLinearSpeed * MinimumLinearSpeed)
            {
                return Vector3.Zero;
            }

            return slowedVelocity;
        }

        Vector3 deltaVelocity = force / mass * elapsedTime;
        Vector3 velocity = (_physicsComponent.Velocity + deltaVelocity).Truncate(_agentComponent.Settings.MaxSpeed);
        velocity.Z = 0.0f;
        return velocity;
    }

    private void ApplyOrientation(Vector3 desiredFacing, Vector3 desiredVelocity, float elapsedTime)
    {
        if (_sceneComponent == null || _agentComponent == null)
        {
            return;
        }

        Vector2 desiredPlanarDirection = new(desiredVelocity.X, desiredVelocity.Y);
        if (desiredPlanarDirection.LengthSquared() <= MinimumFacingSpeed * MinimumFacingSpeed)
        {
            desiredPlanarDirection = new Vector2(desiredFacing.X, desiredFacing.Y);
        }

        if (desiredPlanarDirection.LengthSquared() <= MinimumFacingSpeed * MinimumFacingSpeed)
        {
            return;
        }

        desiredPlanarDirection.Normalize();

        Vector3 currentForward = _sceneComponent.WorldMatrixNoScale.Right;
        Vector2 currentPlanarDirection = new(currentForward.X, currentForward.Y);

        if (currentPlanarDirection.LengthSquared() <= float.Epsilon)
        {
            currentPlanarDirection = desiredPlanarDirection;
        }
        else
        {
            currentPlanarDirection.Normalize();
        }

        float currentAngle = MathF.Atan2(currentPlanarDirection.Y, currentPlanarDirection.X);
        float desiredAngle = MathF.Atan2(desiredPlanarDirection.Y, desiredPlanarDirection.X);
        float angleDelta = WrapAngle(desiredAngle - currentAngle);
        float maxStep = MathF.Max(0.0f, _agentComponent.Settings.MaxTurnRate) * elapsedTime;
        float appliedDelta = Math.Clamp(angleDelta, -maxStep, maxStep);

        _sceneComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, currentAngle + appliedDelta);
    }

    private void ResolveDependencies()
    {
        if (Owner == null)
        {
            _agentComponent = null;
            _physicsComponent = null;
            _sceneComponent = null;
            return;
        }

        _sceneComponent ??= Owner.RootComponent;
        _agentComponent ??= Owner.GetComponent<SteeringAgentComponent>();

        _physicsComponent ??= Owner.GetComponent<PhysicsBaseComponent>();
    }

    private static float WrapAngle(float angle)
    {
        while (angle > MathF.PI)
        {
            angle -= MathF.Tau;
        }

        while (angle < -MathF.PI)
        {
            angle += MathF.Tau;
        }

        return angle;
    }
}