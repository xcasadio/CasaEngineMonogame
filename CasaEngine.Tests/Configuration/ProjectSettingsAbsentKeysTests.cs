using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>A setting the project file does not write takes its default, not the value the previous project left.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSettingsAbsentKeysTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-absent-keys-" + Guid.NewGuid().ToString("N"));

    public ProjectSettingsAbsentKeysTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void AnAbsentKey_TakesTheDefault_AndTheLaunchArgumentsAreKept()
    {
        var settings = new ProjectSettings
        {
            AllowUserResizing = true,
            IsFixedTimeStep = true,
            IsMouseVisible = true,
            ExternalToolsDirectory = "OtherTools",
#if !FINAL
            DebugIsFullScreen = true,
            VSyncEnabled = false,
            DebugWidth = 640,
            DebugHeight = 480,
#endif
        };
        var context = new EngineRuntimeContext(settings, _directory, AssetCatalog.Get)
        {
            LaunchArguments = ["--level", "2"],
        };
        string projectFile = Path.Combine(_directory, "Game.json");
        File.WriteAllText(projectFile, """
            { "WindowTitle": "", "ProjectName": "Game", "FirstScreenName": "", "FirstWorldLoaded": "", "GameplayDllName": "" }
            """);

        ProjectSettingsHelper.Load(projectFile, context);

        var defaults = new ProjectSettings();
        Assert.Equal(defaults.AllowUserResizing, settings.AllowUserResizing);
        Assert.Equal(defaults.IsFixedTimeStep, settings.IsFixedTimeStep);
        Assert.Equal(defaults.IsMouseVisible, settings.IsMouseVisible);
        Assert.Equal(defaults.ExternalToolsDirectory, settings.ExternalToolsDirectory);
#if !FINAL
        Assert.Equal(defaults.DebugIsFullScreen, settings.DebugIsFullScreen);
        Assert.Equal(defaults.VSyncEnabled, settings.VSyncEnabled);
        Assert.Equal(defaults.DebugWidth, settings.DebugWidth);
        Assert.Equal(defaults.DebugHeight, settings.DebugHeight);
#endif
        Assert.Equal(["--level", "2"], context.LaunchArguments);
    }
}
