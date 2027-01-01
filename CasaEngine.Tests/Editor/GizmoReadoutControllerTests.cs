#nullable enable
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using DragScene = CasaEngine.Tests.Editor.GizmoParentChildGpuTests.Scene;

namespace CasaEngine.Tests.Editor;

/// <summary>When the controller of a view shows the label of a gesture (D5).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoReadoutControllerTests
{
    private static readonly Vector2 Label = new(80f, 30f);
    private static readonly Vector2 ViewSize = new(800f, 600f);

    private static bool Shows(EditorViewportGizmoController controller, out string text)
        => controller.TryPlaceReadout(Label, ViewSize, out text, out _);

    private static void Run(System.Action<DragScene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(GizmoMode.Translate, "0");
            test(scene);
        });

    [GpuFact]
    public void AGesture_ShowsItsText_InItsViewOnly_UntilTheRelease()
        => Run(scene =>
        {
            Assert.False(Shows(scene.Controller, out _));

            scene.Drag();

            Assert.True(Shows(scene.Controller, out string text));
            Assert.StartsWith("+", text);
            using var other = new EditorViewportGizmoController(GizmoParentChildGpuTests.Scene.CreateRuntime(GpuDeviceHost.Instance));
            Assert.False(Shows(other, out _));

            scene.Release();
            Assert.False(Shows(scene.Controller, out _));
        });

    [GpuFact]
    public void Escape_RemovesTheText()
        => Run(scene =>
        {
            scene.Drag();

            scene.Keys = [Keys.Escape];
            scene.Frame();

            Assert.False(Shows(scene.Controller, out _));
        });

    [GpuFact]
    public void AGesturePausedIn2d_KeepsTheText()
        => Run(scene =>
        {
            scene.Controller.ConstrainToXYPlane = true;
            scene.Drag();

            scene.ReceivesInput = false;
            scene.Frame();

            Assert.True(Shows(scene.Controller, out _));
        });
}
