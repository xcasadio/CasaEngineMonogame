using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content the skinned tint and blend demo relies on (ADR-0291): it reuses the model of the mesh blend modes demo
/// (<c>CasaEngine.Demos/Content/SkinnedMesh/blend_discs.gltf</c>), read by the engine's own reader. The demo expects the centre of the
/// image to be the opaque grey plane alone, and the two discs to be blended by their asset. The demo itself needs a window and is
/// not run here.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SkinnedTintBlendDemoDataTests
{
    [Fact]
    public void TheCentreOfTheModelIsTheOpaqueGreyPlaneAlone_AndTheDiscsAreBlendedByTheirAsset()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "blend_discs.gltf");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        Assert.Equal(3, model.Meshes.Length);

        var plane = model.Meshes[0];
        Assert.Equal(RiggedMaterialAlphaMode.Opaque, plane.ImportedMaterial.AlphaMode);
        Assert.All(plane.Vertices, vertex => Assert.Equal(0.5f, vertex.Color.X, 3));
        Assert.True(plane.Vertices.Min(vertex => vertex.Position.X) < -0.3f && plane.Vertices.Max(vertex => vertex.Position.X) > 0.3f);

        // The discs stop 0.3 units from the middle: the centre of the image shows the plane only.
        var subtractive = model.Meshes[1];
        var additive = model.Meshes[2];
        Assert.Equal(RiggedMaterialAlphaMode.Blend, subtractive.ImportedMaterial.AlphaMode);
        Assert.Equal(RiggedMaterialBlendMode.Subtractive, subtractive.ImportedMaterial.BlendMode);
        Assert.Equal(RiggedMaterialAlphaMode.Blend, additive.ImportedMaterial.AlphaMode);
        Assert.Equal(RiggedMaterialBlendMode.Additive, additive.ImportedMaterial.BlendMode);
        float subtractiveRight = subtractive.Vertices.Max(vertex => vertex.Position.X);
        float additiveLeft = additive.Vertices.Min(vertex => vertex.Position.X);
        Assert.True(subtractiveRight <= -0.3f + 1e-4f, $"subtractive disc max x {subtractiveRight}");
        Assert.True(additiveLeft >= 0.3f - 1e-4f, $"additive disc min x {additiveLeft}");
    }

    [Fact]
    public void TheDemoAction_IsInTheInputConfiguration()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "demos-input.buttonsMapping");
        var buttons = (JArray)JObject.Parse(File.ReadAllText(path))["buttons"]!;

        var next = buttons.Single(button => (string)button["name"]! == "SkinnedTintBlend.Next");
        Assert.Equal("Space", (string)next["key_button"]!["key"]!);
        Assert.Equal("A", (string)next["alternative_key_button"]!["game_pad_button"]!);
    }
}
