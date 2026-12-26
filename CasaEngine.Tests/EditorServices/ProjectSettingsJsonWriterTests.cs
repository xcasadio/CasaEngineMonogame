using CasaEngine.EditorServices.Configuration;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of a project file: every key, their order and the keys a default project leaves out.</summary>
public sealed class ProjectSettingsJsonWriterTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-project-writer-");

    [Fact]
    public void ADefaultProject_IsWrittenAsTheReferenceText()
    {
        AssertWrittenAs("project-settings-default.json", new ProjectSettings());
    }

    [Fact]
    public void AProjectThatSetsEverything_IsWrittenAsTheReferenceText()
    {
        var settings = new ProjectSettings
        {
            WindowTitle = "Title",
            ProjectName = "Name",
            FirstScreenName = "Screen",
            AllowUserResizing = true,
            IsFixedTimeStep = true,
            FixedStepsPerSecond = 30,
            MaxFramesPerSecond = 144,
            IsMouseVisible = true,
            FirstWorldLoaded = "Worlds/First.world",
            GameplayDllName = "Game.dll",
            GameplayCsprojName = "Game/Game.csproj",
            GameInstanceClass = "Game.Instance",
            DialogueScreenAsset = "Dialogue",
            UIInputMapping = "Mapping",
            IsAudioMuted = true,
            IsMasterLimiterEnabled = false,
            AudioMixerAsset = "Mixer",
            AudioBackend = AudioBackendKind.Software,
            VirtualResolution = new VirtualResolutionSettings { Width = 320, Height = 240, ScaleUI = true },
            DebugIsFullScreen = true,
            DebugHeight = 600,
            DebugWidth = 800,
            VSyncEnabled = false,
            ExternalToolsDirectory = "Tools",
        };
        settings.Plugins.Add(new ProjectPluginReference { Path = "Plugins/A/A.casaplugin" });
        settings.Plugins.Add(new ProjectPluginReference { Path = "Plugins/B/B.casaplugin", Enabled = false });

        AssertWrittenAs("project-settings-full.json", settings);
    }

    private void AssertWrittenAs(string fixture, ProjectSettings settings)
    {
        // In a folder that does not exist yet: the writer creates it.
        string file = Path.Combine(_root.FullName, "New", "Project.json");

        ProjectSettingsJsonWriter.Save(file, settings);

        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), File.ReadAllText(file).ReplaceLineEndings("\n"));
    }

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }
}
