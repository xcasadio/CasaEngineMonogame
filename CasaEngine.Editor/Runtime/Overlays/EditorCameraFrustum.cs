using System;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>What <see cref="EditorCameraFrustum.Compute"/> found to draw for a camera.</summary>
public enum EditorCameraFrustumShape
{
    /// <summary>Nothing to draw: the camera cannot give a frustum (depth range or field of view not valid).</summary>
    None,

    /// <summary>The near plane, the far plane and the four edges between them.</summary>
    Full,

    /// <summary>The near plane and four edges of <see cref="EditorCameraFrustum.OpenEdgeLength"/> units, no far plane.</summary>
    OpenEnded
}

/// <summary>
/// The corners of the frustum of a perspective camera, for the wireframe the editor draws when the camera is selected
/// (docs/tasks/editor-camera-gizmo-tasks.md, P3). Pure: it reads the camera and modifies nothing on it.
/// </summary>
public static class EditorCameraFrustum
{
    /// <summary>Corners written by <see cref="Compute"/>: four on the near plane, then four at the other end of the edges.</summary>
    public const int CornerCount = 8;

    /// <summary>Length of the edges of an open-ended frustum, from the near plane, in world units.</summary>
    public const float OpenEdgeLength = 1000.0f;

    // Corners of the NDC cube, x and y, in the order of the corners written to the array: the same order for the near
    // and the far plane, so that corner i of the near plane is linked to corner i + 4.
    private static readonly Vector2[] NdcCorners =
    [
        new(-1.0f, -1.0f),
        new(1.0f, -1.0f),
        new(1.0f, 1.0f),
        new(-1.0f, 1.0f)
    ];

    /// <summary>
    /// Fills <paramref name="corners"/> (<see cref="CornerCount"/> entries): [0..3] the corners of the near plane,
    /// [4..7] the corners of the far plane for <see cref="EditorCameraFrustumShape.Full"/>, or the ends of the four
    /// edges for <see cref="EditorCameraFrustumShape.OpenEnded"/>.
    /// <para/>
    /// A full frustum comes from the inverse of the view times the projection of the camera itself, applied to the
    /// corners of the NDC cube, so it carries the aspect ratio, the depth range and the picture offset the camera is drawn with.
    /// A camera whose far plane is not finite, or whose viewport has no width or no height (its aspect ratio is not
    /// defined: one is taken), gives an open-ended frustum: the near plane and four edges of
    /// <see cref="OpenEdgeLength"/> units along the rays through its corners.
    /// </summary>
    public static EditorCameraFrustumShape Compute(PerspectiveCameraComponent camera, Vector3[] corners)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(corners);
        if (corners.Length < CornerCount)
        {
            throw new ArgumentException($"The corners array needs {CornerCount} entries.", nameof(corners));
        }

        float near = camera.NearPlane;
        float far = camera.FarPlane;
        if (!CameraComponent.IsValidDepthRange(near, far) || !float.IsFinite(camera.FieldOfView))
        {
            return EditorCameraFrustumShape.None;
        }

        var viewport = camera.Viewport;
        bool hasAspect = viewport.Width > 0 && viewport.Height > 0;
        Matrix view = camera.ViewMatrix;

        if (hasAspect && float.IsFinite(far))
        {
            Matrix viewProjection = view * camera.ProjectionMatrix;
            Matrix inverse = Matrix.Invert(viewProjection);
            for (int index = 0; index < 4; index++)
            {
                if (!Unproject(NdcCorners[index], 0.0f, in inverse, out corners[index])
                    || !Unproject(NdcCorners[index], 1.0f, in inverse, out corners[index + 4]))
                {
                    return EditorCameraFrustumShape.None;
                }
            }

            return EditorCameraFrustumShape.Full;
        }

        // Open-ended: only the near plane matters, so the projection is rebuilt with a finite far plane (an infinite one
        // is not safe in an off-centre projection) and the aspect ratio of the viewport, or 1 without one.
        float aspect = hasAspect ? viewport.AspectRatio : 1.0f;
        Matrix openProjection = CreateNearProjection(camera, aspect, near);
        Matrix openInverse = Matrix.Invert(view * openProjection);
        Vector3 eye = Matrix.Invert(view).Translation;
        for (int index = 0; index < 4; index++)
        {
            if (!Unproject(NdcCorners[index], 0.0f, in openInverse, out Vector3 nearCorner))
            {
                return EditorCameraFrustumShape.None;
            }

            Vector3 direction = nearCorner - eye;
            float length = direction.Length();
            if (length < 1e-12f)
            {
                return EditorCameraFrustumShape.None;
            }

            corners[index] = nearCorner;
            corners[index + 4] = nearCorner + direction * (OpenEdgeLength / length);
        }

        return EditorCameraFrustumShape.OpenEnded;
    }

    /// <summary>
    /// Fills the first four <paramref name="corners"/> with the bounds of the picture the camera follows in
    /// (<see cref="PictureFollowCameraComponent.BoundsMin"/> and <see cref="PictureFollowCameraComponent.BoundsMax"/>, ADR-0609 D8),
    /// at the depth of the followed point, where they can be compared with the scenery. Without a target in front of the camera they
    /// are on the far plane, or <see cref="OpenEdgeLength"/> units away when it is not finite. False without bounds.
    /// </summary>
    public static bool TryComputePictureBounds(PerspectiveCameraComponent camera, Vector3[] corners)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(corners);
        if (corners.Length < 4)
        {
            throw new ArgumentException("The corners array needs 4 entries.", nameof(corners));
        }

        if (camera.Owner?.GetComponent<PictureFollowCameraComponent>() is not { HasBounds: true } follow
            || !ReferenceEquals(camera.Owner.GetComponent<PerspectiveCameraComponent>(), camera)
            || !float.IsFinite(camera.FieldOfView))
        {
            return false;
        }

        Matrix view = camera.ViewMatrix;
        float depth = follow.Target?.RootComponent is { } target
            ? -Vector3.Transform(target.Position + follow.TargetOffset, view).Z
            : 0.0f;
        if (!(depth > 1e-6f) || !float.IsFinite(depth))
        {
            depth = float.IsFinite(camera.FarPlane) ? camera.FarPlane : OpenEdgeLength;
        }

        // The bounds are in heights of the picture from the axis of the camera, y down.
        float height = 2.0f * depth * MathF.Tan(camera.FieldOfView * 0.5f);
        Vector2 min = follow.BoundsMin * height;
        Vector2 max = follow.BoundsMax * height;
        Matrix world = Matrix.Invert(view);
        corners[0] = Vector3.Transform(new Vector3(min.X, -min.Y, -depth), world);
        corners[1] = Vector3.Transform(new Vector3(max.X, -min.Y, -depth), world);
        corners[2] = Vector3.Transform(new Vector3(max.X, -max.Y, -depth), world);
        corners[3] = Vector3.Transform(new Vector3(min.X, -max.Y, -depth), world);
        return true;
    }

    // Same construction as PerspectiveCameraComponent.ComputeProjectionMatrix, with an explicit aspect ratio and a far
    // plane twice the near one.
    // The picture offset and the picture scale apply as there.
    private static Matrix CreateNearProjection(PerspectiveCameraComponent camera, float aspect, float near)
    {
        float far = near * 2.0f;
        Vector2 offset = camera.ShownPictureOffset;
        Vector2 scale = camera.PictureScale;
        if (offset == Vector2.Zero && scale == Vector2.One)
        {
            return Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, aspect, near, far);
        }

        float tan = near * MathF.Tan(camera.FieldOfView * 0.5f);
        float halfHeight = tan / scale.Y;
        float halfWidth = tan * aspect / scale.X;
        float centreX = -offset.X * 2.0f * halfWidth;
        float centreY = offset.Y * 2.0f * halfHeight;
        return Matrix.CreatePerspectiveOffCenter(
            centreX - halfWidth,
            centreX + halfWidth,
            centreY - halfHeight,
            centreY + halfHeight,
            near,
            far);
    }

    private static bool Unproject(Vector2 ndc, float depth, in Matrix inverse, out Vector3 world)
    {
        Vector4 point = Vector4.Transform(new Vector4(ndc.X, ndc.Y, depth, 1.0f), inverse);
        if (!float.IsFinite(point.W) || MathF.Abs(point.W) < 1e-12f)
        {
            world = default;
            return false;
        }

        world = new Vector3(point.X, point.Y, point.Z) / point.W;
        return float.IsFinite(world.X) && float.IsFinite(world.Y) && float.IsFinite(world.Z);
    }
}
