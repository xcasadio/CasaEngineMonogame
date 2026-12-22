using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The per-layer world of <c>Projects/BufferedResolutionSample</c> (ADR-0333): its block asks for the mode, both layers cover
/// the frame of the camera at one texel per virtual pixel, the box stays between them while it turns, and the startup cutscene
/// turns it toward entities of the world.
/// </summary>
public sealed class LayeredWorldSampleDataTests
{
    private const float VirtualWidth = 320f;
    private const float VirtualHeight = 240f;

    [Fact]
    public void TheWorld_AsksForTheLayeredMode_WithAPerspectiveCamera()
    {
        var world = LoadWorld();

        var block = (JObject)world["virtual_resolution"]!;
        Assert.Equal("LayeredIntegerFit", (string)block["mode"]!);
        Assert.Equal(VirtualWidth, (float)block["width"]!);
        Assert.Equal(VirtualHeight, (float)block["height"]!);
        Assert.Equal("PerspectiveCameraComponent", (string)Root(world, "camera")["type"]!);
    }

    [Theory]
    [InlineData("back")]
    [InlineData("front")]
    public void ALayer_CoversTheFrame_AtOneTexelPerVirtualPixel(string name)
    {
        var world = LoadWorld();
        var camera = Root(world, "camera");
        float cameraZ = (float)camera["coordinates"]!["position"]!["z"]!;
        float fieldOfView = (float)camera["fieldOfView"]!;

        var layer = Root(world, name);
        float distance = cameraZ - (float)layer["coordinates"]!["position"]!["z"]!;
        float scale = (float)layer["coordinates"]!["scale"]!["y"]!;
        float frameHeight = 2f * MathF.Tan(fieldOfView / 2f) * distance;

        // The picture is 320 x 240 texels, its hotspot at its centre, and the layer stands on the camera axis.
        var sprite = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Images", $"layered-{name}.sprite")));
        Assert.Equal(VirtualWidth, (float)sprite["location"]!["w"]!);
        Assert.Equal(VirtualHeight, (float)sprite["location"]!["h"]!);
        Assert.Equal(VirtualHeight * scale, frameHeight, 0.01f);
        Assert.Equal(scale, (float)layer["coordinates"]!["scale"]!["x"]!);
        Assert.Equal(0f, (float)layer["coordinates"]!["position"]!["x"]!);
        Assert.Equal(0f, (float)layer["coordinates"]!["position"]!["y"]!);
    }

    [Fact]
    public void TheBox_StaysBetweenTheLayers_WhileItTurns()
    {
        var world = LoadWorld();
        float backZ = (float)Root(world, "back")["coordinates"]!["position"]!["z"]!;
        float frontZ = (float)Root(world, "front")["coordinates"]!["position"]!["z"]!;
        var box = Root(world, "box");
        float boxZ = (float)box["coordinates"]!["position"]!["z"]!;
        float halfDiagonal = (float)box["coordinates"]!["scale"]!["x"]! * MathF.Sqrt(2f) / 2f;

        Assert.True(boxZ - halfDiagonal > backZ, "The box reaches the back layer.");
        Assert.True(boxZ + halfDiagonal < frontZ, "The box reaches the front layer.");
    }

    [Fact]
    public void TheStartupCutscene_TurnsTheBox_TowardEntitiesOfTheWorld()
    {
        var world = LoadWorld();
        var names = world["entity_references"]!.Select(reference => (string)reference["entity"]!["name"]!).ToList();
        var cutscene = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "turn.cutscene")));

        Assert.Equal((string)world["startup_cutscene_asset_id"]!, (string)cutscene["id"]!);
        var actions = cutscene["root_action"]!["actions"]!.ToList();
        Assert.Equal(4, actions.Count);
        Assert.All(actions, action =>
        {
            Assert.Equal("FaceEntity", (string)action["type"]!);
            Assert.Equal("box", (string)action["entity"]!);
            Assert.Contains((string)action["toward"]!, names);
        });
    }

    [Fact]
    public void EveryAssetOfTheCatalog_IsAFileOfTheProject()
    {
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")));
        var infos = catalog["asset_infos"]!.ToList();

        Assert.All(infos, info => Assert.True(
            File.Exists(Path.Combine(ProjectPath(), ((string)info["file_name"]!).Replace('\\', Path.DirectorySeparatorChar))),
            (string)info["file_name"]));
        Assert.Equal(infos.Count, infos.Select(info => (string)info["id"]!).Distinct().Count());
    }

    private static JObject LoadWorld() => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "LayeredWorld.world")));

    private static JObject Root(JObject world, string entityName) =>
        (JObject)world["entity_references"]!.Single(reference => (string)reference["entity"]!["name"]! == entityName)["entity"]!["root_component"]!;

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", "BufferedResolutionSample");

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
}
