using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>
/// A gameplay assembly that is missing because its scripts were never built is the normal state of a new project; any other
/// missing assembly is an error.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameplayAssemblyNotBuiltTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
    private readonly DirectoryInfo _project = Directory.CreateTempSubdirectory("casa-not-built-");

    public GameplayAssemblyNotBuiltTests()
    {
        EngineEnvironment.ProjectPath = _project.FullName;
        GameSettings.ProjectSettings.GameplayCsprojName = "Gameplay/Game.Gameplay.csproj";
        Directory.CreateDirectory(Path.Combine(_project.FullName, "Gameplay"));
        File.WriteAllText(Path.Combine(_project.FullName, "Gameplay", "Game.Gameplay.csproj"), "<Project />");
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        GameSettings.ProjectSettings.GameplayCsprojName = _previousCsproj;
        _project.Delete(recursive: true);
    }

    private static List<string> ErrorsOfLoad(AssemblyManager manager)
    {
        var errors = new List<string>();
        using (Logs.CaptureErrors(errors))
        {
            manager.Load("Game.Gameplay.dll");
        }

        return errors;
    }

    private static AssemblyManager EditorManager()
        => new() { IsAwaitingFirstBuild = EditorScriptReloadCoordinator.IsAwaitingFirstBuild };

    [Fact]
    public void AProjectNeverBuilt_LogsNoError()
        => Assert.Empty(ErrorsOfLoad(EditorManager()));

    [Fact]
    public void OnceABuildRan_AMissingAssemblyIsAnError()
    {
        Directory.CreateDirectory(Path.Combine(_project.FullName, ".casaeditor", "script-build"));

        Assert.Contains("Gameplay assembly not found", Assert.Single(ErrorsOfLoad(EditorManager())));
    }

    [Fact]
    public void WithoutSourcesToBuild_AMissingAssemblyIsAnError()
    {
        GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;
        Assert.Single(ErrorsOfLoad(EditorManager()));

        GameSettings.ProjectSettings.GameplayCsprojName = "Gameplay/Gone.csproj";
        Assert.Single(ErrorsOfLoad(EditorManager()));
    }

    // A game run outside the editor builds nothing: it cannot start without the assembly.
    [Fact]
    public void OutsideTheEditor_AMissingAssemblyIsAnError()
        => Assert.Single(ErrorsOfLoad(new AssemblyManager()));
}
