//-----------------------------------------------------------------------------
// UnlitTexture.fx
//
// A minimal unlit material shader:
//   - Transforms vertices using WorldViewProj
//   - Samples an BasColor texture (optional)
//   - Multiplies by TintColor (RGBA) and Alpha
//   - Blends toward the world fog colour (Fog.fxh, ADR-0321)
//   - Applies the render-only depth warp to the clip position (DepthWarp.fxh, ADR-0322)
//
// Techniques:
//   Unlit_Textured  — with texture sampling
//   Unlit_Colored   — solid tint color only (no texture)
//-----------------------------------------------------------------------------

#include "Macros.fxh"

// --- Parameters ---

float4x4 WorldViewProj;
float4x4 World;
float4   TintColor = float4(1, 1, 1, 1);
float    Alpha     = 1.0f;
float    AlphaCutoff = 0.0f;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texture and the tint are display colours.
float    ColorPipelineIsLinear = 0.0f;

DECLARE_TEXTURE(Texture, 0);

// The fog reads the eye position (written by ShaderBindCache.BindGlobals) and its own constants (EnvironmentShaderBinder.BindFog).
float3   EyePosition;
float    FogMode;
float3   FogColor;
float4   FogDistanceParameters;
float4   FogHeightParameters;

// The depth warp constants, written by DepthWarpShaderBinder at every draw: see DepthWarp.fxh.
float4   WarpEyeStrength;
float4   WarpForwardPivot;
float4   WarpViewProjRowY;

// The texture coordinate transform (ADR-0324), written at every draw: see UvTransform.fxh.
float4   UvTransform = float4(1, 1, 0, 0);
// The wrap sub-rectangle (ADR-0325), written at every draw: UvWrapRect xy min, zw size (zero = off); UvWrapClamp xy lower, zw upper bound.
float4   UvWrapRect;
float4   UvWrapClamp;

#include "ColorPipeline.fxh"
#include "Fog.fxh"
#include "DepthWarp.fxh"
#include "UvTransform.fxh"

// --- VS ---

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
};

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
    float3 positionWS = mul(float4(input.Position, 1.0f), World).xyz;
    float warpDeltaY = ComputeDepthWarpDeltaY(positionWS);
    output.Position = ApplyDepthWarpToClip(mul(float4(input.Position, 1.0f), WorldViewProj), warpDeltaY);
    output.TexCoord = ApplyUvTransform(input.TexCoord);
    output.PositionWS = positionWS + float3(0.0f, warpDeltaY, 0.0f);
    return output;
}

// --- PS ---

float4 PS_Textured(VS_OUTPUT input) : SV_TARGET
{
    input.TexCoord = ApplyUvWrap(input.TexCoord);

    // The product is decoded: texture and tint are both display colours (and the power law is multiplicative).
    float4 color = DecodeColor4(SAMPLE_TEXTURE(Texture, input.TexCoord) * TintColor);
    color.a *= Alpha;
    ApplyAlphaTest(color.a);
    color.rgb = ApplyFog(color.rgb, input.PositionWS, 1.0f);
    return color;
}

float4 PS_Colored(VS_OUTPUT input) : SV_TARGET
{
    float4 color = float4(DecodeColor(TintColor.rgb), TintColor.a * Alpha);
    ApplyAlphaTest(color.a);
    color.rgb = ApplyFog(color.rgb, input.PositionWS, 1.0f);
    return color;
}

// --- Techniques ---

TECHNIQUE(Unlit_Textured, VS_Main, PS_Textured)
TECHNIQUE(Unlit_Colored,  VS_Main, PS_Colored)
