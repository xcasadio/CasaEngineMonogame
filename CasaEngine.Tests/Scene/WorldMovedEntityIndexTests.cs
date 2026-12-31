using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// An entity whose bounds change is moved in the spatial index of its world, whatever its
/// <see cref="SpatialPolicy"/> (ADR-0572), and an entity that does not move is never moved in it.
/// </summary>
public sealed class WorldMovedEntityIndexTests
{
    private static readonly Vector3 Far = new(500f, 0f, 0f);
    private const float Step = 1f / 50f;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStaticModel_ThatMoves_IsIndexedAtItsNewPlace(bool editorPreview)
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld, editorPreview);
        var model = new StaticModelComponent();
        var entity = new Entity { Name = "model", RootComponent = model };
        world.AddEntity(entity);
        world.Update(Step);
        Assert.Equal(SpatialPolicy.StaticIndex, EntityPolicyResolver.ResolveConfiguredPolicySet(entity).SpatialPolicy);

        model.LocalPosition = Far;
        world.Update(Step);

        AssertReturnedAround(world, entity, Far);
        AssertNotReturnedAround(world, entity, Vector3.Zero);
    }

    [Fact]
    public void AnEntityWithAnExplicitStaticIndex_ThatMoves_IsIndexedAtItsNewPlace()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var entity = new Entity { Name = "static", RootComponent = root };
        entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        world.AddEntity(entity);
        world.Update(Step);

        root.LocalPosition = Far;
        world.Update(Step);

        AssertReturnedAround(world, entity, Far);
        AssertNotReturnedAround(world, entity, Vector3.Zero);
    }

    [Fact]
    public void AChildComponent_ThatMovesAlone_MovesTheEntityInTheIndex()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var child = new PlainComponent();
        var entity = new Entity { Name = "holder", RootComponent = root };
        entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        root.AddChildComponent(child);
        world.AddEntity(entity);
        world.Update(Step);

        child.LocalPosition = Far;
        world.Update(Step);

        AssertReturnedAround(world, entity, Far);
    }

    [Fact]
    public void AChildComponent_AddedWhileThePoseIsAlreadySet_MovesTheEntityInTheIndex()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var entity = new Entity { Name = "holder", RootComponent = root };
        entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        world.AddEntity(entity);
        world.Update(Step);

        root.AddChildComponent(new PlainComponent { LocalPosition = Far });
        world.Update(Step);

        AssertReturnedAround(world, entity, Far);
    }

    [Fact]
    public void AnAnimatedSprite_WhoseBoxGrows_IsIndexedWithItsNewBox()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var smallId = Guid.NewGuid();
        var largeId = Guid.NewGuid();
        var sprite = new AnimatedSpriteComponent();
        var entity = new Entity { Name = "sprite", RootComponent = sprite };
        entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration with { TickPolicy = TickPolicy.EveryFrame });
        world.AddEntity(entity);
        world.Update(Step);

        SetSpriteData(sprite, smallId, 2);
        SetSpriteData(sprite, largeId, 600);
        sprite.AddAnimation(CreateTwoFrameAnimation(smallId, largeId));
        sprite.SetCurrentAnimation(0, true);
        world.Update(Step);
        AssertNotReturnedAround(world, entity, new Vector3(400f, -400f, 0f));

        for (int i = 0; i < 6; i++)
        {
            world.Update(Step);
        }

        AssertReturnedAround(world, entity, new Vector3(400f, -400f, 0f));
    }

    [Fact]
    public void HeldBounds_AreNotReplaced_WhenTheEntityMoves()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var entity = new Entity { Name = "held", RootComponent = root };
        world.AddEntity(entity);
        world.Update(Step);
        var held = new BoundingBox(new Vector3(-501f, -1f, -1f), new Vector3(-499f, 1f, 1f));
        InvokeInternal(world, "HoldSpatialBounds", entity, held);

        root.LocalPosition = Far;
        world.Update(Step);

        AssertReturnedAround(world, entity, new Vector3(-500f, 0f, 0f));
        AssertNotReturnedAround(world, entity, Far);

        InvokeInternal(world, "RefreshSpatialBounds", entity);
        AssertReturnedAround(world, entity, Far);
    }

    [Fact]
    public void AnEntityThatDoesNotMove_IsNeverMovedInTheIndex()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var still = new Entity { Name = "still", RootComponent = new StaticModelComponent() };
        var moving = new PlainComponent();
        var other = new Entity { Name = "moving", RootComponent = moving };
        world.AddEntity(still);
        world.AddEntity(other);
        world.Update(Step);
        CountingIndex counting = CountingIndex.Install(world);

        for (int i = 0; i < 10; i++)
        {
            moving.LocalPosition += Vector3.UnitX;
            world.Update(Step);
        }

        Assert.Equal(0, counting.CountOf(still));
        Assert.Equal(10, counting.CountOf(other));
    }

    [Fact]
    public void AnEntityThatMoves_IsMovedOnceByUpdate_HoweverOftenItWasMoved()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var child = new PlainComponent();
        root.AddChildComponent(child);
        var entity = new Entity { Name = "busy", RootComponent = root };
        world.AddEntity(entity);
        world.Update(Step);
        CountingIndex counting = CountingIndex.Install(world);

        root.LocalPosition = Vector3.UnitX;
        root.LocalPosition = Far;
        child.LocalPosition = Vector3.UnitY;
        world.Update(Step);
        world.Update(Step);

        Assert.Equal(1, counting.CountOf(entity));
    }

    [Fact]
    public void AnEntityRemovedAfterItMoved_IsNotFound_AndCanEnterAnotherWorld()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World first = CreateWorld(physicsWorld);
        World second = CreateWorld(physicsWorld);
        var root = new PlainComponent();
        var entity = new Entity { Name = "traveller", RootComponent = root };
        first.AddEntity(entity);
        first.Update(Step);

        root.LocalPosition = Far;
        first.RemoveEntity(entity);
        first.Update(Step);
        AssertNotReturnedAround(first, entity, Far);

        entity.ReActivate();
        second.AddEntity(entity);
        second.Update(Step);
        root.LocalPosition = -Far;
        second.Update(Step);

        AssertReturnedAround(second, entity, -Far);
    }

    [Fact]
    public void MovingAndIndexingEntities_DoesNotAllocate()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var roots = new List<PlainComponent>();
        for (int i = 0; i < 50; i++)
        {
            var root = new PlainComponent { LocalPosition = new Vector3(i * 5f, 0f, 0f) };
            roots.Add(root);
            var entity = new Entity { Name = "e" + i, RootComponent = root };
            entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
            world.AddEntity(entity);
        }

        for (int frame = 0; frame < 5; frame++)
        {
            MoveAll(roots);
            world.Update(Step);
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 20; frame++)
        {
            MoveAll(roots);
            world.Update(Step);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void AChildEntity_ThatMovesAddsOrLeaves_ReindexesItsRootOnce()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld);
        var root = new Entity { Name = "root", RootComponent = new PlainComponent() };
        var childRoot = new PlainComponent();
        var child = new Entity { Name = "child", RootComponent = childRoot };
        var grandChild = new Entity { Name = "grandchild", RootComponent = new PlainComponent() };
        root.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        child.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        child.AddChild(grandChild);
        root.AddChild(child);
        world.AddEntity(root);
        world.Update(Step);
        CountingIndex counting = CountingIndex.Install(world);

        world.Update(Step);
        Assert.Equal(0, counting.CountOf(root));

        childRoot.LocalPosition = Far;
        world.Update(Step);
        world.Update(Step);
        Assert.Equal(1, counting.CountOf(root));

        grandChild.RootComponent.LocalPosition = Far;
        world.Update(Step);
        Assert.Equal(2, counting.CountOf(root));

        var added = new Entity { Name = "added", RootComponent = new PlainComponent() };
        child.AddChild(added);
        world.Update(Step);
        world.Update(Step);
        Assert.Equal(3, counting.CountOf(root));

        child.RemoveChild(added);
        world.Update(Step);
        world.Update(Step);
        Assert.Equal(4, counting.CountOf(root));

        Assert.Equal(0, counting.CountOf(child));
    }

    private static void MoveAll(List<PlainComponent> roots)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            roots[i].LocalPosition += new Vector3(0f, 0.01f, 0f);
        }
    }

    // ---- Harness ----

    private static Animation2d CreateTwoFrameAnimation(Guid first, Guid second)
    {
        var data = new Animation2dData { Name = "grow", AnimationType = AnimationType.Loop };
        data.Parts.Add(new Animation2dPartData { Id = "sprite", DefaultSpriteId = first });
        var track = new Animation2dTrackData { TargetPartId = "sprite", Property = Animation2dTrackProperty.Sprite };
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0f, first));
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0.1f, second));
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(10f, second));
        data.Tracks.Add(track);
        return new Animation2d(data);
    }

    private static void SetSpriteData(AnimatedSpriteComponent component, Guid id, int size)
    {
        var data = new SpriteData { PositionInTexture = new Rectangle(0, 0, size, size) };
        var field = typeof(AnimatedSpriteComponent).GetField("_spriteDataById", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((Dictionary<Guid, SpriteData>)field.GetValue(component)!)[id] = data;
    }

    private static void InvokeInternal(World world, string method, params object[] arguments)
        => typeof(World).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(world, arguments);

    private static void AssertReturnedAround(World world, Entity entity, Vector3 point)
    {
        var found = new List<Entity>();
        world.SpatialServices.WorldIndex.Query(CreateBoxAroundPoint(point), found);
        Assert.Contains(entity, found);
    }

    private static void AssertNotReturnedAround(World world, Entity entity, Vector3 point)
    {
        var found = new List<Entity>();
        world.SpatialServices.WorldIndex.Query(CreateBoxAroundPoint(point), found);
        Assert.DoesNotContain(entity, found);
    }

    private static BoundingBox CreateBoxAroundPoint(Vector3 point) => new(point - new Vector3(5f), point + new Vector3(5f));

    private static PhysicsWorld CreatePhysicsWorld() => new(false, new TopDownElevationSimulationSpacePolicy());

    //  A game built without its constructor, enough for World.Update (as in EntityBoundsWithChildrenTests).
    private static World CreateWorld(PhysicsWorld physicsWorld, bool editorPreview = false)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = editorPreview ? GameplayExecutionPolicies.EditorPreview : GameplayExecutionPolicies.Runtime;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 1280);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, 720);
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

    //  The index of a world, with the moves it was asked.
    private sealed class CountingIndex(IWorldSpatialIndex3D index) : IWorldSpatialIndex3D
    {
        private readonly Dictionary<Entity, int> _moves = new();

        public static CountingIndex Install(World world)
        {
            WorldSpatialServices services = world.SpatialServices;
            var counting = new CountingIndex(services.WorldIndex);
            typeof(World)
                .GetField($"<{nameof(World.SpatialServices)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(world, new WorldSpatialServices(counting, services.SteeringIndex, services.NeighborhoodService));
            return counting;
        }

        public int CountOf(Entity entity) => _moves.GetValueOrDefault(entity);

        public int Count => index.Count;

        public void Clear() => index.Clear();

        public void Add(Entity entity, BoundingBox bounds) => index.Add(entity, bounds);

        public bool Remove(Entity entity) => index.Remove(entity);

        public bool Move(Entity entity, BoundingBox newBounds)
        {
            _moves[entity] = CountOf(entity) + 1;
            return index.Move(entity, newBounds);
        }

        public void Query(BoundingFrustum frustum, List<Entity> results, Func<Entity, bool> filter = null) => index.Query(frustum, results, filter);

        public void Query(BoundingBox bounds, List<Entity> results, Func<Entity, bool> filter = null) => index.Query(bounds, results, filter);

        public void DebugDraw(Line3dRendererComponent line3dRendererComponent) => index.DebugDraw(line3dRendererComponent);
    }

    private sealed class PlainComponent : SceneComponent
    {
        public PlainComponent()
        {
        }

        private PlainComponent(PlainComponent other) : base(other)
        {
        }

        public override PlainComponent Clone() => new(this);
    }
}
