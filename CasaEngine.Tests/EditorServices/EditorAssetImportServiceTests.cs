using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Common;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Materials.Runtime;

using CasaEngine.Tests;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

[Collection(ProjectEnvironmentCollection.Name)]
public class EditorAssetImportServiceTests
{
    [Fact]
    public void ImportFile_TiledTmxAuthorsTileMapTilesetAndTextureAssets()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string imagePath = Path.Combine(tempDirectory, "tiles.png");
            File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string tsxPath = Path.Combine(tempDirectory, "tiles.tsx");
            File.WriteAllText(tsxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <tileset version="1.10" tiledversion="1.10.2" name="tiles" tilewidth="16" tileheight="16" tilecount="4" columns="2">
                 <image source="tiles.png" width="32" height="32"/>
                 <tile id="2">
                  <properties>
                   <property name="damage" type="int" value="7"/>
                  </properties>
                  <objectgroup>
                   <object id="1" x="2" y="3" width="10" height="11"/>
                  </objectgroup>
                 </tile>
                </tileset>
                """);

            string tmxPath = Path.Combine(tempDirectory, "level.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="orthogonal" renderorder="right-down" width="3" height="2" tilewidth="16" tileheight="16" infinite="0">
                                 <properties>
                                    <property name="weather" value="rain"/>
                                 </properties>
                 <tileset firstgid="1" source="tiles.tsx"/>
                 <layer id="1" name="Ground" width="3" height="2">
                                    <properties>
                                     <property name="walkable" type="bool" value="false"/>
                                    </properties>
                  <data encoding="csv">
                1,0,2,
                2147483651,4,0
                  </data>
                 </layer>
                 <layer id="2" name="Decor" width="3" height="2">
                  <data encoding="csv">
                0,0,0,
                0,0,1
                  </data>
                 </layer>
                                 <objectgroup id="3" name="Objects">
                                    <object id="1" name="PlayerStart" type="spawn" x="16" y="32" width="4" height="5">
                                     <properties>
                                        <property name="team" value="blue"/>
                                     </properties>
                                    </object>
                                 </objectgroup>
                </map>
                """);

            bool imported = EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "ImportedLevel.tmx"));

            Assert.True(imported);
            Assert.NotNull(EditorAssetImportService.LastTiledMapImportResult);
            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult!.Warnings, warning => warning.Contains("flip", StringComparison.OrdinalIgnoreCase));

            string tileMapPath = Path.Combine(tempDirectory, "ImportedLevel.tileMap");
            string tileSetPath = Path.Combine(tempDirectory, "ImportedLevel.tileset");
            string texturePath = Path.Combine(tempDirectory, "tiles.texture");
            string assetCatalogPath = Path.Combine(tempDirectory, "AssetInfos.json");

            Assert.True(File.Exists(tileMapPath));
            Assert.True(File.Exists(tileSetPath));
            Assert.True(File.Exists(texturePath));
            Assert.True(File.Exists(assetCatalogPath));
            Assert.False(Directory.Exists(Path.Combine(tempDirectory, "ImportedLevel_Imported")));
            Assert.False(Directory.Exists(Path.Combine(tempDirectory, "Textures")));

            var tileMapDocument = JObject.Parse(File.ReadAllText(tileMapPath));
            Assert.Equal("ImportedLevel", (string?)tileMapDocument["name"]);
            Assert.NotEqual(Guid.Empty, Guid.Parse(tileMapDocument["tile_set_asset_id"]!.Value<string>()!));
            var tileMapProperties = Assert.IsType<JObject>(tileMapDocument["custom_properties"]);
            Assert.Equal("rain", (string?)tileMapProperties["weather"]);

            var layers = Assert.IsType<JArray>(tileMapDocument["layers"]);
            Assert.Equal(2, layers.Count);

            var groundLayer = Assert.IsType<JObject>(layers[0]);
            Assert.Equal("Ground", (string?)groundLayer["name"]);
            Assert.Equal(new[] { 0, -1, 1, 2, 3, -1 }, groundLayer["tiles"]!.Values<int>().ToArray());
            Assert.Equal(new[] { 0, 0, 0, (int)TileCellFlags.FlipHorizontal, 0, 0 }, groundLayer["tile_flags"]!.Values<int>().ToArray());
            var groundLayerProperties = Assert.IsType<JObject>(groundLayer["custom_properties"]);
            Assert.Equal("false", (string?)groundLayerProperties["walkable"]);

            var decorLayer = Assert.IsType<JObject>(layers[1]);
            Assert.Equal("Decor", (string?)decorLayer["name"]);
            Assert.Equal(0.1f, decorLayer["z_offset"]!.Value<float>());
            Assert.Equal(new[] { -1, -1, -1, -1, -1, 0 }, decorLayer["tiles"]!.Values<int>().ToArray());

            var objectLayers = Assert.IsType<JArray>(tileMapDocument["object_layers"]);
            var objectLayer = Assert.IsType<JObject>(objectLayers[0]);
            Assert.Equal("Objects", (string?)objectLayer["name"]);
            var objects = Assert.IsType<JArray>(objectLayer["objects"]);
            var playerStart = Assert.IsType<JObject>(objects[0]);
            Assert.Equal(1, playerStart["id"]!.Value<int>());
            Assert.Equal("PlayerStart", (string?)playerStart["name"]);
            Assert.Equal("spawn", (string?)playerStart["type"]);
            Assert.Equal(16f, playerStart["x"]!.Value<float>());
            Assert.Equal(32f, playerStart["y"]!.Value<float>());
            Assert.Equal(4f, playerStart["width"]!.Value<float>());
            Assert.Equal(5f, playerStart["height"]!.Value<float>());
            var playerStartProperties = Assert.IsType<JObject>(playerStart["custom_properties"]);
            Assert.Equal("blue", (string?)playerStartProperties["team"]);

            var tileSetDocument = JObject.Parse(File.ReadAllText(tileSetPath));
            var tiles = Assert.IsType<JArray>(tileSetDocument["tiles"]);
            Assert.Equal(4, tiles.Count);

            var thirdTile = Assert.IsType<JObject>(tiles[2]);
            Assert.Equal(2, thirdTile["id"]!.Value<int>());
            Assert.Equal("Blocked", (string?)thirdTile["collision_type"]);
            var thirdTileProperties = Assert.IsType<JObject>(thirdTile["custom_properties"]);
            Assert.Equal("7", (string?)thirdTileProperties["damage"]);
            var thirdTileLocation = Assert.IsType<JObject>(thirdTile["location"]);
            Assert.Equal(0, thirdTileLocation["x"]!.Value<int>());
            Assert.Equal(16, thirdTileLocation["y"]!.Value<int>());
            Assert.Equal(16, thirdTileLocation["w"]!.Value<int>());
            Assert.Equal(16, thirdTileLocation["h"]!.Value<int>());

            var collision = Assert.IsType<JObject>(thirdTile["collision"]);
            //The tile runtime applies its own profile: the imported volume names none.
            Assert.Equal(string.Empty, (string?)collision["collision_profile"]);
            Assert.Null(collision["collision_type"]);
            Assert.Equal("Rectangle", (string?)collision["shape_type"]);
            Assert.Equal(10f, collision["w"]!.Value<float>());
            Assert.Equal(11f, collision["h"]!.Value<float>());
            var collisionLocation = Assert.IsType<JObject>(collision["location"]);
            Assert.Equal(2f, collisionLocation["x"]!.Value<float>());
            Assert.Equal(3f, collisionLocation["y"]!.Value<float>());

            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult.CreatedAssetFileNames, fileName => fileName.EndsWith("ImportedLevel.tileMap", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult.CreatedAssetFileNames, fileName => fileName.EndsWith("ImportedLevel.tileset", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult.CreatedAssetFileNames, fileName => fileName.EndsWith("tiles.texture", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    // Tiled turns a rectangle clockwise, in degrees, around its top left corner; the engine turns it around its centre.
    // A 10 by 4 rectangle at (2, 3): a quarter turn covers x -2 to 2 and y 3 to 13, so its centre is (0, 8); at 30 degrees
    // the centre is (2 + 5 cos - 2 sin, 3 + 5 sin + 2 cos) = (5.3301, 7.2321).
    [Theory]
    [InlineData(90f, -5f, 6f)]
    [InlineData(30f, 0.3301f, 5.2321f)]
    [InlineData(-90f, -1f, -4f)]
    public void ImportFile_TiledTurnedCollision_StaysWhereTiledShowsIt(float rotation, float expectedX, float expectedY)
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();
            File.WriteAllBytes(Path.Combine(tempDirectory, "tiles.png"), new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            string tmxPath = Path.Combine(tempDirectory, "turned.tmx");
            File.WriteAllText(tmxPath,
                $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" orientation="orthogonal" width="1" height="1" tilewidth="16" tileheight="16" infinite="0">
                 <tileset firstgid="1" name="tiles" tilewidth="16" tileheight="16" tilecount="1" columns="1">
                  <image source="tiles.png" width="16" height="16"/>
                  <tile id="0">
                   <objectgroup>
                    <object id="1" x="2" y="3" width="10" height="4" rotation="{rotation.ToString(System.Globalization.CultureInfo.InvariantCulture)}"/>
                   </objectgroup>
                  </tile>
                 </tileset>
                 <layer id="1" name="Ground" width="1" height="1"><data encoding="csv">1</data></layer>
                </map>
                """);

            Assert.True(EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "Turned.tmx")));

            var tileSet = JObject.Parse(File.ReadAllText(Path.Combine(tempDirectory, "Turned.tileset")));
            var collision = tileSet["tiles"]![0]!["collision"]!;
            Assert.Equal(rotation, collision["orientation"]!.Value<float>());
            Assert.Equal(expectedX, collision["location"]!["x"]!.Value<float>(), 3);
            Assert.Equal(expectedY, collision["location"]!["y"]!.Value<float>(), 3);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ReadTilesetJson_ReadsTheRotationOfACollisionObject()
    {
        const string tileset = """
            {
                "name": "tiles", "tilewidth": 16, "tileheight": 16, "tilecount": 1, "columns": 1,
                "image": "tiles.png", "imagewidth": 16, "imageheight": 16,
                "tiles": [ { "id": 0, "objectgroup": { "objects": [ { "x": 2, "y": 3, "width": 10, "height": 4, "rotation": 30 } ] } } ]
            }
            """;

        var reference = CasaEngine.EditorServices.Tiled.TiledMapImporter.ReadTilesetJson(tileset,
            Path.Combine(Path.GetTempPath(), "tiles.tsj"), 1, 16, 16);

        Assert.Equal(30f, reference.CollisionByTileId[0].Rotation);
    }

    [Fact]
    public void ImportFile_TiledTmxSupportsEmbeddedTilesetsAndPathsWithSpaces()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string imagePath = Path.Combine(tempDirectory, "tiles with space.png");
            File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string tmxPath = Path.Combine(tempDirectory, "embedded tileset.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="orthogonal" width="1" height="1" tilewidth="16" tileheight="16" infinite="0">
                 <tileset firstgid="1" name="embedded" tilewidth="16" tileheight="16" tilecount="1" columns="1">
                  <image source="tiles with space.png" width="16" height="16"/>
                 </tileset>
                 <layer id="1" name="Ground" width="1" height="1">
                  <data encoding="csv">1</data>
                 </layer>
                </map>
                """);

            bool imported = EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "EmbeddedLevel.tmx"));

            Assert.True(imported);
            Assert.True(File.Exists(Path.Combine(tempDirectory, "EmbeddedLevel.tileMap")));
            Assert.True(File.Exists(Path.Combine(tempDirectory, "EmbeddedLevel.tileset")));
            Assert.True(File.Exists(Path.Combine(tempDirectory, "tiles with space.texture")));
            Assert.False(Directory.Exists(Path.Combine(tempDirectory, "EmbeddedLevel_Imported")));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_TiledTmxSupportsMultipleTilesets()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string groundImagePath = Path.Combine(tempDirectory, "ground.png");
            string decorImagePath = Path.Combine(tempDirectory, "decor.png");
            File.WriteAllBytes(groundImagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            File.WriteAllBytes(decorImagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string groundTsxPath = Path.Combine(tempDirectory, "ground.tsx");
            File.WriteAllText(groundTsxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <tileset version="1.10" tiledversion="1.10.2" name="ground" tilewidth="16" tileheight="16" tilecount="2" columns="2">
                 <image source="ground.png" width="32" height="16"/>
                </tileset>
                """);

            string decorTsxPath = Path.Combine(tempDirectory, "decor.tsx");
            File.WriteAllText(decorTsxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <tileset version="1.10" tiledversion="1.10.2" name="decor" tilewidth="16" tileheight="16" tilecount="2" columns="2">
                 <image source="decor.png" width="32" height="16"/>
                </tileset>
                """);

            string tmxPath = Path.Combine(tempDirectory, "multi.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="orthogonal" renderorder="right-down" width="4" height="1" tilewidth="16" tileheight="16" infinite="0">
                 <tileset firstgid="1" source="ground.tsx"/>
                 <tileset firstgid="3" source="decor.tsx"/>
                 <layer id="1" name="Mixed" width="4" height="1">
                  <data encoding="csv">1,3,4,0</data>
                 </layer>
                </map>
                """);

            bool imported = EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "MultiLevel.tmx"));

            Assert.True(imported);
            string tileMapPath = Path.Combine(tempDirectory, "MultiLevel.tileMap");
            string groundTileSetPath = Path.Combine(tempDirectory, "ground.tileset");
            string decorTileSetPath = Path.Combine(tempDirectory, "decor.tileset");

            Assert.True(File.Exists(tileMapPath));
            Assert.True(File.Exists(groundTileSetPath));
            Assert.True(File.Exists(decorTileSetPath));
            Assert.False(Directory.Exists(Path.Combine(tempDirectory, "MultiLevel_Imported")));

            var tileMapDocument = JObject.Parse(File.ReadAllText(tileMapPath));
            var tileSetIds = Assert.IsType<JArray>(tileMapDocument["tile_set_asset_ids"]);
            Assert.Equal(2, tileSetIds.Count);
            Assert.Equal((string?)tileSetIds[0], (string?)tileMapDocument["tile_set_asset_id"]);

            var layers = Assert.IsType<JArray>(tileMapDocument["layers"]);
            var mixedLayer = Assert.IsType<JObject>(layers[0]);
            Assert.Equal(new[] { 0, 0, 1, -1 }, mixedLayer["tiles"]!.Values<int>().ToArray());
            Assert.Equal(new[] { 0, 1, 1, 0 }, mixedLayer["tile_sources"]!.Values<int>().ToArray());

            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult!.CreatedAssetFileNames, fileName => fileName.EndsWith("ground.tileset", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(EditorAssetImportService.LastTiledMapImportResult.CreatedAssetFileNames, fileName => fileName.EndsWith("decor.tileset", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_TiledTmxImportsTileAnimations()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string imagePath = Path.Combine(tempDirectory, "animated.png");
            File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string tsxPath = Path.Combine(tempDirectory, "animated.tsx");
            File.WriteAllText(tsxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <tileset version="1.10" tiledversion="1.10.2" name="animated" tilewidth="16" tileheight="16" tilecount="2" columns="2">
                 <image source="animated.png" width="32" height="16"/>
                 <tile id="0">
                  <animation>
                   <frame tileid="0" duration="120"/>
                   <frame tileid="1" duration="80"/>
                  </animation>
                 </tile>
                </tileset>
                """);

            string tmxPath = Path.Combine(tempDirectory, "animated.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="orthogonal" renderorder="right-down" width="1" height="1" tilewidth="16" tileheight="16" infinite="0">
                 <tileset firstgid="1" source="animated.tsx"/>
                 <layer id="1" name="Ground" width="1" height="1">
                  <data encoding="csv">1</data>
                 </layer>
                </map>
                """);

            bool imported = EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "AnimatedLevel.tmx"));

            Assert.True(imported);
            string tileSetPath = Path.Combine(tempDirectory, "AnimatedLevel.tileset");
            Assert.True(File.Exists(tileSetPath));

            var tileSetDocument = JObject.Parse(File.ReadAllText(tileSetPath));
            var tiles = Assert.IsType<JArray>(tileSetDocument["tiles"]);
            var animatedTile = Assert.IsType<JObject>(tiles[0]);
            Assert.Equal("Animated", (string?)animatedTile["type"]);

            var location = Assert.IsType<JObject>(animatedTile["location"]);
            Assert.Equal(0, location["x"]!.Value<int>());
            Assert.Equal(0, location["y"]!.Value<int>());
            Assert.Equal(16, location["w"]!.Value<int>());
            Assert.Equal(16, location["h"]!.Value<int>());

            var frames = Assert.IsType<JArray>(animatedTile["animation_frames"]);
            Assert.Equal(2, frames.Count);
            var firstFrame = Assert.IsType<JObject>(frames[0]);
            Assert.Equal(0, firstFrame["tile_id"]!.Value<int>());
            Assert.Equal(120, firstFrame["duration_ms"]!.Value<int>());
            var secondFrame = Assert.IsType<JObject>(frames[1]);
            Assert.Equal(1, secondFrame["tile_id"]!.Value<int>());
            Assert.Equal(80, secondFrame["duration_ms"]!.Value<int>());
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

        [Fact]
        public void ImportFile_TiledJsonAuthorsTileMapTilesetAndTextureAssets()
        {
                string tempDirectory = CreateTempDirectory();
                string? previousProjectPath = EngineEnvironment.ProjectPath;

                try
                {
                        EngineEnvironment.ProjectPath = tempDirectory;
                        EditorAssetCatalogService.Clear();

                        string imagePath = Path.Combine(tempDirectory, "tiles.png");
                        File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

                        string tsjPath = Path.Combine(tempDirectory, "tiles.tsj");
                        File.WriteAllText(tsjPath,
                                """
                                {
                                    "type": "tileset",
                                    "name": "tiles",
                                    "tilewidth": 16,
                                    "tileheight": 16,
                                    "tilecount": 1,
                                    "columns": 1,
                                    "image": "tiles.png",
                                    "imagewidth": 16,
                                    "imageheight": 16
                                }
                                """);

                        string tmjPath = Path.Combine(tempDirectory, "level.tmj");
                        File.WriteAllText(tmjPath,
                                """
                                {
                                    "type": "map",
                                    "orientation": "orthogonal",
                                    "infinite": false,
                                    "width": 2,
                                    "height": 1,
                                    "tilewidth": 16,
                                    "tileheight": 16,
                                    "tilesets": [
                                        {
                                            "firstgid": 1,
                                            "source": "tiles.tsj"
                                        }
                                    ],
                                    "layers": [
                                        {
                                            "type": "tilelayer",
                                            "name": "Ground",
                                            "width": 2,
                                            "height": 1,
                                            "data": [1, 0]
                                        }
                                    ]
                                }
                                """);

                        bool imported = EditorAssetImportService.ImportFile(tmjPath, Path.Combine(tempDirectory, "JsonLevel.tmj"));

                        Assert.True(imported);
                        string tileMapPath = Path.Combine(tempDirectory, "JsonLevel.tileMap");
                        string tileSetPath = Path.Combine(tempDirectory, "JsonLevel.tileset");
                        string texturePath = Path.Combine(tempDirectory, "tiles.texture");

                        Assert.True(File.Exists(tileMapPath));
                        Assert.True(File.Exists(tileSetPath));
                        Assert.True(File.Exists(texturePath));
                        Assert.False(Directory.Exists(Path.Combine(tempDirectory, "JsonLevel_Imported")));
                        Assert.False(Directory.Exists(Path.Combine(tempDirectory, "Textures")));

                        var tileMapDocument = JObject.Parse(File.ReadAllText(tileMapPath));
                        var layers = Assert.IsType<JArray>(tileMapDocument["layers"]);
                        var groundLayer = Assert.IsType<JObject>(layers[0]);
                        Assert.Equal("Ground", (string?)groundLayer["name"]);
                        Assert.Equal(new[] { 0, -1 }, groundLayer["tiles"]!.Values<int>().ToArray());
                }
                finally
                {
                        EditorAssetCatalogService.Clear();
                        EngineEnvironment.ProjectPath = previousProjectPath;
                        Directory.Delete(tempDirectory, recursive: true);
                }
        }

        [Fact]
        public void ImportFile_TiledJsonImportsTileAnimations()
        {
                string tempDirectory = CreateTempDirectory();
                string? previousProjectPath = EngineEnvironment.ProjectPath;

                try
                {
                        EngineEnvironment.ProjectPath = tempDirectory;
                        EditorAssetCatalogService.Clear();

                        string imagePath = Path.Combine(tempDirectory, "animated.png");
                        File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

                        string tsjPath = Path.Combine(tempDirectory, "animated.tsj");
                        File.WriteAllText(tsjPath,
                                """
                                {
                                    "type": "tileset",
                                    "name": "animated",
                                    "tilewidth": 16,
                                    "tileheight": 16,
                                    "tilecount": 2,
                                    "columns": 2,
                                    "image": "animated.png",
                                    "imagewidth": 32,
                                    "imageheight": 16,
                                    "tiles": [
                                        {
                                            "id": 0,
                                            "animation": [
                                                { "tileid": 0, "duration": 120 },
                                                { "tileid": 1, "duration": 80 }
                                            ]
                                        }
                                    ]
                                }
                                """);

                        string tmjPath = Path.Combine(tempDirectory, "animated.tmj");
                        File.WriteAllText(tmjPath,
                                """
                                {
                                    "type": "map",
                                    "orientation": "orthogonal",
                                    "infinite": false,
                                    "width": 1,
                                    "height": 1,
                                    "tilewidth": 16,
                                    "tileheight": 16,
                                    "tilesets": [
                                        { "firstgid": 1, "source": "animated.tsj" }
                                    ],
                                    "layers": [
                                        {
                                            "type": "tilelayer",
                                            "name": "Ground",
                                            "width": 1,
                                            "height": 1,
                                            "data": [1]
                                        }
                                    ]
                                }
                                """);

                        bool imported = EditorAssetImportService.ImportFile(tmjPath, Path.Combine(tempDirectory, "AnimatedJsonLevel.tmj"));

                        Assert.True(imported);
                        string tileSetPath = Path.Combine(tempDirectory, "AnimatedJsonLevel.tileset");
                        var tileSetDocument = JObject.Parse(File.ReadAllText(tileSetPath));
                        var tiles = Assert.IsType<JArray>(tileSetDocument["tiles"]);
                        var animatedTile = Assert.IsType<JObject>(tiles[0]);
                        Assert.Equal("Animated", (string?)animatedTile["type"]);
                        var frames = Assert.IsType<JArray>(animatedTile["animation_frames"]);
                        Assert.Equal(new[] { 0, 1 }, frames.Select(frame => frame!["tile_id"]!.Value<int>()).ToArray());
                        Assert.Equal(new[] { 120, 80 }, frames.Select(frame => frame!["duration_ms"]!.Value<int>()).ToArray());
                }
                finally
                {
                        EditorAssetCatalogService.Clear();
                        EngineEnvironment.ProjectPath = previousProjectPath;
                        Directory.Delete(tempDirectory, recursive: true);
                }
        }

    [Fact]
    public void ImportFile_TiledTmxRejectsUnsupportedOrientation()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string tmxPath = Path.Combine(tempDirectory, "isometric.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="isometric" width="1" height="1" tilewidth="16" tileheight="16" infinite="0">
                </map>
                """);

            var exception = Assert.Throws<NotSupportedException>(() =>
                EditorAssetImportService.ImportFile(tmxPath, Path.Combine(tempDirectory, "isometric.tmx")));

            Assert.Contains("orientation", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_ObjStaticMeshIsConvertedAndAuthorsAStaticModelAsset()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string objPath = Path.Combine(tempDirectory, "tri.obj");
            File.WriteAllText(objPath, "o Tri\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nf 1//1 2//1 3//1\n");

            bool imported = EditorAssetImportService.ImportFile(objPath, objPath);

            Assert.True(imported);
            string staticModelPath = Path.Combine(tempDirectory, "tri" + Constants.FileNameExtensions.StaticModel);
            Assert.True(File.Exists(staticModelPath), "The import did not write the static model asset.");
            var staticModelDocument = JObject.Parse(File.ReadAllText(staticModelPath));
            Assert.Equal("tri", (string?)staticModelDocument["name"]);
            Assert.Empty(Directory.GetFiles(tempDirectory, "*" + Constants.FileNameExtensions.Skeleton));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData(ImportedMaterialTemplate.LitDiffuse, "diffuse_color")]
    [InlineData(ImportedMaterialTemplate.LitPbr, "base_color")]
    public void ImportFile_TransparentObjKeepsItsOpacity(ImportedMaterialTemplate template, string colorKey)
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string objPath = Path.Combine(tempDirectory, "tri.obj");
            File.WriteAllText(objPath,
                "mtllib tri.mtl\no Tri\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nusemtl Glass\nf 1//1 2//1 3//1\n");
            File.WriteAllText(Path.Combine(tempDirectory, "tri.mtl"),
                "newmtl Glass\nKd 0.2 0.4 0.6\nKs 0.4 0.3 0.2\nd 0.09\nPr -0.5\n");

            bool imported = EditorAssetImportService.ImportFile(
                objPath, objPath, null, new EditorAssetImportOptions { MaterialTemplate = template });

            Assert.True(imported);
            var document = JObject.Parse(File.ReadAllText(Path.Combine(tempDirectory, "Glass" + Constants.FileNameExtensions.Material)));
            Assert.InRange((int)document["properties"]![colorKey]!["a"]!, 22, 23);
            var material = new MaterialAsset();
            material.Load(document);
            var compiled = new MaterialCompiler().Compile(material, new AssetContentManager());
            Assert.True(compiled.IsTransparent);
            Assert.Equal(RenderQueue.Transparent, compiled.Queue);
            if (template == ImportedMaterialTemplate.LitPbr)
            {
                Assert.Equal(0f, (float)document["properties"]!["roughness"]!);
            }
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_RiggedGlbAuthorsSkeletonAndAnimationClipAssets()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            string sourcePath = Path.Combine(FindRepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
            string glbPath = Path.Combine(tempDirectory, "Soldier.glb");
            File.Copy(sourcePath, glbPath);

            bool imported = EditorAssetImportService.ImportFile(glbPath, glbPath);

            Assert.True(imported);
            string skeletonPath = Path.Combine(tempDirectory, "Soldier" + Constants.FileNameExtensions.Skeleton);
            Assert.True(File.Exists(skeletonPath), "The import did not write the skeleton asset.");
            Assert.NotEmpty(Directory.GetFiles(tempDirectory, "*" + Constants.FileNameExtensions.SkeletonAnimation));

            // A glTF source is its own geometry: no second glb is written.
            var modelDocument = JObject.Parse(File.ReadAllText(Path.Combine(tempDirectory, "Soldier" + Constants.FileNameExtensions.Model)));
            Assert.Equal(AssetCatalog.GetByFileName("Soldier.glb").Id, Guid.Parse((string)modelDocument.SelectToken("$..geometry_asset_id")!));
            Assert.Single(Directory.GetFiles(tempDirectory, "*.glb"));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_ConvertedRiggedModelKeepsTheGlbAsSkinnedMeshGeometry()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            // A rigged, animated non-glTF source: the Soldier glb re-exported as COLLADA by Assimp.
            string riggedGlbPath = Path.Combine(FindRepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
            string sourcePath = Path.Combine(tempDirectory, "Soldier.dae");
            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(riggedGlbPath);
                Assert.True(context.ExportFile(scene, sourcePath, "collada"), "Assimp could not write the COLLADA source.");
            }

            bool imported = EditorAssetImportService.ImportFile(sourcePath, sourcePath);

            Assert.True(imported);
            string modelPath = Path.Combine(tempDirectory, "Soldier" + Constants.FileNameExtensions.Model);
            Assert.True(File.Exists(modelPath), "The import did not write the skinned mesh asset.");
            Assert.True(File.Exists(Path.Combine(tempDirectory, "Soldier" + Constants.FileNameExtensions.Skeleton)));

            string geometryPath = Path.Combine(tempDirectory, "Soldier.glb");
            Assert.True(File.Exists(geometryPath), "The converted glb was not kept next to the source.");
            var geometryAssetInfo = AssetCatalog.GetByFileName("Soldier.glb");
            Assert.NotNull(geometryAssetInfo);

            var modelDocument = JObject.Parse(File.ReadAllText(modelPath));
            var geometryToken = modelDocument.SelectToken("$..geometry_asset_id");
            Assert.NotNull(geometryToken);
            Assert.Equal(geometryAssetInfo.Id, Guid.Parse((string)geometryToken!));

            var riggedModel = new GltfRiggedModelReader(null, null).LoadAsset(geometryPath);
            Assert.True(riggedModel.NumberOfBonesInUse > 1, "The kept glb lost the skeleton.");
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ImportTiledMap_ImageSharingItsBaseName_KeepsTheTextureAssetOfTheOtherImage()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            ImportMap(projectDirectory, "first", WriteImage(sourceDirectory, "wood.png", 1));
            string wrapperPath = Path.Combine(projectDirectory, "wood.texture");
            byte[] wrapperBytes = File.ReadAllBytes(wrapperPath);

            ImportMap(projectDirectory, "second", WriteImage(sourceDirectory, "wood.jpg", 2));

            Assert.Equal(wrapperBytes, File.ReadAllBytes(wrapperPath));
            Assert.Equal("wood.png", GetSampledImage(wrapperPath));
            Assert.Equal("wood_2.jpg", GetSampledImage(Path.Combine(projectDirectory, "wood_2.texture")));
            Assert.Equal(File.ReadAllBytes(Path.Combine(sourceDirectory, "wood.jpg")), File.ReadAllBytes(Path.Combine(projectDirectory, "wood_2.jpg")));
        });
    }

    [Fact]
    public void ImportTiledMap_TwoImagesWithTheSameBaseName_GivesEachItsTextureAsset()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            ImportMap(projectDirectory, "level", WriteImage(sourceDirectory, "wood.png", 1), WriteImage(sourceDirectory, "wood.jpg", 2));

            Assert.Equal("wood.png", GetSampledImage(Path.Combine(projectDirectory, "wood.texture")));
            Assert.Equal("wood_2.jpg", GetSampledImage(Path.Combine(projectDirectory, "wood_2.texture")));
        });
    }

    [Fact]
    public void ImportTiledMap_SameImageAgain_AddsNoFile()
    {
        WithTextureImportProject((projectDirectory, _) =>
        {
            string imagePath = WriteImage(projectDirectory, "wood.png", 1);
            ImportMap(projectDirectory, "level", imagePath);
            string[] files = Directory.GetFiles(projectDirectory).Order().ToArray();

            ImportMap(projectDirectory, "level", imagePath);

            Assert.Equal(files, Directory.GetFiles(projectDirectory).Order().ToArray());
            Assert.Equal("wood.png", GetSampledImage(Path.Combine(projectDirectory, "wood.texture")));
        });
    }

    [Fact]
    public void ImportTiledMap_ImageInPlaceWithTakenBaseName_AddsOnlyItsTextureAssetOnce()
    {
        WithTextureImportProject((projectDirectory, _) =>
        {
            ImportMap(projectDirectory, "first", WriteImage(projectDirectory, "wood.png", 1));
            string imagePath = WriteImage(projectDirectory, "wood.jpg", 2);
            ImportMap(projectDirectory, "second", imagePath);
            string[] files = Directory.GetFiles(projectDirectory).Order().ToArray();

            ImportMap(projectDirectory, "second", imagePath);
            ImportMap(projectDirectory, "second", imagePath);

            Assert.Equal(files, Directory.GetFiles(projectDirectory).Order().ToArray());
            Assert.False(File.Exists(Path.Combine(projectDirectory, "wood_2.jpg")));
            Assert.Equal("wood.png", GetSampledImage(Path.Combine(projectDirectory, "wood.texture")));
            Assert.Equal("wood.jpg", GetSampledImage(Path.Combine(projectDirectory, "wood_2.texture")));
        });
    }

    [Fact]
    public void ImportTiledMap_ImageInPlaceWithTakenBaseName_ReusesATextureAssetThatSamplesIt()
    {
        WithTextureImportProject((projectDirectory, _) =>
        {
            ImportMap(projectDirectory, "first", WriteImage(projectDirectory, "wood.png", 1));
            string imagePath = WriteImage(projectDirectory, "wood.jpg", 2);
            ImportMap(projectDirectory, "second", imagePath);
            string renamedPath = Path.Combine(projectDirectory, "planks.texture");
            File.Move(Path.Combine(projectDirectory, "wood_2.texture"), renamedPath);
            var wrapperInfo = AssetCatalog.GetByFileName("wood_2.texture")!;
            Assert.True(EditorAssetCatalogService.TryRemoveEntry(wrapperInfo.Id, out var removed));
            wrapperInfo.FileName = "planks.texture";
            EditorAssetCatalogService.RestoreEntry(wrapperInfo);
            byte[] wrapperBytes = File.ReadAllBytes(renamedPath);

            string[] woodFiles = Directory.GetFiles(projectDirectory, "wood*").Order().ToArray();

            ImportMap(projectDirectory, "third", imagePath);

            Assert.Equal(woodFiles, Directory.GetFiles(projectDirectory, "wood*").Order().ToArray());
            Assert.Equal(wrapperBytes, File.ReadAllBytes(renamedPath));
        });
    }

    [Fact]
    public void ImportTiledMap_IdenticalExternalImageAgain_ReusesItAndItsTextureAsset()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            string imagePath = WriteImage(sourceDirectory, "wood.png", 1);
            ImportMap(projectDirectory, "level", imagePath);
            string wrapperPath = Path.Combine(projectDirectory, "wood.texture");
            var wrapper = JObject.Parse(File.ReadAllText(wrapperPath));
            wrapper["sampler_state"] = new JObject { ["kept"] = true };
            File.WriteAllText(wrapperPath, wrapper.ToString());
            byte[] wrapperBytes = File.ReadAllBytes(wrapperPath);
            string[] woodFiles = Directory.GetFiles(projectDirectory, "wood*").Order().ToArray();

            ImportMap(projectDirectory, "other", imagePath);

            Assert.Equal(woodFiles, Directory.GetFiles(projectDirectory, "wood*").Order().ToArray());
            Assert.Equal(wrapperBytes, File.ReadAllBytes(wrapperPath));
        });
    }

    [Fact]
    public void ImportTiledMap_DifferentExternalImageTwice_AddsOneNumberedCopyAndOverwritesNothing()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            string imagePath = WriteImage(sourceDirectory, "wood.png", 1);
            ImportMap(projectDirectory, "level", imagePath);
            byte[] firstWrapperBytes = File.ReadAllBytes(Path.Combine(projectDirectory, "wood.texture"));
            WriteImage(sourceDirectory, "wood.png", 2);

            ImportMap(projectDirectory, "other", imagePath);
            string[] woodFiles = Directory.GetFiles(projectDirectory, "wood*").Order().ToArray();
            ImportMap(projectDirectory, "third", imagePath);

            Assert.Equal(woodFiles, Directory.GetFiles(projectDirectory, "wood*").Order().ToArray());
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(projectDirectory, "wood.png")));
            Assert.Equal(firstWrapperBytes, File.ReadAllBytes(Path.Combine(projectDirectory, "wood.texture")));
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(projectDirectory, "wood_2.png")));
            Assert.Equal("wood_2.png", GetSampledImage(Path.Combine(projectDirectory, "wood_2.texture")));
        });
    }

    [Fact]
    public void ImportTiledMap_AnotherMapWithTheSameTilesetName_NumbersTheTilesetAndKeepsTheFirstOne()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            string shared = WriteImage(sourceDirectory, "stone.png", 9);
            ImportMap(projectDirectory, "first", WriteImage(sourceDirectory, "wood.png", 1), shared);
            string terrainPath = Path.Combine(projectDirectory, "set0.tileset");
            byte[] terrainBytes = File.ReadAllBytes(terrainPath);
            string sharedTileSetPath = Path.Combine(projectDirectory, "set1.tileset");
            byte[] sharedBytes = File.ReadAllBytes(sharedTileSetPath);

            ImportMap(projectDirectory, "second", WriteImage(sourceDirectory, "grass.png", 2), shared);

            Assert.Equal(terrainBytes, File.ReadAllBytes(terrainPath));
            Assert.Equal(sharedBytes, File.ReadAllBytes(sharedTileSetPath));
            Assert.False(File.Exists(Path.Combine(projectDirectory, "set1_2.tileset")));
            var numbered = AssetCatalog.GetByFileName("set0_2.tileset")!;
            var secondMap = JObject.Parse(File.ReadAllText(Path.Combine(projectDirectory, "second.tileMap")));
            Assert.Equal(numbered.Id, Guid.Parse((string)secondMap["tile_set_asset_id"]!));
            Assert.Equal(AssetCatalog.GetByFileName("set1.tileset")!.Id, Guid.Parse((string)secondMap["tile_set_asset_ids"]![1]!));
        });
    }

    [Fact]
    public void ImportTiledMap_SameMapNameWithAnotherContent_NumbersTheMapAndItsTileset()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            ImportMap(projectDirectory, "level", WriteImage(sourceDirectory, "wood.png", 1));
            byte[] mapBytes = File.ReadAllBytes(Path.Combine(projectDirectory, "level.tileMap"));
            byte[] tileSetBytes = File.ReadAllBytes(Path.Combine(projectDirectory, "level.tileset"));

            ImportMap(projectDirectory, "level", WriteImage(sourceDirectory, "grass.png", 2));
            string[] files = Directory.GetFiles(projectDirectory).Order().ToArray();
            ImportMap(projectDirectory, "level", Path.Combine(sourceDirectory, "grass.png"));

            Assert.Equal(mapBytes, File.ReadAllBytes(Path.Combine(projectDirectory, "level.tileMap")));
            Assert.Equal(tileSetBytes, File.ReadAllBytes(Path.Combine(projectDirectory, "level.tileset")));
            Assert.True(File.Exists(Path.Combine(projectDirectory, "level_2.tileMap")));
            Assert.True(File.Exists(Path.Combine(projectDirectory, "level_2.tileset")));
            Assert.Equal(files, Directory.GetFiles(projectDirectory).Order().ToArray());
            Assert.NotEqual(AssetCatalog.GetByFileName("level.tileMap")!.Name, AssetCatalog.GetByFileName("level_2.tileMap")!.Name);
        });
    }

    [Fact]
    public void ImportTiledMap_CatalogEntryWithoutFile_KeepsItsId()
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            ImportMap(projectDirectory, "level", WriteImage(sourceDirectory, "wood.png", 1));
            Guid mapId = AssetCatalog.GetByFileName("level.tileMap")!.Id;
            File.Delete(Path.Combine(projectDirectory, "level.tileMap"));

            ImportMap(projectDirectory, "level", Path.Combine(sourceDirectory, "wood.png"));

            Assert.Equal(mapId, AssetCatalog.GetByFileName("level.tileMap")!.Id);
            Assert.False(File.Exists(Path.Combine(projectDirectory, "level_2.tileMap")));
        });
    }

    [Theory]
    [InlineData(4)]
    [InlineData(12)]
    public void ImportTiledMap_LayerDepthOffsets_RiseAndStayBelowOnePassStep(int layerCount)
    {
        WithTextureImportProject((projectDirectory, sourceDirectory) =>
        {
            WriteImage(sourceDirectory, "wood.png", 1);
            string layers = string.Concat(Enumerable.Range(0, layerCount).Select(index =>
                $"<layer id=\"{index + 1}\" name=\"L{index}\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer>"));
            string objects = string.Concat(Enumerable.Range(0, layerCount).Select(index =>
                $"<objectgroup id=\"{layerCount + index + 1}\" name=\"O{index}\"/>"));
            string tmxPath = Path.Combine(sourceDirectory, "deep.tmx");
            File.WriteAllText(tmxPath,
                "<map version=\"1.10\" orientation=\"orthogonal\" width=\"1\" height=\"1\" tilewidth=\"16\" tileheight=\"16\" infinite=\"0\">"
                + "<tileset firstgid=\"1\" name=\"set\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
                + "<image source=\"wood.png\" width=\"16\" height=\"16\"/></tileset>"
                + layers + objects + "</map>");

            EditorAssetImportService.ImportTiledMap(tmxPath, Path.Combine(projectDirectory, "deep.tmx"));

            var map = JObject.Parse(File.ReadAllText(Path.Combine(projectDirectory, "deep.tileMap")));
            foreach (var key in new[] { "layers", "object_layers" })
            {
                float[] offsets = ((JArray)map[key]!).Select(layer => layer["z_offset"]!.Value<float>()).ToArray();
                Assert.Equal(layerCount, offsets.Length);
                Assert.Equal(offsets.Order(), offsets);
                Assert.Equal(offsets.Distinct(), offsets);
                Assert.True(offsets[^1] < 1f, $"{key}: {offsets[^1]}");
                if (layerCount <= 10)
                {
                    Assert.Equal(Enumerable.Range(0, layerCount).Select(index => index * 0.1f), offsets);
                }
            }
        });
    }

    private static void WithTextureImportProject(Action<string, string> test)
    {
        string projectDirectory = CreateTempDirectory();
        string sourceDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = projectDirectory;
            EditorAssetCatalogService.Clear();
            test(projectDirectory, sourceDirectory);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(projectDirectory, true);
            Directory.Delete(sourceDirectory, true);
        }
    }

    // The import tests the extension of an image, not its content.
    private static string WriteImage(string directory, string fileName, byte content)
    {
        string path = Path.Combine(directory, fileName);
        File.WriteAllBytes(path, new[] { content });
        return path;
    }

    private static void ImportMap(string projectDirectory, string mapName, params string[] imagePaths)
    {
        string sourceDirectory = Path.GetDirectoryName(imagePaths[0])!;
        string tmxPath = Path.Combine(sourceDirectory, mapName + ".tmx");
        string tilesets = string.Concat(imagePaths.Select((imagePath, index) =>
            $"<tileset firstgid=\"{index + 1}\" name=\"set{index}\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
            + $"<image source=\"{Path.GetFileName(imagePath)}\" width=\"16\" height=\"16\"/></tileset>"));
        File.WriteAllText(tmxPath,
            "<map version=\"1.10\" orientation=\"orthogonal\" width=\"1\" height=\"1\" tilewidth=\"16\" tileheight=\"16\" infinite=\"0\">"
            + tilesets
            + "<layer id=\"1\" name=\"Ground\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer></map>");

        EditorAssetImportService.ImportTiledMap(tmxPath, Path.Combine(projectDirectory, mapName + ".tmx"));
    }

    private static string GetSampledImage(string wrapperPath)
    {
        var wrapper = JObject.Parse(File.ReadAllText(wrapperPath));
        return AssetCatalog.Get(Guid.Parse(wrapper["texture_asset_id"]!.Value<string>()!))!.FileName;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}