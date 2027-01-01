using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>Where an asset dropped in the view goes: under the pointer (ADR-0606).</summary>
internal static class EditorDropPlacement
{
    // A grid met farther than this many times the distance to the target of the view, as near its horizon, is out of reach.
    private const float GridReach = 4f;

    // A surface is something the scene shows, so it may be much farther than the grid; beyond this, what is dropped on it
    // would be too small to be seen.
    private const float SurfaceReach = 20f;

    // The gap before an asset of a row, as a part of its width, so that it does not depend on the unit of the world.
    private const float RowGap = 0.1f;

    // The width a row gives to what draws nothing, as a light: a small tile.
    private const float RoomOfTheUndrawn = 32f;

    /// <summary>
    /// In a 3D view: the surface under the pointer, at <paramref name="surfaceDistance"/> along the ray; else the grid, the
    /// plane through the origin across <paramref name="up"/>; else the point of the ray at
    /// <paramref name="referenceDistance"/>. A surface or a grid too far from the camera counts as none.
    /// <paramref name="rests"/> says that the point is on a surface or on the grid, where what is dropped stands.
    /// </summary>
    public static Vector3 InSpace(in Ray ray, float? surfaceDistance, Vector3 up, float referenceDistance, out bool rests)
    {
        rests = true;
        if (surfaceDistance is { } surface && surface <= referenceDistance * SurfaceReach)
        {
            return ray.Position + ray.Direction * surface;
        }

        var closing = Vector3.Dot(ray.Direction, up);
        if (Math.Abs(closing) > 1e-4f)
        {
            var distance = -Vector3.Dot(ray.Position, up) / closing;
            if (distance > 0f && distance <= referenceDistance * GridReach)
            {
                return ray.Position + ray.Direction * distance;
            }
        }

        rests = false;
        return ray.Position + ray.Direction * referenceDistance;
    }

    /// <summary>
    /// Where the origin of what stands on the point <paramref name="position"/> goes, so that the bottom of
    /// <paramref name="bounds"/>, its box when its origin is at <paramref name="position"/>, is at the height of that point.
    /// <paramref name="up"/> is a positive axis of the world.
    /// </summary>
    public static Vector3 Standing(Vector3 position, in BoundingBox bounds, Vector3 up)
        => position + up * Vector3.Dot(position - bounds.Min, up);

    /// <summary>
    /// In a 2D view, several assets dropped together form a row along X: where the next one goes, its origin being at
    /// <paramref name="position"/> with <paramref name="bounds"/> around it. The first one, <paramref name="right"/> null,
    /// stays there. <paramref name="right"/> is left at the right edge of what is placed.
    /// </summary>
    public static Vector3 InRow(Vector3 position, BoundingBox? bounds, ref float? right)
    {
        float left = bounds?.Min.X ?? position.X - RoomOfTheUndrawn * 0.5f;
        float end = bounds?.Max.X ?? position.X + RoomOfTheUndrawn * 0.5f;
        if (right is { } edge)
        {
            float shift = edge + (end - left) * RowGap - left;
            position.X += shift;
            end += shift;
        }

        right = end;
        return position;
    }

    /// <summary>
    /// Where a point of a path goes, clicked in a preview (ADR-0638). With <paramref name="inPlane"/>, a front 2D view, the plane
    /// of <paramref name="depth"/>. Else the surface or the grid of <see cref="InSpace"/>, the entity whose origin is
    /// <paramref name="origin"/> and box <paramref name="bounds"/> standing on it; false when neither is in reach.
    /// </summary>
    public static bool OnGround(
        in Ray ray, bool inPlane, float depth, float? surfaceDistance, Vector3 up, float referenceDistance,
        Vector3 origin, BoundingBox? bounds, out Vector3 point)
    {
        if (inPlane)
        {
            point = InPlane(in ray, depth);
            return true;
        }

        point = InSpace(in ray, surfaceDistance, up, referenceDistance, out bool rests);
        if (rests && bounds is { } box)
        {
            Vector3 shift = point - origin;
            var moved = new BoundingBox(box.Min + shift, box.Max + shift);
            point = Standing(point, in moved, up);
        }

        return rests;
    }

    /// <summary>In a 2D view: the point under the pointer in the plane of <paramref name="depth"/>.</summary>
    public static Vector3 InPlane(in Ray ray, float depth)
    {
        // A 2D view looks along Z: the pointer gives X and Y whatever the depth.
        var distance = Math.Abs(ray.Direction.Z) > 1e-4f ? (depth - ray.Position.Z) / ray.Direction.Z : 0f;
        var point = ray.Position + ray.Direction * distance;
        return new Vector3(point.X, point.Y, depth);
    }
}
