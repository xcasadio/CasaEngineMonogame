using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>How a mesh element of an effect faces the camera of each view that draws it (ADR-0412).</summary>
public enum CameraFacingMode
{
    /// <summary>The element keeps its own orientation: the default.</summary>
    None,

    /// <summary>The orientation of the camera, the same for every element of the view (<see cref="CameraFacing.PlaneOrientation"/>).</summary>
    CameraPlane,

    /// <summary>Turned towards the eye, its top as close as possible to that of the camera (<see cref="CameraFacing.PositionOrientation"/>).</summary>
    CameraPosition,

    /// <summary>Turned towards the eye about the up of the world only (<see cref="CameraFacing.YawOrientation"/>).</summary>
    CameraYaw,
}

/// <summary>
/// The orientation of a model that faces the camera of a view, and the size of a view at a distance (ADR-0412): one law, shared
/// by the mesh elements of an effect and by the particles drawn as meshes. The model takes the orientation of the camera: its
/// forward (<see cref="Vector3.Forward"/>, −Z) goes along the gaze, so its +Z side looks at the camera, and its +Y follows the up
/// of the camera. Computed from the matrices of the drawn view, so each view of a frame has its own. Pure functions: they
/// allocate nothing and never give a value that is not finite.
/// </summary>
public static class CameraFacing
{
    // Below this squared length (metres), a direction is not usable: the eye is on the element, or right above it.
    private const float DegenerateLengthSquared = 1e-10f;

    /// <summary>
    /// The orientation of the camera itself, the same for every model of the view: the axes a billboard particle is drawn with.
    /// </summary>
    /// <param name="view">The view matrix of the drawn view (<see cref="RenderFrame.View"/>).</param>
    public static Quaternion PlaneOrientation(in Matrix view)
        => FromAxes(CameraUp(view), CameraBackward(view), Vector3.UnitX);

    /// <summary>
    /// The orientation whose +Z goes from <paramref name="position"/> to the eye, with its +Y as close as possible to the up of
    /// the camera. <see cref="PlaneOrientation"/> when the eye is on the position.
    /// </summary>
    /// <param name="view">The view matrix of the drawn view.</param>
    /// <param name="cameraPosition">The eye of the drawn view (<see cref="RenderFrame.CameraPosition"/>).</param>
    /// <param name="position">The origin of the model.</param>
    public static Quaternion PositionOrientation(in Matrix view, Vector3 cameraPosition, Vector3 position)
    {
        Vector3 toEye = cameraPosition - position;
        return IsUsable(toEye)
            ? FromAxes(CameraUp(view), toEye, CameraRight(view))
            : PlaneOrientation(view);
    }

    /// <summary>
    /// The orientation that turns only about <paramref name="up"/>: +Y is the up of the world and +Z goes towards the eye, on the
    /// horizontal. When the eye is right above or below the position, the heading of the camera is taken instead.
    /// </summary>
    /// <param name="view">The view matrix of the drawn view.</param>
    /// <param name="cameraPosition">The eye of the drawn view.</param>
    /// <param name="position">The origin of the model.</param>
    /// <param name="up">The up of the world, a unit vector, Y or not.</param>
    public static Quaternion YawOrientation(in Matrix view, Vector3 cameraPosition, Vector3 position, Vector3 up)
    {
        Vector3 backward = Flatten(cameraPosition - position, up);
        if (!IsUsable(backward))
        {
            Vector3 cameraBackward = CameraBackward(view);
            backward = Flatten(cameraBackward, up);
            if (!IsUsable(backward))
            {
                // The camera looks straight down or up: the top of its image gives the heading.
                backward = Flatten(CameraUp(view), up) * (Vector3.Dot(cameraBackward, up) >= 0f ? -1f : 1f);
            }
        }

        return FromAxes(up, backward, CameraRight(view));
    }

    /// <summary>
    /// The width (X) and height (Y) of the view, in metres, at <paramref name="distance"/> metres in front of the camera along
    /// its axis, for a perspective or an orthographic projection.
    /// </summary>
    public static Vector2 ViewSize(in Matrix projection, float distance)
    {
        // The clip w at that distance: the distance itself in perspective, 1 in orthographic. The image spans 2 w in clip space.
        float w = projection.M44 - distance * projection.M34;
        return new Vector2(2f * w / projection.M11, 2f * w / projection.M22);
    }

    private static Vector3 CameraRight(in Matrix view) => new(view.M11, view.M21, view.M31);

    private static Vector3 CameraUp(in Matrix view) => new(view.M12, view.M22, view.M32);

    private static Vector3 CameraBackward(in Matrix view) => new(view.M13, view.M23, view.M33);

    private static Vector3 Flatten(Vector3 direction, Vector3 up) => direction - up * Vector3.Dot(direction, up);

    // A NaN compares false.
    private static bool IsUsable(Vector3 direction)
        => direction.LengthSquared() > DegenerateLengthSquared && float.IsFinite(direction.LengthSquared());

    /// <summary>
    /// The rotation whose +Z is <paramref name="backward"/> and whose +Y is as close as possible to <paramref name="up"/>;
    /// <paramref name="fallbackRight"/> gives the +X when the two are parallel. The identity when no direction is usable.
    /// </summary>
    internal static Quaternion FromAxes(Vector3 up, Vector3 backward, Vector3 fallbackRight)
    {
        if (!IsUsable(backward))
        {
            return Quaternion.Identity;
        }

        backward.Normalize();
        Vector3 right = Vector3.Cross(up, backward);
        if (!IsUsable(right))
        {
            right = Flatten(fallbackRight, backward);
            if (!IsUsable(right))
            {
                return Quaternion.Identity;
            }
        }

        right.Normalize();
        Matrix axes = Matrix.Identity;
        axes.Right = right;
        axes.Up = Vector3.Cross(backward, right);
        axes.Backward = backward;
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(axes));
    }
}
