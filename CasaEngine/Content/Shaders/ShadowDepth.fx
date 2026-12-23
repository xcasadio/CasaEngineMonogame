//-----------------------------------------------------------------------------
// ShadowDepth.fx
//
// Minimal shadow-map shader for static meshes.
// Writes projected depth into color so the texture can be sampled later by forward lighting.
//
// Depth warp (ADR-0322, DepthWarp.fxh): the caster is moved by the same render-only altitude shift as in the colour pass, and
// WarpViewProjRowY is the Y row of the LIGHT view-projection, so the shadow is cast by the geometry that is drawn. The constants
// are written by DepthWarpShaderBinder at every draw.
//-----------------------------------------------------------------------------

#include "Macros.fxh"

float4x4 WorldViewProj;
float4x4 World;
float AlphaCutoff = 0.0f;

// The depth warp constants, written by DepthWarpShaderBinder at every draw: see DepthWarp.fxh.
float4 WarpEyeStrength;
float4 WarpForwardPivot;
float4 WarpViewProjRowY;

// The texture coordinate transform (ADR-0324), written at every draw: the cut-out follows the colour pass. See UvTransform.fxh.
float4 UvTransform = float4(1, 1, 0, 0);
// The wrap sub-rectangle (ADR-0325), written at every draw: UvWrapRect xy min, zw size (zero = off); UvWrapClamp xy lower, zw upper bound.
float4 UvWrapRect;
float4 UvWrapClamp;

#include "DepthWarp.fxh"
#include "UvTransform.fxh"

// Perspective shadow map: when ShadowLinearDepthScale is above 0 the casters write the linear depth (w - near) * scale, which the
// receiver (Lighting.fxh) compares. 0 and 0 (orthographic map, default) keep the post-projection depth below.
float ShadowLinearDepthNear = 0.0f;
float ShadowLinearDepthScale = 0.0f;

DECLARE_TEXTURE(Texture, 0);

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
    float Depth     : TEXCOORD1;
};

float EncodeShadowDepth(float4 clipPosition)
{
    // Not clamped: the value is interpolated across the triangle, so clamping it at a vertex would corrupt the visible part of a
    // triangle that crosses the near or far plane. The clipping stage keeps the drawn values between 0 and 1.
    if (ShadowLinearDepthScale > 0.0f) { return (clipPosition.w - ShadowLinearDepthNear) * ShadowLinearDepthScale; }

    float depth = clipPosition.z / clipPosition.w;

#if OPENGL
    depth = depth * 0.5f + 0.5f;
#endif

    return saturate(depth);
}

void ApplyAlphaTest(float alpha)
{
    if (AlphaCutoff > 0.0f)
    {
        clip(alpha - AlphaCutoff);
    }
}

VS_OUTPUT VS_Main(VS_INPUT input)
{
    VS_OUTPUT output;
    float4 clipPosition = ApplyDepthWarpToClip(
        mul(float4(input.Position, 1.0f), WorldViewProj),
        ComputeDepthWarpDeltaY(mul(float4(input.Position, 1.0f), World).xyz));
    output.Position = clipPosition;
    output.TexCoord = ApplyUvTransform(input.TexCoord);
    output.Depth = EncodeShadowDepth(clipPosition);
    return output;
}

float4 PS_Solid(VS_OUTPUT input) : SV_TARGET
{
    return float4(input.Depth, input.Depth, input.Depth, 1.0f);
}

float4 PS_Textured(VS_OUTPUT input) : SV_TARGET
{
    input.TexCoord = ApplyUvWrap(input.TexCoord);
    float alpha = SAMPLE_TEXTURE(Texture, input.TexCoord).a;
    ApplyAlphaTest(alpha);
    return float4(input.Depth, input.Depth, input.Depth, 1.0f);
}

TECHNIQUE(ShadowDepth_Solid, VS_Main, PS_Solid)
TECHNIQUE(ShadowDepth_Textured, VS_Main, PS_Textured)