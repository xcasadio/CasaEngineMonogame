using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// An entity whose bounds are not finite has no place in the spatial index: every view draws it, one warning names it, and
/// it is sorted again as the others once its bounds are finite (ADR-0573).
/// </summary>
public sealed class UnboundedEntityTests : IDisposable
{
    private const float Step = 1f / 50f;
    private static readonly Vector3 Spot = new(0f, 0f, -50f);
    private static readonly Vector3 OutOfView = new(500f, 0f, -50f);

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly WarningLogger _warnings = new();
    private readonly World _world;

    public UnboundedEntityTests()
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
    public void AnEntityEnteringAtANaNPosition_IsDrawn_AndNamedInOneWarning()
        => AssertDrawnWithOneWarning(new Vector3(float.NaN, 0f, 0f), atEntry: true);

    [Fact]
    public void AnEntityMovedToANaNPosition_IsDrawn_AndNamedInOneWarning()
        => AssertDrawnWithOneWarning(new Vector3(0f, float.NaN, 0f), atEntry: false);

    [Fact]
    public void AnEntityEnteringAtAnInfinitePosition_IsDrawn_AndNamedInOneWarning()
        => AssertDrawnWithOneWarning(new Vector3(float.PositiveInfinity, 0f, 0f), atEntry: true);

    [Fact]
    public void AnEntityMovedToAnInfinitePosition_IsDrawn_AndNamedInOneWarning()
        => AssertDrawnWithOneWarning(new Vector3(0f, 0f, float.NegativeInfinity), atEntry: false);

    [Fact]
    public void AComponentAtANaNPosition_BesideAFiniteRoot_IsSeenToo()
    {
        var (entity, root) = CreateEntity(Spot);
        entity.AddComponent(new CountingComponent { LocalPosition = new Vector3(float.NaN, 0f, 0f) });
        _world.AddEntity(entity);
        _world.Update(Step);

        root.LocalPosition = OutOfView;
        _world.Update(Step);
        Draw();

        Assert.Equal(1, root.DrawCount);
        Assert.Single(_warnings.Naming(entity));
    }

    [Fact]
    public void AnEntityBackAtAFinitePosition_IsSortedByTheViewAgain()
    {
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);
        _world.Update(Step);
        root.LocalPosition = new Vector3(float.NaN, 0f, 0f);
        _world.Update(Step);

        root.LocalPosition = OutOfView;
        _world.Update(Step);
        Draw();
        Assert.Equal(0, root.DrawCount);

        root.LocalPosition = Spot;
        _world.Update(Step);
        Draw();
        Assert.Equal(1, root.DrawCount);
        Assert.Contains(entity, QueryAround(Spot));
    }

    [Fact]
    public void AnEntityWithNoUsablePlace_IsNotReturnedByAQueryOfTheWorld()
    {
        var (entity, root) = CreateEntity(Spot);
        _world.AddEntity(entity);
        _world.Update(Step);

        root.LocalPosition = new Vector3(float.NaN, 0f, 0f);
        _world.Update(Step);

        Assert.DoesNotContain(entity, QueryAround(Spot));
    }

    [Fact]
    public void ARemovedUnboundedEntity_IsNotDrawnAnyMore()
    {
        var (entity, root) = CreateEntity(new Vector3(float.NaN, 0f, 0f));
        _world.AddEntity(entity);
        _world.Update(Step);

        _world.RemoveEntity(entity);
        _world.Update(Step);
        Draw();

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AClearedWorld_DrawsNoUnboundedEntity()
    {
        var (entity, root) = CreateEntity(new Vector3(float.NaN, 0f, 0f));
        _world.AddEntity(entity);
        _world.Update(Step);

        //  The entity part of World.Clear: the harness has no physics system to give the context back to.
        typeof(World).GetMethod("ClearEntities", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, [typeof(bool)])!
            .Invoke(_world, [true]);
        Draw();

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AnEmptyBox_IsNoDefect()
    {
        var entity = new Entity { Name = "nothing-to-show-" + Guid.NewGuid() };
        _world.AddEntity(entity);
        _world.Update(Step);
        _world.Update(Step);

        Assert.Empty(_warnings.Naming(entity));
    }

    [Fact]
    public void AnUnboundedEntity_IsDrawnOnceByAViewThatHasAShadow()
    {
        var (entity, root) = CreateEntity(new Vector3(float.NaN, 0f, 0f));
        _world.AddEntity(entity);
        _world.Update(Step);
        var lighting = new LightingContext();
        lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(
            new Vector3(0f, -1f, -1f), Vector3.One, Vector3.One, 1f, true));
        var eye = Spot + new Vector3(0f, 0f, 20f);
        var frame = new RenderFrame(
            Matrix.CreateLookAt(eye, Spot, Vector3.Up),
            Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f),
            eye,
            new Rectangle(0, 0, 64, 64),
            default,
            lighting,
            new ShadowSettings { Enabled = true });

        _world.Draw(in frame);

        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void AnUnboundedEntity_DoesNotAllocateAtEveryUpdate()
    {
        var (entity, _) = CreateEntity(new Vector3(float.NaN, 0f, 0f));
        _world.AddEntity(entity);
        for (int i = 0; i < 5; i++)
        {
            _world.Update(Step);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 20; i++)
        {
            _world.Update(Step);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private void AssertDrawnWithOneWarning(Vector3 position, bool atEntry)
    {
        var (entity, root) = CreateEntity(atEntry ? position : Spot);
        _world.AddEntity(entity);
        _world.Update(Step);
        root.LocalPosition = position;

        for (int i = 0; i < 100; i++)
        {
            _world.Update(Step);
        }

        Draw();
        Assert.Equal(1, root.DrawCount);
        Assert.Single(_warnings.Naming(entity));
    }

    private void Draw()
    {
        var eye = Spot + new Vector3(0f, 0f, 20f);
        var view = Matrix.CreateLookAt(eye, Spot, Vector3.Up);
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
        return (new Entity { Name = "unbounded-" + Guid.NewGuid(), RootComponent = root }, root);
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
