using CasaEngine.EditorServices.Configuration;
using CasaEngine.Engine;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary><see cref="ProjectSettings.GameInstanceClass"/> is optional: a project file without it has no game instance,
/// and it is written only when set.</summary>
// Mutates the global project settings and engine environment: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSettingsGameInstanceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-settings-" + Guid.NewGuid().ToString("N"));
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousClass = GameSettings.ProjectSettings.GameInstanceClass;
    private readonly string _previousDll = GameSettings.ProjectSettings.GameplayDllName;

    public ProjectSettingsGameInstanceTests()
    {
        Directory.CreateDirectory(_directory);
        GameSettings.ProjectSettings.GameplayDllName = string.Empty;
    }

    public void Dispose()
    {
        GameSettings.ProjectSettings.GameInstanceClass = _previousClass;
        GameSettings.ProjectSettings.GameplayDllName = _previousDll;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void ANewProject_HasNoGameInstance()
    {
        Assert.Equal(string.Empty, new ProjectSettings().GameInstanceClass);
    }

    [Fact]
    public void TheClass_IsSavedAndLoadedBack()
    {
        string fileName = SaveProject("project.json", "MyGame.MyGameInstance");
        Assert.Equal("MyGame.MyGameInstance", (string?)JObject.Parse(File.ReadAllText(fileName))["GameInstanceClass"]);

        GameSettings.ProjectSettings.GameInstanceClass = "stale";
        ProjectSettingsHelper.Load(fileName);

        Assert.Equal("MyGame.MyGameInstance", GameSettings.ProjectSettings.GameInstanceClass);
    }

    [Fact]
    public void WithoutAClass_TheKeyIsNotWritten()
    {
        string fileName = SaveProject("project.json", string.Empty);

        Assert.False(JObject.Parse(File.ReadAllText(fileName)).ContainsKey("GameInstanceClass"));
    }

    [Fact]
    public void AProjectWithoutTheKey_DoesNotKeepTheClassOfThePreviousProject()
    {
        string first = SaveProject("first.json", "MyGame.MyGameInstance");
        string second = SaveProject("second.json", string.Empty);

        ProjectSettingsHelper.Load(first);
        ProjectSettingsHelper.Load(second);

        Assert.Equal(string.Empty, GameSettings.ProjectSettings.GameInstanceClass);
    }

    private string SaveProject(string name, string gameInstanceClass)
    {
        string fileName = Path.Combine(_directory, name);
        GameSettings.ProjectSettings.GameInstanceClass = gameInstanceClass;
        ProjectSettingsJsonWriter.Save(fileName);
        return fileName;
    }
}
