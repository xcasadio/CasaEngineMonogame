using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Environment;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>An entity asset that does not open says why. The project path is global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityAssetLoadErrorTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-entity-load-").FullName;

    public EntityAssetLoadErrorTests() => EngineEnvironment.ProjectPath = _directory;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData("<<<<<<< HEAD\n{}\n=======\n{}\n>>>>>>> other\n", "Unexpected character")]
    [InlineData("""{ "name": "rig" }""", "no 'root_component' nor 'components'")]
    public void TryLoadAsset_NamesTheFileAndTheCause(string content, string cause)
    {
        string path = Path.Combine(_directory, "rig.entity");
        File.WriteAllText(path, content);

        Assert.False(EntityAssetEditorPanel.TryLoadAsset(path, out _, out string error));

        Assert.Contains(path, error);
        Assert.Contains(cause, error);
    }
}
