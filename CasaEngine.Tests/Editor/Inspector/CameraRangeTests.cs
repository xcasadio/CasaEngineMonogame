#nullable enable

using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

public sealed class CameraRangeTests
{
    [Fact]
    public void AnInvertedRange_IsRefused()
    {
        var harness = ContentBrowserViewTestHarness.Create();
        var camera = new PerspectiveCameraComponent { FarPlane = 100f, NearPlane = 1f };
        var inspector = new MGInspector(harness.Window) { Tree = new CameraComponentEditor(harness.Window, camera).BuildTree() };
        var near = InspectorAdoptionAssert.Property<float>(inspector, "Camera/NearPlane");
        var far = InspectorAdoptionAssert.Property<float>(inspector, "Camera/FarPlane");

        Assert.Equal((1f, 100f), (camera.NearPlane, camera.FarPlane));
        Assert.False(near.TrySetValue(100f));
        Assert.False(far.TrySetValue(0.5f));

        Assert.Equal(1f, camera.NearPlane);
        Assert.Equal(100f, camera.FarPlane);
    }
}
