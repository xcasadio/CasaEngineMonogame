using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The content the skinned tint and blend demo relies on (ADR-0295, ADR-0296): it reuses the model of the mesh blend modes demo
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
    public void ThePlane_HasNoTexture_AndReadsTheSameTexelEverywhere_SoAOneByOneTextureIsEnough()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "blend_discs.gltf");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);

        // The demo puts a 1 x 1 texture of a known texel on the plane at run time (ADR-0296): the plane carries none, and every vertex
        // has the same texture coordinate, so the centre of the image shows that texel whatever the coordinate is.
        var plane = model.Meshes[0];
        Assert.Null(plane.Texture);
        Assert.NotEmpty(plane.Vertices);
        Assert.All(plane.Vertices, vertex => Assert.Equal(plane.Vertices[0].TextureCoordinate, vertex.TextureCoordinate));
    }

    [Fact]
    public void TheDemoActions_AreInTheInputConfiguration()
    {
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "demos-input.buttonsMapping");
        var buttons = (JArray)JObject.Parse(File.ReadAllText(path))["buttons"]!;

        var next = buttons.Single(button => (string)button["name"]! == "SkinnedTintBlend.Next");
        Assert.Equal("Space", (string)next["key_button"]!["key"]!);
        Assert.Equal("A", (string)next["alternative_key_button"]!["game_pad_button"]!);

        // The second action switches the red tint between the tint of the final colour and the tint of the base colour (ADR-0296).
        var mode = buttons.Single(button => (string)button["name"]! == "SkinnedTintBlend.Mode");
        Assert.Equal("B", (string)mode["key_button"]!["key"]!);
        Assert.Equal("X", (string)mode["alternative_key_button"]!["game_pad_button"]!);

        // The third action switches the blended layers of the front model between all layers and the nearest layer (ADR-0315).
        var layering = buttons.Single(button => (string)button["name"]! == "SkinnedTintBlend.Layering");
        Assert.Equal("L", (string)layering["key_button"]!["key"]!);
        Assert.Equal("Y", (string)layering["alternative_key_button"]!["game_pad_button"]!);

        // Every action of the demo has its own keyboard key and its own game pad button.
        var actions = new[] { next, mode, layering };
        Assert.Equal(actions.Length, actions.Select(button => (string)button["key_button"]!["key"]!).Distinct().Count());
        Assert.Equal(actions.Length, actions.Select(button => (string)button["alternative_key_button"]!["game_pad_button"]!).Distinct().Count());
    }

    [Fact]
    public void TheDemo_HasSixStates_WithTheAlphaStateBeforeTheHiddenOne()
    {
        // The demo is not compiled in the test project: its state list is read from its source. The alpha state of ADR-0315 is the fifth,
        // the hidden entity the sixth, as AlphaState and HiddenState say.
        string path = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Demos", "SkinnedTintBlendDemo.cs");
        string source = File.ReadAllText(path);
        int start = source.IndexOf("StateLabels =", StringComparison.Ordinal);
        int end = source.IndexOf("};", start, StringComparison.Ordinal);
        string[] labels = source[start..end].Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith('"')).ToArray();

        Assert.Equal(6, labels.Length);
        Assert.StartsWith("\"5/6  alpha, opacity 0.5", labels[4]);
        Assert.StartsWith("\"6/6  hidden", labels[5]);
        Assert.Contains("private const int AlphaState = 4;", source);
        Assert.Contains("private const int HiddenState = 5;", source);
    }
}
