using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed class PublishPlanTests
{
    [Theory]
    [InlineData(".cache/effects/a.bin", ".cache/")]
    [InlineData(".casaeditor/layout.json", ".casaeditor/")]
    [InlineData("Scripts/bin/Debug/a.dll", "Scripts/bin/")]
    [InlineData("Scripts/obj/a.json", "Scripts/obj/")]
    [InlineData("Effects/a.fx", "Effects/a.fx")]
    [InlineData("Effects/a.fxh", "Effects/a.fxh")]
    [InlineData("Scripts/a.cs", "Scripts/a.cs")]
    [InlineData("Scripts/a.csproj", "Scripts/a.csproj")]
    [InlineData("Scripts/a.props", "Scripts/a.props")]
    [InlineData("Scripts/a.targets", "Scripts/a.targets")]
    [InlineData("Scripts/a.sln", "Scripts/a.sln")]
    [InlineData("Maps/a.tmj", "Maps/a.tmj")]
    [InlineData("Maps/a.tsx", "Maps/a.tsx")]
    [InlineData("Dialogues/a.yarn", "Dialogues/a.yarn")]
    [InlineData("ImportSources.json", "ImportSources.json")]
    [InlineData("viewport.editor.json", "viewport.editor.json")]
    [InlineData("Game.pdb", "Game.pdb")]
    [InlineData("README.md", "README.md")]
    [InlineData("Tools/a.ps1", "Tools/a.ps1")]
    [InlineData("Tools/a.sh", "Tools/a.sh")]
    [InlineData("Tools/a.py", "Tools/a.py")]
    [InlineData("a.world.0123456789abcdef0123456789abcdef.tmp", "a.world.0123456789abcdef0123456789abcdef.tmp")]
    public void AFixedExclusionIsNeverPublished(string file, string excluded)
    {
        using var project = new PublishProject();
        project.Write(file);
        project.Write("kept/a.world");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "kept/a.world" }, plan.Files);
        Assert.Contains(excluded, plan.Excluded);
    }

    [Fact]
    public void AMaterialDefinitionIsShipped_AndAMaterialGraphLeavesTheFolderAndTheCatalogue()
    {
        using var project = new PublishProject();
        project.Asset("Materials/shield.matdef");
        project.Asset("Materials/shield.materialgraph");
        project.Write("Materials/loose.matdef");
        project.Write("Materials/loose.materialgraph");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "Materials/loose.matdef", "Materials/shield.matdef" }, plan.Files);
        Assert.Equal(new[] { "Materials/shield.materialgraph" }, plan.RemovedAssets);
        Assert.Contains("Materials/loose.materialgraph", plan.Excluded);
        Assert.Empty(plan.Unknown);
    }

    [Fact]
    public void TheAuthorsOwnTemporaryFileIsNotTakenForALeftover()
    {
        using var project = new PublishProject();
        project.Write("notes.tmp");

        // It is left out for its type, and said, unlike what an interrupted save leaves.
        Assert.Equal(["notes.tmp"], PublishPlan.Create(project.ProjectFile).Unknown);
    }

    [Fact]
    public void ThePublicationSettingsAndTheIconAreNotContent()
    {
        using var project = new PublishProject();
        project.Write("Publish/game.ico");
        project.Write("publish.json", """{ "Icon": "Publish/game.ico" }""");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Empty(plan.Files);
        Assert.Contains("publish.json", plan.Excluded);
        Assert.Contains("Publish/game.ico", plan.Excluded);
    }

    [Fact]
    public void APatternExcludesFilesWhateverItsCase()
    {
        using var project = new PublishProject();
        project.Write("Skins/a/b.png");
        project.Write("Models/sources/m.blend");
        project.Write("Models/m.glb");
        project.Write("publish.json", """{ "Exclude": ["skins/**", "Models/Sources/*"] }""");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "Models/m.glb" }, plan.Files);
    }

    [Fact]
    public void APluginLeavesItsSourcesAndItsEditorModuleBehind()
    {
        using var project = new PublishProject();
        project.Write("Plugins/Spinner/Spinner.casaplugin", "{ }");
        project.Write("Plugins/Spinner/Source/Spinner/Spinner.xml");
        project.Write("Plugins/Spinner/Binaries/Editor/Spinner.Editor.dll");
        project.Write("Plugins/Spinner/Binaries/Runtime/Spinner.dll");
        project.Write("Source/level.world");

        var plan = PublishPlan.Create(project.ProjectFile);

        // The runtime module is not taken here: its build or its copy publishes it.
        Assert.Equal(new[] { "Plugins/Spinner/Spinner.casaplugin", "Source/level.world" }, plan.Files);
        Assert.Contains("Plugins/Spinner/Source/", plan.Excluded);
        Assert.Contains("Plugins/Spinner/Binaries/Editor/", plan.Excluded);
    }

    [Fact]
    public void AnExcludedAssetLeavesTheCatalogue()
    {
        using var project = new PublishProject();
        project.Asset("Levels/a.world");
        project.Asset("Skins/draft.png");
        project.Asset("Notes/design.md");
        project.Write("publish.json", """{ "Exclude": ["Skins/**"] }""");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "Levels/a.world" }, plan.Files);
        Assert.Equal(new[] { "Notes/design.md", "Skins/draft.png" }, plan.RemovedAssets);
    }

    [Fact]
    public void ACataloguedEffectIsCompiledNotRemoved()
    {
        using var project = new PublishProject();
        project.Asset("Effects/Ripple.fx");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "Effects/Ripple.fx" }, plan.Effects);
        Assert.Empty(plan.RemovedAssets);
        Assert.Empty(plan.Files);
    }

    [Fact]
    public void UnlistedAndMissingFilesAreReported()
    {
        using var project = new PublishProject();
        project.Asset("a.world");
        project.Asset("gone.texture", write: false);
        project.Write("Screens/menu.xaml");

        var plan = PublishPlan.Create(project.ProjectFile);

        Assert.Equal(new[] { "Screens/menu.xaml" }, plan.Unlisted);
        Assert.Equal(new[] { "gone.texture" }, plan.Missing);
    }

    [Fact]
    public void WithoutSettingsTheNameIsTheProjectName()
    {
        using var project = new PublishProject("My Sample");

        var settings = PublishPlan.Create(project.ProjectFile).Settings;

        Assert.Equal("My Sample", settings.Name);
        Assert.Null(settings.IconPath);
    }

    [Fact]
    public void TheSettingsGiveTheNameAndTheIcon()
    {
        using var project = new PublishProject();
        var icon = project.Write("Publish/game.ico");
        project.Write("publish.json", """{ "Name": "Mon Jeu", "Icon": "Publish/game.ico" }""");

        var settings = PublishPlan.Create(project.ProjectFile).Settings;

        Assert.Equal("Mon Jeu", settings.Name);
        Assert.Equal(Path.GetFullPath(icon), settings.IconPath);
    }

    [Theory]
    [InlineData("""{ "Nmae": "x" }""", "Nmae")]
    [InlineData("""{ "Icon": "absent.ico" }""", "absent.ico")]
    [InlineData("""{ "Name": "a:b" }""", "a:b")]
    [InlineData("""{ "Name": "CON" }""", "CON")]
    [InlineData("""{ "Exclude": "Skins" }""", "Exclude")]
    [InlineData("""{ broken""", "publish.json")]
    public void WrongSettingsStopThePublication(string content, string namedInTheMessage)
    {
        using var project = new PublishProject();
        project.Write("publish.json", content);

        var error = Assert.Throws<PublishException>(() => PublishPlan.Create(project.ProjectFile));

        Assert.Contains(namedInTheMessage, error.Message);
    }
}
