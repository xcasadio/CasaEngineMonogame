#nullable enable
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Gameplay;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>
/// ADR-0398: the shared assets edited through handles since the last save. A game mode is the asset, because the writer
/// knows it; its pawn is the content. The asset catalogue and the project path are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PendingSharedAssetEditsTests : IDisposable
{
    private static readonly Guid PawnA = Guid.Parse("c2000000-0000-0000-0000-000000000001");
    private static readonly Guid PawnB = Guid.Parse("c2000000-0000-0000-0000-000000000002");

    private readonly string _projectPath;
    private readonly string? _previousProjectPath;
    private readonly PendingSharedAssetEdits _edits = new();
    private readonly EditedAsset _first;
    private readonly EditedAsset _second;

    public PendingSharedAssetEditsTests()
    {
        _projectPath = Path.Combine(Path.GetTempPath(), "casa-pending-shared-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectPath);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectPath;

        AssetCatalog.ClearInternal();
        _first = new EditedAsset(_edits, "first");
        _second = new EditedAsset(_edits, "second");
        AssetCatalog.AddInternal(new AssetInfo(_first.Id) { Name = "first", FileName = "first.gameMode" });
        AssetCatalog.AddInternal(new AssetInfo(_second.Id) { Name = "second", FileName = "second.gameMode" });
    }

    private string FirstPath => Path.Combine(_projectPath, "first.gameMode");

    private string SecondPath => Path.Combine(_projectPath, "second.gameMode");

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        if (File.Exists(FirstPath))
        {
            File.SetAttributes(FirstPath, FileAttributes.Normal);
        }

        Directory.Delete(_projectPath, recursive: true);
    }

    /// <summary>The asset and the counted hold a provider would give.</summary>
    private sealed class EditedAsset
    {
        private readonly PendingSharedAssetEdits _edits;

        public EditedAsset(PendingSharedAssetEdits edits, string name)
        {
            _edits = edits;
            Settings = new PlayerStartupSettings { DefaultPawnAssetId = PawnA };
            Shared = new ViewportSharedAsset(Id, name, Settings, () =>
            {
                Holds++;
                return new Hold(this);
            });
        }

        public Guid Id { get; } = Guid.NewGuid();

        public PlayerStartupSettings Settings { get; }

        public ViewportSharedAsset Shared { get; }

        public int Holds { get; private set; }

        public int Restores { get; set; }

        public bool ThrowsOnRestore { get; set; }

        public State Capture() => new(this, Settings.DefaultPawnAssetId);

        /// <summary>One committed change, in the order of a gesture, of an undo and of a redo.</summary>
        public void Change(Guid pawn)
        {
            _edits.Record(Shared, Capture());
            Settings.DefaultPawnAssetId = pawn;
            _edits.NoteCommitted(Id, Capture());
        }

        private sealed class Hold(EditedAsset asset) : IDisposable
        {
            public void Dispose() => asset.Holds--;
        }
    }

    private sealed class State(EditedAsset asset, Guid pawn) : IViewportHandleState
    {
        private Guid Pawn => pawn;

        public bool ContentEquals(IViewportHandleState other) => other is State state && state.Pawn == pawn;

        public void Restore()
        {
            if (asset.ThrowsOnRestore)
            {
                throw new InvalidOperationException("restore failed");
            }

            asset.Restores++;
            asset.Settings.DefaultPawnAssetId = pawn;
        }
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public List<string> Infos { get; } = new();

        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private static Guid WrittenPawn(string path)
        => Guid.Parse((string)JObject.Parse(File.ReadAllText(path))["default_pawn_asset_id"]!);

    private void MakeFirstReadOnly()
    {
        File.WriteAllText(FirstPath, "{}");
        File.SetAttributes(FirstPath, FileAttributes.ReadOnly);
    }

    [Fact]
    public void Record_TakesOneHold_AndKeepsTheFirstContentAsTheOriginal()
    {
        _first.Change(PawnB);
        _first.Change(Guid.NewGuid());

        Assert.True(_edits.IsPending(_first.Id));
        Assert.Equal(1, _edits.Count);
        Assert.Equal(1, _first.Holds);

        _edits.DiscardAll();

        Assert.Equal(PawnA, _first.Settings.DefaultPawnAssetId);
        Assert.Equal(1, _first.Restores);
        Assert.Equal(0, _first.Holds);
        Assert.Equal(0, _edits.Count);
    }

    [Fact]
    public void TrySaveAll_WritesTheChangedAsset_AndReleasesIt()
    {
        _first.Change(PawnB);

        Assert.True(_edits.TrySaveAll(out var message));

        Assert.Equal(string.Empty, message);
        Assert.Equal(PawnB, WrittenPawn(FirstPath));
        Assert.Equal(0, _edits.Count);
        Assert.Equal(0, _first.Holds);
    }

    [Fact]
    public void TrySaveAll_DoesNotWriteAnAssetBackToItsOriginalContent_ButReleasesIt()
    {
        _first.Change(PawnB);
        _first.Change(PawnA);

        Assert.True(_edits.TrySaveAll(out _));

        Assert.False(File.Exists(FirstPath));
        Assert.Equal(0, _first.Holds);
    }

    [Fact]
    public void SaveUndoSave_WritesThePreviousContentAgain()
    {
        _first.Change(PawnB);
        Assert.True(_edits.TrySaveAll(out _));

        _first.Change(PawnA);
        Assert.Single(_edits.GetModifiedAssets());
        Assert.True(_edits.TrySaveAll(out _));

        Assert.Equal(PawnA, WrittenPawn(FirstPath));
    }

    [Fact]
    public void TrySaveAll_OnAReadOnlyFile_KeepsTheEntry_LogsOnce_AndALaterSaveWrites()
    {
        _first.Change(PawnB);
        _second.Change(PawnB);
        MakeFirstReadOnly();

        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        bool saved;
        string message;
        try
        {
            saved = _edits.TrySaveAll(out message);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.False(saved);
        Assert.Contains("first", message);
        Assert.Single(logger.Warnings, warning => warning.Contains(_first.Id.ToString()));
        Assert.Equal("{}", File.ReadAllText(FirstPath));
        Assert.True(_edits.IsPending(_first.Id));
        Assert.Equal(1, _first.Holds);
        // One failure does not stop the others.
        Assert.False(_edits.IsPending(_second.Id));
        Assert.Equal(PawnB, WrittenPawn(SecondPath));

        File.SetAttributes(FirstPath, FileAttributes.Normal);
        Assert.True(_edits.TrySaveAll(out _));
        Assert.Equal(PawnB, WrittenPawn(FirstPath));
        Assert.Equal(0, _edits.Count);
    }

    [Fact]
    public void AfterAFailedSave_DiscardPutsTheOriginalContentBack()
    {
        _first.Change(PawnB);
        MakeFirstReadOnly();
        Assert.False(_edits.TrySaveAll(out _));

        _edits.DiscardAll();

        Assert.Equal(PawnA, _first.Settings.DefaultPawnAssetId);
        Assert.Equal(0, _first.Holds);
    }

    [Fact]
    public void TrySaveAll_WithAnAssetRemovedFromTheProject_HasNothingToWrite_AndKeepsTheEntry()
    {
        _first.Change(PawnB);
        AssetCatalog.ClearInternal();

        Assert.True(_edits.TrySaveAll(out var message), message);

        Assert.True(_edits.IsPending(_first.Id));
        Assert.False(File.Exists(FirstPath));
        Assert.Empty(_edits.GetModifiedAssets());
        Assert.False(_edits.HasUnsavedChanges);
    }

    [Fact]
    public void TrySaveAll_SaysOncePerSaveWhichChangeItDidNotWrite()
    {
        _first.Change(PawnB);
        AssetCatalog.ClearInternal();
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.True(_edits.TrySaveAll(out _));
            Assert.True(_edits.TrySaveAll(out _));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Equal(2, logger.Infos.Count(line => line.Contains("first")));
        Assert.Empty(logger.Warnings);
    }

    [Fact]
    public void ReleaseUnmodified_WithARestoreThatThrows_LogsTheAsset_AndStillHandlesTheOthers()
    {
        _first.Change(PawnB);
        _second.Change(PawnB);
        AssetCatalog.ClearInternal();
        _first.ThrowsOnRestore = true;
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            _edits.ReleaseUnmodified();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Equal(0, _edits.Count);
        Assert.Equal(0, _first.Holds);
        Assert.Equal(0, _second.Holds);
        Assert.Equal(PawnA, _second.Settings.DefaultPawnAssetId);
        Assert.Single(logger.Errors, line => line.Contains("first") && line.Contains("restore failed"));
    }

    [Fact]
    public void ADeletedAsset_DoesNotFailTheSave_AndUndoingTheDeletionGivesItsChangeBackToSave()
    {
        File.WriteAllText(FirstPath, "{}");
        var service = new FileOperationService();
        service.SetRoot(FileSystemScanner.ScanDirectory(_projectPath));
        _first.Change(PawnB);
        Assert.True(service.TryDeleteOperation(new[] { FirstPath }, out var deletion));

        Assert.True(_edits.TrySaveAll(out var message), message);
        Assert.False(File.Exists(FirstPath));

        Assert.True(deletion.Undo(service));
        Assert.True(_edits.HasUnsavedChanges);
        Assert.True(_edits.TrySaveAll(out message), message);
        Assert.Equal(PawnB, WrittenPawn(FirstPath));
        Assert.Equal(0, _edits.Count);
        Assert.False(_edits.HasUnsavedChanges);
    }

    [Fact]
    public void ReleaseUnmodified_AlsoDropsAnAssetRemovedFromTheProject_WithItsOriginalContent()
    {
        _first.Change(PawnB);
        AssetCatalog.ClearInternal();

        _edits.ReleaseUnmodified();

        Assert.Equal(0, _edits.Count);
        Assert.Equal(0, _first.Holds);
        Assert.Equal(PawnA, _first.Settings.DefaultPawnAssetId);
    }

    [Fact]
    public void AnAssetWhoseProviderWasRemoved_IsStillSaved()
    {
        var registry = new ViewportHandleProviderRegistry();
        var registration = registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        _first.Change(PawnB);

        registration.Dispose();

        Assert.Equal("first", Assert.Single(_edits.GetModifiedAssets()).Name);
        Assert.True(_edits.TrySaveAll(out _));
        Assert.Equal(PawnB, WrittenPawn(FirstPath));
    }

    [Fact]
    public void GetModifiedAssets_ListsIdsAndNames_InRecordingOrder()
    {
        _second.Change(PawnB);
        _first.Change(PawnB);

        Assert.Equal(
            [new ModifiedSharedAsset(_second.Id, "second"), new ModifiedSharedAsset(_first.Id, "first")],
            _edits.GetModifiedAssets());
    }

    [Fact]
    public void GetModifiedAssets_LeavesOutSavedAndUnchangedAssets()
    {
        _first.Change(PawnB);
        Assert.True(_edits.TrySaveAll(out _));
        Assert.Empty(_edits.GetModifiedAssets());

        _first.Change(PawnA);
        _second.Change(PawnB);
        _second.Change(PawnA);
        Assert.Equal(_first.Id, Assert.Single(_edits.GetModifiedAssets()).AssetId);
    }

    [Fact]
    public void GetModifiedAssets_DoesNotCountAnOpenGesture()
    {
        _edits.Record(_first.Shared, _first.Capture());
        _first.Settings.DefaultPawnAssetId = PawnB;

        Assert.True(_edits.IsPending(_first.Id));
        Assert.Empty(_edits.GetModifiedAssets());
    }

    [Fact]
    public void ReleaseUnmodified_DropsOnlyTheUnchangedAssets()
    {
        _first.Change(PawnB);
        _second.Change(PawnB);
        _second.Change(PawnA);

        _edits.ReleaseUnmodified();

        Assert.Equal(1, _edits.Count);
        Assert.Equal(1, _first.Holds);
        Assert.Equal(0, _second.Holds);
    }

    [Fact]
    public void NoteCommitted_WithoutRecord_Throws()
        => Assert.Throws<InvalidOperationException>(() => _edits.NoteCommitted(_first.Id, _first.Capture()));
}
