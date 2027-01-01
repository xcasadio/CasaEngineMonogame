#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>A handle shown by the view, with the content it belongs to.</summary>
internal readonly record struct ViewportHandleItem(IViewportHandleContent Target, ViewportHandle Handle);

/// <summary>
/// Tells which handle the pointer touches (ADR-0398), in screen space, under the visibility rules of
/// <see cref="Runtime.Overlays.EditorOverlayIconPicker"/>: center in front of the camera and inside the viewport. Pure maths,
/// nothing is allocated.
/// </summary>
internal static class ViewportHandlePicker
{
    /// <summary>A handle is hit when its projected center is closer than this to the pointer.</summary>
    public const float HitRadiusPixels = 10.0f;

    /// <summary>
    /// The index in <paramref name="items"/> of the handle the pointer touches, or -1. The closest to the pointer wins; on a tie,
    /// the closest to the camera.
    /// </summary>
    public static int Pick(
        Vector2 pointer,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        IReadOnlyList<ViewportHandleItem> items)
    {
        int best = -1;
        float bestDistance = HitRadiusPixels * HitRadiusPixels;
        float bestDepth = float.MaxValue;

        for (int index = 0; index < items.Count; index++)
        {
            if (!TryProject(viewport, in view, in projection, items[index].Handle.WorldPosition, out Vector3 projected))
            {
                continue;
            }

            float deltaX = pointer.X - projected.X;
            float deltaY = pointer.Y - projected.Y;
            float distance = deltaX * deltaX + deltaY * deltaY;
            // The depth grows with the distance to the camera in perspective and in orthographic views.
            if (distance < bestDistance || (best >= 0 && distance == bestDistance && projected.Z < bestDepth))
            {
                best = index;
                bestDistance = distance;
                bestDepth = projected.Z;
            }
        }

        return best;
    }

    /// <summary>The position on the viewport and the depth of a world position; false when the handle is not visible.</summary>
    public static bool TryProject(Viewport viewport, in Matrix view, in Matrix projection, Vector3 worldPosition, out Vector3 projected)
    {
        projected = viewport.Project(worldPosition, projection, view, Matrix.Identity);
        return projected.Z >= 0.0f && projected.Z <= 1.0f
            && projected.X >= viewport.X && projected.X <= viewport.X + viewport.Width
            && projected.Y >= viewport.Y && projected.Y <= viewport.Y + viewport.Height;
    }
}
