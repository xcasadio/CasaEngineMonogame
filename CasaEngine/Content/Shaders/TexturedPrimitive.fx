//-----------------------------------------------------------------------------
// TexturedPrimitive.fx
//
// Unlit 2D screen-space effect for textured, vertex-coloured triangle lists
// (VertexPositionColorTexture). Used by the CasaEngine MGUI backend to honour
// IUIDrawContext.DrawTexturedTriangleList, which maps textured paints onto
// rounded box geometry.
//
//   - Transforms vertices with a single pre-combined WorldViewProj matrix
//   - Samples Texture with the CALLER'S GraphicsDevice.SamplerStates[0]: the
//     sampler is declared through DECLARE_TEXTURE and carries no filter or
//     address entry on purpose, so the caller stays free to select a Wrap
//     sampler to tile the texture, or a Clamp one to stretch it. Adding any
//     entry to that declaration would bake a SamplerState into the effect and
//     silently override the caller's choice.
//   - Output = texel * vertex colour mask. No lighting and no alpha test, so a
//     fully transparent texel still writes a transparent fragment and blends as
//     the caller's BlendState dictates, rather than being discarded.
//
// Techniques:
//   TexturedPrimitive           — textured + vertex colour
//   TexturedPrimitive_HdrScale  — the same, with the HDR colour factor of a particle (ADR-0390): a second texture coordinate
//                                 holds factor / k in xyz and k = max(1, max(factor)) in w, computed on the CPU, and the
//                                 colour is DecodeColor(texel * colour * factor / k) * k. Used by the particle renderer
//                                 only, for quads whose factor is not 1: on OpenGL the factor is interpolated, and an
//                                 interpolated 1 can move a pixel by one level, so the quads of the factor 1 keep the first
//                                 technique. The UI keeps the first one too.
//-----------------------------------------------------------------------------

#include "Macros.fxh"

// --- Parameters ---

float4x4 WorldViewProj;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texture and the vertex colour are display colours.
// Only a renderer of the scene (the particle renderer, on its own clone of this effect) binds it; the UI backend never does,
// so the UI keeps its display colours.
float ColorPipelineIsLinear = 0.0f;

DECLARE_TEXTURE(Texture, 0);

#include "ColorPipeline.fxh"

// --- VS ---

struct VS_INPUT
{
    float3 Position : POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 Position : SV_POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD0;
};

VS_OUTPUT VS_Main(VS_INPUT input)
{
    VS_OUTPUT output;
    output.Position = mul(float4(input.Position, 1.0f), WorldViewProj);
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    return output;
}

// --- PS ---

float4 PS_Main(VS_OUTPUT input) : SV_TARGET
{
    return DecodeColor4(SAMPLE_TEXTURE(Texture, input.TexCoord) * input.Color);
}

// --- HDR colour factor (ADR-0390) ---

// The factor is the same at the four corners of a quad: it is not interpolated, so 1 stays exactly 1.
#if OPENGL
#define FLAT_ATTRIBUTE
#else
#define FLAT_ATTRIBUTE nointerpolation
#endif

struct VS_INPUT_HDR
{
    float3 Position : POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD0;
    float4 Scale    : TEXCOORD1;
};

struct VS_OUTPUT_HDR
{
    float4 Position : SV_POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD0;
    FLAT_ATTRIBUTE float4 Scale : TEXCOORD1;
};

VS_OUTPUT_HDR VS_HdrScale(VS_INPUT_HDR input)
{
    VS_OUTPUT_HDR output;
    output.Position = mul(float4(input.Position, 1.0f), WorldViewProj);
    output.Color = input.Color;
    output.TexCoord = input.TexCoord;
    output.Scale = input.Scale;
    return output;
}

float4 PS_HdrScale(VS_OUTPUT_HDR input) : SV_TARGET
{
    float4 color = SAMPLE_TEXTURE(Texture, input.TexCoord) * input.Color;
    color.rgb = DecodeColor(color.rgb * input.Scale.rgb) * input.Scale.a;
    return color;
}

// --- Techniques ---

TECHNIQUE(TexturedPrimitive, VS_Main, PS_Main)
TECHNIQUE(TexturedPrimitive_HdrScale, VS_HdrScale, PS_HdrScale)
