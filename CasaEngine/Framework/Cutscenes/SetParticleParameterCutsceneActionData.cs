namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Brings a number parameter of the particle component of an entity from its value at the start to <see cref="Value"/> over
/// <see cref="Duration"/> seconds of the play clock (ADR-0657). The entity has exactly one particle component. A play that
/// ends before the time is over, which is how a game skips a cutscene, gives the parameter <see cref="Value"/> at once. The
/// value stays after the cutscene.
/// </summary>
public sealed class SetParticleParameterCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.SetParticleParameter;

    /// <summary>The entity that holds the particles: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The name of the parameter of the effect. Null when the file does not say, which the validator refuses.</summary>
    public string Parameter { get; set; }

    /// <summary>The value the parameter ends at. Null when the file does not say, which the validator refuses.</summary>
    public float? Value { get; set; }

    /// <summary>Seconds of the play clock the change lasts; 0 (default) applies the value at once.</summary>
    public float Duration { get; set; }

    /// <summary>True (default) when the sequence waits for the end of the change.</summary>
    public bool Wait { get; set; } = true;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
