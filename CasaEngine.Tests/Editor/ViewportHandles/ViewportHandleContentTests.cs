#nullable enable
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0638: handles of a content that no component owns, in the session and the selection of the handles.</summary>
public sealed class ViewportHandleContentTests
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "handle-content-tests");

    private readonly FakeHandleAsset _asset = new();
    private readonly Content _content;
    private readonly EditorHistoryService _history = new();
    private readonly ViewportHandleSelection _selection = new(() => null, _ => Assert.Fail("No component to select."));
    private readonly ViewportHandleEditSession _session;

    public ViewportHandleContentTests()
    {
        _asset.Points.AddRange([Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
        _content = new Content(new FakeHandleTarget(new FakeHandleComponent { Asset = _asset }, _asset, sharesAsset: false));
        _history.SetActiveContext(Context);
        _session = new ViewportHandleEditSession(_history, Context, new PendingSharedAssetEdits(), _selection);
    }

    [Fact]
    public void ADrag_GivesOneEntry_ThatUndoAndRedoApply_AndKeepsTheHandle()
    {
        _selection.Select(_content, FakeHandleTarget.Point(1));

        Assert.True(_session.Arm(_content, FakeHandleTarget.Point(1)));
        Assert.True(_session.Move(Vector3.UnitZ));
        Assert.True(_session.Commit());

        Assert.Equal(Vector3.UnitX + Vector3.UnitZ, _asset.Points[1]);
        _history.Undo();
        Assert.Equal(Vector3.UnitX, _asset.Points[1]);
        Assert.False(_history.GetOrCreate(Context).CanUndo);
        _history.Redo();
        Assert.Equal(Vector3.UnitX + Vector3.UnitZ, _asset.Points[1]);
        Assert.Equal(FakeHandleTarget.Point(1), _selection.GetHandle(_content));
        Assert.Null(_selection.Component);
    }

    [Fact]
    public void AnAction_SelectsTheHandleItAsksFor_OfThatContent()
    {
        _selection.Select(_content, FakeHandleTarget.Point(1));

        Assert.True(_session.ExecuteAction(_content, FakeHandleTarget.InsertAfter, FakeHandleTarget.Point(1), out _));
        Assert.Equal(FakeHandleTarget.Point(2), _selection.GetHandle(_content));

        Assert.True(_session.ExecuteAction(_content, FakeHandleTarget.Delete, FakeHandleTarget.Point(2), out _));
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void TheSelection_IsDroppedWhenItsContentHasNoSuchHandle()
    {
        _selection.Select(_content, FakeHandleTarget.Point(2));
        _selection.Validate(_content);
        Assert.True(_selection.HasHandle);

        _asset.Points.RemoveAt(2);
        _selection.Validate(_content);

        Assert.False(_selection.HasHandle);
    }

    /// <summary>A content without any component, over the behaviour of the fake target.</summary>
    private sealed class Content(FakeHandleTarget inner) : IViewportHandleContent
    {
        public long Version => inner.Version;
        public IReadOnlyList<ViewportHandleAction> Actions => inner.Actions;
        public ViewportSharedAsset? SharedAsset => inner.SharedAsset;
        public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles) => inner.CollectHandles(selected, handles);
        public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines) => inner.CollectLines(selected, lines);
        public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle) => inner.TryGetHandle(id, out handle);
        public string Describe(ViewportHandleId id) => inner.Describe(id);
        public IViewportHandleState CaptureState() => inner.CaptureState();
        public void BeginEdit() => inner.BeginEdit();
        public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta) => inner.MoveHandle(id, totalWorldDelta);
        public void EndEdit(ViewportHandleEditOutcome outcome) => inner.EndEdit(outcome);
        public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason) => inner.CanExecute(actionId, selected, out reason);
        public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection) => inner.Execute(actionId, selected, out newSelection);
        public void Dispose() => inner.Dispose();
    }
}
