using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// The rasterizer state a pass sets for a material (ADR-0329, D14): with the depth bias of the material for the colour pass and
/// the scene depth pre-pass of the static meshes, without it for the shadow pass and the skinned path. The compiled material
/// wins over the runtime material, and <see cref="RasterizerState.CullCounterClockwise"/> is the default.
/// </summary>
internal static class MaterialRasterizerStates
{
    public static RasterizerState WithDepthBias(MaterialBase material, CompiledMaterial compiledMaterial)
        => compiledMaterial?.DepthBiasedRasterizerState
            ?? material?.DepthBiasedRasterizerState
            ?? RasterizerState.CullCounterClockwise;

    public static RasterizerState WithoutDepthBias(MaterialBase material, CompiledMaterial compiledMaterial)
        => compiledMaterial?.RasterizerState
            ?? material?.RasterizerState
            ?? RasterizerState.CullCounterClockwise;
}
