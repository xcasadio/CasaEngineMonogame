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
