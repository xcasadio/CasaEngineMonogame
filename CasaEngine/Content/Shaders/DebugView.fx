//-----------------------------------------------------------------------------
// DebugView.fx
//
// The debug views of the static meshes (ADR-0509): Unlit (the base colour), Normals (the world normal, mapped from
// -1..1 to 0..1), Depth (the distance to the eye, from 0 to DebugDepthRange) and Overdraw (a fixed step per painted pixel, meant
// to be blended additively with a depth test and no depth write). The skinned meshes have their own techniques in skinEffect.fx.
//
// The values written are display values: nothing decodes or encodes them, so the colour read back is the one written here.
//
// Every view cuts the same pixels as the ordinary shaders: the alpha test on the texture alpha times the base colour alpha
// (AlphaCutoff <= 0 disables it) and the camera occlusion dither. It also applies the texture coordinate transform and the
// depth warp. Every constant is written by the draw site: HLSL initial values are not kept by every build.
//-----------------------------------------------------------------------------

#include "Macros.fxh"

float4x4 WorldViewProj;
float4x4 World;
float3x3 WorldInverseTranspose;
float3 EyePosition;

float4 BaseColor;
float HasBaseColorTexture;
float AlphaCutoff;
float DebugDepthRange;
// What Unlit writes for a blended surface: 0 opaque (colour, 1), 1 (colour, alpha), 2 (colour * alpha, alpha) for a material
// whose own shader multiplies by the alpha under a blend that does not.
float DebugAlphaOutput;

// The depth warp constants: see DepthWarp.fxh.
float4 WarpEyeStrength;
float4 WarpForwardPivot;
float4 WarpViewProjRowY;

// Camera occlusion dither: see CameraOcclusionDither.fxh.
float4 CameraOcclusionDither;

// The texture coordinate transform and wrap sub-rectangle: see UvTransform.fxh.
float4 UvTransform;
float4 UvWrapRect;
float4 UvWrapClamp;

#include "DepthWarp.fxh"
#include "CameraOcclusionDither.fxh"
#include "UvTransform.fxh"

// The strength of the normal map, as the material of the mesh applies it (1 for a material without that setting).
float NormalScale;

DECLARE_TEXTURE(Texture, 0);
DECLARE_TEXTURE(NormalTexture, 1);

static const float4 OverdrawStep = float4(0.12f, 0.06f, 0.02f, 1.0f);

struct VS_INPUT
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
};

struct VS_INPUT_TANGENT
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
    float4 Tangent  : TANGENT;  // .w = bitangent sign
};

struct VS_OUTPUT
{
    float4 Position      : SV_POSITION;
    float2 TexCoord      : TEXCOORD0;
    float3 Normal        : TEXCOORD1;
    float3 WorldPosition : TEXCOORD2;
    float4 OcclusionClip : TEXCOORD3;
};

VS_OUTPUT BuildOutput(float4 clipPosition, float3 worldPosition, float3 worldNormal, float2 texCoord)
{
    VS_OUTPUT output;
    float warpDeltaY = ComputeDepthWarpDeltaY(worldPosition);
    output.Position = ApplyDepthWarpToClip(clipPosition, warpDeltaY);
    output.TexCoord = ApplyUvTransform(texCoord);
    output.Normal = worldNormal;
    output.WorldPosition = worldPosition + float3(0.0f, warpDeltaY, 0.0f);
    output.OcclusionClip = output.Position;
    return output;
}

VS_OUTPUT VS_Static(VS_INPUT input)
{
    float4 position = float4(input.Position, 1.0f);
    return BuildOutput(
        mul(position, WorldViewProj),
        mul(position, World).xyz,
        mul(input.Normal, WorldInverseTranspose),
        input.TexCoord);
}

struct VS_OUTPUT_MAPPED
{
    float4 Position      : SV_POSITION;
    float2 TexCoord      : TEXCOORD0;
    float3 Normal        : TEXCOORD1;
    float3 WorldPosition : TEXCOORD2;
    float4 OcclusionClip : TEXCOORD3;
    float3 Tangent       : TEXCOORD4;
    float3 Bitangent     : TEXCOORD5;
};

VS_OUTPUT_MAPPED VS_StaticMapped(VS_INPUT_TANGENT input)
{
    float4 position = float4(input.Position, 1.0f);
    float3 normal = normalize(mul(input.Normal, WorldInverseTranspose));
    VS_OUTPUT basic = BuildOutput(mul(position, WorldViewProj), mul(position, World).xyz, normal, input.TexCoord);

    VS_OUTPUT_MAPPED output;
    output.Position = basic.Position;
    output.TexCoord = basic.TexCoord;
    output.Normal = basic.Normal;
    output.WorldPosition = basic.WorldPosition;
    output.OcclusionClip = basic.OcclusionClip;
    output.Tangent = normalize(mul(input.Tangent.xyz, (float3x3)World));
    output.Bitangent = cross(normal, output.Tangent) * input.Tangent.w;
    return output;
}

// Rejects the pixels the ordinary shaders reject and returns the base colour.
float4 SampleSurface(VS_OUTPUT input)
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 texel = SAMPLE_TEXTURE(Texture, ApplyUvWrap(input.TexCoord));
    float4 color = BaseColor * (HasBaseColorTexture > 0.5f ? texel : float4(1.0f, 1.0f, 1.0f, 1.0f));
    float alpha = color.a;
    if (AlphaCutoff > 0.0f)
    {
        clip(alpha - AlphaCutoff);
    }

    return color;
}

float4 PS_Unlit(VS_OUTPUT input) : SV_TARGET
{
    float4 color = SampleSurface(input);
    if (DebugAlphaOutput > 1.5f)
    {
        return float4(color.rgb * color.a, color.a);
    }

    return float4(color.rgb, DebugAlphaOutput > 0.5f ? color.a : 1.0f);
}

float4 PS_Normals(VS_OUTPUT input) : SV_TARGET
{
    float4 color = SampleSurface(input);
    return float4(normalize(input.Normal) * 0.5f + 0.5f, 1.0f);
}

// The normal the lit shaders light the pixel with: the one of the normal map, built the way LitForward and LitPbr do.
float4 PS_NormalsMapped(VS_OUTPUT_MAPPED input) : SV_TARGET
{
    VS_OUTPUT surface;
    surface.Position = input.Position;
    surface.TexCoord = input.TexCoord;
    surface.Normal = input.Normal;
    surface.WorldPosition = input.WorldPosition;
    surface.OcclusionClip = input.OcclusionClip;
    float4 color = SampleSurface(surface);

    float3 sampled = SAMPLE_TEXTURE(NormalTexture, ApplyUvWrap(input.TexCoord)).rgb * 2.0f - 1.0f;
    sampled.xy *= NormalScale;
    float3x3 basis = float3x3(normalize(input.Tangent), normalize(input.Bitangent), normalize(input.Normal));
    return float4(normalize(mul(sampled, basis)) * 0.5f + 0.5f, 1.0f);
}

float4 PS_Depth(VS_OUTPUT input) : SV_TARGET
{
    float4 color = SampleSurface(input);
    float depth = saturate(length(input.WorldPosition - EyePosition) / DebugDepthRange);
    return float4(depth, depth, depth, 1.0f);
}

float4 PS_Overdraw(VS_OUTPUT input) : SV_TARGET
{
    float4 color = SampleSurface(input);
    return OverdrawStep;
}

// The white copy of a texture for the lighting and no-texture views: white colours, the alpha of the source, drawn over a
// whole target of the size of the source.
struct VS_COPY
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
};

VS_COPY VS_WhiteCopy(float3 position : POSITION, float2 texCoord : TEXCOORD0)
{
    VS_COPY output;
    output.Position = float4(position, 1.0f);
    output.TexCoord = texCoord;
    return output;
}

float4 PS_WhiteCopy(VS_COPY input) : SV_TARGET
{
    return float4(1.0f, 1.0f, 1.0f, SAMPLE_TEXTURE(Texture, input.TexCoord).a);
}

// For a blend that adds the colour without scaling it by the alpha: black where the texture is empty.
float4 PS_WhiteCopyPremultiplied(VS_COPY input) : SV_TARGET
{
    float alpha = SAMPLE_TEXTURE(Texture, input.TexCoord).a;
    return float4(alpha, alpha, alpha, alpha);
}

TECHNIQUE(DebugWhiteCopy, VS_WhiteCopy, PS_WhiteCopy)
TECHNIQUE(DebugWhiteCopyPremultiplied, VS_WhiteCopy, PS_WhiteCopyPremultiplied)
TECHNIQUE(DebugUnlit, VS_Static, PS_Unlit)
TECHNIQUE(DebugNormals, VS_Static, PS_Normals)
TECHNIQUE(DebugNormalsMapped, VS_StaticMapped, PS_NormalsMapped)
TECHNIQUE(DebugDepth, VS_Static, PS_Depth)
TECHNIQUE(DebugOverdraw, VS_Static, PS_Overdraw)
