using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Configuration;
using CasaEngine.Engine;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>The <c>Plugins</c> list of a project file (ADR-0406): read, written, and never kept from one project to the next.</summary>
// Mutates the global project settings and engine environment: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSettingsPluginsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-project-plugins-");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousProjectFile = EditorProjectSession.CurrentProjectFilePath;
    private readonly string _previousSettings;

    public ProjectSettingsPluginsTests()
    {
        string file = Path.Combine(_root.FullName, "Previous.json");
        ProjectSettingsJsonWriter.Save(file);
        _previousSettings = File.ReadAllText(file);
        GameSettings.ProjectSettings.GameplayDllName = string.Empty;
        GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;
        GameSettings.ProjectSettings.GameInstanceClass = string.Empty;
        GameSettings.ProjectSettings.Plugins.Clear();
    }

    [Fact]
    public void TheList_RoundTrips_InOrder_WithTheOtherKeys()
    {
        // Both are disabled: the list alone is under test, no plugin has to exist.
        var settings = new ProjectSettings { GameInstanceClass = "Game.Instance" };
        settings.Plugins.Add(new ProjectPluginReference { Path = "Plugins/B/B.casaplugin", Enabled = false });
        settings.Plugins.Add(new ProjectPluginReference { Path = "Plugins/A/A.casaplugin", Enabled = false });
        string file = Path.Combine(_root.FullName, "Project.json");
        ProjectSettingsJsonWriter.Save(file, settings);

        ProjectSettingsHelper.Load(file);
        ProjectSettingsJsonWriter.Save(file);

        Assert.Equal(new[] { "Plugins/B/B.casaplugin", "Plugins/A/A.casaplugin" }, GameSettings.ProjectSettings.Plugins.Select(plugin => plugin.Path));
        Assert.All(GameSettings.ProjectSettings.Plugins, plugin => Assert.False(plugin.Enabled));
        Assert.Equal("Game.Instance", (string)JObject.Parse(File.ReadAllText(file))["GameInstanceClass"]);
    }

    [Fact]
    public void Enabled_IsWrittenOnlyWhenFalse()
    {
        var settings = new ProjectSettings();
        settings.Plugins.Add(new ProjectPluginReference { Path = "A.casaplugin" });
        settings.Plugins.Add(new ProjectPluginReference { Path = "B.casaplugin", Enabled = false });
        string file = Path.Combine(_root.FullName, "Project.json");

        ProjectSettingsJsonWriter.Save(file, settings);

        Assert.True(JToken.DeepEquals(
            JArray.Parse("""[{"Path":"A.casaplugin"},{"Path":"B.casaplugin","Enabled":false}]"""),
            JObject.Parse(File.ReadAllText(file))["Plugins"]));
    }

    [Fact]
    public void AProjectWithoutPlugins_IsWrittenWithTheSameText_AndEmptiesTheListOfThePreviousProject()
    {
        string file = Path.Combine(_root.FullName, "Project.json");
        ProjectSettingsJsonWriter.Save(file);
        string before = File.ReadAllText(file);
        Assert.DoesNotContain("Plugins", before);
        GameSettings.ProjectSettings.Plugins.Add(new ProjectPluginReference { Path = "Stale.casaplugin" });

        ProjectSettingsHelper.Load(file);
        ProjectSettingsJsonWriter.Save(file);

        Assert.Empty(GameSettings.ProjectSettings.Plugins);
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void ANewProject_StartsWithoutPlugins()
    {
        GameSettings.ProjectSettings.Plugins.Add(new ProjectPluginReference { Path = "Stale.casaplugin", Enabled = false });

        EditorProjectAuthoringService.CreateProject("NewProject", _root.FullName, buildGameplayProject: false);

        Assert.Empty(GameSettings.ProjectSettings.Plugins);
        Assert.DoesNotContain("Stale", File.ReadAllText(Path.Combine(_root.FullName, "NewProject.json")));
    }

    [Theory]
    [InlineData("""{}""", "'Plugins'")]
    [InlineData("""["A.casaplugin"]""", "Plugins[0].Path")]
    [InlineData("""[{"Path":"A.casaplugin","Enabled":false},{"Path":""}]""", "Plugins[1].Path")]
    [InlineData("""[{"Path":"A.casaplugin","Enabled":"no"}]""", "Plugins[0].Enabled")]
    public void AMalformedList_IsAnErrorThatNamesTheEntry(string plugins, string field)
    {
        string file = Path.Combine(_root.FullName, "Project.json");
        ProjectSettingsJsonWriter.Save(file);
        var document = JObject.Parse(File.ReadAllText(file));
        document["Plugins"] = JToken.Parse(plugins);
        File.WriteAllText(file, document.ToString());

        Assert.Contains(field, Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(file)).Message);
    }

    public void Dispose()
    {
        EditorProjectAuthoringService.ClearProject();
        string file = Path.Combine(_root.FullName, "Previous.json");
        File.WriteAllText(file, _previousSettings);
        var document = JObject.Parse(_previousSettings);
        document["GameplayDllName"] = string.Empty;
        File.WriteAllText(file, document.ToString());
        ProjectSettingsHelper.Load(file);
        GameSettings.ProjectSettings.GameplayDllName = (string)JObject.Parse(_previousSettings)["GameplayDllName"];
        EditorProjectSession.CurrentProjectFilePath = _previousProjectFile;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }
}
