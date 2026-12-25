using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// The material a static model is drawn with while an effect plays it (ADR-0351 P10): no lighting, the vertex colours of the
/// mesh kept, a blend mode, an opacity, a colour multiplier and a base tint (ADR-0296). It is built by
/// <see cref="StaticModelEffectDraw"/> from the material of the model, whose texture, colour factor, sampler and rasterizer
/// it takes, and is never serialized.
/// </summary>
/// <remarks>
/// It draws through the <c>UnlitEffect_*</c> techniques of <c>UnlitTexture.fx</c>, which output the colour premultiplied by
/// its alpha, as the blend states of <see cref="RiggedMaterialBlendMode"/> expect: it is then in the transparent queue and
/// reads the depth without writing it. With an opaque surface (ADR-0413) it draws through the <c>UnlitEffectOpaque_*</c> ones,
/// before the transparent draws, and writes the depth. It never casts nor receives a shadow. Its fields are plain values set before each draw: setting them
/// allocates nothing.
/// </remarks>
public sealed class StaticEffectMaterial : MaterialBase
{
    internal const string TexturedTechniqueName = "UnlitEffect_Textured";
    internal const string ColoredTechniqueName = "UnlitEffect_Colored";
    internal const string TexturedVertexColorTechniqueName = "UnlitEffect_Textured_VertexColor";
    internal const string ColoredVertexColorTechniqueName = "UnlitEffect_Colored_VertexColor";

    /// <summary>The texture alpha under which an opaque surface drops the pixel.</summary>
    internal const float OpaqueAlphaCutoff = 0.5f;

    private RiggedMaterialBlendMode _blendMode = RiggedMaterialBlendMode.Alpha;

    public StaticEffectMaterial()
    {
        Name = "Static effect";
        Queue = RenderQueue.Transparent;
        IsTransparent = true;
        BlendState = SkinnedMaterialCoverage.BlendStateOf(_blendMode);
        DepthStencilState = DepthStencilState.DepthRead;
        CastShadows = false;
        ReceiveShadows = false;
    }

    /// <summary>The base colour texture of the model material, or null for an untextured mesh.</summary>
    public Texture2D BasColor { get; set; }

    /// <summary>
    /// The colour the texel and the vertex colour are multiplied by (display colours; alpha: the factor of the model material).
    /// </summary>
    public Vector4 Modulation { get; set; } = Vector4.One;

    /// <summary>Multiplies the alpha, so for the additive and subtractive modes it weights the contribution. 0 to 1.</summary>
    public float Opacity { get; set; } = 1.0f;

    /// <summary>The colour the modulation tends to by <see cref="BaseTintAmount"/> (ADR-0296).</summary>
    public Vector3 BaseTintColor { get; set; } = Vector3.One;

    /// <summary>How far the modulation goes towards <see cref="BaseTintColor"/>, 0 to 1.</summary>
    public float BaseTintAmount { get; set; }

    /// <summary>
    /// The factor of the decoded colour (ADR-0397): <c>lerp(k, 1, BaseTintAmount)</c> for an HDR colour of intensity k, so the
    /// base tint keeps its law. 1 by default, and for every colour up to 1.
    /// </summary>
    public float ColorIntensity { get; set; } = 1.0f;

    /// <summary>
    /// The transform of the UV of the mesh, scale in xy and offset in zw: the cell of a flipbook (ADR-0384). The identity
    /// <c>(1, 1, 0, 0)</c> by default; set at every bind, so a draw never keeps the cell of another.
    /// </summary>
    public Vector4 UvTransform { get; set; } = StaticModelEffectDraw.IdentityUvTransform;

    /// <summary>How the draw combines with the target. Setting it picks the blend state.</summary>
    public RiggedMaterialBlendMode BlendMode
    {
        get => _blendMode;
        set
        {
            _blendMode = value;
            BlendState = SkinnedMaterialCoverage.BlendStateOf(value);
        }
    }

    /// <summary>True when <see cref="BasColor"/> holds linear light, as a captured image can (ADR-0413); false for display colours.</summary>
    internal bool TextureIsLinear { get; set; }

    /// <summary>True when the colour of <see cref="BasColor"/> is premultiplied by its alpha, as that of a transparent captured image (ADR-0413).</summary>
    internal bool TextureIsPremultiplied { get; set; }

    /// <summary>True when <see cref="SetOpaque"/> was the last to choose how the material is drawn.</summary>
    public bool IsOpaque => !IsTransparent;

    /// <summary>
    /// Draws the material as an opaque surface: it writes the depth, and cuts out a textured mesh in the colour and in the depth passes
    /// alike. Set after <see cref="BasColor"/>; the blend mode and the opacity are then not read.
    /// </summary>
    /// <param name="cutsOut">False keeps every pixel of the texture, whatever its alpha.</param>
    internal void SetOpaque(bool cutsOut = true)
    {
        IsTransparent = false;
        Queue = BasColor is null || !cutsOut ? RenderQueue.Opaque : RenderQueue.AlphaTest;
        AlphaCutoff = OpaqueAlphaCutoff;
        BlendState = BlendState.Opaque;
        DepthStencilState = DepthStencilState.Default;
    }

    /// <summary>Draws the material blended over the scene, by <paramref name="blendMode"/>: the state of a new material.</summary>
    internal void SetBlended(RiggedMaterialBlendMode blendMode)
    {
        IsTransparent = true;
        Queue = RenderQueue.Transparent;
        BlendMode = blendMode;
        DepthStencilState = DepthStencilState.DepthRead;
    }

    /// <summary>The scene depth pass cuts on the texture of the colour pass.</summary>
    public override Texture2D ShadowMaskTexture => Queue == RenderQueue.AlphaTest ? BasColor : null;

    /// <summary>The base texture gives the half texel of a wrap sub-rectangle (ADR-0325).</summary>
    public override Texture2D UvWrapReferenceTexture => BasColor;

    // The technique is the material's: the variant library chooses among the canonical techniques of the unlit shader, which
    // do not know the effect ones.
    public override bool SupportsVariantTechniqueSelection => false;

    public override MaterialShaderCapabilities GetShaderCapabilities()
        => CreateShaderCapabilities(MaterialShaderFamily.Unlit, hasBasColorTexture: BasColor is not null, isTransparent: IsTransparent);

    internal static string GetOpaqueTechniqueName(bool textured, bool vertexColor)
        => textured
            ? (vertexColor ? "UnlitEffectOpaque_Textured_VertexColor" : "UnlitEffectOpaque_Textured")
            : (vertexColor ? "UnlitEffectOpaque_Colored_VertexColor" : "UnlitEffectOpaque_Colored");

    internal static string GetTechniqueName(bool textured, bool vertexColor)
        => textured
            ? (vertexColor ? TexturedVertexColorTechniqueName : TexturedTechniqueName)
            : (vertexColor ? ColoredVertexColorTechniqueName : ColoredTechniqueName);

    public override void SelectTechnique(ShaderWrapper shader, in RenderContext context, ShaderFeature features)
    {
        bool textured = BasColor is not null;
        bool vertexColor = (features & ShaderFeature.VertexColor) != 0;
        shader.SelectTechnique(IsOpaque ? GetOpaqueTechniqueName(textured, vertexColor) : GetTechniqueName(textured, vertexColor));
    }

    public override void Bind(ShaderWrapper shader, in RenderContext context, Matrix world)
    {
        shader.SetParameter(ShaderParameterNames.WorldViewProj, world * context.Frame.ViewProjection);
        shader.SetParameter(ShaderParameterNames.World, world);
        shader.SetParameter(ShaderParameterNames.TintColor, Modulation);
        shader.SetParameter(ShaderParameterNames.Alpha, Opacity);
        shader.SetParameter(ShaderParameterNames.EffectBaseTintColor, BaseTintColor);
        shader.SetParameter(ShaderParameterNames.EffectBaseTintAmount, BaseTintAmount);
        shader.SetParameter(ShaderParameterNames.EffectColorIntensity, ColorIntensity);
        shader.SetParameter(ShaderParameterNames.EffectUvTransform, UvTransform);
        shader.SetParameter(ShaderParameterNames.EffectImage, new Vector2(TextureIsLinear ? 1.0f : 0.0f, TextureIsPremultiplied ? 1.0f : 0.0f));
        if (IsOpaque)
        {
            DepthWarpShaderBinder.Bind(shader, in context);
            shader.SetParameter(ShaderParameterNames.AlphaCutoff, Queue == RenderQueue.AlphaTest ? AlphaCutoff : 0.0f);
        }

        if (BasColor is not null)
        {
            shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, BasColor, context.Stats);
        }
    }
}
