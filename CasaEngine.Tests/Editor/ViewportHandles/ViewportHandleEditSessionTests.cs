#nullable enable
using CasaEngine.Framework.Assets;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the edit session of the handles, without any graphics object.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportHandleEditSessionTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "handle-session-tests");

    private readonly World _world = new() { Name = "Level" };
    private readonly FakeHandleAsset _asset = new();
    private readonly FakeHandleComponent _component;
    private readonly Entity _entity;
    private readonly FakeHandleTarget _target;
    private readonly EditorHistoryService _history = new();
    private readonly EditorHistoryStack _stack;
    private readonly PendingSharedAssetEdits _pending = new();
    private readonly ViewportHandleSelection _selection;
    private readonly ViewportHandleEditSession _session;
    private readonly Vector3[] _startPoints;
    private Entity? _selectedEntity;

    public ViewportHandleEditSessionTests()
    {
        // Negative zero and a value no sum gives back: an undo that computes instead of restoring would change the bits.
        _asset.Points.AddRange([new Vector3(-0f, 0.1f, 1e-20f), new Vector3(1f, 2f, 3f), new Vector3(4f, -0f, 1e10f)]);
        _startPoints = _asset.Points.ToArray();
        _component = new FakeHandleComponent { Asset = _asset };
        _entity = new Entity { Name = "Curve", RootComponent = _component };
        _world.AddEntity(_entity);
        _world.Update(0f);
        _selectedEntity = _entity;
        _target = new FakeHandleTarget(_component, _asset, sharesAsset: true);
        _selection = new ViewportHandleSelection(() => _selectedEntity, component => _selectedEntity = component.Owner);
        _history.SetActiveContext(Context);
        _stack = _history.GetOrCreate(Context);
        _session = new ViewportHandleEditSession(_history, Context, _pending, _selection);
        _selection.Select(_component, FakeHandleTarget.Point(1));
        // An asset of the project: one that left it is not to be saved.
        AssetCatalog.AddInternal(new AssetInfo(_asset.Id) { Name = _asset.Name, FileName = "fake.spline" });
    }

    public void Dispose() => AssetCatalog.ClearInternal();

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private static List<string> CaptureErrors(Action action)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        return logger.Errors;
    }

    private void AssertPoints(IReadOnlyList<Vector3> expected)
    {
        Assert.Equal(expected.Count, _asset.Points.Count);
        for (int index = 0; index < expected.Count; index++)
        {
            Assert.True(FakeHandleState.SameBits(expected[index], _asset.Points[index]), $"point {index}: {expected[index]} / {_asset.Points[index]}");
        }
    }

    private void Drag(int steps = 100)
    {
        Assert.True(_session.Arm(_target, FakeHandleTarget.Point(1)));
        for (int step = 1; step <= steps; step++)
        {
            Assert.True(_session.Move(new Vector3(step * 0.1f, 0f, 0f)));
        }
    }

    private int EntryCount()
    {
        int count = 0;
        while (_stack.CanUndo)
        {
            _stack.Undo();
            count++;
        }

        return count;
    }

    [Fact]
    public void AHundredMoves_GiveOneEntry_OneBeginAndOneCommittedEnd()
    {
        Drag();
        Assert.True(_session.Commit());

        Assert.Equal(1, _target.BeginCount);
        Assert.Equal(100, _target.MoveCount);
        Assert.Equal(1, _target.EndCount);
        Assert.Equal(1, _asset.CommittedCount);
        Assert.Equal(0, _asset.CancelledCount);
        Assert.False(_session.IsActive);
        Assert.False(_history.HasInteractiveEdit);
        Assert.Equal("Move Point 1", _stack.UndoDescription);
        Assert.Equal(1, EntryCount());
    }

    [Fact]
    public void UndoAndRedo_RestoreTheContentBitForBit_WithOneCommitEach()
    {
        Drag();
        _session.Commit();
        var end = _asset.Points.ToArray();

        _history.Undo();
        AssertPoints(_startPoints);
        Assert.Equal(2, _asset.CommittedCount);

        _history.Redo();
        AssertPoints(end);
        Assert.Equal(3, _asset.CommittedCount);
    }

    [Fact]
    public void Cancel_RestoresTheContentBitForBit_WithoutEntry()
    {
        Drag();
        _session.Cancel();

        AssertPoints(_startPoints);
        Assert.Equal(0, _asset.CommittedCount);
        Assert.Equal(1, _asset.CancelledCount);
        Assert.False(_stack.CanUndo);
        Assert.False(_history.HasInteractiveEdit);
        Assert.Empty(_pending.GetModifiedAssets());
        Assert.False(_session.Move(Vector3.One));
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);
    }

    [Fact]
    public void OnRelease_TheEntryIsAbsentWhileTheEndIsNotified_AndPresentWhenTheCallReturns()
    {
        bool? entryDuringTheEnd = null;
        bool? editingDuringTheEnd = null;
        _asset.Committed = () =>
        {
            entryDuringTheEnd = _stack.CanUndo;
            editingDuringTheEnd = _asset.IsEditing;
        };
        Drag(3);

        _session.Commit();

        Assert.False(entryDuringTheEnd);
        Assert.False(editingDuringTheEnd);
        Assert.True(_stack.CanUndo);
    }

    [Fact]
    public void AConsumerThatReplacesEntitiesInItsNextTick_DoesNotBreakUndoAndRedo()
    {
        long builtRevision = _asset.Revision;
        var generated = new List<Entity>();
        void Tick()
        {
            if (!_asset.IsEditing && _asset.Revision != builtRevision)
            {
                builtRevision = _asset.Revision;
                foreach (Entity entity in generated)
                {
                    _world.RemoveEntity(entity);
                }

                generated.Clear();
                foreach (Vector3 _ in _asset.Points)
                {
                    var entity = new Entity { Name = "Generated" };
                    generated.Add(entity);
                    _world.AddEntity(entity);
                }
            }

            _world.Update(0f);
        }

        Drag(3);
        Tick();
        Assert.Empty(generated);
        _session.Commit();
        Tick();
        Assert.Equal(3, generated.Count);
        var end = _asset.Points.ToArray();

        _history.Undo();
        Tick();
        AssertPoints(_startPoints);
        _history.Redo();
        Tick();
        AssertPoints(end);
        _history.Undo();
        AssertPoints(_startPoints);
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);
    }

    [Fact]
    public void APressWithoutMove_NotifiesNobodyAndGivesNoEntry()
    {
        _session.Arm(_target, FakeHandleTarget.Point(1));
        Assert.False(_session.Move(Vector3.Zero));
        Assert.False(_session.Commit());

        Assert.Equal(0, _target.BeginCount);
        Assert.Equal(0, _target.EndCount);
        Assert.False(_stack.CanUndo);
        Assert.Equal(0, _pending.Count);
        Assert.False(_session.IsActive);
    }

    [Fact]
    public void AGestureBackToItsStart_GivesNoEntry()
    {
        _session.Arm(_target, FakeHandleTarget.Point(1));
        _session.Move(Vector3.One);
        Assert.True(_session.Move(Vector3.Zero));

        Assert.False(_session.Commit());

        Assert.Equal(1, _target.EndCount);
        Assert.False(_stack.CanUndo);
        Assert.Empty(_pending.GetModifiedAssets());
    }

    [Fact]
    public void TheSameTotalTwice_NotifiesOnce()
    {
        _session.Arm(_target, FakeHandleTarget.Point(1));
        Assert.True(_session.Move(Vector3.One));
        Assert.False(_session.Move(Vector3.One));
        Assert.Equal(1, _target.MoveCount);
    }

    [Fact]
    public void AnExceptionOfTheProvider_CancelsTheGesture_LogsOneLine_AndReportsTheTarget()
    {
        IViewportHandleContent? failed = null;
        _session.ProviderFailed += target => failed = target;
        Drag(3);
        _target.ThrowOnMove = true;

        List<string> errors = CaptureErrors(() =>
        {
            Assert.False(_session.Move(Vector3.One));
            Assert.False(_session.Move(Vector3.UnitY));
        });

        Assert.Single(errors);
        Assert.Contains(nameof(FakeHandleComponent), errors[0]);
        Assert.Same(_target, failed);
        AssertPoints(_startPoints);
        Assert.Equal(1, _target.EndCount);
        Assert.False(_session.IsActive);
        Assert.False(_history.HasInteractiveEdit);
        Assert.False(_stack.CanUndo);
    }

    [Fact]
    public void UndoBetweenThePressAndTheFirstMove_OnlyEndsTheGesture()
    {
        Drag(3);
        Assert.True(_session.Commit());
        var committed = _asset.Points.ToArray();
        Assert.True(_session.Arm(_target, FakeHandleTarget.Point(1)));

        Assert.True(_history.Undo());

        Assert.False(_session.IsActive);
        Assert.False(_session.Move(Vector3.UnitY));
        Assert.False(_session.Commit());
        AssertPoints(committed);
        Assert.Equal(1, EntryCount());
        AssertPoints(_startPoints);
    }

    [Fact]
    public void APressWithoutMove_LeavesNoOpenEdit()
    {
        Assert.True(_session.Arm(_target, FakeHandleTarget.Point(1)));
        Assert.False(_session.Commit());
        Assert.False(_history.HasInteractiveEdit);

        Assert.True(_session.Arm(_target, FakeHandleTarget.Point(1)));
        _session.Cancel();
        Assert.False(_history.HasInteractiveEdit);
        Assert.Equal(0, _target.BeginCount);
    }

    [Theory]
    [InlineData("change")]
    [InlineData("action")]
    [InlineData("drag")]
    public void AnEditOfAnotherSession_StartsFromTheContentBeforeTheOpenDrag(string edit)
    {
        Drag(3);
        var inspector = new ViewportHandleEditSession(_history, Context, _pending, _selection);
        var target = new FakeHandleTarget(_component, _asset, sharesAsset: true);

        switch (edit)
        {
            case "change":
                Assert.True(inspector.ApplyChange(target, "Edit", () => _asset.Points[0] = Vector3.One, out _));
                break;
            case "action":
                Assert.True(inspector.ExecuteAction(target, FakeHandleTarget.Delete, FakeHandleTarget.Point(0), out _));
                break;
            default:
                Assert.True(inspector.Arm(target, FakeHandleTarget.Point(0)));
                Assert.True(inspector.Move(Vector3.UnitZ));
                Assert.True(inspector.Commit());
                break;
        }

        Assert.False(_session.IsActive);
        Assert.Equal(1, EntryCount());
        AssertPoints(_startPoints);
    }

    [Fact]
    public void UndoDuringAGesture_CancelsItAndKeepsThePreviousEntry()
    {
        Drag(2);
        _session.Commit();
        var committed = _asset.Points.ToArray();
        Drag(5);

        _history.Undo();

        AssertPoints(committed);
        Assert.False(_session.IsActive);
        Assert.True(_stack.CanUndo);
    }

    [Fact]
    public void AnotherCommandDuringAGesture_CancelsIt()
    {
        Drag(5);
        _history.Execute(Context, new EditorDelegateCommand("Other", () => AssertPoints(_startPoints), () => { }));

        Assert.False(_session.IsActive);
        Assert.Equal("Other", _stack.UndoDescription);
    }

    [Fact]
    public void WhileTheHistoryIsSuspended_NothingCanBeArmed()
    {
        Drag(2);
        _history.IsSuspended = true;
        AssertPoints(_startPoints);

        Assert.False(_session.Arm(_target, FakeHandleTarget.Point(1)));
        Assert.False(_session.ExecuteAction(_target, FakeHandleTarget.InsertAfter, FakeHandleTarget.Point(1), out string reason));
        Assert.NotEmpty(reason);
        AssertPoints(_startPoints);
    }

    [Fact]
    public void AHandleThatCannotMove_IsNotArmed()
    {
        _target.CanMove = false;
        Assert.False(_session.Arm(_target, FakeHandleTarget.Point(1)));
        Assert.False(_session.Arm(_target, FakeHandleTarget.Point(9)));
        Assert.False(_session.IsActive);
    }

    [Fact]
    public void TheSharedAsset_IsModifiedAfterTheCommit_NotDuringTheGesture_AndNotAfterTheUndo()
    {
        Drag(2);
        Assert.True(_pending.IsPending(_asset.Id));
        Assert.Empty(_pending.GetModifiedAssets());

        _session.Commit();
        Assert.Single(_pending.GetModifiedAssets());

        _history.Undo();
        Assert.Empty(_pending.GetModifiedAssets());
        _history.Redo();
        Assert.Single(_pending.GetModifiedAssets());
    }

    [Fact]
    public void UndoAfterTheAssetWasForgotten_AsAfterASave_RecordsItAgainWithTheSavedContentAsOriginal()
    {
        Drag(2);
        _session.Commit();
        var saved = _asset.Points.ToArray();
        // The save writes then releases the entry; the release alone is what matters here, so a fresh registry stands for it.
        var afterSave = new PendingSharedAssetEdits();
        var command = new ViewportHandleEditCommand(
            "Move", _component, _target.SharedAsset, new FakeHandleState(_asset, _startPoints), new FakeHandleState(_asset, saved), null, null, afterSave, _selection);
        command.Execute();

        command.Undo();

        AssertPoints(_startPoints);
        Assert.Single(afterSave.GetModifiedAssets());
        afterSave.DiscardAll();
        AssertPoints(saved);
    }

    [Fact]
    public void DataOfTheComponent_IsNotRecordedAsASharedAsset()
    {
        var target = new FakeHandleTarget(_component, _asset, sharesAsset: false);
        _session.Arm(target, FakeHandleTarget.Point(1));
        _session.Move(Vector3.One);
        Assert.True(_session.Commit());

        Assert.Equal(0, _pending.Count);
        _history.Undo();
        AssertPoints(_startPoints);
        Assert.Equal(0, _pending.Count);
    }

    [Fact]
    public void AnAction_IsOneEntry_SelectsTheNewHandle_AndItsUndoSelectsTheOldOne()
    {
        Assert.True(_session.ExecuteAction(_target, FakeHandleTarget.InsertAfter, FakeHandleTarget.Point(1), out string reason));

        Assert.Equal(string.Empty, reason);
        Assert.Equal(4, _asset.Points.Count);
        Assert.Equal(1, _asset.CommittedCount);
        Assert.Equal("Insert", _stack.UndoDescription);
        Assert.Equal(FakeHandleTarget.Point(2), _selection.Handle);

        _history.Undo();
        AssertPoints(_startPoints);
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);

        _history.Redo();
        Assert.Equal(FakeHandleTarget.Point(2), _selection.Handle);
    }

    [Fact]
    public void ADeletedHandle_IsNoLongerSelected_UntilTheUndo()
    {
        Assert.True(_session.ExecuteAction(_target, FakeHandleTarget.Delete, FakeHandleTarget.Point(1), out _));
        Assert.False(_selection.HasHandle);

        _history.Undo();
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);
    }

    [Fact]
    public void ARefusedAction_ChangesNothingAndGivesItsReason()
    {
        _asset.Points.RemoveAt(2);
        var points = _asset.Points.ToArray();

        Assert.False(_session.ExecuteAction(_target, FakeHandleTarget.Delete, FakeHandleTarget.Point(1), out string reason));

        Assert.Equal("two points are needed", reason);
        AssertPoints(points);
        Assert.Equal(0, _target.BeginCount);
        Assert.False(_stack.CanUndo);
    }

    [Fact]
    public void ApplyChange_IsOneEntry()
    {
        Assert.True(_session.ApplyChange(_target, "Edit Point", () => _asset.Points[0] = Vector3.One, out string error));

        Assert.Equal(string.Empty, error);
        Assert.Equal(1, _asset.CommittedCount);
        Assert.Equal("Edit Point", _stack.UndoDescription);
        _history.Undo();
        AssertPoints(_startPoints);
    }

    [Fact]
    public void ApplyChange_WithARefusedValue_RestoresTheContent_AndIsNotAFailure()
    {
        bool failed = false;
        _session.ProviderFailed += _ => failed = true;

        bool changed = _session.ApplyChange(
            _target,
            "Edit Point",
            () =>
            {
                _asset.Points[0] = Vector3.One;
                throw new ArgumentException("bad value");
            },
            out string error);

        Assert.False(changed);
        Assert.Equal("bad value", error);
        Assert.False(failed);
        AssertPoints(_startPoints);
        Assert.False(_stack.CanUndo);
        Assert.Equal(1, _asset.CancelledCount);
    }

    [Fact]
    public void AfterTheEntityIsDeselected_AnUndoRestoresTheContentButNotTheHandle()
    {
        Drag(2);
        _session.Commit();
        _selection.Clear();
        _selectedEntity = null;

        _history.Undo();

        AssertPoints(_startPoints);
        Assert.False(_selection.HasHandle);
    }
}
