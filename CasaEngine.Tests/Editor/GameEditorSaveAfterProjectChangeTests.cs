#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

// The empty world shown when a project is closed must never be saved as the first world of the next one.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorSaveAfterProjectChangeTests : IDisposable
{
    private const string FirstWorld = "First.world";
    private const string Untouched = "the world of the author";

    private readonly string _directory = Directory.CreateTempSubdirectory("casa-save-after-change-").FullName;
    private readonly string _previousProjectFile = EditorProjectSession.CurrentProjectFilePath;
    private readonly string _previousProjectPath = CasaEngine.Engine.Environment.EngineEnvironment.ProjectPath;
    private readonly string _previousFirstWorld = GameSettings.ProjectSettings.FirstWorldLoaded;
    private readonly UninitializedGameEditor _editor = new();

    public GameEditorSaveAfterProjectChangeTests()
    {
        _editor.PrepareUpdate();
        _editor.Set("_editorRuntime", _editor.Runtime);
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        _editor.Set("_pendingGameModeEdits", new PendingGameModeEdits());
    }

    public void Dispose()
    {
        EditorProjectSession.CurrentProjectFilePath = _previousProjectFile;
        CasaEngine.Engine.Environment.EngineEnvironment.ProjectPath = _previousProjectPath;
        GameSettings.ProjectSettings.FirstWorldLoaded = _previousFirstWorld;
        _editor.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void BeforeTheFirstWorldIsLoaded_NothingIsSaved()
    {
        CloseThenOpenProject(FirstWorld);

        Assert.False(Save());

        Assert.Equal(Untouched, File.ReadAllText(Path.Combine(_directory, FirstWorld)));
        Assert.True(_editor.MessageBoxes.HasPendingOrOpen);
    }

    [Fact]
    public void WhileTheFirstWorldWaitsForItsFrame_NothingIsSaved()
    {
        CloseThenOpenProject(FirstWorld);
        _editor.Set("_firstWorldToOpen", FirstWorld);

        Assert.False(Save());

        Assert.Equal(Untouched, File.ReadAllText(Path.Combine(_directory, FirstWorld)));
    }

    [Fact]
    public void AProjectWithoutFirstWorld_CanStillBeSaved()
    {
        CloseThenOpenProject(string.Empty);

        Save();

        Assert.True(File.Exists(EditorProjectSession.CurrentProjectFilePath));
        Assert.False(_editor.MessageBoxes.HasPendingOrOpen);
    }

    [Fact]
    public void TheWorldOfALeftProjectWithoutCode_NeverOverwritesAFileOfTheNextOne()
    {
        var left = new World { Name = "First", FileName = FirstWorld };
        left.AddEntity(new Entity { Name = "Of the left project" });

        CloseThenOpenProject(string.Empty, left);
        Save();

        Assert.Equal(Untouched, File.ReadAllText(Path.Combine(_directory, FirstWorld)));
        Assert.NotSame(left, _editor.Manager.CurrentWorld);
    }

    // What opening another project does before its first world is loaded.
    private void CloseThenOpenProject(string firstWorld, World? left = null)
    {
        _editor.Manager.SetWorldToLoad(left ?? new World { Name = "Empty" });
        _editor.Manager.UpdateWorld(new GameTime());
        _editor.Call("OnProjectClosedStopPlugins", this, EventArgs.Empty);

        CasaEngine.Engine.Environment.EngineEnvironment.ProjectPath = _directory;
        EditorProjectSession.CurrentProjectFilePath = Path.Combine(_directory, "Next.json");
        GameSettings.ProjectSettings.FirstWorldLoaded = firstWorld;
        File.WriteAllText(Path.Combine(_directory, FirstWorld), Untouched);
    }

    // What follows the files in SaveCurrentProjectCore reports to parts of the window this editor does not have.
    private bool Save()
    {
        bool saved = false;
        Record.Exception(() => saved = (bool)_editor.Call("SaveCurrentProjectCore")!);
        return saved;
    }
}
