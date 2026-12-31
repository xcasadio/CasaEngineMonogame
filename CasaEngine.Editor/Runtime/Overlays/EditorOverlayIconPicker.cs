using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Tells which camera or light icon a click on the viewport touches (docs/tasks/editor-camera-gizmo-tasks.md, P2).
/// Pure maths, no graphics object: the icon is hit when the pointer is closer than <see cref="HitRadiusPixels"/> to
/// its projected center, under the visibility rules of the renderers that draw it (in front of the camera, center
/// inside the viewport). Nothing is allocated.
/// </summary>
public static class EditorOverlayIconPicker
{
    /// <summary>Half the size of a drawn icon (<see cref="EditorCameraBillboardOverlayRenderer.IconSizePixels"/>).</summary>
    public const float HitRadiusPixels = EditorCameraBillboardOverlayRenderer.IconSizePixels / 2.0f;

    /// <summary>
    /// True when the pointer touches the icon centered on <paramref name="iconPosition"/>. On a hit,
    /// <paramref name="distanceToViewSquared"/> is the squared distance from <paramref name="viewPosition"/> to the icon,
    /// to rank several hits.
    /// </summary>
    public static bool IsHit(
        Vector2 pointer,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        Vector3 viewPosition,
        Vector3 iconPosition,
        out float distanceToViewSquared)
    {
        distanceToViewSquared = 0.0f;

        // Same tests as the billboard renderers: depth in [0, 1], center inside the viewport.
        Vector3 projected = viewport.Project(iconPosition, projection, view, Matrix.Identity);
        if (projected.Z < 0.0f || projected.Z > 1.0f)
        {
            return false;
        }

        if (projected.X < viewport.X || projected.X > viewport.X + viewport.Width
            || projected.Y < viewport.Y || projected.Y > viewport.Y + viewport.Height)
        {
            return false;
        }

        float deltaX = pointer.X - projected.X;
        float deltaY = pointer.Y - projected.Y;
        if (deltaX * deltaX + deltaY * deltaY >= HitRadiusPixels * HitRadiusPixels)
        {
            return false;
        }

        distanceToViewSquared = Vector3.DistanceSquared(viewPosition, iconPosition);
        return true;
    }

    /// <summary>
    /// The entity owning the icon the pointer touches, or null. Among several icons the one closest to the view wins
    /// (the first of the cameras, then of the lights, on a tie). A list may be null: its icons are not drawn.
    /// </summary>
    public static Entity Pick(
        Vector2 pointer,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        Vector3 viewPosition,
        IReadOnlyList<EditorCameraOverlayItem> cameras,
        IReadOnlyList<EditorLightOverlayItem> lights)
    {
        Entity best = null;
        float bestDistance = float.MaxValue;

        if (cameras != null)
        {
            for (int index = 0; index < cameras.Count; index++)
            {
                EditorCameraOverlayItem item = cameras[index];
                if (IsHit(pointer, viewport, in view, in projection, viewPosition, item.Position, out float distance)
                    && distance < bestDistance)
                {
                    best = item.Owner;
                    bestDistance = distance;
                }
            }
        }

        if (lights != null)
        {
            for (int index = 0; index < lights.Count; index++)
            {
                EditorLightOverlayItem item = lights[index];
                if (IsHit(pointer, viewport, in view, in projection, viewPosition, item.Position, out float distance)
                    && distance < bestDistance)
                {
                    best = item.Owner;
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Fills <paramref name="owners"/> with the entities of every icon the pointer touches, the closest to the view first
    /// (the cameras, then the lights, on a tie).
    /// </summary>
    internal static void PickAll(
        Vector2 pointer,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        Vector3 viewPosition,
        IReadOnlyList<EditorCameraOverlayItem> cameras,
        IReadOnlyList<EditorLightOverlayItem> lights,
        List<Entity> owners)
    {
        owners.Clear();
        var distances = new List<float>();

        if (cameras != null)
        {
            for (int index = 0; index < cameras.Count; index++)
            {
                if (IsHit(pointer, viewport, in view, in projection, viewPosition, cameras[index].Position, out float distance))
                {
                    Insert(owners, distances, cameras[index].Owner, distance);
                }
            }
        }

        if (lights != null)
        {
            for (int index = 0; index < lights.Count; index++)
            {
                if (IsHit(pointer, viewport, in view, in projection, viewPosition, lights[index].Position, out float distance))
                {
                    Insert(owners, distances, lights[index].Owner, distance);
                }
            }
        }
    }

    private static void Insert(List<Entity> owners, List<float> distances, Entity owner, float distance)
    {
        int at = distances.Count;
        while (at > 0 && distances[at - 1] > distance)
        {
            at--;
        }

        distances.Insert(at, distance);
        owners.Insert(at, owner);
    }
}
