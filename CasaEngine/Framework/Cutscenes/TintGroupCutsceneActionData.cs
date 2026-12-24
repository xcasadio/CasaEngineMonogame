using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>How a cutscene action goes from the value it starts at to its target.</summary>
public enum CutsceneRampInterpolation
{
    /// <summary>At a constant speed.</summary>
    Linear,

    /// <summary>Slow at both ends (<see cref="CameraShotBlend.EaseWeight"/>).</summary>
    Ease,

    /// <summary>Constant acceleration from rest, as <see cref="Effects.EffectTrackInterpolation.Accelerate"/>.</summary>
    Accelerate,

    /// <summary>Constant deceleration to rest, as <see cref="Effects.EffectTrackInterpolation.Decelerate"/>.</summary>
    Decelerate,
}

/// <summary>
/// Brings the tint of a render group of the world to a colour, an amount, or both (ADR-0436 D7), over <see cref="Seconds"/> of the
/// play clock; the final values are exact. A play has one tint per group: an action starts from the value the play reached, so a
/// new target in the middle of a ramp does not jump, and a later action takes over only the properties it gives. At the first
/// action of the play on a group the amount starts at 0 and the colour takes its target at once, so that action needs a colour.
/// The tint leaves the group when the play ends, however it ends.
/// </summary>
public sealed class TintGroupCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.TintGroup;

    /// <summary>The name of the render group, compared exactly. Null when the file does not say, which the validator refuses.</summary>
    public string Group { get; set; }

    /// <summary>The colour to reach, a display colour, each component 0 or more. Null, which the file may leave out, keeps the colour.</summary>
    public Vector3? Color { get; set; }

    /// <summary>The amount to reach, from 0 (no effect) to 1. Null, which the file may leave out, keeps the amount.</summary>
    public float? Amount { get; set; }

    /// <summary>Seconds of the play clock the ramp lasts; 0 (default) applies the target at once.</summary>
    public float Seconds { get; set; }

    /// <summary>How the ramp goes to its target.</summary>
    public CutsceneRampInterpolation Interpolation { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
