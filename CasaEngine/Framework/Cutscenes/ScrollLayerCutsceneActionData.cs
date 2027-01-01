using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Changes how fast the parallax layer of a named entity scrolls (ADR-0612), then lets the sequence go on in the same update: the
/// speed changes with the elapsed time of the world, in the entity's update, and the layer keeps it after the cutscene. The
/// entity must have a ParallaxLayerComponent. Replaces a change in progress.
/// </summary>
public sealed class ScrollLayerCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.ScrollLayer;

    /// <summary>The entity's name. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The speed to reach, in world units per second. Null when the file does not say, which the validator refuses.</summary>
    public Vector2? Speed { get; set; }

    /// <summary>Seconds the speed takes to change, at least 0; 0, the default, changes it at once.</summary>
    public float Duration { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
