using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Click on the camera and light icons of the editor viewport (ai-agent/tasks/editor-camera-gizmo-tasks.md, P2).</summary>
public class EditorOverlayIconPickerTests
{
    private static readonly Viewport ViewportOf800x600 = new(0, 0, 800, 600);

    // The view sits at the origin and looks down -Z; an icon on the axis projects to the center of the viewport (400, 300).
    private static readonly Matrix View = Matrix.CreateLookAt(Vector3.Zero, Vector3.Forward, Vector3.Up);
    private static readonly Matrix Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 800.0f / 600.0f, 0.1f, 1000.0f);

    private static readonly Vector2 Center = new(400.0f, 300.0f);

    [Fact]
    public void IconIsHit_WhenThePointerIsTwelvePixelsFromItsCenter()
    {
        var owner = new Entity { Name = "camera" };
        var cameras = new[] { CameraItem(owner, new Vector3(0.0f, 0.0f, -5.0f)) };

        Entity picked = Pick(new Vector2(Center.X + 12.0f, Center.Y), cameras, null);

        Assert.Same(owner, picked);
    }

    [Fact]
    public void IconIsNotHit_WhenThePointerIsFourteenPixelsFromItsCenter()
    {
        var owner = new Entity { Name = "camera" };
        var cameras = new[] { CameraItem(owner, new Vector3(0.0f, 0.0f, -5.0f)) };

        Assert.Null(Pick(new Vector2(Center.X + 14.0f, Center.Y), cameras, null));
        Assert.Null(Pick(new Vector2(Center.X, Center.Y - 14.0f), cameras, null));
    }

    [Fact]
    public void IconIsHit_OnTheDiagonalOnlyWithinTheRadiusAroundItsCenter()
    {
        var owner = new Entity { Name = "camera" };
        var cameras = new[] { CameraItem(owner, new Vector3(0.0f, 0.0f, -5.0f)) };

        // 9 px on each axis is 12.7 px from the center: inside. 10 px is 14.1 px: outside, though inside the drawn square.
        Assert.Same(owner, Pick(new Vector2(Center.X + 9.0f, Center.Y + 9.0f), cameras, null));
        Assert.Null(Pick(new Vector2(Center.X + 10.0f, Center.Y + 10.0f), cameras, null));
    }

    [Fact]
    public void IconBehindTheView_IsNotHit()
    {
        var owner = new Entity { Name = "camera" };
        var cameras = new[] { CameraItem(owner, new Vector3(0.0f, 0.0f, 5.0f)) };

        Assert.Null(Pick(Center, cameras, null));
    }

    [Fact]
    public void IconOutsideTheViewport_IsNotHit()
    {
        var owner = new Entity { Name = "camera" };
        // Far to the right of the view: its projected center is beyond the width of the viewport.
        var cameras = new[] { CameraItem(owner, new Vector3(50.0f, 0.0f, -5.0f)) };

        Assert.Null(Pick(new Vector2(799.0f, Center.Y), cameras, null));
    }

    [Fact]
    public void TwoIcons_TheClosestToTheViewWins()
    {
        var near = new Entity { Name = "near" };
        var far = new Entity { Name = "far" };
        var cameras = new[]
        {
            CameraItem(far, new Vector3(0.0f, 0.0f, -20.0f)),
            CameraItem(near, new Vector3(0.0f, 0.0f, -5.0f)),
        };

        Assert.Same(near, Pick(Center, cameras, null));
    }

    [Fact]
    public void ACameraAndALight_TheClosestToTheViewWinsWhateverTheKind()
    {
        var camera = new Entity { Name = "camera" };
        var light = new Entity { Name = "light" };
        var cameras = new[] { CameraItem(camera, new Vector3(0.0f, 0.0f, -20.0f)) };
        var lights = new[] { LightItem(light, new Vector3(0.0f, 0.0f, -5.0f)) };

        Assert.Same(light, Pick(Center, cameras, lights));

        var farLights = new[] { LightItem(light, new Vector3(0.0f, 0.0f, -30.0f)) };
        Assert.Same(camera, Pick(Center, cameras, farLights));
    }

    [Fact]
    public void ALightIcon_IsHitLikeACameraIcon()
    {
        var light = new Entity { Name = "light" };
        var lights = new[] { LightItem(light, new Vector3(0.0f, 0.0f, -5.0f)) };

        Assert.Same(light, Pick(new Vector2(Center.X, Center.Y + 12.0f), null, lights));
        Assert.Null(Pick(new Vector2(Center.X, Center.Y + 14.0f), null, lights));
    }

    [Fact]
    public void AnIconFartherThanABoxOnTheSameRay_IsStillReportedWithoutLookingAtTheBoxes()
    {
        // The picker knows nothing of the bounds: whatever box a ray hits, a touched icon is reported, and the controller
        // selects it before it asks the gizmo for the bounds test.
        var icon = new Entity { Name = "icon" };
        var cameras = new[] { CameraItem(icon, new Vector3(0.0f, 0.0f, -50.0f)) };

        Assert.Same(icon, Pick(Center, cameras, null));
    }

    [Fact]
    public void NoIconListOrEmptyLists_PickNothing()
    {
        Assert.Null(Pick(Center, null, null));
        Assert.Null(Pick(Center, [], []));
    }

    [Fact]
    public void Pick_DoesNotAllocate()
    {
        var owner = new Entity { Name = "camera" };
        var cameras = new[] { CameraItem(owner, new Vector3(0.0f, 0.0f, -5.0f)) };
        var lights = new[] { LightItem(owner, new Vector3(0.0f, 0.0f, -8.0f)) };

        Pick(Center, cameras, lights);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 1000; index++)
        {
            Pick(Center, cameras, lights);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 1024, $"Pick allocated {allocated} bytes over 1000 calls.");
    }

    private static Entity Pick(
        Vector2 pointer,
        IReadOnlyList<EditorCameraOverlayItem> cameras,
        IReadOnlyList<EditorLightOverlayItem> lights)
    {
        Matrix view = View;
        Matrix projection = Projection;
        return EditorOverlayIconPicker.Pick(pointer, ViewportOf800x600, in view, in projection, Vector3.Zero, cameras, lights);
    }

    private static EditorCameraOverlayItem CameraItem(Entity owner, Vector3 position)
    {
        return new EditorCameraOverlayItem(owner, new PerspectiveCameraComponent(), position, false);
    }

    private static EditorLightOverlayItem LightItem(Entity owner, Vector3 position)
    {
        return new EditorLightOverlayItem(
            owner, null, LightType.Point, position, Vector3.Forward, 10.0f, 0.0f, 0.0f, Color.White, false);
    }
}
