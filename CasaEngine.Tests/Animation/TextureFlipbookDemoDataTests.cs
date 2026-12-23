using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content of the texture flipbook and bone attachment demo (<c>CasaEngine.Demos/Content/SkinnedMesh/flipbook_character.gltf</c>):
/// what the demo relies on is true of the file, read by the engine's own reader. The demo itself needs a window and is not run here.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class TextureFlipbookDemoDataTests
{
    [Fact]
    public void TheModelAssetAndItsGltfFile_AreCataloguedAndCopiedWithTheDemoContent()
    {
        string content = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content");
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(content, "AssetInfos.json")))["asset_infos"]!;
        var model = JObject.Parse(File.ReadAllText(Path.Combine(content, "SkinnedMesh", "flipbook_character.model")));

        string FileOf(string id) => (string)catalog.Single(entry => (string)entry["id"]! == id)["file_name"]!;

        Assert.Equal("SkinnedMesh\\flipbook_character.model", FileOf((string)model["id"]!));
        Assert.Equal("SkinnedMesh\\flipbook_character.gltf", FileOf((string)model["rigged_model_asset_id"]!));

        string mgcb = File.ReadAllText(Path.Combine(content, "Content.mgcb"));
        Assert.Contains("/copy:SkinnedMesh/flipbook_character.gltf", mgcb);
        Assert.Contains("/copy:SkinnedMesh/flipbook_character.model", mgcb);
    }

    [Fact]
    public void OnlyTheFrontOfTheHead_MapsToTheFaceRegion_TheRestReadsAWhiteTexel()
    {
        RiggedModel model = Load();
        var mesh = Assert.Single(model.Meshes);
        var faceMax = new Vector2(16f / 64f, 16f / 32f);
        var white = new Vector2(56f / 64f, 24f / 32f);

        var face = mesh.Vertices.Where(vertex => vertex.TextureCoordinate != white).ToArray();

        Assert.Equal(4, face.Length);
        Assert.All(face, vertex => Assert.True(vertex.Normal.Z > 0.5f, "a face vertex looks towards +Z"));
        Assert.Equal(
            new[] { Vector2.Zero, new Vector2(faceMax.X, 0f), faceMax, new Vector2(0f, faceMax.Y) }.OrderBy(uv => uv.X).ThenBy(uv => uv.Y),
            face.Select(vertex => vertex.TextureCoordinate).OrderBy(uv => uv.X).ThenBy(uv => uv.Y));
    }

    [Fact]
    public void EachArm_HasAHandJointAtTheLowerEndOfItsBox()
    {
        RiggedModel model = Load();

        foreach (var (hand, arm) in new[] { ("HandL", "ArmL"), ("HandR", "ArmR") })
        {
            var node = Assert.Single(model.FlatListToAllNodes, candidate => candidate.Name == hand);
            Assert.Equal(arm, node.Parent.Name);
            Assert.True(node.IsThisARealBone);
            Assert.Equal(new Vector3(0f, -0.8f, 0f), node.BindLocalTransformMg.Translation);
        }
    }

    private static RiggedModel Load()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "flipbook_character.gltf");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        return model;
    }
}
