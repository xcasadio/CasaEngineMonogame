using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The frame the position offsets of an <c>AnimateTransform</c> are read in (ADR-0437, ADR-0638): the parent transform of the
/// entity, its start pose and the axes of the action. <see cref="ToWorld"/> places an offset as the engine does.
/// </summary>
public readonly record struct AnimateTransformFrame(Matrix Parent, CutsceneStartPose Pose, TransformOffsetAxes Axes)
{
    /// <summary>The world position of the entity for an offset of the position track.</summary>
    public Vector3 ToWorld(Vector3 offset)
    {
        Vector3 local = Pose.LocalPosition
            + (Axes == TransformOffsetAxes.Entity ? Vector3.Transform(offset, Pose.LocalOrientation) : offset);
        return Vector3.Transform(local, Parent);
    }

    /// <summary>The change of the offset that moves the entity by <paramref name="worldDelta"/>; the inverse of <see cref="ToWorld"/>.</summary>
    public Vector3 ToOffsetDelta(Vector3 worldDelta)
    {
        Vector3 local = Vector3.TransformNormal(worldDelta, Matrix.Invert(Parent));
        return Axes == TransformOffsetAxes.Entity ? Vector3.Transform(local, Quaternion.Inverse(Pose.LocalOrientation)) : local;
    }
}
