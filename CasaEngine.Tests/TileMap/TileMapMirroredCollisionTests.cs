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
    // Signs of the mirrors, size of the map, axis (0 X, 1 Y, 2 Z) and angle of its rotation.
    [InlineData(-1f, 1f, 1f, 1f, 2, 0f)]
    [InlineData(1f, -1f, 1f, 1f, 2, 0f)]
    [InlineData(-1f, -1f, 1f, 1f, 2, 0f)]
    [InlineData(-1f, 1f, 1f, 1f, 2, 30f)]
    [InlineData(1f, -1f, 1f, 1f, 2, 30f)]
    [InlineData(-1f, 1f, -1f, 1f, 2, 30f)]
    [InlineData(1f, 1f, 1f, 1f, 2, 30f)]
    [InlineData(1f, 1f, 1f, 1f, 2, 0f)]
    [InlineData(-1f, 1f, 1f, 2f, 2, 30f)]
    [InlineData(1f, -1f, 1f, 0.5f, 2, 0f)]
    [InlineData(-1f, 1f, 1f, 2f, 0, 30f)]
    [InlineData(1f, -1f, 1f, 2f, 1, 30f)]
    [InlineData(1f, 1f, -1f, 1f, 0, 40f)]
    public void TheBodies_CoverWhatIsDrawn(float scaleX, float scaleY, float scaleZ, float size, int axis, float degrees)
    {
        var scale = new Vector3(scaleX, scaleY, scaleZ);
        var rotationAxis = axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ;
        var rotation = Quaternion.CreateFromAxisAngle(rotationAxis, MathHelper.ToRadians(degrees));
        foreach (var placement in new[] { Placement.Alone, Placement.UnderAParentComponent, Placement.UnderAParentEntity })
        {
            var fixture = Build(component => Place(component, placement, scale, size, rotation));
            var world = fixture.Component.WorldMatrixWithScale;
            var bodies = Bodies(fixture);

            Assert.Equal(2, bodies.Count);
            // Three merged cells, then the authored rectangle of the fifth cell of the row.
            float tile = fixture.TileSet.TileSize.Width;
            AssertCovers(fixture, bodies, world, size, tile, tile, 3f * tile, tile);
            AssertCovers(fixture, bodies, world, size, 5f * tile + 2f, tile + 3f, 10f, 5f);
        }
    }

    [Fact]
    public void AMirroringParentWithAFlatAxis_LeavesTheBodiesAFinitePose()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver4);
        var fixture = Build(component => Place(component, Placement.UnderAParentComponent, new Vector3(-1f, 0f, 1f), 1f, rotation));
        var bodies = Bodies(fixture);

        Assert.Equal(2, bodies.Count);
        foreach (var body in bodies)
        {
            var pose = body.WorldTransform;
            Assert.Equal(1f, pose.Right.Length(), 3);
            Assert.Equal(1f, pose.Up.Length(), 3);
            Assert.Equal(0f, Vector3.Dot(pose.Right, pose.Up), 3);
        }
    }

    [Theory]
    // The rectangle sits 2 and 3 pixels from the top left corner of a 32 pixel cell, and is 10 by 5.
    [InlineData(TileCellFlags.FlipHorizontal, 20f, 3f)]
    [InlineData(TileCellFlags.FlipVertical, 2f, 24f)]
    [InlineData(TileCellFlags.FlipHorizontal | TileCellFlags.FlipVertical, 20f, 24f)]
    // Imported but never drawn: the image stays in place, and so does the body.
    [InlineData(TileCellFlags.FlipDiagonal, 2f, 3f)]
    public void TheBodyOfAFlippedTile_IsWhereItsImageIsDrawn(TileCellFlags flags, float left, float top)
    {
        // Flags of the loaded map, then flags changed while the map is running.
        foreach (var changedAtRunTime in new[] { false, true })
        {
            var fixture = Build(component => component.LocalPosition = new Vector3(3f, -2f, 5f),
                changedAtRunTime ? TileCellFlags.None : flags);
            var layer = TileMapBreakableTileTests.GrassLayerIndex;
            if (changedAtRunTime)
            {
                fixture.Component.SetTileFlags(layer, 5, 1, flags);
            }

            float tile = fixture.TileSet.TileSize.Width;
            Assert.Equal(32f, tile);
            var bodies = Bodies(fixture);
            Assert.Equal(2, bodies.Count);
            AssertCovers(fixture, bodies, fixture.Component.WorldMatrixWithScale, 1f, 5f * tile + left, tile + top, 10f, 5f);
        }
    }

    [Theory]
    // Rotation of the volume in degrees, flips of the cell, scales of the map.
    [InlineData(90f, TileCellFlags.None, 1f, 1f)]
    [InlineData(30f, TileCellFlags.None, 1f, 1f)]
    [InlineData(-45f, TileCellFlags.None, 2f, 2f)]
    [InlineData(30f, TileCellFlags.FlipHorizontal, 1f, 1f)]
    [InlineData(30f, TileCellFlags.FlipVertical, 1f, 1f)]
    [InlineData(30f, TileCellFlags.FlipHorizontal | TileCellFlags.FlipVertical, 1f, 1f)]
    [InlineData(30f, TileCellFlags.None, -1f, 1f)]
    [InlineData(30f, TileCellFlags.None, 1f, -1f)]
    [InlineData(30f, TileCellFlags.FlipHorizontal, -1f, 1f)]
    [InlineData(90f, TileCellFlags.None, 2f, 1f)]
    public void TheBodyOfATurnedVolume_TurnsAroundItsCentre(float degrees, TileCellFlags flags, float scaleX, float scaleY)
    {
        // Flags of the loaded map, then flags changed while the map is running.
        foreach (var changedAtRunTime in new[] { false, true })
        {
            var fixture = Build(component =>
            {
                component.LocalPosition = new Vector3(3f, -2f, 5f);
                component.LocalScale = new Vector3(scaleX, scaleY, 1f);
            }, changedAtRunTime ? TileCellFlags.None : flags, degrees);
            if (changedAtRunTime)
            {
                fixture.Component.SetTileFlags(TileMapBreakableTileTests.GrassLayerIndex, 5, 1, flags);
            }

            // The centre of the 10 by 5 rectangle 2 and 3 pixels from the corner of the fifth cell, flipped inside it.
            var flipH = (flags & TileCellFlags.FlipHorizontal) != 0;
            var flipV = (flags & TileCellFlags.FlipVertical) != 0;
            var centre = new Vector2(5 * 32 + (flipH ? 32 - 7 : 7), 32 + (flipV ? 32 - 5.5f : 5.5f));
            var clockwise = MathHelper.ToRadians(flipH ^ flipV ? -degrees : degrees);

            AssertBodyCovers(fixture, Bodies(fixture), fixture.Component.WorldMatrixWithScale, centre, 10f, 5f, clockwise);
        }
    }

    // The body with the expected bounds covers the turned rectangle, given in map pixels with Y down, on the map's plane.
    private static void AssertBodyCovers(TileMapBreakableTileTests.TileMapFixture fixture, List<PhysicsBody> bodies, Matrix world,
        Vector2 centre, float width, float height, float clockwise)
    {
        var across = new Vector2(MathF.Cos(clockwise), MathF.Sin(clockwise)) * (width / 2f);
        var down = new Vector2(-MathF.Sin(clockwise), MathF.Cos(clockwise)) * (height / 2f);
        var drawnMin = new Vector3(float.MaxValue);
        var drawnMax = new Vector3(float.MinValue);
        foreach (var corner in new[] { -across - down, across - down, across + down, -across + down })
        {
            var point = centre + corner;
            var inWorld = Vector3.Transform(new Vector3(point.X, -point.Y, 0f), world);
            drawnMin = Vector3.Min(drawnMin, inWorld);
            drawnMax = Vector3.Max(drawnMax, inWorld);
        }

        var engine = (BepuPhysicsEngine)typeof(PhysicsWorld)
            .GetField("_physicsEngine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.PhysicsWorld)!;
        var drawnCentre = (drawnMin + drawnMax) / 2f;
        var body = bodies.MinBy(b => Vector3.Distance(drawnCentre, b.WorldTransform.Translation))!;
        var bounds = engine.Simulation.Statics[((BepuBodyBackend)body.Backend).StaticHandleOrNull!.Value].BoundingBox;

        // The depth of the box is that of an unturned one: half a unit of the map's own depth scale on either side.
        Assert.Equal(drawnMin.X, bounds.Min.X, 2);
        Assert.Equal(drawnMin.Y, bounds.Min.Y, 2);
        Assert.Equal(drawnMax.X, bounds.Max.X, 2);
        Assert.Equal(drawnMax.Y, bounds.Max.Y, 2);
        AssertParallel(Vector3.TransformNormal(new Vector3(across.X, -across.Y, 0f), world), body.WorldTransform.Right);
    }

    private static List<PhysicsBody> Bodies(TileMapBreakableTileTests.TileMapFixture fixture)
        => (List<PhysicsBody>)typeof(TileMapComponent)
            .GetField("_collisionObjects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.Component)!;

    private static TileMapBreakableTileTests.TileMapFixture Build(Action<TileMapComponent> place,
        TileCellFlags shapedTileFlags = TileCellFlags.None, float shapedTileRotation = 0f)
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
            map.Layers[TileMapBreakableTileTests.GrassLayerIndex].SetTileFlags(first + 4, shapedTileFlags);

            var merged = tileSet.GetTileData(MergedTileId);
            merged.CollisionType = TileCollisionType.Blocked;
            merged.CollisionShape = null;
            var shaped = tileSet.GetTileData(ShapedTileId);
            shaped.CollisionType = TileCollisionType.Blocked;
            shaped.CollisionShape = new Collision2d
            {
                LocalPosition = new Vector2(2f, 3f), Rotation = shapedTileRotation, Shape = new ShapeRectangle(10f, 5f),
            };
        });

    // Alone, the map carries the mirrors and its size; under a parent, the parent carries the mirrors.
    private static void Place(TileMapComponent component, Placement placement, Vector3 scale, float size, Quaternion rotation)
    {
        var position = new Vector3(3f, -2f, 5f);
        component.LocalOrientation = rotation;
        if (placement == Placement.Alone)
        {
            component.LocalPosition = position;
            component.LocalScale = scale * size;
            return;
        }

        component.LocalScale = new Vector3(size);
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
        float size, float left, float top, float width, float height)
    {
        // The drawn rectangle, given the depth of the box: one unit of the map's own size on either side of its plane.
        var halfDepth = Vector3.Normalize(Vector3.Cross(world.Right, world.Up)) * (size / 2f);
        var drawnMin = new Vector3(float.MaxValue);
        var drawnMax = new Vector3(float.MinValue);
        for (var corner = 0; corner < 8; corner++)
        {
            var point = Vector3.Transform(new Vector3(left + width * (corner % 2), -top - height * (corner / 2 % 2), 0f), world)
                        + (corner < 4 ? halfDepth : -halfDepth);
            drawnMin = Vector3.Min(drawnMin, point);
            drawnMax = Vector3.Max(drawnMax, point);
        }

        var engine = (BepuPhysicsEngine)typeof(PhysicsWorld)
            .GetField("_physicsEngine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.PhysicsWorld)!;
        var center = (drawnMin + drawnMax) / 2f;
        var body = bodies.MinBy(b => Vector3.Distance(center, b.WorldTransform.Translation))!;
        var bounds = engine.Simulation.Statics[((BepuBodyBackend)body.Backend).StaticHandleOrNull!.Value].BoundingBox;

        AssertClose(drawnMin, new Vector3(bounds.Min.X, bounds.Min.Y, bounds.Min.Z));
        AssertClose(drawnMax, new Vector3(bounds.Max.X, bounds.Max.Y, bounds.Max.Z));
        // Bounds do not tell an angle from its opposite: the edges of the box run along the drawn ones.
        AssertParallel(world.Right, body.WorldTransform.Right);
        AssertParallel(world.Up, body.WorldTransform.Up);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-2f, $"Expected {expected}, got {actual}.");

    private static void AssertParallel(Vector3 expected, Vector3 actual)
        => Assert.True(MathF.Abs(Vector3.Dot(Vector3.Normalize(expected), Vector3.Normalize(actual))) > 0.9999f,
            $"Expected the axis {Vector3.Normalize(expected)}, got {actual}.");
}
