#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// Screen transition through a mask (ADR-0343). The overlay colour of the screen effect covers the view in the order of the
// grey levels of a mask texture stretched over it: the darker pixels first. With m the grey level (the red channel of the
// mask, 1 - grey when Invert), c the coverage and s the softness, w = max(s, 1/255) / 2 and
// x = saturate((c * (1 + 2w) - m) / (2w)); the pixel shows the overlay alpha times x * x * (3 - 2x). At c = 0 nothing is
// covered and at c = 1 everything is, whatever the softness. ScreenTransitionMask.Cover computes the same value on the CPU.
// The blend modes that ignore alpha (additive, subtractive) scale the colour by the same factor instead (ColorCover = 1).
// Technique Sprite: a quad of SpriteRendererComponent. Technique SpriteBatch: a pixel shader only, for a SpriteBatch whose
// vertex colour is the overlay colour (the cutscene preview of the editor).

float4x4 ViewProj;
float4x4 World;
float4 Color;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the overlay colour is a display colour.
float ColorPipelineIsLinear = 0.0f;

#include "ColorPipeline.fxh"

// Advance of the mask, from 0 (nothing covered) to 1 (everything covered).
float Coverage = 1.0f;

// Width of the soft edge, in grey levels from 0 to 1.
float Softness = 0.0f;

// 1 to cover the lighter pixels first.
float Invert = 0.0f;

// 1 when the blend ignores alpha: the colour is scaled by the cover instead of only the alpha.
float ColorCover = 0.0f;

Texture2D Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
};

float Cover(float grey)
{
    float m = Invert > 0.5f ? 1.0f - grey : grey;
    float w = max(Softness, 1.0f / 255.0f) * 0.5f;
    float x = saturate((Coverage * (1.0f + 2.0f * w) - m) / (2.0f * w));
    return x * x * (3.0f - 2.0f * x);
}

float4 Veil(float4 colour, float2 textureCoordinates)
{
    float cover = Cover(tex2D(TextureSampler, textureCoordinates).r);
    float4 veil = float4(colour.rgb * lerp(1.0f, cover, ColorCover), colour.a * cover);
    if (veil.a <= 0.01f)
    {
        discard;
    }

    return DecodeColor4(veil);
}

struct VS_INPUT
{
    float3 position : POSITION;
    float2 textureCoordinates : TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 position : POSITION;
    float2 textureCoordinates : TEXCOORD0;
};

VS_OUTPUT VS(VS_INPUT vertex)
{
    VS_OUTPUT Out = (VS_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.textureCoordinates = vertex.textureCoordinates;
    return Out;
}

float4 PS(VS_OUTPUT input) : COLOR
{
    return Veil(Color, input.textureCoordinates);
}

technique Sprite
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PS();
    }
}

struct SPRITE_BATCH_OUTPUT
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 textureCoordinates : TEXCOORD0;
};

float4 PSSpriteBatch(SPRITE_BATCH_OUTPUT input) : COLOR
{
    return Veil(input.color, input.textureCoordinates);
}

technique SpriteBatch
{
    pass
    {
        PixelShader = compile DEBUG_PS_SHADERMODEL PSSpriteBatch();
    }
}
