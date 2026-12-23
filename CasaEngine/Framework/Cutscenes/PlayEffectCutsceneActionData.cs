using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Plays a visual effect (<c>.vfx</c>, ADR-0350 P7). The effect is placed by an anchor, the same as the anchor of a camera shot
/// point (ADR-0354): the root of the entity <see cref="EntityName"/> (an entity or a <c>$role</c>) or its <see cref="Bone"/>,
/// plus <see cref="Offset"/> in world axes, read at every step when <see cref="Follow"/> is true (default) and once when the
/// element starts otherwise. Without an entity, <see cref="Offset"/> is the position of the effect in the world. The elements of
/// the effect that carry an anchor of their own keep it. The play parameters of the cutscene (<c>Play(asset, roles, parameters)</c>)
/// are passed to the effect, a parameter the effect declares and the play does not supply taking its default. The effect belongs
/// to the play: it stops when the play ends or is stopped. On a game-driven clock it advances by the steps of the director, else
/// by the time of the world.
/// </summary>
public sealed class PlayEffectCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlayEffect;

    /// <summary>The catalogued <c>vfx</c> asset to play. Empty when the file does not say, which the validator refuses.</summary>
    public Guid EffectAssetId { get; set; }

    /// <summary>The entity the effect is placed at, by name or <c>$role</c>. Null places the effect at <see cref="Offset"/> in the world.</summary>
    public string EntityName { get; set; }

    /// <summary>A bone of <see cref="EntityName"/>: the anchor reads the origin of that joint instead of the root. Needs <see cref="EntityName"/>.</summary>
    public string Bone { get; set; }

    /// <summary>The offset added to the entity or the bone, in world axes; the position of the effect when there is no entity.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>True (default): the anchor is read at every step. False: it is read once, when the element starts.</summary>
    public bool Follow { get; set; } = true;

    /// <summary>True (default): the action ends when the effect ends. False: it ends at once and the effect goes on until the play ends.</summary>
    public bool Wait { get; set; } = true;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
