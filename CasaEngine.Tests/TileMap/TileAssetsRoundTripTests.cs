using CasaEngine.Core.Math;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Configuration;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Tests.TileMap;

/// <summary>Every saved field of a tile map and of a tile set, written by the editor and read back by the engine.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TileAssetsRoundTripTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("tile-round-trip-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public TileAssetsRoundTripTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    private T SaveAndLoad<T>(T asset) where T : CasaEngine.Framework.Common.ObjectBase
    {
        const string fileName = "asset.json";
        EditorAssetWriterService.SaveAsset(fileName, asset);

        // A loaded asset takes its name from the catalog, so the name the file keeps is checked on the file itself.
        var document = JObject.Parse(File.ReadAllText(Path.Combine(_root.FullName, fileName)));
        Assert.Equal(asset.Name, (string?)document["name"]);

        var info = new AssetInfo(asset.Id) { FileName = fileName, Name = asset.Name };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == asset.Id ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);

        var loaded = manager.LoadCopy<T>(asset.Id);
        Assert.NotNull(loaded);
        Assert.NotSame(asset, loaded);
        return loaded;
    }

    [Fact]
    public void TileMap_KeepsEveryField()
    {
        var map = new TileMapData { Name = "carte é", MapSize = new Size(3, 2) };
        var firstTileSet = Guid.NewGuid();
        var secondTileSet = Guid.NewGuid();
        map.TileSetDataAssetIds.Add(firstTileSet);
        map.TileSetDataAssetIds.Add(secondTileSet);
        map.CustomProperties["weather"] = "rain";
        map.CustomProperties["empty"] = string.Empty;

        var ground = new TileMapLayerData { Name = "sol", zOffset = -1.25f };
        ground.tiles.AddRange(new[] { 0, 1, TileMapLayerData.EmptyTileId, 2, 3, 4 });
        ground.tileSources.AddRange(new[] { 0, 1, 0, 1, 1, 0 });
        ground.tileFlags.AddRange(Enum.GetValues<TileCellFlags>().Concat(new TileCellFlags[6]).Take(6));
        ground.CustomProperties["depth.role"] = "Foreground";
        ground.CustomProperties["note"] = "a \"quoted\" value";
        map.Layers.Add(ground);

        var second = new TileMapLayerData { Name = "dessus", zOffset = 2.5f };
        second.tiles.AddRange(new[] { 5, 4, 3, 2, 1, 0 });
        map.Layers.Add(second);

        var objects = new TileMapObjectLayerData { Name = "objets", zOffset = 0.5f };
        objects.CustomProperties["depth.sortingLayer"] = "7";
        var chest = new TileMapObjectData { Id = 12, Name = "coffre", Type = "chest", X = 1.5f, Y = -2.25f, Width = 16.5f, Height = 32.75f };
        chest.CustomProperties["gold"] = "30";
        objects.Objects.Add(chest);
        objects.Objects.Add(new TileMapObjectData { Id = 13, Name = "porte", Type = "door", X = 3f, Y = 4f, Width = 5f, Height = 6f });
        map.ObjectLayers.Add(objects);

        var loaded = SaveAndLoad(map);

        Assert.Equal(map.Id, loaded.Id);
        Assert.Equal(map.Name, loaded.Name);
        Assert.Equal(map.MapSize, loaded.MapSize);
        Assert.Equal(new[] { firstTileSet, secondTileSet }, loaded.TileSetDataAssetIds);
        Assert.Equal(map.CustomProperties, loaded.CustomProperties);

        Assert.Equal(2, loaded.Layers.Count);
        for (var index = 0; index < map.Layers.Count; index++)
        {
            var expected = map.Layers[index];
            var actual = loaded.Layers[index];
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.zOffset, actual.zOffset);
            Assert.Equal(expected.tiles, actual.tiles);
            Assert.Equal(expected.tileSources, actual.tileSources);
            Assert.Equal(expected.tileFlags, actual.tileFlags);
            Assert.Equal(expected.CustomProperties, actual.CustomProperties);
        }

        var loadedObjects = Assert.Single(loaded.ObjectLayers);
        Assert.Equal(objects.Name, loadedObjects.Name);
        Assert.Equal(objects.zOffset, loadedObjects.zOffset);
        Assert.Equal(objects.CustomProperties, loadedObjects.CustomProperties);
        Assert.Equal(2, loadedObjects.Objects.Count);
        for (var index = 0; index < objects.Objects.Count; index++)
        {
            var expected = objects.Objects[index];
            var actual = loadedObjects.Objects[index];
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.X, actual.X);
            Assert.Equal(expected.Y, actual.Y);
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.Equal(expected.CustomProperties, actual.CustomProperties);
        }
    }

    [Fact]
    public void TileMap_WithOneTileSet_KeepsIt()
    {
        var map = new TileMapData { Name = "une", MapSize = new Size(1, 1), TileSetDataAssetId = Guid.NewGuid() };
        var layer = new TileMapLayerData { Name = "sol" };
        layer.tiles.Add(0);
        map.Layers.Add(layer);

        var loaded = SaveAndLoad(map);

        Assert.Equal(map.TileSetDataAssetIds, loaded.TileSetDataAssetIds);
    }

    [Fact]
    public void TileSet_KeepsEveryField()
    {
        var tileSet = new TileSetData { Name = "tuiles é", SpriteSheetAssetId = Guid.NewGuid(), TileSize = new Size(16, 24) };

        var still = new StaticTileData
        {
            Id = 3,
            CollisionType = TileCollisionType.Blocked,
            IsBreakable = true,
            Location = new Rectangle(16, 24, 16, 24),
            CollisionShape = new Collision2d
            {
                ProfileName = "Wall",
                Tag = "stone",
                LocalPosition = new Vector2(1.5f, -2.5f),
                Rotation = 30.5f,
                Shape = new ShapeRectangle(10.5f, 11.25f),
            },
        };
        still.CustomProperties["damage"] = "7";
        tileSet.AddTile(still);

        var animated = new AnimatedTileData
        {
            Id = 4,
            Animation2dId = "eau",
            Location = new Rectangle(32, 0, 16, 24),
            CollisionShape = new Collision2d
            {
                ProfileName = "Water",
                Tag = "liquid",
                LocalPosition = new Vector2(3f, 4f),
                Rotation = 90f,
                Shape = new ShapeCircle { Radius = 6.5f },
            },
        };
        animated.Frames.Add(new AnimatedTileFrameData { TileId = 4, DurationMilliseconds = 120 });
        animated.Frames.Add(new AnimatedTileFrameData { TileId = 5, DurationMilliseconds = 80 });
        tileSet.AddTile(animated);

        var auto = new AutoTileData { Id = 5, AutoTileIndex = 2 };
        for (var index = 0; index < auto.Locations.Length; index++)
        {
            auto.Locations[index] = new Rectangle(index + 1, index + 2, index + 3, index + 4);
        }

        tileSet.AddTile(auto);

        var loaded = SaveAndLoad(tileSet);

        Assert.Equal(tileSet.Id, loaded.Id);
        Assert.Equal(tileSet.Name, loaded.Name);
        Assert.Equal(tileSet.SpriteSheetAssetId, loaded.SpriteSheetAssetId);
        Assert.Equal(tileSet.TileSize, loaded.TileSize);
        Assert.Equal(3, loaded.Tiles.Count);
        for (var index = 0; index < tileSet.Tiles.Count; index++)
        {
            var expected = tileSet.Tiles[index];
            var actual = loaded.Tiles[index];
            Assert.Equal(expected.GetType(), actual.GetType());
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.CollisionType, actual.CollisionType);
            Assert.Equal(expected.IsBreakable, actual.IsBreakable);
            Assert.Equal(expected.CustomProperties, actual.CustomProperties);
            AssertSameCollision(expected.CollisionShape, actual.CollisionShape);
        }

        Assert.Equal(still.Location, ((StaticTileData)loaded.Tiles[0]).Location);

        var loadedAnimated = (AnimatedTileData)loaded.Tiles[1];
        Assert.Equal(animated.Animation2dId, loadedAnimated.Animation2dId);
        Assert.Equal(animated.Location, loadedAnimated.Location);
        Assert.Equal(
            animated.Frames.Select(frame => (frame.TileId, frame.DurationMilliseconds)),
            loadedAnimated.Frames.Select(frame => (frame.TileId, frame.DurationMilliseconds)));

        var loadedAuto = (AutoTileData)loaded.Tiles[2];
        Assert.Equal(auto.AutoTileIndex, loadedAuto.AutoTileIndex);
        Assert.Equal(auto.Locations, loadedAuto.Locations);
    }

    private static void AssertSameCollision(Collision2d? expected, Collision2d? actual)
    {
        if (expected == null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.ProfileName, actual.ProfileName);
        Assert.Equal(expected.Tag, actual.Tag);
        Assert.Equal(expected.LocalPosition, actual.LocalPosition);
        Assert.Equal(expected.Rotation, actual.Rotation);
        Assert.Equal(expected.Shape.Type, actual.Shape.Type);

        switch (expected.Shape)
        {
            case ShapeRectangle rectangle:
                var loadedRectangle = Assert.IsType<ShapeRectangle>(actual.Shape);
                Assert.Equal((rectangle.Width, rectangle.Height), (loadedRectangle.Width, loadedRectangle.Height));
                break;
            case ShapeCircle circle:
                Assert.Equal(circle.Radius, Assert.IsType<ShapeCircle>(actual.Shape).Radius);
                break;
            default:
                Assert.Fail($"No comparison for {expected.Shape.Type}.");
                break;
        }
    }
}
