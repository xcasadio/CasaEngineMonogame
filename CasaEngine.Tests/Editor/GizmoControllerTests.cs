#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using DragScene = CasaEngine.Tests.Editor.GizmoParentChildGpuTests.Scene;

namespace CasaEngine.Tests.Editor;

/// <summary>The gizmo through the controller of a viewport, with a simulated mouse and keyboard.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoControllerTests
{
    private static readonly Vector2 EmptyPlace = new(30f, 570f);

    [GpuTheory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    public void TheSameGesture_GivesTheSamePoseAtThirtyAndAtOneHundredAndFortyFourFramesPerSecond(GizmoMode mode)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            Matrix[] At(int framesPerSecond)
            {
                using var scene = new DragScene(mode, "0");
                scene.UseFrameRate(framesPerSecond);
                scene.Drag();
                scene.Release();
                return scene.ReadWorlds();
            }

            var slow = At(30);
            var fast = At(144);

            for (var element = 0; element < 16; element++)
            {
                Assert.Equal(slow[0][element], fast[0][element], 3);
            }
        });

    [GpuTheory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    public void APressNearTheWorldOrigin_FarFromTheGizmo_MovesNothing(GizmoMode mode)
        => Run(mode, scene =>
        {
            scene.Top.Position = new Vector3(8f, 0f, 0f);
            scene.Frame();
            var initial = scene.ReadWorlds();

            var origin = scene.Seen(new Vector3(0.3f, 0f, 0f));
            scene.Hover(origin);
            Assert.False(scene.Controller.IsHoveringHandle);
            scene.Jump(origin, isLeftDown: true);
            scene.Hover(origin + new Vector2(60f, 30f));
            scene.Release();

            Assert.Equal(initial, scene.ReadWorlds());
            Assert.False(scene.History.CanUndo);
        });

    [GpuFact]
    public void APressRightAfterAFastMoveAwayFromAHandle_MovesNothing()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Drag();
            scene.Jump(scene.Pointer, isLeftDown: false);
            Assert.True(scene.History.Undo());
            var handle = scene.Seen(scene.Top.Position);
            scene.Hover(handle);
            Assert.True(scene.Controller.IsHoveringHandle);

            scene.Jump(EmptyPlace, isLeftDown: true);
            scene.Hover(EmptyPlace + new Vector2(80f, -40f));
            scene.Release();

            Assert.Equal(initial, scene.ReadWorlds());
        });

    [GpuFact]
    public void APointerThatLeftTheViewFromAHandle_HoldsNoHandle()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Hover(scene.Seen(scene.Top.Position));
            Assert.True(scene.Controller.IsHoveringHandle);

            scene.ReceivesInput = false;
            scene.Frame();
            Assert.False(scene.Controller.IsHoveringHandle);

            scene.ReceivesInput = true;
            scene.Jump(EmptyPlace, isLeftDown: true);
            scene.Hover(EmptyPlace + new Vector2(80f, -40f));
            scene.Release();

            Assert.Equal(initial, scene.ReadWorlds());
        });

    [GpuFact]
    public void AModeKeyDuringAGesture_IsIgnored()
        => Run(GizmoMode.Translate, scene =>
        {
            scene.Drag();

            scene.Keys = [Keys.E];
            scene.Frame();
            scene.Keys = [];
            scene.MoveBy(20f, 0f);
            scene.Release();

            Assert.Equal(GizmoMode.Translate, scene.Controller.ActiveMode);
            Assert.Equal("Move Entity", scene.History.UndoDescription);
            Assert.True(scene.History.Undo());
            Assert.False(scene.History.CanUndo);
        });

    [GpuTheory]
    [InlineData(Keys.O)]
    [InlineData(Keys.P)]
    [InlineData(Keys.I)]
    [InlineData(Keys.D4)]
    public void AKeyOfTheGizmoWithControl_ChangesNothing(Keys key)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            Matrix[] Drag(bool pressKey)
            {
                using var scene = new DragScene(GizmoMode.Translate, "01", GizmoParentChildGpuTests.Layout.Components);
                if (pressKey)
                {
                    scene.Keys = [Keys.LeftControl, key];
                    scene.Frame();
                    scene.Keys = [];
                    scene.Frame();
                }

                Assert.Equal(GizmoMode.Translate, scene.Controller.ActiveMode);
                Assert.Equal(TransformSpace.World, scene.Controller.ActiveSpace);
                scene.Drag();
                scene.Release();
                return scene.ReadWorlds();
            }

            Assert.Equal(Drag(pressKey: false), Drag(pressKey: true));
        });

    [GpuFact]
    public void AScaleOfAMirroredObject_PulledPastItsPivot_KeepsItMirrored()
        => Run(GizmoMode.NonUniformScale, scene =>
        {
            scene.Top.LocalScale = new Vector3(-2f, 1.5f, 0.75f);
            scene.Frame();
            scene.Drag();
            var pivot = scene.Seen(scene.Top.Position);

            scene.Hover(pivot - (scene.Pointer - pivot) * 3f);
            scene.Release();

            Assert.InRange(scene.Top.LocalScale.X, -0.1f, -0.001f);
            Assert.Equal(1.5f, scene.Top.LocalScale.Y, 3);
        });

    [GpuFact]
    public void TheRingOfATiltedObjectInA2dView_TurnsItAroundZOnly()
        => Run(GizmoMode.Rotate, scene =>
        {
            scene.Controller.ConstrainToXYPlane = true;
            scene.Controller.ActiveSpace = TransformSpace.Local;
            scene.Frame();
            var before = scene.Top.Orientation;

            // The only ring of a 2D view.
            scene.Drag(GizmoHandle.Z);
            scene.Release();

            var turn = Quaternion.Normalize(scene.Top.Orientation * Quaternion.Inverse(before));
            Assert.True(MathF.Abs(turn.W) < 0.999f, $"The object did not turn: {turn}.");
            Assert.InRange(turn.X, -1e-4f, 1e-4f);
            Assert.InRange(turn.Y, -1e-4f, 1e-4f);
        });

    [GpuFact]
    public void WhileTheViewIsPiloted_TheGizmoHoldsNoHandle()
        => Run(GizmoMode.Translate, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Hover(scene.Seen(scene.Top.Position));

            scene.Controller.IsSuspended = true;
            Assert.False(scene.Controller.IsHoveringHandle);
            scene.Jump(scene.Pointer, isLeftDown: true);
            scene.Hover(scene.Pointer + new Vector2(80f, -40f));
            scene.Release();

            Assert.Equal(initial, scene.ReadWorlds());
        });

    private static void Run(GizmoMode mode, Action<DragScene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(mode, "0");
            test(scene);
        });
}
