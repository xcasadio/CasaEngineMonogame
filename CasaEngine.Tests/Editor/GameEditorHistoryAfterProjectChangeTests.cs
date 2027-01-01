#nullable enable

using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using Xunit;

namespace CasaEngine.Tests.Editor;

// A next project that opens empties the history (OnProjectLoaded); one that fails to open must find it empty already.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorHistoryAfterProjectChangeTests : IDisposable
{
    private static readonly EditorHistoryContext World = new(EditorHistoryContextKind.World, "viewport");
    private static readonly EditorHistoryContext Document = new(EditorHistoryContextKind.Material, "material");

    private readonly string _project = Directory.CreateTempSubdirectory("casa-history-after-change-").FullName;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly EditorHistoryService _history = EditorHistoryService.Current;
    private readonly EditorDirtyStateService _dirtyState = EditorDirtyStateService.Current;
    private readonly FileOperationService _files = new();
    private readonly UninitializedGameEditor _editor = new();

    public GameEditorHistoryAfterProjectChangeTests()
    {
        _history.ClearAll();
        _dirtyState.ClearAll();
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        EditorAssetCatalogService.Save();
        _files.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _editor.Set("_editorDirtyState", _dirtyState);
        _editor.Set("_pendingGameModeEdits", new PendingGameModeEdits());
    }

    public void Dispose()
    {
        _history.ClearAll();
        _dirtyState.ClearAll();
        _files.Dispose();
        _editor.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_project, recursive: true);
    }

    [Fact]
    public void AfterAProjectWithoutCodeIsClosed_UndoBringsNothingBackFromTheContentBrowserTrash()
    {
        string file = Path.Combine(_project, "notes.txt");
        File.WriteAllText(file, "deleted by the author");
        Assert.True(_files.TryDeleteOperation([file], out var delete));
        _history.Execute(EditorHistoryContext.ContentBrowser,
            new ContentBrowserPanel.ExecutedContentBrowserCommand("Delete", _files, delete, () => { }, () => { }));
        _history.SetActiveContext(EditorHistoryContext.ContentBrowser);

        CloseProject();

        Assert.False(_history.Undo());
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterAProjectWithoutCodeIsClosed_UndoDoesNothingOnItsWorldOrDocuments_AndNothingIsModified(bool world)
    {
        EditorHistoryContext context = world ? World : Document;
        var command = new CountingCommand();
        _history.Execute(context, command);
        _history.SetActiveContext(context);
        Assert.True(_dirtyState.IsDirty(context));

        CloseProject();

        _history.SetActiveContext(context);
        Assert.False(_history.Undo());
        Assert.Equal(0, command.Undone);
        Assert.False(_dirtyState.IsDirty(context));
    }

    private void CloseProject() => _editor.Call("OnProjectClosedStopPlugins", this, EventArgs.Empty);

    private sealed class CountingCommand : IEditorCommand
    {
        public int Undone { get; private set; }

        public string Description => "Change";

        public void Execute()
        {
        }

        public void Undo() => Undone++;
    }
}
