namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Moves an entity in a straight line toward another one, to a stop distance from it (ADR-0303). Both entities are resolved
/// when the action starts, by name or by <c>$role</c>. The entity ends on the line that joins <see cref="TowardName"/> to its
/// start position, at <see cref="StopDistance"/> from <see cref="TowardName"/>, plus the value of the play parameter named by
/// <see cref="StopDistanceAddParameter"/> when there is one. The move is linear over <see cref="Seconds"/> of the play clock
/// and the final position is exact. An entity that is already as close as that does not move, and the action still lasts
/// <see cref="Seconds"/>.
/// </summary>
public sealed class MoveRelativeCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.MoveRelative;

    /// <summary>The entity that moves: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The entity it moves toward: its name, or <c>$role</c>. Null when the file does not say, which the validator refuses.</summary>
    public string TowardName { get; set; }

    /// <summary>The distance, in world meters, kept from the position of <see cref="TowardName"/>; 0 by default. A negative value is refused by the validator.</summary>
    public float StopDistance { get; set; }

    /// <summary>
    /// The name of a play parameter (<c>CutsceneDirector.Play(asset, roles, parameters)</c>) whose value is added to
    /// <see cref="StopDistance"/>, for a distance that depends on the target. Null (or empty) when the action does not use one.
    /// A play that does not supply the parameter is invalid.
    /// </summary>
    public string StopDistanceAddParameter { get; set; }

    /// <summary>Seconds of the play clock the move lasts; 0 (default) moves at once.</summary>
    public float Seconds { get; set; }

    /// <summary>
    /// True (default) keeps the height of the entity along the vertical axis of the world: the distance is measured, and the
    /// entity moves, in the plane perpendicular to it. False moves in three dimensions.
    /// </summary>
    public bool KeepHeight { get; set; } = true;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
