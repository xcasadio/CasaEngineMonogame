using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Engine.Environment;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A UI screen that does not open says why. The logs and the project path are global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenLoadWarningTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-screen-load-").FullName;
    private readonly WarningRecorder _logger = new();

    public UIScreenLoadWarningTests()
    {
        EngineEnvironment.ProjectPath = _directory;
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData("{ not json", "could not be loaded")]
    [InlineData("""{ "name": "Hud" }""", "no 'source_xaml_file'")]
    public void TryLoadUIScreenAsset_NamesTheFileAndTheCause(string content, string cause)
    {
        string path = Path.Combine(_directory, "Hud.uiscreen");
        File.WriteAllText(path, content);

        Assert.False(GameEditor.TryLoadUIScreenAsset(path, out _));

        string warning = Assert.Single(_logger.Warnings);
        Assert.Contains(path, warning);
        Assert.Contains(cause, warning);
    }
}
