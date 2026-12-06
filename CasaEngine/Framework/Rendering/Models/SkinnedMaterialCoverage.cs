using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using XnaBlend = Microsoft.Xna.Framework.Graphics.Blend;

namespace CasaEngine.Framework.Rendering.Models;

internal readonly struct SkinnedMaterialCoverage
{
    private const float Legacy = 0.0f;
    private const float Opaque = 1.0f;
    private const float Mask = 2.0f;
    private const float Blend = 3.0f;

    // Cached once (ADR-0288): the colour channel adds or reverse-subtracts the premultiplied source with
    // One/One, the alpha channel uses Add/Zero/One so the alpha of the target is kept.
    private static readonly BlendState AdditiveBlendState = new()
    {
        Name = "SkinnedMesh.Additive",
        ColorBlendFunction = BlendFunction.Add,
        ColorSourceBlend = XnaBlend.One,
        ColorDestinationBlend = XnaBlend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = XnaBlend.Zero,
        AlphaDestinationBlend = XnaBlend.One,
    };

    // ReverseSubtract computes dst - src; BlendFunction.Subtract would compute src - dst.
    private static readonly BlendState SubtractiveBlendState = new()
    {
        Name = "SkinnedMesh.Subtractive",
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = XnaBlend.One,
        ColorDestinationBlend = XnaBlend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = XnaBlend.Zero,
        AlphaDestinationBlend = XnaBlend.One,
    };

    private readonly Vector4 _source;
    private readonly Vector4 _override;
    private readonly Texture2D _sourceTexture;
    private readonly Texture2D _legacySourceTexture;
    private readonly Texture2D _straightSourceTexture;
    private readonly RiggedMaterialBlendMode _sourceBlendMode;

    public bool IsBlend => _source.X == Blend || _override.X == Blend;
    public bool IsSourceBlend => _source.X == Blend;
    public bool IsLegacy => _source.X == Legacy;

    /// <summary>
    /// The blend state of a source <c>BLEND</c> material: <see cref="BlendState.AlphaBlend"/>, or the cached
    /// additive or subtractive state its <see cref="RiggedModelMaterial.BlendMode"/> declares. All three expect
    /// a premultiplied shader output.
    /// </summary>
    public BlendState SourceBlendState => _sourceBlendMode switch
    {
        RiggedMaterialBlendMode.Additive => AdditiveBlendState,
        RiggedMaterialBlendMode.Subtractive => SubtractiveBlendState,
        _ => BlendState.AlphaBlend,
    };

    private SkinnedMaterialCoverage(
        Vector4 source,
        Vector4 materialOverride,
        Texture2D sourceTexture,
        Texture2D legacySourceTexture,
        Texture2D straightSourceTexture,
        RiggedMaterialBlendMode sourceBlendMode)
    {
        _source = source;
        _override = materialOverride;
        _sourceTexture = sourceTexture;
        _legacySourceTexture = legacySourceTexture;
        _straightSourceTexture = straightSourceTexture;
        _sourceBlendMode = sourceBlendMode;
    }

    public Texture2D ResolveColorTexture(Texture2D texture)
        => IsBlend && _legacySourceTexture is not null && ReferenceEquals(texture, _legacySourceTexture)
            ? _straightSourceTexture ?? texture
            : texture;

    public static SkinnedMaterialCoverage Resolve(
        RiggedModel.RiggedModelMesh mesh,
        LitDiffuseMaterial diffuseOverride,
        LitPbrMaterial pbrOverride)
    {
        MaterialBase materialOverride = pbrOverride ?? (MaterialBase)diffuseOverride;
        Texture2D overrideTexture = pbrOverride is not null ? pbrOverride.BaseColorTexture : diffuseOverride?.BasColor;
        float overrideFactor = pbrOverride is not null
            ? pbrOverride.BaseColor.A / 255.0f
            : diffuseOverride is not null ? diffuseOverride.DiffuseColor.A / 255.0f : 1.0f;

        float overrideMode = 0.0f;
        if (materialOverride is not null)
        {
            if (materialOverride.Queue == RenderQueue.AlphaTest)
            {
                overrideMode = Mask;
            }
            else if (materialOverride.GetShaderCapabilities().IsTransparent)
            {
                overrideMode = Blend;
            }
        }

        var imported = mesh.ImportedMaterial;
        if (imported is null && mesh.AlphaCutoff < 0.0f && overrideMode == 0.0f)
        {
            return new SkinnedMaterialCoverage(Vector4.Zero, Vector4.Zero, null, null, null, RiggedMaterialBlendMode.Alpha);
        }

        float sourceMode = imported is null
            ? (mesh.AlphaCutoff >= 0.0f ? Mask : Opaque)
            : imported.AlphaMode switch
            {
                RiggedMaterialAlphaMode.Mask => Mask,
                RiggedMaterialAlphaMode.Blend => Blend,
                _ => Opaque,
            };
        var sourceTexture = imported?.BaseColorTexture;
        Texture2D source = imported is null ? mesh.Texture : sourceTexture?.LegacyTexture ?? sourceTexture?.Texture;
        if (sourceTexture is not null && source is null)
        {
            source = mesh.Texture;
        }

        Texture2D primaryTexture = overrideTexture ?? mesh.Texture;
        bool sharesTexture = primaryTexture is null
            || ReferenceEquals(primaryTexture, source)
            || ReferenceEquals(primaryTexture, sourceTexture?.Texture)
            || ReferenceEquals(primaryTexture, sourceTexture?.LegacyTexture);

        return new SkinnedMaterialCoverage(
            new Vector4(sourceMode, imported?.BaseColorFactor.W ?? 1.0f, imported?.AlphaCutoff ?? mesh.AlphaCutoff, source is null ? 0.0f : 1.0f),
            new Vector4(overrideMode, overrideFactor, materialOverride?.AlphaCutoff ?? 0.5f, sharesTexture ? 1.0f : 0.0f),
            source,
            sourceTexture?.LegacyTexture,
            sourceTexture?.Texture,
            sourceMode == Blend ? imported.BlendMode : RiggedMaterialBlendMode.Alpha);
    }

    public void Bind(ShaderWrapper shader, Texture2D fallback, RenderStats stats)
    {
        shader.SetParameter(ShaderParameterNames.SkinnedSourceCoverage, _source);
        shader.SetParameter(ShaderParameterNames.SkinnedOverrideCoverage, _override);
        shader.SetTextureParameter(ShaderParameterNames.OpacityTexture, _sourceTexture ?? fallback, stats);
    }

    public void Bind(Effect effect, Texture2D fallback)
    {
        effect.Parameters[ShaderParameterNames.SkinnedSourceCoverage]?.SetValue(_source);
        effect.Parameters[ShaderParameterNames.SkinnedOverrideCoverage]?.SetValue(_override);
        effect.Parameters[ShaderParameterNames.OpacityTexture]?.SetValue(_sourceTexture ?? fallback);
    }
}
