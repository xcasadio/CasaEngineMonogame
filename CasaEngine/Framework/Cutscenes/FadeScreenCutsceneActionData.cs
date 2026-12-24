using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Ramps the screen fade/tint overlay to a target colour over seconds.
/// Blocking: the cutscene waits for the ramp to finish, so the next action starts once the screen
/// has reached the new colour.
/// </summary>
/// <remarks>
/// Two forms (ADR-0340). The colour-only form (<see cref="R"/>, <see cref="G"/>, <see cref="B"/>) ramps, opaque, from
/// the colour the overlay holds when the action is reached, one update later, and keeps the layer. The explicit form,
/// chosen as soon as one of <see cref="From"/>, <see cref="To"/>, <see cref="Layer"/>, <see cref="SortOrder"/>, <see cref="WipeEdge"/>,
/// <see cref="WipeFrom"/> or <see cref="WipeTo"/> is set (<see cref="IsExplicit"/>), ramps from <see cref="From"/> to
/// <see cref="To"/>, alpha included, on <see cref="Layer"/> at <see cref="SortOrder"/>, optionally as a wipe or through a mask texture
/// (<see cref="Mask"/>, ADR-0343), starting in the update the action is reached, and ends when that ramp of the service is
/// over or replaced.
/// </remarks>
public sealed class FadeScreenCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.FadeScreen;

    /// <summary>Target red channel of the overlay, 0-255.</summary>
    public byte R { get; set; }

    /// <summary>Target green channel of the overlay, 0-255.</summary>
    public byte G { get; set; }

    /// <summary>Target blue channel of the overlay, 0-255.</summary>
    public byte B { get; set; }

    /// <summary>Zero applies the target immediately.</summary>
    public float DurationSeconds { get; set; }

    /// <summary>Blend mode the overlay is drawn with while active.</summary>
    public SpriteBlendMode BlendMode { get; set; }

    /// <summary>
    /// True when the file wrote <c>r</c>, <c>g</c> or <c>b</c>. Read by the validator, which refuses them in the explicit
    /// form, and by the save path, which writes them in the explicit form only when the file had them.
    /// </summary>
    public bool HasColourChannels { get; set; }

    /// <summary>Explicit form: the overlay the ramp starts from. Required in that form.</summary>
    public Color? From { get; set; }

    /// <summary>Explicit form: the overlay the ramp ends on. Required in that form.</summary>
    public Color? To { get; set; }

    /// <summary>Explicit form: where the overlay is drawn. <see cref="ScreenEffectLayer.BelowUI"/> when not set.</summary>
    public ScreenEffectLayer? Layer { get; set; }

    /// <summary>
    /// Explicit form: the order of the overlay among the screen-space layers of the view (<c>sort_order</c>, ADR-0391).
    /// Null when the file does not say: the action then sets <see cref="ScreenEffectService.SortOrder"/> to null, so the
    /// order follows from <see cref="Layer"/> and the order of an earlier fade never applies.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>Explicit form: the edge a wipe is anchored to (ADR-0172). Null for an overlay over the whole view.</summary>
    public ScreenWipeEdge? WipeEdge { get; set; }

    /// <summary>The part of the view the wipe covers when the ramp starts, from 0 to 1. Required with <see cref="WipeEdge"/>.</summary>
    public float? WipeFrom { get; set; }

    /// <summary>The part of the view the wipe covers when the ramp ends, from 0 to 1. Required with <see cref="WipeEdge"/>.</summary>
    public float? WipeTo { get; set; }

    /// <summary>
    /// Explicit form: the name or id of the texture asset the overlay covers the view through (ADR-0343), darker pixels
    /// first. Null for no mask. Cannot be used with <see cref="WipeEdge"/>.
    /// </summary>
    public string Mask { get; set; }

    /// <summary>The advance of the mask when the ramp starts, from 0 (nothing covered) to 1. Required with <see cref="Mask"/>.</summary>
    public float? MaskFrom { get; set; }

    /// <summary>The advance of the mask when the ramp ends, from 0 to 1. Required with <see cref="Mask"/>.</summary>
    public float? MaskTo { get; set; }

    /// <summary>The width of the soft edge of the mask, in grey levels from 0 to 1; <see cref="DefaultMaskSoftness"/> when not set.</summary>
    public float? MaskSoftness { get; set; }

    /// <summary>True to cover the lighter pixels of the mask first; false when not set.</summary>
    public bool? MaskInvert { get; set; }

    /// <summary>The soft edge of a mask that gives none (ADR-0343).</summary>
    public const float DefaultMaskSoftness = 0.1f;

    /// <summary>
    /// What the loader found malformed, by JSON key: a field left out stays null and is not listed here.
    /// The validator reports these.
    /// </summary>
    public Dictionary<string, string> FormatErrors { get; } = new();

    /// <summary>True for the explicit form: one of its keys is set, or was in the file but malformed.</summary>
    public bool IsExplicit
        => From.HasValue || To.HasValue || Layer.HasValue || SortOrder.HasValue || WipeEdge.HasValue || WipeFrom.HasValue || WipeTo.HasValue
           || Mask != null || MaskFrom.HasValue || MaskTo.HasValue || MaskSoftness.HasValue || MaskInvert.HasValue
           || HasExplicitFormatError();

    private bool HasExplicitFormatError()
    {
        if (FormatErrors.Count == 0)
        {
            return false;
        }

        return FormatErrors.ContainsKey("from") || FormatErrors.ContainsKey("to") || FormatErrors.ContainsKey("layer") || FormatErrors.ContainsKey("sort_order")
               || FormatErrors.ContainsKey("wipe_edge") || FormatErrors.ContainsKey("wipe_from") || FormatErrors.ContainsKey("wipe_to")
               || FormatErrors.ContainsKey("mask") || FormatErrors.ContainsKey("mask_from") || FormatErrors.ContainsKey("mask_to")
               || FormatErrors.ContainsKey("mask_softness") || FormatErrors.ContainsKey("mask_invert");
    }
}
