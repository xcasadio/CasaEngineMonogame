#nullable enable
using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Where the tests of the viewport put the pointer to hold a handle of the gizmo. The one place that knows how the gizmo
/// lays its handles out: the tests themselves drive it through the controller.
/// </summary>
internal static class GizmoHandlePoints
{
    /// <summary>The size of the gizmo in world units, which grows with the distance of the camera.</summary>
    public static float Scale(Vector3 eye, Vector3 pivot) => Vector3.Distance(eye, pivot) / 25f;

    /// <summary>A world point on the X handle: the arrow of a move, or the end of the axis of the other modes.</summary>
    public static Vector3 OnX(Vector3 eye, Vector3 pivot, bool translate)
        => pivot + (translate ? new Vector3(2.5f, 0.1f, 0.1f) : new Vector3(3f, 0f, 0f)) * Scale(eye, pivot);
}
