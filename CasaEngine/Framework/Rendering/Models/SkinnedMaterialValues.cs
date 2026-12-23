using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The values a skinned mesh component gives its renderer with its model (ADR-0295, ADR-0296, ADR-0316, ADR-0385): the final tint,
/// the blend override with its nearest faded surface flag, the opacity, the base tint, the blend layering and the dissolve. A skinned mesh
/// drawn on a render clock keeps them at its two last committed steps, with its pose (ADR-0377).
/// </summary>
internal readonly record struct SkinnedMaterialValues(
    Vector3 TintColor,
    float TintAmount,
    RiggedMaterialBlendMode? BlendModeOverride,
    bool UseNearestFadedSurface,
    float Opacity,
    Vector3 BaseTintColor,
    float BaseTintAmount,
    SkinnedBlendLayering BlendLayering,
    SkinnedDissolve Dissolve);
