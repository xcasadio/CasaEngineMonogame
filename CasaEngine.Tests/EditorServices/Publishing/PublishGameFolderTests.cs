using System.Security.Cryptography;
using CasaEngine.EditorServices.Publishing;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed class PublishGameFolderTests : IDisposable
{
    private readonly string _output = Directory.CreateTempSubdirectory("casaengine-publish-out-").FullName;

    public void Dispose() => Directory.Delete(_output, recursive: true);

    [Fact]
    public void TheFilesOfThePlanAreCopiedToTheSamePaths()
    {
        using var project = new PublishProject();
        project.Asset("Levels/a.world");
        project.Write("Screens/menu.xaml", "<Window/>");
        project.Write("Scripts/a.cs");

        var game = Publish(project, "Game");

        Assert.Equal("<Window/>", File.ReadAllText(Path.Combine(game, "Screens", "menu.xaml")));
        Assert.True(File.Exists(Path.Combine(game, "Levels", "a.world")));
        Assert.False(File.Exists(Path.Combine(game, "Scripts", "a.cs")));
        Assert.False(File.Exists(Path.Combine(game, "Sample.json")));
        Assert.True(File.Exists(Path.Combine(game, "project.json")));
    }

    [Fact]
    public void TheProjectFileLosesWhatBelongsToTheEditorAndTheMachine()
    {
        using var project = new PublishProject();
        project.Write("Sample.json", """
            {
              "ProjectName": "Sample",
              "WindowTitle": "Title",
              "GameplayDllName": "..\\..\\bin\\Sample.Scripts.dll",
              "GameplayCsprojName": "..\\Sample.Scripts\\Sample.Scripts.csproj",
              "ExternalToolsDirectory": "ExternalTools",
              "ProjectFileOpened": "D:\\dev\\Sample.json",
              "Plugins": [ { "Path": "Plugins/A/A.casaplugin" } ],
              "AKeyNobodyKnows": 1
            }
            """);

        var document = JObject.Parse(File.ReadAllText(Path.Combine(Publish(project, "Game"), "project.json")));

        Assert.Equal(
            new[] { "ProjectName", "WindowTitle", "GameplayDllName", "Plugins", "AKeyNobodyKnows" },
            document.Properties().Select(property => property.Name));
        Assert.Equal("Sample.Scripts.dll", (string?)document["GameplayDllName"]);
        Assert.Equal("Plugins/A/A.casaplugin", (string?)document["Plugins"]![0]!["Path"]);
    }

    [Fact]
    public void TheCatalogueKeepsIdsAndNamesSortedById()
    {
        using var project = new PublishProject();
        project.Write("b.world");
        project.Write("a.world");
        project.Write("notes.md");
        project.Write("AssetInfos.json", """
            { "asset_infos": [
              { "id": "00000000-0000-0000-0000-00000000000b", "name": "Second", "file_name": "b.world", "asset_type": "world" },
              { "id": "00000000-0000-0000-0000-00000000000c", "name": "Notes", "file_name": "notes.md" },
              { "id": "00000000-0000-0000-0000-00000000000a", "name": "First", "file_name": "a.world" }
            ] }
            """);

        var catalogue = JObject.Parse(File.ReadAllText(Path.Combine(Publish(project, "Game"), "AssetInfos.json")));
        var entries = catalogue["asset_infos"]!.ToList();

        Assert.Equal(new[] { "First", "Second" }, entries.Select(entry => (string?)entry["name"]));
        Assert.Equal("00000000-0000-0000-0000-00000000000b", (string?)entries[1]["id"]);
        Assert.Equal("world", (string?)entries[1]["asset_type"]);
    }

    [Fact]
    public void TwoWritingsGiveTheSameBytesAndLeaveTheProjectAlone()
    {
        using var project = new PublishProject();
        project.Asset("Levels/a.world");
        project.Write("Screens/menu.xaml");
        var before = Hashes(project.Root);

        var first = Hashes(Publish(project, "first"));
        var second = Hashes(Publish(project, "second"));

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
        Assert.Equal(before, Hashes(project.Root));
    }

    [Fact]
    public void ACataloguedEffectIsPublishedCompiledUnderTheSameIdAndName()
    {
        using var project = new PublishProject();
        project.Asset("Effects/Ripple.fx");
        project.Write("Effects/Ripple.fxh");
        var compiled = new List<string>();

        var game = Publish(project, "Game", source =>
        {
            compiled.Add(source);
            return new CompiledEffect([1, 2, 3], string.Empty);
        });

        Assert.Equal(new[] { Path.Combine(project.Root, "Effects", "Ripple.fx") }, compiled);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(game, "Effects", "Ripple.mgfxc")));
        Assert.Equal(new[] { "Ripple.mgfxc" }, Directory.GetFiles(Path.Combine(game, "Effects")).Select(Path.GetFileName));
        var entry = JObject.Parse(File.ReadAllText(Path.Combine(game, "AssetInfos.json")))["asset_infos"]![0]!;
        Assert.Equal("Effects\\Ripple.mgfxc", (string?)entry["file_name"]);
        Assert.Equal("00000000-0000-0000-0000-000000000001", (string?)entry["id"]);
    }

    [Fact]
    public void AnEffectThatDoesNotCompileStopsThePublicationWithTheMessage()
    {
        using var project = new PublishProject();
        project.Asset("Effects/Ripple.fx");

        var error = Assert.Throws<PublishException>(
            () => Publish(project, "Game", _ => new CompiledEffect(null, "Ripple.fx(3): syntax error")));

        Assert.Contains("Effects/Ripple.fx", error.Message);
        Assert.Contains("syntax error", error.Message);
    }

    [Fact]
    public void ACompiledFileAlreadyThereIsNotOverwritten()
    {
        using var project = new PublishProject();
        project.Asset("Effects/Ripple.fx");
        project.Write("Effects/Ripple.mgfxc");

        var error = Assert.Throws<PublishException>(
            () => Publish(project, "Game", _ => new CompiledEffect([1], string.Empty)));

        Assert.Contains("Effects/Ripple.mgfxc", error.Message);
    }

    private string Publish(PublishProject project, string folder, Func<string, CompiledEffect>? compileEffect = null)
    {
        var game = Path.Combine(_output, folder);
        PublishGameFolder.Write(PublishPlan.Create(project.ProjectFile), game, compileEffect);
        return game;
    }

    private static string[] Hashes(string folder)
    {
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(file => $"{Path.GetRelativePath(folder, file)} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))}")
                .Order(StringComparer.Ordinal)
                .ToArray()
            : [];
    }
}
