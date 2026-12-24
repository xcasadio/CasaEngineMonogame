using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// How a drawn view changes the place of an element of an effect (ADR-0412). The logic does not know the camera: the element
/// keeps its pose, and each view corrects the matrix it draws, so that two views of one frame each have their own. Allocates
/// nothing once built.
/// </summary>
internal sealed class ViewPlacement
{
    /// <summary>The way the element faces the camera of the view.</summary>
    public CameraFacingMode Facing { get; init; }

    /// <summary>The up of the world, a unit vector, for <see cref="CameraFacingMode.CameraYaw"/>.</summary>
    public Vector3 Up { get; init; } = Vector3.Up;

    /// <summary>
    /// The matrix to draw in <paramref name="frame"/>: <paramref name="world"/>, that holds the scale and the own rotation of the
    /// element, turned with the camera about <paramref name="origin"/>, the origin of the element in the world.
    /// </summary>
    public Matrix Apply(in Matrix world, Vector3 origin, in RenderFrame frame)
    {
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
}
