using CasaEngine.Framework.Rendering.Models;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Fades the skinned mesh of an entity to an opacity (ADR-0319). The entity is resolved when the action starts, by name or by
/// <c>$role</c> (ADR-0302), and the mesh is the one <c>PlayClip</c> would use: the root
/// <see cref="CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent"/>, or else the first one. Its
/// <c>Opacity</c> goes linearly from its value at the start to <see cref="Opacity"/> over <see cref="Seconds"/> of the play
/// clock, and the final value is exact (ADR-0303 D4). During the fade the component is blended with <see cref="Blend"/> and
/// <see cref="Layering"/> (ADR-0295, ADR-0316). A fade that ends at 1 gives back the blend mode and the layering the component
/// had before its first fade, so that no blending remains.
/// </summary>
public sealed class FadeEntityCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.FadeEntity;

    /// <summary>The entity that fades: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The opacity the fade ends at, from 0 to 1. Null when the file does not say, which the validator refuses.</summary>
    public float? Opacity { get; set; }

    /// <summary>Seconds of the play clock the fade lasts; 0 (default) applies the opacity at once.</summary>
    public float Seconds { get; set; }

    /// <summary>The blend mode of the component during the fade. Null, which the file may leave out, is <see cref="RiggedMaterialBlendMode.Alpha"/>.</summary>
    public RiggedMaterialBlendMode? Blend { get; set; }

    /// <summary>
    /// Which layers of the model are blended during the fade (ADR-0316). Null, which the file may leave out, is
    /// <see cref="SkinnedBlendLayering.NearestLayer"/>: a model fades with the same intensity where it covers itself.
    /// </summary>
    public SkinnedBlendLayering? Layering { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
