namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Constant names for shader parameters used across materials and shaders.
/// Using these constants avoids hard-coded strings scattered throughout the codebase.
/// </summary>
public static class ShaderParameterNames
{
    // --- Transforms ---
    public const string World = "World";
    public const string WorldInverseTranspose = "WorldInverseTranspose";
    public const string WorldViewProj = "WorldViewProj";
    public const string View = "View";
    public const string Projection = "Projection";
    public const string ViewProjection = "ViewProjection";
    public const string EyePosition = "EyePosition";

    // --- Material ---
    public const string DiffuseColor = "DiffuseColor";
    public const string EmissiveColor = "EmissiveColor";
    public const string MaterialAmbientColor = "MaterialAmbientColor";
    public const string SpecularColor = "SpecularColor";
    public const string SpecularPower = "SpecularPower";
    public const string BasColorTexture = "Texture";
    public const string ReflectionCubeTexture = "ReflectionCubeTexture";
    public const string TintColor = "TintColor";
    public const string TintStrength = "TintStrength";
    public const string TintMaskFromBaseAlpha = "TintMaskFromBaseAlpha";
    public const string ReflectionAddAmount = "ReflectionAddAmount";
    public const string ReflectionMultiplyBase = "ReflectionMultiplyBase";
    public const string ReflectionMultiplyFactor = "ReflectionMultiplyFactor";
    public const string Alpha = "Alpha";
    /// <summary>The scaled time of the world, for the effect of a project material type (ADR-0659).</summary>
    public const string MaterialTime = "MaterialTime";
    public const string AlphaCutoff = "AlphaCutoff";
    public const string OpacityTexture = "OpacityTexture";
    internal const string SkinnedSourceCoverage = "SkinnedSourceCoverage";
    internal const string SkinnedOverrideCoverage = "SkinnedOverrideCoverage";
    internal const string SkinnedDoubleSided = "SkinnedDoubleSided";
    internal const string SkinnedPremultiplyOutput = "SkinnedPremultiplyOutput";
    internal const string SkinnedTintColor = "SkinnedTintColor";
    internal const string SkinnedTintAmount = "SkinnedTintAmount";
    internal const string SkinnedBaseTintColor = "SkinnedBaseTintColor";
    internal const string SkinnedBaseTintAmount = "SkinnedBaseTintAmount";
    internal const string SkinnedFlipbookSource = "SkinnedFlipbookSource";
    internal const string SkinnedFlipbookFrame = "SkinnedFlipbookFrame";
    internal const string SkinnedDissolveAmount = "SkinnedDissolveAmount";
    internal const string SkinnedDissolveEdgeColor = "SkinnedDissolveEdgeColor";
    internal const string SkinnedDissolveEdgeWidth = "SkinnedDissolveEdgeWidth";
    internal const string SkinnedDissolveNoise = "SkinnedDissolveNoise";
    public const string EffectBaseTintColor = "EffectBaseTintColor";
    public const string EffectBaseTintAmount = "EffectBaseTintAmount";
    public const string EffectUvTransform = "EffectUvTransform";
    public const string EffectImage = "EffectImage";
    public const string EffectColorIntensity = "EffectColorIntensity";
    public const string NormalTexture = "NormalTexture";
    public const string DetailTexture = "DetailTexture";
    public const string HasDetailTexture = "HasDetailTexture";
    public const string DetailTiling = "DetailTiling";
    public const string ColorMultiplier = "ColorMultiplier";
    public const string SolidColor = "SolidColor";

    // --- PBR material (LitPbr.fx). EmissiveColor, AlphaCutoff, Texture (base colour) and NormalTexture are shared with the
    // constants above; the Has... flags tell the shader which optional textures are bound. ---
    public const string BaseColor = "BaseColor";
    public const string Metallic = "Metallic";
    public const string Roughness = "Roughness";
    public const string OcclusionStrength = "OcclusionStrength";
    public const string NormalScale = "NormalScale";
    public const string MetallicRoughnessTexture = "MetallicRoughnessTexture";
    public const string OcclusionTexture = "OcclusionTexture";
    public const string EmissiveTexture = "EmissiveTexture";
    public const string HasBaseColorTexture = "HasBaseColorTexture";

    // --- Debug views (ADR-0509) ---
    public const string DebugDepthRange = "DebugDepthRange";
    public const string DebugBaseColorAlphaCut = "DebugBaseColorAlphaCut";
    public const string DebugAlphaOutput = "DebugAlphaOutput";
    public const string DebugMinimumCoverage = "DebugMinimumCoverage";
    public const string HasMetallicRoughnessTexture = "HasMetallicRoughnessTexture";
    public const string HasOcclusionTexture = "HasOcclusionTexture";
    public const string HasEmissiveTexture = "HasEmissiveTexture";
    public const string ClearCoat = "ClearCoat";
    public const string ClearCoatRoughness = "ClearCoatRoughness";
    public const string EmissiveShadowFactor = "EmissiveShadowFactor";
    public const string PbrMaterialAmbientColor = "PbrMaterialAmbientColor";

    // --- Colour pipeline ---
    public const string Exposure = "Exposure";
    public const string ColorAdjustmentActive = "ColorAdjustmentActive";
    public const string ColorOffset = "ColorOffset";
    public const string Brightness = "Brightness";
    public const string Contrast = "Contrast";
    public const string SceneTexture = "SceneTexture";

    // --- Bloom (ADR-0108) ---
    public const string BloomThreshold = "BloomThreshold";
    public const string BloomIntensity = "BloomIntensity";
    public const string BloomTexelSize = "BloomTexelSize";
    public const string BloomSourceTexture = "BloomSourceTexture";

    // --- FXAA (ADR-0114) ---
    public const string FxaaTexelSize = "FxaaTexelSize";
    public const string FxaaSourceTexture = "FxaaSourceTexture";

    // --- Transparent background of a scene capture (ADR-0568) ---
    public const string CaptureOnWhiteTexture = "CaptureOnWhiteTexture";

    // --- Screen-space ambient occlusion (ADR-0116) ---
    public const string SsaoTexelSize = "SsaoTexelSize";
    public const string SsaoProjectionScale = "SsaoProjectionScale";
    public const string SsaoRadius = "SsaoRadius";
    public const string SsaoBias = "SsaoBias";
    public const string SsaoIntensity = "SsaoIntensity";
    public const string SsaoSkyThreshold = "SsaoSkyThreshold";
    public const string SsaoSourceTexture = "SsaoSourceTexture";
    public const string SsaoDepthTexture = "SsaoDepthTexture";

    /// <summary>1 when the view renders through the HDR target: shaders decode display colours to linear light (ADR-0106).</summary>
    public const string ColorPipelineIsLinear = "ColorPipelineIsLinear";

    /// <summary>1 when the environment cube already holds linear light (a cube built from a .hdr panorama).</summary>
    public const string EnvironmentCubeIsLinear = "EnvironmentCubeIsLinear";

    // --- Fog (ADR-0321): declared by the lit shaders (Fog.fxh), bound by EnvironmentShaderBinder ---
    /// <summary>Fog mode as a float: 0 = off, 1 = linear, 2 = exponential, 3 = exponential squared.</summary>
    public const string FogMode = "FogMode";
    /// <summary>Fog colour, in the colour space of the output (decoded to linear light when the view draws through the HDR target).</summary>
    public const string FogColor = "FogColor";
    /// <summary>x = start, y = end, z = density, w = maximum opacity.</summary>
    public const string FogDistanceParameters = "FogDistanceParameters";
    /// <summary>x = 1 when the height attenuation is on, y = height, z = falloff rate.</summary>
    public const string FogHeightParameters = "FogHeightParameters";

    // --- Depth warp (ADR-0322): declared by the effects that draw geometry (DepthWarp.fxh), written at every draw by DepthWarpShaderBinder ---
    /// <summary>xyz = eye of the camera of the view, w = warp strength (0 disables the warp).</summary>
    public const string WarpEyeStrength = "WarpEyeStrength";
    /// <summary>xyz = unit forward axis of the camera of the view, w = pivot height.</summary>
    public const string WarpForwardPivot = "WarpForwardPivot";
    /// <summary>The Y row of the view-projection matrix of the pass being drawn.</summary>
    public const string WarpViewProjRowY = "WarpViewProjRowY";

    // --- Camera occlusion dither (ADR-0394): declared by the engine mesh shaders (CameraOcclusionDither.fxh), written by CameraOcclusionShaderBinder ---
    /// <summary>x = occlusion of the draw, 1 - visibility (0 draws every pixel), yz = size of the viewport in pixels.</summary>
    public const string CameraOcclusionDither = "CameraOcclusionDither";

    // --- Tint of a render group (ADR-0436): declared by the engine shaders of static meshes (GroupTint.fxh), written by GroupTintShaderBinder ---
    /// <summary>rgb = target of the modulation colour, a display colour, w = amount (0 tints nothing).</summary>
    public const string GroupTint = "GroupTint";

    // --- Texture coordinate transform of materials (ADR-0324): declared by UvTransform.fxh, written by UvTransformShaderBinder ---
    /// <summary>xy = scale, zw = offset of the vertex texture coordinates: uv * xy + zw.</summary>
    public const string UvTransform = "UvTransform";

    /// <summary>xy = minimum, zw = size of the wrap sub-rectangle of the texture coordinates (ADR-0325); a size of 0 means no wrap.</summary>
    public const string UvWrapRect = "UvWrapRect";

    /// <summary>xy = lower bound, zw = upper bound of the wrapped texture coordinates, half a texel inside the sub-rectangle.</summary>
    public const string UvWrapClamp = "UvWrapClamp";

    // --- Lighting ---
    public const string AmbientColor = "AmbientColor";
    public const string ActiveDirectionalLightCount = "ActiveDirectionalLightCount";
    public const string ActivePointLightCount = "ActivePointLightCount";
    public const string ActiveSpotLightCount = "ActiveSpotLightCount";
    public const string EnvironmentAmbientColor = "EnvironmentAmbientColor";
    public const string EnvironmentSpecularIntensity = "EnvironmentSpecularIntensity";
    public const string EnvironmentCubeTexture = "EnvironmentCubeTexture";
    public const string HasEnvironmentCubeTexture = "HasEnvironmentCubeTexture";

    // --- Image-based lighting (ADR-0110): declared by the PBR shaders only, bound by EnvironmentShaderBinder ---
    /// <summary>Diffuse irradiance cube (32 texels per face, linear light).</summary>
    public const string IrradianceCubeTexture = "IrradianceCubeTexture";
    /// <summary>Prefiltered specular atlas (2D, six roughness bands stacked, linear light).</summary>
    public const string PrefilteredSpecularAtlasTexture = "PrefilteredSpecularAtlasTexture";
    /// <summary>Split-sum BRDF table (2D, x = NoV, y = roughness, channels A and B).</summary>
    public const string BrdfLookupTexture = "BrdfLookupTexture";
    /// <summary>1 when the three IBL textures above are bound, 0 for the flat ambient.</summary>
    public const string HasIbl = "HasIbl";
    /// <summary>Debug constant of the PBR shader: 1 forces the prefiltered band 0 (<c>LitPbrMaterial.DebugForceIblBaseLevel</c>).</summary>
    public const string IblForceBaseLevel = "IblForceBaseLevel";
    /// <summary>Prefiltered specular atlas of the primary local reflection probe (2D, same layout as the global atlas, t12).</summary>
    public const string PrefilteredLocalReflectionProbeAtlasTexture = "PrefilteredLocalReflectionProbeAtlasTexture";
    /// <summary>Prefiltered specular atlas of the secondary local reflection probe (2D, t13).</summary>
    public const string PrefilteredSecondaryLocalReflectionProbeAtlasTexture = "PrefilteredSecondaryLocalReflectionProbeAtlasTexture";
    /// <summary>1 when the prefiltered atlas of the primary probe is bound; 0 keeps the unprefiltered cube of slot t4.</summary>
    public const string HasPrefilteredLocalReflectionProbe = "HasPrefilteredLocalReflectionProbe";
    /// <summary>1 when the prefiltered atlas of the secondary probe is bound; 0 keeps the unprefiltered cube of slot t5.</summary>
    public const string HasPrefilteredSecondaryLocalReflectionProbe = "HasPrefilteredSecondaryLocalReflectionProbe";

    public const string UseFlatAmbientSource = "UseFlatAmbientSource";
    public const string LocalReflectionProbeCubeTexture = "LocalReflectionProbeCubeTexture";
    public const string SecondaryLocalReflectionProbeCubeTexture = "SecondaryLocalReflectionProbeCubeTexture";
    public const string HasLocalReflectionProbeTexture = "HasLocalReflectionProbeTexture";
    public const string HasSecondaryLocalReflectionProbeTexture = "HasSecondaryLocalReflectionProbeTexture";
    public const string LocalReflectionProbeWeight = "LocalReflectionProbeWeight";
    public const string SecondaryLocalReflectionProbeWeight = "SecondaryLocalReflectionProbeWeight";
    public const string LocalReflectionProbeInfluence = "LocalReflectionProbeInfluence";
    public const string HasMaterialReflectionCube = "HasMaterialReflectionCube";
    public const string DirLight0Direction = "DirLight0Direction";
    public const string DirLight0DiffuseColor = "DirLight0DiffuseColor";
    public const string DirLight0SpecularColor = "DirLight0SpecularColor";
    public const string DirLight1Direction = "DirLight1Direction";
    public const string DirLight1DiffuseColor = "DirLight1DiffuseColor";
    public const string DirLight1SpecularColor = "DirLight1SpecularColor";
    public const string DirLight2Direction = "DirLight2Direction";
    public const string DirLight2DiffuseColor = "DirLight2DiffuseColor";
    public const string DirLight2SpecularColor = "DirLight2SpecularColor";
    public const string DirLight3Direction = "DirLight3Direction";
    public const string DirLight3DiffuseColor = "DirLight3DiffuseColor";
    public const string DirLight3SpecularColor = "DirLight3SpecularColor";
    public const string DirLight4Direction = "DirLight4Direction";
    public const string DirLight4DiffuseColor = "DirLight4DiffuseColor";
    public const string DirLight4SpecularColor = "DirLight4SpecularColor";
    public const string DirLight5Direction = "DirLight5Direction";
    public const string DirLight5DiffuseColor = "DirLight5DiffuseColor";
    public const string DirLight5SpecularColor = "DirLight5SpecularColor";
    public const string DirLight6Direction = "DirLight6Direction";
    public const string DirLight6DiffuseColor = "DirLight6DiffuseColor";
    public const string DirLight6SpecularColor = "DirLight6SpecularColor";
    public const string DirLight7Direction = "DirLight7Direction";
    public const string DirLight7DiffuseColor = "DirLight7DiffuseColor";
    public const string DirLight7SpecularColor = "DirLight7SpecularColor";

    public static readonly string[] DirectionalLightDirectionParameters =
    {
        DirLight0Direction,
        DirLight1Direction,
        DirLight2Direction,
        DirLight3Direction,
        DirLight4Direction,
        DirLight5Direction,
        DirLight6Direction,
        DirLight7Direction,
    };

    public static readonly string[] DirectionalLightDiffuseParameters =
    {
        DirLight0DiffuseColor,
        DirLight1DiffuseColor,
        DirLight2DiffuseColor,
        DirLight3DiffuseColor,
        DirLight4DiffuseColor,
        DirLight5DiffuseColor,
        DirLight6DiffuseColor,
        DirLight7DiffuseColor,
    };

    public static readonly string[] DirectionalLightSpecularParameters =
    {
        DirLight0SpecularColor,
        DirLight1SpecularColor,
        DirLight2SpecularColor,
        DirLight3SpecularColor,
        DirLight4SpecularColor,
        DirLight5SpecularColor,
        DirLight6SpecularColor,
        DirLight7SpecularColor,
    };
    public const string PointLightPositionAndRange = "PointLightPositionAndRange";
    public const string PointLightDiffuseColors = "PointLightDiffuseColors";
    public const string PointLightSpecularColors = "PointLightSpecularColors";
    public const string SpotLightPositionAndRange = "SpotLightPositionAndRange";
    public const string SpotLightDirectionAndInnerConeCos = "SpotLightDirectionAndInnerConeCos";
    public const string SpotLightDiffuseColors = "SpotLightDiffuseColors";
    public const string SpotLightSpecularColorsAndOuterConeCos = "SpotLightSpecularColorsAndOuterConeCos";

    public static readonly string[] PointLightPositionAndRangeParameters =
        CreateIndexedParameterNames("PointLight", "PositionAndRange", LightingContext.MaxPointLights);

    public static readonly string[] PointLightDiffuseParameters =
        CreateIndexedParameterNames("PointLight", "DiffuseColor", LightingContext.MaxPointLights);

    public static readonly string[] PointLightSpecularParameters =
        CreateIndexedParameterNames("PointLight", "SpecularColor", LightingContext.MaxPointLights);

    public static readonly string[] SpotLightPositionAndRangeParameters =
        CreateIndexedParameterNames("SpotLight", "PositionAndRange", LightingContext.MaxSpotLights);

    public static readonly string[] SpotLightDirectionAndInnerConeCosParameters =
        CreateIndexedParameterNames("SpotLight", "DirectionAndInnerConeCos", LightingContext.MaxSpotLights);

    public static readonly string[] SpotLightDiffuseParameters =
        CreateIndexedParameterNames("SpotLight", "DiffuseColor", LightingContext.MaxSpotLights);

    public static readonly string[] SpotLightSpecularAndOuterConeCosParameters =
        CreateIndexedParameterNames("SpotLight", "SpecularColorAndOuterConeCos", LightingContext.MaxSpotLights);

    private static string[] CreateIndexedParameterNames(string prefix, string suffix, int count)
    {
        var names = new string[count];
        for (int index = 0; index < count; index++)
        {
            names[index] = $"{prefix}{index}{suffix}";
        }

        return names;
    }

    public const string ShadowMapTexture = "ShadowMapTexture";
    public const string ActiveShadowLightCount = "ActiveShadowLightCount";
    public const string ShadowedDirectionalLightIndex = "ShadowedDirectionalLightIndex";
    public const string ShadowLightViewProjection = "ShadowLightViewProjection";
    public const string ShadowDepthBias = "ShadowDepthBias";
    public const string ShadowNormalBias = "ShadowNormalBias";
    public const string ShadowMapTexelSize = "ShadowMapTexelSize";
    public const string ReceiveShadows = "ReceiveShadows";
    public const string ShadowApplyMode = "ShadowApplyMode";
    public const string ShadowTintColor = "ShadowTintColor";
    public const string ShadowFilterRadius = "ShadowFilterRadius";
    public const string ShadowFilterTaps = "ShadowFilterTaps";
    public const string ShadowFadeWidth = "ShadowFadeWidth";
    public const string ShadowLinearDepthNear = "ShadowLinearDepthNear";
    public const string ShadowLinearDepthScale = "ShadowLinearDepthScale";

    // --- Skinning ---
    public const string Bones = "Bones";
    public const string BonesDualQuaternion = "BonesDualQuaternion";
}
