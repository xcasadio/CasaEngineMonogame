using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>
/// In the editor, a module missing because nothing of the project was ever built is reported as information; any other missing
/// module stays an error.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginNotBuiltTests : IDisposable
{
    private readonly PluginTestProject _project = new();
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };

    public PluginNotBuiltTests()
    {
        EngineEnvironment.ProjectPath = _project.Path;
        AddPluginWithSources("Shared");
        AddPluginWithSources("User", "Shared");
        _project.Settings.GameplayDllName = "Game.dll";
        _project.Settings.GameplayCsprojName = "Gameplay/Game.csproj";
        GameSettings.ProjectSettings.GameplayCsprojName = _project.Settings.GameplayCsprojName;
        Directory.CreateDirectory(Path.Combine(_project.Path, "Gameplay"));
        File.WriteAllText(Path.Combine(_project.Path, "Gameplay", "Game.csproj"), "<Project />");
    }

    public void Dispose()
    {
        _manager.Unload();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        GameSettings.ProjectSettings.GameplayCsprojName = _previousCsproj;
        _project.Dispose();
    }

    private void AddPluginWithSources(string id, params string[] dependencies)
    {
        _project.AddManifest(id, new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = id,
            ["Dependencies"] = new JArray(dependencies),
            ["Runtime"] = new JObject
            {
                ["Assembly"] = $"Binaries/Runtime/{id}.Runtime.dll",
                ["Csproj"] = $"Source/{id}.Runtime.csproj",
            },
        });
        string folder = Path.Combine(_project.Path, "Plugins", id, "Source");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{id}.Runtime.csproj"), "<Project />");
    }

    private List<string> ErrorsOfLoad()
    {
        var errors = new List<string>();
        using (Logs.CaptureErrors(errors))
        {
            _manager.Load(_project.Settings, _project.Path);
        }

        return errors;
    }

    [Fact]
    public void AProjectNeverBuilt_LogsNoError_ButStillLacksItsPlugins()
    {
        _ = new EditorPluginModuleLoader(_manager);

        Assert.Empty(ErrorsOfLoad());
        // Play is refused, or builds first, as long as they are not there.
        Assert.Equal(new[] { "Shared", "User" }, _manager.Failures.Select(failure => failure.PluginId).Order());
    }

    [Theory]
    [InlineData("script-build")]
    [InlineData("plugin-build")]
    public void OnceABuildRan_AMissingModuleIsAnError(string buildFolder)
    {
        _ = new EditorPluginModuleLoader(_manager);
        Directory.CreateDirectory(Path.Combine(_project.Path, ".casaeditor", buildFolder));

        // The two plugins and the gameplay assembly.
        Assert.Equal(3, ErrorsOfLoad().Count);
    }

    [Fact]
    public void OutsideTheEditor_AMissingModuleIsAnError()
        => Assert.Equal(3, ErrorsOfLoad().Count);
}
