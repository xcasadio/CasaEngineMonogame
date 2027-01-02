using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

// ---------------------------------------------------------------------------
//  RenderPassType
// ---------------------------------------------------------------------------

/// <summary>Identifies the purpose and ordering of a <see cref="RenderPass"/>.</summary>
public enum RenderPassType
{
    /// <summary>Writes to the depth buffer only (no colour output).</summary>
    DepthPrePass,
    /// <summary>Renders the background sky or environment before scene geometry.</summary>
    SkyPass,
    /// <summary>Renders opaque geometry front-to-back.</summary>
    OpaquePass,
    /// <summary>Renders transparent geometry back-to-front.</summary>
    TransparentPass,
    /// <summary>Renders screen-space overlays (UI, gizmos) on top of everything.</summary>
    OverlayPass,
    /// <summary>Renders shadow-casting geometry into a shadow map.</summary>
    ShadowPass,
    /// <summary>
    /// Writes the view depth, in world units, of the opaque and alpha-tested geometry into the scene depth pre-pass target
    /// (ADR-0116). Not <see cref="DepthPrePass"/>, which is documented to write the depth buffer only and is not used.
    /// </summary>
    SceneDepthPass,
}

// ---------------------------------------------------------------------------
//  RenderPass
// ---------------------------------------------------------------------------

/// <summary>
/// Abstract base for a single rendering pass in the forward pipeline.
/// Subclasses filter, sort and draw a subset of the frame's <see cref="RenderItem"/>s.
/// </summary>
public abstract class RenderPass
{
    /// <summary>Identifies the role of this pass (used for ordering and filtering).</summary>
    public RenderPassType Type { get; }

    protected RenderPass(RenderPassType type)
    {
        Type = type;
    }

    /// <summary>
    /// Execute this pass: filter <paramref name="items"/> as needed, set GPU state,
    /// bind shaders and issue draw calls.
    /// </summary>
    public abstract void Execute(
        RenderContext context,
        IReadOnlyList<RenderItem> items,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector);

    // -----------------------------------------------------------------------
    //  Helpers shared by concrete passes
    // -----------------------------------------------------------------------

    protected static void DrawItem(
        in RenderItem item,
        in RenderContext context,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector,
        RenderStats stats)
        => DrawItem(in item, in context, stateCache, shaderCache, shaderSelector, stats, null, null);

    internal static void DrawBackgroundItem(
        in RenderItem item,
        in RenderContext context,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector,
        BackgroundMeshPass pass,
        bool transparent)
    {
        var depth = transparent ? DepthStencilState.DepthRead : DepthStencilState.Default;
        var rasterizer = pass.GetRasterizer(item.CompiledMaterial?.RasterizerState
            ?? item.Material.RasterizerState ?? RasterizerState.CullCounterClockwise);
        if (context.Frame.DebugState is { Mode: DebugRenderMode.Wireframe } debug)
        {
            rasterizer = debug.Wireframe(rasterizer);
        }

        DrawItem(in item, in context, stateCache, shaderCache, shaderSelector, context.Stats, depth, rasterizer);
    }

    private static void DrawItem(
        in RenderItem item,
        in RenderContext context,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector,
        RenderStats stats,
        DepthStencilState depth,
        RasterizerState rasterizer)
    {
        if (!item.Lighting.IsDefault)
        {
            // Before the choice of the technique: a material may choose it from the number of lights.
            RenderContext own = context;
            own.Lighting = context.Lighting?.ForLayers(item.Lighting.Layers);
            own.AmbientOverride = item.Lighting.AmbientOverride;
            DrawItemInContext(in item, in own, stateCache, shaderCache, shaderSelector, stats, depth, rasterizer);
            return;
        }

        DrawItemInContext(in item, in context, stateCache, shaderCache, shaderSelector, stats, depth, rasterizer);
    }

    // The lights and the ambient of the context are those of the item.
    private static void DrawItemInContext(
        in RenderItem item,
        in RenderContext context,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector,
        RenderStats stats,
        DepthStencilState depth,
        RasterizerState rasterizer)
    {
        if (context.Frame.DebugState is { ReplacesShaders: true } view)
        {
            if (view.ViewShader != null && DebugViewDraw.CanReplace(item.Material))
            {
                DebugViewDraw.DrawStatic(in item, in context, view, stateCache, stats, depth, rasterizer);
                return;
            }

            // Drawn as it is, and counted (render.view_skipped).
            view.SkippedItems++;
        }

        var resolvedShader = shaderSelector.Resolve(in item);
        var shader = resolvedShader.Shader;
        if (!CameraOcclusionShaderBinder.CanDraw(shader, item.CameraOcclusion))
        {
            // A fading mesh whose shader has no dither is shown hidden (ADR-0394).
            item.CameraOccluder?.NoteMissingDither(item.Material);
            return;
        }

        var device = context.Device;
        device.SetVertexBuffer(item.Mesh.VertexBuffer);
        device.Indices = item.Mesh.IndexBuffer;

        stateCache.DebugState = context.Frame.DebugState;
        stateCache.Apply(device, in item, depth, rasterizer, stats);
        if (item.Material.RequiresMaterialTechniqueSelection(
            resolvedShader.TechniqueSelectedBySelector,
            in context,
            item.Features))
        {
            item.Material.SelectTechnique(shader, in context, item.Features);
        }
        shaderCache.BindGlobals(shader, in context);
        item.Material.Bind(shader, in context, item.World);
        UvTransformShaderBinder.Bind(shader, in item.UvTransform);
        shader.SetParameter(ShaderParameterNames.MaterialTime, item.MaterialTime);
        shader.SetParameter(ShaderParameterNames.ReceiveShadows, item.EffectiveReceiveShadows ? 1.0f : 0.0f);
        item.PropertyOverrides?.Apply(shader, context.Stats);
        if (depth is not null && item.PropertyOverrides is { IsEmpty: false })
        {
            // A background draw must not reactivate atlas sampling through a per-instance override.
            shader.SetParameter(ShaderParameterNames.ReceiveShadows, 0f);
            shader.SetParameter(ShaderParameterNames.ActiveShadowLightCount, 0f);
            shader.SetTextureParameter(ShaderParameterNames.ShadowMapTexture, null, context.Stats);
        }

        if (context.Frame.DebugState is { UsesWhiteTextures: true } white
            && !DebugViewDraw.Whiten(shader, in item, white, device, context.Stats))
        {
            white.SkippedItems++;
        }

        // An effect of the project may set the sampling of its textures: its passes must not leave it for the next draw.
        bool ownSampling = item.Material.ShaderAssetId != Guid.Empty;
        if (ownSampling)
        {
            stateCache.SaveSamplers(device);
        }

        bool dithered = CameraOcclusionShaderBinder.Begin(shader, item.CameraOcclusion, device);
        bool tinted = GroupTintShaderBinder.Begin(shader, in item.GroupTint, item.Material);

        if (item.SubMesh is { } sub)
        {
            for (int p = 0; p < shader.PassCount; p++)
            {
                shader.ApplyPass(p);
                if (depth is not null)
                {
                    device.DepthStencilState = depth;
                    device.RasterizerState = rasterizer;
                }
                device.DrawIndexedPrimitives(item.Mesh.PrimitiveType,
                    sub.VertexOffset, sub.IndexStart, sub.PrimitiveCount);
            }
        }
        else
        {
            int primCount = item.Mesh.IndexBuffer!.IndexCount / 3;
            for (int p = 0; p < shader.PassCount; p++)
            {
                shader.ApplyPass(p);
                if (depth is not null)
                {
                    device.DepthStencilState = depth;
                    device.RasterizerState = rasterizer;
                }
                device.DrawIndexedPrimitives(item.Mesh.PrimitiveType, 0, 0, primCount);
            }
        }

        if (ownSampling)
        {
            stateCache.RestoreSamplers(device);
        }

        if (dithered)
        {
            CameraOcclusionShaderBinder.End(shader);
        }

        if (tinted)
        {
            GroupTintShaderBinder.End(shader);
        }

        if (stats is not null)
        {
            stats.DrawCalls++;
        }
    }
}
