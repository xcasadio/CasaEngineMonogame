#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is exercised on purpose (obsolete since ADR-0257)
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Physics.Bepu;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework.Graphics;
using CasaEngine.Tests.Animation;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0250 for the static sprite: its collision bodies leave the simulation (and give their shape back to the cache)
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

    /// <summary>A proxy that counts the contacts it is told about.</summary>
    private sealed class HitRecorder : GameplayProxy
    {
        public int Hits;
        public int HitsEnded;

        public override void InitializeWithWorld(World world)
        {
        }

        public override void Update(float elapsedTime)
        {
        }

        public override void Draw()
        {
        }

        public override void OnHit(Collision collision) => Hits++;

        public override void OnHitEnded(Collision collision) => HitsEnded++;

        public override void OnBeginPlay(World world)
        {
        }

        public override void OnEndPlay(World world)
        {
        }

        public override IGameplayProxy Clone() => throw new NotSupportedException();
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
    private static CollisionComponent AddOverlappingBody(Rig rig, Microsoft.Xna.Framework.Vector3? position = null)
    {
        var target = new CollisionComponent();
        target.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        target.Fixtures.Add(new ColliderFixture(new Box()) { Tag = "torso" });

        var entity = new Entity { Name = "Target" };
        var root = new TestSceneComponent();
        entity.RootComponent = root;
        root.LocalTransform.Position = position ?? new Microsoft.Xna.Framework.Vector3(0.5f, 0f, 0f);
        root.AddChildComponent(target);
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return target;
    }

    [Theory]
    // Rotation of the volume and of the sprite in degrees, scales of the sprite.
    [InlineData(90f, 0f, 1f, 1f)]
    [InlineData(30f, 0f, 1f, 1f)]
    [InlineData(30f, 20f, 1f, 1f)]
    [InlineData(30f, 0f, -1f, 1f)]
    [InlineData(30f, 0f, 1f, -1f)]
    [InlineData(30f, 0f, -1f, -1f)]
    [InlineData(-45f, 0f, 2f, 2f)]
    [InlineData(90f, 0f, 2f, 1f)]
    [InlineData(0f, 0f, -1f, 1f)]
    public void ATurnedVolume_GivesABodyTurnedAroundItsCentre(float degrees, float spriteDegrees, float scaleX, float scaleY)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        volume.Rotation = degrees;
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        sprite.LocalPosition = new Microsoft.Xna.Framework.Vector3(3f, -2f, 5f);
        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(scaleX, scaleY, 1f);
        sprite.LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
            Microsoft.Xna.Framework.Vector3.UnitZ, Microsoft.Xna.Framework.MathHelper.ToRadians(spriteDegrees));
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });

        AssertTurnedBody(rig, sprite, degrees);
        sprite.Update(0f);
        AssertTurnedBody(rig, sprite, degrees);
    }

    [Theory]
    // Rotation of the volume and of the sprite in degrees, scales of the sprite.
    [InlineData(30f, 0f, 1f, 1f)]
    [InlineData(30f, 20f, 1f, 1f)]
    [InlineData(30f, 0f, -1f, 1f)]
    [InlineData(30f, 0f, 1f, -1f)]
    [InlineData(30f, 0f, -1f, -1f)]
    [InlineData(30f, 0f, 2f, 1f)]
    [InlineData(30f, 0f, -2f, 1f)]
    [InlineData(0f, 0f, -1f, 1f)]
    [InlineData(0f, 0f, 1f, -1f)]
    public void TheDebugOutline_IsTheOutlineOfTheBody(float degrees, float spriteDegrees, float scaleX, float scaleY)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        volume.Rotation = degrees;
        using var rig = new Rig(assets);
        var sprite = EnterTurnedSprite(rig, assets, spriteDegrees, scaleX, scaleY);
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());
        var renderer = new SpriteRendererComponent(game);
        var lines = new Line3dRendererComponent(game);
        typeof(SpriteRendererComponent).GetField("_line3dRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(renderer, lines);
        var world = sprite.WorldMatrixWithScale;

        typeof(SpriteRendererComponent).GetMethod("DrawCollisions", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(renderer, new object[] { assets.Data, world });

        var queued = (System.Collections.IList)typeof(Line3dRendererComponent)
            .GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(lines)!;
        var corners = queued.Cast<object>()
            .Select(line => (Microsoft.Xna.Framework.Vector3)line.GetType().GetProperty("Start")!.GetValue(line)!)
            .ToArray();
        Assert.Equal(4, corners.Length);
        var (body, bounds) = GetBody(rig, sprite);
        Assert.Equal(bounds.Min.X, corners.Min(c => c.X), 2);
        Assert.Equal(bounds.Min.Y, corners.Min(c => c.Y), 2);
        Assert.Equal(bounds.Max.X, corners.Max(c => c.X), 2);
        Assert.Equal(bounds.Max.Y, corners.Max(c => c.Y), 2);
        // The bounds alone do not tell a box from its mirror image: its edges follow the axes of the body too.
        AssertParallel(body.WorldTransform.Right, corners[1] - corners[0]);
        AssertParallel(body.WorldTransform.Up, corners[1] - corners[2]);
    }

    [Theory]
    // Under an uneven scale the size of the box depends on the angle: a new angle resizes the body.
    [InlineData(0f, 90f)]
    [InlineData(90f, 0f)]
    [InlineData(0f, 30f)]
    public void AnAngleChangedInPlay_ResizesTheBody(float degrees, float newDegrees)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        volume.Rotation = degrees;
        using var rig = new Rig(assets);
        var sprite = EnterTurnedSprite(rig, assets, 0f, 2f, 1f);

        volume.Rotation = newDegrees;
        sprite.Update(0f);

        // The same body as a sprite entered with that angle: under an uneven scale a box only approximates the turned image.
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
        var (_, bounds) = GetBody(rig, sprite);
        using var freshRig = new Rig(assets);
        var (_, expected) = GetBody(freshRig, EnterTurnedSprite(freshRig, assets, 0f, 2f, 1f));
        Assert.Equal(expected.Min.X, bounds.Min.X, 3);
        Assert.Equal(expected.Min.Y, bounds.Min.Y, 3);
        Assert.Equal(expected.Max.X, bounds.Max.X, 3);
        Assert.Equal(expected.Max.Y, bounds.Max.Y, 3);
    }

    [Theory]
    // Scale set while the angle changes: no size on one axis, so the body keeps its shape until the scale comes back.
    [InlineData(0f, 1f, 1f, 30f, 0f)]
    [InlineData(2f, 0f, 1f, 30f, 90f)]
    [InlineData(2f, 1f, 0f, 0f, 60f)]
    [InlineData(0f, 0f, 1f, 0f, 45f)]
    public void AnAngleChangedUnderAZeroScale_ResizesTheBodyWhenTheScaleComesBack(float zeroX, float zeroY, float zeroZ,
        float degrees, float newDegrees)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        volume.Rotation = degrees;
        using var rig = new Rig(assets);
        var sprite = EnterTurnedSprite(rig, assets, 0f, 2f, 1f);
        var (body, built) = GetBody(rig, sprite);

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(zeroX, zeroY, zeroZ);
        volume.Rotation = newDegrees;
        sprite.Update(0f);
        sprite.Update(0f);

        var (_, kept) = GetBody(rig, sprite);
        Assert.Equal(built.Max.Z - built.Min.Z, kept.Max.Z - kept.Min.Z, 3);

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(2f, 1f, 1f);
        sprite.Update(0f);

        var (sameBody, bounds) = GetBody(rig, sprite);
        Assert.Same(body, sameBody);
        using var freshRig = new Rig(assets);
        var (_, expected) = GetBody(freshRig, EnterTurnedSprite(freshRig, assets, 0f, 2f, 1f));
        Assert.Equal(expected.Min.X, bounds.Min.X, 3);
        Assert.Equal(expected.Min.Y, bounds.Min.Y, 3);
        Assert.Equal(expected.Max.X, bounds.Max.X, 3);
        Assert.Equal(expected.Max.Y, bounds.Max.Y, 3);
    }

    [Fact]
    public void AnAngleChangingInPlay_KeepsTheContactsOfTheSprite()
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        using var rig = new Rig(assets);
        var sprite = EnterTurnedSprite(rig, assets, 0f, 2f, 1f);
        var proxy = new HitRecorder();
        SetProperty(sprite.Owner, nameof(Entity.GameplayProxy), proxy);
        // A box on the centre of the volume, which the turn does not move.
        AddOverlappingBody(rig, sprite.LocalPosition + new Microsoft.Xna.Framework.Vector3(14f, -5f, 0f));
        rig.Physics.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);
        Assert.Equal(1, proxy.Hits);
        var body = GetBody(rig, sprite).Item1;

        for (var frame = 1; frame <= 10; frame++)
        {
            volume.Rotation = frame * 5f;
            sprite.Update(0f);
            rig.Physics.Update(1f / 30f);
        }

        Assert.Equal(1, proxy.Hits);
        Assert.Equal(0, proxy.HitsEnded);
        Assert.Same(body, GetBody(rig, sprite).Item1);
    }

    [Fact]
    public void AnAngleChangingSlowly_DoesNotLetTheSizeDrift()
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        var volume = assets.Data.CollisionShapes[0];
        volume.Shape = new ShapeRectangle(10f, 4f);
        volume.LocalPosition = new Microsoft.Xna.Framework.Vector2(2f, 3f);
        using var rig = new Rig(assets);
        var sprite = EnterTurnedSprite(rig, assets, 0f, 1.1f, 1f);

        for (var step = 1; step <= 1800; step++)
        {
            volume.Rotation = step * 0.05f;
            sprite.Update(0f);
        }

        // A quarter turn: the 10 units run down, where the scale is 1. The step brings the bounds to the last pose.
        rig.Physics.Update(1f / 30f);
        var (_, bounds) = GetBody(rig, sprite);
        Assert.Equal(10f, bounds.Max.Y - bounds.Min.Y, 2);
        Assert.Equal(4.4f, bounds.Max.X - bounds.Min.X, 2);
    }

    private static StaticSpriteComponent EnterTurnedSprite(Rig rig, SpriteAssets assets, float spriteDegrees, float scaleX,
        float scaleY)
    {
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        sprite.LocalPosition = new Microsoft.Xna.Framework.Vector3(3f, -2f, 5f);
        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(scaleX, scaleY, 1f);
        sprite.LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
            Microsoft.Xna.Framework.Vector3.UnitZ, Microsoft.Xna.Framework.MathHelper.ToRadians(spriteDegrees));
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return sprite;
    }

    private static void AssertParallel(Microsoft.Xna.Framework.Vector3 axis, Microsoft.Xna.Framework.Vector3 edge)
    {
        Assert.Equal(1f, MathF.Abs(Microsoft.Xna.Framework.Vector3.Dot(axis, Microsoft.Xna.Framework.Vector3.Normalize(edge))), 4);
    }

    private static (PhysicsBody, BepuUtilities.BoundingBox) GetBody(Rig rig, StaticSpriteComponent sprite)
    {
        var body = ((System.Collections.Generic.IEnumerable<(Collision2d, PhysicsBody)>)GetField(sprite, "_collisionObjects"))
            .Single().Item2;
        var engine = (BepuPhysicsEngine)GetField(rig.Physics, "_physicsEngine");
        var backend = (BepuBodyBackend)body.Backend;
        var bounds = backend.StaticHandleOrNull is { } still
            ? engine.Simulation.Statics[still].BoundingBox
            : engine.Simulation.Bodies[backend.BodyHandleOrNull!.Value].BoundingBox;
        return (body, bounds);
    }

    // The corners of the 10 by 4 volume at (2, 3), turned clockwise on the image around (7, 5), where the sprite is drawn.
    private static void AssertTurnedBody(Rig rig, StaticSpriteComponent sprite, float degrees)
    {
        var (sin, cos) = MathF.SinCos(Microsoft.Xna.Framework.MathHelper.ToRadians(degrees));
        var world = sprite.WorldMatrixWithScale;
        var min = new Microsoft.Xna.Framework.Vector3(float.MaxValue);
        var max = new Microsoft.Xna.Framework.Vector3(float.MinValue);
        foreach (var (x, y) in new[] { (-5f, -2f), (5f, -2f), (5f, 2f), (-5f, 2f) })
        {
            var corner = new Microsoft.Xna.Framework.Vector3(7f + x * cos - y * sin, -(5f + x * sin + y * cos), 0f);
            var point = Microsoft.Xna.Framework.Vector3.Transform(corner, world);
            min = Microsoft.Xna.Framework.Vector3.Min(min, point);
            max = Microsoft.Xna.Framework.Vector3.Max(max, point);
        }

        var (body, bounds) = GetBody(rig, sprite);

        Assert.Equal(min.X, bounds.Min.X, 2);
        Assert.Equal(min.Y, bounds.Min.Y, 2);
        Assert.Equal(max.X, bounds.Max.X, 2);
        Assert.Equal(max.Y, bounds.Max.Y, 2);
        var widthEdge = Microsoft.Xna.Framework.Vector3.Normalize(
            Microsoft.Xna.Framework.Vector3.TransformNormal(new Microsoft.Xna.Framework.Vector3(cos, -sin, 0f), world));
        Assert.Equal(1f, MathF.Abs(Microsoft.Xna.Framework.Vector3.Dot(widthEdge, body.WorldTransform.Right)), 4);
    }

    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(1f, 0f, 1f)]
    [InlineData(1f, 1f, 0f)]
    public void ASpriteOfZeroSize_HasNoBodyUntilItHasASize(float x, float y, float z)
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        int referencesBefore = ShapeReferences(rig.Physics);
        var sprite = EnterScaledSprite(rig, assets, new Microsoft.Xna.Framework.Vector3(x, y, z));

        sprite.Update(0f);
        sprite.Update(0f);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(referencesBefore, ShapeReferences(rig.Physics));

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(2f, 3f, 1f);
        sprite.Update(0f);
        sprite.Update(0f);

        Assert.Equal(assets.ShapeCount, rig.Physics.CollisionObjectCount);
        Assert.Equal(assets.ShapeCount, HeldCollisions(sprite));
        using var freshRig = new Rig(assets);
        Assert.Equal(BodyPlaces(EnterScaledSprite(freshRig, assets, sprite.LocalScale)), BodyPlaces(sprite));
    }

    [Fact]
    public void ASpriteOfZeroSize_DisabledOrDetached_NeverGetsABody()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = EnterScaledSprite(rig, assets, new Microsoft.Xna.Framework.Vector3(0f, 1f, 1f));

        sprite.Owner.IsEnabled = false;
        sprite.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        sprite.Update(0f);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(0f, 1f, 1f);
        sprite.Owner.IsEnabled = true;
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        sprite.Detach();
        sprite.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        sprite.Update(0f);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void ASpriteWhoseSizeBecomesZero_KeepsItsBodies()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = EnterScaledSprite(rig, assets, Microsoft.Xna.Framework.Vector3.One);

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(0f, 1f, 1f);
        sprite.Update(0f);

        Assert.Equal(assets.ShapeCount, rig.Physics.CollisionObjectCount);
    }

    private static StaticSpriteComponent EnterScaledSprite(Rig rig, SpriteAssets assets, Microsoft.Xna.Framework.Vector3 scale)
    {
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId, LocalScale = scale };
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return sprite;
    }

    [Theory]
    [InlineData(-1f, 1f, false)]
    [InlineData(1f, -1f, false)]
    [InlineData(-1f, -1f, false)]
    [InlineData(-1f, 1f, true)]
    [InlineData(1f, -1f, true)]
    public void AMirroredSprite_HasItsBodyWhereItsPictureIs(float x, float y, bool fromParent)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        assets.Data.PositionInTexture = new Microsoft.Xna.Framework.Rectangle(0, 0, 16, 16);
        assets.Data.Origin = new Microsoft.Xna.Framework.Point(4, 4);
        // The volume covers the whole picture.
        assets.Data.CollisionShapes[0].Shape = new ShapeRectangle(16f, 16f);
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        if (fromParent)
        {
            var parent = new Entity
            {
                RootComponent = new TestSceneComponent { LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, 1f) },
            };
            parent.AddChild(entity);
            entity = parent;
        }
        else
        {
            sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, 1f);
        }

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        rig.Physics.Update(1f / 30f);

        var drawn = sprite.GetBoundingBox();
        var (_, bounds) = GetBody(rig, sprite);
        Assert.Equal(drawn.Min.X, bounds.Min.X, 2);
        Assert.Equal(drawn.Min.Y, bounds.Min.Y, 2);
        Assert.Equal(drawn.Max.X, bounds.Max.X, 2);
        Assert.Equal(drawn.Max.Y, bounds.Max.Y, 2);
    }

    // ADR-0452: the mode changes the drawing only; the body keeps the side the mirrors give it, which the drawing keeps too.
    [Theory]
    [InlineData(-1f, 1f, false)]
    [InlineData(1f, -1f, false)]
    [InlineData(-1f, -1f, false)]
    [InlineData(-1f, 1f, true)]
    [InlineData(1f, -1f, true)]
    public void AMirroredFacingSprite_HasItsBodyOnTheSideOfItsPicture(float x, float y, bool fromParent)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        assets.Data.PositionInTexture = new Microsoft.Xna.Framework.Rectangle(0, 0, 16, 16);
        assets.Data.Origin = new Microsoft.Xna.Framework.Point(4, 4);
        assets.Data.CollisionShapes[0].Shape = new ShapeRectangle(16f, 16f);
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId, Billboard = SpriteBillboardMode.FaceCamera };
        var entity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        if (fromParent)
        {
            var parent = new Entity
            {
                RootComponent = new TestSceneComponent { LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, 1f) },
            };
            parent.AddChild(entity);
            entity = parent;
        }
        else
        {
            sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, 1f);
        }

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        rig.Physics.Update(1f / 30f);

        // The picture is 16 by 16 with its origin at (4, 4): its centre is 4 to the right and 4 under the origin.
        var (_, bounds) = GetBody(rig, sprite);
        Assert.Equal(4f * x, (bounds.Min.X + bounds.Max.X) / 2f, 2);
        Assert.Equal(-4f * y, (bounds.Min.Y + bounds.Max.Y) / 2f, 2);
    }

    // ADR-0426 to ADR-0428: a sprite of a child entity placed by a bone attachment. Its body follows the mirrors of the chain,
    // the mesh included unless the attachment takes its scale in world space, and a zero scale builds nothing and throws nothing.
    [Theory]
    // Scales X of the sprite and of the mesh, absolute scale of the attachment.
    [InlineData(-1f, 1f, false)]
    [InlineData(1f, -1f, false)]
    [InlineData(-1f, -1f, false)]
    [InlineData(1f, -1f, true)]
    [InlineData(-1f, -1f, true)]
    public void AMirroredSpriteUnderABoneAttachment_HasItsBodyWhereItsPictureIs(float spriteX, float meshX, bool absoluteScale)
    {
        using var rig = NewWholeVolumeRig(out var assets);
        var sprite = AddUnderTheHand(rig, assets, new Microsoft.Xna.Framework.Vector3(spriteX, 1f, 1f),
            new Microsoft.Xna.Framework.Vector3(meshX, 1f, 1f), absoluteScale);

        var side = spriteX * (absoluteScale ? 1f : meshX);
        var (_, bounds) = GetBody(rig, sprite);
        Assert.Equal(4f * side, (bounds.Min.X + bounds.Max.X) / 2f - sprite.Position.X, 2);
        Assert.Equal(-4f, (bounds.Min.Y + bounds.Max.Y) / 2f - sprite.Position.Y, 2);
        Assert.Equal(16f, bounds.Max.X - bounds.Min.X, 2);
        Assert.Equal(16f, bounds.Max.Y - bounds.Min.Y, 2);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(1f, 0f)]
    public void ASpriteOfZeroSizeUnderABoneAttachment_ThrowsNothing(float spriteX, float meshX)
    {
        using var rig = NewWholeVolumeRig(out var assets);
        var sprite = AddUnderTheHand(rig, assets, new Microsoft.Xna.Framework.Vector3(spriteX, 1f, 1f),
            new Microsoft.Xna.Framework.Vector3(meshX, 1f, 1f), absoluteScale: false);

        // Its own zero scale builds no body; that of the mesh leaves the body its own size (ADR-0432).
        Assert.Equal(spriteX == 0f ? 0 : 1, rig.Physics.CollisionObjectCount);

        sprite.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        rig.World.Update(0f);

        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    private static Rig NewWholeVolumeRig(out SpriteAssets assets)
    {
        assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        assets.Data.PositionInTexture = new Microsoft.Xna.Framework.Rectangle(0, 0, 16, 16);
        assets.Data.Origin = new Microsoft.Xna.Framework.Point(4, 4);
        assets.Data.CollisionShapes[0].Shape = new ShapeRectangle(16f, 16f);
        return new Rig(assets);
    }

    // A sprite on a child entity that follows the hand of a skinned actor, still at its bind pose.
    private static StaticSpriteComponent AddUnderTheHand(Rig rig, SpriteAssets assets, Microsoft.Xna.Framework.Vector3 spriteScale,
        Microsoft.Xna.Framework.Vector3 meshScale, bool absoluteScale)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(), LocalScale = meshScale };
        mesh.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = BoneAttachmentTestRig.HandBone, AbsoluteScale = absoluteScale });
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId, LocalScale = spriteScale };
        var actor = new Entity { Name = "Actor", RootComponent = mesh };
        actor.AddChild(new Entity { Name = "Held", RootComponent = sprite, ParentAttachmentName = "Grip" });
        rig.World.AddEntity(actor);
        rig.World.Update(0f);
        rig.World.Update(0f);
        rig.Physics.Update(1f / 30f);
        return sprite;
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
    public void UnderAScaledParent_TheBodiesAreWhereTheSpriteIsDrawn()
    {
        var assets = new SpriteAssets();
        using var reference = new Rig(assets);
        using var rig = new Rig(assets);
        var expected = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = new Microsoft.Xna.Framework.Vector3(30f, 0f, 0f),
            LocalScale = new Microsoft.Xna.Framework.Vector3(3f),
        };
        EditorWorldEditingService.AddEntityReference(reference.World,
            new EntityReference { AssetId = Guid.Empty, Entity = new Entity { RootComponent = expected } });
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = new Microsoft.Xna.Framework.Vector3(10f, 0f, 0f),
        };
        var parent = new Entity
        {
            RootComponent = new TestSceneComponent { LocalScale = new Microsoft.Xna.Framework.Vector3(3f) },
        };
        parent.AddChild(new Entity { RootComponent = sprite });

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = parent });

        Assert.Equal(BodyPlaces(expected), BodyPlaces(sprite));
    }

    [Theory]
    [InlineData(90f, 1f)]
    [InlineData(45f, 3f)]
    public void UnderARotatedParent_TheBodiesAreWhereTheSpriteIsDrawn_WithItsOrientation(float degrees, float parentScale)
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = new Microsoft.Xna.Framework.Vector3(10f, 0f, 0f),
        };
        var parentRoot = new TestSceneComponent
        {
            LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
                Microsoft.Xna.Framework.Vector3.UnitZ, Microsoft.Xna.Framework.MathHelper.ToRadians(degrees)),
            LocalScale = new Microsoft.Xna.Framework.Vector3(parentScale),
        };
        var parent = new Entity { RootComponent = parentRoot };
        parent.AddChild(new Entity { RootComponent = sprite });

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        AssertBodiesAreWhereTheSpriteIsDrawn(sprite);

        parentRoot.LocalPosition = new Microsoft.Xna.Framework.Vector3(5f, -7f, 0f);
        sprite.Update(0f);
        AssertBodiesAreWhereTheSpriteIsDrawn(sprite);
    }

    [Theory]
    [InlineData(90f, 1f)]
    [InlineData(45f, 3f)]
    public void ATurnedSpriteWithoutAParent_HasItsBodiesWhereItIsDrawn_WithItsOrientation(float degrees, float scale)
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = new Microsoft.Xna.Framework.Vector3(10f, 4f, 2f),
            LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
                Microsoft.Xna.Framework.Vector3.UnitZ, Microsoft.Xna.Framework.MathHelper.ToRadians(degrees)),
            LocalScale = new Microsoft.Xna.Framework.Vector3(scale),
        };

        EditorWorldEditingService.AddEntityReference(rig.World,
            new EntityReference { AssetId = Guid.Empty, Entity = new Entity { RootComponent = sprite } });
        AssertBodiesAreWhereTheSpriteIsDrawn(sprite);

        sprite.LocalPosition = new Microsoft.Xna.Framework.Vector3(5f, -7f, 0f);
        sprite.LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
            Microsoft.Xna.Framework.Vector3.UnitZ, Microsoft.Xna.Framework.MathHelper.ToRadians(-degrees));
        sprite.Update(0f);
        AssertBodiesAreWhereTheSpriteIsDrawn(sprite);
    }

    // Any axis, a scale that differs on each axis, a hotspot away from the corner and a circle next to rectangles.
    [Fact]
    public void ATurnedSpriteWithAnOriginAndACircle_HasItsBodiesWhereItIsDrawn()
    {
        var assets = new SpriteAssets();
        assets.Data.Origin = new Microsoft.Xna.Framework.Point(7, -3);
        assets.Data.CollisionShapes.Add(new Collision2d
        {
            LocalPosition = new Microsoft.Xna.Framework.Vector2(9f, 6f),
            Shape = new ShapeCircle { Radius = 4f },
            ProfileName = CollisionProfileNames.AttackVolume,
        });
        using var rig = new Rig(assets);
        var rotation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(
            Microsoft.Xna.Framework.Vector3.Normalize(new Microsoft.Xna.Framework.Vector3(1f, 2f, 3f)),
            Microsoft.Xna.Framework.MathHelper.ToRadians(50f));
        var scale = new Microsoft.Xna.Framework.Vector3(2f, 3f, 1.5f);
        var position = new Microsoft.Xna.Framework.Vector3(10f, 4f, 2f);
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = position,
            LocalOrientation = rotation,
            LocalScale = scale,
        };

        EditorWorldEditingService.AddEntityReference(rig.World,
            new EntityReference { AssetId = Guid.Empty, Entity = new Entity { RootComponent = sprite } });

        // Centres in the frame of the sprite: the top-left corner of the volume plus its half size, minus the origin,
        // y downwards in the asset and upwards in the world.
        var centres = new[]
        {
            new Microsoft.Xna.Framework.Vector3(0.5f - 7f, -(0.5f + 3f), 0f),
            new Microsoft.Xna.Framework.Vector3(1f - 7f, -(1f + 3f), 0f),
            new Microsoft.Xna.Framework.Vector3(9f + 4f - 7f, -(6f + 4f + 3f), 0f),
        };
        var turn = Microsoft.Xna.Framework.Matrix.CreateFromQuaternion(rotation);
        var bodies = BodyTransforms(sprite);
        Assert.Equal(centres.Length, bodies.Count);
        for (int i = 0; i < centres.Length; i++)
        {
            AssertClose(position + Microsoft.Xna.Framework.Vector3.Transform(centres[i] * scale, turn), bodies[i].Translation);
            AssertClose(turn.Right, bodies[i].Right);
            AssertClose(turn.Up, bodies[i].Up);
            AssertClose(turn.Backward, bodies[i].Backward);
        }
    }

    // A sprite that is not turned keeps the places it had: the offsets along the world axes, scaled.
    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(3f, 2f)]
    [InlineData(0.5f, 4f)]
    public void ASpriteThatIsNotTurned_KeepsItsBodiesAlongTheWorldAxes(float scaleX, float scaleY)
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalPosition = new Microsoft.Xna.Framework.Vector3(10f, 4f, 2f),
            LocalScale = new Microsoft.Xna.Framework.Vector3(scaleX, scaleY, 1f),
        };

        EditorWorldEditingService.AddEntityReference(rig.World,
            new EntityReference { AssetId = Guid.Empty, Entity = new Entity { RootComponent = sprite } });

        var bodies = BodyTransforms(sprite);
        Assert.Equal(2, bodies.Count);
        for (int i = 0; i < bodies.Count; i++)
        {
            float half = (i + 1) * 0.5f;
            AssertClose(new Microsoft.Xna.Framework.Vector3(10f + half * scaleX, 4f - half * scaleY, 2f), bodies[i].Translation);
            AssertClose(Microsoft.Xna.Framework.Vector3.Right, bodies[i].Right);
            AssertClose(Microsoft.Xna.Framework.Vector3.Up, bodies[i].Up);
        }
    }

    // The volumes of the test sprite are squares of side 1 and 2 at the top-left corner of a sprite of origin zero.
    private static void AssertBodiesAreWhereTheSpriteIsDrawn(StaticSpriteComponent sprite)
    {
        var bodies = BodyTransforms(sprite);
        Assert.Equal(2, bodies.Count);
        var turn = Microsoft.Xna.Framework.Matrix.CreateFromQuaternion(sprite.Orientation);

        for (int i = 0; i < bodies.Count; i++)
        {
            float half = (i + 1) * 0.5f;
            var drawn = Microsoft.Xna.Framework.Vector3.Transform(
                new Microsoft.Xna.Framework.Vector3(half, -half, 0f), sprite.WorldMatrixWithScale);
            AssertClose(drawn, bodies[i].Translation);
            AssertClose(turn.Right, bodies[i].Right);
            AssertClose(turn.Up, bodies[i].Up);
        }
    }

    private static void AssertClose(Microsoft.Xna.Framework.Vector3 expected, Microsoft.Xna.Framework.Vector3 actual)
    {
        Assert.True(Microsoft.Xna.Framework.Vector3.Distance(expected, actual) < 1e-3f, $"Expected {expected}, got {actual}.");
    }

    private static List<Microsoft.Xna.Framework.Matrix> BodyTransforms(StaticSpriteComponent sprite)
    {
        var transforms = new List<Microsoft.Xna.Framework.Matrix>();
        foreach (var item in (IEnumerable)GetField(sprite, "_collisionObjects"))
        {
            var body = (CasaEngine.Engine.Physics.PhysicsBody)item.GetType().GetField("Item2")!.GetValue(item)!;
            transforms.Add(body.WorldTransform);
        }

        return transforms;
    }

    private static List<Microsoft.Xna.Framework.Vector3> BodyPlaces(StaticSpriteComponent sprite)
    {
        var places = new List<Microsoft.Xna.Framework.Vector3>();
        foreach (var item in (IEnumerable)GetField(sprite, "_collisionObjects"))
        {
            var body = (CasaEngine.Engine.Physics.PhysicsBody)item.GetType().GetField("Item2")!.GetValue(item)!;
            places.Add(body.WorldTransform.Translation);
        }

        Assert.NotEmpty(places);
        return places;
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
        // and the first contact made the dispatch throw. (The contacts of a live static sprite are covered by the tests
        // that follow: ADR-0254.)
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

    /// <summary>Two overlapping static sprites and a kinetic body in contact with both, each entity with a proxy that counts its contacts.</summary>
    private sealed class ContactScene : IDisposable
    {
        public ContactScene(SpriteAssets assets)
        {
            Rig = new Rig(assets);
            (EntityA, SpriteA) = EnterSprite(Rig, assets);
            (EntityB, SpriteB) = EnterSprite(Rig, assets);
            Target = AddOverlappingBody(Rig);
            ProxyA = Record(EntityA);
            ProxyB = Record(EntityB);
            ProxyTarget = Record(Target.Owner!);
        }

        public Rig Rig { get; }
        public Entity EntityA { get; }
        public Entity EntityB { get; }
        public StaticSpriteComponent SpriteA { get; }
        public StaticSpriteComponent SpriteB { get; }
        public CollisionComponent Target { get; }
        public HitRecorder ProxyA { get; }
        public HitRecorder ProxyB { get; }
        public HitRecorder ProxyTarget { get; }

        public void Step(int count)
        {
            // 1/30 s: a step of exactly 1/60 s can fall just under the fixed step of the engine and run nothing.
            for (int i = 0; i < count; i++)
            {
                Rig.Physics.Update(1f / 30f);
            }
        }

        public void Dispose() => Rig.Dispose();

        private static HitRecorder Record(Entity entity)
        {
            var recorder = new HitRecorder();
            SetProperty(entity, nameof(Entity.GameplayProxy), recorder);
            return recorder;
        }
    }

    [Fact]
    public void ContactsOfOverlappingStaticSprites_AreHeldAndDispatchedOnce_ThenEnded()
    {
        // ADR-0254: the Collisions set of a static sprite used to be null, so the first contact made SendEvents throw.
        var assets = new SpriteAssets();
        using var scene = new ContactScene(assets);

        var exception = Record.Exception(() => scene.Step(5));

        Assert.Null(exception);
        Assert.NotEmpty(scene.SpriteA.Collisions);
        Assert.NotEmpty(scene.SpriteB.Collisions);
        Assert.NotEmpty(scene.Target.Collisions);
        // Each contact of a body is told once to the proxy of its entity, however many steps it lasts.
        Assert.Equal(scene.SpriteA.Collisions.Count, scene.ProxyA.Hits);
        Assert.Equal(scene.SpriteB.Collisions.Count, scene.ProxyB.Hits);
        Assert.Equal(0, scene.ProxyA.HitsEnded);
        Assert.Equal(0, scene.ProxyB.HitsEnded);

        int hitsA = scene.ProxyA.Hits;
        int hitsB = scene.ProxyB.Hits;
        scene.Step(5);
        Assert.Equal(hitsA, scene.ProxyA.Hits);
        Assert.Equal(hitsB, scene.ProxyB.Hits);

        // The contacts end: the kinetic body and the second sprite leave the simulation.
        scene.Target.DisablePhysics();
        scene.SpriteB.Detach();
        scene.Step(2);

        Assert.Empty(scene.SpriteA.Collisions);
        Assert.Empty(scene.SpriteB.Collisions);
        Assert.Equal(hitsA, scene.ProxyA.Hits);
        Assert.Equal(hitsA, scene.ProxyA.HitsEnded);
        Assert.Equal(hitsB, scene.ProxyB.Hits);
        Assert.Equal(hitsB, scene.ProxyB.HitsEnded);
    }

    [Fact]
    public void ContactsOfAStaticSprite_EndWhenTheOtherBodyMovesAway()
    {
        // The natural end of a contact: the collision is deprecated by a step, it is not removed with a component.
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (entity, sprite) = EnterSprite(rig, assets);
        var proxy = new HitRecorder();
        SetProperty(entity, nameof(Entity.GameplayProxy), proxy);
        var target = AddOverlappingBody(rig);

        rig.Physics.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);

        Assert.NotEmpty(sprite.Collisions);
        int hits = proxy.Hits;
        Assert.Equal(sprite.Collisions.Count, hits);

        var root = target.Owner!.RootComponent!;
        root.LocalTransform.Position = new Microsoft.Xna.Framework.Vector3(100f, 0f, 0f);
        root.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);

        Assert.Empty(sprite.Collisions);
        Assert.Equal(hits, proxy.Hits);
        Assert.Equal(hits, proxy.HitsEnded);
    }

    [Fact]
    public void DetachOfAStaticSprite_InContact_EndsTheContactWithoutException()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (entity, sprite) = EnterSprite(rig, assets);
        var proxy = new HitRecorder();
        SetProperty(entity, nameof(Entity.GameplayProxy), proxy);
        var target = AddOverlappingBody(rig);
        var targetProxy = new HitRecorder();
        SetProperty(target.Owner!, nameof(Entity.GameplayProxy), targetProxy);
        rig.Physics.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);
        Assert.NotEmpty(sprite.Collisions);
        Assert.NotEmpty(target.Collisions);
        int hits = proxy.Hits;
        Assert.True(hits > 0);

        var exception = Record.Exception(() =>
        {
            sprite.Detach();
            rig.Physics.Update(1f / 30f);
        });

        Assert.Null(exception);
        Assert.Empty(sprite.Collisions);
        Assert.Empty(target.Collisions);
        Assert.Equal(hits, proxy.Hits);
        Assert.Equal(hits, proxy.HitsEnded);
        Assert.Equal(targetProxy.Hits, targetProxy.HitsEnded);
    }

    [Fact]
    public void ACloneOfAStaticSprite_HasItsOwnEmptyCollisionSet()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (_, sprite) = EnterSprite(rig, assets);
        AddOverlappingBody(rig);
        rig.Physics.Update(1f / 30f);
        rig.Physics.Update(1f / 30f);
        Assert.NotEmpty(sprite.Collisions);

        var clone = new StaticSpriteComponent(sprite);

        Assert.NotNull(clone.Collisions);
        Assert.NotSame(sprite.Collisions, clone.Collisions);
        Assert.Empty(clone.Collisions);
        Assert.NotEmpty(sprite.Collisions);
    }

    [Fact]
    public void ANewStaticSprite_HasAnEmptyCollisionSet()
    {
        var sprite = new StaticSpriteComponent();

        Assert.NotNull(sprite.Collisions);
        Assert.Empty(sprite.Collisions);
    }

    // ---- ADR-0257: the collision bodies follow the enabled state the entity inherits (task B5, G2) ----

    /// <summary>A grandparent, a parent and a child entity that carries the sprite; none of them has entered yet.</summary>
    private static (Entity Grandparent, Entity Parent, Entity Child, StaticSpriteComponent Sprite) CreateSpriteFamily(SpriteAssets assets)
    {
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        var child = new Entity { Name = "child", RootComponent = sprite };
        var parent = new Entity { Name = "parent", RootComponent = new TestSceneComponent() };
        var grandparent = new Entity { Name = "grandparent", RootComponent = new TestSceneComponent() };
        parent.AddChild(child);
        grandparent.AddChild(parent);
        return (grandparent, parent, child, sprite);
    }

    private static void Enter(Rig rig, Entity entity)
    {
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
    }

    [Theory]
    [InlineData("self")]
    [InlineData("parent")]
    [InlineData("grandparent")]
    public void DisablingTheEntityOrAnAncestor_RemovesTheBodies_AndEnablingBuildsOneSetAgain(string whichEntity)
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        int referencesBefore = ShapeReferences(rig.Physics);
        var (grandparent, parent, child, sprite) = CreateSpriteFamily(assets);
        Enter(rig, grandparent);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        var toggled = whichEntity switch { "self" => child, "parent" => parent, _ => grandparent };

        toggled.IsEnabled = false;

        // An ancestor disabled: the child keeps its own flag and loses its bodies all the same (audit L10).
        Assert.Equal(whichEntity == "self" ? false : true, child.IsEnabled);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));
        Assert.Equal(referencesBefore, ShapeReferences(rig.Physics));

        toggled.IsEnabled = true;

        Assert.Equal(2, rig.Physics.CollisionObjectCount);
        Assert.Equal(2, HeldCollisions(sprite));
        Assert.Equal(referencesBefore + 2, ShapeReferences(rig.Physics));
    }

    [Fact]
    public void AnEntityThatEntersUnderADisabledParent_HasNoBody_UntilTheParentIsEnabled()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (grandparent, parent, _, sprite) = CreateSpriteFamily(assets);
        parent.IsEnabled = false;

        Enter(rig, grandparent);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));

        parent.IsEnabled = true;

        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EveryExitPath_RemovesTheBodies()
    {
        var assets = new SpriteAssets();

        // RemoveEntityImmediate.
        using (var rig = new Rig(assets))
        {
            var (grandparent, _, _, sprite) = CreateSpriteFamily(assets);
            Enter(rig, grandparent);
            EditorWorldEditingService.RemoveEntity(rig.World, grandparent);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
        }

        // ClearEntities.
        using (var rig = new Rig(assets))
        {
            var (grandparent, _, _, sprite) = CreateSpriteFamily(assets);
            Enter(rig, grandparent);
            rig.World.ClearEntities(clearReferences: true);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
        }

        // Destroy of the root, then the world update.
        using (var rig = new Rig(assets))
        {
            var (grandparent, _, _, sprite) = CreateSpriteFamily(assets);
            Enter(rig, grandparent);
            grandparent.Destroy();
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            rig.World.Update(1f / 60f);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
        }

        // Destroy of the child entity, then the world update.
        using (var rig = new Rig(assets))
        {
            var (grandparent, _, child, sprite) = CreateSpriteFamily(assets);
            Enter(rig, grandparent);
            child.Destroy();
            rig.World.Update(1f / 60f);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
        }

        // RemoveChild of the child entity.
        using (var rig = new Rig(assets))
        {
            var (grandparent, parent, child, sprite) = CreateSpriteFamily(assets);
            Enter(rig, grandparent);
            parent.RemoveChild(child);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Equal(0, HeldCollisions(sprite));
        }
    }

    [Fact]
    public void AReloadedSpriteOfADisabledEntity_BuildsNoBody_UntilTheEntityIsEnabled()
    {
        var assets = new SpriteAssets();
        using var rig = new Rig(assets);
        var (entity, sprite) = EnterSprite(rig, assets);
        entity.IsEnabled = false;

        sprite.ReloadSpriteAsset(assets.SpriteId, assets.Data);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        Assert.Equal(0, HeldCollisions(sprite));

        entity.IsEnabled = true;

        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Theory]
    [InlineData(-1f, 1f, 0f)]
    [InlineData(1f, -1f, 0f)]
    [InlineData(-1f, 1f, 30f)]
    [InlineData(1f, -1f, 30f)]
    public void ATurnedSpriteUnderAMirroringParent_HasItsBodyAlongThePicture(float x, float y, float volumeDegrees)
    {
        var assets = OneVolume(volumeDegrees);
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        sprite.LocalOrientation = Microsoft.Xna.Framework.Quaternion.CreateFromAxisAngle(Microsoft.Xna.Framework.Vector3.UnitZ, 0.5f);
        var parent = new Entity
        {
            RootComponent = new TestSceneComponent { LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, 1f) },
        };
        parent.AddChild(new Entity { RootComponent = sprite });
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        sprite.Update(0f);

        var body = GetBody(rig, sprite).Item1;

        // The volume turns clockwise on the image.
        var (sin, cos) = MathF.SinCos(Microsoft.Xna.Framework.MathHelper.ToRadians(volumeDegrees));
        var drawn = sprite.WorldMatrixWithScale;
        AssertParallel(body.WorldTransform.Right,
            Microsoft.Xna.Framework.Vector3.TransformNormal(new Microsoft.Xna.Framework.Vector3(cos, -sin, 0f), drawn));
        AssertParallel(body.WorldTransform.Up,
            Microsoft.Xna.Framework.Vector3.TransformNormal(new Microsoft.Xna.Framework.Vector3(sin, cos, 0f), drawn));
    }

    [Fact]
    public void ABodyBuiltOnceASpriteHasASize_FollowsTheScale()
    {
        var assets = OneVolume(0f);
        using var rig = new Rig(assets);
        var sprite = EnterScaledSprite(rig, assets, Microsoft.Xna.Framework.Vector3.Zero);

        foreach (var scale in new[] { 0.1f, 1f, 2f })
        {
            sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(scale);
            sprite.Update(0f);
            AssertSize(10f * scale, 4f * scale, rig, sprite);
        }

        // Nothing changes: the body is left as it is, without allocating.
        for (var i = 0; i < 100; i++)
        {
            sprite.Update(0f);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 1000; i++)
        {
            sprite.Update(0f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    // Disabled with a body built late, disabled while still waiting for a size, and reloaded.
    [InlineData("disabled once built")]
    [InlineData("disabled while waiting")]
    [InlineData("reloaded")]
    public void ASpriteThatLackedASize_StillFollowsTheScaleOnceItsBodyIsRebuilt(string rebuild)
    {
        var assets = OneVolume(0f);
        using var rig = new Rig(assets);
        var sprite = EnterScaledSprite(rig, assets, Microsoft.Xna.Framework.Vector3.Zero);
        sprite.Owner.IsEnabled = rebuild != "disabled while waiting";

        sprite.LocalScale = new Microsoft.Xna.Framework.Vector3(0.5f);
        sprite.Update(0f);
        if (rebuild == "reloaded")
        {
            sprite.ReloadSpriteAsset(assets.SpriteId, assets.Data);
        }
        else
        {
            sprite.Owner.IsEnabled = false;
            sprite.Owner.IsEnabled = true;
        }

        sprite.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        sprite.Update(0f);

        AssertSize(10f, 4f, rig, sprite);
    }

    [Fact]
    public void ATurnedVolumeBuiltUnderAParentOfNoSize_TakesItsTurnedSizeBack()
    {
        var assets = OneVolume(90f);
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = assets.SpriteId,
            LocalScale = new Microsoft.Xna.Framework.Vector3(2f, 1f, 1f),
        };
        var parent = new Entity
        {
            RootComponent = new TestSceneComponent { LocalScale = Microsoft.Xna.Framework.Vector3.Zero },
        };
        parent.AddChild(new Entity { RootComponent = sprite });
        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        sprite.Update(0f);

        parent.RootComponent.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        sprite.Update(0f);

        // The width of the volume lies along Y, which is not stretched, and its height along X, stretched twice.
        AssertSize(8f, 10f, rig, sprite);
    }

    [Fact]
    public void AScaleUnderTheThreshold_GivesNoBody()
    {
        var assets = OneVolume(0f);
        using var rig = new Rig(assets);
        var sprite = EnterScaledSprite(rig, assets, new Microsoft.Xna.Framework.Vector3(1e-7f, 1f, 1f));

        sprite.Update(0f);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void AParentOfNoSize_DoesNotDelayTheBodyOfASprite()
    {
        var assets = OneVolume(0f);
        using var rig = new Rig(assets);
        var sprite = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId };
        var parent = new Entity
        {
            RootComponent = new TestSceneComponent { LocalScale = Microsoft.Xna.Framework.Vector3.Zero },
        };
        parent.AddChild(new Entity { RootComponent = sprite });

        EditorWorldEditingService.AddEntityReference(rig.World, new EntityReference { AssetId = Guid.Empty, Entity = parent });

        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    // One volume of 10 by 4.
    private static SpriteAssets OneVolume(float degrees)
    {
        var assets = new SpriteAssets();
        assets.Data.CollisionShapes.RemoveAt(1);
        assets.Data.CollisionShapes[0].Shape = new ShapeRectangle(10f, 4f);
        assets.Data.CollisionShapes[0].Rotation = degrees;
        return assets;
    }

    private static void AssertSize(float width, float height, Rig rig, StaticSpriteComponent sprite)
    {
        rig.Physics.Update(1f / 30f);
        var bounds = GetBody(rig, sprite).Item2;
        Assert.Equal(width, bounds.Max.X - bounds.Min.X, 2);
        Assert.Equal(height, bounds.Max.Y - bounds.Min.Y, 2);
    }
}
