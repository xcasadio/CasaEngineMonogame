using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content of the lit and unlit characters demo (<c>CasaEngine.Demos/Content/SkinnedMesh/flipbook_character_unlit.gltf</c>): what
/// the demo relies on is true of the files, read by the engine's own reader. The demo itself needs a window and is not run here.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SkinnedUnlitDemoDataTests
{
    private static string Content => Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content");

    [Fact]
    public void TheModelAssetAndItsGltfFile_AreCataloguedAndCopiedWithTheDemoContent()
    {
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(Content, "AssetInfos.json")))["asset_infos"]!;
        var model = JObject.Parse(File.ReadAllText(Path.Combine(Content, "SkinnedMesh", "flipbook_character_unlit.model")));

        string FileOf(string id) => (string)catalog.Single(entry => (string)entry["id"]! == id)["file_name"]!;

        Assert.Equal("SkinnedMesh\\flipbook_character_unlit.model", FileOf((string)model["id"]!));
        Assert.Equal("SkinnedMesh\\flipbook_character_unlit.gltf", FileOf((string)model["rigged_model_asset_id"]!));

        string mgcb = File.ReadAllText(Path.Combine(Content, "Content.mgcb"));
        Assert.Contains("/copy:SkinnedMesh/flipbook_character_unlit.gltf", mgcb);
        Assert.Contains("/copy:SkinnedMesh/flipbook_character_unlit.model", mgcb);
    }

    [Fact]
    public void TheTwoFiles_DifferByTheUnlitMarkOnly()
    {
        JObject lit = Parse("flipbook_character.gltf");
        JObject unlit = Parse("flipbook_character_unlit.gltf");

        Assert.True(unlit.Remove("extensionsUsed"));
        Assert.True(((JObject)unlit["materials"]![0]!).Remove("extensions"));
        unlit["asset"] = lit["asset"];

        Assert.True(JToken.DeepEquals(lit, unlit), "the two characters are the same but for the mark");
    }

    [Fact]
    public void TheReader_MarksTheMaterialOfTheSecondFileOnly()
    {
        Assert.All(Load("flipbook_character.gltf").Meshes, mesh => Assert.False(mesh.ImportedMaterial.Unlit));
        Assert.All(Load("flipbook_character_unlit.gltf").Meshes, mesh => Assert.True(mesh.ImportedMaterial.Unlit));
    }

    private static JObject Parse(string fileName) => JObject.Parse(File.ReadAllText(Path.Combine(Content, "SkinnedMesh", fileName)));

    private static RiggedModel Load(string fileName)
    {
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(Path.Combine(Content, "SkinnedMesh", fileName));
        Assert.NotNull(model);
        return model;
    }
}
