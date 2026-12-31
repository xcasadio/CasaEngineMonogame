using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>Which entities queue their bounds (ADR-0572), and an entity added twice or to two worlds (ADR-0574).</summary>
public sealed class SpatialRegistrationTests : IDisposable
{
    private const float Step = 1f / 50f;
    private static readonly Vector3 Spot = new(0f, 0f, -50f);
    private static readonly Vector3 Away = new(300f, 0f, -50f);

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly WarningLogger _warnings = new();
    private readonly World _world;

    public SpatialRegistrationTests()
    {
        Logs.AddLogger(_warnings);
        _world = CreateWorld(_physicsWorld);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_warnings);
        _physicsWorld.Dispose();
    }

    [Fact]
    public void ACopyOfAChildEntity_AddedToTheWorld_IsFollowedOnItsOwn()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, _) = CreateEntity(Vector3.Zero);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);
        var copy = child.Clone();
        _world.AddEntity(copy);
        _world.Update(Step);

        copy.RootComponent.LocalPosition = Away - Spot;
        _world.Update(Step);

        Assert.Contains(copy, QueryAround(Away));
    }

    [Fact]
    public void AnEntityDestroyedAndReactivatedBeforeItsBoundsAreRead_IsStillFollowed()
    {
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);
        _world.Update(Step);

        root.LocalPosition = Spot + Vector3.UnitX;
        entity.Destroy();
        FlushSpatialQueue(_world);
        entity.ReActivate();
        root.LocalPosition = Away;
        _world.Update(Step);

        Assert.Contains(entity, QueryAround(Away));
    }

    [Fact]
    public void ACopyNotAddedToAWorld_IsNeverQueued()
    {
        var (entity, _) = CreateEntity(Spot);
        _world.AddEntity(entity);
        _world.Update(Step);

        var live = entity.Clone();

        Assert.False(IsQueued(_world, live));
        _world.Update(Step);
        _world.ClearEntities(true);
        var fromTemplate = entity.Clone();

        Assert.False(IsQueued(_world, fromTemplate));
        Assert.Equal(0, QueuedCount(_world));
    }

    [Fact]
    public void AnEntityAddedTwice_IsListedUpdatedAndDrawnOnce_AndNamedInAWarning()
    {
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);

        _world.AddEntity(entity);
        _world.Update(Step);
        _world.AddEntity(entity);
        _world.Update(Step);
        Draw(Spot);

        Assert.Same(entity, Assert.Single(_world.Entities));
        Assert.Equal(2, root.UpdateCount);
        Assert.Equal(1, root.DrawCount);
        Assert.Same(_world, root.Owner.World);
        Assert.Equal(2, _warnings.Naming(entity).Count);
    }

    [Fact]
    public void AnEntityDestroyedReactivatedAndAddedAgainInTheSameFrame_StaysOnce()
    {
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);
        _world.Update(Step);

        entity.Destroy();
        entity.ReActivate();
        _world.AddEntity(entity);
        _world.Update(Step);
        Draw(Spot);

        Assert.Same(entity, Assert.Single(_world.Entities));
        Assert.Same(entity, root.Owner);
        Assert.Equal(1, root.DrawCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntityListedByAnotherWorld_IsRefused_AndStaysWholeInTheFirst(bool stillQueued)
    {
        var other = CreateWorld(_physicsWorld);
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);
        if (!stillQueued)
        {
            _world.Update(Step);
        }

        Assert.Throws<InvalidOperationException>(() => other.AddEntity(entity));
        Assert.Throws<InvalidOperationException>(() => AddRuntime(other, entity));
        other.Update(Step);
        _world.Update(Step);
        Draw(Spot);

        Assert.Empty(other.Entities);
        Assert.Same(entity, Assert.Single(_world.Entities));
        Assert.Same(entity, root.Owner);
        Assert.Same(_world, entity.World);
        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void ARuntimeEntityAddedAgain_IsIgnored()
    {
        var (entity, root) = CreateEntity(Spot);
        AddRuntime(_world, entity);

        AddRuntime(_world, entity);
        _world.Update(Step);
        Draw(Spot);

        Assert.Same(entity, Assert.Single(_world.Entities));
        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void AnEntityThatLeftItsWorld_EntersAnotherOne()
    {
        var other = CreateWorld(_physicsWorld);
        var (removed, _) = CreateEntity(Spot);
        var (cleared, _) = CreateEntity(Spot);
        _world.AddEntity(removed);
        _world.Update(Step);
        _world.RemoveEntity(removed);
        _world.Update(Step);
        removed.ReActivate();
        other.AddEntity(removed);
        _world.AddEntity(cleared);
        _world.Update(Step);
        _world.ClearEntities(true);
        cleared.ReActivate();
        other.AddEntity(cleared);
        other.Update(Step);

        Assert.Equal(2, other.Entities.Count());
    }

    private static void AddRuntime(World world, Entity entity)
        => typeof(World).GetMethod("AddRuntimeEntityImmediate", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, BindingFlags.DoNotWrapExceptions, null, [entity, false], null);

    private static void FlushSpatialQueue(World world)
        => typeof(World).GetMethod("RefreshQueuedSpatialBounds", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, null);

    private static int QueuedCount(World world) => Queue(world).Count;

    private static bool IsQueued(World world, Entity entity) => Queue(world).Contains(entity);

    private static List<Entity> Queue(World world)
        => (List<Entity>)typeof(World).GetField("_spatialRefreshQueue", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;

    private void Draw(Vector3 target)
    {
        var view = Matrix.CreateLookAt(target + new Vector3(0f, 0f, 20f), target, Vector3.Up);
        var projection = Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f);
        var frame = new RenderFrame { View = view, Projection = projection, ViewProjection = view * projection };
        _world.Draw(in frame);
    }

    private List<Entity> QueryAround(Vector3 point)
    {
        var found = new List<Entity>();
        _world.QueryEntities(new BoundingBox(point - new Vector3(5f), point + new Vector3(5f)), found);
        return found;
    }

    private static (Entity Entity, CountingComponent Root) CreateEntity(Vector3 position)
    {
        var root = new CountingComponent { LocalPosition = position };
        var entity = new Entity { Name = "registered-" + Guid.NewGuid(), RootComponent = root };
        entity.ApplyExplicitPolicies(EntityPolicySet.DynamicDefault);
        return (entity, root);
    }

    //  A game built without its constructor, enough for World.Update and World.Draw (as in DrawHiddenEntitiesTests).
    private static World CreateWorld(PhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());

        var gameManager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        typeof(GameManager).GetField("<ViewManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(gameManager, new ViewManager());
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, gameManager);

        typeof(World).GetProperty(nameof(World.Game))!.SetValue(world, game);
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(world, physicsWorld);
        return world;
    }

    private sealed class CountingComponent : SceneComponent
    {
        public CountingComponent()
        {
        }

        private CountingComponent(CountingComponent other) : base(other)
        {
        }

        public int DrawCount { get; private set; }

        public int UpdateCount { get; private set; }

        public override void Update(float elapsedTime)
        {
            UpdateCount++;
            base.Update(elapsedTime);
        }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override CountingComponent Clone() => new(this);
    }

    private sealed class WarningLogger : ILogger
    {
        private readonly List<string> _messages = new();

        public List<string> Naming(Entity entity)
        {
            lock (_messages)
            {
                return _messages.Where(message => message.Contains(entity.Name)).ToList();
            }
        }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg)
        {
            lock (_messages)
            {
                _messages.Add(msg);
            }
        }

        public void WriteError(string msg) { }
    }
}
