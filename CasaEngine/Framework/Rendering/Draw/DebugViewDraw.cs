using System;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// The draws of the debug views that replace the shader of a mesh (ADR-0509). The material is read, never written.
/// </summary>
internal static class DebugViewDraw
{
    private static readonly string[] SkinnedTechniques =
    [
        "RiggedModelDebugUnlit", "RiggedModelDebugUnlitDualQuaternion",
        "RiggedModelDebugNormals", "RiggedModelDebugNormalsDualQuaternion",
        "RiggedModelDebugDepth", "RiggedModelDebugDepthDualQuaternion",
        "RiggedModelDebugOverdraw", "RiggedModelDebugOverdrawDualQuaternion",
    ];

    /// <summary>Coverage under which a blended pixel holds nothing: the smallest alpha an 8-bit texture can tell from none.</summary>
    private const float EmptyCoverage = 1f / 255f;

    /// <summary>True when what is behind the surface shows in the result of the blend.</summary>
    public static bool IsBlended(BlendState blend) => blend != null && blend.ColorDestinationBlend != Blend.Zero;

    /// <summary>True for the materials of the engine: a shader of the project may move its vertices, so it is kept.</summary>
    public static bool CanReplace(MaterialBase material)
        => material.ShaderAssetId == Guid.Empty
            && material is UnlitTextureMaterial or LitDiffuseMaterial or LitPbrMaterial;

    public static void DrawStatic(
        in RenderItem item,
        in RenderContext context,
        RenderDebugState view,
        RenderStateCache stateCache,
        RenderStats stats,
        DepthStencilState depth,
        RasterizerState rasterizer)
    {
        var shader = view.ViewShader;
        var device = context.Device;
        device.SetVertexBuffer(item.Mesh.VertexBuffer);
        device.Indices = item.Mesh.IndexBuffer;
        stateCache.DebugState = view;
        // Overdraw adds every layer up: depth is tested but not written.
        bool overdraw = view.Mode == DebugRenderMode.Overdraw;
        if (overdraw && depth is not null)
        {
            depth = DepthStencilState.DepthRead;
        }

        // A see-through surface stays see-through in Unlit. Normals and depth are values, never blended: only what is empty
        // is cut out of them.
        var ownBlend = item.CompiledMaterial?.BlendState ?? item.Material.BlendState;
        bool blended = IsBlended(ownBlend);
        bool showsThrough = blended && view.Mode == DebugRenderMode.Unlit;
        stateCache.ApplyDebugView(device, in item,
            overdraw ? BlendState.Additive : showsThrough ? ownBlend : BlendState.Opaque,
            overdraw ? DepthStencilState.DepthRead : depth, rasterizer, stats);
        // LitPbr is the one static shader that multiplies by the alpha under a blend that adds the colour as it is.
        float alphaOutput = !showsThrough ? 0f : item.Material is LitPbrMaterial && IsPremultiplied(ownBlend) ? 2f : 1f;

        var baseColor = Vector4.One;
        Texture2D texture = null;
        Texture2D normalTexture = null;
        float normalScale = 1f;
        switch (item.Material)
        {
            case UnlitTextureMaterial unlit:
                baseColor = unlit.Tint.ToVector4();
                baseColor.W *= unlit.Alpha;
                texture = unlit.BasColor;
                break;
            case LitDiffuseMaterial lit:
                baseColor = lit.DiffuseColor.ToVector4();
                texture = lit.BasColor;
                normalTexture = lit.NormalMap;
                break;
            case LitPbrMaterial pbr:
                baseColor = pbr.BaseColor.ToVector4();
                texture = pbr.BaseColorTexture;
                normalTexture = pbr.NormalTexture;
                normalScale = pbr.NormalScale;
                break;
        }

        // The features of the item say whether the lit shader reads the normal map: the mesh then has tangents.
        bool mapped = view.Mode == DebugRenderMode.Normals
            && (item.Features & ShaderFeature.NormalMap) != 0
            && normalTexture != null;
        shader.SelectTechnique(view.Mode switch
        {
            DebugRenderMode.Unlit => "DebugUnlit",
            DebugRenderMode.Depth => "DebugDepth",
            DebugRenderMode.Overdraw => "DebugOverdraw",
            _ => mapped ? "DebugNormalsMapped" : "DebugNormals",
        });

        shader.SetParameter(ShaderParameterNames.WorldViewProj, item.World * context.Frame.ViewProjection);
        shader.SetParameter(ShaderParameterNames.World, item.World);
        shader.SetParameter(ShaderParameterNames.WorldInverseTranspose, Matrix.Transpose(Matrix.Invert(item.World)));
        shader.SetParameter(ShaderParameterNames.EyePosition, context.Frame.CameraPosition);
        DepthWarpShaderBinder.Bind(shader, in context);
        UvTransformShaderBinder.Bind(shader, in item.UvTransform);
        shader.SetParameter(ShaderParameterNames.BaseColor, baseColor);
        shader.SetParameter(ShaderParameterNames.HasBaseColorTexture, texture != null ? 1f : 0f);
        shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, texture, context.Stats);
        float cutoff = item.Material.Queue == RenderQueue.AlphaTest ? item.Material.AlphaCutoff : 0f;
        if (blended && view.Mode is DebugRenderMode.Normals or DebugRenderMode.Depth)
        {
            cutoff = Math.Max(cutoff, EmptyCoverage);
        }

        shader.SetParameter(ShaderParameterNames.AlphaCutoff, cutoff);
        shader.SetParameter(ShaderParameterNames.DebugAlphaOutput, alphaOutput);
        shader.SetParameter(ShaderParameterNames.DebugDepthRange, view.DepthRange);
        if (mapped)
        {
            shader.SetTextureParameter(ShaderParameterNames.NormalTexture, normalTexture, context.Stats);
            shader.SetParameter(ShaderParameterNames.NormalScale, normalScale);
        }

        bool dithered = CameraOcclusionShaderBinder.Begin(shader, item.CameraOcclusion, device);
        int vertexOffset = item.SubMesh?.VertexOffset ?? 0;
        int indexStart = item.SubMesh?.IndexStart ?? 0;
        int primitiveCount = item.SubMesh?.PrimitiveCount ?? item.Mesh.IndexBuffer!.IndexCount / 3;
        for (int p = 0; p < shader.PassCount; p++)
        {
            shader.ApplyPass(p);
            if (depth is not null)
            {
                device.DepthStencilState = depth;
                device.RasterizerState = rasterizer;
            }

            device.DrawIndexedPrimitives(item.Mesh.PrimitiveType, vertexOffset, indexStart, primitiveCount);
        }

        if (dithered)
        {
            CameraOcclusionShaderBinder.End(shader);
        }

        if (stats is not null)
        {
            stats.DrawCalls++;
        }
    }

    /// <summary>
    /// Over the parameters the material of a static mesh has bound: white textures, and white colours for the lighting view.
    /// False, with nothing changed, for a shader of the project or while a copy is not there.
    /// </summary>
    public static bool Whiten(
        ShaderWrapper shader,
        in RenderItem item,
        RenderDebugState view,
        GraphicsDevice device,
        RenderStats stats)
    {
        var material = item.Material;
        if (!CanReplace(material))
        {
            return false;
        }

        var texture = material switch
        {
            UnlitTextureMaterial unlit => unlit.BasColor,
            LitDiffuseMaterial lit => lit.BasColor,
            LitPbrMaterial pbr => pbr.BaseColorTexture,
            _ => null,
        };
        var blend = item.CompiledMaterial?.BlendState ?? material.BlendState;
        // LitForward and UnlitTexture write the colour as they read it: a blend that adds it as it is needs it black where
        // nothing shows. LitPbr multiplies its diffuse terms by the alpha itself, which would then count twice.
        bool premultiplied = material is not LitPbrMaterial && IsPremultiplied(blend);
        if (texture != null)
        {
            var white = premultiplied
                ? view.WhiteCopies.TryGet(texture, premultiplied: true)
                : WhiteFor(view, device, texture, NeedsTextureAlpha(material, blend));
            if (white == null)
            {
                return false;
            }

            shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, white, stats);
        }

        shader.SetParameter(ShaderParameterNames.HasDetailTexture, 0f);
        if (view.Mode == DebugRenderMode.LightingOnly)
        {
            switch (material)
            {
                case UnlitTextureMaterial unlit:
                    shader.SetParameter(ShaderParameterNames.TintColor, White(unlit.Tint.A, premultiplied));
                    break;
                case LitDiffuseMaterial lit:
                    shader.SetParameter(ShaderParameterNames.DiffuseColor, White(lit.DiffuseColor.A, premultiplied));
                    break;
                case LitPbrMaterial pbr:
                    shader.SetParameter(ShaderParameterNames.BaseColor, White(pbr.BaseColor.A, premultiplied));
                    break;
            }
        }

        return true;
    }

    /// <summary>
    /// As <see cref="Whiten"/>, for a skinned mesh whose skinning effect samples <paramref name="texture"/>. An <paramref name="unlit"/>
    /// part is white in the lighting view, like a static unlit material.
    /// </summary>
    public static bool WhitenSkinned(
        ShaderWrapper shader,
        RenderDebugState view,
        MaterialBase material,
        bool unlit,
        Texture2D texture,
        bool needsAlpha,
        in RenderContext context)
    {
        var white = WhiteFor(view, context.Device, texture, needsAlpha);
        if (white == null)
        {
            return false;
        }

        shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, white, context.Stats);
        shader.SetParameter(ShaderParameterNames.HasDetailTexture, 0f);
        if (view.Mode == DebugRenderMode.LightingOnly)
        {
            if (material is LitPbrMaterial pbr)
            {
                shader.SetParameter(ShaderParameterNames.BaseColor, new Vector4(1f, 1f, 1f, pbr.BaseColor.A / 255f));
            }
            else if (material is LitDiffuseMaterial lit)
            {
                shader.SetParameter(ShaderParameterNames.DiffuseColor, new Vector4(1f, 1f, 1f, lit.DiffuseColor.A / 255f));
            }

            shader.SetParameter(ShaderParameterNames.SkinnedTintAmount, 0f);
            // The base tint replaces the colour factor and the vertex colour, the whole colour of an unlit part.
            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintColor, Vector3.One);
            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintAmount, unlit ? 1f : 0f);
        }

        return true;
    }

    /// <summary>True when the alpha of the texture decides which pixels are cut out or how they blend.</summary>
    public static bool NeedsTextureAlpha(MaterialBase material, BlendState blend)
        => material.Queue != RenderQueue.Opaque || material.IsTransparent
            || (blend != null && !ReferenceEquals(blend, BlendState.Opaque));

    /// <summary>True when the blend adds the source colour without scaling it by its alpha.</summary>
    private static bool IsPremultiplied(BlendState blend)
        => blend is { ColorSourceBlend: Blend.One } && blend.ColorDestinationBlend != Blend.Zero;

    private static Vector4 White(byte alpha, bool premultiplied)
    {
        float value = alpha / 255f;
        return premultiplied ? new Vector4(value) : new Vector4(1f, 1f, 1f, value);
    }

    private static Texture2D WhiteFor(RenderDebugState view, GraphicsDevice device, Texture2D texture, bool needsAlpha)
        => needsAlpha ? view.WhiteCopies.TryGet(texture) : view.WhiteCopies.White(device);

    /// <summary>
    /// Puts the technique of the view on the skinning effect, over the parameters the colour draw of the mesh has bound.
    /// </summary>
    public static void SelectSkinned(
        ShaderWrapper shader,
        RenderDebugState view,
        SkinningMode skinningMode,
        LitDiffuseMaterial diffuse,
        bool blended,
        in RenderContext context)
    {
        int technique = (view.Mode - DebugRenderMode.Unlit) * 2 + (skinningMode == SkinningMode.DualQuaternion ? 1 : 0);
        shader.SelectTechnique(SkinnedTechniques[technique]);
        shader.SetParameter(ShaderParameterNames.EyePosition, context.Frame.CameraPosition);
        shader.SetParameter(ShaderParameterNames.DebugDepthRange, view.DepthRange);
        shader.SetParameter(ShaderParameterNames.DebugAlphaOutput,
            blended && view.Mode == DebugRenderMode.Unlit ? 1f : 0f);
        shader.SetParameter(ShaderParameterNames.DebugMinimumCoverage,
            blended && view.Mode is DebugRenderMode.Normals or DebugRenderMode.Depth ? EmptyCoverage : 0f);
        // A lit-pbr material has bound its base colour; a lit one keeps it apart from its technique.
        shader.SetParameter(ShaderParameterNames.DebugBaseColorAlphaCut, diffuse is null ? 1f : 0f);
        if (diffuse is not null)
        {
            shader.SetParameter(ShaderParameterNames.BaseColor, diffuse.DiffuseColor.ToVector4());
            shader.SetParameter(ShaderParameterNames.HasBaseColorTexture, 1f);
        }
    }
}
