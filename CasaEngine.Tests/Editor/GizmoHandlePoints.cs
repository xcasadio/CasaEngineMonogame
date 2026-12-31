#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using GizmoTools;
using Microsoft.Xna.Framework;
using Xunit;
using GizmoState = CasaEngine.Editor.Runtime.TransformGizmos.TransformGizmo;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Where the tests of the viewport put the pointer to hold a handle of the gizmo: a whole pixel that the layout of the gizmo
/// gives to that handle.
/// </summary>
internal static class GizmoHandlePoints
{
    public static Vector2 On(GizmoState gizmo, in GizmoCamera camera, GizmoHandle handle = GizmoHandle.X)
        => On(in camera, gizmo.PivotPosition, gizmo.Axes, gizmo.EffectiveMode, gizmo.Is2d, handle);

    /// <summary>The same for a gizmo placed at <paramref name="pivot"/>.</summary>
    public static Vector2 On(
        in GizmoCamera camera, Vector3 pivot, Quaternion rotation, GizmoMode mode, bool is2d, GizmoHandle handle = GizmoHandle.X)
    {
        var layout = new GizmoLayout();
        layout.Build(in camera, pivot, rotation, mode, is2d);
        Matrix axes = Matrix.CreateFromQuaternion(rotation);
        (Vector3 along, Vector3 first, Vector3 second) = handle switch
        {
            GizmoHandle.X => (axes.Right, axes.Up, axes.Backward),
            GizmoHandle.Y => (axes.Up, axes.Backward, axes.Right),
            _ => (axes.Backward, axes.Right, axes.Up),
        };
        bool isRing = mode == GizmoMode.Rotate;
        Vector2? found = null;
        for (int index = 0; index < 64; index++)
        {
            (float sin, float cos) = MathF.SinCos((index + 0.5f) * MathHelper.TwoPi / 64f);
            Vector3 offset = isRing ? first * cos + second * sin : along * (0.6f + 0.35f * index / 64f);
            if (camera.TryProject(pivot + offset * layout.AxisLength, out Vector2 pixel))
            {
                pixel = new Vector2(MathF.Round(pixel.X), MathF.Round(pixel.Y));
                if (layout.Pick(pixel) == handle && (found == null || isRing && pixel.Y < found.Value.Y))
                {
                    found = pixel;
                }
            }
        }

        Assert.True(found != null, $"No pixel holds the handle {handle}.");
        return found!.Value;
    }
}
