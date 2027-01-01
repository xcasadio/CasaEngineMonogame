using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Fonts;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Tests.TileMap;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>Loading errors name the asset or the file they come from.</summary>
public sealed class AssetLoadMessageTests
{
    private sealed class Thing
    {
    }

    private sealed class ThingLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new Thing();

        public bool IsFileSupported(string fileName) => true;
    }

    [Fact]
    public void AnAssetAskedWithAnotherType_NamesItsIdAndBothTypes()
    {
        var id = Guid.NewGuid();
        var info = new AssetInfo(id) { Name = "thing", FileName = "thing.bin" };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), asked => asked == id ? info : null),
        };
        manager.RegisterAssetLoader(typeof(Thing), new ThingLoader());
        using var held = manager.Acquire<Thing>(id);

        var exception = Assert.Throws<InvalidOperationException>(() => manager.Acquire<AssetInfo>(id));

        Assert.Contains(id.ToString(), exception.Message);
        Assert.Contains(nameof(Thing), exception.Message);
    }

    [Fact]
    public void ATileSetWithTwoTilesOfTheSameNumber_NamesItself()
    {
        var tileSet = new TileSetData { Name = "ground" };
        tileSet.AddTile(new StaticTileData { Id = 7 });

        var exception = Assert.Throws<InvalidDataException>(() => tileSet.AddTile(new StaticTileData { Id = 7 }));

        Assert.Contains("ground", exception.Message);
        Assert.Contains("7", exception.Message);
        Assert.Single(tileSet.Tiles);
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void ATileCollisionThatIsNotARectangle_IsReportedOnce()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            TileMapBreakableTileTests.BuildTileMapFixture(arrange: (map, tileSet) =>
            {
                var tiles = map.Layers[TileMapBreakableTileTests.GrassLayerIndex].tiles;
                tiles[0] = tiles[1] = 2918;
                var tile = tileSet.GetTileData(2918);
                tile.CollisionType = TileCollisionType.Blocked;
                tile.CollisionShape = new Collision2d { Shape = new ShapeCircle() };
            });

            string warning = Assert.Single(logger.Warnings, text => text.Contains("not a rectangle"));
            Assert.Contains("2918", warning);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void ABitmapFontWithDamagedCharacterLines_NamesItsFile()
    {
        string root = Directory.CreateTempSubdirectory("casa-font-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(root, "broken.fnt"),
                "info face=\"broken\" size=16\ncommon lineHeight=16 base=16 scaleW=256 scaleH=256 pages=1\n"
                + "page id=0 file=\"page.png\"\nchars count=1\nchar id=zero x=0 y=0 width=16 height=16 xoffset=0 yoffset=0 xadvance=16 page=0\n");
            var fontId = Guid.NewGuid();
            var pageId = Guid.NewGuid();
            var infos = new Dictionary<Guid, AssetInfo>
            {
                [fontId] = new AssetInfo(fontId) { Name = "broken", FileName = "broken.fnt" },
                [pageId] = new AssetInfo(pageId) { Name = "page", FileName = "page.png" },
            };
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, root, id => infos.GetValueOrDefault(id), _ => infos[pageId]),
            };
            manager.RegisterAssetLoader(typeof(BitmapFont), new BitmapFontLoader());
            manager.RegisterAssetLoader(typeof(Texture2D), new PageLoader());

            var exception = Assert.Throws<InvalidDataException>(() => manager.Acquire<BitmapFont>(fontId));

            Assert.Contains("broken.fnt", exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class PageLoader : IAssetLoader
    {
        // The character lines are read before a page is drawn on, so the texture needs no device.
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var texture = RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
            GC.SuppressFinalize(texture);
            return texture;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    [GpuFact]
    public void ADamagedCubeTexture_NamesItsFile()
    {
        string root = Directory.CreateTempSubdirectory("casa-cube-").FullName;
        try
        {
            string path = Path.Combine(root, "sky.dds");
            File.WriteAllBytes(path, new byte[64]);

            GpuDeviceHost.Instance.Invoke(() =>
            {
                var exception = Assert.Throws<InvalidDataException>(
                    () => TextureCubeLoader.LoadTextureCube(path, GpuDeviceHost.Instance.Game.GraphicsDevice));

                Assert.Contains("sky.dds", exception.Message);
            });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
