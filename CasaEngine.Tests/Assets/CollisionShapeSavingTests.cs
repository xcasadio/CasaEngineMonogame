using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Common;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Tests.Assets;

/// <summary>Every collision shape is saved with its data, or refused without touching the file (ADR-0534).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CollisionShapeSavingTests : IDisposable
{
    private const string FileName = "asset.json";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-shapes-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public CollisionShapeSavingTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    private static Shape2d[] Shapes()
    {
        var polygon = new ShapePolygone(new Vector2(0.5f, 1f), new Vector2(8f, -2.25f), new Vector2(3f, 6f));
        return new Shape2d[]
        {
            new ShapeLine { Start = new Point(1, -2), End = new Point(30, 4) },
            polygon,
            new ShapeRectangle(10.5f, 11.25f),
            new ShapeCircle { Radius = 6.5f },
        };
    }

    private static Collision2d Volume(Shape2d shape)
        => new() { ProfileName = "Wall", Tag = "stone", LocalPosition = new Vector2(1.5f, 2f), Rotation = 15f, Shape = shape };

    [Fact]
    public void ASprite_KeepsEveryShape_AndIsSavedAgainIdentical()
    {
        var sprite = new SpriteData { Name = "coin", SpriteSheetAssetId = Guid.NewGuid() };
        sprite.CollisionShapes.AddRange(Shapes().Select(Volume));

        var loaded = SaveLoadAndSaveAgain(sprite);

        AssertSameShapes(sprite.CollisionShapes, loaded.CollisionShapes);
    }

    [Fact]
    public void ATileSet_KeepsEveryShape_AndIsSavedAgainIdentical()
    {
        var tileSet = new TileSetData { Name = "walls", SpriteSheetAssetId = Guid.NewGuid(), TileSize = new Size(16, 16) };
        var shapes = Shapes();
        for (var index = 0; index < shapes.Length; index++)
        {
            tileSet.AddTile(new StaticTileData { Id = index, CollisionShape = Volume(shapes[index]) });
        }

        var loaded = SaveLoadAndSaveAgain(tileSet);

        AssertSameShapes(tileSet.Tiles.Select(tile => tile.CollisionShape).ToList(), loaded.Tiles.Select(tile => tile.CollisionShape).ToList());
    }

    [Fact]
    public void ACompound2dShape_IsRefused_AndTheFileIsLeftAsItIs()
    {
        var sprite = new SpriteData { Name = "coin", SpriteSheetAssetId = Guid.NewGuid() };
        sprite.CollisionShapes.Add(Volume(new Shape2dCompound()));
        var tileSet = new TileSetData { Name = "walls", TileSize = new Size(16, 16) };
        tileSet.AddTile(new StaticTileData { Id = 7, CollisionShape = Volume(new Shape2dCompound()) });

        AssertRefused(sprite, "coin");
        AssertRefused(tileSet, "walls");
    }

    [Fact]
    public void ACompound3dShape_IsRefused_InAnAnimationAndInAnEntity()
    {
        var animation = new Animation2dData { Name = "walk" };
        var keyframe = new Animation2dCollisionKeyframeData();
        keyframe.Fixtures.Add(new ColliderFixture(new Shape3dCompound()));
        animation.CollisionKeyframes.Add(keyframe);

        var collision = new CollisionComponent();
        collision.Fixtures.Add(new ColliderFixture(new Shape3dCompound()));
        var entity = new Entity { Name = "crate", RootComponent = collision };

        AssertRefused(animation, "walk");
        AssertRefused(entity, "crate");
    }

    [Theory]
    [InlineData("Line", "start")]
    [InlineData("Polygone", "points")]
    [InlineData("Compound", "compound")]
    public void AnOldVolumeWithoutItsData_IsRefused_NamingTheAsset(string shapeType, string named)
    {
        var volume = new JObject
        {
            ["location"] = new JObject { ["x"] = 0, ["y"] = 0 },
            ["orientation"] = 0,
            ["shape_type"] = shapeType,
        };
        var sprite = new JObject
        {
            ["id"] = Guid.NewGuid(),
            ["name"] = "coin",
            ["sprite_sheet_asset_id"] = Guid.NewGuid(),
            ["location"] = new JObject { ["x"] = 0, ["y"] = 0, ["w"] = 8, ["h"] = 8 },
            ["hotspot"] = new JObject { ["x"] = 0, ["y"] = 0 },
            ["collisions"] = new JArray(volume),
        };
        var tileSet = new JObject
        {
            ["id"] = Guid.NewGuid(),
            ["name"] = "walls",
            ["sprite_sheet_asset_id"] = Guid.NewGuid(),
            ["tile_size"] = new JObject { ["w"] = 16, ["h"] = 16 },
            ["tiles"] = new JArray(new JObject
            {
                ["type"] = "Static",
                ["id"] = 7,
                ["collision_type"] = "Blocked",
                ["is_breakable"] = false,
                ["collision"] = volume.DeepClone(),
                ["location"] = new JObject { ["x"] = 0, ["y"] = 0, ["w"] = 16, ["h"] = 16 },
            }),
        };

        var spriteError = Assert.Throws<InvalidDataException>(() => new SpriteData().Load(sprite));
        var tileSetError = Assert.Throws<InvalidDataException>(() => new TileSetData().Load(tileSet));

        Assert.Contains("Sprite 'coin'", spriteError.Message);
        Assert.Contains(named, spriteError.Message);
        Assert.Contains("Tile set 'walls', tile 7", tileSetError.Message);
        Assert.Contains(named, tileSetError.Message);
    }

    [Fact]
    public void AnOldCompound3dFixture_IsRefused()
    {
        var fixture = new JObject
        {
            ["shape"] = new JObject { ["id"] = Guid.NewGuid(), ["name"] = "shape", ["shape_type"] = "Compound" },
        };

        var error = Assert.Throws<InvalidDataException>(() => new ColliderFixture().Load(fixture));

        Assert.Contains("compound", error.Message);
    }

    [Fact]
    public void AnOldAnimationWithACompoundFixture_IsRefused_NamingTheAnimation()
    {
        var animation = new JObject
        {
            ["id"] = Guid.NewGuid(),
            ["name"] = "walk",
            ["collision_keyframes"] = new JArray(new JObject
            {
                ["time_seconds"] = 0,
                ["fixtures"] = new JArray(new JObject
                {
                    ["shape"] = new JObject { ["id"] = Guid.NewGuid(), ["name"] = "shape", ["shape_type"] = "Compound" },
                }),
            }),
        };

        var error = Assert.Throws<InvalidDataException>(() => new Animation2dData().Load(animation));

        Assert.Contains("Animation 'walk'", error.Message);
        Assert.Contains("compound", error.Message);
    }

    private void AssertRefused(object asset, string assetName)
    {
        string path = Path.Combine(_root.FullName, FileName);
        File.WriteAllText(path, "untouched");

        var error = Assert.Throws<InvalidOperationException>(() => EditorAssetWriterService.SaveAsset(FileName, asset));

        Assert.Contains(assetName, error.Message);
        Assert.Contains("compound", error.Message);
        Assert.Equal("untouched", File.ReadAllText(path));
    }

    private T SaveLoadAndSaveAgain<T>(T asset) where T : ObjectBase
    {
        string path = Path.Combine(_root.FullName, FileName);
        EditorAssetWriterService.SaveAsset(FileName, asset);
        string written = File.ReadAllText(path);

        var info = new AssetInfo(asset.Id) { FileName = FileName, Name = asset.Name };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == asset.Id ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        var loaded = manager.LoadCopy<T>(asset.Id);

        EditorAssetWriterService.SaveAsset(FileName, loaded);
        Assert.Equal(written, File.ReadAllText(path));
        return loaded;
    }

    private static void AssertSameShapes(IReadOnlyList<Collision2d> expected, IReadOnlyList<Collision2d> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var index = 0; index < expected.Count; index++)
        {
            switch (expected[index].Shape)
            {
                case ShapeLine line:
                    var loadedLine = Assert.IsType<ShapeLine>(actual[index].Shape);
                    Assert.Equal((line.Start, line.End), (loadedLine.Start, loadedLine.End));
                    break;
                case ShapePolygone polygon:
                    var loadedPolygon = Assert.IsType<ShapePolygone>(actual[index].Shape);
                    Assert.Equal(polygon.IsABox, loadedPolygon.IsABox);
                    Assert.Equal(polygon.Points, loadedPolygon.Points);
                    break;
                case ShapeRectangle rectangle:
                    var loadedRectangle = Assert.IsType<ShapeRectangle>(actual[index].Shape);
                    Assert.Equal((rectangle.Width, rectangle.Height), (loadedRectangle.Width, loadedRectangle.Height));
                    break;
                case ShapeCircle circle:
                    Assert.Equal(circle.Radius, Assert.IsType<ShapeCircle>(actual[index].Shape).Radius);
                    break;
            }
        }
    }
}
