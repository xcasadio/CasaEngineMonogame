using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The editor import of a glTF static model keeps the vertex colours and the embedded images of its source (ADR-0299): the colours
/// go into the <c>.staticModel</c>, an embedded image is written next to it as '&lt;model&gt;-image-&lt;index&gt;.png' and imported
/// as a texture, like an external image.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class StaticModelImportEmbeddedImageTests
{
    private const string Body = $$"""
        "nodes": [ { "mesh": 0, "name": "Painted" } ],
        "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2, "COLOR_0": 5 }, "indices": 4, "material": 0 } ] } ],
        "images": [ { "uri": "data:image/png;base64,{{StaticModelImportOutputTests.PngBase64}}" } ],
        "textures": [ { "source": 0 } ],
        "materials": [ { "name": "Paint", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } } ]
        """;

    // A second 1x1 image with other bytes.
    private const string OtherPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYPj/HwADAgH/p6nuGwAAAABJRU5ErkJggg==";

    [Fact]
    public void ImportFile_WritesTheEmbeddedImageAsATexture_AndKeepsTheVertexColours()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            string gltfPath = StaticModelImportOutputTests.WriteGltf(directory, "crate", Body);

            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));

            string imagePath = Path.Combine(directory, "crate-image-0.png");
            Assert.True(File.Exists(imagePath), "the embedded image is written next to the model");
            Assert.Equal(Convert.FromBase64String(StaticModelImportOutputTests.PngBase64), File.ReadAllBytes(imagePath));

            string texturePath = Path.ChangeExtension(imagePath, Constants.FileNameExtensions.Texture);
            Assert.True(File.Exists(texturePath), "the embedded image is imported as a texture asset");
            Guid textureId = Guid.Parse((string)JObject.Parse(File.ReadAllText(texturePath))["id"]!);

            var model = JObject.Parse(File.ReadAllText(Path.Combine(directory, "crate" + Constants.FileNameExtensions.StaticModel)));
            var mesh = (JObject)((JArray)model["meshes"]!).Single();
            Assert.Equal(textureId, Guid.Parse((string)mesh["texture_asset_id"]!));
            var colors = Assert.IsType<JArray>(mesh["colors"]);
            Assert.Equal(4, colors.Count);
            Assert.True(JToken.DeepEquals(new JArray(255, 0, 0, 255), colors[0]));

            // The material written for the mesh refers to the same texture.
            string materialText = string.Join("\n", Directory.GetFiles(directory, "*" + Constants.FileNameExtensions.Material).Select(File.ReadAllText));
            Assert.Contains(textureId.ToString(), materialText, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ImportFile_AnotherModelWithTheSameName_NumbersTheImageAndTheModel()
    {
        WithProject(directory =>
        {
            string gltfPath = StaticModelImportOutputTests.WriteGltf(directory, "hero", Body);
            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));
            string modelPath = Path.Combine(directory, "hero" + Constants.FileNameExtensions.StaticModel);
            string imagePath = Path.Combine(directory, "hero-image-0.png");
            byte[] modelBytes = File.ReadAllBytes(modelPath);
            byte[] imageBytes = File.ReadAllBytes(imagePath);

            string otherSource = Path.Combine(directory, "other");
            Directory.CreateDirectory(otherSource);
            string secondPath = StaticModelImportOutputTests.WriteGltf(otherSource, "hero", Body.Replace(
                StaticModelImportOutputTests.PngBase64, OtherPngBase64));
            Assert.True(EditorAssetImportService.ImportFile(secondPath, Path.Combine(directory, "hero.glb")));

            Assert.Equal(modelBytes, File.ReadAllBytes(modelPath));
            Assert.Equal(imageBytes, File.ReadAllBytes(imagePath));
            Assert.True(File.Exists(Path.Combine(directory, "hero_2" + Constants.FileNameExtensions.StaticModel)));
            Assert.Equal(Convert.FromBase64String(OtherPngBase64), File.ReadAllBytes(Path.Combine(directory, "hero-image-0_2.png")));
        });
    }

    [Fact]
    public void ImportFile_TheSameModelAgain_AddsNoFile()
    {
        WithProject(directory =>
        {
            string gltfPath = StaticModelImportOutputTests.WriteGltf(directory, "hero", Body);
            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));
            string[] files = Directory.GetFiles(directory).Order().ToArray();
            string modelPath = Path.Combine(directory, "hero" + Constants.FileNameExtensions.StaticModel);
            byte[] modelBytes = File.ReadAllBytes(modelPath);

            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));

            Assert.Equal(string.Join("|", files.Select(Path.GetFileName)), string.Join("|", Directory.GetFiles(directory).Order().Select(Path.GetFileName)));
            Assert.Equal(modelBytes, File.ReadAllBytes(modelPath));
        });
    }

    [Fact]
    public void ImportFile_AnotherModelWithAnIdenticalMaterial_GetsItsOwnCopy()
    {
        WithProject(directory =>
        {
            string body = Body.Replace("\"baseColorTexture\": { \"index\": 0 }", "\"baseColorFactor\": [ 1, 0, 0, 1 ]");
            string heroPath = StaticModelImportOutputTests.WriteGltf(directory, "hero", body);
            string villainPath = StaticModelImportOutputTests.WriteGltf(directory, "villain", body);
            Assert.True(EditorAssetImportService.ImportFile(heroPath, heroPath));

            Assert.True(EditorAssetImportService.ImportFile(villainPath, villainPath));

            Assert.True(File.Exists(Path.Combine(directory, "Paint_2" + Constants.FileNameExtensions.Material)));
            string[] files = Directory.GetFiles(directory).Order().ToArray();

            Assert.True(EditorAssetImportService.ImportFile(heroPath, heroPath));
            Assert.True(EditorAssetImportService.ImportFile(villainPath, villainPath));

            Assert.Equal(string.Join("|", files.Select(Path.GetFileName)), string.Join("|", Directory.GetFiles(directory).Order().Select(Path.GetFileName)));
        });
    }

    [Fact]
    public void ImportFile_AgainWithAnExternalImage_KeepsTheSamplerOfTheTexture()
    {
        WithProject(directory =>
        {
            File.WriteAllBytes(Path.Combine(directory, "paint.png"), Convert.FromBase64String(StaticModelImportOutputTests.PngBase64));
            string gltfPath = StaticModelImportOutputTests.WriteGltf(directory, "hero", Body.Replace(
                "data:image/png;base64," + StaticModelImportOutputTests.PngBase64, "paint.png"));
            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));
            string texturePath = Path.Combine(directory, "paint" + Constants.FileNameExtensions.Texture);
            JObject texture = JObject.Parse(File.ReadAllText(texturePath));
            texture["sampler_state"] = new JObject { ["edited_by_the_author"] = true };
            File.WriteAllText(texturePath, texture.ToString());
            byte[] edited = File.ReadAllBytes(texturePath);

            Assert.True(EditorAssetImportService.ImportFile(gltfPath, gltfPath));

            Assert.Equal(edited, File.ReadAllBytes(texturePath));
        });
    }

    private static void WithProject(Action<string> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            test(directory);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }
}
