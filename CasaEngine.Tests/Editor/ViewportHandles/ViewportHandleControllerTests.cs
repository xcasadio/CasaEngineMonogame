#nullable enable
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the handles of the world viewport through selection changes, world changes and remote drags.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportHandleControllerTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(double seconds) => _ticks += TimeSpan.FromSeconds(seconds).Ticks;
    }

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "handles-controller-test");

    private readonly ManualTime _time = new();
    private readonly EditorHistoryService _history = new();
    private readonly ViewportHandleProviderRegistry _registry = new();
    private readonly FakeHandleProvider _provider = new();
    private readonly IDisposable _registration;
    private readonly World _world = new() { Name = "Level" };
    private readonly FakeHandleComponent _component = new() { Asset = new FakeHandleAsset() };
    private readonly Entity _entity;
    private readonly ViewportHandleSelection _selection;
    private readonly ViewportHandleController _controller;
    private Entity? _selectedEntity;

    public ViewportHandleControllerTests()
    {
        _component.Asset!.Points.AddRange([Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2f]);
        _entity = new Entity { Name = "Curve", RootComponent = _component };
        _world.AddEntity(_entity);
        _world.Update(0f);
        _registration = _registry.Register(typeof(FakeHandleComponent), _provider);

        // Stands for the editor: selecting a component refreshes the view with its entity and itself.
        _history.SetActiveContext(Context);
        ViewportHandleController? controller = null;
        _selection = new ViewportHandleSelection(() => _selectedEntity, component => RefreshView(controller!, component.Owner, component));
        controller = new ViewportHandleController(
            _registry, _history, Context, new PendingSharedAssetEdits(), _selection, ProjectOnScreen, _time);
        _controller = controller;
        RefreshView(_controller, _entity, null);
        _controller.Refresh(isAvailable: true);
    }

    public void Dispose() => _controller.Dispose();

    // As GameEditor.RefreshWorldSelectionViews: the entity alone first, then its component.
    private void RefreshView(ViewportHandleController controller, Entity? entity, EntityComponent? component)
    {
        _selectedEntity = entity;
        controller.SetSelection(entity, null);
        controller.SetSelection(entity, component);
    }

    private static bool ProjectOnScreen(Vector3 world, out Vector2 screen)
    {
        screen = new Vector2(world.X, world.Y);
        return world.X < 2f;
    }

    private FakeHandleTarget Target => _provider.Targets[^1];

    private void BeginRemoteDrag()
    {
        Assert.True(_controller.TryBeginHandleDrag(_component, FakeHandleTarget.Point(1), out Vector3 start, out string error), error);
        Assert.Equal(Vector3.UnitX, start);
        Assert.True(_controller.TryMoveHandleDrag(Vector3.UnitY, out Vector3 reached, out error), error);
        Assert.Equal(new Vector3(1f, 1f, 0f), reached);
    }

    private void AssertCancelled()
    {
        Assert.False(_controller.Session.IsActive);
        Assert.False(_controller.IsRemoteHandleDragOpen);
        Assert.Equal(Vector3.UnitX, _component.Asset!.Points[1]);
        Assert.Equal(1, _component.Asset.CancelledCount);
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void ASelectedEntity_ShowsItsHandles_OnlyWhileTheViewMayShowThem()
    {
        Assert.Equal(3, _controller.Items.Count);
        _selection.Select(_component, FakeHandleTarget.Point(1));
        _controller.Refresh(isAvailable: true);
        Assert.True(_controller.TryGetSelectedHandle(out var target, out var handle));
        Assert.Same(Target, target);
        Assert.Equal(Vector3.UnitX, handle.WorldPosition);

        _controller.Refresh(isAvailable: false);
        Assert.Empty(_controller.Items);
        Assert.Empty(_controller.Lines);
        Assert.False(_controller.TryGetSelectedHandle(out _, out _));

        // Back from Play: the same handle is still selected.
        _controller.Refresh(isAvailable: true);
        Assert.Equal(3, _controller.Items.Count);
        Assert.True(_controller.TryGetSelectedHandle(out _, out _));
    }

    [Fact]
    public void AGesture_GoesOnWhenAnEntityJoinsTheWorldAndTheViewsRefresh()
    {
        BeginRemoteDrag();
        var target = Target;

        _world.AddEntity(new Entity { Name = "Generated" });
        _world.Update(0f);
        RefreshView(_controller, _entity, _component);
        _controller.Refresh(isAvailable: true);

        Assert.True(_controller.IsRemoteHandleDragOpen);
        Assert.Same(target, _controller.Session.Target);
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);
        Assert.True(_controller.EndHandleDrag(commit: true, out string description));
        Assert.Equal("Move Point 1", description);
        Assert.True(_history.CanUndo);
    }

    [Fact]
    public void AGesture_IsCancelledWhenItsEntityLeavesTheWorld()
    {
        BeginRemoteDrag();

        _world.RemoveEntity(_entity);
        _world.Update(0f);
        _controller.Refresh(isAvailable: true);

        AssertCancelled();
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void AGesture_IsCancelledWhenTheWorldChanges()
    {
        BeginRemoteDrag();

        // The view drops its selection as it is given another world.
        RefreshView(_controller, null, null);

        AssertCancelled();
        Assert.False(_selection.HasHandle);
        _controller.Refresh(isAvailable: true);
        Assert.Empty(_controller.Items);
    }

    [Theory]
    [InlineData(1.0 / 30.0)]
    [InlineData(1.0 / 60.0)]
    public void ARemoteDrag_IsCancelledAfterThirtySeconds_WhateverTheFrameRate(double frame)
    {
        BeginRemoteDrag();

        for (double elapsed = 0; elapsed < 29.0; elapsed += frame)
        {
            _time.Advance(frame);
            _controller.Refresh(isAvailable: true);
        }

        Assert.True(_controller.IsRemoteHandleDragOpen);
        _controller.TryMoveHandleDrag(Vector3.UnitY * 2f, out _, out _);

        // Counted from the last command, not from the start.
        _time.Advance(29.0);
        _controller.Refresh(isAvailable: true);
        Assert.True(_controller.IsRemoteHandleDragOpen);

        _time.Advance(1.0);
        _controller.Refresh(isAvailable: true);
        AssertCancelled();
        Assert.False(_controller.TryMoveHandleDrag(Vector3.UnitY, out _, out _));
    }

    [Fact]
    public void AMouseDrag_HasNoTimeout()
    {
        _selection.Select(_component, FakeHandleTarget.Point(1));
        Assert.True(_controller.Session.Arm(Target, FakeHandleTarget.Point(1)));
        _controller.Session.Move(Vector3.UnitY);

        _time.Advance(120.0);
        _controller.Refresh(isAvailable: true);

        Assert.True(_controller.Session.IsActive);
        Assert.False(_controller.TryBeginHandleDrag(_component, FakeHandleTarget.Point(0), out _, out string error));
        Assert.Contains("dragging", error);
        Assert.True(_controller.Session.IsActive);
    }

    [Fact]
    public void APressOfTheUser_CancelsARemoteDrag_ButNotAMouseDrag()
    {
        BeginRemoteDrag();
        _controller.OnUserPress();
        AssertCancelled();

        Assert.True(_controller.Session.Arm(Target, FakeHandleTarget.Point(1)));
        _controller.OnUserPress();
        Assert.True(_controller.Session.IsActive);
        Assert.False(_controller.IsRemoteHandleDragOpen);
    }

    [Fact]
    public void AGesture_IsCancelledWhenItsHandleIsNoLongerSelected()
    {
        BeginRemoteDrag();
        _selection.Clear();
        _controller.Refresh(isAvailable: true);
        AssertCancelled();
    }

    [Fact]
    public void AGesture_IsCancelledWhenPlayStarts()
    {
        BeginRemoteDrag();
        _controller.Refresh(isAvailable: false);
        AssertCancelled();
    }

    [Fact]
    public void AnUnregisteredProvider_CancelsTheGestureAndReleasesItsTargetsAtOnce()
    {
        BeginRemoteDrag();
        var target = Target;

        _registration.Dispose();

        AssertCancelled();
        Assert.True(target.IsDisposed);
        _controller.Refresh(isAvailable: true);
        Assert.False(_selection.HasHandle);
        Assert.Empty(_controller.Items);
    }

    [Fact]
    public void AFailingProvider_CancelsTheGestureAndLosesItsHandles()
    {
        BeginRemoteDrag();
        Target.ThrowOnMove = true;

        Assert.False(_controller.TryMoveHandleDrag(Vector3.UnitY * 3f, out _, out string error));

        Assert.NotEmpty(error);
        AssertCancelled();
        Assert.Empty(_controller.Items);
    }

    [Fact]
    public void AComponentThatReceivesItsAsset_ShowsItsHandlesAfterTheHistoryEntry()
    {
        var late = new FakeHandleComponent();
        var entity = new Entity { Name = "Late", RootComponent = late };
        _world.AddEntity(entity);
        _world.Update(0f);
        RefreshView(_controller, entity, late);
        _controller.Refresh(isAvailable: true);
        Assert.Empty(_controller.Items);

        _history.Execute(Context, new EditorDelegateCommand("Set Asset", () => late.Asset = _component.Asset, () => late.Asset = null));
        _controller.Refresh(isAvailable: true);

        Assert.Equal(3, _controller.Items.Count);
    }

    [Fact]
    public void Describe_ReadsAComponentThatIsNotSelected_WithoutKeepingItsTarget()
    {
        RefreshView(_controller, null, null);
        _controller.Refresh(isAvailable: true);
        var handles = new List<EditorRemoteHandle>();
        var actions = new List<EditorRemoteHandleAction>();

        Assert.True(_controller.TryDescribeHandles(_component, handles, actions, out var selected, out _));

        Assert.Null(selected);
        Assert.Equal(["Point 0", "Point 1", "Point 2"], handles.Select(handle => handle.Label));
        Assert.Equal(new Vector2(1f, 0f), handles[1].ScreenPosition);
        Assert.Null(handles[2].ScreenPosition);
        Assert.All(actions, action => Assert.False(action.IsEnabled));
        Assert.True(Target.IsDisposed);
        Assert.False(_controller.TryDescribeHandles(new FakeHandleComponent(), handles, actions, out _, out string error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void RemoteSelectionAndActions_SelectTheComponentFirst()
    {
        RefreshView(_controller, null, null);
        _controller.Refresh(isAvailable: true);

        Assert.False(_controller.TrySelectHandle(_component, FakeHandleTarget.Point(9), out string error));
        Assert.NotEmpty(error);
        Assert.False(_selection.HasHandle);

        Assert.True(_controller.TryExecuteHandleAction(
            _component, FakeHandleTarget.InsertAfter, FakeHandleTarget.Point(0), out var selected, out error), error);
        Assert.Equal(FakeHandleTarget.Point(1), selected);
        Assert.Equal(4, _component.Asset!.Points.Count);
        Assert.Same(_entity, _selectedEntity);

        Assert.True(_controller.TrySelectHandle(_component, null, out error), error);
        Assert.False(_selection.HasHandle);

        _controller.Refresh(isAvailable: false);
        Assert.False(_controller.TrySelectHandle(_component, FakeHandleTarget.Point(0), out error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void AStableSelection_AllocatesNothing()
    {
        _selection.Select(_component, FakeHandleTarget.Point(1));
        _controller.Refresh(isAvailable: true);

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 100; frame++)
        {
            _controller.Refresh(isAvailable: true);
            _controller.TryGetSelectedHandle(out _, out _);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
