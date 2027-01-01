using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The move of one step read from the clips, before the sway of the looping clips is applied to the character (ADR-0618), so that
/// blend nodes and fades can weight it as they weight the poses.
/// </summary>
/// <param name="Move">
/// The move without the sway. Its translation is in the frame the character has without sway, without the correction for a root joint
/// away from the origin, which depends on the final rotation.
/// </param>
/// <param name="SwayBefore">The sway of the pose the step starts from.</param>
/// <param name="Sway">The sway of the pose the step ends on.</param>
internal readonly record struct RootMotionStep(RootMotionDelta Move, Quaternion SwayBefore, Quaternion Sway)
{
    public static RootMotionStep Identity { get; } = new(RootMotionDelta.Identity, Quaternion.Identity, Quaternion.Identity);
}
