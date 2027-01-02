using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// Tracks which render states are currently applied on the <see cref="GraphicsDevice"/>
/// and skips redundant state-change calls.
/// Reset at the start of each frame via <see cref="ResetFrame"/>.
/// </summary>
public sealed class RenderStateCache
{
    private BlendState        _currentBlend;
    private DepthStencilState _currentDepthStencil;
    private RasterizerState   _currentRasterizer;
    private SamplerState      _currentSampler;

    // The texture slots whose sampling an effect of a project may set in its passes.
    private const int SamplerSlots = 16;
    private readonly SamplerState[] _savedSamplers = new SamplerState[SamplerSlots];

    // Set by the mesh draws before each Apply; null while the debug tools change nothing (ADR-0508).
    internal RenderDebugState DebugState;

    /// <summary>
    /// Applies the material's render states to <paramref name="device"/>,
    /// using sensible defaults when the material leaves a state at <c>null</c>.
    /// Returns <c>true</c> if any state actually changed.
    /// </summary>
    public bool Apply(GraphicsDevice device, in RenderItem item, RenderStats stats = null)
        => Apply(device, item.Material, item.CompiledMaterial, null, null, null, null, stats, useDepthBias: true);

    internal bool Apply(GraphicsDevice device, in RenderItem item, DepthStencilState depth, RasterizerState rasterizer, RenderStats stats)
        => Apply(device, item.Material, item.CompiledMaterial, null, depth, rasterizer, null, stats);

    // A debug view replaces the shader and writes opaque pixels; depth, culling and depth bias stay those of the material.
    internal bool ApplyDebugView(GraphicsDevice device, in RenderItem item, BlendState blend, DepthStencilState depth,
        RasterizerState rasterizer, RenderStats stats)
        => Apply(device, item.Material, item.CompiledMaterial, blend, depth, rasterizer, null, stats, useDepthBias: true);

    public bool Apply(GraphicsDevice device, MaterialBase material, RenderStats stats = null)
        => Apply(device, material, null, null, null, null, null, stats);

    /// <summary>
    /// Applies the material's render states, optionally overriding the rasterizer and/or
    /// sampler state (e.g. per-mesh double-sided / nearest-filtering flags) without mutating
    /// the material itself. Pass <c>null</c> for an override to keep the material's own state.
    /// </summary>
    public bool Apply(
        GraphicsDevice device,
        MaterialBase material,
        RasterizerState rasterizerOverride,
        SamplerState samplerOverride,
        RenderStats stats = null)
        => Apply(device, material, null, null, null, rasterizerOverride, samplerOverride, stats);

    internal bool Apply(
        GraphicsDevice device,
        MaterialBase material,
        BlendState blendOverride,
        DepthStencilState depthOverride,
        RasterizerState rasterizerOverride,
        SamplerState samplerOverride,
        RenderStats stats)
        => Apply(device, material, null, blendOverride, depthOverride, rasterizerOverride, samplerOverride, stats);

    private bool Apply(
        GraphicsDevice device,
        MaterialBase material,
        CompiledMaterial compiledMaterial,
        BlendState blendOverride,
        DepthStencilState depthOverride,
        RasterizerState rasterizerOverride,
        SamplerState samplerOverride,
        RenderStats stats,
        bool useDepthBias = false)
    {
        bool changed = false;

        var blend     = blendOverride ?? compiledMaterial?.BlendState        ?? material.BlendState        ?? BlendState.Opaque;
        var depth     = depthOverride ?? compiledMaterial?.DepthStencilState ?? material.DepthStencilState ?? DepthStencilState.Default;
        // ADR-0329: a render item of a static mesh carries the depth bias of its material; the other callers (skinned path) do not.
        var raster    = rasterizerOverride
            ?? (useDepthBias
                ? MaterialRasterizerStates.WithDepthBias(material, compiledMaterial)
                : MaterialRasterizerStates.WithoutDepthBias(material, compiledMaterial));
        if (DebugState is { Mode: DebugRenderMode.Wireframe } debug)
        {
            raster = debug.Wireframe(raster);
        }

        var sampler   = samplerOverride    ?? compiledMaterial?.SamplerState    ?? material.SamplerState    ?? SamplerState.AnisotropicClamp;

        if (!ReferenceEquals(blend, _currentBlend))
        {
            device.BlendState   = blend;
            _currentBlend       = blend;
            changed             = true;
        }

        if (!ReferenceEquals(depth, _currentDepthStencil))
        {
            device.DepthStencilState = depth;
            _currentDepthStencil     = depth;
            changed                  = true;
        }

        if (!ReferenceEquals(raster, _currentRasterizer))
        {
            device.RasterizerState = raster;
            _currentRasterizer     = raster;
            changed                = true;
        }

        if (!ReferenceEquals(sampler, _currentSampler))
        {
            device.SamplerStates[0] = sampler;
            _currentSampler         = sampler;
            changed                 = true;
        }

        if (changed && stats is not null)
        {
            stats.StateChanges++;
        }

        return changed;
    }

    /// <summary>Keeps the sampling of every slot before a draw whose effect writes its own.</summary>
    internal void SaveSamplers(GraphicsDevice device)
    {
        for (int i = 0; i < SamplerSlots; i++)
        {
            _savedSamplers[i] = device.SamplerStates[i];
        }
    }

    /// <summary>Puts back the sampling kept by <see cref="SaveSamplers"/>: it must not stay for the next material.</summary>
    internal void RestoreSamplers(GraphicsDevice device)
    {
        for (int i = 0; i < SamplerSlots; i++)
        {
            device.SamplerStates[i] = _savedSamplers[i];
        }
    }

    /// <summary>Clears all tracked state references so that the first draw of the next frame always applies the state.</summary>
    public void ResetFrame()
    {
        _currentBlend        = null;
        _currentDepthStencil = null;
        _currentRasterizer   = null;
        _currentSampler      = null;
    }
}
