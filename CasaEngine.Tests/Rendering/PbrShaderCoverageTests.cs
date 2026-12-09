using System.Text.RegularExpressions;

using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Text coverage of the PBR shader sources (Pbr.fxh): the BRDF terms are present, the light constants are not redeclared, and
/// the attenuation formulas and slot lists restated from Lighting.fxh are identical to the originals (Lighting.fxh is not
/// modified: its attenuation is welded to the Blinn-Phong and reshaping it changed the legacy image, plan open point O10).
/// </summary>
public class PbrShaderCoverageTests
{
    [Fact]
    public void PbrInclude_DeclaresTheGgxBrdfTerms()
    {
        string source = LoadShaderSource("Pbr.fxh");

        Assert.Contains("float PbrDistributionGgx(", source);
        Assert.Contains("float PbrVisibilitySmithGgxCorrelated(", source);
        Assert.Contains("float3 PbrFresnelSchlick(", source);
        Assert.Contains("PbrSurface ComputePbrSurface(", source);
        Assert.Contains("void AccumulatePbrLight(", source);
        Assert.Contains("ColorPair EvaluatePbrLights(", source);

        // F0 = lerp(0.04, baseColor, metallic); the diffuse albedo is scaled by (1 - metallic).
        Assert.Contains("static const float PbrDielectricF0 = 0.04f;", source);
        Assert.Contains("surface.F0 = lerp(float3(PbrDielectricF0, PbrDielectricF0, PbrDielectricF0), baseColor, metallic);", source);
        Assert.Contains("surface.DiffuseAlbedo = baseColor * (1.0f - metallic);", source);

        // alpha = roughness^2, the roughness being clamped to at least 0.045 first.
        Assert.Contains("static const float PbrMinRoughness = 0.045f;", source);
        Assert.Contains("float clampedRoughness = max(roughness, PbrMinRoughness);", source);
        Assert.Contains("float alpha = clampedRoughness * clampedRoughness;", source);

        // GGX, height-correlated Smith visibility (the 4 NoL NoV of the BRDF is folded in), Schlick Fresnel.
        // The denominator of the GGX takes 1 - NoH^2 as (1 - NoH) * (1 + NoH) from the clamped NoH: 1 where the normal faces away
        // from the half vector (the cross product form tended to 0 there), and no cancelling subtraction near the highlight.
        Assert.Contains("float d = (1.0f - noH) * (1.0f + noH) + noH * noH * alpha2;", source);
        Assert.DoesNotContain("cross(normal, halfVector)", source);
        Assert.Contains("return alphaSquaredOverPi / (d * d);", source);
        Assert.Contains("return 0.5f / (noL * smithViewTerm + noV * smithLightTerm);", source);
        Assert.Contains("return f0 + (1.0f - f0) * (squared * squared * oneMinusVoH);", source);

        // Lambert diffuse scaled by (1 - F) and by 1 / pi; the two lobes stay separate.
        Assert.Contains("result.Diffuse += (1.0f - fresnel) * surface.DiffuseAlbedo * (irradiance / PbrPi);", source);
        Assert.Contains("result.Specular += fresnel * (distribution * visibility) * irradiance;", source);
    }

    [Fact]
    public void PbrInclude_DoesNotRedeclareTheLightConstantsNorIncludeAnything()
    {
        string source = LoadShaderSource("Pbr.fxh");

        // The light constants are declared once, by the effect that includes both Lighting.fxh and Pbr.fxh.
        Assert.DoesNotMatch(new Regex(@"^\s*float[1-4]?\s+(DirLight|PointLight|SpotLight)\d", RegexOptions.Multiline), source);
        Assert.DoesNotMatch(new Regex(@"^\s*float[1-4]?\s+Active(Directional|Point|Spot)LightCount", RegexOptions.Multiline), source);
        Assert.DoesNotContain("BEGIN_CONSTANTS", source);
        Assert.DoesNotContain("#include", source);
        Assert.DoesNotContain("MaxDirectionalLights =", source);
        Assert.DoesNotContain("MaxPointLights =", source);
        Assert.DoesNotContain("MaxSpotLights =", source);
    }

    [Fact]
    public void PbrInclude_UsesTheDiffuseColourOfTheLightsForBothLobesAndDecodesNothing()
    {
        string source = LoadShaderSource("Pbr.fxh");

        // The light's specular colour is ignored: no specular getter, no per-light specular constant, no material specular.
        Assert.DoesNotContain("GetDirectionalLightSpecularColor", source);
        Assert.DoesNotContain("lightSpecular", source);
        Assert.DoesNotContain("DiffuseColor.rgb", source);
        Assert.DoesNotContain("SpecularPower", source);
        Assert.DoesNotMatch(new Regex(@"(DirLight\d|PointLight\d)SpecularColor"), source);
        Assert.Equal(0, CountOccurrences(Regex.Replace(source, "SpecularColorAndOuterConeCos", string.Empty), "SpecularColor"));

        Assert.Contains("float3 lightDiffuse = GetDirectionalLightDiffuseColor(i);", source);
        Assert.Contains("AccumulatePbrLight(result, surface, -lightDirection, directionalShadowFactor, lightDiffuse);", source);
        Assert.Contains("AccumulatePbrLight(result, surface, toLight / distanceToLight, attenuation, lightDiffuse.xyz);", source);
        Assert.Contains("AccumulatePbrLight(result, surface, surfaceToLight, attenuation, lightDiffuse.xyz);", source);

        // Material colours are decoded once per pixel by the effect, never in the light slots (plan open point O10).
        Assert.DoesNotContain("DecodeColor", source);
        Assert.DoesNotContain("MaterialDiffuseColor", source);
        Assert.DoesNotContain("MaterialSpecularColor", source);
        Assert.DoesNotContain("MaterialEmissiveColor", source);
    }

    [Fact]
    public void PbrPointLightAttenuation_IsIdenticalToLightingFxh()
    {
        string lighting = LoadShaderSource("Lighting.fxh");
        string pbr = LoadShaderSource("Pbr.fxh");

        string original = BodyBeforeFinalCall(ExtractFunctionBody(lighting, "void AccumulatePointLightSlot("), "AccumulateLight(");
        string restated = BodyBeforeFinalCall(ExtractFunctionBody(pbr, "void AccumulatePbrPointLightSlot("), "AccumulatePbrLight(");

        Assert.Equal(original, restated);
        Assert.Contains("float attenuation = saturate(1.0f - distanceToLight / range);", restated);
        Assert.Contains("attenuation *= attenuation;", restated);
        Assert.Contains("if (distanceToLight <= 0.0001f || range <= 0.0f)", restated);
    }

    [Fact]
    public void PbrSpotLightAttenuation_IsIdenticalToLightingFxh()
    {
        string lighting = LoadShaderSource("Lighting.fxh");
        string pbr = LoadShaderSource("Pbr.fxh");

        string original = BodyBeforeFinalCall(ExtractFunctionBody(lighting, "void AccumulateSpotLightSlot("), "AccumulateLight(");
        string restated = BodyBeforeFinalCall(ExtractFunctionBody(pbr, "void AccumulatePbrSpotLightSlot("), "AccumulatePbrLight(");

        Assert.Equal(original, restated);
        Assert.Contains("float spotCos = dot(directionAndInnerConeCos.xyz, -surfaceToLight);", restated);
        Assert.Contains(
            "float coneAttenuation = saturate((spotCos - specularAndOuterConeCos.w) / max(directionAndInnerConeCos.w - specularAndOuterConeCos.w, 0.0001f));",
            restated);
        Assert.Contains("attenuation *= coneAttenuation;", restated);
    }

    [Fact]
    public void PbrLightSlotLists_AreIdenticalToLightingFxhOnTheSameConstants()
    {
        string lighting = LoadShaderSource("Lighting.fxh");
        string pbr = LoadShaderSource("Pbr.fxh");

        // The same ceilings: one slot per light, the same count constants, the same guards.
        string pointList = ExtractFunctionBody(pbr, "void AccumulatePbrPointLightSlots(");
        string spotList = ExtractFunctionBody(pbr, "void AccumulatePbrSpotLightSlots(");
        Assert.Contains("int count = (int)ActivePointLightCount;", pointList);
        Assert.Contains("int count = (int)ActiveSpotLightCount;", spotList);
        Assert.Contains("int count = (int)ActivePointLightCount;", ExtractFunctionBody(lighting, "void AccumulatePointLightSlots("));
        Assert.Contains("int count = (int)ActiveSpotLightCount;", ExtractFunctionBody(lighting, "void AccumulateSpotLightSlots("));

        for (int index = 0; index < LightingContext.MaxPointLights; index++)
        {
            Assert.Contains(
                $"if (count > {index}) AccumulatePbrPointLightSlot(result, surface, worldPosition, PointLight{index}PositionAndRange, PointLight{index}DiffuseColor);",
                Normalize(pointList));
            Assert.Contains(
                $"if (count > {index}) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight{index}PositionAndRange, PointLight{index}DiffuseColor, PointLight{index}SpecularColor);",
                Normalize(lighting));
        }

        for (int index = 0; index < LightingContext.MaxSpotLights; index++)
        {
            Assert.Contains(
                $"if (count > {index}) AccumulatePbrSpotLightSlot(result, surface, worldPosition, SpotLight{index}PositionAndRange, SpotLight{index}DirectionAndInnerConeCos, SpotLight{index}DiffuseColor, SpotLight{index}SpecularColorAndOuterConeCos);",
                Normalize(spotList));
            Assert.Contains(
                $"if (count > {index}) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight{index}PositionAndRange, SpotLight{index}DirectionAndInnerConeCos, SpotLight{index}DiffuseColor, SpotLight{index}SpecularColorAndOuterConeCos);",
                Normalize(lighting));
        }

        Assert.Equal(LightingContext.MaxPointLights, CountOccurrences(pointList, "AccumulatePbrPointLightSlot("));
        Assert.Equal(LightingContext.MaxSpotLights, CountOccurrences(spotList, "AccumulatePbrSpotLightSlot("));
    }

    [Fact]
    public void PbrDirectionalLoopAndShadowFactor_FollowComputeLights()
    {
        string lighting = Normalize(ExtractFunctionBody(LoadShaderSource("Lighting.fxh"), "ColorPair ComputeLights("));
        string pbr = Normalize(ExtractFunctionBody(LoadShaderSource("Pbr.fxh"), "ColorPair EvaluatePbrLights("));

        // The same loop over the directional lights, bounded by the same ceiling and the same count.
        const string loopHeader = "[unroll] for (int i = 0; i < MaxDirectionalLights; i++) { if (i >= numDirectionalLights) { break; }";
        Assert.Contains(loopHeader, lighting);
        Assert.Contains(loopHeader, pbr);

        // The shadow factor is computed once, scales ShadowedDirectionalLightIndex only, and only in the default shadow mode.
        const string shadowLines =
            "float lightOcclusionFactor = ShadowApplyMode > 0.5f ? 1.0f : shadowFactor;";
        Assert.Contains(shadowLines, lighting);
        Assert.Contains(shadowLines, pbr);
        Assert.Contains("float directionalShadowFactor = i == (int)ShadowedDirectionalLightIndex ? lightOcclusionFactor : 1.0f;", lighting);
        Assert.Contains("float directionalShadowFactor = i == (int)ShadowedDirectionalLightIndex ? lightOcclusionFactor : 1.0f;", pbr);
        Assert.Contains("result.ShadowFactor = (int)ShadowedDirectionalLightIndex < numDirectionalLights ? shadowFactor : 1.0f;", lighting);
        Assert.Contains("result.ShadowFactor = (int)ShadowedDirectionalLightIndex < numDirectionalLights ? shadowFactor : 1.0f;", pbr);
        Assert.Equal(1, CountOccurrences(pbr, "ComputeDirectionalShadowFactor("));
        // The lookup is offset along the geometric (interpolated vertex) normal ShadePbr hands over, not along surface.Normal, which a
        // normal map perturbs.
        Assert.Contains("ComputeDirectionalShadowFactor(worldPosition, shadowNormal);", pbr);
        Assert.Contains("ColorPair EvaluatePbrLights(in PbrSurface surface, float3 worldPosition, float3 shadowNormal, uniform int numDirectionalLights)", LoadShaderSource("Pbr.fxh"));
        Assert.Contains("EvaluatePbrLights(surface, positionWS, geometricNormal, (int)ActiveDirectionalLightCount)", Normalize(ExtractFunctionBody(LoadShaderSource("LitPbr.fx"), "float4 ShadePbr(")));

        // The point and spot lights are never shadowed.
        Assert.DoesNotContain("ShadowFactor", Normalize(ExtractFunctionBody(LoadShaderSource("Pbr.fxh"), "void AccumulatePbrPointLightSlot(")));
        Assert.DoesNotContain("ShadowFactor", Normalize(ExtractFunctionBody(LoadShaderSource("Pbr.fxh"), "void AccumulatePbrSpotLightSlot(")));
    }

    private static readonly Regex TechniqueRegex = new(
        @"TECHNIQUE\s*\(\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*,",
        RegexOptions.Compiled);

    [Fact]
    public void LitPbrEffect_DeclaresTheSixTechniquesAndTheirVertexColourVariants()
    {
        string source = LoadShaderSource("LitPbr.fx");

        var techniques = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in TechniqueRegex.Matches(source))
        {
            techniques.Add(match.Groups["name"].Value);
        }

        Assert.Equal(
            new[]
            {
                "LitPbr", "LitPbr_AlphaTest", "LitPbr_NormalMap", "LitPbr_NormalMap_AlphaTest",
                "LitPbr_Transparent", "LitPbr_NormalMap_Transparent",
                "LitPbr_VertexColor", "LitPbr_AlphaTest_VertexColor", "LitPbr_NormalMap_VertexColor", "LitPbr_NormalMap_AlphaTest_VertexColor",
                "LitPbr_Transparent_VertexColor", "LitPbr_NormalMap_Transparent_VertexColor",
            }.OrderBy(name => name),
            techniques.OrderBy(name => name));

        // Per-pixel lighting only (decision D5): the normal map techniques read the tangent, the others do not.
        Assert.Contains("TECHNIQUE(LitPbr, VSLitPbr, PSLitPbr);", source);
        Assert.Contains("TECHNIQUE(LitPbr_AlphaTest, VSLitPbr, PSLitPbrAlphaTest);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap, VSLitPbrTangent, PSLitPbrNormalMap);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap_AlphaTest, VSLitPbrTangent, PSLitPbrNormalMapAlphaTest);", source);
        Assert.Contains("TECHNIQUE(LitPbr_Transparent, VSLitPbr, PSLitPbrTransparent);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap_Transparent, VSLitPbrTangent, PSLitPbrNormalMapTransparent);", source);

        // The vertex colour variants (ADR-0295) take the same pixel shaders with a vertex shader that reads the colour.
        Assert.Contains("TECHNIQUE(LitPbr_VertexColor, VSLitPbrVc, PSLitPbr);", source);
        Assert.Contains("TECHNIQUE(LitPbr_AlphaTest_VertexColor, VSLitPbrVc, PSLitPbrAlphaTest);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap_VertexColor, VSLitPbrTangentVc, PSLitPbrNormalMap);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap_AlphaTest_VertexColor, VSLitPbrTangentVc, PSLitPbrNormalMapAlphaTest);", source);
        Assert.Contains("TECHNIQUE(LitPbr_Transparent_VertexColor, VSLitPbrVc, PSLitPbrTransparent);", source);
        Assert.Contains("TECHNIQUE(LitPbr_NormalMap_Transparent_VertexColor, VSLitPbrTangentVc, PSLitPbrNormalMapTransparent);", source);
    }

    [Fact]
    public void LitPbrEffect_TransparentTechniquesAttenuateOnlyTheDiffuseParts_BeforeTheShadowTint()
    {
        string source = LoadShaderSource("LitPbr.fx");

        // Only the transparent pixel shaders pass the alpha of the base colour as the diffuse opacity.
        Assert.Contains("baseColor, 1.0f);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbr(")));
        Assert.Contains("baseColor, 1.0f);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbrAlphaTest(")));
        Assert.Contains("baseColor, 1.0f);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbrNormalMap(")));
        Assert.Contains("baseColor, 1.0f);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbrNormalMapAlphaTest(")));
        Assert.Contains("baseColor, baseColor.a);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbrTransparent(")));
        Assert.Contains("baseColor, baseColor.a);", Normalize(ExtractFunctionBody(source, "float4 PSLitPbrNormalMapTransparent(")));
        Assert.DoesNotContain("ApplyAlphaTest", ExtractFunctionBody(source, "float4 PSLitPbrTransparent("));

        // Diffuse (direct and ambient) scaled by the opacity; specular and emissive added as they are; the tint comes after.
        string shade = Normalize(ExtractFunctionBody(source, "float4 ShadePbr("));
        Assert.Contains("PbrAmbient ambient = ComputePbrAmbient(surface, occlusion);", shade);
        Assert.Contains("lightResult.Diffuse * diffuseOpacity + lightResult.Specular + ambient.Diffuse * diffuseOpacity + ambient.Specular + emissive;", shade);
        Assert.True(
            shade.IndexOf("+ ambient.Specular + emissive;", StringComparison.Ordinal) < shade.IndexOf("ApplyShadowTint(", StringComparison.Ordinal),
            "The diffuse attenuation must happen before ApplyShadowTint.");
        Assert.Contains("return float4(color, baseColor.a);", shade);
    }

    [Fact]
    public void LitPbrEffect_DefinesTheBindingMacrosBeforeIncludingLighting()
    {
        string source = LoadShaderSource("LitPbr.fx");

        int environment = source.IndexOf("#define HAS_ENVIRONMENT_BINDINGS 1", StringComparison.Ordinal);
        int shadow = source.IndexOf("#define HAS_FORWARD_SHADOW_BINDINGS 1", StringComparison.Ordinal);
        int colorPipeline = source.IndexOf("#include \"ColorPipeline.fxh\"", StringComparison.Ordinal);
        int lighting = source.IndexOf("#include \"Lighting.fxh\"", StringComparison.Ordinal);
        int pbr = source.IndexOf("#include \"Pbr.fxh\"", StringComparison.Ordinal);
        int colorPipelineDeclaration = source.IndexOf("float ColorPipelineIsLinear ", StringComparison.Ordinal);

        Assert.True(environment >= 0 && shadow >= 0, "LitPbr.fx must define HAS_ENVIRONMENT_BINDINGS and HAS_FORWARD_SHADOW_BINDINGS.");
        Assert.True(environment < lighting, "HAS_ENVIRONMENT_BINDINGS must be defined before Lighting.fxh is included.");
        Assert.True(shadow < lighting, "HAS_FORWARD_SHADOW_BINDINGS must be defined before Lighting.fxh is included.");
        Assert.True(colorPipelineDeclaration >= 0 && colorPipelineDeclaration < colorPipeline, "ColorPipelineIsLinear must be declared before ColorPipeline.fxh.");
        Assert.True(colorPipeline < lighting, "ColorPipeline.fxh must precede Lighting.fxh, which calls DecodeColor.");
        Assert.True(lighting < pbr, "Pbr.fxh builds on Lighting.fxh and is included after it.");
    }

    [Fact]
    public void LitPbrEffect_DeclaresEveryConstantAndTextureTheEngineBindsOrTheIncludesRead()
    {
        string source = LoadShaderSource("LitPbr.fx");

        var constantNames = new List<string>
        {
            ShaderParameterNames.BaseColor,
            ShaderParameterNames.Metallic,
            ShaderParameterNames.Roughness,
            ShaderParameterNames.EmissiveColor,
            ShaderParameterNames.OcclusionStrength,
            ShaderParameterNames.AlphaCutoff,
            ShaderParameterNames.NormalScale,
            ShaderParameterNames.ClearCoat,
            ShaderParameterNames.ClearCoatRoughness,
            ShaderParameterNames.EmissiveShadowFactor,
            ShaderParameterNames.PbrMaterialAmbientColor,
            ShaderParameterNames.HasDetailTexture,
            ShaderParameterNames.DetailTiling,
            ShaderParameterNames.HasBaseColorTexture,
            ShaderParameterNames.HasMetallicRoughnessTexture,
            ShaderParameterNames.HasOcclusionTexture,
            ShaderParameterNames.HasEmissiveTexture,
            ShaderParameterNames.ColorPipelineIsLinear,
            ShaderParameterNames.EnvironmentCubeIsLinear,
            // Read by Lighting.fxh.
            ShaderParameterNames.DiffuseColor,
            ShaderParameterNames.SpecularColor,
            ShaderParameterNames.SpecularPower,
            ShaderParameterNames.EyePosition,
            ShaderParameterNames.AmbientColor,
            ShaderParameterNames.EnvironmentAmbientColor,
            ShaderParameterNames.EnvironmentSpecularIntensity,
            ShaderParameterNames.HasEnvironmentCubeTexture,
            ShaderParameterNames.UseFlatAmbientSource,
            ShaderParameterNames.HasLocalReflectionProbeTexture,
            ShaderParameterNames.HasSecondaryLocalReflectionProbeTexture,
            ShaderParameterNames.LocalReflectionProbeWeight,
            ShaderParameterNames.SecondaryLocalReflectionProbeWeight,
            ShaderParameterNames.LocalReflectionProbeInfluence,
            ShaderParameterNames.ActiveDirectionalLightCount,
            ShaderParameterNames.ActivePointLightCount,
            ShaderParameterNames.ActiveSpotLightCount,
            ShaderParameterNames.ActiveShadowLightCount,
            ShaderParameterNames.ShadowedDirectionalLightIndex,
            ShaderParameterNames.ShadowDepthBias,
            ShaderParameterNames.ShadowNormalBias,
            ShaderParameterNames.ShadowMapTexelSize,
            ShaderParameterNames.ReceiveShadows,
            ShaderParameterNames.ShadowApplyMode,
            ShaderParameterNames.ShadowTintColor,
            ShaderParameterNames.ShadowFilterRadius,
            ShaderParameterNames.ShadowFilterTaps,
            ShaderParameterNames.ShadowFadeWidth,
            ShaderParameterNames.ShadowLinearDepthNear,
            ShaderParameterNames.ShadowLinearDepthScale,
            ShaderParameterNames.ShadowLightViewProjection,
            ShaderParameterNames.World,
            ShaderParameterNames.WorldInverseTranspose,
            ShaderParameterNames.WorldViewProj,
        };
        constantNames.AddRange(ShaderParameterNames.DirectionalLightDirectionParameters);
        constantNames.AddRange(ShaderParameterNames.DirectionalLightDiffuseParameters);
        constantNames.AddRange(ShaderParameterNames.DirectionalLightSpecularParameters);
        constantNames.AddRange(ShaderParameterNames.PointLightPositionAndRangeParameters);
        constantNames.AddRange(ShaderParameterNames.PointLightDiffuseParameters);
        constantNames.AddRange(ShaderParameterNames.PointLightSpecularParameters);
        constantNames.AddRange(ShaderParameterNames.SpotLightPositionAndRangeParameters);
        constantNames.AddRange(ShaderParameterNames.SpotLightDirectionAndInnerConeCosParameters);
        constantNames.AddRange(ShaderParameterNames.SpotLightDiffuseParameters);
        constantNames.AddRange(ShaderParameterNames.SpotLightSpecularAndOuterConeCosParameters);

        string constants = ConstantsBlock(source);
        foreach (string name in constantNames)
        {
            Assert.True(
                Regex.IsMatch(constants, $@"^\s*float\w*\s+{name}\b", RegexOptions.Multiline),
                $"LitPbr.fx does not declare the constant '{name}'.");
        }

        // Fifteen textures, in the documented sampler order (16 pixel samplers are available on this backend; t12 and t13 are the
        // prefiltered atlases of the local probes, T7.1; t14 is the detail texture, ADR-0117).
        string[] textures =
        {
            ShaderParameterNames.BasColorTexture,
            ShaderParameterNames.NormalTexture,
            ShaderParameterNames.MetallicRoughnessTexture,
            ShaderParameterNames.EnvironmentCubeTexture,
            ShaderParameterNames.LocalReflectionProbeCubeTexture,
            ShaderParameterNames.SecondaryLocalReflectionProbeCubeTexture,
            ShaderParameterNames.ShadowMapTexture,
            ShaderParameterNames.OcclusionTexture,
            ShaderParameterNames.EmissiveTexture,
            ShaderParameterNames.IrradianceCubeTexture,
            ShaderParameterNames.PrefilteredSpecularAtlasTexture,
            ShaderParameterNames.BrdfLookupTexture,
            ShaderParameterNames.PrefilteredLocalReflectionProbeAtlasTexture,
            ShaderParameterNames.PrefilteredSecondaryLocalReflectionProbeAtlasTexture,
            ShaderParameterNames.DetailTexture,
        };
        for (int index = 0; index < textures.Length; index++)
        {
            bool cube = textures[index].EndsWith("CubeTexture", StringComparison.Ordinal);
            string macro = cube ? "DECLARE_CUBEMAP" : "DECLARE_TEXTURE";
            Assert.Contains($"{macro}({textures[index]}, {index});", source);
        }

        Assert.Equal(textures.Length, CountOccurrences(source, "DECLARE_TEXTURE(") + CountOccurrences(source, "DECLARE_CUBEMAP("));
    }

    [Fact]
    public void LitPbrEffect_KeepsTheLightingSlotsOfLitForwardAndGivesTheMaterialConstantsOwnSlots()
    {
        string pbr = LoadShaderSource("LitPbr.fx");
        string litForward = LoadShaderSource("LitForward.fx");

        // Every constant both shaders declare sits in the same slots, so the binders that fill the lighting, environment and
        // shadow constants address the two shaders alike.
        var declaration = new Regex(@"^\s*(?<type>float\w*)\s+(?<name>\w+)(?<annotations>[^;]*);", RegexOptions.Multiline);
        var litForwardDeclarations = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in declaration.Matches(ConstantsBlock(litForward)))
        {
            litForwardDeclarations[match.Groups["name"].Value] = Normalize(match.Value);
        }

        int shared = 0;
        foreach (Match match in declaration.Matches(ConstantsBlock(pbr)))
        {
            string name = match.Groups["name"].Value;

            // The detail texture constants (ADR-0117) keep the names of LitForward.fx, so that one material binds both, but not its
            // slots: c35.w and c36.x of the PBR layout belong to HasEmissiveTexture and the lighting block.
            if (name is "HasDetailTexture" or "DetailTiling")
            {
                Assert.Equal($"float {name};", Normalize(match.Value));
                continue;
            }

            if (litForwardDeclarations.TryGetValue(name, out string? litForwardLine))
            {
                Assert.Equal(litForwardLine, Normalize(match.Value));
                shared++;
            }
        }

        Assert.True(shared > 100, $"Only {shared} constants are shared with LitForward.fx.");

        // The PBR material constants take slots no other constant of the file uses, and each is written in the header.
        (string Name, string Slot)[] materialSlots =
        {
            ("NormalScale", "c29.w"),
            ("BaseColor", "c30"),
            ("Metallic", "c32.y"),
            ("Roughness", "c34.z"),
            ("OcclusionStrength", "c34.w"),
            ("HasBaseColorTexture", "c35.x"),
            ("HasMetallicRoughnessTexture", "c35.y"),
            ("HasOcclusionTexture", "c35.z"),
            ("HasEmissiveTexture", "c35.w"),
        };
        foreach (var (name, slot) in materialSlots)
        {
            Assert.Matches($@"float4? {name} _cb\({Regex.Escape(slot)}\);", pbr);
            Assert.Equal(2, CountOccurrences(pbr, $"_cb({slot})"));
            Assert.Matches($@"//\s+_cb\({Regex.Escape(slot)}\)\s+{name}\b", pbr);
        }
    }

    [Fact]
    public void LitPbrEffect_DecodesTheMaterialColoursOnceInsideShadePbrNeverInTheLightSlots()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string shade = ExtractFunctionBody(source, "float4 ShadePbr(");

        // The three decodings of ShadePbr (base colour, emissive, flat ambient of the material, ADR-0154) plus the two decodings of
        // the unprefiltered probe cubes (display colours, T7.1).
        Assert.Equal(5, CountOccurrences(source, "DecodeColor("));
        Assert.Contains("float3 linearBaseColor = DecodeColor(baseColor.rgb);", shade);
        Assert.Contains("emissive = DecodeColor(emissive);", shade);

        // The material colours reach EvaluatePbrLights decoded, as the surface; the light slots decode nothing.
        Assert.Contains("ComputePbrSurface(linearBaseColor, saturate(metallic), saturate(roughness), worldNormal, eyeVector)", shade);
        Assert.DoesNotContain("DecodeColor", LoadShaderSource("Pbr.fxh"));

        // The colours of Lighting.fxh's Blinn-Phong are never read.
        Assert.DoesNotContain("DiffuseColor", shade);
        Assert.DoesNotContain("SpecularColor", shade);
        Assert.DoesNotContain("SpecularPower", shade);
        Assert.DoesNotContain("MaterialDiffuseColor", source);
        Assert.DoesNotContain("ComputeLights(", source);
    }

    [Fact]
    public void LitPbrEffect_KeepsTheFlatAmbientOfPhase3AsTheFallbackWhileTheIblIsNotGenerated()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string flat = Normalize(ExtractFunctionBody(source, "PbrAmbient ComputePbrFlatAmbient("));
        string ambient = Normalize(ExtractFunctionBody(source, "PbrAmbient ComputePbrAmbient("));

        // HasIbl = 0: exactly the flat ambient of T3.2 (UseFlatAmbientSource honoured, ADR-0099), no specular part.
        Assert.Contains("(HasEnvironmentCubeTexture > 0.5f && UseFlatAmbientSource < 0.5f)", flat);
        Assert.Contains("SampleEnvironmentDiffuse(worldNormal) * EnvironmentAmbientColor", flat);
        Assert.Contains(": AmbientColor;", flat);
        Assert.Contains("result.Diffuse = ambient * occlusion * diffuseAlbedo;", flat);
        Assert.Contains("result.Specular = 0.0f;", flat);
        Assert.Contains("if (HasIbl < 0.5f) { return ComputePbrFlatAmbient(surface.Normal, surface.DiffuseAlbedo, occlusion); }", ambient);
        Assert.Contains("ComputePbrAmbient(surface, occlusion)", source);
    }

    [Fact]
    public void LitPbrEffect_ModulatesTheBaseTextureByTwiceTheDetailBeforeTheDecoding()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string baseColor = Normalize(ExtractFunctionBody(source, "float4 SamplePbrBaseColor("));

        // The formula of LitForward.fx (texture * 2 * detail(texCoord * DetailTiling)), applied to the texture sample only, under the
        // base texture flag, before the product with BaseColor. The decoding is not in this function: it comes after it, in ShadePbr.
        Assert.Contains("if (HasBaseColorTexture > 0.5f) {", baseColor);
        Assert.Contains("if (HasDetailTexture > 0.5f) { texel.rgb *= 2.0f * SAMPLE_TEXTURE(DetailTexture, texCoord * DetailTiling).rgb; }", baseColor);
        Assert.Contains("baseColor *= texel;", baseColor);
        Assert.DoesNotContain("DecodeColor", baseColor);
        Assert.Equal(1, CountOccurrences(source, "SAMPLE_TEXTURE(DetailTexture,"));
    }

    [Fact]
    public void LitPbrEffect_CombinesIrradianceAndPrefilteredRadianceWithTheSplitSumTerm()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string ambient = Normalize(ExtractFunctionBody(source, "PbrAmbient ComputePbrAmbient("));

        // irradiance x diffuse albedo (the irradiance cube holds E / pi: no further division), modulated by EnvironmentAmbientColor;
        // UseFlatAmbientSource keeps the flat diffuse colour and only the specular part comes from the atlas.
        Assert.Contains("float3 diffuseAmbient = AmbientColor; if (UseFlatAmbientSource < 0.5f) {", ambient);
        Assert.Contains("SAMPLE_CUBEMAP(IrradianceCubeTexture, IrradianceSampleDirection(surface.Normal)).rgb) * EnvironmentAmbientColor;", ambient);
        Assert.Contains("result.Diffuse = diffuseAmbient * occlusion * surface.DiffuseAlbedo;", ambient);

        // prefiltered(R, roughness) x (F0 * A + B), modulated by EnvironmentSpecularIntensity and by the occlusion.
        Assert.Contains("reflect(-surface.EyeVector, surface.Normal)", ambient);
        Assert.Contains("SampleIblPrefiltered(reflectionVector, surface.PerceptualRoughness, 0.0f)", ambient);
        Assert.Contains("SampleIblBrdf(surface.NoV, surface.PerceptualRoughness)", ambient);
        Assert.Contains("result.Specular = prefiltered * (surface.F0 * brdf.x + brdf.y) * (EnvironmentSpecularIntensity * occlusion);", ambient);

        // The table is read at (NoV, roughness) kept half a texel inside (A in x, B in y).
        string brdf = Normalize(ExtractFunctionBody(source, "float2 SampleIblBrdf("));
        Assert.Contains("clamp(float2(noV, roughness), IblBrdfHalfTexel, 1.0f - IblBrdfHalfTexel)", brdf);
        Assert.Contains("static const float IblBrdfHalfTexel = 0.5f / 64.0f;", source);
        Assert.Contains("SAMPLE_TEXTURE(BrdfLookupTexture, uv).rg", brdf);
    }

    [Fact]
    public void LitPbrEffect_ReadsThePrefilteredAtlasByRoughnessTimesFiveWithAManualInterpolationBetweenTwoBands()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string prefiltered = Normalize(ExtractFunctionBody(source, "float3 SampleIblPrefiltered("));
        string band = Normalize(ExtractFunctionBody(source, "float3 SampleIblPrefilteredBand("));

        // b = roughness * 5, the 5 being the number of bands minus one (a constant of the shader, never a texture size, never
        // LevelCount - 1); the bands floor(b) and min(floor(b) + 1, 5), interpolated by frac(b).
        Assert.Contains("static const float IblBandMax = 5.0f;", source);
        Assert.Contains("static const float IblBandCount = 6.0f;", source);
        Assert.Contains("float b = roughness * IblBandMax;", prefiltered);
        Assert.Contains("float lowBand = floor(b);", prefiltered);
        Assert.Contains("float highBand = min(lowBand + 1.0f, IblBandMax);", prefiltered);
        Assert.Contains("return lerp(low, high, frac(b));", prefiltered);
        Assert.DoesNotContain("LevelCount", source);

        // The debug constant forces band 0.
        Assert.Contains("if (IblForceBaseLevel > 0.5f) { b = 0.0f; }", prefiltered);

        // The latitude-longitude mapping of PanoramaEnvironmentGenerator.GetPanoramaUv (twin of IblCubeGenerator.GetAtlasUv) and the
        // band offset, the vertical coordinate kept half a texel of the 256-row band inside it.
        Assert.Contains("uv.x = 0.5f + atan2(direction.x, -direction.z) * IblInverseTwoPi;", prefiltered);
        Assert.Contains("uv.y = 0.5f - asin(clamp(direction.y, -1.0f, 1.0f)) * IblInversePi;", prefiltered);
        Assert.Contains("static const float IblBandHalfTexel = 0.5f / 256.0f;", source);
        Assert.Contains("float localV = clamp(uv.y, IblBandHalfTexel, 1.0f - IblBandHalfTexel);", band);
        Assert.Contains("float2 coord = float2(uv.x, (band + localV) / IblBandCount);", band);
        Assert.Contains("SAMPLE_TEXTURE(PrefilteredSpecularAtlasTexture, coord).rgb", band);
    }

    [Fact]
    public void LitPbrEffect_ReadsThePrefilteredLocalProbesByTheSameFunctionAsTheGlobalAtlas()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string constants = ConstantsBlock(source);

        // The probe atlases take t12 and t13 (the slot test above pins the DECLARE lines); their flags are plain constants.
        Assert.Equal("PrefilteredLocalReflectionProbeAtlasTexture", ShaderParameterNames.PrefilteredLocalReflectionProbeAtlasTexture);
        Assert.Equal("PrefilteredSecondaryLocalReflectionProbeAtlasTexture", ShaderParameterNames.PrefilteredSecondaryLocalReflectionProbeAtlasTexture);
        Assert.Matches(new Regex(@"^\s*float\s+HasPrefilteredLocalReflectionProbe;", RegexOptions.Multiline), constants);
        Assert.Matches(new Regex(@"^\s*float\s+HasPrefilteredSecondaryLocalReflectionProbe;", RegexOptions.Multiline), constants);

        // One band reader serves the three atlases, picked by the source argument: 0 global (t10), 1 primary probe (t12), 2 secondary (t13).
        string band = Normalize(ExtractFunctionBody(source, "float3 SampleIblPrefilteredBand("));
        Assert.Contains("SAMPLE_TEXTURE(PrefilteredSpecularAtlasTexture, coord).rgb", band);
        Assert.Contains("SAMPLE_TEXTURE(PrefilteredLocalReflectionProbeAtlasTexture, coord).rgb", band);
        Assert.Contains("SAMPLE_TEXTURE(PrefilteredSecondaryLocalReflectionProbeAtlasTexture, coord).rgb", band);
        Assert.Equal(1, CountOccurrences(source, "float3 SampleIblPrefiltered("));
        Assert.Equal(1, CountOccurrences(source, "PrefilteredLocalReflectionProbeAtlasTexture, coord"));

        // Each probe is read once, by that function, with the roughness of the surface, and only when its atlas exists; otherwise the
        // unprefiltered cube is read. The IBL colour rule is applied once (IblToViewSpace around the call, nothing inside).
        string ambient = Normalize(ExtractFunctionBody(source, "PbrAmbient ComputePbrAmbient("));
        Assert.Contains("if (HasPrefilteredLocalReflectionProbe > 0.5f) { probe = IblToViewSpace(SampleIblPrefiltered(reflectionVector, surface.PerceptualRoughness, 1.0f)); }", ambient);
        Assert.Contains("if (HasPrefilteredSecondaryLocalReflectionProbe > 0.5f) { probe = IblToViewSpace(SampleIblPrefiltered(reflectionVector, surface.PerceptualRoughness, 2.0f)); }", ambient);

        // The blend with the global radiance is the one of SampleEnvironmentReflection (Lighting.fxh): weights normalised by their
        // total, then lerp by LocalReflectionProbeInfluence.
        Assert.Contains("localReflection /= max(localWeightTotal, 0.0001f);", ambient);
        Assert.Contains("prefiltered = lerp(prefiltered, localReflection, saturate(LocalReflectionProbeInfluence));", ambient);

        // The forced band applies to the probes too: it lives in SampleIblPrefiltered, not at the call sites.
        Assert.Contains("if (IblForceBaseLevel > 0.5f) { b = 0.0f; }", Normalize(ExtractFunctionBody(source, "float3 SampleIblPrefiltered(")));

        // LitForward keeps the unprefiltered path: it declares none of the new names.
        string forward = LoadShaderSource("LitForward.fx");
        Assert.DoesNotContain("PrefilteredLocalReflectionProbe", forward);
        Assert.DoesNotContain("HasPrefiltered", forward);
        Assert.DoesNotContain("HasPrefiltered", LoadShaderSource("Lighting.fxh"));
    }

    [Fact]
    public void LitPbrEffect_NeverReadsTheIblThroughACubeLevelNorDecodesAnIblSample()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string pbr = LoadShaderSource("Pbr.fxh");

        // The OpenGL chain ignores the level of a cube sample (ADR-0110): the IBL never uses it.
        Assert.DoesNotContain("texCUBElod", source);
        Assert.DoesNotContain("SAMPLE_CUBEMAP_LEVEL", source);
        Assert.DoesNotContain("SAMPLE_CUBEMAP_LEVEL", pbr);

        // The generated cubes are linear light: nothing of the IBL is decoded. DecodeColor stays at its three uses of ShadePbr (base
        // colour, emissive, flat ambient of the material, ADR-0154) and the two of the probe cubes.
        Assert.Equal(5, CountOccurrences(source, "DecodeColor("));
        Assert.DoesNotContain("DecodeEnvironmentCube", source);
        foreach (string function in new[] { "float3 SampleIblPrefilteredBand(", "float3 SampleIblPrefiltered(", "float2 SampleIblBrdf(" })
        {
            string body = ExtractFunctionBody(source, function);
            Assert.DoesNotContain("DecodeColor", body);
            Assert.DoesNotContain("DecodeEnvironmentCube", body);
        }

        // Legacy re-encodes the linear IBL samples to display colours before combining them; LinearHdr leaves them alone.
        string toView = Normalize(ExtractFunctionBody(source, "float3 IblToViewSpace("));
        Assert.Contains("return ColorPipelineIsLinear > 0.5f ? linearLight : pow(max(linearLight, 0.0f), IblLegacyEncodeExponent);", toView);
        Assert.Contains("static const float IblLegacyEncodeExponent = 1.0f / 2.2f;", source);
        string ambient = Normalize(ExtractFunctionBody(source, "PbrAmbient ComputePbrAmbient("));
        Assert.Contains("IblToViewSpace(SAMPLE_CUBEMAP(IrradianceCubeTexture, IrradianceSampleDirection(surface.Normal)).rgb)", ambient);
        Assert.Contains("IblToViewSpace(SampleIblPrefiltered(reflectionVector, surface.PerceptualRoughness, 0.0f))", ambient);
        // The only decodings left in the ambient are those of the unprefiltered cubes of the local probes (slots t4 and t5).
        Assert.Equal(2, CountOccurrences(ambient, "DecodeColor("));
        Assert.Contains("DecodeColor(SAMPLE_CUBEMAP(LocalReflectionProbeCubeTexture, reflectionVector).rgb)", ambient);
        Assert.Contains("DecodeColor(SAMPLE_CUBEMAP(SecondaryLocalReflectionProbeCubeTexture, reflectionVector).rgb)", ambient);
    }

    [Fact]
    public void LitPbrEffect_DeclaresTheIblConstantsAndKeepsLitForwardWithoutThem()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string constants = ConstantsBlock(source);

        Assert.Matches(new Regex(@"^\s*float\s+HasIbl;", RegexOptions.Multiline), constants);
        Assert.Matches(new Regex(@"^\s*float\s+IblForceBaseLevel;", RegexOptions.Multiline), constants);
        Assert.Equal("HasIbl", ShaderParameterNames.HasIbl);
        Assert.Equal("IblForceBaseLevel", ShaderParameterNames.IblForceBaseLevel);

        // The binder serves only shaders that declare HasIbl: LitForward (and Lighting.fxh) never do.
        Assert.DoesNotContain("HasIbl", LoadShaderSource("LitForward.fx"));
        Assert.DoesNotContain("HasIbl", LoadShaderSource("Lighting.fxh"));
        Assert.DoesNotContain("IrradianceCubeTexture", LoadShaderSource("LitForward.fx"));

        // PbrSurface carries the roughness the material gives (not the raised one), which the atlas and the table read.
        string pbr = LoadShaderSource("Pbr.fxh");
        Assert.Contains("surface.PerceptualRoughness = roughness;", pbr);
    }

    [Fact]
    public void LitPbrMaterial_OffersTheDebugForceBaseLevelSwitch_OffByDefault()
    {
        Assert.False(CasaEngine.Framework.Materials.Runtime.LitPbrMaterial.DebugForceIblBaseLevel);
    }

    [Fact]
    public void LitPbrEffect_ShadowsTheEmissiveByEmissiveShadowFactor_WithoutAReservedSlot()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string shade = Normalize(ExtractFunctionBody(source, "float4 ShadePbr("));

        // ADR-0126: the emissive is scaled by lerp(1, s, EmissiveShadowFactor), s being the shadow factor the pixel receives in the
        // active mode (the visibility by default, the shadow tint in MultiplyLitColor). Nothing happens at 0.
        Assert.Contains("if (EmissiveShadowFactor > 0.0f)", shade);
        Assert.Contains("float3 emissiveShadow = ShadowApplyMode > 0.5f ? ComputeShadowTint(lightResult.ShadowFactor) : float3(lightResult.ShadowFactor, lightResult.ShadowFactor, lightResult.ShadowFactor);", shade);
        Assert.Contains("emissive *= lerp(float3(1.0f, 1.0f, 1.0f), emissiveShadow, saturate(EmissiveShadowFactor));", shade);

        // It follows the light evaluation (it needs the factor) and precedes the sum and the tint, which both read the shadowed emissive.
        int lights = shade.IndexOf("EvaluatePbrLights(", StringComparison.Ordinal);
        int modulation = shade.IndexOf("emissive *= lerp(", StringComparison.Ordinal);
        int sum = shade.IndexOf("+ ambient.Specular + emissive;", StringComparison.Ordinal);
        Assert.True(lights >= 0 && modulation >= 0 && lights < modulation && modulation < sum, "The emissive is shadowed after EvaluatePbrLights and before the sum.");

        // A plain constant like HasIbl: no _cb slot.
        Assert.Matches(@"float EmissiveShadowFactor;", source);
        Assert.DoesNotContain("EmissiveShadowFactor _cb", source);
        Assert.Equal("EmissiveShadowFactor", ShaderParameterNames.EmissiveShadowFactor);
    }

    [Fact]
    public void LitPbrEffect_AddsTheFlatAmbientOfTheMaterialToTheBaseColour_WithoutOcclusionNorASlot_AndTheOtherEffectsDoNotRead()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string shade = Normalize(ExtractFunctionBody(source, "float4 ShadePbr("));

        // ADR-0154: base colour (decoded, detail included) x decoded ambient colour x diffuseOpacity, behind a guard; no occlusion.
        Assert.Matches(@"float3 PbrMaterialAmbientColor;", source);
        Assert.DoesNotContain("PbrMaterialAmbientColor _cb", source);
        Assert.Contains("if (dot(PbrMaterialAmbientColor, float3(1.0f, 1.0f, 1.0f)) > 0.0f)", shade);
        Assert.Contains("DecodeColor(PbrMaterialAmbientColor)", shade);
        Assert.Contains("float3 materialAmbient = linearBaseColor * DecodeColor(PbrMaterialAmbientColor) * diffuseOpacity;", shade);
        Assert.DoesNotContain("occlusion * DecodeColor(PbrMaterialAmbientColor)", shade);
        Assert.DoesNotContain("DecodeColor(PbrMaterialAmbientColor) * occlusion", shade);

        // It is added after the shadow tint of the pixel and receives the tint of the MultiplyLitColor mode explicitly. Nothing
        // stands between the sum of the terms and the tint: a branch there changes the code compiled for the tint, and the pixels
        // of a material without the key no longer match the ones of the shader without the key, bit for bit.
        Assert.Contains("if (ShadowApplyMode > 0.5f) { materialAmbient *= ComputeShadowTint(lightResult.ShadowFactor); } color += materialAmbient;", shade);
        int sum = shade.IndexOf("+ emissive;", StringComparison.Ordinal);
        int tint = shade.IndexOf("color = ApplyShadowTint(color, emissive, lightResult.ShadowFactor);", StringComparison.Ordinal);
        int guard = shade.IndexOf("if (dot(PbrMaterialAmbientColor", StringComparison.Ordinal);
        Assert.True(sum >= 0 && tint > sum && guard > tint, "The flat ambient is added after the sum and after the shadow tint.");
        Assert.DoesNotContain("PbrMaterialAmbientColor", shade.Substring(sum, tint - sum));
        Assert.DoesNotContain("if (", shade.Substring(sum, tint - sum));

        // The skinned path and LitForward.fx do not read it (their MaterialAmbientColor is another uniform, with another meaning).
        Assert.DoesNotContain("PbrMaterialAmbientColor", LoadShaderSource("skinEffect.fx"));
        Assert.DoesNotContain("PbrMaterialAmbientColor", LoadShaderSource("LitForward.fx"));
        Assert.Equal("PbrMaterialAmbientColor", ShaderParameterNames.PbrMaterialAmbientColor);
    }

    [Fact]
    public void LitPbrEffect_UsesTheLitForwardShadowFunctionsAndModesAndDoesNotClampItsOutput()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string shade = ExtractFunctionBody(source, "float4 ShadePbr(");

        // The shadow functions are the ones of Lighting.fxh (shared with LitForward.fx), not redefined here.
        Assert.DoesNotContain("float ComputeDirectionalShadowFactor(", source);
        Assert.DoesNotContain("float SampleDirectionalShadowPcf(", source);
        Assert.DoesNotContain("float3 ApplyShadowTint(", source);

        // Default mode: EvaluatePbrLights scales the shadowed light. MultiplyLitColor (ADR-0102): the pixel colour excluding
        // the emissive part is tinted, with the factor the light evaluation computed.
        Assert.Contains("(int)ActiveDirectionalLightCount", shade);
        Assert.Contains("color = ApplyShadowTint(color, emissive, lightResult.ShadowFactor);", shade);

        // Unclamped output, alpha = the alpha of the base colour.
        Assert.Contains("return float4(color, baseColor.a);", shade);
        Assert.DoesNotContain("saturate(color", source);
        Assert.DoesNotContain("saturate(lightResult", source);
    }

    [Fact]
    public void LitPbrEffect_AlphaTestsOnlyInTheAlphaTestPixelShaders()
    {
        string source = LoadShaderSource("LitPbr.fx");

        Assert.Equal(2, CountOccurrences(source, "ApplyAlphaTest(baseColor.a);"));
        Assert.DoesNotContain("ApplyAlphaTest", ExtractFunctionBody(source, "float4 PSLitPbr("));
        Assert.DoesNotContain("ApplyAlphaTest", ExtractFunctionBody(source, "float4 PSLitPbrNormalMap("));
        Assert.Contains("ApplyAlphaTest(baseColor.a);", ExtractFunctionBody(source, "float4 PSLitPbrAlphaTest("));
        Assert.Contains("ApplyAlphaTest(baseColor.a);", ExtractFunctionBody(source, "float4 PSLitPbrNormalMapAlphaTest("));

        // The normal map techniques scale the tangent-space normal by NormalScale; the others never sample the normal texture.
        Assert.Contains("normalMap.xy *= NormalScale;", source);
        Assert.Equal(1, CountOccurrences(source, "SAMPLE_TEXTURE(NormalTexture,"));
        Assert.Contains(
            "ComputePerturbedNormal(pin.TexCoord, pin.NormalWS, pin.TangentWS, pin.BitangentWS)",
            ExtractFunctionBody(source, "float4 PSLitPbrNormalMap("));
    }

    [Fact]
    public void ShaderParameterNames_CarryThePbrMaterialConstants()
    {
        Assert.Equal("BaseColor", ShaderParameterNames.BaseColor);
        Assert.Equal("Metallic", ShaderParameterNames.Metallic);
        Assert.Equal("Roughness", ShaderParameterNames.Roughness);
        Assert.Equal("OcclusionStrength", ShaderParameterNames.OcclusionStrength);
        Assert.Equal("NormalScale", ShaderParameterNames.NormalScale);
        Assert.Equal("MetallicRoughnessTexture", ShaderParameterNames.MetallicRoughnessTexture);
        Assert.Equal("OcclusionTexture", ShaderParameterNames.OcclusionTexture);
        Assert.Equal("EmissiveTexture", ShaderParameterNames.EmissiveTexture);
        Assert.Equal("HasBaseColorTexture", ShaderParameterNames.HasBaseColorTexture);
        Assert.Equal("HasMetallicRoughnessTexture", ShaderParameterNames.HasMetallicRoughnessTexture);
        Assert.Equal("HasOcclusionTexture", ShaderParameterNames.HasOcclusionTexture);
        Assert.Equal("HasEmissiveTexture", ShaderParameterNames.HasEmissiveTexture);
    }

    // The text between BEGIN_CONSTANTS and END_CONSTANTS: the declared constants, without the header comment.
    private static string ConstantsBlock(string source)
    {
        int begin = source.IndexOf("BEGIN_CONSTANTS", StringComparison.Ordinal);
        int end = source.IndexOf("END_CONSTANTS", StringComparison.Ordinal);
        Assert.True(begin >= 0 && end > begin, "BEGIN_CONSTANTS / END_CONSTANTS not found.");
        return source[begin..end];
    }

    private static string ExtractFunctionBody(string source, string signaturePrefix)
    {
        int signature = source.IndexOf(signaturePrefix, StringComparison.Ordinal);
        Assert.True(signature >= 0, $"{signaturePrefix} not found.");

        int open = source.IndexOf('{', signature);
        int depth = 0;
        for (int index = open; index < source.Length; index++)
        {
            if (source[index] == '{')
            {
                depth++;
            }
            else if (source[index] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return source[(open + 1)..index];
                }
            }
        }

        throw new InvalidOperationException($"Unbalanced braces after {signaturePrefix}.");
    }

    // The function body up to its final accumulation call, whitespace-normalised: what is compared is the attenuation, not
    // the BRDF that follows it.
    private static string BodyBeforeFinalCall(string body, string callPrefix)
    {
        int call = body.LastIndexOf(callPrefix, StringComparison.Ordinal);
        Assert.True(call >= 0, $"{callPrefix} not found.");
        return Normalize(body[..call]);
    }

    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string LoadShaderSource(string shaderFileName)
    {
        string shaderPath = Path.Combine(FindRepositoryRoot(), "CasaEngine", "Content", "Shaders", shaderFileName);
        return File.ReadAllText(shaderPath).Replace("\r\n", "\n");
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root from the test output directory.");
    }
}
