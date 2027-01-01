#nullable enable
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using CasaEngine.Remote;
using DragScene = CasaEngine.Tests.Editor.GizmoParentChildGpuTests.Scene;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A gizmo drag interrupted before the release of the button: the pose of before comes back, the history holds nothing and the
/// pointer that goes on moves nothing.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoGestureCancelGpuTests
{
    public enum Interruption
    {
        Escape,
        Undo,
        Redo,
        OtherCommand,
        Suspension,
        Play,
        Save,
        ReleasedOutsideTheView,
        ModalWindow,
        SelectionCleared,
        CameraPilot,
        RemoteCommand,
        RemoteUndo,
    }

    public static TheoryData<Interruption, GizmoMode> Cases()
    {
        var data = new TheoryData<Interruption, GizmoMode>();
        foreach (var interruption in Enum.GetValues<Interruption>())
        {
            data.Add(interruption, GizmoMode.Translate);
        }

        data.Add(Interruption.Escape, GizmoMode.Rotate);
        data.Add(Interruption.Escape, GizmoMode.NonUniformScale);
        data.Add(Interruption.Escape, GizmoMode.UniformScale);
        return data;
    }

    [GpuTheory]
    [MemberData(nameof(Cases))]
    public void AnInterruptedDrag_GivesBackThePose_AndRecordsNothing(Interruption interruption, GizmoMode mode)
        => Run(mode, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Drag();
            Assert.NotEqual(initial[0], scene.ReadWorlds()[0]);
            var otherExecuted = false;

            switch (interruption)
            {
                case Interruption.Escape:
                    scene.Keys = [Keys.Escape];
                    scene.Frame();
                    scene.Keys = [];
                    Assert.Equal(1, scene.SelectionCount); // The first Escape keeps it.
                    break;
                case Interruption.Undo:
                    Assert.True(scene.History.Undo());
                    break;
                case Interruption.Redo:
                    Assert.True(scene.History.Redo());
                    break;
                case Interruption.OtherCommand:
                    scene.History.Execute(scene.HistoryContext, new EditorDelegateCommand("Other", () => { }, () => { }));
                    otherExecuted = true;
                    break;
                case Interruption.Suspension:
                    scene.History.IsSuspended = true;
                    scene.History.IsSuspended = false;
                    break;
                case Interruption.Play:
                    var copied = Matrix.Identity;
                    Assert.True(Lifecycle(scene).TryStartPlay(() => true, () => copied = scene.Top.WorldMatrixWithScale));
                    Assert.Equal(initial[0], copied);
                    break;
                case Interruption.Save:
                    Assert.True(Lifecycle(scene).TrySaveAssets());
                    break;
                case Interruption.ReleasedOutsideTheView:
                    scene.ReceivesInput = false;
                    scene.Release();
                    scene.ReceivesInput = true;
                    break;
                case Interruption.ModalWindow:
                    scene.ReceivesInput = false;
                    scene.IsKeyboardFocused = false;
                    scene.Frame();
                    scene.ReceivesInput = true;
                    scene.IsKeyboardFocused = true;
                    break;
                case Interruption.SelectionCleared:
                    scene.Controller.SetSelectedTransformable(null, null!);
                    break;
                case Interruption.CameraPilot:
                    scene.Controller.IsSuspended = true;
                    scene.Controller.IsSuspended = false;
                    break;
                case Interruption.RemoteCommand:
                    Assert.Equal(initial[0], Call("test.write", readOnly: false, () => scene.Top.WorldMatrixWithScale));
                    break;
                case Interruption.RemoteUndo:
                    // The command itself cancels the edit, and then undoes nothing: the dispatcher must leave that to it.
                    Call("history.undo", readOnly: false, () =>
                    {
                        Assert.True(scene.History.HasInteractiveEdit);
                        Assert.True(scene.History.CancelInteractiveEdit());
                        return Matrix.Identity;
                    });
                    break;
            }

            Assert.Equal(initial, scene.ReadWorlds());
            scene.MoveBy(40f, 10f);
            Assert.Equal(initial, scene.ReadWorlds());
            scene.Release();
            Assert.Equal(initial, scene.ReadWorlds());
            Assert.False(scene.History.HasInteractiveEdit);
            if (otherExecuted)
            {
                Assert.Equal("Other", scene.History.UndoDescription);
                Assert.True(scene.History.Undo());
            }

            Assert.False(scene.History.CanUndo);
        });

    [GpuFact]
    public void APointerThatLeavesTheViewAndComesBack_KeepsTheDrag()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Drag();
            var dragged = scene.ReadWorlds();

            scene.ReceivesInput = false;
            scene.Frame();
            scene.Frame();
            Assert.Equal(dragged, scene.ReadWorlds());
            Assert.True(scene.History.HasInteractiveEdit);

            scene.ReceivesInput = true;
            scene.MoveBy(20f, 0f);
            Assert.NotEqual(dragged[0], scene.ReadWorlds()[0]);
            scene.Release();

            Assert.Equal("Move Entity", scene.History.UndoDescription);
            Assert.True(scene.History.Undo());
            Assert.Equal(initial, scene.ReadWorlds());
        });

    [GpuFact]
    public void ChangingTheSpaceDuringADrag_MovesNothingWhileThePointerRests()
        => Run(GizmoMode.Translate, scene =>
        {
            scene.Drag();
            var reached = scene.ReadWorlds();

            scene.Controller.ActiveSpace = TransformSpace.Local;
            scene.Frame();
            scene.Frame();

            Assert.Equal(reached, scene.ReadWorlds());
        });

    [GpuFact]
    public void ChangingTheSelectionDuringADrag_MovesNothingWhileThePointerRests()
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(GizmoMode.Translate, "1", GizmoParentChildGpuTests.Layout.Siblings);
            scene.Drag();
            var other = scene.Component(2).WorldMatrixWithScale;

            scene.Controller.RestoreSelection([scene.Component(2)]);
            scene.Frame();
            var reached = scene.ReadWorlds();
            scene.Frame();
            scene.Frame();

            Assert.Equal(reached, scene.ReadWorlds());
            Assert.Equal(other, scene.Component(2).WorldMatrixWithScale);
        });

    [GpuTheory]
    [InlineData("10", GizmoParentChildGpuTests.Layout.Chain)]
    [InlineData("012", GizmoParentChildGpuTests.Layout.Chain)]
    [InlineData("12", GizmoParentChildGpuTests.Layout.Siblings)]
    [InlineData("10", GizmoParentChildGpuTests.Layout.Components)]
    public void ACancelledDragOfSeveralComponents_GivesBackEveryPose(string order, GizmoParentChildGpuTests.Layout layout)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(GizmoMode.Rotate, order, layout);
            var initial = scene.ReadWorlds();
            scene.Drag();
            Assert.NotEqual(initial, scene.ReadWorlds());

            scene.Keys = [Keys.Escape];
            scene.Frame();
            scene.Release();

            Assert.Equal(initial, scene.ReadWorlds());
            Assert.False(scene.History.CanUndo);
        });

    [GpuFact]
    public void ARefusedRemoteCommand_LeavesTheDragGoing()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Drag();
            var dragged = scene.ReadWorlds();
            var read = default(Matrix);
            var registry = new RemoteCommandRegistry();
            registry.Register(new RemoteCommand("test.refused", "test", null, readOnly: false, destructive: false, _ =>
            {
                read = scene.Top.WorldMatrixWithScale;
                throw new RemoteArgumentException("refused");
            }));
            var call = new RemoteCall(new RemoteRequest { Id = 1, Method = "test.refused" });

            new RemoteDispatcher(registry, guard: new EditorPointerGestureGuard()).ExecuteNow(call);

            Assert.NotNull(call.Completion.Result.Error);
            Assert.Equal(initial[0], read);
            Assert.Equal(dragged, scene.ReadWorlds());
            scene.Release();
            Assert.Equal("Move Entity", scene.History.UndoDescription);
            Assert.True(scene.History.Undo());
            Assert.Equal(initial, scene.ReadWorlds());
        });

    [GpuFact]
    public void AReadOnlyRemoteCommand_LeavesTheDragGoing()
        => Run(GizmoMode.Translate, scene =>
        {
            scene.Drag();
            var dragged = scene.ReadWorlds()[0];

            Assert.Equal(dragged, Call("test.read", readOnly: true, () => scene.Top.WorldMatrixWithScale));

            scene.Release();
            Assert.Equal("Move Entity", scene.History.UndoDescription);
        });

    [GpuFact]
    public void APressRefusedByASuspendedHistory_MovesNothing()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.History.IsSuspended = true;
            try
            {
                scene.Drag();
                scene.Release();
            }
            finally
            {
                scene.History.IsSuspended = false;
            }

            Assert.Equal(initial, scene.ReadWorlds());
            Assert.False(scene.History.CanUndo);
        });

    private static HandleEditingLifecycle Lifecycle(DragScene scene) => new(scene.History, new PendingSharedAssetEdits());

    // One call through the dispatcher of the remote control: what its handler reads.
    private static Matrix Call(string method, bool readOnly, Func<Matrix> handler)
    {
        var read = default(Matrix);
        var registry = new RemoteCommandRegistry();
        registry.Register(new RemoteCommand(method, method, null, readOnly, destructive: false, call =>
        {
            read = handler();
            call.Succeed(new { });
        }));
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = method });
        new RemoteDispatcher(registry, guard: new EditorPointerGestureGuard()).ExecuteNow(call);
        // A failed assertion of the handler is caught by the dispatcher.
        Assert.Null(call.Completion.Result.Error);
        return read;
    }

    private static void Run(GizmoMode mode, Action<DragScene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(mode, "0");
            test(scene);
        });
}
