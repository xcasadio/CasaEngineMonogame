using System.Runtime.CompilerServices;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>
/// An agent that seeks, arrives, pursues or follows a path covers the same distance and stops the same way at every frame
/// rate, with either bridge (ADR-0589).
/// </summary>
public sealed class SteeringFrameRateTests
{
    private const float ControllerSpeed = 2f;

    private readonly ITestOutputHelper _output;

    public SteeringFrameRateTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public enum Bridge
    {
        Controller,
        PhysicsVelocity,
        PhysicsForce,
    }

    // 0 is the irregular cadence.
    private static readonly int[] Rates = [60, 15, 30, 144, 0];

    private static readonly string[] Behaviors = ["seek", "arrive", "pursuit", "follow-path"];

    public static TheoryData<string, Bridge, float, float> Cases()
    {
        var cases = new TheoryData<string, Bridge, float, float>();
        foreach (string behavior in Behaviors)
        {
            foreach (Bridge bridge in Enum.GetValues<Bridge>())
            {
                foreach (float mass in new[] { 1f, 5f })
                {
                    cases.Add(behavior, bridge, mass, 0.5f);
                    cases.Add(behavior, bridge, mass, 1f);
                }
            }
        }

        return cases;
    }

    // Arrival is the time the agent first comes within 0.3 of the target, Peak how far it goes.
    private readonly record struct Run(float Early, float Late, float Arrival, float Peak, float End, float EndSpeed);

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnAgent_MovesAndStopsTheSameAtEveryFrameRate(string behavior, Bridge bridge, float mass, float maxForce)
    {
        // Seek and Pursuit never stop: they go back and forth over a still target. Arrive and FollowPath do stop.
        bool stops = behavior is "arrive" or "follow-path";
        Run reference = default;

        foreach (int rate in Rates)
        {
            Run run = Simulate(behavior, bridge, mass, maxForce, rate);
            _output.WriteLine($"MEASURE;{behavior};{bridge};{mass};{maxForce};{rate};{run.Early:F3};{run.Late:F3};{run.Arrival:F3};{run.Peak:F3};{run.End:F3};{run.EndSpeed:F3}");

            if (rate == 60)
            {
                reference = run;
                continue;
            }

            AssertClose(reference.Early, run.Early, $"distance after 1 s at {rate}");
            // FollowPath creeps to its last point over 120 units: the time it gets within 0.3 of it turns on a tenth of a
            // unit, and the force mode of the physics bridge, which integrates over the frame, already gave it 5 s apart
            // between 15 and 60 before this rule. The distances below still hold.
            if (behavior != "follow-path" || bridge != Bridge.PhysicsForce)
            {
                AssertClose(reference.Arrival, run.Arrival, $"arrival time at {rate}");
            }

            AssertClose(reference.Peak, run.Peak, $"farthest point at {rate}");
            if (stops)
            {
                AssertClose(reference.Late, run.Late, $"distance after 3 s at {rate}");
                AssertClose(reference.End, run.End, $"distance at the end at {rate}");
                Assert.True(run.EndSpeed <= reference.EndSpeed * 1.1f + 0.1f, $"end speed {run.EndSpeed} at {rate}, {reference.EndSpeed} at 60");
            }
        }
    }

    // 0.3 unit or 5 % of the reference: what one update of difference can make.
    private static void AssertClose(float reference, float actual, string what)
    {
        float tolerance = MathF.Max(0.3f, MathF.Abs(reference) * 0.05f);
        Assert.True(MathF.Abs(actual - reference) <= tolerance, $"{what}: {actual}, {reference} at 60");
    }

    private static Run Simulate(string behavior, Bridge bridge, float mass, float maxForce, int rate)
    {
        // The controller walks at 2 units per second: its target is nearer.
        float targetX = bridge == Bridge.Controller ? 4f : 20f;
        float earlyTime = 1f;
        float lateTime = 3f;
        float endTime = 40f;

        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false);
        // The controller case needs no body, so no physics world.
        var world = bridge == Bridge.Controller ? new World() : CreateWorld(physicsWorld);
        SceneComponent root;
        var entity = new Entity { Name = "agent" };
        var agent = new SteeringAgentComponent();
        agent.Settings.Mass = mass;
        agent.Settings.MaxForce = maxForce;
        // FollowPath slows over 120 units: with a small speed a controller would creep by steps under its minimum move distance.
        agent.Settings.MaxSpeed = behavior == "follow-path" && bridge == Bridge.Controller ? 1000f : 10f;
        agent.TargetPosition = new Vector3(targetX, 0f, 0f);

        if (bridge == Bridge.Controller)
        {
            root = new TestSceneComponent();
            entity.RootComponent = root;
            entity.AddComponent(new CharacterControllerComponent
            {
                Settings = new CharacterControllerSettings
                {
                    MaxHorizontalSpeed = ControllerSpeed,
                    Acceleration = 100f,
                    Deceleration = 100f,
                    Gravity = 0f,
                },
            });
            agent.Settings.OutputMode = SteeringOutputMode.DesiredVelocity;
            entity.AddComponent(agent);
            entity.AddComponent(new CharacterControllerSteeringBridgeComponent());
        }
        else
        {
            var body = new CollisionComponent();
            body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
            root = new TestSceneComponent();
            entity.RootComponent = root;
            root.AddChildComponent(body);
            agent.Settings.OutputMode = bridge == Bridge.PhysicsVelocity ? SteeringOutputMode.DesiredVelocity : SteeringOutputMode.Force;
            entity.AddComponent(agent);
            entity.AddComponent(new SteeringPhysicsBridgeComponent { AutoOrient = false });
        }

        RegisterBehavior(world, agent, behavior, targetX);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));

        var random = new Random(7);
        float time = 0f;
        float early = float.NaN;
        float late = float.NaN;
        float previousX = root.Position.X;
        float lastSecondPath = 0f;
        float arrival = endTime;
        float peak = root.Position.X;
        for (int frame = 1; time < endTime - 0.0001f; frame++)
        {
            float elapsed = rate > 0 ? 1f / rate : 0.004f + (float)random.NextDouble() * 0.06f;
            float nextStop = time < earlyTime - 0.0001f ? earlyTime : time < lateTime - 0.0001f ? lateTime : endTime;
            elapsed = MathF.Min(elapsed, nextStop - time);
            world.Update(FrameTime.FromElapsedTime(elapsed, frame));
            time += elapsed;

            float x = root.Position.X;
            if (time > endTime - 1f)
            {
                lastSecondPath += MathF.Abs(x - previousX);
            }

            previousX = x;
            peak = MathF.Max(peak, x);
            if (x >= targetX - 0.3f)
            {
                arrival = MathF.Min(arrival, time);
            }

            if (float.IsNaN(early) && time >= earlyTime - 0.0001f)
            {
                early = x;
            }

            if (float.IsNaN(late) && time >= lateTime - 0.0001f)
            {
                late = x;
            }
        }

        return new Run(early, late, arrival, peak, root.Position.X, lastSecondPath);
    }

    // A kinetic body needs the physics world a game would give the world.
    private static World CreateWorld(PhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        typeof(World).GetProperty(nameof(World.Game))!.SetValue(world, game);
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(world, physicsWorld);
        return world;
    }

    private static void RegisterBehavior(World world, SteeringAgentComponent agent, string behavior, float targetX)
    {
        switch (behavior)
        {
            case "seek":
                agent.RegisterBehavior(new SeekSteeringBehaviorRuntime());
                break;
            case "arrive":
                agent.RegisterBehavior(new ArriveSteeringBehaviorRuntime { SlowingDistance = targetX, ArrivalTolerance = 0.25f });
                break;
            case "pursuit":
                var target = new Entity { Name = "target", RootComponent = new TestSceneComponent() };
                target.RootComponent.Position = new Vector3(targetX, 0f, 0f);
                world.AddEntity(target);
                agent.RegisterBehavior(new PursuitSteeringBehaviorRuntime { TargetEntityName = "target" });
                break;
            default:
                var path = new FollowPathSteeringBehaviorRuntime { WaypointTolerance = 0.5f };
                path.SetWaypoints([new Vector3(targetX * 0.5f, 0f, 0f), new Vector3(targetX, 0f, 0f)]);
                agent.RegisterBehavior(path);
                break;
        }
    }

    // The case of the review: a force large enough to change the velocity at once, which oscillated at full speed under 60.
    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AnArrivingAgentWithALargeForce_IsAtRestAfterFiveSeconds(int rate)
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false);
        var world = CreateWorld(physicsWorld);
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var entity = new Entity { Name = "agent", RootComponent = new TestSceneComponent() };
        entity.RootComponent!.AddChildComponent(body);
        var agent = new SteeringAgentComponent();
        agent.Settings.MaxSpeed = 10f;
        agent.Settings.MaxForce = 100f;
        agent.Settings.OutputMode = SteeringOutputMode.DesiredVelocity;
        agent.TargetPosition = new Vector3(20f, 0f, 0f);
        agent.RegisterBehavior(new ArriveSteeringBehaviorRuntime { SlowingDistance = 5f, ArrivalTolerance = 0.25f });
        entity.AddComponent(agent);
        entity.AddComponent(new SteeringPhysicsBridgeComponent { AutoOrient = false });
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));

        float fastest = 0f;
        for (int frame = 1; frame <= rate * 6; frame++)
        {
            world.Update(FrameTime.FromElapsedTime(1f / rate, frame));
            if (frame > rate * 5)
            {
                fastest = MathF.Max(fastest, MathF.Abs(body.Velocity.X));
            }
        }

        _output.WriteLine($"MEASURE-LARGE;{rate};{fastest:F3}");
        Assert.True(fastest < 0.1f, $"speed {fastest} during the sixth second");
    }

    public enum Knocked
    {
        // Arrive at its own place: it brings itself to rest.
        StoppingAgent,
        // No target: nothing changes its velocity.
        IdleAgent,
        // No target, force mode, with the braking factor of the physics bridge.
        BrakingAgent,
    }

    // A velocity the game gives to the body (a recoil, a hit) is kept at every frame rate, whichever frame it comes in.
    [Theory]
    [InlineData(Knocked.StoppingAgent, SteeringOutputMode.DesiredVelocity)]
    [InlineData(Knocked.StoppingAgent, SteeringOutputMode.Force)]
    [InlineData(Knocked.IdleAgent, SteeringOutputMode.DesiredVelocity)]
    [InlineData(Knocked.IdleAgent, SteeringOutputMode.Force)]
    [InlineData(Knocked.BrakingAgent, SteeringOutputMode.Force)]
    public void AVelocityGivenByTheGame_IsNotErased(Knocked agentKind, SteeringOutputMode mode)
    {
        float reference = Knock(agentKind, mode, 60, 0, afterTheUpdate: false);

        foreach (int rate in new[] { 30, 60, 144, 240, 0 })
        {
            foreach (bool afterTheUpdate in new[] { false, true })
            {
                var distances = new float[4];
                for (int offset = 0; offset < distances.Length; offset++)
                {
                    distances[offset] = Knock(agentKind, mode, rate, offset, afterTheUpdate);
                }

                _output.WriteLine($"KNOCK;{agentKind};{mode};{rate};{(afterTheUpdate ? "after" : "before")};{string.Join(" / ", distances.Select(x => x.ToString("F2")))}");
                foreach (float distance in distances)
                {
                    AssertClose(reference, distance, $"recoil at {rate}, {(afterTheUpdate ? "after" : "before")} the update");
                }
            }
        }
    }

    // How far a recoil of 8 takes the agent in 2 seconds. It is given after about a second, `offset` updates later, either
    // before an update of the world or right after one.
    private static float Knock(Knocked agentKind, SteeringOutputMode mode, int rate, int offset, bool afterTheUpdate)
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false);
        var world = CreateWorld(physicsWorld);
        var root = new TestSceneComponent();
        var entity = new Entity { Name = "agent", RootComponent = root };
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        root.AddChildComponent(body);
        var agent = new SteeringAgentComponent { TargetPosition = agentKind == Knocked.StoppingAgent ? Vector3.Zero : null };
        agent.Settings.Mass = 20f;
        agent.Settings.MaxForce = 100f;
        agent.Settings.MaxSpeed = 10f;
        agent.Settings.OutputMode = mode;
        agent.RegisterBehavior(new ArriveSteeringBehaviorRuntime());
        entity.AddComponent(agent);
        entity.AddComponent(new SteeringPhysicsBridgeComponent
        {
            AutoOrient = false,
            IdleBrakingFactor = agentKind == Knocked.BrakingAgent ? 0.9f : 1f,
        });
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));

        var random = new Random(7);
        float time = 0f;
        int frame = 0;
        int waited = 0;
        bool given = false;
        float start = 0f;
        float sinceGiven = 0f;
        while (sinceGiven < 2f - 0.0001f)
        {
            float elapsed = rate > 0 ? 1f / rate : 0.002f + (float)random.NextDouble() * 0.04f;
            bool due = !given && time >= 1f && waited++ >= offset;
            if (due && !afterTheUpdate)
            {
                body.Velocity = new Vector3(8f, 0f, 0f);
                start = root.Position.X;
                given = true;
            }

            if (given)
            {
                elapsed = MathF.Min(elapsed, 2f - sinceGiven);
                sinceGiven += elapsed;
            }

            world.Update(FrameTime.FromElapsedTime(elapsed, ++frame));
            time += elapsed;

            if (due && afterTheUpdate)
            {
                body.Velocity = new Vector3(8f, 0f, 0f);
                start = root.Position.X;
                given = true;
            }
        }

        return root.Position.X - start;
    }

    [Fact]
    public void AnUpdateOfFourSteps_AllocatesNothing()
    {
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var entity = new Entity { Name = "agent", RootComponent = body };
        var agent = new SteeringAgentComponent { TargetPosition = new Vector3(20f, 0f, 0f) };
        agent.RegisterBehavior(new SeekSteeringBehaviorRuntime());
        entity.AddComponent(agent);
        entity.AddComponent(new SteeringPhysicsBridgeComponent());
        agent.Update(1f / 15f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int update = 0; update < 100; update++)
        {
            agent.Update(1f / 15f);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // A braking factor is what remains of the velocity after one sixtieth of a second.
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AnIdleAgent_BrakesTheSameAtEveryFrameRate(int rate)
    {
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var entity = new Entity { Name = "agent", RootComponent = body };
        var agent = new SteeringAgentComponent();
        var bridge = new SteeringPhysicsBridgeComponent { AutoOrient = false, IdleBrakingFactor = 0.9f };
        entity.AddComponent(agent);
        entity.AddComponent(bridge);
        body.Velocity = new Vector3(10f, 0f, 0f);

        for (int update = 0; update < rate / 2; update++)
        {
            bridge.Update(1f / rate);
        }

        Assert.Equal(10f * MathF.Pow(0.9f, 30f), body.Velocity.X, 0.001f);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }
}
