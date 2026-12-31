using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The ground of <c>DemoWorld</c> of SkinnedAnimationSample is a walk mesh, which draws nothing: two flat boxes show its two
/// surfaces.
/// </summary>
public sealed class SkinnedAnimationSampleGroundTests
{
    private static readonly string ProjectPath = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "Projects", "SkinnedAnimationSample");

    [Theory]
    // The extents of the triangles of DemoGround tagged wood, then grass.
    [InlineData("GroundWood", -4.0, -0.8)]
    [InlineData("GroundGrass", -0.8, 4.0)]
    public void ASurfaceOfTheGround_IsShownByABoxOverItsExtent_UnderTheFeet(string name, double minX, double maxX)
    {
        var world = Read("DemoWorld.world");
        var catalog = Read("AssetInfos.json")["asset_infos"]!;
        var root = world["entity_references"]!.Select(reference => reference["entity"]!)
            .Single(entity => (string)entity["name"]! == name)["root_component"]!;

        Assert.Equal("StaticModelComponent", (string?)root["type"]);
        var position = root["coordinates"]!["position"]!;
        var scale = root["coordinates"]!["scale"]!;
        Assert.Equal(minX, (double)position["x"]! - (double)scale["x"]! / 2, 3);
        Assert.Equal(maxX, (double)position["x"]! + (double)scale["x"]! / 2, 3);
        Assert.Equal(-2.0, (double)position["z"]! - (double)scale["z"]! / 2, 3);
        Assert.Equal(2.0, (double)position["z"]! + (double)scale["z"]! / 2, 3);
        Assert.Equal(0.0, (double)position["y"]! + (double)scale["y"]! / 2, 3);

        // The model, the material and its texture are all in the catalogue, with their files.
        AssertInCatalogue(catalog, (string)root["static_model_asset_id"]!);
        var material = Read(AssertInCatalogue(catalog, (string)root["material_slot_overrides"]![0]!["material_asset_id"]!));
        var texture = Read(AssertInCatalogue(catalog, (string)material["properties"]!["base_color_texture"]!));
        AssertInCatalogue(catalog, (string)texture["texture_asset_id"]!);
    }

    private static string AssertInCatalogue(JToken catalog, string id)
    {
        var file = (string)catalog.Single(entry => (string)entry["id"]! == id)["file_name"]!;
        file = file.Replace('\\', Path.DirectorySeparatorChar);
        Assert.True(File.Exists(Path.Combine(ProjectPath, file)), file);
        return file;
    }

    private static JObject Read(string file) => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath, file)));
}
