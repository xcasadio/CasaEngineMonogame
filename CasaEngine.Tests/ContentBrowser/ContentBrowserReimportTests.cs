using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>« Reimport » and « Reimport From... » of the Content Browser (ADR-0514, ADR-0515).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ContentBrowserReimportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineContentBrowserReimport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string _original;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();
    private readonly List<IReadOnlyCollection<Guid>> _reloads = new();
    private readonly List<(string, string)> _unsaved = new();
    private bool _playing;
    private Exception? _reloadFailure;

    public ContentBrowserReimportTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
        _original = Path.Combine(_source, "crate.obj");
        WriteSource(1);
        Assert.True(_service.TryImportOperation(new[] { _original }, _project, out _), string.Join("|", _errors));
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Fact]
    public void AModelAndItsSource_CanBeReimported_AMaterialCannot()
    {
        var fromModel = ModelReimportTarget.Find(Full("crate.staticModel"));
        var fromSource = ModelReimportTarget.Find(Full("crate.obj"));

        Assert.NotNull(fromModel);
        Assert.Equal(fromModel, fromSource);
        Assert.True(fromModel!.HasRecord);
        Assert.Null(fromModel.Refusal);
        foreach (string material in Directory.GetFiles(_project, "*.material"))
        {
            Assert.Null(ModelReimportTarget.Find(material));
        }
    }

    [Fact]
    public void WithoutARecord_AModelSeveralSourcesMayHaveMade_IsRefusedAndNamesThem()
    {
        File.Delete(ImportSourceStore.GetPath(_project));
        File.WriteAllText(Full("crate.fbx"), "other");
        EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = "crate.fbx", FileName = "crate.fbx", AssetType = "fbx" });

        var target = ModelReimportTarget.Find(Full("crate.staticModel"));

        Assert.Contains("crate.fbx", target!.Refusal);
        Assert.Contains("crate.obj", target.Refusal);
    }

    [Fact]
    public void ASourceOfAnyFormatTheImportReads_CountsForTheMenuToo()
    {
        File.Delete(ImportSourceStore.GetPath(_project));
        File.WriteAllText(Full("crate.ply"), "other");
        EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = "crate.ply", FileName = "crate.ply", AssetType = "ply" });

        Assert.Contains("crate.ply", ModelReimportTarget.Find(Full("crate.staticModel"))!.Refusal);
        Assert.NotNull(ModelReimportTarget.Find(Full("crate.ply")));
    }

    [Theory]
    [InlineData("crate.staticModel", true)]
    [InlineData("crate.obj", true)]
    [InlineData("other.txt", false)]
    public void TheMenuOfAFile_OffersTheReimportOfAModelAndOfItsSource(string file, bool offered)
    {
        File.WriteAllText(Full("other.txt"), "text");
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        var detailView = new DetailView(harness.Window, static _ => null);
        harness.Window.SetContent(detailView.RootElement);
        detailView.SetItems(new List<ContentItem> { new(Full(file), false) });
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_detailView", detailView);
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_activeContentView", detailView);
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_contextMenu", new ContentContextMenu(harness.Window));
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_contextMenuExtensions", NewValueOf("_contextMenuExtensions"));
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_clipboardPaths", new List<string>());
        TestReflection.SetField(typeof(ContentBrowserPanel), panel, "_contentViewHost", new MGContentPresenter(harness.Window));
        panel.ReimportHost = Host();
        typeof(ContentBrowserPanel).GetMethod("ConfigureContentViewInteractions", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(panel, new object[] { detailView.RootElement });
        Point row = detailView.ListView.RowItems[0].GetRowContents().Values
            .First(cell => !cell.ActualLayoutBounds.IsEmpty).ActualLayoutBounds.Center;

        harness.AdvanceFrame(32, row);
        harness.AdvanceFrame(48, row, MouseButton.Right);
        harness.AdvanceFrame(64, row);

        var entries = harness.Desktop.ActiveContextMenu.Items.OfType<MGContextMenuButton>()
            .Select(button => ((MGTextBlock)button.MenuItemContent).Text).ToList();
        Assert.Equal(offered, entries.Contains("Reimport"));
        Assert.Equal(offered, entries.Contains("Reimport From..."));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DuringPlay_OrOverAnUnsavedDocument_NothingIsWritten(bool playing)
    {
        WriteSource(3);
        byte[] model = File.ReadAllBytes(Full("crate.staticModel"));
        _playing = playing;
        if (!playing)
        {
            _unsaved.Add(("Crate", Full("crate.staticModel")));
        }

        Assert.False(TryReimport(out var applied, out string message));

        Assert.Null(applied);
        Assert.Contains(playing ? "Stop Play" : "'Crate'", message);
        Assert.Equal(model, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.Empty(_reloads);
    }

    [Fact]
    public void AReimport_IsTakenBackAndDoneAgain_AndReloadsEachTime()
    {
        WriteSource(3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));

        Assert.True(TryReimport(out var applied, out string message), message);
        byte[] after = File.ReadAllBytes(Full("crate.staticModel"));

        Assert.NotNull(applied);
        Assert.NotEqual(before, after);
        Assert.Contains("crate.staticModel", message);
        Assert.Contains(AssetCatalog.GetByFileName("crate.staticModel")!.Id, Assert.Single(_reloads));
        Assert.True(applied!.TryUndo(Host(), out string? error), error);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.True(applied.TryRedo(Host(), out error), error);
        Assert.Equal(after, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.Equal(3, _reloads.Count);
        Assert.Equal(_original, ImportSourceStore.FindOriginalPath(_project, AssetCatalog.GetByFileName("crate.obj")!.Id));
    }

    [Fact]
    public void Undo_DuringPlay_LeavesTheFiles()
    {
        WriteSource(3);
        Assert.True(TryReimport(out var applied, out _));
        byte[] after = File.ReadAllBytes(Full("crate.staticModel"));
        _playing = true;

        Assert.False(applied!.TryUndo(Host(), out string? error));

        Assert.Contains("Stop Play", error);
        Assert.Equal(after, File.ReadAllBytes(Full("crate.staticModel")));
    }

    [Fact]
    public void WhenTheNewModelCannotBeLoaded_TheFilesArePutBack()
    {
        WriteSource(3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));
        _reloadFailure = new InvalidDataException("broken");

        Assert.False(TryReimport(out var applied, out string message));

        Assert.Null(applied);
        Assert.Contains("broken", message);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
    }

    [Fact]
    public void TheNotesOfAReimport_AreAlsoWrittenInTheLogs()
    {
        File.Delete(ImportSourceStore.GetPath(_project));
        WriteSource(3);
        var log = new InfoRecorder();
        var verbosity = Logs.Verbosity;
        Logs.Verbosity = LogVerbosity.Info;
        Logs.AddLogger(log);
        try
        {
            Assert.True(TryReimport(out _, out string message), message);

            const string note = "Nothing says what the import made: the materials and images that are there are kept.";
            Assert.Contains(note, message);
            Assert.Contains(log.Infos, line => line.Contains(note));
        }
        finally
        {
            Logs.Verbosity = verbosity;
        }
    }

    private sealed class InfoRecorder : ILogger
    {
        public List<string> Infos { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) { }
    }

    [Fact]
    public void WhenTheFilesCannotBePutBack_TheEntryStays_AndTheMessageSaysWhereTheCopiesAre()
    {
        WriteSource(3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));
        FileStream? held = null;
        var host = new ModelReimportHost
        {
            IsPlaySessionActive = () => false,
            ModifiedDocuments = () => _unsaved,
            // The new model does not load, and another program holds its file.
            ReloadAssets = _ =>
            {
                held = new FileStream(Full("crate.staticModel"), FileMode.Open, FileAccess.Read, FileShare.None);
                throw new InvalidDataException("broken");
            },
        };
        var target = ModelReimportTarget.Find(Full("crate.staticModel"))!;
        var plan = ModelReimport.Plan(target, _original, out string? error);
        Assert.True(plan != null, error);
        AppliedModelReimport? applied;
        string message;
        try
        {
            Assert.True(ModelReimport.TryApply(host, target, plan!, _original, out applied, out message));
        }
        finally
        {
            held?.Dispose();
        }

        Assert.NotNull(applied);
        Assert.Contains("broken", message);
        Assert.DoesNotContain("Nothing was changed", message);
        string copies = Assert.Single(Directory.GetDirectories(Path.Combine(_project, ".editor-trash", "reimport")));
        Assert.Contains(Path.GetRelativePath(_project, copies), message);
        Assert.NotEqual(before, File.ReadAllBytes(Full("crate.staticModel")));
        // The message gave the author these copies: closing the editor leaves them.
        FileReplacement.DeleteKeptCopies();
        Assert.True(applied!.TryUndo(Host(), out error), error);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
    }

    [Fact]
    public void OnlyAChangedFile_RefusesAReimportStepForGood()
    {
        WriteSource(3);
        Assert.True(TryReimport(out var applied, out _));
        _playing = true;
        Assert.False(applied!.TryUndo(Host(), out _));
        Assert.False(applied.IsRefusedForGood);
        _playing = false;
        _unsaved.Add(("Crate", Full("crate.staticModel")));
        Assert.False(applied.TryUndo(Host(), out _));
        Assert.False(applied.IsRefusedForGood);
        _unsaved.Clear();

        // Saved by the author after the reimport.
        File.AppendAllText(Full("crate.staticModel"), " ");

        Assert.False(applied.TryUndo(Host(), out _));
        Assert.True(applied.IsRefusedForGood);
    }

    [Fact]
    public void AnUnchangedSource_LeavesNoHistory()
    {
        Assert.True(TryReimport(out var applied, out string message), message);

        Assert.Null(applied);
        Assert.StartsWith("Already up to date.", message);
        Assert.Empty(_reloads);
    }

    [Fact]
    public void ARecordThatAloneIsRenewed_LeavesNoHistory()
    {
        // Imported before the records existed: the reimport of the same source only writes the record.
        File.Delete(ImportSourceStore.GetPath(_project));

        Assert.True(TryReimport(out var applied, out string message), message);

        Assert.True(File.Exists(ImportSourceStore.GetPath(_project)));
        Assert.Null(applied);
        Assert.Empty(_reloads);
    }

    private bool TryReimport(out AppliedModelReimport? applied, out string message)
    {
        var target = ModelReimportTarget.Find(Full("crate.staticModel"))!;
        var plan = ModelReimport.Plan(target, _original, out string? error);
        Assert.True(plan != null, error);
        return ModelReimport.TryApply(Host(), target, plan!, _original, out applied, out message);
    }

    private ModelReimportHost Host() => new()
    {
        IsPlaySessionActive = () => _playing,
        ModifiedDocuments = () => _unsaved,
        ReloadAssets = ids =>
        {
            _reloads.Add(ids);
            if (_reloadFailure != null)
            {
                var failure = _reloadFailure;
                _reloadFailure = null;
                throw failure;
            }
        },
    };

    private void WriteSource(float height)
        => File.WriteAllText(_original, $"v 0 0 0\nv 1 0 0\nv 0 {height.ToString(System.Globalization.CultureInfo.InvariantCulture)} 0\nf 1 2 3\n");

    private string Full(string relative) => Path.Combine(_project, relative);

    private static object NewValueOf(string name)
        => Activator.CreateInstance(typeof(ContentBrowserPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.FieldType)!;
}
