using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// An entity whose <see cref="Entity.IsVisible"/> is false is not drawn, with its subtree, unless the caller asks for the
/// hidden entities: the view of an editor does, the game never does. Asking never changes <see cref="Entity.IsVisible"/>.
/// An entity that is not active in a world (never entered, or disabled in the hierarchy) is never drawn, even on request
/// (ADR-0256).
/// </summary>
public sealed class DrawHiddenEntitiesTests
{
    private static readonly Vector3 Spot = new(0f, 0f, -50f);

    // ---- Entity.Draw ----

    [Fact]
    public void ADisabledEntity_IsNeverDrawn_EvenWhenTheCallerAsksForHiddenEntities()
    {
        using var harness = new EntityHarness();
        var (entity, root) = CreateEntity(isVisible: false);
        harness.Enter(entity);
        entity.IsEnabled = false;

        entity.Draw(0f);
        entity.Draw(0f, true);

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AnEntityThatIsNotInAWorld_IsNeverDrawn_EvenWhenTheCallerAsksForHiddenEntities()
    {
        var (entity, root) = CreateEntity(isVisible: true);

        entity.Draw(0f, true);

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AHiddenEntity_IsNotDrawn_ByDefault()
    {
        using var harness = new EntityHarness();
        var (entity, root) = CreateEntity(isVisible: false);
        harness.Enter(entity);

        entity.Draw(0f);

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AHiddenEntity_IsNotDrawn_WhenTheCallerDoesNotAskForHiddenEntities()
    {
        using var harness = new EntityHarness();
        var (entity, root) = CreateEntity(isVisible: false);
        harness.Enter(entity);

        entity.Draw(0f, false);

        Assert.Equal(0, root.DrawCount);
    }

    [Fact]
    public void AHiddenEntity_IsDrawn_WhenTheCallerAsksForHiddenEntities()
    {
        using var harness = new EntityHarness();
        var (entity, root) = CreateEntity(isVisible: false);
        harness.Enter(entity);

        entity.Draw(0f, true);

        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void AVisibleEntity_IsDrawn_EitherWay()
    {
        using var harness = new EntityHarness();
        var (entity, root) = CreateEntity(isVisible: true);
        harness.Enter(entity);

        entity.Draw(0f);
        entity.Draw(0f, false);
        entity.Draw(0f, true);

        Assert.Equal(3, root.DrawCount);
    }

    [Fact]
    public void IsVisible_IsLeftAsItWas_AfterADrawThatAsksForHiddenEntities()
    {
        using var harness = new EntityHarness();
        var (hidden, _) = CreateEntity(isVisible: false);
        var (visible, _) = CreateEntity(isVisible: true);
        harness.Enter(hidden);
        harness.Enter(visible);

        hidden.Draw(0f, true);
        visible.Draw(0f, true);

        Assert.False(hidden.IsVisible);
        Assert.True(visible.IsVisible);
    }

    [Fact]
    public void TheChildOfAHiddenParent_FollowsTheParent()
    {
        using var harness = new EntityHarness();
        var (parent, parentRoot) = CreateEntity(isVisible: false);
        var (child, childRoot) = CreateEntity(isVisible: true);
        parent.AddChild(child);
        harness.Enter(parent);

        parent.Draw(0f);

        Assert.Equal(0, parentRoot.DrawCount);
        Assert.Equal(0, childRoot.DrawCount);

        parent.Draw(0f, true);

        Assert.Equal(1, parentRoot.DrawCount);
        Assert.Equal(1, childRoot.DrawCount);
        Assert.False(parent.IsVisible);
        Assert.True(child.IsVisible);
    }

    [Fact]
    public void AHiddenChildOfAVisibleParent_IsDrawnOnlyWhenTheCallerAsksForHiddenEntities()
    {
        using var harness = new EntityHarness();
        var (parent, parentRoot) = CreateEntity(isVisible: true);
        var (child, childRoot) = CreateEntity(isVisible: false);
        parent.AddChild(child);
        harness.Enter(parent);

        parent.Draw(0f);

        Assert.Equal(1, parentRoot.DrawCount);
        Assert.Equal(0, childRoot.DrawCount);

        parent.Draw(0f, true);

        Assert.Equal(2, parentRoot.DrawCount);
        Assert.Equal(1, childRoot.DrawCount);
        Assert.False(child.IsVisible);
    }

    // ---- World.Draw ----

    [Fact]
    public void TheWorld_DoesNotDrawAHiddenEntity_ByDefault()
    {
        using var physicsWorld = new PhysicsWorld(false, new TopDownElevationSimulationSpacePolicy());
        World world = CreateWorld(physicsWorld);
        var (entity, root) = CreateEntity(isVisible: false);
        world.AddEntity(entity);
        world.Update(1f / 50f);
        RenderFrame frame = CreateFrameAroundSpot();

        world.Draw(in frame);
        world.Draw(in frame, false);

        Assert.Equal(0, root.DrawCount);
        Assert.False(entity.IsVisible);
    }

    [Fact]
    public void TheWorld_DrawsAHiddenEntity_WhenAskedTo_WithoutChangingIt()
    {
        using var physicsWorld = new PhysicsWorld(false, new TopDownElevationSimulationSpacePolicy());
        World world = CreateWorld(physicsWorld);
        var (hidden, hiddenRoot) = CreateEntity(isVisible: false);
        var (visible, visibleRoot) = CreateEntity(isVisible: true);
        world.AddEntity(hidden);
        world.AddEntity(visible);
        world.Update(1f / 50f);
        RenderFrame frame = CreateFrameAroundSpot();

        world.Draw(in frame, true);

        Assert.Equal(1, hiddenRoot.DrawCount);
        Assert.Equal(1, visibleRoot.DrawCount);
        Assert.False(hidden.IsVisible);
        Assert.True(visible.IsVisible);

        //  The next frame, asked the usual way, draws the visible entity only.
        world.Draw(in frame);

        Assert.Equal(1, hiddenRoot.DrawCount);
        Assert.Equal(2, visibleRoot.DrawCount);
    }

    // ---- Harness ----

    private static (Entity Entity, CountingComponent Root) CreateEntity(bool isVisible)
    {
        var root = new CountingComponent { LocalPosition = Spot };
        var entity = new Entity { Name = "entity", RootComponent = root };
        entity.IsVisible = isVisible;
        return (entity, root);
    }

    private static RenderFrame CreateFrameAroundSpot()
    {
        var eye = Spot + new Vector3(0f, 0f, 20f);
        var view = Matrix.CreateLookAt(eye, Spot, Vector3.Up);
        var projection = Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f);
        return new RenderFrame { View = view, Projection = projection, ViewProjection = view * projection };
    }

    //  The world of EntityBoundsWithChildrenTests: a game built without its constructor, enough for World.Update.
    private static World CreateWorld(PhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 1280);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 720);

        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(game, new GameComponentCollection());

        var gameManager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        var viewManagerField = typeof(GameManager).GetField("<ViewManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!;
        viewManagerField.SetValue(gameManager, new ViewManager());
        var gameManagerField = typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!;
        gameManagerField.SetValue(game, gameManager);

        SetProperty(world, nameof(World.Game), game);
        SetProperty(world, nameof(World.PhysicsWorld), physicsWorld);
        return world;
    }

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        var property = typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(target, value);
    }

    //  A world to enter entities in, the way the engine does: only an entity active in a world is drawn.
    private sealed class EntityHarness : IDisposable
    {
        private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
        private readonly World _world;

        public EntityHarness()
        {
            _world = CreateWorld(_physicsWorld);
        }

        public void Enter(Entity entity) => ManualEntityEntry.Enter(entity, _world);

        public void Dispose() => _physicsWorld.Dispose();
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
}
