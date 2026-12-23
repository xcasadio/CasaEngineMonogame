using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Which direction of a <see cref="DirectionalAnimation2dData"/> a view shows. Pure: the result depends on the pose of the entity
/// and of the camera only, so every view of the same image has its own answer.
/// </summary>
internal static class DirectionalSpriteView
{
    private const float VerticalEpsilonSquared = 1e-10f;

    /// <summary>
    /// The angle in degrees, in [0, 360[, around <paramref name="verticalAxis"/> from the forward of the entity (local -Z) to the
    /// viewer, both laid on the horizontal. 0 is a viewer in front, 90 a viewer on the left of the entity (right-hand rule). The
    /// viewer is the position of a perspective camera, and the reverse of the look direction of an orthographic one.
    /// </summary>
    /// <param name="pose">World rotation of the entity, without scale; its translation is not read.</param>
    /// <param name="position">World position of the entity.</param>
    /// <param name="view">The camera of the view being drawn.</param>
    /// <param name="projection">Projection of that camera.</param>
    /// <param name="verticalAxis">Vertical axis of the world, unit length.</param>
    public static float ComputeAngleDegrees(in Matrix pose, Vector3 position, in ViewBasis view, in Matrix projection, Vector3 verticalAxis)
    {
        var toViewer = projection.M44 == 0f ? view.Position - position : view.Backward;
        var viewerDirection = view.GetHorizontalDirection(toViewer, verticalAxis);
        var forward = GetHorizontalForward(in pose, verticalAxis);
        var sine = Vector3.Dot(Vector3.Cross(forward, viewerDirection), verticalAxis);
        var cosine = Vector3.Dot(forward, viewerDirection);
        return DirectionalAnimation2dAngles.Normalize(MathHelper.ToDegrees(MathF.Atan2(sine, cosine)));
    }

    /// <summary>
    /// Index of the direction nearest to an angle, the first of the list when two are equally near, -1 for an empty list. Equal
    /// is within <see cref="DirectionalAnimation2dData.AngleToleranceDegrees"/>, which hides the noise of the measured angle.
    /// </summary>
    public static int SelectDirection(List<DirectionalAnimation2dDirection> directions, float angleDegrees)
    {
        var nearestIndex = -1;
        var nearestDistance = float.MaxValue;
        for (var index = 0; index < directions.Count; index++)
        {
            var distance = DirectionalAnimation2dAngles.Distance(directions[index].AngleDegrees, angleDegrees);
            if (nearestIndex < 0 || distance < nearestDistance - DirectionalAnimation2dData.AngleToleranceDegrees)
            {
                nearestIndex = index;
                nearestDistance = distance;
            }
        }

        return nearestIndex;
    }

    //  An entity that looks straight up or down faces where its top points, or away from it: the limit of a pose that tips to
    //  the vertical.
    private static Vector3 GetHorizontalForward(in Matrix pose, Vector3 verticalAxis)
    {
        var forward = pose.Forward;
        var vertical = Vector3.Dot(forward, verticalAxis);
        var horizontal = forward - verticalAxis * vertical;
        if (horizontal.LengthSquared() > VerticalEpsilonSquared)
        {
            return horizontal;
        }

        var up = vertical > 0f ? -pose.Up : pose.Up;
        return up - verticalAxis * Vector3.Dot(up, verticalAxis);
    }
}
