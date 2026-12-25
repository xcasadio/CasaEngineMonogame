using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Captures;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// How a drawn view changes the place of an element of an effect (ADR-0412). The logic does not know the camera: the element
/// keeps its pose, and each view corrects the matrix it draws, so that two views of one frame each have their own. Allocates
/// nothing once built.
/// </summary>
internal sealed class ViewPlacement
{
    /// <summary>The way the element faces the camera of the view. <see cref="CameraFacingMode.None"/> with <see cref="Camera"/>.</summary>
    public CameraFacingMode Facing { get; init; }

    /// <summary>The up of the world, a unit vector, for <see cref="CameraFacingMode.CameraYaw"/>.</summary>
    public Vector3 Up { get; init; } = Vector3.Up;

    /// <summary>
    /// The frame of the camera the pose of the element is in: x to the right, y to the top, z towards the eye, from the point at its
    /// distance on the axis of the camera. Null for an element that has its place in the world.
    /// </summary>
    public EffectCameraAnchorData Camera { get; init; }

    /// <summary>True for an element whose pose is in the frame of <see cref="Image"/> (ADR-0413).</summary>
    public bool IsOnImage { get; init; }

    /// <summary>
    /// The captured image whose frame the pose of the element is in: x to the right, y to the top, z towards the eye that took it, from the
    /// centre of its rectangle. The frame stays in the world where the image was last taken, the same for every view.
    /// </summary>
    public SceneCapture Image { get; set; }

    /// <summary>False while the element has no place: the image it is on was not taken, or is not shown.</summary>
    public bool IsPlaced => !IsOnImage || Image?.Texture != null;

    /// <summary>
    /// The matrix to draw in <paramref name="frame"/>: <paramref name="world"/>, that holds the scale and the own rotation of the
    /// element, turned with the camera about <paramref name="origin"/>, the origin of the element in the world; or brought from the
    /// frame of the camera, or of the image, to the world.
    /// </summary>
    public Matrix Apply(in Matrix world, Vector3 origin, in RenderFrame frame)
    {
        if (IsOnImage)
        {
            return Image?.Shot is { } shot ? world * shot.Frame : world;
        }

        if (Camera != null)
        {
            return FromCameraFrame(world, Camera, frame);
        }

        Quaternion orientation = Facing switch
        {
            CameraFacingMode.CameraPlane => CameraFacing.PlaneOrientation(frame.View),
            CameraFacingMode.CameraPosition => CameraFacing.PositionOrientation(frame.View, frame.CameraPosition, origin),
            CameraFacingMode.CameraYaw => CameraFacing.YawOrientation(frame.View, frame.CameraPosition, origin, Up),
            _ => Quaternion.Identity,
        };

        // About the origin and not through a product of translations, that would lose digits far from the origin of the world.
        Matrix placed = world;
        placed.Translation = world.Translation - origin;
        placed *= Matrix.CreateFromQuaternion(orientation);
        placed.Translation += origin;
        return placed;
    }

    private static Matrix FromCameraFrame(in Matrix pose, EffectCameraAnchorData camera, in RenderFrame frame)
    {
        Matrix placed = pose;
        if (camera.Unit != EffectCameraUnit.Meters)
        {
            Vector2 view = CameraFacing.ViewSize(frame.Projection, camera.Distance);
            placed *= Matrix.CreateScale(camera.Unit == EffectCameraUnit.View ? view.X : view.Y, view.Y, view.Y);
        }

        Vector3 inView = placed.Translation;
        inView.Z -= camera.Distance;

        // The inverse of the view, a rigid transform: its axes are the columns of the view.
        Matrix cameraView = frame.View;
        Matrix toWorld = Matrix.Identity;
        toWorld.Right = new Vector3(cameraView.M11, cameraView.M21, cameraView.M31);
        toWorld.Up = new Vector3(cameraView.M12, cameraView.M22, cameraView.M32);
        toWorld.Backward = new Vector3(cameraView.M13, cameraView.M23, cameraView.M33);
        placed.Translation = inView - cameraView.Translation;
        return placed * toWorld;
    }
}
