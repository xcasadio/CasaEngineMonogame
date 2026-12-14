namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Turns an entity toward another one, about the vertical axis of the world only (ADR-0303). Both entities are
/// resolved when the action starts, by name or by <c>$role</c>. The entity turns so that its forward axis, plus
/// <see cref="YawOffsetDegrees"/>, points at the position of <see cref="TowardName"/> projected on the horizontal plane.
/// It takes the shortest way, in <see cref="Seconds"/> of the play clock, and the final orientation is exact.
/// </summary>
public sealed class FaceEntityCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.FaceEntity;

    /// <summary>The entity that turns: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The entity it turns toward: its name, or <c>$role</c>. Null when the file does not say, which the validator refuses.</summary>
    public string TowardName { get; set; }

    /// <summary>Seconds of the play clock the turn lasts; 0 (default) turns at once.</summary>
    public float Seconds { get; set; }

    /// <summary>
    /// Degrees added to the turn about the vertical axis, counter-clockwise seen from above (right-hand rule), for a model whose
    /// front is not its forward axis. 0 by default.
    /// </summary>
    public float YawOffsetDegrees { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
