using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The motion of the character during one step, in the frame it had at the previous step, whatever the bind transform of the root
/// joint (ADR-0495). To apply it: turn the translation by the orientation of the component, then compose that orientation with the
/// rotation (<c>orientation * Rotation</c>).
/// </summary>
public readonly record struct RootMotionDelta(Vector3 Translation, Quaternion Rotation)
{
    public static RootMotionDelta Identity { get; } = new(Vector3.Zero, Quaternion.Identity);
}