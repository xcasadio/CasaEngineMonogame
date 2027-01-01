using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>A publication takes what the engine reads, what the catalogue names and what <c>publish.json</c> names.</summary>
public sealed class PublishContentTests : IDisposable
{
    private readonly PublishProject _project = new();

    public void Dispose() => _project.Dispose();

    [Theory]
    [InlineData("src.zip")]
    [InlineData("Art/hero.psd")]
    [InlineData("Art/hero.blend")]
    [InlineData("notes.txt")]
    [InlineData("crash.log")]
    [InlineData("a.bak")]
    [InlineData("Old.dll")]
    [InlineData(".gitignore")]
    [InlineData("Data/levels.json")]
    public void AFileNobodyNamedAndTheEngineCannotReadIsLeftOutAndSaid(string file)
    {
        _project.Write(file);

        var plan = PublishPlan.Create(_project.ProjectFile);

        Assert.DoesNotContain(file, plan.Files);
        Assert.Contains(file, plan.Unknown);
        Assert.Contains(file, plan.Excluded);
    }

    [Theory]
    [InlineData("Screens/title.xaml")]
    [InlineData("Textures/hero.png")]
    [InlineData("Models/card.gltf")]
    [InlineData("Models/card.bin")]
    [InlineData("Fonts/pixel.ttf")]
    [InlineData("Cursors/Default.cur")]
    public void AFileOfATypeTheEngineReadsIsPublished(string file)
    {
        _project.Write(file);

        Assert.Contains(file, PublishPlan.Create(_project.ProjectFile).Files);
    }

    // A wide pattern finds other files, and what lies in a folder nothing is taken from would go unsaid.
    [Theory]
    [InlineData("data/bin/levels.json", "data/bin/")]
    [InlineData("data/.cache/levels.json", "data/.cache/")]
    public void AWideIncludeSaysWhichFolderItCannotTakeFrom(string file, string folder)
    {
        _project.Write("data/items.json");
        _project.Write(file);
        _project.Write("publish.json", """{ "Include": [ "data/**" ] }""");

        var warning = Assert.Single(PublishPlan.Create(_project.ProjectFile).IncludeWarnings);

        Assert.Contains(folder, warning, StringComparison.Ordinal);
    }

    // The build output of a C# project and the folders of the tools are not what an author means to ship.
    [Fact]
    public void TheBuildOutputOfAProjectAndTheStateOfTheToolsAreNotReported()
    {
        _project.Write("data/items.json");
        _project.Write("Scripts/Scripts.csproj");
        _project.Write("Scripts/obj/project.assets.json");
        _project.Write("Scripts/bin/Debug/Scripts.deps.json");
        _project.Write(".casaeditor/viewport.json");
        _project.Write(".vs/settings.json");
        _project.Write("publish.json", """{ "Include": [ "**/*.json" ] }""");

        var warnings = PublishPlan.Create(_project.ProjectFile).IncludeWarnings;

        // publish.json itself is named by the pattern, and said: only the folders are looked at here.
        Assert.DoesNotContain(warnings, warning =>
            new[] { "obj/", "bin/", ".casaeditor/", ".vs/" }.Any(folder => warning.Contains(folder, StringComparison.Ordinal)));
    }

    [Fact]
    public void AFileExcludedByTheAuthorIsNotReportedInAFolderNothingIsTakenFrom()
    {
        _project.Write("data/items.json");
        _project.Write("data/bin/draft.json");
        _project.Write("publish.json", """{ "Include": [ "data/**" ], "Exclude": [ "**/draft.json" ] }""");

        Assert.Empty(PublishPlan.Create(_project.ProjectFile).IncludeWarnings);
    }

    [Fact]
    public void ACataloguedFileAndAFileNamedInIncludeArePublishedWhateverTheirType()
    {
        _project.Asset("Data/items.json");
        _project.Write("Data/levels.json");
        _project.Write("Data/notes.txt");
        _project.Write("publish.json", """{ "Include": [ "Data/*.json" ] }""");

        var plan = PublishPlan.Create(_project.ProjectFile);

        Assert.Equal(["Data/items.json", "Data/levels.json"], plan.Files);
        Assert.Equal(["Data/notes.txt"], plan.Unknown);
    }

    // A linked folder is not followed: a game missing the assets behind it would start and then fail.
    [Fact]
    public void ACataloguedAssetBehindALinkStopsThePublicationNamingBoth()
    {
        var shared = Directory.CreateTempSubdirectory("casaengine-shared-").FullName;
        File.WriteAllText(Path.Combine(shared, "hero.texture"), "x");
        _project.Link("Art/Shared", shared);
        _project.Asset("Art/Shared/hero.texture", write: false);

        var error = Assert.Throws<PublishException>(() => PublishPlan.Create(_project.ProjectFile));

        Assert.Contains("Art/Shared/hero.texture", error.Message);
        Assert.Contains("link", error.Message);
    }

    [Fact]
    public void ALinkTheCatalogueDoesNotGoThroughIsLeftOutAndSaid()
    {
        _project.Link("Reference", Directory.CreateTempSubdirectory("casaengine-shared-").FullName);

        var plan = PublishPlan.Create(_project.ProjectFile);

        Assert.Equal(["Reference/"], plan.Links);
        Assert.Contains("Reference/", plan.Excluded);
    }

    // An Include that is not followed is said: a typing mistake, or a file a publication never takes.
    [Fact]
    public void AnIncludeThatIsNotFollowedIsSaid()
    {
        _project.Write("Data/notes.md");
        _project.Write("Data/draft.json");
        _project.Write("Data/kept.json");
        _project.Write("publish.json", """{ "Include": [ "Data/*.json", "Data/notes.md", "Datas/*.csv" ], "Exclude": [ "**/draft.json" ] }""");

        var warnings = PublishPlan.Create(_project.ProjectFile).IncludeWarnings;

        Assert.Equal(3, warnings.Count);
        Assert.Contains(warnings, warning => warning.Contains("Data/notes.md", StringComparison.Ordinal));
        Assert.Contains(warnings, warning => warning.Contains("Data/draft.json", StringComparison.Ordinal));
        Assert.Contains(warnings, warning => warning.Contains("Datas/*.csv", StringComparison.Ordinal));
    }

    [Fact]
    public void AnIncludeThatIsFollowedSaysNothing()
    {
        _project.Write("Data/kept.json");
        _project.Write("publish.json", """{ "Include": [ "Data/*.json" ] }""");

        Assert.Empty(PublishPlan.Create(_project.ProjectFile).IncludeWarnings);
    }

    [Fact]
    public void ExcludeWinsOverInclude()
    {
        _project.Write("Data/levels.json");
        _project.Write("publish.json", """{ "Include": [ "Data/**" ], "Exclude": [ "**/levels.json" ] }""");

        Assert.Empty(PublishPlan.Create(_project.ProjectFile).Files);
    }

    [Theory]
    [InlineData(".env")]
    [InlineData(".env.local")]
    [InlineData("prod.env")]
    [InlineData("steam.key")]
    [InlineData("cert.pfx")]
    [InlineData("server.pem")]
    [InlineData("Game.csproj.user")]
    [InlineData("Gameplay/Properties/launchSettings.json")]
    [InlineData("NuGet.config")]
    [InlineData("id_rsa")]
    [InlineData("secrets.json")]
    [InlineData("appsettings.Development.json")]
    public void ASecretIsNeverPublishedEvenCataloguedOrIncluded(string file)
    {
        _project.Asset(file);
        _project.Write("publish.json", """{ "Include": [ "**" ] }""");

        var plan = PublishPlan.Create(_project.ProjectFile);

        Assert.DoesNotContain(file, plan.Files);
        Assert.Equal([file], plan.Secrets);
        Assert.Contains(file, plan.RemovedAssets);
    }

    [Fact]
    public void TheSummaryOfAPublicationSaysTheSecretsFirstThenWhatWasNotPublished()
    {
        var warnings = Enumerable.Range(1, 12).Select(index => $"warning {index}").ToList();
        var report = new GamePublishReport("C:/out", PublishPlan.Create(_project.ProjectFile), warnings);

        var summary = report.Summary();

        Assert.StartsWith("The game is published in\nC:/out", summary);
        Assert.Contains("12 warnings", summary);
        Assert.Contains("warning 1\n", summary);
        Assert.Contains("4 more", summary);
        Assert.DoesNotContain("warning 9", summary);
    }
}
