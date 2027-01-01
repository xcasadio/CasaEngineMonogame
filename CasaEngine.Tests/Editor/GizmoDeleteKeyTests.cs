#nullable enable
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>One press of Delete asks for one deletion, whatever the frames it lasts, and only where the viewport allows it.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoDeleteKeyTests
{
    [GpuTheory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ADeleteKeyHeldOverSeveralFrames_AsksForTheDeletionOnce(bool isAllowed, int expected)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new GizmoParentChildGpuTests.Scene(GizmoMode.Translate, "0");
            scene.Controller.AllowDeleteSelection = isAllowed;
            var deletions = 0;
            scene.Controller.DeleteEntitiesRequested += _ => deletions++;

            scene.Keys = [Keys.Delete];
            scene.Frame();
            scene.Frame();
            scene.Frame();

            Assert.Equal(expected, deletions);
        });
}
