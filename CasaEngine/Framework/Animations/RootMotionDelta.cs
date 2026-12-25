using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The motion of the character during one step, in the frame it had at the previous step, whatever the bind transform of the root
/// joint (ADR-0495). To apply it: turn the translation by the orientation of the component, then compose that orientation with the
/// rotation (<c>orientation * Rotation</c>). A component that does not take the rotation uses <see cref="ModelTranslation"/> instead.
/// </summary>
public readonly record struct RootMotionDelta(Vector3 Translation, Quaternion Rotation)
{
    /// <summary>
    /// The plain difference of the two positions of the root joint, in the frame of the model: the move for a component that does not
    /// turn with the clip (ADR-0495). It is <see cref="Translation"/> unless the source sets it.
    /// </summary>
    public Vector3 ModelTranslation { get; init; } = Translation;

    public static RootMotionDelta Identity { get; } = new(Vector3.Zero, Quaternion.Identity);
}