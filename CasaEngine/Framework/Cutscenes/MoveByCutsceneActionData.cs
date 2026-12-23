using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Moves an entity by an offset expressed in its own frame when the action starts (ADR-0303). The entity is resolved when the
/// action starts, by name or by <c>$role</c>. The target is its start position plus <see cref="Offset"/> turned by its start
/// orientation. The move is linear over <see cref="Seconds"/> of the play clock, and the final position is exact.
/// </summary>
public sealed class MoveByCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.MoveBy;

    /// <summary>The entity that moves: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>
    /// The offset, in world meters, in the frame of the entity at the start of the action: its own axes, so that
    /// <c>Vector3.Forward</c> is the way it faces. Zero by default.
    /// </summary>
    public Vector3 Offset { get; set; }

    /// <summary>Seconds of the play clock the move lasts; 0 (default) moves at once.</summary>
    public float Seconds { get; set; }

    /// <summary>
    /// How far the entity turns while it moves, in degrees: about the vertical axis of the world, positive counter-clockwise seen
    /// from above (right-hand rule, as <c>yaw_offset_degrees</c> of <c>FaceEntity</c>), on top of its start orientation. Zero
    /// (default) does not turn it and leaves its orientation alone. Not bounded: 450 turns a quarter more than a full turn
    /// (ADR-0353).
    /// </summary>
    public float TurnDegrees { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
