using System.Reflection;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Physics.Bepu;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.TileMap;

/// <summary>
/// A tile map mirrored by its own scale or by a parent: its collision bodies are built, keep a positive size, and cover the
/// rectangles the map is drawn on.
/// </summary>
public class TileMapMirroredCollisionTests
{
    private const int MergedTileId = 2910;
    private const int ShapedTileId = 2918;

    public enum Placement { Alone, UnderAParentComponent, UnderAParentEntity }

    [Theory]
    [InlineData(-1f, 1f, 1f, 0f)]
    [InlineData(1f, -1f, 1f, 0f)]
    [InlineData(-1f, -1f, 1f, 0f)]
    [InlineData(-1f, 1f, 1f, 30f)]
    [InlineData(1f, -1f, 1f, 30f)]
    [InlineData(-1f, 1f, -1f, 30f)]
    [InlineData(1f, 1f, 1f, 30f)]
    [InlineData(1f, 1f, 1f, 0f)]
    public void TheBodies_CoverWhatIsDrawn(float scaleX, float scaleY, float scaleZ, float degrees)
    {
        var scale = new Vector3(scaleX, scaleY, scaleZ);
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees));
        foreach (var placement in new[] { Placement.Alone, Placement.UnderAParentComponent, Placement.UnderAParentEntity })
        {
            var fixture = Build(component => Place(component, placement, scale, rotation));
            var world = fixture.Component.WorldMatrixWithScale;
            var bodies = (List<PhysicsBody>)typeof(TileMapComponent)
                .GetField("_collisionObjects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.Component)!;

            Assert.Equal(2, bodies.Count);
            // Three merged cells, then the authored rectangle of the fifth cell of the row.
            float tile = fixture.TileSet.TileSize.Width;
            AssertCovers(fixture, bodies, world, tile, tile, 3f * tile, tile);
            AssertCovers(fixture, bodies, world, 5f * tile + 2f, tile + 3f, 10f, 5f);
        }
    }

    private static TileMapBreakableTileTests.TileMapFixture Build(Action<TileMapComponent> place)
        => TileMapBreakableTileTests.BuildTileMapFixture(place: place, arrange: (map, tileSet) =>
        {
            foreach (var layer in map.Layers)
            {
                for (var i = 0; i < layer.tiles.Count; i++)
                {
                    layer.tiles[i] = TileMapData.EmptyTileId;
                }
            }

            var row = map.Layers[TileMapBreakableTileTests.GrassLayerIndex].tiles;
            var first = map.MapSize.Width + 1;
            row[first] = row[first + 1] = row[first + 2] = MergedTileId;
            row[first + 4] = ShapedTileId;

            var merged = tileSet.GetTileData(MergedTileId);
            merged.CollisionType = TileCollisionType.Blocked;
            merged.CollisionShape = null;
            var shaped = tileSet.GetTileData(ShapedTileId);
            shaped.CollisionType = TileCollisionType.Blocked;
            shaped.CollisionShape = new Collision2d { LocalPosition = new Vector2(2f, 3f), Shape = new ShapeRectangle(10f, 5f) };
        });

    private static void Place(TileMapComponent component, Placement placement, Vector3 scale, Quaternion rotation)
    {
        var position = new Vector3(3f, -2f, 5f);
        component.LocalOrientation = rotation;
        if (placement == Placement.Alone)
        {
            component.LocalPosition = position;
            component.LocalScale = scale;
            return;
        }

        var parent = new TransformComponent { LocalPosition = position, LocalScale = scale };
        if (placement == Placement.UnderAParentComponent)
        {
            var entity = component.Owner;
            entity.RootComponent = parent;
            parent.AddChildComponent(component);
        }
        else
        {
            new Entity { RootComponent = parent }.AddChild(component.Owner);
        }
    }

    private static void AssertCovers(TileMapBreakableTileTests.TileMapFixture fixture, List<PhysicsBody> bodies, Matrix world,
        float left, float top, float width, float height)
    {
        var drawnMin = new Vector2(float.MaxValue);
        var drawnMax = new Vector2(float.MinValue);
        for (var corner = 0; corner < 4; corner++)
        {
            var point = Vector3.Transform(new Vector3(left + width * (corner % 2), -top - height * (corner / 2), 0f), world);
            drawnMin = Vector2.Min(drawnMin, new Vector2(point.X, point.Y));
            drawnMax = Vector2.Max(drawnMax, new Vector2(point.X, point.Y));
        }

        var engine = (BepuPhysicsEngine)typeof(PhysicsWorld)
            .GetField("_physicsEngine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.PhysicsWorld)!;
        var center = (drawnMin + drawnMax) / 2f;
        var body = bodies.MinBy(b => Vector2.Distance(center, new Vector2(b.WorldTransform.Translation.X, b.WorldTransform.Translation.Y)))!;
        var bounds = engine.Simulation.Statics[((BepuBodyBackend)body.Backend).StaticHandleOrNull!.Value].BoundingBox;

        AssertClose(drawnMin, new Vector2(bounds.Min.X, bounds.Min.Y));
        AssertClose(drawnMax, new Vector2(bounds.Max.X, bounds.Max.Y));
        // Bounds do not tell an angle from its opposite: the edges of the box run along the drawn ones.
        AssertParallel(world.Right, body.WorldTransform.Right);
        AssertParallel(world.Up, body.WorldTransform.Up);
    }

    private static void AssertClose(Vector2 expected, Vector2 actual)
        => Assert.True(Vector2.Distance(expected, actual) < 1e-2f, $"Expected {expected}, got {actual}.");

    private static void AssertParallel(Vector3 expected, Vector3 actual)
        => Assert.True(MathF.Abs(Vector3.Dot(Vector3.Normalize(expected), Vector3.Normalize(actual))) > 0.9999f,
            $"Expected the axis {Vector3.Normalize(expected)}, got {actual}.");
}
