using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content of the mesh blend modes demo (<c>CasaEngine.Demos/Content/SkinnedMesh/blend_discs.gltf</c>, ADR-0288): what
/// the demo relies on is true of the file, read by the engine's own reader. The demo itself needs a window and is not run here.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class MeshBlendModesDemoDataTests
{
    [Fact]
    public void TheModelAssetAndItsGltfFile_AreCataloguedAndCopiedWithTheDemoContent()
    {
        string content = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content");
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(content, "AssetInfos.json")))["asset_infos"]!;
        var model = JObject.Parse(File.ReadAllText(Path.Combine(content, "SkinnedMesh", "blend_discs.model")));

        string FileOf(string id) => (string)catalog.Single(entry => (string)entry["id"]! == id)["file_name"]!;

        Assert.Equal("SkinnedMesh\\blend_discs.model", FileOf((string)model["id"]!));
        Assert.Equal("SkinnedMesh\\blend_discs.gltf", FileOf((string)model["rigged_model_asset_id"]!));

        string mgcb = File.ReadAllText(Path.Combine(content, "Content.mgcb"));
        Assert.Contains("/copy:SkinnedMesh/blend_discs.gltf", mgcb);
        Assert.Contains("/copy:SkinnedMesh/blend_discs.model", mgcb);
    }

    [Fact]
    public void ThePlaneIsOpaqueGrey_TheLeftDiscSubtractsRed_AndTheRightDiscAddsBlue_AtHalfAlpha()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "blend_discs.gltf");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        Assert.Equal(3, model.Meshes.Length);

        var ground = model.Meshes[0];
        Assert.Equal(RiggedMaterialAlphaMode.Opaque, ground.ImportedMaterial.AlphaMode);
        // The display colour of the plane is a grey of 0.5 (COLOR_0 holds its linear value).
        Assert.All(ground.Vertices, vertex => Assert.Equal(0.5f, vertex.Color.X, 3));

        AssertDisc(model.Meshes[1], RiggedMaterialBlendMode.Subtractive, red: 1.0f, blue: 0.0f);
        AssertDisc(model.Meshes[2], RiggedMaterialBlendMode.Additive, red: 0.0f, blue: 1.0f);
    }

    private static void AssertDisc(RiggedModel.RiggedModelMesh disc, RiggedMaterialBlendMode blendMode, float red, float blue)
    {
        Assert.Equal(RiggedMaterialAlphaMode.Blend, disc.ImportedMaterial.AlphaMode);
        Assert.Equal(blendMode, disc.ImportedMaterial.BlendMode);
        Assert.Equal(0.5f, disc.ImportedMaterial.BaseColorFactor.W);
        Assert.True(disc.IsDoubleSided);
        Assert.All(disc.Vertices, vertex =>
        {
            Assert.Equal(red, vertex.Color.X, 3);
            Assert.Equal(0.0f, vertex.Color.Y, 3);
            Assert.Equal(blue, vertex.Color.Z, 3);
            Assert.Equal(1.0f, vertex.Color.W);
        });
    }
}
