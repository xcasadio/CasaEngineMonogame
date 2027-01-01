using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>One failure for each check made before a publication is handed over (ADR-0602).</summary>
public sealed partial class GamePublisherTests
{
    [Fact]
    public void ADebugToolInTheEngineFailsThePublication()
    {
        var engine = Engine;
        File.WriteAllText(Path.Combine(engine, "Tools", "debug-tool-types.txt"), nameof(GamePublisherTests));

        var error = AssertFails(Publisher(), engine);

        Assert.Contains(nameof(GamePublisherTests), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARemoteAccessLibraryFailsThePublication()
    {
        var error = AssertFails(Publisher(output => File.WriteAllText(Path.Combine(output, "CasaEngine.Remote.dll"), "x")), Engine);

        Assert.Contains("CasaEngine.Remote.dll", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingCatalogueFileIsNamedWithItsAsset()
    {
        _project.Asset("Levels/lost.world", write: false);

        var error = AssertFails(Publisher(), Engine);

        Assert.Contains("lost.world", error.Message, StringComparison.Ordinal);
        Assert.Contains("00000000-0000-0000-0000-000000000001", error.Message, StringComparison.Ordinal);
    }

    // Known from the start: nothing is published first.
    [Fact]
    public void AMissingCatalogueFileStopsThePublicationBeforeAnythingIsBuilt()
    {
        _project.Asset("Levels/lost.world", write: false);
        var publisher = new GamePublisher(publishLauncher: _ => Assert.Fail("The launcher was published."));

        var error = AssertFails(publisher, Engine);

        Assert.Contains("lost.world", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Screens/menu.uiscreen", "{ not json", "menu.uiscreen")]
    [InlineData("AssetInfos.json", "{ \"asset_infos\": [ 1 ] }", "AssetInfos.json")]
    [InlineData("AssetInfos.json", "{ \"asset_infos\": [ { \"file_name\": {} } ] }", "AssetInfos.json")]
    [InlineData("Sample.json", "{ \"ProjectName\": \"Sample\", \"Plugins\": [ 1 ] }", "Sample.json")]
    [InlineData("Sample.json", "{ \"ProjectName\": \"Sample\", \"Plugins\": [ { \"Path\": {} } ] }", "Sample.json")]
    public void ABrokenFileStopsThePublicationAndIsNamed(string file, string content, string named)
    {
        _project.Write(file, content);

        var error = AssertFails(Publisher(), Engine);

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APluginManifestThatCannotBeReadIsNamed()
    {
        _project.Write("Sample.json", """{ "ProjectName": "Sample", "Plugins": [ { "Path": "Plugins/A/A.casaplugin" } ] }""");
        _project.Write("Plugins/A/A.casaplugin", "{ not json");

        var error = AssertFails(Publisher(), Engine);

        Assert.Contains("A.casaplugin", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnExecutableThatDoesNotStartIsNamed()
    {
        var error = Assert.Throws<PublishException>(() => new GamePublisher(publishLauncher: FakeLauncher(null))
            .Publish(new GamePublishRequest(_project.ProjectFile, Path.Combine(_folder, "out"), Engine, RunSeconds: 1)));

        Assert.Contains("Sample.exe", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AScreenBoundToAnAbsolutePathFailsThePublication()
    {
        _project.Write("Screens/menu.uiscreen", """{ "source_xaml_file": "C:\\Work\\menu.xaml" }""");

        var error = AssertFails(Publisher(), Engine);

        Assert.Contains("menu.uiscreen", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AProjectThatChangesDuringThePublicationFailsIt()
    {
        var error = AssertFails(Publisher(_ => _project.Write("written-by-the-build.txt")), Engine);

        Assert.Contains("written-by-the-build.txt", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGameThatStopsWithAnErrorFailsThePublication()
    {
        var publisher = Publisher(startGame: (_, _, _, _) => 3);

        var error = AssertFails(publisher, Engine, runSeconds: 1);

        Assert.Contains("3", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnErrorInTheLogOfTheGameIsShown()
    {
        var publisher = Publisher(startGame: (_, _, log, _) =>
        {
            File.WriteAllText(log, "12:00:00 [Info] start\n12:00:01 [Error] the world is gone\n");
            return null;
        });

        var error = AssertFails(publisher, Engine, runSeconds: 1);

        Assert.Contains("the world is gone", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGameStillRunningWithACleanLogPasses()
    {
        var started = string.Empty;
        var publisher = Publisher(startGame: (executable, _, log, _) =>
        {
            started = Path.GetFileName(executable);
            File.WriteAllText(log, "12:00:00 [Info] start\n");
            return null;
        });

        publisher.Publish(new GamePublishRequest(_project.ProjectFile, Path.Combine(_folder, "out"), Engine, RunSeconds: 1));

        Assert.Equal("Sample.exe", started);
    }

    private PublishException AssertFails(GamePublisher publisher, string engine, int runSeconds = 0)
    {
        var output = Path.Combine(_folder, "out");
        var error = Assert.Throws<PublishException>(
            () => publisher.Publish(new GamePublishRequest(_project.ProjectFile, output, engine, runSeconds)));
        Assert.False(Directory.Exists(output));
        return error;
    }
}
