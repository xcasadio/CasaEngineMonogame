using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Tests.TileMap;

/// <summary>
/// Two mirrors cancelled by a half turn leave a world matrix without rotation and with positive axes, while the world scale
/// keeps the signs of the mirrors. The axis-aligned path draws such a map where and the way its matrix says, like the path
/// that draws through the matrix.
/// </summary>
public class TileMapMirroredHalfTurnTests
{
    private const int TilePixelSize = 16;
    private const int MapSize = 2;

    public enum Placement { Alone, UnderAParentComponent, UnderAParentEntity }

    public enum Turn { None, HalfAroundY, HalfAroundZ }

    private static Quaternion Rotation(Turn turn) => turn switch
    {
        Turn.HalfAroundY => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi),
        Turn.HalfAroundZ => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.Pi),
        _ => Quaternion.Identity,
    };

    [Theory]
    // Two mirrors and the half turn that cancels them in the picture: the axis-aligned path.
    [InlineData(-1f, -1f, 1f, Turn.HalfAroundZ)]
    [InlineData(-1f, 1f, -1f, Turn.HalfAroundY)]
    // One mirror, one half turn, or both: the matrix keeps an axis against the world, so the matrix path draws them.
    [InlineData(-1f, 1f, 1f, Turn.HalfAroundY)]
    [InlineData(-1f, 1f, 1f, Turn.None)]
    [InlineData(1f, 1f, 1f, Turn.HalfAroundZ)]
    [InlineData(1f, 1f, 1f, Turn.HalfAroundY)]
    public void TheTiles_AreDrawnWhereAndTheWayTheMatrixSays(float scaleX, float scaleY, float scaleZ, Turn turn)
    {
        foreach (var placement in new[] { Placement.Alone, Placement.UnderAParentComponent, Placement.UnderAParentEntity })
        {
            var (component, tiles) = CreateMap();
            Place(component, placement, new Vector3(scaleX, 2f * scaleY, scaleZ), Rotation(turn));

            component.Draw(0f);
            var drawn = tiles.ConvertAll(tile => tile.Corners());
            var world = component.WorldMatrixWithScale;
            typeof(TileMapComponent).GetMethod("DrawWithWorldMatrix", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(component, new object[] { world });

            for (int i = 0; i < tiles.Count; i++)
            {
                var (topLeft, bottomRight) = tiles[i].Corners();
                AssertClose(topLeft, drawn[i].TopLeft);
                AssertClose(bottomRight, drawn[i].BottomRight);
            }
        }
    }

    [Theory]
    [InlineData(-1f, -1f, 1f, Turn.HalfAroundZ)]
    [InlineData(-1f, 1f, -1f, Turn.HalfAroundY)]
    // Matrices without rotation whose axes go against the world: a mirror, a half turn, or both.
    [InlineData(-1f, 1f, 1f, Turn.HalfAroundY)]
    [InlineData(-1f, 1f, 1f, Turn.None)]
    [InlineData(1f, 1f, 1f, Turn.HalfAroundZ)]
    [InlineData(1f, 1f, 1f, Turn.HalfAroundY)]
    public void TheOffscreenSurface_FramesTheMapItIsDrawnAs(float scaleX, float scaleY, float scaleZ, Turn turn)
    {
        var (component, _) = CreateMap();
        Place(component, Placement.UnderAParentEntity, new Vector3(scaleX, scaleY, scaleZ), Rotation(turn));
        const int side = MapSize * TilePixelSize;

        var build = typeof(TileMapSurfaceComponent).GetMethod("BuildRenderFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
        var frame = (RenderFrame)build.Invoke(null, new object[] { component, side, side })!;

        var world = component.WorldMatrixWithScale;
        var topLeft = Vector3.Transform(Vector3.Transform(Vector3.Zero, world), frame.ViewProjection);
        var bottomRight = Vector3.Transform(Vector3.Transform(new Vector3(side, -side, 0f), world), frame.ViewProjection);
        AssertClose(new Vector3(-1f, 1f, topLeft.Z), topLeft);
        AssertClose(new Vector3(1f, -1f, bottomRight.Z), bottomRight);

        // The culling of the pass keeps every tile under that frame.
        component.Owner.World.SetCurrentRenderFrame(frame);
        component.Draw(0f);
        Assert.Equal(MapSize * MapSize, component.LastDrawnTileCount);
    }

    [Fact]
    public void AnOrdinaryMap_IsDrawnToTheBitFromItsPositionAndItsScale()
    {
        var (component, tiles) = CreateMap();
        component.LocalPosition = new Vector3(3.7f, -2.1f, 5.3f);
        component.LocalScale = new Vector3(1.3f, 0.7f, 1f);

        component.Draw(0f);

        for (int y = 0; y < MapSize; y++)
        {
            for (int x = 0; x < MapSize; x++)
            {
                var tile = tiles[y * MapSize + x];
                Assert.Equal(3.7f + TilePixelSize * 1.3f * x, tile.X);
                Assert.Equal(-2.1f - TilePixelSize * 0.7f * y, tile.Y);
                Assert.Equal(5.3f, tile.Z);
                Assert.Equal(new Vector2(1.3f, 0.7f), tile.Scale);
            }
        }
    }

    private static void Place(TileMapComponent component, Placement placement, Vector3 scale, Quaternion rotation)
    {
        var position = new Vector3(3f, -2f, 5f);
        if (placement == Placement.Alone)
        {
            component.LocalPosition = position;
            component.LocalScale = scale;
            component.LocalOrientation = rotation;
            return;
        }

        // The mirrors on the parent, the half turn on the map.
        component.LocalOrientation = rotation;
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

    internal static (TileMapComponent Component, List<CornerTile> Tiles) CreateMap()
    {
        var data = new TileMapData();
        data.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "mirrored_map",
            ["map_size"] = new JObject { ["w"] = MapSize, ["h"] = MapSize },
            ["tile_set_asset_id"] = Guid.NewGuid().ToString(),
            ["layers"] = new JArray
            {
                new JObject { ["name"] = "l0", ["z_offset"] = 0f, ["tiles"] = new JArray(1, 1, 1, 1) },
            },
        });

        var world = new World();
        SetProperty(world, nameof(World.Game), (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame)));
        var entity = new Entity();
        SetProperty(entity, nameof(Entity.World), world);
        var component = new TileMapComponent { ChunkTileSize = MapSize };
        entity.RootComponent = component;
        component.TileMapData = data.CreateWorldWorkingCopy();
        component.TileSetData = new TileSetData { TileSize = new Size(TilePixelSize, TilePixelSize) };

        var layer = new TileMapLayer(component.TileMapData.Layers[0]);
        var tiles = new List<CornerTile>();
        for (int i = 0; i < MapSize * MapSize; i++)
        {
            var tile = new CornerTile();
            tiles.Add(tile);
            layer.Tiles.Add(tile);
        }

        var layers = (List<TileMapLayer>)typeof(TileMapComponent)
            .GetProperty("Layers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component)!;
        layers.Add(layer);
        typeof(TileMapComponent).GetMethod("BuildChunks", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(component, new object[] { layer, 0 });

        return (component, tiles);
    }

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
        => typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(target, value);

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"Expected {expected}, got {actual}.");

    /// <summary>Keeps the last draw, by either path, as the two opposite corners of the tile in the world.</summary>
    internal sealed class CornerTile : Tile
    {
        private Matrix? _world;

        public float X { get; private set; }
        public float Y { get; private set; }
        public float Z { get; private set; }
        public Vector2 Scale { get; private set; }

        public CornerTile() : base(null)
        {
        }

        public (Vector3 TopLeft, Vector3 BottomRight) Corners()
        {
            var topLeft = new Vector3(X, Y, Z);
            var bottomRight = new Vector3(X + TilePixelSize * Scale.X, Y - TilePixelSize * Scale.Y, Z);
            return _world is { } world
                ? (Vector3.Transform(topLeft, world), Vector3.Transform(bottomRight, world))
                : (topLeft, bottomRight);
        }

        private void Keep(float x, float y, float z, Vector2 scale, Matrix? world)
        {
            X = x;
            Y = y;
            Z = z;
            Scale = scale;
            _world = world;
        }

        public override void Update(float elapsedTime)
        {
        }

        public override void Draw(float x, float y, float z, Vector2 scale) => Keep(x, y, z, scale, null);

        public override void Draw(float x, float y, float z, Rectangle uvOffset, Vector2 scale) => Keep(x, y, z, scale, null);

        public override void Draw(float x, float y, float z, Vector2 scale, TileCellFlags flags) => Keep(x, y, z, scale, null);

        public override void Draw(float x, float y, float z, Vector2 scale, TileCellFlags flags, in Matrix worldTransform)
            => Keep(x, y, z, scale, worldTransform);

        public override Rectangle GetCurrentSourceRectangle() => Rectangle.Empty;
    }
}
