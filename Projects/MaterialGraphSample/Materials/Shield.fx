// Generated from a material graph by CasaEngine (ADR-0659): saving the graph replaces this file.
// template: 1
// graph: 77942c15404d921e1285db71ec2f755f708bf40203d63bfba41de0d62bf0e1e3
// matdef: caa95a247ad49c1960c6145385916a29a29ae40c2cc9f5cac5481bbc28b803ed
// content: 20ee821d5dd849bc65939b93f4e2ec2509ca6896768d4da41955d3d752a45b0e
#define SURFACE_MASKED 0
#define SURFACE_ADDITIVE 0
#define SURFACE_EMISSIVE 1
#define SURFACE_VERTEX_COLOR 0
// Unlit surface template for static models (ADR-0659).
//
// The template is the host: vertices, depth warp, texture coordinates, camera occlusion, group tint, colour pipeline and fog.
// A surface only writes the body of EvaluateSurface, which reads SurfaceInput and nothing of the host: another host can take
// the same body. Colours of a surface are display colours; the template decodes them at the end (ColorPipeline.fxh).

//-----------------------------------------------------------------------------
// Macros.fxh
//
// Microsoft XNA Community Game Platform
// Copyright (C) Microsoft Corporation. All rights reserved.
//-----------------------------------------------------------------------------

// Macros for targetting shader model 4.0 (DX11)
#if OPENGL
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_5_0
#define PS_SHADERMODEL ps_5_0
#endif

#define TECHNIQUE(name, vsname, psname ) \
	technique name { pass { VertexShader = compile VS_SHADERMODEL vsname (); PixelShader = compile PS_SHADERMODEL psname(); } }

#define BEGIN_CONSTANTS     cbuffer Parameters : register(b0) {
#define MATRIX_CONSTANTS
#define END_CONSTANTS       };

#define _vs(r)
#define _ps(r)
#define _cb(r)

#if OPENGL
#define DECLARE_TEXTURE(Name, index) \
    Texture2D Name; \
    sampler2D Name##Sampler = sampler_state { Texture = <Name>; }

#define DECLARE_CUBEMAP(Name, index) \
    TextureCube Name; \
    samplerCUBE Name##Sampler = sampler_state { Texture = <Name>; }
#else
#define DECLARE_TEXTURE(Name, index) \
    Texture2D<float4> Name : register(t##index); \
    sampler Name##Sampler : register(s##index)

#define DECLARE_CUBEMAP(Name, index) \
    TextureCube<float4> Name : register(t##index); \
    sampler Name##Sampler : register(s##index)
#endif

#if OPENGL
#define SAMPLE_TEXTURE(Name, texCoord)  tex2D(Name##Sampler, texCoord)
#define SAMPLE_TEXTURE_LEVEL(Name, texCoord, level)  tex2D(Name##Sampler, texCoord)
#define SAMPLE_CUBEMAP(Name, texCoord)  texCUBE(Name##Sampler, texCoord)
// Cube sampled at an explicit mip level. WARNING: on the OpenGL chain (DesktopGL, ps_3_0) the compiler translates texCUBElod to a
// plain textureCube, so the level is IGNORED there (plan T6.1 step 1b, pinned by IblCubeGeneratorGpuTests). Never rely on it to pick a
// mip: the IBL stores its roughness levels in a 2D atlas instead (ADR-0110). Use it only to read level 0 of a cube without mips.
#define SAMPLE_CUBEMAP_LEVEL(Name, texCoord, level)  texCUBElod(Name##Sampler, float4(texCoord, level))
#else
#define SAMPLE_TEXTURE(Name, texCoord)  Name.Sample(Name##Sampler, texCoord)
#define SAMPLE_TEXTURE_LEVEL(Name, texCoord, level)  Name.SampleLevel(Name##Sampler, texCoord, level)
#define SAMPLE_CUBEMAP(Name, texCoord)  Name.Sample(Name##Sampler, texCoord)
#define SAMPLE_CUBEMAP_LEVEL(Name, texCoord, level)  Name.SampleLevel(Name##Sampler, texCoord, level)
#endif

float4x4 WorldViewProj;
float4x4 World;
float4x4 WorldInverseTranspose;

// The opacity of the material, on top of the one of the surface.
float    Alpha = 1.0f;

// The scaled time of the world, in seconds.
float    MaterialTime = 0.0f;

float    ColorPipelineIsLinear = 0.0f;

float3   EyePosition;
float    FogMode;
float3   FogColor;
float4   FogDistanceParameters;
float4   FogHeightParameters;

float4   WarpEyeStrength;
float4   WarpForwardPivot;
float4   WarpViewProjRowY;

float4   CameraOcclusionDither;

float4   GroupTint;

float4   UvTransform = float4(1, 1, 0, 0);
float4   UvWrapRect;
float4   UvWrapClamp;

//-----------------------------------------------------------------------------
// ColorPipeline.fxh
//
// Display-colour decoding of the linear colour pipeline (ADR-0106).
//
// The including effect declares `float ColorPipelineIsLinear;` BEFORE including this file. The engine binds it to 1 only
// for a view that really draws through the HDR scene target in this frame, and to 0 otherwise. With 0 every function here
// returns its input untouched, so the legacy image is bit-identical.
//
// The decoding is the 2.2 power law, the inverse of the pow(c, 1 / 2.2) that Tonemap.fx writes. It is never applied to
// data that is not a colour (normal maps, the shadow map) nor to the detail sample alone: the base colour is decoded after
// its modulation by the detail texture.
//-----------------------------------------------------------------------------

#ifndef COLOR_PIPELINE_FXH
#define COLOR_PIPELINE_FXH

float3 DecodeColor(float3 c)
{
    // A select, not a branch: with the constant at 0 the value is returned untouched, bit for bit (pow(c, 1) is not exact).
    return ColorPipelineIsLinear > 0.5f ? pow(abs(c), 2.2f) : c;
}

// Decodes the colour channels of a colour with alpha; the alpha channel is left alone.
float4 DecodeColor4(float4 c)
{
    c.rgb = DecodeColor(c.rgb);
    return c;
}

#endif
//-----------------------------------------------------------------------------
// Fog.fxh
//
// Per-pixel distance fog of the world environment (ADR-0321), shared by the effects that shade a surface.
//
// The including effect declares these constants in its cbuffer, BEFORE including this file, and declares EyePosition:
//   float  FogMode;                  0 = off, 1 = linear, 2 = exponential, 3 = exponential squared
//   float3 FogColor;                 the fog colour in the space of the output (decoded to linear light by the CPU when the view
//                                    draws through the HDR target, like the ambient colour)
//   float4 FogDistanceParameters;    x = start, y = end (linear), z = density (exponential modes), w = maximum opacity in [0, 1]
//   float4 FogHeightParameters;      x = 1 when the height attenuation is on, y = height, z = falloff rate
// EnvironmentShaderBinder writes them every bind (ShaderBindCache.BindGlobals).
//
// The distance is the spherical distance from the eye to the surface, so the fog does not move when the camera turns. The height
// attenuation scales that distance by the mean of exp(-falloff * max(y - height, 0)) along the eye-to-surface segment: the density
// is 1 at and below `height` and decreases exponentially above it. The mean is the closed form of the integral over the part of
// the segment above `height`, plus the part below it, where the density is 1.
//
// With FogMode = 0 ApplyFog returns its input untouched, bit for bit (an early return on a constant, the same shape as the other
// constant-driven branches of the effects), so a world without fog renders the image of the effect without this file.
//-----------------------------------------------------------------------------

#ifndef FOG_FXH
#define FOG_FXH

// The mean density factor along the segment between the eye and the surface, in (0, 1]. eyeHeight and pointHeight are world y.
float ComputeFogHeightScale(float eyeHeight, float pointHeight)
{
    float falloff = FogHeightParameters.z;
    float relativeEye = eyeHeight - FogHeightParameters.y;
    float relativePoint = pointHeight - FogHeightParameters.y;
    float low = min(relativeEye, relativePoint);
    float high = max(relativeEye, relativePoint);
    float span = high - low;

    // The portion of the segment at or below the height (density 1), then the integral over the portion above it.
    float belowFraction = saturate(-low / max(span, 0.0001f));
    float lowAbove = max(low, 0.0f);
    float highAbove = max(high, 0.0f);
    float integral = belowFraction + (exp(-falloff * lowAbove) - exp(-falloff * highAbove)) / max(falloff * span, 0.0001f);

    // A flat segment or a vanishing falloff: the closed form divides by ~0, the value at the middle of the segment is exact enough.
    float middle = exp(-falloff * max(0.5f * (relativeEye + relativePoint), 0.0f));

    return falloff * span > 0.001f ? integral : middle;
}

// The fog amount in [0, FogDistanceParameters.w] for a surface point.
float ComputeFogFactor(float3 positionWS)
{
    float distanceToEye = length(positionWS - EyePosition);
    if (FogHeightParameters.x > 0.5f)
    {
        distanceToEye *= ComputeFogHeightScale(EyePosition.y, positionWS.y);
    }

    float fogStart = FogDistanceParameters.x;
    float fogEnd = FogDistanceParameters.y;
    float scaledDistance = FogDistanceParameters.z * distanceToEye;

    float linearFactor = (distanceToEye - fogStart) / max(fogEnd - fogStart, 0.0001f);
    float exponentialFactor = 1.0f - exp(-scaledDistance);
    float exponentialSquaredFactor = 1.0f - exp(-scaledDistance * scaledDistance);

    float fog = FogMode < 1.5f ? linearFactor : (FogMode < 2.5f ? exponentialFactor : exponentialSquaredFactor);
    return saturate(fog) * FogDistanceParameters.w;
}

// Blends a surface colour toward the fog colour. fogColorScale is 1, except for a premultiplied colour whose diffuse terms were
// already scaled by an opacity: the fog colour is then scaled by the same opacity (LitPbr_Transparent, ShadePbr).
float3 ApplyFog(float3 color, float3 positionWS, float fogColorScale)
{
    if (FogMode < 0.5f)
    {
        return color;
    }

    return lerp(color, FogColor * fogColorScale, ComputeFogFactor(positionWS));
}

#endif
//-----------------------------------------------------------------------------
// DepthWarp.fxh
//
// Render-only depth-based height warp (ADR-0322): y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1), where d is the view depth of the
// vertex BEFORE the warp, measured from the eye of the camera of the view along its forward axis. DepthWarp.cs is the C#
// reference of this formula.
//
// The including effect declares these constants in its constant buffer, BEFORE including this file:
//   float4 WarpEyeStrength;     xyz = eye of the camera of the view, w = warp strength k (0 disables the warp)
//   float4 WarpForwardPivot;    xyz = unit forward axis of the camera of the view, w = pivot height y0
//   float4 WarpViewProjRowY;    the Y row (M21..M24) of the view-projection matrix of THE PASS being drawn
// Every draw site writes them itself from the current RenderFrame (DepthWarpShaderBinder): none of them depends on
// ShaderBindCache.BindGlobals, which the depth and shadow passes never call.
//
// The vertex shader keeps its WorldViewProj clip position and adds the clip-space image of the altitude shift:
//   clip' = clip + deltaY * WarpViewProjRowY      (the position is a row vector: the contribution of y is the Y row)
// and shades the warped world position (lighting, fog and shadow lookups are done on the geometry that is drawn). Normals are
// not corrected: that is a documented approximation.
//
// With the strength at 0 the scale is 1, deltaY is exactly 0 and the clip position is returned bit for bit.
//-----------------------------------------------------------------------------

#ifndef DEPTH_WARP_FXH
#define DEPTH_WARP_FXH

// The altitude shift y' - y of a world position.
float ComputeDepthWarpDeltaY(float3 positionWS)
{
    float depth = dot(positionWS - WarpEyeStrength.xyz, WarpForwardPivot.xyz);
    float scale = saturate(1.0f - WarpEyeStrength.w * depth);
    return (WarpForwardPivot.w - positionWS.y) * (1.0f - scale);
}

// The clip position of the same vertex once its world position is shifted up by deltaY.
float4 ApplyDepthWarpToClip(float4 clipPosition, float deltaY)
{
    return clipPosition + deltaY * WarpViewProjRowY;
}

#endif
//-----------------------------------------------------------------------------
// CameraOcclusionDither.fxh
//
// The dithered fade of a camera occluder (ADR-0394, P11): a mesh that gives way to the camera keeps a visibility v in [0, 1],
// and its pixel is kept only where v is above an ordered 4 x 4 Bayer threshold read at the position of the pixel on the screen.
// The colour and the depth passes reject the same pixels; the shadow pass never reads this.
//
// The including effect declares this constant BEFORE including this file:
//   float4 CameraOcclusionDither;   x = occlusion 1 - v (0, the default, draws every pixel), yz = size of the viewport in pixels
// Every draw site writes it itself (CameraOcclusionShaderBinder): 0 when the mesh is drawn whole, so a fading mesh never leaks
// into the next draw.
//
// The position of the pixel comes from the clip position the vertex shader passes as a plain varying, divided by w and scaled by
// the size of the viewport (the ScreenTexelSprite.fx precedent, ADR-0301): no system value is read (VPOS under OpenGL has its
// own vertical convention), and the varying is taken before the back end adjusts the position it rasterizes.
//
// With x at 0 the test is one branch on a constant: the pixel is the one of before.
//-----------------------------------------------------------------------------

#ifndef CAMERA_OCCLUSION_DITHER_FXH
#define CAMERA_OCCLUSION_DITHER_FXH

// The 2 x 2 Bayer rank of a cell whose coordinates are 0 or 1: (0, 0) 0, (1, 0) 2, (0, 1) 3, (1, 1) 1.
float CameraOcclusionBayer2(float2 cell)
{
    return fmod(2.0f * cell.x + 3.0f * cell.y, 4.0f);
}

// Rejects the pixel when the visibility of the draw is under the Bayer threshold of its position on the screen.
void ClipCameraOcclusion(float4 clipPosition)
{
    [branch]
    if (CameraOcclusionDither.x > 0.0f)
    {
        float2 ndc = clipPosition.xy / clipPosition.w;
        float2 pixel = floor(float2(ndc.x + 1.0f, 1.0f - ndc.y) * 0.5f * CameraOcclusionDither.yz);
        // The 4 x 4 rank, from 0 to 15: four times the rank of the pixel in its 2 x 2 cell plus the rank of the cell.
        float rank = 4.0f * CameraOcclusionBayer2(fmod(pixel, 2.0f)) + CameraOcclusionBayer2(fmod(floor(pixel * 0.5f), 2.0f));
        clip((1.0f - CameraOcclusionDither.x) - (rank + 0.5f) / 16.0f);
    }
}

#endif
//-----------------------------------------------------------------------------
// GroupTint.fxh
//
// The tint of a render group (ADR-0436): the modulation colour m of a surface goes towards a target C by an amount A, in display
// colours, with the law of the base tint of ADR-0296:
//
//   rgb = texel * lerp(m, C, A)
//
// With A at 1 the surface is texel * C, not a flat colour. The alpha, the lighting and the light added to the surface
// (specular, emission, reflection) are not touched, and the fog comes after.
//
// The including effect declares this constant BEFORE including this file:
//   float4 GroupTint;   rgb = target C, a display colour whose components may be above 1, w = amount A (0, the default, tints nothing)
// GroupTintShaderBinder writes it around a tinted draw and sets it back to 0 after it.
//-----------------------------------------------------------------------------

#ifndef GROUP_TINT_FXH
#define GROUP_TINT_FXH

// The modulation colour after the tint, both display colours. A select: with the amount at 0 the value is returned untouched,
// bit for bit.
float3 ApplyGroupTint(float3 modulation)
{
    return GroupTint.w > 0.0f ? lerp(modulation, GroupTint.rgb, GroupTint.w) : modulation;
}

#endif
//-----------------------------------------------------------------------------
// UvTransform.fxh
//
// Texture coordinate transform of the static mesh materials (ADR-0324): uv' = uv * UvTransform.xy + UvTransform.zw, applied in
// the vertex shader to TEXCOORD0, so to every texture the material reads (the detail texture then reads uv' * DetailTiling).
// MaterialBase.GetUvTransform is the C# reference: scale, then the fixed offset plus the scroll of the material at the scaled
// time of the world, reduced in double precision.
//
// The including effect declares these constants BEFORE including this file:
//   float4 UvTransform = float4(1, 1, 0, 0);   xy = scale, zw = offset
//   float4 UvWrapRect;                          xy = min, zw = size of the wrap sub-rectangle (ADR-0325), size 0 = off
//   float4 UvWrapClamp;                         xy = lower, zw = upper bound of the wrapped coordinate (half texel inside)
// The HLSL initial value is not kept by every build (DesktopGL reads (0, 0, 0, 0)), so the constant is always written: the
// material Bind methods write the identity and every site that draws a RenderItem then writes the transform of the item
// (UvTransformShaderBinder). With the identity, the coordinates are returned bit for bit.
//
// ApplyUvWrap (ADR-0325) runs at the start of every pixel shader that reads the coordinates: a coordinate interpolated across
// the border of the sub-rectangle must wrap inside the triangle, which the vertex shader cannot do. With the rectangle off
// (UvWrapRect.z == 0, what the material Bind methods write) the coordinate is returned bit for bit.
//-----------------------------------------------------------------------------

#ifndef UV_TRANSFORM_FXH
#define UV_TRANSFORM_FXH

float2 ApplyUvTransform(float2 texCoord)
{
    return texCoord * UvTransform.xy + UvTransform.zw;
}

float2 ApplyUvWrap(float2 texCoord)
{
    // A size of 0 would divide by zero: the off branch divides by 1 and its result is not selected.
    float2 size = UvWrapRect.z > 0.0f ? UvWrapRect.zw : float2(1.0f, 1.0f);
    float2 wrapped = UvWrapRect.xy + frac((texCoord - UvWrapRect.xy) / size) * size;
    wrapped = clamp(wrapped, UvWrapClamp.xy, UvWrapClamp.zw);
    return UvWrapRect.z > 0.0f ? wrapped : texCoord;
}

#endif // UV_TRANSFORM_FXH

// --- Surface ---

struct SurfaceInput
{
    float2 Uv;
    float4 VertexColor;
    float3 PositionWS;
    float3 NormalWS;
    float3 ViewDirectionWS;
    float  Time;
};

struct SurfaceOutput
{
    float3 Color;
    float3 Emissive;
    float  Opacity;
    float  OpacityMask;
};

// A value noise in [0, 1], one cell per unit of uv.
float SurfaceHash(float2 cell)
{
    return frac(sin(dot(cell, float2(12.9898f, 78.233f))) * 43758.5453f);
}

float SurfaceNoise(float2 uv)
{
    float2 cell = floor(uv);
    float2 blend = frac(uv);
    blend = blend * blend * (3.0f - 2.0f * blend);
    float low = lerp(SurfaceHash(cell), SurfaceHash(cell + float2(1.0f, 0.0f)), blend.x);
    float high = lerp(SurfaceHash(cell + float2(0.0f, 1.0f)), SurfaceHash(cell + float2(1.0f, 1.0f)), blend.x);
    return lerp(low, high, blend.y);
}

// [n0] Color: Shield color
float4 P_color;
// [n1] Number: Edge width
float P_power;
// [n4] Number: Flow speed
float P_speed;
// [end]

SurfaceOutput EvaluateSurface(SurfaceInput input)
{
    SurfaceOutput output;
    output.Color = float3(1.0f, 1.0f, 1.0f);
    output.Emissive = float3(0.0f, 0.0f, 0.0f);
    output.Opacity = 1.0f;
    output.OpacityMask = 1.0f;

    // [n0] Color: Shield color
    float4 n0 = P_color;
    // [n1] Number: Edge width
    float n1 = P_power;
    // [n2] Fresnel
    float n2 = pow(max(1.0f - saturate(dot(input.NormalWS, input.ViewDirectionWS)), 0.0001f), n1);
    // [n3] Multiply
    float4 n3 = ((float4)n2) * n0;
    // [n4] Number: Flow speed
    float n4 = P_speed;
    // [n5] Panner
    float2 n5 = input.Uv + ((float2)n4) * input.Time;
    // [n6] Noise
    float n6 = SurfaceNoise(n5 * 6.0f);
    // [n7] Multiply
    float n7 = n4 * (-1.7f);
    // [n8] Panner
    float2 n8 = input.Uv + ((float2)n7) * input.Time;
    // [n9] Noise
    float n9 = SurfaceNoise(n8 * 11.0f);
    // [n10] Lerp
    float n10 = lerp(n6, n9, 0.5f);
    // [n11] Smoothstep
    float n11 = smoothstep(0.45f, 0.7f, n10);
    // [n12] Add
    float n12 = n11 + n2;
    // [n13] Saturate
    float n13 = saturate(n12);
    // [n14] Lerp
    float n14 = lerp(0.25f, 1.0f, n13);
    // [n15] Multiply
    float4 n15 = ((float4)n14) * n0;
    // [n16] Surface
    output.Color = (n15).rgb;
    output.Emissive = (n3).rgb;
    output.Opacity = n13;
    // [end]

    return output;
}

// --- Host ---

struct VS_INPUT
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
    float3 PositionWS : TEXCOORD1;
    float4 OcclusionClip : TEXCOORD2;
    float3 NormalWS : TEXCOORD3;
    float4 Color : COLOR0;
};

VS_OUTPUT TransformSurfaceVertex(float3 position, float3 normal, float2 texCoord, float4 color)
{
    VS_OUTPUT output;
    float3 positionWS = mul(float4(position, 1.0f), World).xyz;
    float warpDeltaY = ComputeDepthWarpDeltaY(positionWS);
    output.Position = ApplyDepthWarpToClip(mul(float4(position, 1.0f), WorldViewProj), warpDeltaY);
    output.TexCoord = ApplyUvTransform(texCoord);
    output.PositionWS = positionWS + float3(0.0f, warpDeltaY, 0.0f);
    output.OcclusionClip = output.Position;
    output.NormalWS = mul(normal, (float3x3)WorldInverseTranspose);
    output.Color = color;
    return output;
}

VS_OUTPUT VS_Surface(VS_INPUT input)
{
    return TransformSurfaceVertex(input.Position, input.Normal, input.TexCoord, float4(1.0f, 1.0f, 1.0f, 1.0f));
}

#if SURFACE_VERTEX_COLOR
struct VS_INPUT_VC
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
    float4 Color    : COLOR0;
};

VS_OUTPUT VS_SurfaceVertexColor(VS_INPUT_VC input)
{
    return TransformSurfaceVertex(input.Position, input.Normal, input.TexCoord, input.Color);
}
#endif

float4 PS_Surface(VS_OUTPUT input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);

    SurfaceInput surfaceInput;
    surfaceInput.Uv = ApplyUvWrap(input.TexCoord);
    surfaceInput.VertexColor = input.Color;
    surfaceInput.PositionWS = input.PositionWS;
    surfaceInput.NormalWS = normalize(input.NormalWS);
    surfaceInput.ViewDirectionWS = normalize(EyePosition - input.PositionWS);
    surfaceInput.Time = MaterialTime;

    SurfaceOutput surface = EvaluateSurface(surfaceInput);

#if SURFACE_MASKED
    clip(surface.OpacityMask * Alpha - 0.5f);
#endif

    // The tint of the group multiplies the colour (ADR-0659): ApplyGroupTint of white is lerp(1, target, amount).
    float3 rgb = DecodeColor(surface.Color * ApplyGroupTint(float3(1.0f, 1.0f, 1.0f)));

#if SURFACE_EMISSIVE
    // ADR-0397: the hue is decoded, an intensity above 1 stays a factor.
    float peak = max(1.0f, max(surface.Emissive.r, max(surface.Emissive.g, surface.Emissive.b)));
    rgb += DecodeColor(surface.Emissive / peak) * peak;
#endif

#if SURFACE_ADDITIVE
    rgb = ApplyFog(rgb, input.PositionWS, 0.0f);
#else
    rgb = ApplyFog(rgb, input.PositionWS, 1.0f);
#endif

    return float4(rgb, surface.Opacity * Alpha);
}

// --- Techniques ---

TECHNIQUE(Transparent, VS_Surface, PS_Surface)
