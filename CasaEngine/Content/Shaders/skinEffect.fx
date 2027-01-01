//_______________________________________________________________
// skinEffect.fx
// Skinned (rigged) model shader with skeletal animation.
//
// Techniques: RiggedModelDraw, RiggedModelDrawDualQuaternion, RiggedModelDrawPbr, RiggedModelDrawPbrDualQuaternion,
// RiggedModelDrawUnlit, RiggedModelDrawUnlitDualQuaternion (imported materials marked unlit, ADR-0607),
// RiggedModelDebug{Unlit,Normals,Depth,Overdraw} with their DualQuaternion forms (debug views, ADR-0509)
//
// Uses the same direct-light model as LitForward.fx
// (directional, point and spot lights via Lighting.fxh),
// plus resolved environment ambient / reflection bindings.
// The two Pbr techniques shade like LitPbr.fx (Pbr.fxh) without image-based lighting (ADR-0111).
//_______________________________________________________________

#include "Macros.fxh"


DECLARE_TEXTURE(Texture, 0);
DECLARE_TEXTURE(OpacityTexture, 1);
DECLARE_CUBEMAP(EnvironmentCubeTexture, 3);
DECLARE_CUBEMAP(LocalReflectionProbeCubeTexture, 4);
DECLARE_CUBEMAP(SecondaryLocalReflectionProbeCubeTexture, 5);
DECLARE_TEXTURE(ShadowMapTexture, 6);


//_______________________________________________________________
// Constant buffer — matches LitForward.fx parameter layout
// so that LightingContext.Bind() works identically.
//_______________________________________________________________

#define HAS_ENVIRONMENT_BINDINGS 1
BEGIN_CONSTANTS

    float4 DiffuseColor _vs(c0) _ps(c1) _cb(c0);
    float3 EmissiveColor _vs(c1) _ps(c2) _cb(c1);
    float3 SpecularColor _vs(c2) _ps(c3) _cb(c2);
    float  SpecularPower _vs(c3) _ps(c4) _cb(c2.w);

    float3 DirLight0Direction  _vs(c4) _ps(c5)  _cb(c3);
    float3 DirLight0DiffuseColor  _vs(c5) _ps(c6)  _cb(c4);
    float3 DirLight0SpecularColor _vs(c6) _ps(c7)  _cb(c5);

    float3 DirLight1Direction  _vs(c7) _ps(c8)  _cb(c6);
    float3 DirLight1DiffuseColor  _vs(c8) _ps(c9)  _cb(c7);
    float3 DirLight1SpecularColor _vs(c9) _ps(c10) _cb(c8);

    float3 DirLight2Direction  _vs(c10) _ps(c11) _cb(c9);
    float3 DirLight2DiffuseColor  _vs(c11) _ps(c12) _cb(c10);
    float3 DirLight2SpecularColor _vs(c12) _ps(c13) _cb(c11);

    float3 DirLight3Direction  _vs(c13) _ps(c14) _cb(c12);
    float3 DirLight3DiffuseColor  _vs(c14) _ps(c15) _cb(c13);
    float3 DirLight3SpecularColor _vs(c15) _ps(c16) _cb(c14);

    float3 DirLight4Direction  _vs(c16) _ps(c17) _cb(c15);
    float3 DirLight4DiffuseColor  _vs(c17) _ps(c18) _cb(c16);
    float3 DirLight4SpecularColor _vs(c18) _ps(c19) _cb(c17);

    float3 DirLight5Direction  _vs(c19) _ps(c20) _cb(c18);
    float3 DirLight5DiffuseColor  _vs(c20) _ps(c21) _cb(c19);
    float3 DirLight5SpecularColor _vs(c21) _ps(c22) _cb(c20);

    float3 DirLight6Direction  _vs(c22) _ps(c23) _cb(c21);
    float3 DirLight6DiffuseColor  _vs(c23) _ps(c24) _cb(c22);
    float3 DirLight6SpecularColor _vs(c24) _ps(c25) _cb(c23);

    float3 DirLight7Direction  _vs(c25) _ps(c26) _cb(c24);
    float3 DirLight7DiffuseColor  _vs(c26) _ps(c27) _cb(c25);
    float3 DirLight7SpecularColor _vs(c27) _ps(c28) _cb(c26);

    float ActiveDirectionalLightCount _ps(c29) _cb(c27.x);
    float ActivePointLightCount _ps(c29) _cb(c27.y);
    float ActiveSpotLightCount _ps(c29) _cb(c27.z);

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
    float3 AmbientColor _cb(c29);
    float3 MaterialAmbientColor _ps(c33) _cb(c35);
    float3 EnvironmentAmbientColor _ps(c34) _cb(c31);
    float EnvironmentSpecularIntensity _ps(c35) _cb(c31.w);
    float HasEnvironmentCubeTexture _ps(c36) _cb(c32.x);
    float UseFlatAmbientSource _ps(c36) _cb(c32.z);
    float ColorPipelineIsLinear _vs(c29) _ps(c36) _cb(c32.w);
    float EnvironmentCubeIsLinear _ps(c36) _cb(c32.y);
    float HasLocalReflectionProbeTexture _ps(c37) _cb(c33.x);
    float HasSecondaryLocalReflectionProbeTexture _ps(c37) _cb(c33.y);
    float LocalReflectionProbeWeight _ps(c37) _cb(c33.z);
    float SecondaryLocalReflectionProbeWeight _ps(c37) _cb(c33.w);
    float LocalReflectionProbeInfluence _ps(c38) _cb(c34.x);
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
    // Depth warp (ADR-0322), written by DepthWarpShaderBinder at every draw: see DepthWarp.fxh.
    float4 WarpEyeStrength;
    float4 WarpForwardPivot;
    float4 WarpViewProjRowY;
    // Camera occlusion dither (ADR-0394), written by CameraOcclusionShaderBinder at every draw: see CameraOcclusionDither.fxh.
    float4 CameraOcclusionDither;
    // The far end of the Depth debug view (ADR-0509), in world units. Only the debug techniques read it.
    float DebugDepthRange;
    // 1 for a PBR material: its colour pass cuts on the base colour alpha too (ADR-0509).
    float DebugBaseColorAlphaCut;
    // The debug views of a blended surface: Unlit writes its coverage when DebugAlphaOutput is 1, and normals and depth cut what
    // covers less than DebugMinimumCoverage. Only the debug techniques read them.
    float DebugAlphaOutput;
    float DebugMinimumCoverage;

    // Material constants of the PBR techniques (RiggedModelDrawPbr*), written by LitPbrMaterial.Bind. The Blinn-Phong
    // techniques never read them. No slot is pinned: the compiler places them. The base colour is a display colour.
    // The unlit techniques read the rgb of BaseColor only, the colour factor of the imported material (ADR-0607).
    float4 BaseColor;
    float Metallic;
    float Roughness;
    float HasBaseColorTexture;
    float4 SkinnedSourceCoverage;
    float4 SkinnedOverrideCoverage;
    float SkinnedDoubleSided;
    float SkinnedPremultiplyOutput;
    // Per-component tint (ADR-0295): the final colour tends to SkinnedTintColor (a display colour) by SkinnedTintAmount, 0 to 1.
    // No slot is pinned. The lit and unlit techniques read them.
    float3 SkinnedTintColor;
    float SkinnedTintAmount;
    // Per-component base colour tint (ADR-0296): the modulation colour m (the vertex colour, times BaseColor in the PBR and unlit techniques)
    // tends to SkinnedBaseTintColor by SkinnedBaseTintAmount, 0 to 1, before its product with the texel: texel * lerp(m, target, amount).
    // Both are display colours, mixed before DecodeColor. No slot is pinned. The lit and unlit techniques read them.
    float3 SkinnedBaseTintColor;
    float SkinnedBaseTintAmount;
    // Texture flipbook region (ADR-0450), written for every mesh by the skinned renderer: xy = minimum, zw = size of the source
    // rectangle in texture coordinates (size 0 = off); xy = offset to the current frame rectangle, zw = half a texel. No slot is pinned.
    float4 SkinnedFlipbookSource;
    float4 SkinnedFlipbookFrame;
    // Per-component dissolve (ADR-0386): a value noise fixed to the body, read at the bind position, is compared with the amount. Under it
    // the pixel is rejected; in the band [amount, amount + edge width) it takes the edge colour (a display colour, above 1 allowed).
    // SkinnedDissolveNoise is (scale, offset xyz): noise position = bind position * scale + offset. An amount of 0 disables the effect.
    // No slot is pinned. The lit, unlit and depth techniques read them; the debug view techniques cut with them.
    float SkinnedDissolveAmount;
    float3 SkinnedDissolveEdgeColor;
    float SkinnedDissolveEdgeWidth;
    float4 SkinnedDissolveNoise;

    float4x4 World       _vs(c30) _cb(c30);
    float3x3 WorldInverseTranspose _vs(c34) _cb(c34);
    float4x4 ShadowLightViewProjection _ps(c102) _cb(c92);

MATRIX_CONSTANTS

    float4x4 WorldViewProj _vs(c30) _cb(c0);

    // Skinning-specific parameters — MUST be inside cbuffer for MGFX compatibility.
    // Standalone (global-scope) matrix params are not handled correctly by MGFX.
    float4x4 Bones[128];
    float4 BonesDualQuaternion[256];

END_CONSTANTS


#define HAS_FORWARD_SHADOW_BINDINGS 1
#include "ColorPipeline.fxh"
#include "Fog.fxh"
#include "DepthWarp.fxh"
#include "CameraOcclusionDither.fxh"
#include "Lighting.fxh"
#include "Pbr.fxh"


float3 ComputeSkinnedAmbientContribution(float3 worldNormal)
{
    // Same formula as LitForward.fx's ComputeBaseAmbientTerm: environment (or flat)
    // ambient color modulated by the material's own ambient tint and DiffuseColor.
    // The base (texture) colour is not applied here: ComposeLitSurfaceColor applies it once.
    float3 ambientTerm = (HasEnvironmentCubeTexture > 0.5f && UseFlatAmbientSource < 0.5f)
        ? ComputeEnvironmentDiffuseTerm(SampleEnvironmentDiffuse(worldNormal) * EnvironmentAmbientColor, MaterialAmbientColor)
        : ComputeAmbientTerm(AmbientColor, MaterialAmbientColor);
    return MaterialDiffuseColor() * ambientTerm;
}


// ADR-0450: a coordinate inside the source rectangle (minimum included, maximum excluded) reads the current frame rectangle, kept
// half a texel inside it so a bilinear sample never reads the texels around the frame. With the region off it is returned bit for bit.
// The base colour texture (Texture) always reads the redirected coordinate; the mask, only when it is the same texture (ADR-0462).
float2 ApplySkinnedFlipbook(float2 uv)
{
    float2 local = uv - SkinnedFlipbookSource.xy;
    bool inside = SkinnedFlipbookSource.z > 0.0f
        && local.x >= 0.0f && local.y >= 0.0f
        && local.x < SkinnedFlipbookSource.z && local.y < SkinnedFlipbookSource.w;
    float2 frameMin = SkinnedFlipbookSource.xy + SkinnedFlipbookFrame.xy;
    float2 redirected = clamp(uv + SkinnedFlipbookFrame.xy,
        frameMin + SkinnedFlipbookFrame.zw,
        frameMin + SkinnedFlipbookSource.zw - SkinnedFlipbookFrame.zw);
    return inside ? redirected : uv;
}


void ApplySkinnedAlphaTest(float alpha)
{
    // Same convention as LitForward.fx's ApplyAlphaTest: AlphaCutoff <= 0 disables the test.
    if (AlphaCutoff > 0.0f)
    {
        clip(alpha - AlphaCutoff);
    }
}

float ComputeSkinnedCoverage(float primaryAlpha, float vertexAlpha, float2 uv)
{
    if (SkinnedSourceCoverage.x < 0.5f)
    {
        float legacyAlpha = primaryAlpha * vertexAlpha;
        ApplySkinnedAlphaTest(legacyAlpha);
        return legacyAlpha;
    }

    float sourceAlpha = SkinnedSourceCoverage.y * vertexAlpha;
    if (SkinnedSourceCoverage.x > 1.5f && SkinnedSourceCoverage.w > 0.5f)
    {
        // ADR-0462: a mask read from the texture of the colour (SkinnedOverrideCoverage.w) shows the frame of the region with it; a
        // mask of another texture keeps the coordinate of the mesh.
        float2 maskUv = SkinnedOverrideCoverage.w > 0.5f ? ApplySkinnedFlipbook(uv) : uv;
        sourceAlpha *= SAMPLE_TEXTURE(OpacityTexture, maskUv).a;
    }

    if (SkinnedSourceCoverage.x > 1.5f && SkinnedSourceCoverage.x < 2.5f)
    {
        clip(sourceAlpha - SkinnedSourceCoverage.z);
    }

    float coverage = SkinnedSourceCoverage.x > 2.5f ? sourceAlpha : 1.0f;
    float overrideAlpha = SkinnedOverrideCoverage.y * primaryAlpha * vertexAlpha;
    if (SkinnedOverrideCoverage.x > 1.5f && SkinnedOverrideCoverage.x < 2.5f)
    {
        clip(overrideAlpha - SkinnedOverrideCoverage.z);
    }
    else if (SkinnedOverrideCoverage.x > 2.5f)
    {
        if (SkinnedSourceCoverage.x > 2.5f)
        {
            coverage *= SkinnedOverrideCoverage.y;
            if (SkinnedOverrideCoverage.w < 0.5f)
            {
                coverage *= primaryAlpha;
            }
        }
        else
        {
            coverage *= overrideAlpha;
        }
    }

    return saturate(coverage);
}

// Dissolve (ADR-0386). A fractional hash of a lattice cell, without sine (the dot-product hash family of D. Hoskins, "Hash without
// Sine"), in [0, 1).
float SkinnedDissolveHash(float3 cell)
{
    float3 p = frac(cell * float3(0.1031f, 0.1030f, 0.0973f));
    p += dot(p, p.yzx + 33.33f);
    return frac((p.x + p.y) * p.z);
}

// A 3D value noise of one octave in [0, 1): the hashes of the eight corners of the lattice cell, mixed by a smoothed trilinear
// interpolation.
float SkinnedDissolveValueNoise(float3 position)
{
    float3 cell = floor(position);
    float3 f = position - cell;
    float3 u = f * f * (3.0f - 2.0f * f);

    float n000 = SkinnedDissolveHash(cell);
    float n100 = SkinnedDissolveHash(cell + float3(1.0f, 0.0f, 0.0f));
    float n010 = SkinnedDissolveHash(cell + float3(0.0f, 1.0f, 0.0f));
    float n110 = SkinnedDissolveHash(cell + float3(1.0f, 1.0f, 0.0f));
    float n001 = SkinnedDissolveHash(cell + float3(0.0f, 0.0f, 1.0f));
    float n101 = SkinnedDissolveHash(cell + float3(1.0f, 0.0f, 1.0f));
    float n011 = SkinnedDissolveHash(cell + float3(0.0f, 1.0f, 1.0f));
    float n111 = SkinnedDissolveHash(cell + float3(1.0f, 1.0f, 1.0f));

    float nearZ = lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y);
    float farZ = lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y);
    return lerp(nearZ, farZ, u.z);
}

// Rejects the pixel under the dissolve threshold and tells whether it lies in the edge band. Called only when SkinnedDissolveAmount > 0.
// An amount of 1 or more rejects every pixel, whatever the noise.
bool ClipSkinnedDissolve(float3 bindPosition)
{
    float noise = SkinnedDissolveValueNoise(bindPosition * SkinnedDissolveNoise.x + SkinnedDissolveNoise.yzw);
    clip((SkinnedDissolveAmount >= 1.0f ? -1.0f : noise) - SkinnedDissolveAmount);
    return noise < SkinnedDissolveAmount + SkinnedDissolveEdgeWidth;
}

// The dissolve of the lit techniques: rejection, then the edge colour replaces the colour (after the final tint, before the
// premultiplication). Neither lit nor tinted; the coverage is the coverage of the surface. A real branch: no cost at an amount of 0.
float3 ApplySkinnedDissolve(float3 color, float3 bindPosition)
{
    [branch]
    if (SkinnedDissolveAmount > 0.0f)
    {
        if (ClipSkinnedDissolve(bindPosition))
        {
            color = DecodeColor(SkinnedDissolveEdgeColor);
        }
    }

    return color;
}

// The dissolve of the depth techniques: rejection only.
void ClipSkinnedDissolveDepth(float3 bindPosition)
{
    [branch]
    if (SkinnedDissolveAmount > 0.0f)
    {
        ClipSkinnedDissolve(bindPosition);
    }
}

// The sign of the normal of a double-sided face (ADR-0518): 1 when the normal points to the side the camera sees, -1 otherwise.
// The side seen is read from the geometry, not from VFACE, whose meaning follows the front face winding the device kept from the
// draws before. cross(ddx, ddy) of the position is the face normal in the screen basis of the pixel; a render target flips that
// basis against clip space (in y only), which the sign of ddy(clip.y / clip.w) tells. No camera position, so an orthographic
// camera and a mirrored mesh are right too. A face seen on edge keeps its normal: nothing is normalized.
// Call it under a real [branch] only, so that single-sided meshes pay no derivative: the raw inputs are differentiated because
// fxc refuses the derivative of a computed value inside a branch (X3528).
float SkinnedFaceSign(float3 position, float4 clip, float3 normal)
{
    float orientation = ddy(clip.y) * clip.w - clip.y * ddy(clip.w) >= 0.0f ? 1.0f : -1.0f;
    float3 seenSide = cross(ddx(position), ddy(position)) * orientation;
    return dot(seenSide, normal) >= 0.0f ? 1.0f : -1.0f;
}


float3 ComputeSkinnedDiffuseContribution(float3 baseColor, ColorPair lightResult)
{
    return baseColor * max(lightResult.Diffuse - MaterialEmissiveColor(), 0.0f);
}


float3 ComputeSkinnedEmissiveContribution(float3 baseColor)
{
    return baseColor * MaterialEmissiveColor();
}


float3 ComputeSkinnedReflectionContribution(float3 eyeVector, float3 worldNormal)
{
    float3 reflectionVector = normalize(reflect(-eyeVector, worldNormal));
    return SampleEnvironmentReflection(reflectionVector) * saturate(MaterialSpecularColor());
}


//_______________________________________________________________
// Structs
//_______________________________________________________________

struct VsInputSkinnedQuad
{
    float3 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TexureCoordinateA : TEXCOORD0;
    float3 Normal : NORMAL0;
    float4 BlendIndices : BLENDINDICES0;
    float4 BlendWeights : BLENDWEIGHT0;
};

struct VsOutputSkinnedQuad
{
    float4 Position : SV_Position;
    float4 Color : Color0;
    float2 TexureCoordinateA : TEXCOORD0;
    float3 Position3D : TEXCOORD1;
    float3 Normal3D : TEXCOORD2;
    // The bind position of the vertex, before the bones (after the morph targets when a morphed buffer is drawn): the dissolve noise
    // follows the body (ADR-0386).
    float3 BindPosition : TEXCOORD3;
    // The clip position, read by the camera occlusion dither (CameraOcclusionDither.fxh, ADR-0394).
    float4 OcclusionClip : TEXCOORD4;
};

struct VsShadowDepthOutput
{
    float4 Position : SV_Position;
    float Depth : TEXCOORD0;
    float2 TexureCoordinateA : TEXCOORD1;
    float VertexAlpha : TEXCOORD2;
    float3 BindPosition : TEXCOORD3;
};


//_______________________________________________________________
// Shared skinning helper: applies bone transforms to position & normal
//_______________________________________________________________

void ApplyBoneTransforms(VsInputSkinnedQuad input, out float4 pos, out float3 norm)
{
    pos = float4(input.Position, 1);
    norm = input.Normal;

    float sum = input.BlendWeights.x + input.BlendWeights.y + input.BlendWeights.z + input.BlendWeights.w;
    float4x4 mbones =
        Bones[input.BlendIndices.x] * (float)input.BlendWeights.x / sum +
        Bones[input.BlendIndices.y] * (float)input.BlendWeights.y / sum +
        Bones[input.BlendIndices.z] * (float)input.BlendWeights.z / sum +
        Bones[input.BlendIndices.w] * (float)input.BlendWeights.w / sum;

    // Apply bone transform only (no World) — caller applies World or WorldViewProj
    pos  = mul(pos, mbones);
    norm = mul(norm, (float3x3)mbones);
}

float4 QuaternionConjugate(float4 q)
{
    return float4(-q.xyz, q.w);
}

float4 QuaternionMultiply(float4 left, float4 right)
{
    return float4(
        left.w * right.xyz + right.w * left.xyz + cross(left.xyz, right.xyz),
        left.w * right.w - dot(left.xyz, right.xyz));
}

float3 RotateByQuaternion(float3 v, float4 q)
{
    float3 doubledCross = 2.0f * cross(q.xyz, v);
    return v + q.w * doubledCross + cross(q.xyz, doubledCross);
}

float3 ExtractDualQuaternionTranslation(float4 realQuaternion, float4 dualQuaternion)
{
    float4 translationQuaternion = QuaternionMultiply(dualQuaternion * 2.0f, QuaternionConjugate(realQuaternion));
    return translationQuaternion.xyz;
}

void ReadBoneDualQuaternion(int boneIndex, out float4 realQuaternion, out float4 dualQuaternion)
{
    int paletteIndex = boneIndex * 2;
    realQuaternion = BonesDualQuaternion[paletteIndex];
    dualQuaternion = BonesDualQuaternion[paletteIndex + 1];
}

void AccumulateBoneDualQuaternion(int boneIndex, float weight, float4 referenceReal, inout float4 accumulatedReal, inout float4 accumulatedDual)
{
    float4 boneReal;
    float4 boneDual;
    ReadBoneDualQuaternion(boneIndex, boneReal, boneDual);

    if (dot(boneReal, referenceReal) < 0.0f)
    {
        boneReal = -boneReal;
        boneDual = -boneDual;
    }

    accumulatedReal += boneReal * weight;
    accumulatedDual += boneDual * weight;
}

void ApplyBoneDualQuaternionTransforms(VsInputSkinnedQuad input, out float4 pos, out float3 norm)
{
    pos = float4(input.Position, 1.0f);
    norm = input.Normal;

    float sum = input.BlendWeights.x + input.BlendWeights.y + input.BlendWeights.z + input.BlendWeights.w;
    float inverseSum = sum > 0.0f ? rcp(sum) : 1.0f;

    float4 referenceReal;
    float4 referenceDual;
    ReadBoneDualQuaternion((int)input.BlendIndices.x, referenceReal, referenceDual);

    float4 accumulatedReal = float4(0.0f, 0.0f, 0.0f, 0.0f);
    float4 accumulatedDual = float4(0.0f, 0.0f, 0.0f, 0.0f);
    AccumulateBoneDualQuaternion((int)input.BlendIndices.x, input.BlendWeights.x * inverseSum, referenceReal, accumulatedReal, accumulatedDual);
    AccumulateBoneDualQuaternion((int)input.BlendIndices.y, input.BlendWeights.y * inverseSum, referenceReal, accumulatedReal, accumulatedDual);
    AccumulateBoneDualQuaternion((int)input.BlendIndices.z, input.BlendWeights.z * inverseSum, referenceReal, accumulatedReal, accumulatedDual);
    AccumulateBoneDualQuaternion((int)input.BlendIndices.w, input.BlendWeights.w * inverseSum, referenceReal, accumulatedReal, accumulatedDual);

    float quaternionLength = max(length(accumulatedReal), 1e-5f);
    accumulatedReal /= quaternionLength;
    accumulatedDual /= quaternionLength;

    pos.xyz = RotateByQuaternion(pos.xyz, accumulatedReal) + ExtractDualQuaternionTranslation(accumulatedReal, accumulatedDual);
    norm = normalize(RotateByQuaternion(norm, accumulatedReal));
}

float EncodeShadowDepth(float4 clipPosition)
{
    // Perspective shadow map: linear depth, not clamped (see ShadowDepth.fx); the uniforms are declared once, above, and shared
    // with the receiver.
    if (ShadowLinearDepthScale > 0.0f) { return (clipPosition.w - ShadowLinearDepthNear) * ShadowLinearDepthScale; }

    float depth = clipPosition.z / clipPosition.w;

#if OPENGL
    depth = depth * 0.5f + 0.5f;
#endif

    return saturate(depth);
}


//_______________________________________________________________
// RiggedModelDraw — skinned mesh with per-pixel lighting
//_______________________________________________________________

VsOutputSkinnedQuad VertexShaderRiggedModelDraw(VsInputSkinnedQuad input)
{
    VsOutputSkinnedQuad output;

    float4 pos;
    float3 norm;
    ApplyBoneTransforms(input, pos, norm);

    output.Color = input.Color;
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.BindPosition = input.Position;
    // World-space position and normal for lighting
    float4 worldPos = mul(pos, World);
    // The depth warp (DepthWarp.fxh) moves the shaded world position and the clip position by the same altitude shift.
    float warpDeltaY = ComputeDepthWarpDeltaY(worldPos.xyz);
    output.Position3D = worldPos.xyz + float3(0.0f, warpDeltaY, 0.0f);
    output.Normal3D = normalize(mul(norm, WorldInverseTranspose));
    // Clip-space: bone-space pos * WorldViewProj (cbuffer, pre-computed on C# side)
    output.Position = ApplyDepthWarpToClip(mul(pos, WorldViewProj), warpDeltaY);
    output.OcclusionClip = output.Position;
    return output;
}

float4 PixelShaderRiggedModelDraw(VsOutputSkinnedQuad input) : COLOR0
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 texel = SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA));
    // Base tint (ADR-0296): the modulation colour m (the vertex colour) tends to the target before its product with the texel, so the
    // product below is texel * lerp(m, target, amount). At an amount of 0 the lerp returns m itself: the output is the one of before.
    input.Color.rgb = lerp(input.Color.rgb, SkinnedBaseTintColor, SkinnedBaseTintAmount);
    float4 texelColor = DecodeColor4(texel * input.Color);
    texelColor.a = ComputeSkinnedCoverage(texel.a, input.Color.a, input.TexureCoordinateA);

    float3 eyeVector  = normalize(EyePosition - input.Position3D);
    float3 worldNormal = normalize(input.Normal3D);
    [branch]
    if (SkinnedDoubleSided > 0.5f)
    {
        worldNormal *= SkinnedFaceSign(input.Position3D, input.OcclusionClip, input.Normal3D);
    }

    ColorPair lightResult = ComputeLights(eyeVector, input.Position3D, worldNormal, worldNormal, (int)ActiveDirectionalLightCount);

    float4 color = texelColor;
    float3 directDiffuse = max(lightResult.Diffuse - MaterialEmissiveColor(), 0.0f);
    float3 ambientContribution = ComputeSkinnedAmbientContribution(worldNormal);
    color.rgb = ComposeLitSurfaceColor(color.rgb, directDiffuse, ambientContribution, MaterialEmissiveColor());
    if (SkinnedSourceCoverage.x < 0.5f)
    {
        AddSpecular(color, lightResult.Specular);
    }
    else
    {
        color.rgb += lightResult.Specular;
    }
    color.rgb = ApplyShadowTint(color.rgb, MaterialEmissiveColor(), lightResult.ShadowFactor);
    color.rgb = lerp(color.rgb, DecodeColor(SkinnedTintColor), SkinnedTintAmount);
    color.rgb = ApplySkinnedDissolve(color.rgb, input.BindPosition);
    // The fog (ADR-0321) blends after the per-component tint (ADR-0295) and before the premultiplication, so a tinted mesh is fogged
    // like any other and a premultiplied output carries the fog scaled by the coverage.
    color.rgb = ApplyFog(color.rgb, input.Position3D, 1.0f);
    if (SkinnedPremultiplyOutput > 0.5f)
    {
        color.rgb *= color.a;
    }

    return color;
}

TECHNIQUE(RiggedModelDraw, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDraw)


VsOutputSkinnedQuad VertexShaderRiggedModelDrawDualQuaternion(VsInputSkinnedQuad input)
{
    VsOutputSkinnedQuad output;

    float4 pos;
    float3 norm;
    ApplyBoneDualQuaternionTransforms(input, pos, norm);

    output.Color = input.Color;
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.BindPosition = input.Position;
    float4 worldPos = mul(pos, World);
    float warpDeltaY = ComputeDepthWarpDeltaY(worldPos.xyz);
    output.Position3D = worldPos.xyz + float3(0.0f, warpDeltaY, 0.0f);
    output.Normal3D = normalize(mul(norm, WorldInverseTranspose));
    output.Position = ApplyDepthWarpToClip(mul(pos, WorldViewProj), warpDeltaY);
    output.OcclusionClip = output.Position;
    return output;
}

TECHNIQUE(RiggedModelDrawDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDraw)


//_______________________________________________________________
// RiggedModelDrawPbr / RiggedModelDrawPbrDualQuaternion — metallic-roughness PBR (ADR-0111)
//
// The skinning is the one of the Blinn-Phong techniques above. The shading is LitPbr.fx's, minus what a skinned mesh
// does not carry in this version: direct lights and received shadows (Pbr.fxh), a flat ambient (no image-based lighting,
// no probes), the emissive colour. No metallic-roughness, occlusion, emissive or normal texture.
// Like LitPbr.fx the output is linear light when the colour pipeline is linear, unclamped.
//_______________________________________________________________

float4 PixelShaderRiggedModelDrawPbr(VsOutputSkinnedQuad input) : COLOR0
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 baseColor = BaseColor;
    float primaryAlpha = 1.0f;
    float3 texelRgb = float3(1.0f, 1.0f, 1.0f);
    if (HasBaseColorTexture > 0.5f)
    {
        float4 texel = SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA));
        baseColor *= texel;
        primaryAlpha = texel.a;
        texelRgb = texel.rgb;
    }

    // The bound material colour and texture multiply the vertex colour before decoding (ADR-0106).
    baseColor *= input.Color;
    // Base tint (ADR-0296): the modulation colour m is BaseColor * vertex colour; the correction is zero at an amount of 0.
    baseColor.rgb += SkinnedBaseTintAmount * texelRgb * (SkinnedBaseTintColor - BaseColor.rgb * input.Color.rgb);

    float coverage = SkinnedSourceCoverage.x < 0.5f
        ? baseColor.a
        : ComputeSkinnedCoverage(primaryAlpha, input.Color.a, input.TexureCoordinateA);
    if (SkinnedSourceCoverage.x < 0.5f)
    {
        ApplySkinnedAlphaTest(baseColor.a);
    }

    float3 linearBaseColor = DecodeColor(baseColor.rgb);
    float3 emissive = DecodeColor(EmissiveColor);

    float3 worldNormal = normalize(input.Normal3D);
    [branch]
    if (SkinnedDoubleSided > 0.5f)
    {
        worldNormal *= SkinnedFaceSign(input.Position3D, input.OcclusionClip, input.Normal3D);
    }
    float3 eyeVector = normalize(EyePosition - input.Position3D);
    PbrSurface surface = ComputePbrSurface(linearBaseColor, saturate(Metallic), saturate(Roughness), worldNormal, eyeVector);

    ColorPair lightResult = EvaluatePbrLights(surface, input.Position3D, worldNormal, (int)ActiveDirectionalLightCount);

    // The flat ambient of LitPbr.fx (ComputePbrFlatAmbient): the ambient colour, or the diffuse sample of the environment cube
    // when one is bound and the world does not ask for the flat source, times the diffuse albedo.
    float3 ambient = (HasEnvironmentCubeTexture > 0.5f && UseFlatAmbientSource < 0.5f)
        ? SampleEnvironmentDiffuse(worldNormal) * EnvironmentAmbientColor
        : AmbientColor;

    float3 color = lightResult.Diffuse + lightResult.Specular + ambient * surface.DiffuseAlbedo + emissive;
    color = ApplyShadowTint(color, emissive, lightResult.ShadowFactor);
    color = lerp(color, DecodeColor(SkinnedTintColor), SkinnedTintAmount);
    color = ApplySkinnedDissolve(color, input.BindPosition);
    // The fog (ADR-0321) blends after the per-component tint (ADR-0295) and before the premultiplication, so a tinted mesh is fogged
    // like any other and a premultiplied output carries the fog scaled by the coverage.
    color = ApplyFog(color, input.Position3D, 1.0f);
    if (SkinnedPremultiplyOutput > 0.5f)
    {
        color *= coverage;
    }

    return float4(color, coverage);
}

TECHNIQUE(RiggedModelDrawPbr, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDrawPbr)
TECHNIQUE(RiggedModelDrawPbrDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDrawPbr)


//_______________________________________________________________
// RiggedModelDrawUnlit / RiggedModelDrawUnlitDualQuaternion — no lighting (ADR-0607)
//
// The colour is texel * vertex colour * colour factor of the material (BaseColor), whatever the lights, the ambient and the shadows.
// Everything else follows the order of the lit techniques above: camera occlusion, flipbook, base tint, coverage, final tint,
// dissolve, fog, premultiplication.
//_______________________________________________________________

float4 PixelShaderRiggedModelDrawUnlit(VsOutputSkinnedQuad input) : COLOR0
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 texel = SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA));
    // Base tint (ADR-0296): as in the PBR techniques the modulation colour m is BaseColor * vertex colour.
    float3 modulation = lerp(BaseColor.rgb * input.Color.rgb, SkinnedBaseTintColor, SkinnedBaseTintAmount);
    float3 color = DecodeColor(texel.rgb * modulation);
    // The alpha of the colour factor is in the coverage, and nowhere else.
    float coverage = ComputeSkinnedCoverage(texel.a, input.Color.a, input.TexureCoordinateA);

    color = lerp(color, DecodeColor(SkinnedTintColor), SkinnedTintAmount);
    color = ApplySkinnedDissolve(color, input.BindPosition);
    color = ApplyFog(color, input.Position3D, 1.0f);
    if (SkinnedPremultiplyOutput > 0.5f)
    {
        color *= coverage;
    }

    return float4(color, coverage);
}

TECHNIQUE(RiggedModelDrawUnlit, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDrawUnlit)
TECHNIQUE(RiggedModelDrawUnlitDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDrawUnlit)


VsShadowDepthOutput VertexShaderRiggedModelShadowDepth(VsInputSkinnedQuad input)
{
    VsShadowDepthOutput output;

    float4 pos;
    float3 norm;
    ApplyBoneTransforms(input, pos, norm);

    // The depth warp (DepthWarp.fxh) shifts the clip position by the altitude shift of the skinned world position.
    float4 clipPosition = ApplyDepthWarpToClip(mul(pos, WorldViewProj), ComputeDepthWarpDeltaY(mul(pos, World).xyz));
    output.Position = clipPosition;
    output.Depth = EncodeShadowDepth(clipPosition);
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.VertexAlpha = input.Color.a;
    output.BindPosition = input.Position;
    return output;
}

VsShadowDepthOutput VertexShaderRiggedModelShadowDepthDualQuaternion(VsInputSkinnedQuad input)
{
    VsShadowDepthOutput output;

    float4 pos;
    float3 norm;
    ApplyBoneDualQuaternionTransforms(input, pos, norm);

    // The depth warp (DepthWarp.fxh) shifts the clip position by the altitude shift of the skinned world position.
    float4 clipPosition = ApplyDepthWarpToClip(mul(pos, WorldViewProj), ComputeDepthWarpDeltaY(mul(pos, World).xyz));
    output.Position = clipPosition;
    output.Depth = EncodeShadowDepth(clipPosition);
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.VertexAlpha = input.Color.a;
    output.BindPosition = input.Position;
    return output;
}

float4 PixelShaderRiggedModelShadowDepth(VsShadowDepthOutput input) : COLOR0
{
    float coverage = 1.0f;
    if (SkinnedSourceCoverage.x > 0.5f)
    {
        coverage = ComputeSkinnedCoverage(SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA)).a, input.VertexAlpha, input.TexureCoordinateA);
    }
    ClipSkinnedDissolveDepth(input.BindPosition);
    return float4(input.Depth, input.Depth, input.Depth, coverage);
}

TECHNIQUE(RiggedModelShadowDepth, VertexShaderRiggedModelShadowDepth, PixelShaderRiggedModelShadowDepth)
TECHNIQUE(RiggedModelShadowDepthDualQuaternion, VertexShaderRiggedModelShadowDepthDualQuaternion, PixelShaderRiggedModelShadowDepth)


//_______________________________________________________________
// RiggedModelSceneDepth / RiggedModelSceneDepthDualQuaternion — scene depth pre-pass (ADR-0116)
// Writes the view depth, in world units (the clip-space w of a perspective projection), into the red channel of the pre-pass
// target, as SceneDepth.fx does for the static meshes. The texture alpha times the vertex colour alpha is cut at AlphaCutoff like
// the colour pass does (AlphaCutoff <= 0 disables the test), so a cut-out leaves the background value behind it. WorldViewProj is the world view
// projection of the camera here, not of the light.
//_______________________________________________________________

struct VsSceneDepthOutput
{
    float4 Position : SV_Position;
    float2 TexureCoordinateA : TEXCOORD0;
    float ViewDepth : TEXCOORD1;
    float VertexAlpha : TEXCOORD2;
    float3 BindPosition : TEXCOORD3;
    // The clip position, read by the camera occlusion dither (CameraOcclusionDither.fxh, ADR-0394).
    float4 OcclusionClip : TEXCOORD4;
};

VsSceneDepthOutput VertexShaderRiggedModelSceneDepth(VsInputSkinnedQuad input)
{
    VsSceneDepthOutput output;

    float4 pos;
    float3 norm;
    ApplyBoneTransforms(input, pos, norm);

    // The depth warp (DepthWarp.fxh) shifts the clip position by the altitude shift of the skinned world position.
    float4 clipPosition = ApplyDepthWarpToClip(mul(pos, WorldViewProj), ComputeDepthWarpDeltaY(mul(pos, World).xyz));
    output.Position = clipPosition;
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.ViewDepth = clipPosition.w;
    output.OcclusionClip = clipPosition;
    output.VertexAlpha = input.Color.a;
    output.BindPosition = input.Position;
    return output;
}

VsSceneDepthOutput VertexShaderRiggedModelSceneDepthDualQuaternion(VsInputSkinnedQuad input)
{
    VsSceneDepthOutput output;

    float4 pos;
    float3 norm;
    ApplyBoneDualQuaternionTransforms(input, pos, norm);

    // The depth warp (DepthWarp.fxh) shifts the clip position by the altitude shift of the skinned world position.
    float4 clipPosition = ApplyDepthWarpToClip(mul(pos, WorldViewProj), ComputeDepthWarpDeltaY(mul(pos, World).xyz));
    output.Position = clipPosition;
    output.TexureCoordinateA = input.TexureCoordinateA;
    output.ViewDepth = clipPosition.w;
    output.OcclusionClip = clipPosition;
    output.VertexAlpha = input.Color.a;
    output.BindPosition = input.Position;
    return output;
}

float4 PixelShaderRiggedModelSceneDepth(VsSceneDepthOutput input) : COLOR0
{
    ClipCameraOcclusion(input.OcclusionClip);
    ComputeSkinnedCoverage(SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA)).a, input.VertexAlpha, input.TexureCoordinateA);
    ClipSkinnedDissolveDepth(input.BindPosition);
    return float4(input.ViewDepth, 0.0f, 0.0f, 1.0f);
}

TECHNIQUE(RiggedModelSceneDepth, VertexShaderRiggedModelSceneDepth, PixelShaderRiggedModelSceneDepth)
TECHNIQUE(RiggedModelSceneDepthDualQuaternion, VertexShaderRiggedModelSceneDepthDualQuaternion, PixelShaderRiggedModelSceneDepth)


//_______________________________________________________________
// RiggedModelDebug* — the debug views of the skinned meshes (ADR-0509), for both skinning modes.
// The counterpart of DebugView.fx: the same four values, over the vertex shaders of the colour techniques. A view cuts the
// pixels the colour pass cuts: camera occlusion, coverage and dissolve. The caller writes BaseColor and HasBaseColorTexture.
//_______________________________________________________________

static const float4 SkinnedOverdrawStep = float4(0.12f, 0.06f, 0.02f, 1.0f);

// The colour of the surface, its coverage in the alpha channel.
float4 SampleSkinnedDebugSurface(VsOutputSkinnedQuad input)
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 texel = SAMPLE_TEXTURE(Texture, ApplySkinnedFlipbook(input.TexureCoordinateA));
    texel = HasBaseColorTexture > 0.5f ? texel : float4(1.0f, 1.0f, 1.0f, 1.0f);
    float primaryAlpha = texel.a;
    if (DebugBaseColorAlphaCut > 0.5f && SkinnedSourceCoverage.x < 0.5f)
    {
        primaryAlpha *= BaseColor.a;
    }

    float coverage = ComputeSkinnedCoverage(primaryAlpha, input.Color.a, input.TexureCoordinateA);
    ClipSkinnedDissolveDepth(input.BindPosition);
    if (DebugMinimumCoverage > 0.0f)
    {
        clip(coverage - DebugMinimumCoverage);
    }

    return float4(BaseColor.rgb * texel.rgb * input.Color.rgb, coverage);
}

float4 PixelShaderRiggedModelDebugUnlit(VsOutputSkinnedQuad input) : COLOR0
{
    float4 color = SampleSkinnedDebugSurface(input);
    if (DebugAlphaOutput < 0.5f)
    {
        return float4(color.rgb, 1.0f);
    }

    return float4(SkinnedPremultiplyOutput > 0.5f ? color.rgb * color.a : color.rgb, color.a);
}

float4 PixelShaderRiggedModelDebugNormals(VsOutputSkinnedQuad input) : COLOR0
{
    float4 color = SampleSkinnedDebugSurface(input);
    // The normal of the lit techniques: turned over on the back of a double-sided face (ADR-0518).
    float3 worldNormal = normalize(input.Normal3D);
    [branch]
    if (SkinnedDoubleSided > 0.5f)
    {
        worldNormal *= SkinnedFaceSign(input.Position3D, input.OcclusionClip, input.Normal3D);
    }

    return float4(worldNormal * 0.5f + 0.5f, 1.0f);
}

float4 PixelShaderRiggedModelDebugDepth(VsOutputSkinnedQuad input) : COLOR0
{
    float4 color = SampleSkinnedDebugSurface(input);
    float depth = saturate(length(input.Position3D - EyePosition) / DebugDepthRange);
    return float4(depth, depth, depth, 1.0f);
}

float4 PixelShaderRiggedModelDebugOverdraw(VsOutputSkinnedQuad input) : COLOR0
{
    float4 color = SampleSkinnedDebugSurface(input);
    return SkinnedOverdrawStep;
}

TECHNIQUE(RiggedModelDebugUnlit, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDebugUnlit)
TECHNIQUE(RiggedModelDebugUnlitDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDebugUnlit)
TECHNIQUE(RiggedModelDebugNormals, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDebugNormals)
TECHNIQUE(RiggedModelDebugNormalsDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDebugNormals)
TECHNIQUE(RiggedModelDebugDepth, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDebugDepth)
TECHNIQUE(RiggedModelDebugDepthDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDebugDepth)
TECHNIQUE(RiggedModelDebugOverdraw, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDebugOverdraw)
TECHNIQUE(RiggedModelDebugOverdrawDualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDebugOverdraw)


