#nullable enable
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0428 seen from the editor gizmo: a rotation of a component placed under turned and scaled parents turns it in world
/// space, about the axis of the handle, and undoing it gives back its local orientation.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoNestedComponentRotationTests
{
    private const float Tolerance = 1e-4f;

    [GpuTheory]
    [InlineData(GizmoParentChildGpuTests.Layout.Components)]
    [InlineData(GizmoParentChildGpuTests.Layout.Chain)]
    public void ARotationOfANestedComponent_TurnsItAboutTheWorldAxis_AndUndoGivesBackItsLocalOrientation(
        GizmoParentChildGpuTests.Layout layout)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new GizmoParentChildGpuTests.Scene(GizmoMode.Rotate, "1", layout);
            var component = scene.Component(1);
            var localBefore = component.LocalOrientation;
            var before = component.WorldMatrixNoScale;

            scene.Drag();
            scene.Release();

            var after = component.WorldMatrixNoScale;
            var turned = 0f;
            foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
            {
                var start = Vector3.TransformNormal(axis, before);
                var end = Vector3.TransformNormal(axis, after);
                // A turn about the world X axis keeps the part along it.
                Assert.InRange(end.X - start.X, -Tolerance, Tolerance);
                turned += Vector3.Distance(start, end);
            }

            Assert.True(turned > 0.1f, $"The component did not turn: {turned}.");
            Assert.True(Vector3.Distance(before.Translation, after.Translation) < Tolerance, "The component left its place.");

            Assert.True(scene.History.Undo());
            var restored = component.LocalOrientation;
            Assert.True(MathF.Abs(Quaternion.Dot(localBefore, restored)) > 1f - 1e-6f, $"Expected {localBefore}, got {restored}.");
        });
}
