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
}
