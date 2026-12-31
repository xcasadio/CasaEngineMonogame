using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>Steering gives the same velocity and wander whatever the update rate (ADR-0589).</summary>
public sealed class SteeringRateTests
{
    private sealed class ConstantForce : SteeringBehaviorRuntime
    {
        public ConstantForce() : base("constant")
        {
        }

        protected override Vector3 Calculate(SteeringAgentKinematics kinematics, SteeringAgentComponent agent, float elapsedTime) => new(2f, 0f, 0f);

        public override SteeringBehaviorRuntime Clone() => new ConstantForce();
    }

    private sealed class CountingRandom : Random
    {
        public CountingRandom() : base(1234)
        {
        }

        public int Calls { get; private set; }

        public override double NextDouble()
        {
            Calls++;
            return base.NextDouble();
        }
    }

    // One draw of the wander direction takes two numbers, after the one of the constructor.
    private static int WanderDraws(int updatesPerSecond, float seconds)
    {
        var random = new CountingRandom();
        var (agent, _) = CreateAgent();
        agent.RegisterBehavior(new WanderSteeringBehaviorRuntime(random));

        for (int update = 0; update < (int)(updatesPerSecond * seconds); update++)
        {
            agent.Update(1f / updatesPerSecond);
        }

        return (random.Calls - 1) / 2;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void TheWanderDirection_IsDrawnSixtyTimesPerSecond(int updatesPerSecond)
    {
        Assert.InRange(WanderDraws(updatesPerSecond, 1f), 59, 60);
    }

    [Fact]
    public void AVeryLongUpdate_DrawsFourTimesAtMost()
    {
        var random = new CountingRandom();
        var (agent, _) = CreateAgent();
        agent.RegisterBehavior(new WanderSteeringBehaviorRuntime(random));

        agent.Update(2f);
        Assert.Equal(1 + 4 * 2, random.Calls);

        // The time beyond the four draws is dropped.
        agent.Update(0f);
        Assert.Equal(1 + 4 * 2, random.Calls);
    }

    private static (SteeringAgentComponent Agent, PhysicsBaseComponent Body) CreateAgent()
    {
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var entity = new Entity { Name = "agent", RootComponent = body };
        var agent = new SteeringAgentComponent();
        agent.Settings.MaxForce = 10f;
        agent.Settings.MaxSpeed = 1000f;
        entity.AddComponent(agent);
        return (agent, body);
    }

    private static float SpeedAfterHalfASecond(int updatesPerSecond)
    {
        var (agent, body) = CreateAgent();
        agent.RegisterBehavior(new ConstantForce());

        for (int update = 0; update < updatesPerSecond / 2; update++)
        {
            agent.Update(1f / updatesPerSecond);
            body.Velocity = agent.CurrentCommand.DesiredVelocity;
        }

        return body.Velocity.X;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AnAgentUnderAConstantForce_ReachesTheSameSpeedAtEveryRate(int updatesPerSecond)
    {
        // 2 per sixtieth of a second during half a second.
        Assert.Equal(60f, SpeedAfterHalfASecond(updatesPerSecond), 0.01f);
    }

    [Fact]
    public void AtSixtyUpdatesPerSecond_OneUpdateAddsTheForceOnce()
    {
        var (agent, _) = CreateAgent();
        agent.RegisterBehavior(new ConstantForce());

        agent.Update(1f / 60f);

        Assert.Equal(2f, agent.CurrentCommand.DesiredVelocity.X, 0.001f);
    }
}
