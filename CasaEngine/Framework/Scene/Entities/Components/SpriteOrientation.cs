using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The plane of a sprite that faces the camera of a view (ADR-0391). It is computed when the sprite is drawn, for each view, and
/// written nowhere: the transform of the component does not change.
/// </summary>
internal static class SpriteOrientation
{
    public static bool FacesCamera(SpriteOrientationMode mode)
    {
        return mode is SpriteOrientationMode.FaceCamera or SpriteOrientationMode.FaceCameraUpright;
    }

    /// <summary>
    /// The matrix that takes a point of the sprite (x to the right, y up, z toward the viewer) to the world, for
    /// <see cref="SpriteOrientationMode.FaceCamera"/> and <see cref="SpriteOrientationMode.FaceCameraUpright"/>.
    /// </summary>
    /// <param name="mode">One of the two modes that face the camera.</param>
    /// <param name="position">World position of the origin of the sprite.</param>
    /// <param name="scale">World scale of the sprite, parents included.</param>
    /// <param name="view">The camera of the view being drawn.</param>
    /// <param name="verticalAxis">Vertical axis of the world, unit length.</param>
    public static Matrix ComputeFacingPlane(SpriteOrientationMode mode, Vector3 position, Vector3 scale, in ViewBasis view, Vector3 verticalAxis)
    {
        Vector3 right;
        Vector3 up;
        Vector3 normal;
        switch (mode)
        {
            case SpriteOrientationMode.FaceCamera:
                right = view.Right;
                up = view.Up;
                normal = view.Backward;
                break;

            case SpriteOrientationMode.FaceCameraUpright:
                up = verticalAxis;
                normal = view.GetHorizontalDirection(view.Backward, verticalAxis);
                right = Vector3.Cross(up, normal);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "The mode does not face the camera.");
        }

        right *= scale.X;
        up *= scale.Y;
        normal *= scale.Z;
        return new Matrix(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            normal.X, normal.Y, normal.Z, 0f,
            position.X, position.Y, position.Z, 1f);
    }
}
