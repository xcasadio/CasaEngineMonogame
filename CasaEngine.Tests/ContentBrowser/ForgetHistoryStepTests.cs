#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Tests.Editor;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>
/// A step of the history that can never run as the files are (one changed or disappeared since) can be forgotten, so that the
/// step before it is reached; a passing refusal offers nothing (ADR-0523).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ForgetHistoryStepTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineForgetStep", Guid.NewGuid().ToString("N"));
    private readonly string _external;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(640, 480);
    private readonly EditorMessageBoxes _messageBoxes;
    private readonly ContentBrowserPanel _panel;
    private readonly EditorHistoryStack _history;
    private int _clock;

    public ForgetHistoryStepTests()
    {
        _external = Directory.CreateDirectory(Path.Combine(_root, "external")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        EditorAssetCatalogService.Save();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));

        _messageBoxes = new EditorMessageBoxes(_harness.Desktop);
        // The constructor needs the editor; the question only needs the message boxes.
        _panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        typeof(ContentBrowserPanel).GetField("_messageBoxes", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(_panel, _messageBoxes);

        EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
        _history = EditorHistoryService.Current.GetOrCreate(EditorHistoryContext.ContentBrowser);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
        EditorHistoryService.Current.Deactivate();
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Theory]
    [InlineData("deleted")]
    [InlineData("renamed")]
    public void AnImportWithAFileRemovedOutsideTheEditor_CanBeForgotten_AndTheStepBeforeItUndone(string change)
    {
        string older = CreateFolderStep();
        string imported = ImportStep("a.txt", "b.txt");
        string other = Path.Combine(_project, "b.txt");
        if (change == "deleted")
        {
            File.Delete(imported);
        }
        else
        {
            File.Move(imported, Path.Combine(_project, "renamed.txt"));
        }

        Assert.False(_history.TryUndo(out string? refusal));
        Assert.NotNull(_history.UndoRefusedForGood);
        var before = Snapshot();

        _panel.OfferToForgetRefusedStep(undo: true);
        string question = OpenText();
        Assert.Contains(refusal!, question);
        Assert.Contains("'Import' cannot be undone", question);
        Assert.Contains("no file is touched", question);
        Press("Forget this step");

        Assert.Equal(before, Snapshot());
        Assert.Equal("Create", _history.UndoDescription);
        Assert.True(File.Exists(other));
        Assert.True(_history.TryUndo(out _));
        Assert.False(Directory.Exists(older));
    }

    [Fact]
    public void ARefusedRedo_CanBeForgottenToo()
    {
        CreateFolderStep();
        string path = Path.Combine(_project, "a.txt");
        File.WriteAllText(path, "a");
        Assert.True(_service.TryRenameOperation(path, "b.txt", out var rename));
        Push("Rename", rename);
        Assert.True(_history.TryUndo(out _));
        File.Delete(path);

        Assert.False(_history.TryRedo(out _));
        _panel.OfferToForgetRefusedStep(undo: false);
        Assert.Contains("'Rename' cannot be redone", OpenText());
        Press("Forget this step");

        Assert.False(_history.CanRedo);
        Assert.Equal("Create", _history.UndoDescription);
    }

    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Escape)]
    public void EnterAndEscape_KeepTheStep(Keys key)
    {
        string imported = ImportStep("a.txt");
        File.Delete(imported);
        Assert.False(_history.TryUndo(out _));

        _panel.OfferToForgetRefusedStep(undo: true);
        Open();
        _harness.AdvanceFrame(_clock += 16, pressedKeys: new[] { key });
        _harness.AdvanceFrame(_clock += 16);

        Assert.False(_messageBoxes.HasPendingOrOpen);
        Assert.Equal("Import", _history.UndoDescription);
    }

    [Fact]
    public void ALockedFile_OffersNothing_AndTheStepStays()
    {
        string imported = ImportStep("a.txt");
        using (new FileStream(imported, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(_history.TryUndo(out _));
        }

        _panel.OfferToForgetRefusedStep(undo: true);

        Assert.Null(_history.UndoRefusedForGood);
        Assert.False(_messageBoxes.HasPendingOrOpen);
        Assert.True(_history.TryUndo(out _));
    }

    // The menu and Ctrl+Z go through the editor, which is what asks.
    [Fact]
    public void TheUndoOfTheEditor_AsksWhetherToForget()
    {
        string imported = ImportStep("a.txt");
        File.Delete(imported);
        using var editor = new UninitializedGameEditor();
        editor.Set("_contentBrowserPanel", _panel);
        EditorHistoryService.Current.SetActiveContext(EditorHistoryContext.ContentBrowser);

        Assert.False((bool)editor.Call("TryUndo")!);

        Assert.Contains("Forget this step", OpenText());
        Press("OK");
        Assert.Equal("Import", _history.UndoDescription);
    }

    private string CreateFolderStep()
    {
        Assert.True(_service.TryCreateDirectoryOperation(_project, "older", out var create));
        Push("Create", create);
        return Path.Combine(_project, "older");
    }

    private string ImportStep(params string[] names)
    {
        var sources = names.Select(name => Path.Combine(_external, name)).ToArray();
        foreach (string source in sources)
        {
            File.WriteAllText(source, source);
        }

        Assert.True(_service.TryImportOperation(sources, _project, out var import));
        Push("Import", import);
        return Path.Combine(_project, names[0]);
    }

    private void Push(string description, ReversibleFileOperation operation)
        => _history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand(description, _service, operation, () => { }, () => { }));

    private List<string> Snapshot()
        => Directory.EnumerateFileSystemEntries(_project, "*", SearchOption.AllDirectories)
            .Select(path => File.Exists(path) ? $"{path}:{File.ReadAllText(path)}" : path)
            .Order()
            .ToList();

    private MGElement Open()
    {
        for (int frame = 0; frame < 3; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }

        return Assert.IsType<MGOverlay>(_harness.Desktop.OverlayHost.ActiveOverlay);
    }

    private string OpenText()
        => string.Join("\n", Open().TraverseVisualTree<MGTextBlock>().Select(block => block.Text));

    private void Press(string label)
    {
        MGButton button = Open().TraverseVisualTree<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree<MGTextBlock>().Any(block => block.Text == label));
        _clock = _harness.Click(_clock + 16, button.ActualLayoutBounds.Center);
        _harness.AdvanceFrame(_clock += 16);
    }
}
