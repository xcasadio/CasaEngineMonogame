#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is overridden on purpose (a game's override)
using System.Collections;
using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0182 (task B5, group G4): the character motion system drives, and the steering index lists, only the components
/// that are active. The driven components register with the motion system in <c>OnEnable</c> and withdraw in
/// <c>OnDisable</c>; the obstacle and wall providers do the same with the steering index, and an agent tells the index and
/// the neighbourhood service that it became active or inactive. Neither system listens to the world any more.
/// </summary>
public sealed class MotionAndSteeringRegistrationTests
{
    private static readonly BoundingBox Everything = new(new Vector3(-1000f, -1000f, -1000f), new Vector3(1000f, 1000f, 1000f));

    private const float Step = 0.02f;

    /// <summary>A controller that counts the calls of the motion system (its real update needs a field and a body).</summary>
    private sealed class CountingController : CharacterControllerComponent
    {
        public int Updates { get; private set; }

        public override void Update(float elapsedTime)
        {
            Updates++;
        }

        public override CharacterControllerComponent Clone() => new CountingController();
    }

    private sealed class Rig
    {
        public World World { get; } = new();
        public int Frame { get; private set; }

        public void Enter(Entity entity)
        {
            World.AddEntity(entity);
            World.Update(FrameTime.FromElapsedTime(0f, ++Frame));
        }

        public void Tick(int frames = 1)
        {
            for (var i = 0; i < frames; i++)
            {
                World.Update(FrameTime.FromElapsedTime(Step, ++Frame));
            }
        }
    }

    private static Entity NewEntity(string name = "Entity") => new() { Name = name, RootComponent = new LightComponent() };

    private static Entity NewControlledEntity(out CountingController controller, string name = "Pawn")
    {
        var entity = NewEntity(name);
        controller = new CountingController();
        entity.AddComponent(controller);
        return entity;
    }

    /// <summary>How many times the motion system holds the component, over every list it keeps.</summary>
    private static int HeldByTheMotionSystem(World world, EntityComponent component)
    {
        var count = 0;
        foreach (var field in typeof(CharacterMotionSystem).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            if (field.GetValue(world.CharacterMotion) is IEnumerable items && field.FieldType.IsGenericType
                && field.FieldType.GetGenericTypeDefinition() == typeof(List<>)
                && field.FieldType.GetGenericArguments()[0].IsInstanceOfType(component))
            {
                count += items.Cast<object>().Count(item => ReferenceEquals(item, component));
            }
        }

        return count;
    }

    private static bool IsDriven(World world, EntityComponent component) => HeldByTheMotionSystem(world, component) > 0;

    // ---- the controller is driven while it is active ----

    [Fact]
    public void AControllerOfAnActiveEntity_IsDrivenByTheMotionSystem()
    {
        var rig = new Rig();
        var entity = NewControlledEntity(out var controller);

        rig.Enter(entity);
        rig.Tick(3);

        Assert.True(controller.IsActiveInWorld);
        Assert.Equal(1, HeldByTheMotionSystem(rig.World, controller));
        Assert.Equal(3, controller.Updates);
    }

    [Fact]
    public void AControllerAddedToAnActiveEntity_IsDriven()
    {
        var rig = new Rig();
        var entity = NewEntity();
        rig.Enter(entity);
        var controller = new CountingController();

        entity.AddComponent(controller);
        rig.Tick(2);

        Assert.True(controller.IsActiveInWorld);
        Assert.Equal(2, controller.Updates);
    }

    [Fact]
    public void AControllerOfADisabledEntity_IsNotDriven_AndIsDrivenOnceAgainWhenEnabled()
    {
        var rig = new Rig();
        var entity = NewControlledEntity(out var controller);
        rig.Enter(entity);
        rig.Tick();
        Assert.Equal(1, controller.Updates);

        entity.IsEnabled = false;
        rig.Tick(3);

        Assert.False(IsDriven(rig.World, controller));
        Assert.Equal(1, controller.Updates);

        entity.IsEnabled = true;
        rig.Tick(2);

        Assert.Equal(1, HeldByTheMotionSystem(rig.World, controller));
        Assert.Equal(3, controller.Updates);
    }

    [Fact]
    public void AControllerUnderADisabledParent_IsNotDriven_AndIsDrivenAgainWhenTheParentIsEnabled()
    {
        var rig = new Rig();
        var parent = NewEntity("Parent");
        var child = NewControlledEntity(out var controller, "Child");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.Tick();
        Assert.Equal(1, controller.Updates);

        parent.IsEnabled = false;
        rig.Tick(2);

        Assert.True(child.IsEnabled);
        Assert.False(IsDriven(rig.World, controller));
        Assert.Equal(1, controller.Updates);

        parent.IsEnabled = true;
        rig.Tick();

        Assert.Equal(1, HeldByTheMotionSystem(rig.World, controller));
        Assert.Equal(2, controller.Updates);
    }

    [Fact]
    public void AnEntityThatEntersDisabled_IsNotDrivenUntilItIsEnabled()
    {
        var rig = new Rig();
        var entity = NewControlledEntity(out var controller);
        entity.IsEnabled = false;

        rig.Enter(entity);
        rig.Tick(2);

        Assert.False(IsDriven(rig.World, controller));
        Assert.Equal(0, controller.Updates);

        entity.IsEnabled = true;
        rig.Tick();

        Assert.Equal(1, controller.Updates);
    }

    // ---- every path that takes the component out unregisters it ----

    public static TheoryData<string> ExitPaths => new()
    {
        "destroy",
        "world.RemoveEntity",
        "world.RemoveEntityImmediate",
        "world.ClearEntities",
        "world.Clear",
        "entity.RemoveComponent",
        "parent.RemoveChild",
    };

    [Theory]
    [MemberData(nameof(ExitPaths))]
    public void EveryExitPath_UnregistersTheController_AndToleratesTheSystemBeingClearedFirst(string path)
    {
        var rig = new Rig();
        var parent = NewEntity("Parent");
        var entity = NewControlledEntity(out var controller);
        parent.AddChild(entity);
        rig.Enter(parent);
        rig.Tick();
        Assert.True(IsDriven(rig.World, controller));

        // World.Clear clears the runtime systems before it takes the entities out, so the controller then unregisters
        // from an empty system: nothing throws, nothing is left.
        var exception = Record.Exception(() =>
        {
            switch (path)
            {
                case "destroy":
                    entity.Destroy();
                    rig.Tick();
                    break;
                case "world.RemoveEntity":
                    rig.World.RemoveEntity(parent);
                    rig.Tick();
                    break;
                case "world.RemoveEntityImmediate":
                    rig.World.RemoveEntityImmediate(parent);
                    break;
                case "world.ClearEntities":
                    rig.World.ClearEntities();
                    break;
                case "world.Clear":
                    rig.World.Clear();
                    break;
                case "entity.RemoveComponent":
                    entity.RemoveComponent(controller);
                    break;
                case "parent.RemoveChild":
                    parent.RemoveChild(entity);
                    break;
                default:
                    throw new ArgumentException(path);
            }
        });

        Assert.Null(exception);
        Assert.False(controller.IsActiveInWorld);
        Assert.Equal(0, HeldByTheMotionSystem(rig.World, controller));
        var updatesAfterTheExit = controller.Updates;
        rig.Tick(2);
        Assert.Equal(updatesAfterTheExit, controller.Updates);
    }

    [Fact]
    public void AnEntityAddedAfterAClear_IsDrivenAgain()
    {
        var rig = new Rig();
        rig.Enter(NewControlledEntity(out _));
        rig.World.Clear();

        var entity = NewControlledEntity(out var controller, "Again");
        rig.Enter(entity);
        rig.Tick();

        Assert.Equal(1, HeldByTheMotionSystem(rig.World, controller));
        Assert.Equal(1, controller.Updates);
    }

    // ---- every driven component registers and unregisters ----

    private static readonly string[] DrivenNames =
    [
        nameof(CharacterControllerComponent),
        nameof(CharacterControllerAnimationBridgeComponent),
        nameof(CharacterControllerMoveToDriverComponent),
        nameof(CharacterControllerRootMotionBridgeComponent),
        nameof(CharacterControllerNavigationDriverComponent),
        nameof(CharacterControllerSteeringBridgeComponent),
        nameof(NavigationAgentComponent),
        nameof(SteeringAgentComponent),
        nameof(SteeringPhysicsBridgeComponent),
    ];

    public static TheoryData<string> DrivenComponents
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var name in DrivenNames)
            {
                data.Add(name);
            }

            return data;
        }
    }

    private static EntityComponent CreateDriven(string name) => name switch
    {
        nameof(CharacterControllerComponent) => new CharacterControllerComponent(),
        nameof(CharacterControllerAnimationBridgeComponent) => new CharacterControllerAnimationBridgeComponent(),
        nameof(CharacterControllerMoveToDriverComponent) => new CharacterControllerMoveToDriverComponent(),
        nameof(CharacterControllerRootMotionBridgeComponent) => new CharacterControllerRootMotionBridgeComponent(),
        nameof(CharacterControllerNavigationDriverComponent) => new CharacterControllerNavigationDriverComponent(),
        nameof(CharacterControllerSteeringBridgeComponent) => new CharacterControllerSteeringBridgeComponent(),
        nameof(NavigationAgentComponent) => new NavigationAgentComponent(),
        nameof(SteeringAgentComponent) => new SteeringAgentComponent(),
        nameof(SteeringPhysicsBridgeComponent) => new SteeringPhysicsBridgeComponent(),
        _ => throw new ArgumentException(name),
    };

    [Fact]
    public void TheListOfDrivenComponentsIsTheListOfTheEngine()
    {
        var driven = typeof(EntityComponent).Assembly.GetTypes()
            .Where(type => typeof(IWorldSystemDrivenComponent).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
            .Select(type => type.Name)
            .OrderBy(name => name, StringComparer.Ordinal);

        Assert.Equal(DrivenNames.OrderBy(name => name, StringComparer.Ordinal), driven);
    }

    [Theory]
    [MemberData(nameof(DrivenComponents))]
    public void ADrivenComponent_RegistersWhenActive_WithdrawsWhenDisabled_AndRegistersOnceWhenEnabledAgain(string name)
    {
        var rig = new Rig();
        var entity = NewEntity();
        var component = CreateDriven(name);
        entity.AddComponent(component);

        Assert.False(IsDriven(rig.World, component));

        rig.Enter(entity);
        Assert.Equal(1, HeldByTheMotionSystem(rig.World, component));

        entity.IsEnabled = false;
        Assert.Equal(0, HeldByTheMotionSystem(rig.World, component));

        entity.IsEnabled = true;
        Assert.Equal(1, HeldByTheMotionSystem(rig.World, component));
    }

    [Theory]
    [MemberData(nameof(DrivenComponents))]
    public void ADrivenComponentOfAnEntityThatEntersDisabled_IsNotRegistered(string name)
    {
        var rig = new Rig();
        var entity = NewEntity();
        var component = CreateDriven(name);
        entity.AddComponent(component);
        entity.IsEnabled = false;

        rig.Enter(entity);

        Assert.Equal(0, HeldByTheMotionSystem(rig.World, component));
    }

    [Fact]
    public void RegisteringTwice_HoldsTheComponentOnce_AndWithdrawingAComponentThatIsNotThereDoesNothing()
    {
        var rig = new Rig();
        var entity = NewControlledEntity(out var controller);
        rig.Enter(entity);

        rig.World.CharacterMotion.Register(controller);
        rig.World.CharacterMotion.Register(controller);
        Assert.Equal(1, HeldByTheMotionSystem(rig.World, controller));

        rig.World.CharacterMotion.Unregister(controller);
        rig.World.CharacterMotion.Unregister(controller);
        Assert.Equal(0, HeldByTheMotionSystem(rig.World, controller));
    }

    // ---- a move-to request is not driven while its controller is inactive ----

    private static (Rig Rig, Entity Entity, CharacterControllerComponent Controller) NewMovingRig()
    {
        var rig = new Rig();
        var entity = NewEntity();
        var controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 10f,
                Acceleration = 1000f,
                Deceleration = 1000f,
                Gravity = 0f,
            },
        };
        entity.AddComponent(controller);
        rig.Enter(entity);
        return (rig, entity, controller);
    }

    [Fact]
    public void AMoveToRequest_WaitsWhileItsControllerIsInactive_AndGoesOnWhenItIsActiveAgain()
    {
        var (rig, entity, _) = NewMovingRig();
        var handle = rig.World.CharacterMotion.MoveTo(entity, new Vector3(1000f, 0f, 0f), CharacterMoveToOptions.Default);
        rig.Tick(5);
        var x = entity.RootComponent!.Position.X;
        Assert.True(x > 0f);

        entity.IsEnabled = false;
        rig.Tick(5);

        Assert.Equal(x, entity.RootComponent.Position.X);
        Assert.True(handle.IsActive);

        entity.IsEnabled = true;
        rig.Tick(5);

        Assert.True(entity.RootComponent.Position.X > x);
    }

    [Fact]
    public void AMoveToRequest_AlreadyAtItsDestination_IsNotCompletedWhileItsControllerIsInactive()
    {
        var (rig, entity, _) = NewMovingRig();
        var handle = rig.World.CharacterMotion.MoveTo(entity, entity.RootComponent!.Position, CharacterMoveToOptions.Default);
        entity.IsEnabled = false;

        rig.Tick(3);

        Assert.True(handle.IsActive);

        entity.IsEnabled = true;
        rig.Tick();

        Assert.False(handle.IsActive);
        Assert.True(handle.HasReachedDestination);
    }

    [Fact]
    public void AMoveToRequest_OfAnInactiveController_StillTimesOut()
    {
        var (rig, entity, _) = NewMovingRig();
        var options = CharacterMoveToOptions.Default;
        options.TimeoutSeconds = 0.1f;
        var handle = rig.World.CharacterMotion.MoveTo(entity, new Vector3(1000f, 0f, 0f), options);
        entity.IsEnabled = false;

        rig.Tick(10);

        Assert.False(handle.IsActive);
        Assert.True(handle.HasTimedOut);
    }

    [Fact]
    public void AMoveToRequest_OfAControllerThatLeftTheWorld_EndsAtTheNextUpdate()
    {
        var (rig, entity, _) = NewMovingRig();
        var handle = rig.World.CharacterMotion.MoveTo(entity, new Vector3(1000f, 0f, 0f), CharacterMoveToOptions.Default);
        rig.Tick();

        rig.World.RemoveEntityImmediate(entity);
        rig.Tick();

        Assert.False(handle.IsActive);
        Assert.True(handle.HasCompleted);
    }

    // ---- the steering index lists the active providers and agents only ----

    private static int CountObstacles(World world)
    {
        var results = new List<SteeringObstacleSnapshot>();
        world.SpatialServices.SteeringIndex.QueryObstacles(Everything, results, []);
        return results.Count;
    }

    private static int CountWalls(World world)
    {
        var results = new List<SteeringWallSnapshot>();
        world.SpatialServices.SteeringIndex.QueryWalls(Everything, results, []);
        return results.Count;
    }

    private static int CountNeighbors(World world)
    {
        var results = new List<SteeringNeighborSnapshot>();
        var asker = new Entity { Name = "Asker" };
        world.SpatialServices.SteeringIndex.QueryNeighbors(asker, Vector3.Zero, 500f, results, out _, out _, out _, out _);
        return results.Count;
    }

    public static TheoryData<string> SteeringKinds => new() { "obstacle", "wall", "agent" };

    private static EntityComponent CreateSteering(string kind) => kind switch
    {
        "obstacle" => new SteeringObstacleComponent { Radius = 10f },
        "wall" => new SteeringWallComponent { LocalStart = new Vector2(-10f, 0f), LocalEnd = new Vector2(10f, 0f) },
        _ => new SteeringAgentComponent(),
    };

    private static int CountIndexed(World world, string kind) => kind switch
    {
        "obstacle" => CountObstacles(world),
        "wall" => CountWalls(world),
        _ => CountNeighbors(world),
    };

    [Theory]
    [MemberData(nameof(SteeringKinds))]
    public void ASteeringComponentOfAnActiveEntity_IsInTheQueries(string kind)
    {
        var rig = new Rig();
        var entity = NewEntity();
        entity.AddComponent(CreateSteering(kind));

        rig.Enter(entity);

        Assert.Equal(1, CountIndexed(rig.World, kind));
    }

    [Theory]
    [MemberData(nameof(SteeringKinds))]
    public void ASteeringComponentAddedToAnActiveEntity_IsInTheQueries(string kind)
    {
        var rig = new Rig();
        var entity = NewEntity();
        rig.Enter(entity);

        entity.AddComponent(CreateSteering(kind));

        Assert.Equal(1, CountIndexed(rig.World, kind));
    }

    [Theory]
    [MemberData(nameof(SteeringKinds))]
    public void ADisabledSteeringComponent_IsNotInTheQueries_AndIsInThemOnceWhenEnabledAgain(string kind)
    {
        var rig = new Rig();
        var entity = NewEntity();
        entity.AddComponent(CreateSteering(kind));
        rig.Enter(entity);
        Assert.Equal(1, CountIndexed(rig.World, kind));

        entity.IsEnabled = false;
        Assert.Equal(0, CountIndexed(rig.World, kind));

        entity.IsEnabled = true;
        Assert.Equal(1, CountIndexed(rig.World, kind));
    }

    [Theory]
    [MemberData(nameof(SteeringKinds))]
    public void ASteeringComponentUnderADisabledParent_IsNotInTheQueries(string kind)
    {
        var rig = new Rig();
        var parent = NewEntity("Parent");
        var child = NewEntity("Child");
        child.AddComponent(CreateSteering(kind));
        parent.AddChild(child);
        rig.Enter(parent);

        // An agent is listed from the roots of the world only (as it always was), a provider wherever it is.
        var expected = kind == "agent" ? 0 : 1;
        Assert.Equal(expected, CountIndexed(rig.World, kind));

        parent.IsEnabled = false;
        Assert.Equal(0, CountIndexed(rig.World, kind));

        parent.IsEnabled = true;
        Assert.Equal(expected, CountIndexed(rig.World, kind));
    }

    [Theory]
    [MemberData(nameof(SteeringKinds))]
    public void ASteeringComponentOfAnEntityThatEntersDisabled_IsNotInTheQueries(string kind)
    {
        var rig = new Rig();
        var entity = NewEntity();
        entity.AddComponent(CreateSteering(kind));
        entity.IsEnabled = false;

        rig.Enter(entity);

        Assert.Equal(0, CountIndexed(rig.World, kind));
    }

    public static TheoryData<string, string> SteeringExits
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var kind in new[] { "obstacle", "wall", "agent" })
            {
                foreach (var path in new[] { "destroy", "world.RemoveEntityImmediate", "world.ClearEntities", "world.Clear", "entity.RemoveComponent" })
                {
                    data.Add(kind, path);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(SteeringExits))]
    public void EveryExitPath_TakesTheSteeringComponentOutOfTheQueries(string kind, string path)
    {
        var rig = new Rig();
        var entity = NewEntity();
        var component = CreateSteering(kind);
        entity.AddComponent(component);
        rig.Enter(entity);
        Assert.Equal(1, CountIndexed(rig.World, kind));

        var exception = Record.Exception(() =>
        {
            switch (path)
            {
                case "destroy":
                    entity.Destroy();
                    rig.Tick();
                    break;
                case "world.RemoveEntityImmediate":
                    rig.World.RemoveEntityImmediate(entity);
                    break;
                case "world.ClearEntities":
                    rig.World.ClearEntities();
                    break;
                case "world.Clear":
                    rig.World.Clear();
                    break;
                case "entity.RemoveComponent":
                    entity.RemoveComponent(component);
                    break;
                default:
                    throw new ArgumentException(path);
            }
        });

        Assert.Null(exception);
        Assert.Equal(0, CountIndexed(rig.World, kind));
    }

    [Fact]
    public void AnObstacleAddedToAnEntityThatLeftTheWorld_IsNotInTheQueries()
    {
        var rig = new Rig();
        var entity = NewEntity();
        rig.Enter(entity);
        rig.World.RemoveEntityImmediate(entity);

        entity.AddComponent(new SteeringObstacleComponent { Radius = 10f });

        Assert.Equal(0, CountObstacles(rig.World));
    }

    [Fact]
    public void ADisabledAgent_LeavesTheNeighbourhoodServiceToo()
    {
        var rig = new Rig();
        var other = NewEntity("Other");
        var otherAgent = new SteeringAgentComponent();
        otherAgent.Settings.NeighborhoodParticipationMask = 1u;
        other.AddComponent(otherAgent);
        other.RootComponent!.Position = new Vector3(10f, 0f, 0f);
        var asker = NewEntity("Asker");
        var askerAgent = new SteeringAgentComponent();
        askerAgent.Settings.NeighborhoodParticipationMask = 1u;
        asker.AddComponent(askerAgent);
        rig.Enter(other);
        rig.Enter(asker);
        var service = rig.World.SpatialServices.NeighborhoodService;

        Assert.Equal(1, service.GetNeighborhoodAggregate(askerAgent, new SteeringNeighborhoodAggregateQuery(100f)).Result.NeighborCount);

        // A different radius, so that the answer cached for the frame is not reused.
        other.IsEnabled = false;

        Assert.Equal(0, service.GetNeighborhoodAggregate(askerAgent, new SteeringNeighborhoodAggregateQuery(101f)).Result.NeighborCount);

        other.IsEnabled = true;

        Assert.Equal(1, service.GetNeighborhoodAggregate(askerAgent, new SteeringNeighborhoodAggregateQuery(102f)).Result.NeighborCount);
    }

    // ---- the two systems no longer listen to the world ----

    private static IEnumerable<Delegate> HandlersOf(object owner, string eventName)
    {
        var field = owner.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return (field?.GetValue(owner) as MulticastDelegate)?.GetInvocationList() ?? [];
    }

    [Fact]
    public void TheMotionSystemAndTheSteeringIndex_SubscribeToNoEventOfTheWorldNorOfAnEntity()
    {
        var rig = new Rig();
        var entity = NewControlledEntity(out _);
        entity.AddComponent(new SteeringObstacleComponent { Radius = 1f });
        entity.AddComponent(new SteeringAgentComponent());
        rig.Enter(entity);
        rig.Tick(2);

        var listeners = new List<Delegate>();
        foreach (var name in new[] { "EntityAdded", "EntityRemoved", "EntitiesClear", "EntitiesCleared" })
        {
            listeners.AddRange(HandlersOf(rig.World, name));
        }

        foreach (var name in new[] { "ComponentAdded", "ComponentRemoved" })
        {
            listeners.AddRange(HandlersOf(entity, name));
        }

        Assert.DoesNotContain(listeners, handler => handler.Target is CharacterMotionSystem or UniformGridSteeringSpatialIndex);
        Assert.DoesNotContain(listeners, handler => handler.Target is UniformGridSteeringNeighborhoodService);
    }

    // ---- the legacy hook is still called for the games that override it ----

    private sealed class LegacyScene : SceneComponent
    {
        public int Calls { get; private set; }

        public override void OnEnabledValueChange()
        {
            Calls++;
            base.OnEnabledValueChange();
        }

        public override EntityComponent Clone() => new LegacyScene();
    }

    [Fact]
    public void ALegacyOnEnabledValueChange_OfARootItsSceneChildrenTheListAndAChildEntity_IsStillCalledOnce()
    {
        var rig = new Rig();
        var root = new LegacyScene();
        var sceneChild = new LegacyScene();
        root.Children.Add(sceneChild);
        sceneChild.Parent = root;
        var entity = new Entity { Name = "Legacy", RootComponent = root };
        var listed = new LegacyScene();
        entity.AddComponent(listed);
        var childEntityRoot = new LegacyScene();
        entity.AddChild(new Entity { Name = "LegacyChild", RootComponent = childEntityRoot });
        rig.Enter(entity);
        var all = new[] { root, sceneChild, listed, childEntityRoot };

        entity.IsEnabled = false;

        Assert.All(all, component => Assert.Equal(1, component.Calls));

        entity.IsEnabled = true;

        Assert.All(all, component => Assert.Equal(2, component.Calls));
    }
}
