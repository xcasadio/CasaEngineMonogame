using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The motion of the root joint during one step, in the frame of the model: the translation is the difference of its two positions,
/// and the rotation composes with the orientation of a component as is, whatever the bind rotation of the joint (ADR-0495).
/// </summary>
public readonly record struct RootMotionDelta(Vector3 Translation, Quaternion Rotation)
{
    public static RootMotionDelta Identity { get; } = new(Vector3.Zero, Quaternion.Identity);
}