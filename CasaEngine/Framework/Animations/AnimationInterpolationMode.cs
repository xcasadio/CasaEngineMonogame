namespace CasaEngine.Framework.Animations;

/// <summary>How an animation track produces a value between two keyframes.</summary>
public enum AnimationInterpolationMode
{
    /// <summary>Blends linearly between the two surrounding keyframes (spherically for rotations).</summary>
    Linear,

    /// <summary>
    /// Holds the value of a keyframe until the next one. A keyframe covers the half-open interval
    /// [its time, the next keyframe time): at the exact time of a keyframe, the value is that keyframe's.
    /// </summary>
    Step,
}
