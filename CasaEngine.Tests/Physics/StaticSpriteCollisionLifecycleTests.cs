using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0159 for the static sprite: its collision bodies leave the simulation (and give their shape back to the cache)
/// on <c>Detach</c>, a repeated entry never doubles them, an entity that enters disabled has none, and an activation
/// that arrives before the entry does not throw (audit L8, L39, L42). The sprite is built the production way
/// (<c>SpriteAssetId</c>, <c>Sprite.Create</c>) on assets registered in a real <see cref="AssetContentManager"/>, in a world
/// with a real <see cref="PhysicsWorld"/> and no GPU.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class StaticSpriteCollisionLifecycleTests
{
    /// <summary>The assets of a sprite with two collision shapes of different sizes (so two cache entries), shared by the worlds of a test.</summary>
    private sealed class SpriteAssets
    {
        public SpriteAssets()
        {
            var texture2dId = Guid.NewGuid();
            Manager.Register(texture2dId, (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)));
            SheetId = Guid.NewGuid();
            Manager.Register(SheetId, new CasaEngine.Framework.Assets.Textures.Texture(texture2dId, null));

            SpriteId = Guid.NewGuid();
            Data = BuildSpriteData(SpriteId, SheetId, new ShapeRectangle(1f, 1f), new ShapeRectangle(2f, 2f));
            Manager.Register(SpriteId, Data);
        }

        public AssetContentManager Manager { get; } = new();
        public Guid SheetId { get; }
        public Guid SpriteId { get; }
        public SpriteData Data { get; }
        public int ShapeCount => Data.CollisionShapes.Count;
    }

    private sealed class Rig : IDisposable
    {
        public Rig(SpriteAssets assets, GameplayExecutionPolicy? policy = null)
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = Application.EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = policy ?? GameplayExecutionPolicies.Runtime;
            SetField(World.Game, "<AssetContentManager>k__BackingField", assets.Manager);
            SetProperty(World, nameof(World.PhysicsWorld), Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }

        public void Dispose() => Physics.Dispose();
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public TestSceneComponent()
        {
        }

        private TestSceneComponent(TestSceneComponent other) : base(other)
        {
        }

        public override TestSceneComponent Clone() => new(this);
    }

    private static SpriteData BuildSpriteData(Guid id, Guid sheetId, params ShapeRectangle[] shapes)
    {
        var data = new SpriteData(id) { Name = "sprite", SpriteSheetAssetId = sheetId };
        foreach (var shape in shapes)
        {
            // The attack profile of the animation tests: it answers a kinetic body's overlap with a contact.
            data.CollisionShapes.Add(new Collision2d { Shape = shape, ProfileName = CollisionProfileNames.AttackVolume });
        }

        return data;
    }

    /// <summary>An entity whose root component is a static sprite on the assets' sprite, added to the world's list (it enters).</summary>
    private static (Entity Entity, StaticSpriteComponent Sprite) EnterSprite(Rig rig, SpriteAssets assets, bool enabled = true)
    {
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        entity.IsEnabled = enabled;
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return (entity, sprite);
    }

    private static int HeldCollisions(StaticSpriteComponent sprite)
    {
        return ((ICollection)GetField(sprite, "_collisionObjects")).Count;
    }

    /// <summary>Sum of the reference counts of the shapes the physics world's cache holds.</summary>
    private static int ShapeReferences(PhysicsWorld physics)
    {
        var engine = GetField(physics, "_physicsEngine");
        var cache = GetField(engine, "_shapeCache");
        int total = 0;
        foreach (int count in ((IDictionary)GetField(cache, "_refCounts")).Values)
        {
            total += count;
        }

        return total;
    }

    private static object GetField(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(field);
        return field!.GetValue(target)!;
    }

    private static void SetField(object target, string name, object value)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(field);
        field!.SetValue(target, value);
    }

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        var property = typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(target, value);
    }

    /// <summary>A kinetic body overlapping the sprite's volumes, on an entity of the rig's world.</summary>
    private static CollisionComponent AddOverlappingBody(Rig rig)
    {
        var target = new CollisionComponent();
        target.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        target.Fixtures.Add(new ColliderFixture(new Box()) { Tag = "torso" });

        var entity = new Entity { Name = "Target" };
        var root = new TestSceneComponent();
        entity.RootComponent = root;
        root.LocalTransform.Position = new Microsoft.Xna.Framework.Vector3(0.5f, 0f, 0f);
        root.AddChildComponent(target);
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return target;
    }

    [Fact]
    public void Entry_HoldsOneBodyPerCollisionShape()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        int referencesBefore = ShapeReferences(rig.Physics);

        var (_, sprite) = EnterSprite(rig, assets);

        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
        Assert.Equal(referencesBefore + 2, ShapeReferences(rig.Physics));
    }

    [Fact]
    public void Detach_RemovesEveryBodyFromTheSimulation_AndGivesTheShapesBack()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        int referencesBefore = ShapeReferences(rig.Physics);
        var (_, sprite) = EnterSprite(rig, assets);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);

        sprite.Detach();

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));
        Assert.Equal(referencesBefore, ShapeReferences(rig.Physics));
        Assert.Null(sprite.Owner);
    }

    [Fact]
    public void Detach_ThenAnotherDetach_AndARemoveCollisions_AreHarmless()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (_, sprite) = EnterSprite(rig, assets);

        sprite.Detach();
        var exception = Record.Exception(() =>
        {
            sprite.Detach();
            sprite.RemoveCollisions();
        });

        Assert.Null(exception);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EditorDeleteThenUndo_KeepsOneSetOfBodies_NotTwo()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        int referencesBefore = ShapeReferences(rig.Physics);
        var (entity, sprite) = EnterSprite(rig, assets);
        int bodies = rig.Physics.CollisionObjectCount;
        Assert.Equal(2, bodies);

        for (int round = 0; round < 2; round++)
        {
            // Delete: the bodies are given back with the detach.
            EditorWorldEditingService.RemoveEntity(rig.World, entity);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
            Assert.Equal(referencesBefore, ShapeReferences(rig.Physics));

            // Undo: AddEntity goes through EnterWorld, which enters the entity while it is still disabled, then gives
            // back the enabled and visible flags.
            EditorWorldEditingService.AddEntity(rig.World, entity);
            Assert.Equal(bodies, rig.Physics.CollisionObjectCount);
            Assert.Equal(bodies, HeldCollisions(sprite));
            Assert.Equal(referencesBefore + bodies, ShapeReferences(rig.Physics));
        }
    }

    [Fact]
    public void AnEntryRepeated_KeepsOneSetOfBodies()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (_, sprite) = EnterSprite(rig, assets);

        sprite.InitializeWithWorld(rig.World);
        sprite.InitializeWithWorld(rig.World);

        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
        Assert.Equal(2, ShapeReferences(rig.Physics));
    }

    [Fact]
    public void AnEntryInAnotherWorld_LeavesTheBodiesOfTheFirstOne()
    {
        var assets = new SpriteAssets();
        using var first = new Rig(assets);
        using var second = new Rig(assets);
        var (entity, sprite) = EnterSprite(first, assets);
        Assert.Equal(2, first.Physics.CollisionObjectCount);

        SetProperty(entity, nameof(Entity.World), second.World);
        sprite.InitializeWithWorld(second.World);

        Assert.Equal(0, first.Physics.CollisionObjectCount);
        Assert.Equal(0, ShapeReferences(first.Physics));
        Assert.Equal(2, second.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
    }

    [Fact]
    public void AnEnabledNotificationBeforeTheEntry_DoesNotThrow_AndBuildsNothing()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };

        // The editor enables the entity before it enters a world (audit L22): the sprite has no data and no physics yet.
        var exception = Record.Exception(() =>
        {
            entity.IsEnabled = false;
            entity.IsEnabled = true;
            sprite.OnEnabledValueChange();
        });

        Assert.Null(exception);
        Assert.Equal(0, HeldCollisions(sprite));
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void AnEnabledNotificationWithoutOwner_DoesNotThrow()
    {
        var sprite = new StaticSpriteComponent();

        var exception = Record.Exception(() => sprite.OnEnabledValueChange());

        Assert.Null(exception);
    }

    [Fact]
    public void AnEntityThatEntersDisabled_HasNoBody_UntilItIsEnabled()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);

        var (entity, sprite) = EnterSprite(rig, assets, enabled: false);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));
        Assert.Equal(0, ShapeReferences(rig.Physics));

        // The sprite itself is loaded (it is drawn by a disabled entity): only the collisions wait for the activation.
        sprite.InitializeWithWorld(rig.World);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        entity.IsEnabled = true;
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
    }

    [Fact]
    public void EnableDisableEnable_KeepsOneSetOfBodies()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (entity, sprite) = EnterSprite(rig, assets);

        entity.IsEnabled = false;
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));
        Assert.Equal(0, ShapeReferences(rig.Physics));

        entity.IsEnabled = true;
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));

        // A notification that changes nothing (enabled again, called directly) does not append a second set.
        sprite.OnEnabledValueChange();
        sprite.OnEnabledValueChange();
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
        Assert.Equal(2, ShapeReferences(rig.Physics));
    }

    [Fact]
    public void ReloadingTheSpriteAsset_ReplacesTheBodies_InsteadOfAppending()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (_, sprite) = EnterSprite(rig, assets);
        var reloaded = BuildSpriteData(assets.SpriteId, assets.SheetId, new ShapeRectangle(3f, 3f));

        Assert.True(sprite.ReloadSpriteAsset(assets.SpriteId, reloaded));

        Assert.Equal(1, rig.Physics.CollisionObjectCount);
        Assert.Equal(1, HeldCollisions(sprite));
        Assert.Equal(1, ShapeReferences(rig.Physics));
    }

    [Fact]
    public void ReloadingTheSpriteAsset_OfADetachedSprite_BuildsNoBody()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (_, sprite) = EnterSprite(rig, assets);
        sprite.Detach();

        var exception = Record.Exception(() => sprite.ReloadSpriteAsset(assets.SpriteId, assets.Data));

        Assert.Null(exception);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));
    }

    [Fact]
    public void ASpriteRemovedWithoutDisabling_LeavesNoBody_ForTheNextSimulationStep()
    {
        // Audit L39: RemoveComponent on an enabled entity used to leave the ghost volumes in the simulation with a null owner,
        // and the first contact made the dispatch throw. (A live static sprite's volume that is hit throws too, at
        // StaticSpriteComponent.Collisions, which is never created: a defect outside this task, see the report.)
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var host = new Entity { Name = "Host", RootComponent = new TestSceneComponent() };
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = host });
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        host.AddComponent(sprite);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        var target = AddOverlappingBody(rig);
        int targetBodies = rig.Physics.CollisionObjectCount - 2;

        host.RemoveComponent(sprite);
        Assert.Null(sprite.Owner);

        var exception = Record.Exception(() =>
        {
            rig.Physics.Update(1f / 60f);
            rig.Physics.Update(1f / 60f);
        });

        Assert.Null(exception);
        Assert.Equal(targetBodies, rig.Physics.CollisionObjectCount);
        Assert.Empty(target.Collisions);
    }
}
