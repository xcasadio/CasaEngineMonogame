using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The demo world of <c>Projects/SkinnedAnimationSample</c> (ADR-0313): it is marked, the project does not start on it, and its
/// bindings name entities of the world and the roles and parameters of their cutscenes: <c>Approach</c>, and <c>AttachPoints</c>
/// of the attach point rig (ADR-0354).
/// </summary>
public sealed class DemoWorldSampleDataTests
{
    private static readonly Guid ApproachId = Guid.Parse("7ba387d1-2e79-4f2a-849d-ab04f4df9a81");

    private static readonly Guid AttachPointsId = Guid.Parse("58ea7a95-48d2-5cb4-8f32-961f1a65db5a");

    [Fact]
    public void TheDemoWorld_IsMarked_AndTheProjectStartsOnAnotherWorld()
    {
        using (var reader = File.OpenText(Path.Combine(ProjectPath(), "DemoWorld.world")))
        {
            Assert.True(DemoWorldFlag.ReadFromFile(reader));
        }

        using (var reader = File.OpenText(Path.Combine(ProjectPath(), "DefaultWorld.world")))
        {
            Assert.False(DemoWorldFlag.ReadFromFile(reader));
        }

        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "SkinnedAnimationSample.json")));
        Assert.Equal("DefaultWorld.world", (string)project["FirstWorldLoaded"]);
    }

    [Fact]
    public void TheBindings_NameEntitiesOfTheWorld_AndTheRolesAndParametersOfTheirCutscenes()
    {
        using (var reader = File.OpenText(Path.Combine(ProjectPath(), "DemoWorld.world")))
        {
            Assert.Equal([ApproachId, AttachPointsId], CutscenePreviewWorldResolver.ReadBoundCutsceneAssetIds(reader));
        }

        var world = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "DemoWorld.world")));
        var bindings = world.Descendants().OfType<JObject>().Where(node => (string?)node["type"] == "CutsceneBindingComponent").ToList();
        Assert.Equal(2, bindings.Count);
        AssertBinding(world, bindings[0], ApproachId, "Approach.cutscene");
        AssertBinding(world, bindings[1], AttachPointsId, "AttachPoints.cutscene");
    }

    private static void AssertBinding(JObject world, JObject binding, Guid cutsceneId, string cutsceneFile)
    {
        var entityNames = world["entity_references"]!.Select(reference => (string)reference["entity"]!["name"]).ToList();
        var asset = CutsceneBindingSlots.TryRead(Path.Combine(ProjectPath(), "Cutscenes", cutsceneFile), out string error);
        Assert.NotNull(asset);
        Assert.Equal(string.Empty, error);
        Assert.Equal(cutsceneId, Guid.Parse((string)binding["cutscene_asset_id"]!));

        var roles = (JObject)binding["roles"]!;
        Assert.Equal(CutsceneBindingSlots.GetRoles(asset), roles.Properties().Select(property => property.Name));
        Assert.All(roles.Properties(), property => Assert.Contains((string)property.Value!, entityNames));
        Assert.Equal(CutsceneBindingSlots.GetParameters(asset), ((JObject)binding["parameters"]!).Properties().Select(property => property.Name));
    }

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", "SkinnedAnimationSample");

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
