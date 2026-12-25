//-----------------------------------------------------------------------------
// UnlitTexture.fx
//
// A minimal unlit material shader:
//   - Transforms vertices using WorldViewProj
//   - Samples an BasColor texture (optional)
//   - Multiplies by TintColor (RGBA) and Alpha
//   - Brings TintColor towards the tint of the render group (GroupTint.fxh, ADR-0436)
//   - Blends toward the world fog colour (Fog.fxh, ADR-0321)
//   - Applies the render-only depth warp to the clip position (DepthWarp.fxh, ADR-0322)
//
// Techniques:
//   Unlit_Textured  — with texture sampling
//   Unlit_Colored   — solid tint color only (no texture)
//   UnlitEffect_*, UnlitEffectOpaque_* — the meshes of a visual effect, blended or opaque (see below)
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

// Camera occlusion dither (ADR-0394), written by CameraOcclusionShaderBinder at every draw: see CameraOcclusionDither.fxh.
float4   CameraOcclusionDither;

// The tint of the render group (ADR-0436), written by GroupTintShaderBinder around a tinted draw: see GroupTint.fxh.
float4   GroupTint;

// The texture coordinate transform (ADR-0324), written at every draw: see UvTransform.fxh.
float4   UvTransform = float4(1, 1, 0, 0);
// The wrap sub-rectangle (ADR-0325), written at every draw: UvWrapRect xy min, zw size (zero = off); UvWrapClamp xy lower, zw upper bound.
float4   UvWrapRect;
float4   UvWrapClamp;

#include "ColorPipeline.fxh"
#include "Fog.fxh"
#include "DepthWarp.fxh"
#include "CameraOcclusionDither.fxh"
#include "GroupTint.fxh"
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
    float4 OcclusionClip : TEXCOORD2;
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
    output.OcclusionClip = output.Position;
    return output;
}

// --- PS ---

float4 PS_Textured(VS_OUTPUT input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    input.TexCoord = ApplyUvWrap(input.TexCoord);

    // The product is decoded: texture and tint are both display colours (and the power law is multiplicative).
    float4 color = DecodeColor4(SAMPLE_TEXTURE(Texture, input.TexCoord) * float4(ApplyGroupTint(TintColor.rgb), TintColor.a));
    color.a *= Alpha;
    ApplyAlphaTest(color.a);
    color.rgb = ApplyFog(color.rgb, input.PositionWS, 1.0f);
    return color;
}

float4 PS_Colored(VS_OUTPUT input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 color = float4(DecodeColor(ApplyGroupTint(TintColor.rgb)), TintColor.a * Alpha);
    ApplyAlphaTest(color.a);
    color.rgb = ApplyFog(color.rgb, input.PositionWS, 1.0f);
    return color;
}

// --- Techniques ---

TECHNIQUE(Unlit_Textured, VS_Main, PS_Textured)
TECHNIQUE(Unlit_Colored,  VS_Main, PS_Colored)

// --- Effect techniques (ADR-0351) ---
//
// The draw of a static model that an effect plays (StaticEffectMaterial): no lighting, the vertex colours of the mesh kept,
// the base tint of ADR-0296 and a premultiplied output (the three blend modes of the effect expect it, as the skinned ones do).
// The constants and techniques above are not touched.
//
//   modulation = lerp(TintColor.rgb * vertexColor.rgb, EffectBaseTintColor, EffectBaseTintAmount)   (display colours)
//   rgb        = DecodeColor(texel.rgb * modulation) * EffectColorIntensity
//   alpha      = texel.a * TintColor.a * vertexColor.a * Alpha
//
// An HDR colour c (ADR-0397) reaches TintColor as c / k, k = max(1, max(c)), and EffectColorIntensity is lerp(k, 1,
// EffectBaseTintAmount), both computed on the CPU: for c <= 1 the factor is exactly 1 and the pixel is the one it always was.

float3 EffectBaseTintColor = float3(1, 1, 1);
float  EffectBaseTintAmount = 0.0f;
float  EffectColorIntensity = 1.0f;

// The cell of an atlas a mesh flipbook shows (ADR-0384): uv * xy + zw, the identity by default. Read by the two effect vertex
// shaders only; StaticEffectMaterial sets it at every bind.
float4 EffectUvTransform = float4(1, 1, 0, 0);

// An image captured while the game runs (ADR-0413): x is 1 when it holds linear light, y is 1 when its colour is premultiplied by its
// coverage. Zero for every other texture, which is drawn as it always was. StaticEffectMaterial sets it at every bind.
float2 EffectImage = float2(0, 0);

struct VS_INPUT_VC
{
    float3 Position : POSITION;
    float3 Normal   : NORMAL;
    float2 TexCoord : TEXCOORD0;
    float4 Color    : COLOR0;
};

struct VS_OUTPUT_EFFECT
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
    float4 OcclusionClip : TEXCOORD1;
    float4 Color    : COLOR0;
};

VS_OUTPUT_EFFECT VS_Effect(VS_INPUT input)
{
    VS_OUTPUT_EFFECT output;
    output.Position = mul(float4(input.Position, 1.0f), WorldViewProj);
    output.TexCoord = input.TexCoord * EffectUvTransform.xy + EffectUvTransform.zw;
    output.Color = float4(1.0f, 1.0f, 1.0f, 1.0f);
    output.OcclusionClip = output.Position;
    return output;
}

VS_OUTPUT_EFFECT VS_EffectVertexColor(VS_INPUT_VC input)
{
    VS_OUTPUT_EFFECT output;
    output.Position = mul(float4(input.Position, 1.0f), WorldViewProj);
    output.TexCoord = input.TexCoord * EffectUvTransform.xy + EffectUvTransform.zw;
    output.Color = input.Color;
    output.OcclusionClip = output.Position;
    return output;
}

// Linear light as display colours, the exact inverse of DecodeColor. A view in display colours shows nothing above 1.
float3 EncodeImage(float3 light)
{
    float3 display = pow(abs(light), 1.0f / 2.2f);
    return ColorPipelineIsLinear > 0.5f ? display : min(display, 1.0f);
}

float4 ShadeImage(float3 modulation, float vertexAlpha, float4 texel)
{
    float opacity = TintColor.a * vertexAlpha * Alpha;
    bool isLinear = EffectImage.x > 0.5f;
    float3 rgb = texel.rgb;
    if (EffectImage.y > 0.5f)
    {
        if (isLinear == (ColorPipelineIsLinear > 0.5f))
        {
            // The view adds the light the image was taken in: the filtered texel is right as it is, the glow around a silhouette too.
            return float4(rgb * DecodeColor(modulation) * EffectColorIntensity, texel.a) * opacity;
        }

        rgb = texel.a > 0.0f ? rgb / texel.a : float3(0.0f, 0.0f, 0.0f);
    }

    if (isLinear)
    {
        rgb = EncodeImage(rgb);
    }

    float alpha = texel.a * opacity;
    return float4(DecodeColor(rgb * modulation) * EffectColorIntensity * alpha, alpha);
}

float4 ShadeEffect(float4 vertexColor, float4 texel)
{
    float3 modulation = lerp(TintColor.rgb * vertexColor.rgb, EffectBaseTintColor, EffectBaseTintAmount);
    if (EffectImage.x + EffectImage.y > 0.5f)
    {
        return ShadeImage(modulation, vertexColor.a, texel);
    }

    float alpha = texel.a * TintColor.a * vertexColor.a * Alpha;
    float3 rgb = DecodeColor(texel.rgb * modulation) * EffectColorIntensity;
    return float4(rgb * alpha, alpha);
}

float4 PS_EffectTextured(VS_OUTPUT_EFFECT input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    return ShadeEffect(input.Color, SAMPLE_TEXTURE(Texture, input.TexCoord));
}

float4 PS_EffectColored(VS_OUTPUT_EFFECT input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    return ShadeEffect(input.Color, float4(1.0f, 1.0f, 1.0f, 1.0f));
}

TECHNIQUE(UnlitEffect_Textured,               VS_Effect,            PS_EffectTextured)
TECHNIQUE(UnlitEffect_Colored,                VS_Effect,            PS_EffectColored)
TECHNIQUE(UnlitEffect_Textured_VertexColor,   VS_EffectVertexColor, PS_EffectTextured)
TECHNIQUE(UnlitEffect_Colored_VertexColor,    VS_EffectVertexColor, PS_EffectColored)

// --- Opaque effect techniques (ADR-0413) ---
//
// The same colour law, drawn as the scenery is: the depth warp and the fog of the view, an alpha of 1, and the pixels whose texture
// alpha is under AlphaCutoff dropped. The alpha factors (material, vertex, Alpha) are not read: the scene depth pass cuts on the
// texture alone. The coordinates take the transform of the item (UvTransform), as that pass does, not EffectUvTransform.

struct VS_OUTPUT_EFFECT_OPAQUE
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
    float4 OcclusionClip : TEXCOORD1;
    float3 PositionWS : TEXCOORD2;
    float4 Color    : COLOR0;
};

VS_OUTPUT_EFFECT_OPAQUE TransformOpaqueEffect(float3 position, float2 texCoord, float4 color)
{
    VS_OUTPUT_EFFECT_OPAQUE output;
    float3 positionWS = mul(float4(position, 1.0f), World).xyz;
    float warpDeltaY = ComputeDepthWarpDeltaY(positionWS);
    output.Position = ApplyDepthWarpToClip(mul(float4(position, 1.0f), WorldViewProj), warpDeltaY);
    output.TexCoord = ApplyUvTransform(texCoord);
    output.PositionWS = positionWS + float3(0.0f, warpDeltaY, 0.0f);
    output.Color = color;
    output.OcclusionClip = output.Position;
    return output;
}

VS_OUTPUT_EFFECT_OPAQUE VS_EffectOpaque(VS_INPUT input)
{
    return TransformOpaqueEffect(input.Position, input.TexCoord, float4(1.0f, 1.0f, 1.0f, 1.0f));
}

VS_OUTPUT_EFFECT_OPAQUE VS_EffectOpaqueVertexColor(VS_INPUT_VC input)
{
    return TransformOpaqueEffect(input.Position, input.TexCoord, input.Color);
}

float4 ShadeOpaqueEffect(VS_OUTPUT_EFFECT_OPAQUE input, float3 texel)
{
    float3 modulation = lerp(TintColor.rgb * input.Color.rgb, EffectBaseTintColor, EffectBaseTintAmount);
    float3 rgb = DecodeColor(texel * modulation) * EffectColorIntensity;
    return float4(ApplyFog(rgb, input.PositionWS, 1.0f), 1.0f);
}

float4 PS_EffectOpaqueTextured(VS_OUTPUT_EFFECT_OPAQUE input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    float4 texel = SAMPLE_TEXTURE(Texture, ApplyUvWrap(input.TexCoord));
    ApplyAlphaTest(texel.a);
    return ShadeOpaqueEffect(input, EffectImage.x > 0.5f ? EncodeImage(texel.rgb) : texel.rgb);
}

float4 PS_EffectOpaqueColored(VS_OUTPUT_EFFECT_OPAQUE input) : SV_TARGET
{
    ClipCameraOcclusion(input.OcclusionClip);
    return ShadeOpaqueEffect(input, float3(1.0f, 1.0f, 1.0f));
}

TECHNIQUE(UnlitEffectOpaque_Textured,             VS_EffectOpaque,            PS_EffectOpaqueTextured)
TECHNIQUE(UnlitEffectOpaque_Colored,              VS_EffectOpaque,            PS_EffectOpaqueColored)
TECHNIQUE(UnlitEffectOpaque_Textured_VertexColor, VS_EffectOpaqueVertexColor, PS_EffectOpaqueTextured)
TECHNIQUE(UnlitEffectOpaque_Colored_VertexColor,  VS_EffectOpaqueVertexColor, PS_EffectOpaqueColored)
