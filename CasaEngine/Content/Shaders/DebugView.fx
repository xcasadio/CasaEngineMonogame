//-----------------------------------------------------------------------------
// DebugView.fx
//
// The debug views of the static and instanced meshes (ADR-0509): Unlit (the base colour), Normals (the world normal, mapped from
// -1..1 to 0..1), Depth (the distance to the eye, from 0 to DebugDepthRange) and Overdraw (a fixed step per painted pixel, meant
// to be blended additively with a depth test and no depth write). The skinned meshes have their own techniques in skinEffect.fx.
//
// The values written are display values: nothing decodes or encodes them, so the colour read back is the one written here.
//
// Every view cuts the same pixels as the ordinary shaders: the alpha test on the texture alpha times the base colour alpha
// (AlphaCutoff <= 0 disables it) and the camera occlusion dither. It also applies the texture coordinate transform and the
// depth warp. Every constant is written by the draw site: HLSL initial values are not kept by every build.
//
// The instanced techniques read the world matrix of each instance from the second vertex stream (InstanceData: the four rows on
// BLENDWEIGHT0 to 3). World is then the identity and WorldViewProj the view-projection of the pass.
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

DECLARE_TEXTURE(Texture, 0);

static const float4 OverdrawStep = float4(0.12f, 0.06f, 0.02f, 1.0f);

struct VS_INPUT
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
};

struct VS_INPUT_INSTANCED
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
    float4 WorldRow0 : BLENDWEIGHT0;
    float4 WorldRow1 : BLENDWEIGHT1;
    float4 WorldRow2 : BLENDWEIGHT2;
    float4 WorldRow3 : BLENDWEIGHT3;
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

VS_OUTPUT VS_Instanced(VS_INPUT_INSTANCED input)
{
    float4x4 instanceWorld = float4x4(input.WorldRow0, input.WorldRow1, input.WorldRow2, input.WorldRow3);
    float4 worldPosition = mul(float4(input.Position, 1.0f), instanceWorld);

    // The cofactors of the upper 3x3 are its inverse transpose up to the determinant: only its sign matters once normalised.
    float3 row0 = input.WorldRow0.xyz;
    float3 row1 = input.WorldRow1.xyz;
    float3 row2 = input.WorldRow2.xyz;
    float3 normal = input.Normal.x * cross(row1, row2) + input.Normal.y * cross(row2, row0) + input.Normal.z * cross(row0, row1);
    normal *= dot(row0, cross(row1, row2)) < 0.0f ? -1.0f : 1.0f;

    return BuildOutput(mul(worldPosition, WorldViewProj), worldPosition.xyz, normal, input.TexCoord);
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
    return float4(color.rgb, 1.0f);
}

float4 PS_Normals(VS_OUTPUT input) : SV_TARGET
{
    float4 color = SampleSurface(input);
    return float4(normalize(input.Normal) * 0.5f + 0.5f, 1.0f);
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

TECHNIQUE(DebugUnlit, VS_Static, PS_Unlit)
TECHNIQUE(DebugUnlit_Instanced, VS_Instanced, PS_Unlit)
TECHNIQUE(DebugNormals, VS_Static, PS_Normals)
TECHNIQUE(DebugNormals_Instanced, VS_Instanced, PS_Normals)
TECHNIQUE(DebugDepth, VS_Static, PS_Depth)
TECHNIQUE(DebugDepth_Instanced, VS_Instanced, PS_Depth)
TECHNIQUE(DebugOverdraw, VS_Static, PS_Overdraw)
TECHNIQUE(DebugOverdraw_Instanced, VS_Instanced, PS_Overdraw)
