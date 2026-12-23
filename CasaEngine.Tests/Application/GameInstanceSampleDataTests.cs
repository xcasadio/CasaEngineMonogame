using CasaEngine.Framework.Application;
using CasaEngine.GameInstanceSample;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>Guards the files of Projects/GameInstanceSample and the reading of its launch argument.</summary>
public class GameInstanceSampleDataTests
{
    [Fact]
    public void TheProject_NamesTheGameInstanceOfItsAssembly_AndAFirstWorldOfTheCatalogue()
    {
        var project = Read("GameInstanceSample.json");
        var type = typeof(SampleGameInstance);

        Assert.Equal(type.FullName, (string?)project["GameInstanceClass"]);
        Assert.Equal(type.Assembly.GetName().Name + ".dll", (string?)project["GameplayDllName"]);
        Assert.True(typeof(GameInstance).IsAssignableFrom(type));
        Assert.Equal(SampleGameInstance.RedWorld + ".world", (string?)project["FirstWorldLoaded"]);
    }

    [Fact]
    public void EveryCataloguedFile_Exists_WithAUniqueIdAndName()
    {
        var catalogue = Catalogue();

        Assert.All(catalogue, info => Assert.True(File.Exists(PathOf((string)info["file_name"]!)), (string?)info["file_name"]));
        Assert.Equal(catalogue.Count, catalogue.Select(info => (string?)info["id"]).Distinct().Count());
        Assert.Equal(catalogue.Count, catalogue.Select(info => (string?)info["name"]).Distinct().Count());
    }

    [Theory]
    [InlineData(SampleGameInstance.RedWorld)]
    [InlineData(SampleGameInstance.BlueWorld)]
    public void EachWorld_HasItsCameraItsPlayer_AndAssetsOfTheCatalogue(string name)
    {
        var ids = Catalogue().Select(info => (string?)info["id"]).ToHashSet();
        var world = Read(name + ".world");
        var entities = world["entity_references"]!.Select(reference => reference["entity"]!).ToList();

        Assert.Equal(name, (string?)world["name"]);
        Assert.Contains((string?)world["id"], ids);
        Assert.Single(entities, entity => (string?)entity["root_component"]!["type"] == "PerspectiveCameraComponent");
        Assert.Single(entities, entity => (string?)entity["name"] == SampleGameInstance.PlayerName);
        Assert.Equal(entities.Count, entities.Select(entity => (string?)entity["id"]).Distinct().Count());
        foreach (var model in entities.Select(entity => entity["root_component"]!).Where(root => root["static_model_asset_id"] != null))
        {
            Assert.Contains((string?)model["static_model_asset_id"], ids);
            Assert.All(model["material_slot_overrides"]!, slot => Assert.Contains((string?)slot["material_asset_id"], ids));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("BlueWorld", "--world", "BlueWorld")]
    [InlineData("RedWorld", "--other", "--world", "RedWorld")]
    [InlineData(null, "--world", "Nowhere")]
    [InlineData(null, "--world")]
    public void TheWorldArgument_TakesAWorldOfTheSample(string? expected, params string[] arguments)
        => Assert.Equal(expected, SampleGameInstance.FindWorldArgument(arguments));

    private static List<JToken> Catalogue() => Read("AssetInfos.json")["asset_infos"]!.ToList();

    private static JObject Read(string file) => JObject.Parse(File.ReadAllText(PathOf(file)));

    private static string PathOf(string file)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "CasaEngine.MonoGame.sln")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        return Path.Combine(folder.FullName, "Projects", "GameInstanceSample", file.Replace('\\', Path.DirectorySeparatorChar));
    }
}
