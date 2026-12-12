namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Returns an entity bound to a role to the local pose its root component had when the play started (ADR-0303): the director
/// records that pose, position and orientation relative to the parent, for each role it binds. The entity must be a
/// <c>$role</c>: a plain name has no recorded pose, and the validator refuses it. The return is linear for the position and
/// spherical for the orientation over <see cref="Seconds"/> of the play clock, and the final values are exact. Only the
/// flagged components change.
/// </summary>
public sealed class RestoreTransformCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.RestoreTransform;

    /// <summary>The entity that returns, as <c>$role</c>. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>True (default) returns the position to its recorded value.</summary>
    public bool Position { get; set; } = true;

    /// <summary>True (default) returns the orientation to its recorded value.</summary>
    public bool Rotation { get; set; } = true;

    /// <summary>Seconds of the play clock the return lasts; 0 (default) returns at once.</summary>
    public float Seconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
