//-----------------------------------------------------------------------------
// LitForward.fx
//
// Microsoft XNA Community Game Platform
// Copyright (C) Microsoft Corporation. All rights reserved.
//-----------------------------------------------------------------------------

#include "Macros.fxh"


DECLARE_TEXTURE(Texture, 0);
DECLARE_TEXTURE(NormalTexture, 1);
DECLARE_CUBEMAP(ReflectionCubeTexture, 2);
DECLARE_CUBEMAP(EnvironmentCubeTexture, 3);
DECLARE_CUBEMAP(LocalReflectionProbeCubeTexture, 4);
DECLARE_CUBEMAP(SecondaryLocalReflectionProbeCubeTexture, 5);
DECLARE_TEXTURE(ShadowMapTexture, 6);
DECLARE_TEXTURE(DetailTexture, 7);


BEGIN_CONSTANTS

    float4 DiffuseColor _vs(c0) _ps(c1) _cb(c0);
    float3 EmissiveColor _vs(c1) _ps(c2) _cb(c1);
    float3 SpecularColor _vs(c2) _ps(c3) _cb(c2);
    float SpecularPower _vs(c3) _ps(c4) _cb(c2.w);

    float3 DirLight0Direction _vs(c4) _ps(c5) _cb(c3);
    float3 DirLight0DiffuseColor _vs(c5) _ps(c6) _cb(c4);
    float3 DirLight0SpecularColor _vs(c6) _ps(c7) _cb(c5);

    float3 DirLight1Direction _vs(c7) _ps(c8) _cb(c6);
    float3 DirLight1DiffuseColor _vs(c8) _ps(c9) _cb(c7);
    float3 DirLight1SpecularColor _vs(c9) _ps(c10) _cb(c8);

    float3 DirLight2Direction _vs(c10) _ps(c11) _cb(c9);
    float3 DirLight2DiffuseColor _vs(c11) _ps(c12) _cb(c10);
    float3 DirLight2SpecularColor _vs(c12) _ps(c13) _cb(c11);

    float3 DirLight3Direction _vs(c13) _ps(c14) _cb(c12);
    float3 DirLight3DiffuseColor _vs(c14) _ps(c15) _cb(c13);
    float3 DirLight3SpecularColor _vs(c15) _ps(c16) _cb(c14);

    float3 DirLight4Direction _vs(c16) _ps(c17) _cb(c15);
    float3 DirLight4DiffuseColor _vs(c17) _ps(c18) _cb(c16);
    float3 DirLight4SpecularColor _vs(c18) _ps(c19) _cb(c17);

    float3 DirLight5Direction _vs(c19) _ps(c20) _cb(c18);
    float3 DirLight5DiffuseColor _vs(c20) _ps(c21) _cb(c19);
    float3 DirLight5SpecularColor _vs(c21) _ps(c22) _cb(c20);

    float3 DirLight6Direction _vs(c22) _ps(c23) _cb(c21);
    float3 DirLight6DiffuseColor _vs(c23) _ps(c24) _cb(c22);
    float3 DirLight6SpecularColor _vs(c24) _ps(c25) _cb(c23);

    float3 DirLight7Direction _vs(c25) _ps(c26) _cb(c24);
    float3 DirLight7DiffuseColor _vs(c26) _ps(c27) _cb(c25);
    float3 DirLight7SpecularColor _vs(c27) _ps(c28) _cb(c26);

    float ActiveDirectionalLightCount _ps(c29) _cb(c27.x);
    float ActivePointLightCount _vs(c29) _ps(c29) _cb(c27.y);
    float ActiveSpotLightCount _vs(c29) _ps(c29) _cb(c27.z);

    float4 PointLight0PositionAndRange;
    float4 PointLight1PositionAndRange;
    float4 PointLight2PositionAndRange;
    float4 PointLight3PositionAndRange;
    float4 PointLight4PositionAndRange;
    float4 PointLight5PositionAndRange;
    float4 PointLight6PositionAndRange;
    float4 PointLight7PositionAndRange;
    float4 PointLight0DiffuseColor;
    float4 PointLight1DiffuseColor;
    float4 PointLight2DiffuseColor;
    float4 PointLight3DiffuseColor;
    float4 PointLight4DiffuseColor;
    float4 PointLight5DiffuseColor;
    float4 PointLight6DiffuseColor;
    float4 PointLight7DiffuseColor;
    float4 PointLight0SpecularColor;
    float4 PointLight1SpecularColor;
    float4 PointLight2SpecularColor;
    float4 PointLight3SpecularColor;
    float4 PointLight4SpecularColor;
    float4 PointLight5SpecularColor;
    float4 PointLight6SpecularColor;
    float4 PointLight7SpecularColor;
    float4 SpotLight0PositionAndRange;
    float4 SpotLight1PositionAndRange;
    float4 SpotLight2PositionAndRange;
    float4 SpotLight3PositionAndRange;
    float4 SpotLight4PositionAndRange;
    float4 SpotLight5PositionAndRange;
    float4 SpotLight6PositionAndRange;
    float4 SpotLight7PositionAndRange;
    float4 SpotLight0DirectionAndInnerConeCos;
    float4 SpotLight1DirectionAndInnerConeCos;
    float4 SpotLight2DirectionAndInnerConeCos;
    float4 SpotLight3DirectionAndInnerConeCos;
    float4 SpotLight4DirectionAndInnerConeCos;
    float4 SpotLight5DirectionAndInnerConeCos;
    float4 SpotLight6DirectionAndInnerConeCos;
    float4 SpotLight7DirectionAndInnerConeCos;
    float4 SpotLight0DiffuseColor;
    float4 SpotLight1DiffuseColor;
    float4 SpotLight2DiffuseColor;
    float4 SpotLight3DiffuseColor;
    float4 SpotLight4DiffuseColor;
    float4 SpotLight5DiffuseColor;
    float4 SpotLight6DiffuseColor;
    float4 SpotLight7DiffuseColor;
    float4 SpotLight0SpecularColorAndOuterConeCos;
    float4 SpotLight1SpecularColorAndOuterConeCos;
    float4 SpotLight2SpecularColorAndOuterConeCos;
    float4 SpotLight3SpecularColorAndOuterConeCos;
    float4 SpotLight4SpecularColorAndOuterConeCos;
    float4 SpotLight5SpecularColorAndOuterConeCos;
    float4 SpotLight6SpecularColorAndOuterConeCos;
    float4 SpotLight7SpecularColorAndOuterConeCos;

    float3 EyePosition _vs(c28) _ps(c30) _cb(c28);
    float AlphaCutoff _ps(c31) _cb(c28.w);
    float3 AmbientColor _ps(c32) _cb(c29);
    float3 MaterialAmbientColor _ps(c33) _cb(c30);
    float3 EnvironmentAmbientColor _ps(c34) _cb(c31);
    float EnvironmentSpecularIntensity _ps(c35) _cb(c31.w);
    float HasEnvironmentCubeTexture _ps(c36) _cb(c32.x);
    float HasMaterialReflectionCube _ps(c36) _cb(c32.y);
    float UseFlatAmbientSource _ps(c36) _cb(c32.z);
    float ColorPipelineIsLinear _vs(c29) _ps(c36) _cb(c32.w);
    float HasLocalReflectionProbeTexture _ps(c37) _cb(c33.x);
    float HasSecondaryLocalReflectionProbeTexture _ps(c37) _cb(c33.y);
    float LocalReflectionProbeWeight _ps(c37) _cb(c33.z);
    float SecondaryLocalReflectionProbeWeight _ps(c37) _cb(c33.w);
    float LocalReflectionProbeInfluence _ps(c38) _cb(c34.x);
    float EnvironmentCubeIsLinear _ps(c38) _cb(c34.y);
    float ReflectionAddAmount _ps(c39) _cb(c35.x);
    float ReflectionMultiplyBase _ps(c39) _cb(c35.y);
    float ReflectionMultiplyFactor _ps(c39) _cb(c35.z);
    float HasDetailTexture _ps(c39) _cb(c35.w);
    float DetailTiling _ps(c40) _cb(c36.x);
    float ActiveShadowLightCount _ps(c100) _cb(c90.x);
    float ShadowedDirectionalLightIndex _ps(c100) _cb(c90.y);
    float ShadowDepthBias _ps(c100) _cb(c90.z);
    float ShadowNormalBias _ps(c100) _cb(c90.w);
    float2 ShadowMapTexelSize _ps(c101) _cb(c91.xy);
    float ReceiveShadows _ps(c101) _cb(c91.z);
    float ShadowApplyMode _ps(c101) _cb(c91.w);
    float3 ShadowTintColor _ps(c106) _cb(c96);
    float ShadowFilterRadius _ps(c106) _cb(c96.w);
    float ShadowFadeWidth _ps(c107) _cb(c97.x);
    float ShadowFilterTaps _ps(c107) _cb(c97.y);
    float ShadowLinearDepthNear _ps(c107) _cb(c97.z);
    float ShadowLinearDepthScale _ps(c107) _cb(c97.w);
    float FogMode;
    float3 FogColor;
    float4 FogDistanceParameters;
    float4 FogHeightParameters;
    float FogDisabled;
    // Depth warp (ADR-0322), written by DepthWarpShaderBinder at every draw: see DepthWarp.fxh.
    float4 WarpEyeStrength;
    float4 WarpForwardPivot;
    float4 WarpViewProjRowY;
    // Camera occlusion dither (ADR-0394), written by CameraOcclusionShaderBinder at every draw: see CameraOcclusionDither.fxh.
    float4 CameraOcclusionDither;
    // The tint of the render group (ADR-0436), written by GroupTintShaderBinder around a tinted draw: see GroupTint.fxh.
    float4 GroupTint;

    // The texture coordinate transform (ADR-0324), written at every draw: see UvTransform.fxh.
    float4 UvTransform = float4(1, 1, 0, 0);
    // The wrap sub-rectangle (ADR-0325), written at every draw: UvWrapRect xy min, zw size (zero = off); UvWrapClamp xy lower, zw upper bound.
    float4 UvWrapRect;
    float4 UvWrapClamp;

    float4x4 World _vs(c34) _cb(c33);
    float3x3 WorldInverseTranspose _vs(c38) _cb(c37);
    float4x4 ShadowLightViewProjection _ps(c102) _cb(c92);

MATRIX_CONSTANTS

    float4x4 WorldViewProj _vs(c31) _cb(c0);

END_CONSTANTS


#include "ColorPipeline.fxh"
#include "Fog.fxh"
#include "DepthWarp.fxh"
#include "CameraOcclusionDither.fxh"
#include "GroupTint.fxh"
#include "UvTransform.fxh"

#define HAS_ENVIRONMENT_BINDINGS 1
#define HAS_FORWARD_SHADOW_BINDINGS 1
#include "Structures.fxh"
#include "Lighting.fxh"


// The diffuse colour a pixel lighting vertex shader passes, with the tint of the render group (ADR-0436). The pixel shaders multiply
// the texel by it, so it is the modulation colour of the surface: the vertex colour, or 1 without one. The product is decoded after
// the tint. The techniques of vertex lighting and without lighting, which no engine material selects, are not tinted.
float3 TintedVertexDiffuse(float3 vertexColor)
{
    return DecodeColor(ApplyGroupTint(vertexColor));
}


// Without a vertex colour and without a tint, exactly 1: the decoding of 1 is not exact on every driver.
float3 TintedWhiteDiffuse()
{
    return GroupTint.w > 0.0f ? TintedVertexDiffuse(1.0f) : 1.0f;
}


void ApplyAlphaTest(float alpha)
{
    if (AlphaCutoff > 0.0f)
    {
        clip(alpha - AlphaCutoff);
    }
}


// The base colour, modulated by the optional detail texture: texture * 2 * detail(texCoord * DetailTiling) on the colour
// channels, so a mid-grey detail texel leaves the base colour unchanged. The alpha channel is left untouched.
float4 SampleBaseTexture(float2 texCoord)
{
    float4 baseColor = SAMPLE_TEXTURE(Texture, texCoord);
    if (HasDetailTexture > 0.5f)
    {
        baseColor.rgb *= 2.0f * SAMPLE_TEXTURE(DetailTexture, texCoord * DetailTiling).rgb;
    }

    // The base colour is a display colour: it is decoded after its modulation by the detail texture, never the detail sample
    // alone (mid-grey detail is neutral in display space only).
    baseColor.rgb = DecodeColor(baseColor.rgb);

    return baseColor;
}


// The ambient term carries the material's DiffuseColor tint but not the base (texture) colour:
// ComposeLitSurfaceColor multiplies (direct + ambient) by the base colour, once.
float3 ComputeBaseAmbientTerm(float3 worldNormal)
{
    float3 ambientTerm = (HasEnvironmentCubeTexture > 0.5f && UseFlatAmbientSource < 0.5f)
        ? ComputeEnvironmentDiffuseTerm(SampleEnvironmentDiffuse(worldNormal) * EnvironmentAmbientColor, MaterialAmbientColor)
        : ComputeAmbientTerm(AmbientColor, MaterialAmbientColor);
    return MaterialDiffuseColor() * ambientTerm;
}


float3 ComputeDirectDiffuse(ColorPair lightResult)
{
    return max(lightResult.Diffuse - MaterialEmissiveColor(), 0.0f);
}


float3 ComputeReflectionContribution(float3 eyeVector, float3 worldNormal)
{
    float3 reflectionVector = normalize(reflect(-eyeVector, worldNormal));
    float3 reflectionColor = HasMaterialReflectionCube > 0.5f
        ? DecodeColor(SAMPLE_CUBEMAP(ReflectionCubeTexture, reflectionVector).rgb)
        : SampleEnvironmentReflection(reflectionVector);
    return reflectionColor * saturate(MaterialSpecularColor());
}


float3 ApplyReflectionContribution(float3 surfaceColor, float3 reflectionContribution)
{
    return surfaceColor * (ReflectionMultiplyBase + reflectionContribution * ReflectionMultiplyFactor)
        + reflectionContribution * ReflectionAddAmount;
}


// ApplyReflectionContribution, then the shadow tint on the non-emissive part of its linear form
// surface * (base + reflection * factor) + reflection * add: the emissive part of the surface is carried by
// emissiveColor * (base + reflection * factor) and is left untinted. With ShadowApplyMode = 0 the result is exactly
// ApplyReflectionContribution.
float3 ApplyReflectionContributionWithShadowTint(float3 surfaceColor, float3 emissiveColor, float3 reflectionContribution, float shadowFactor)
{
    float3 reflected = ApplyReflectionContribution(surfaceColor, reflectionContribution);

    if (ShadowApplyMode > 0.5f)
    {
        float3 emissiveReflected = emissiveColor * (ReflectionMultiplyBase + reflectionContribution * ReflectionMultiplyFactor);
        reflected += (ComputeShadowTint(shadowFactor) - 1.0f) * (reflected - emissiveReflected);
    }

    return reflected;
}


// Vertex shader: basic.
VSOutput VSBasic(VSInput vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutput(vin.Position);
    SetCommonVSOutputParams;
    
    return vout;
}


// Vertex shader: vertex color.
VSOutput VSBasicVc(VSInputVc vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutput(vin.Position);
    SetCommonVSOutputParams;
    
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: texture.
VSOutputTx VSBasicTx(VSInputTx vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutput(vin.Position);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);

    return vout;
}


// Vertex shader: texture + vertex color.
VSOutputTx VSBasicTxVc(VSInputTxVc vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutput(vin.Position);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: vertex lighting.
VSOutput VSBasicVertexLighting(VSInputNm vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 3);
    SetCommonVSOutputParams;
    
    return vout;
}


// Vertex shader: vertex lighting + vertex color.
VSOutput VSBasicVertexLightingVc(VSInputNmVc vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 3);
    SetCommonVSOutputParams;
    
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: vertex lighting + texture.
VSOutputTx VSBasicVertexLightingTx(VSInputNmTx vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 3);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);

    return vout;
}


// Vertex shader: vertex lighting + texture + vertex color.
VSOutputTx VSBasicVertexLightingTxVc(VSInputNmTxVc vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 3);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: one light.
VSOutput VSBasicOneLight(VSInputNm vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 1);
    SetCommonVSOutputParams;
    
    return vout;
}


// Vertex shader: one light + vertex color.
VSOutput VSBasicOneLightVc(VSInputNmVc vin)
{
    VSOutput vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 1);
    SetCommonVSOutputParams;
    
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: one light + texture.
VSOutputTx VSBasicOneLightTx(VSInputNmTx vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 1);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);

    return vout;
}


// Vertex shader: one light + texture + vertex color.
VSOutputTx VSBasicOneLightTxVc(VSInputNmTxVc vin)
{
    VSOutputTx vout;
    
    CommonVSOutput cout = ComputeCommonVSOutputWithLighting(vin.Position, vin.Normal, 1);
    SetCommonVSOutputParams;
    
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    vout.Diffuse *= DecodeColor4(vin.Color);
    
    return vout;
}


// Vertex shader: pixel lighting.
VSOutputPixelLighting VSBasicPixelLighting(VSInputNm vin)
{
    VSOutputPixelLighting vout;
    
    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);
    SetCommonVSOutputParamsPixelLighting;

    vout.Diffuse = float4(TintedWhiteDiffuse(), DiffuseColor.a);
    
    return vout;
}


// Vertex shader: pixel lighting + vertex color.
VSOutputPixelLighting VSBasicPixelLightingVc(VSInputNmVc vin)
{
    VSOutputPixelLighting vout;
    
    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);
    SetCommonVSOutputParamsPixelLighting;
    
    vout.Diffuse.rgb = TintedVertexDiffuse(vin.Color.rgb);
    vout.Diffuse.a = vin.Color.a * DiffuseColor.a;
    
    return vout;
}


// Vertex shader: pixel lighting + texture.
VSOutputPixelLightingTx VSBasicPixelLightingTx(VSInputNmTx vin)
{
    VSOutputPixelLightingTx vout;
    
    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);
    SetCommonVSOutputParamsPixelLighting;
    
    vout.Diffuse = float4(TintedWhiteDiffuse(), DiffuseColor.a);
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);

    return vout;
}


// Vertex shader: pixel lighting + texture + vertex color.
VSOutputPixelLightingTx VSBasicPixelLightingTxVc(VSInputNmTxVc vin)
{
    VSOutputPixelLightingTx vout;
    
    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);
    SetCommonVSOutputParamsPixelLighting;
    
    vout.Diffuse.rgb = TintedVertexDiffuse(vin.Color.rgb);
    vout.Diffuse.a = vin.Color.a * DiffuseColor.a;
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    
    return vout;
}


// Pixel shader: basic.
float4 PSBasic(VSOutput pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    ApplyAlphaTest(pin.Diffuse.a);
    return pin.Diffuse;
}


// Pixel shader: texture.
float4 PSBasicTx(VSOutputTx pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;
    ApplyAlphaTest(color.a);
    return color;
}


// Pixel shader: vertex lighting.
float4 PSBasicVertexLighting(VSOutput pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float4 color = pin.Diffuse;

    ApplyAlphaTest(color.a);

    AddSpecular(color, pin.Specular.rgb);
    
    return color;
}


// Pixel shader: vertex lighting + texture.
float4 PSBasicVertexLightingTx(VSOutputTx pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;

    ApplyAlphaTest(color.a);
    
    AddSpecular(color, pin.Specular.rgb);
    
    return color;
}


// Untinted pixel lighting colour; shadowFactor is the visibility of the shadow-casting light for the shadow tint.
float4 ShadePixelLighting(VSOutputPixelLighting pin, out float shadowFactor)
{
    float4 color = pin.Diffuse;

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);
    
    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, worldNormal, (int)ActiveDirectionalLightCount);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());

    ApplyAlphaTest(color.a);
    
    AddSpecular(color, lightResult.Specular);

    shadowFactor = lightResult.ShadowFactor;
    return color;
}


// Pixel shader: pixel lighting.
float4 PSBasicPixelLighting(VSOutputPixelLighting pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float shadowFactor;
    float4 color = ShadePixelLighting(pin, shadowFactor);
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), shadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


// Untinted pixel lighting + texture colour.
float4 ShadePixelLightingTx(VSOutputPixelLightingTx pin, out float shadowFactor)
{
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;
    
    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);
    
    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, worldNormal, (int)ActiveDirectionalLightCount);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());

    ApplyAlphaTest(color.a);

    AddSpecular(color, lightResult.Specular);

    shadowFactor = lightResult.ShadowFactor;
    return color;
}


// Pixel shader: pixel lighting + texture.
float4 PSBasicPixelLightingTx(VSOutputPixelLightingTx pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float shadowFactor;
    float4 color = ShadePixelLightingTx(pin, shadowFactor);
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), shadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


// Pixel shader: pixel lighting (one light only).
float4 PSBasicPixelLightingOneLight(VSOutputPixelLighting pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float4 color = pin.Diffuse;

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);

    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, worldNormal, 1);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());

    ApplyAlphaTest(color.a);

    AddSpecular(color, lightResult.Specular);
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), lightResult.ShadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


// Pixel shader: pixel lighting + texture (one light only).
float4 PSBasicPixelLightingTxOneLight(VSOutputPixelLightingTx pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);

    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, worldNormal, 1);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());

    ApplyAlphaTest(color.a);

    AddSpecular(color, lightResult.Specular);
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), lightResult.ShadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


// Vertex shader: pixel lighting + texture + tangent (for normal mapping).
VSOutputPixelLightingTxTan VSBasicPixelLightingTxTan(VSInputNmTxTan vin)
{
    VSOutputPixelLightingTxTan vout;

    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);

    vout.PositionPS = cout.Pos_ps;
    vout.OcclusionClip = cout.Pos_ps;
    vout.PositionWS = float4(cout.Pos_ws, 1);
    vout.NormalWS = cout.Normal_ws;
    vout.Diffuse = float4(TintedWhiteDiffuse(), DiffuseColor.a);
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    vout.TangentWS = normalize(mul(vin.Tangent.xyz, (float3x3)World));
    vout.BitangentWS = cross(vout.NormalWS, vout.TangentWS) * vin.Tangent.w;

    return vout;
}


// Vertex shader: pixel lighting + texture + tangent + vertex color (static meshes with vertex colours, ADR-0299).
VSOutputPixelLightingTxTan VSBasicPixelLightingTxTanVc(VSInputNmTxTanVc vin)
{
    VSOutputPixelLightingTxTan vout;

    CommonVSOutputPixelLighting cout = ComputeCommonVSOutputPixelLighting(vin.Position, vin.Normal);

    vout.PositionPS = cout.Pos_ps;
    vout.OcclusionClip = cout.Pos_ps;
    vout.PositionWS = float4(cout.Pos_ws, 1);
    vout.NormalWS = cout.Normal_ws;
    vout.Diffuse.rgb = TintedVertexDiffuse(vin.Color.rgb);
    vout.Diffuse.a = vin.Color.a * DiffuseColor.a;
    vout.TexCoord = ApplyUvTransform(vin.TexCoord);
    vout.TangentWS = normalize(mul(vin.Tangent.xyz, (float3x3)World));
    vout.BitangentWS = cross(vout.NormalWS, vout.TangentWS) * vin.Tangent.w;

    return vout;
}


// Pixel shader: pixel lighting + texture + normal map.
float4 PSBasicPixelLightingTxNorm(VSOutputPixelLightingTxTan pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;

    // Sample normal map and unpack from [0,1] to [-1,1]
    float3 normalMap = SAMPLE_TEXTURE(NormalTexture, pin.TexCoord).rgb * 2.0 - 1.0;

    // Build TBN matrix and transform normal to world space
    float3 N = normalize(pin.NormalWS);
    float3 T = normalize(pin.TangentWS);
    float3 B = normalize(pin.BitangentWS);
    float3x3 TBN = float3x3(T, B, N);
    float3 worldNormal = normalize(mul(normalMap, TBN));

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    // The normal map lights the pixel; the shadow lookup is offset along the vertex normal N, which the normal map does not move.
    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, N, (int)ActiveDirectionalLightCount);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());
    ApplyAlphaTest(color.a);
    AddSpecular(color, lightResult.Specular);
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), lightResult.ShadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


float4 PSBasicPixelLightingReflection(VSOutputPixelLighting pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float shadowFactor;
    float4 color = ShadePixelLighting(pin, shadowFactor);

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);
    color.rgb = ApplyReflectionContributionWithShadowTint(color.rgb, MaterialEmissiveColor(), ComputeReflectionContribution(eyeVector, worldNormal), shadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


float4 PSBasicPixelLightingTxReflection(VSOutputPixelLightingTx pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    float shadowFactor;
    float4 color = ShadePixelLightingTx(pin, shadowFactor);

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    float3 worldNormal = normalize(pin.NormalWS);
    color.rgb = ApplyReflectionContributionWithShadowTint(color.rgb, MaterialEmissiveColor(), ComputeReflectionContribution(eyeVector, worldNormal), shadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


float4 PSBasicPixelLightingTxNormReflection(VSOutputPixelLightingTxTan pin) : SV_Target0
{
    ClipCameraOcclusion(pin.OcclusionClip);
    pin.TexCoord = ApplyUvWrap(pin.TexCoord);
    float4 color = SampleBaseTexture(pin.TexCoord) * pin.Diffuse;

    float3 normalMap = SAMPLE_TEXTURE(NormalTexture, pin.TexCoord).rgb * 2.0 - 1.0;

    float3 N = normalize(pin.NormalWS);
    float3 T = normalize(pin.TangentWS);
    float3 B = normalize(pin.BitangentWS);
    float3x3 TBN = float3x3(T, B, N);
    float3 worldNormal = normalize(mul(normalMap, TBN));

    float3 eyeVector = normalize(EyePosition - pin.PositionWS.xyz);
    // The normal map lights the pixel; the shadow lookup is offset along the vertex normal N, which the normal map does not move.
    ColorPair lightResult = ComputeLights(eyeVector, pin.PositionWS.xyz, worldNormal, N, (int)ActiveDirectionalLightCount);

    color.rgb = ComposeLitSurfaceColor(
        color.rgb,
        ComputeDirectDiffuse(lightResult),
        ComputeBaseAmbientTerm(worldNormal),
        MaterialEmissiveColor());

    ApplyAlphaTest(color.a);
    AddSpecular(color, lightResult.Specular);
    color.rgb = ApplyReflectionContributionWithShadowTint(color.rgb, MaterialEmissiveColor(), ComputeReflectionContribution(eyeVector, worldNormal), lightResult.ShadowFactor);

    color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);

    return color;
}


// NOTE: The ordering below preserves the historical XNA BasicEffect layout
// even though the CasaEngine shader now carries a semantic LitForward name.

TECHNIQUE(LitForward, VSBasic, PSBasic);
TECHNIQUE(LitForward_VertexColor, VSBasicVc, PSBasic);
TECHNIQUE(LitForward_Texture, VSBasicTx, PSBasicTx);
TECHNIQUE(LitForward_Texture_VertexColor, VSBasicTxVc, PSBasicTx);

TECHNIQUE(LitForward_VertexLighting, VSBasicVertexLighting, PSBasicVertexLighting);
TECHNIQUE(LitForward_VertexLighting_VertexColor, VSBasicVertexLightingVc, PSBasicVertexLighting);
TECHNIQUE(LitForward_VertexLighting_Texture, VSBasicVertexLightingTx, PSBasicVertexLightingTx);
TECHNIQUE(LitForward_VertexLighting_Texture_VertexColor, VSBasicVertexLightingTxVc, PSBasicVertexLightingTx);

TECHNIQUE(LitForward_OneLight, VSBasicOneLight, PSBasicVertexLighting);
TECHNIQUE(LitForward_OneLight_VertexColor, VSBasicOneLightVc, PSBasicVertexLighting);
TECHNIQUE(LitForward_OneLight_Texture, VSBasicOneLightTx, PSBasicVertexLightingTx);
TECHNIQUE(LitForward_OneLight_Texture_VertexColor, VSBasicOneLightTxVc, PSBasicVertexLightingTx);

TECHNIQUE(LitForward_PixelLighting, VSBasicPixelLighting, PSBasicPixelLighting);
TECHNIQUE(LitForward_PixelLighting_VertexColor, VSBasicPixelLightingVc, PSBasicPixelLighting);
TECHNIQUE(LitForward_PixelLighting_Texture, VSBasicPixelLightingTx, PSBasicPixelLightingTx);
TECHNIQUE(LitForward_PixelLighting_Texture_VertexColor, VSBasicPixelLightingTxVc, PSBasicPixelLightingTx);

TECHNIQUE(LitForward_PixelLighting_OneLight, VSBasicPixelLighting, PSBasicPixelLightingOneLight);
TECHNIQUE(LitForward_PixelLighting_OneLight_VertexColor, VSBasicPixelLightingVc, PSBasicPixelLightingOneLight);
TECHNIQUE(LitForward_PixelLighting_OneLight_Texture, VSBasicPixelLightingTx, PSBasicPixelLightingTxOneLight);
TECHNIQUE(LitForward_PixelLighting_OneLight_Texture_VertexColor, VSBasicPixelLightingTxVc, PSBasicPixelLightingTxOneLight);

TECHNIQUE(LitForward_PixelLighting_Texture_NormalMap, VSBasicPixelLightingTxTan, PSBasicPixelLightingTxNorm);
TECHNIQUE(LitForward_PixelLighting_Reflection, VSBasicPixelLighting, PSBasicPixelLightingReflection);
TECHNIQUE(LitForward_PixelLighting_Texture_Reflection, VSBasicPixelLightingTx, PSBasicPixelLightingTxReflection);
TECHNIQUE(LitForward_PixelLighting_Texture_NormalMap_Reflection, VSBasicPixelLightingTxTan, PSBasicPixelLightingTxNormReflection);

// Vertex colour variants of the normal map and reflection techniques (ADR-0299): the same pixel shaders, the vertex colour
// multiplies the diffuse colour as in the other _VertexColor techniques.
TECHNIQUE(LitForward_PixelLighting_Texture_NormalMap_VertexColor, VSBasicPixelLightingTxTanVc, PSBasicPixelLightingTxNorm);
TECHNIQUE(LitForward_PixelLighting_Reflection_VertexColor, VSBasicPixelLightingVc, PSBasicPixelLightingReflection);
TECHNIQUE(LitForward_PixelLighting_Texture_Reflection_VertexColor, VSBasicPixelLightingTxVc, PSBasicPixelLightingTxReflection);
TECHNIQUE(LitForward_PixelLighting_Texture_NormalMap_Reflection_VertexColor, VSBasicPixelLightingTxTanVc, PSBasicPixelLightingTxNormReflection);
