using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Physics.Bepu;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.TileMap;

/// <summary>
/// A tile map moved, turned or scaled while the game runs takes its collision bodies with it, at the end of the update of
/// its world, before the physics steps (ADR-0585).
/// </summary>
public sealed class TileMapMovedCollisionTests
{
    private readonly ITestOutputHelper _output;

    public TileMapMovedCollisionTests(ITestOutputHelper output) => _output = output;

    public enum Change { Position, Rotation, Scale, ParentMoved }

    [Theory]
    [InlineData(Change.Position)]
    [InlineData(Change.Rotation)]
    [InlineData(Change.Scale)]
    [InlineData(Change.ParentMoved)]
    public void TheBodiesOfAChangedMap_AreThoseOfAMapBuiltThere(Change change)
    {
        var moved = Build(change, out var parent);
        var before = Poses(moved);

        Apply(change, moved.Component, parent);
        Follow(moved);

        var reference = Build(change, out var referenceParent);
        Apply(change, reference.Component, referenceParent);
        Rebuild(reference);

        var after = Poses(moved);
        Assert.NotEqual(before, after);
        Assert.Equal(Poses(reference), after);
    }

    [Theory]
    [InlineData(Change.Position, true)]
    [InlineData(Change.Rotation, true)]
    [InlineData(Change.Scale, false)]
    public void AMovedMapKeepsItsBodies_AndAScaledOneRebuildsThem(Change change, bool kept)
    {
        var fixture = Build(change, out var parent);
        var bodies = Bodies(fixture).ToList();

        Apply(change, fixture.Component, parent);
        Follow(fixture);

        Assert.Equal(bodies.Count, Bodies(fixture).Count);
        Assert.Equal(kept, bodies.SequenceEqual(Bodies(fixture)));
    }

    [Fact]
    public void AMapAtRest_DoesNotTouchItsBodies_NorAllocate()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var bodies = Bodies(fixture).ToList();
        var poses = Poses(fixture);
        for (var i = 0; i < 5; i++)
        {
            Follow(fixture);
        }

        long before = AllocationWindow.Start();
        for (var i = 0; i < 20; i++)
        {
            Follow(fixture);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(bodies, Bodies(fixture));
        Assert.Equal(poses, Poses(fixture));
    }

    [Fact]
    public void ADisabledMap_IsNotFollowed()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        fixture.Component.Owner!.IsEnabled = false;

        fixture.Component.LocalPosition = new Vector3(100f, 0f, 0f);
        Follow(fixture);

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void TheUpdateOfTheWorld_FollowsAMovedMap()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var world = fixture.Component.Owner!.World!;
        var game = world.Game;
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        var gameManager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        typeof(GameManager).GetField("<ViewManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(gameManager, new ViewManager());
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, gameManager);
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(world, fixture.PhysicsWorld);
        var poses = Poses(fixture);

        fixture.Component.LocalPosition = new Vector3(100f, 0f, 0f);
        world.Update(0.02f);

        Assert.NotEqual(poses, Poses(fixture));
    }

    // The body is woken, not carried: nothing holds it to the map it rested on.
    [Fact]
    public void ASleepingBodyRestingOnAMovedMap_WakesUpAndFalls()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var engine = (BepuPhysicsEngine)typeof(PhysicsWorld)
            .GetField("_physicsEngine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.PhysicsWorld)!;
        var highest = Bodies(fixture)
            .Select(tile => engine.Simulation.Statics[((BepuBodyBackend)tile.Backend).StaticHandleOrNull!.Value].BoundingBox)
            .OrderByDescending(bounds => bounds.Max.Y)
            .First();
        var middle = (highest.Min + highest.Max) * 0.5f;
        var matrix = Matrix.CreateTranslation(middle.X, highest.Max.Y + 0.5f, middle.Z);
        var definition = new PhysicsDefinition
        {
            PhysicsType = PhysicsType.Dynamic,
            Mass = 1f,
            ApplyGravity = true,
            Friction = 0.8f,
            SleepThreshold = 0.01f,
        };
        using var box = fixture.PhysicsWorld.AddRigidBody(
            new Box(), Vector3.One, ref matrix, new object(), definition, CollisionProfileIds.WorldDynamic);
        var backend = (BepuBodyBackend)box.Backend;
        for (var step = 0; step < 300; step++)
        {
            fixture.PhysicsWorld.Update(1f / 60f);
        }

        Assert.False(backend.IsAwake);
        float restingY = box.WorldTransform.Translation.Y;

        fixture.Component.LocalPosition = new Vector3(1000f, 0f, 0f);
        Follow(fixture);

        Assert.True(backend.IsAwake);
        for (var step = 0; step < 30; step++)
        {
            fixture.PhysicsWorld.Update(1f / 60f);
        }

        Assert.True(box.WorldTransform.Translation.Y < restingY - 0.5f);
    }

    // A measure, not a limit: the time of one update of a map of a thousand bodies, at rest and moving.
    [Fact]
    public void Measure_AThousandBodies()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture(arrange: (map, tileSet) =>
        {
            var tile = tileSet.GetTileData(2918);
            tile.CollisionType = TileCollisionType.Blocked;
            tile.CollisionShape = new Collision2d
            {
                Shape = new ShapeRectangle(10f, 5f),
            };
            // A thousand cells, one body each, spread over the layers.
            var left = 1000;
            foreach (var layer in map.Layers)
            {
                for (var i = 0; i < layer.tiles.Count; i++)
                {
                    layer.tiles[i] = left-- > 0 ? 2918 : TileMapData.EmptyTileId;
                }
            }
        });
        int count = Bodies(fixture).Count;
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 100; i++)
        {
            Follow(fixture);
        }

        double atRest = watch.Elapsed.TotalMilliseconds / 100;
        watch.Restart();
        for (var i = 0; i < 100; i++)
        {
            fixture.Component.LocalPosition = new Vector3(i + 1, 0f, 0f);
            Follow(fixture);
        }

        _output.WriteLine($"{count} bodies: {atRest:F4} ms at rest, {watch.Elapsed.TotalMilliseconds / 100:F3} ms moving.");
        Assert.Equal(1000, count);
    }

    private static TileMapBreakableTileTests.TileMapFixture Build(Change change, out TransformComponent? parent)
    {
        TransformComponent? created = null;
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture(place: component =>
        {
            if (change == Change.ParentMoved)
            {
                created = new TransformComponent();
                component.Owner!.RootComponent = created;
                created.AddChildComponent(component);
            }
        });
        parent = created;
        return fixture;
    }

    private static void Apply(Change change, TileMapComponent map, TransformComponent? parent)
    {
        switch (change)
        {
            case Change.Position:
                map.LocalPosition = new Vector3(100f, -20f, 3f);
                break;
            case Change.Rotation:
                map.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f);
                break;
            case Change.Scale:
                map.LocalScale = new Vector3(2f, 3f, 1f);
                break;
            default:
                parent!.LocalPosition = new Vector3(100f, 0f, 0f);
                break;
        }
    }

    private static void Follow(TileMapBreakableTileTests.TileMapFixture fixture)
        => fixture.Component.Owner!.World!.FollowMovedTileMaps();

    private static void Rebuild(TileMapBreakableTileTests.TileMapFixture fixture)
    {
        fixture.Component.Owner!.IsEnabled = false;
        fixture.Component.Owner!.IsEnabled = true;
    }

    private static List<PhysicsBody> Bodies(TileMapBreakableTileTests.TileMapFixture fixture)
        => (List<PhysicsBody>)typeof(TileMapComponent)
            .GetField("_collisionObjects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.Component)!;

    // The place and the extent the simulation holds for each body.
    private static List<string> Poses(TileMapBreakableTileTests.TileMapFixture fixture)
    {
        var engine = (BepuPhysicsEngine)typeof(PhysicsWorld)
            .GetField("_physicsEngine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.PhysicsWorld)!;
        return Bodies(fixture).Select(body =>
        {
            var right = body.WorldTransform.Right;
            var bounds = engine.Simulation.Statics[((BepuBodyBackend)body.Backend).StaticHandleOrNull!.Value].BoundingBox;
            return $"{bounds.Min.X:F1} {bounds.Min.Y:F1} {bounds.Max.X:F1} {bounds.Max.Y:F1} | {right.X:F3} {right.Y:F3}";
        }).Order().ToList();
    }
}
