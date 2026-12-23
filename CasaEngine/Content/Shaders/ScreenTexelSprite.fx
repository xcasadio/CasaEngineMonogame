#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// Sprite whose texel is chosen from its position on the screen (ADR-0301). The CPU gives the grid of the sprite on the screen:
// the position of the top-left corner of the first texel of the source rectangle, in pixels of the viewport from its
// top-left corner, and the size of a texel in pixels, both rounded to a fixed grid. The pixel shader rebuilds the position of
// the pixel centre from the clip position interpolated with the perspective, snaps it to the exact pixel centre (the error of
// the interpolation is far below half a pixel), and picks the texel floor((centre - origin) / size + 1/4096) of the source
// rectangle. Two sprites with the same grid get the same inputs at a pixel, so they pick the same texel there, whatever their
// depth: the interpolated texture coordinate, which differs by its rounding from one depth to the other, is not used.
// No system value is read (VPOS under OpenGL has its own vertical convention): the clip position is a plain varying, taken
// before the back end adjusts the position it rasterizes.
// Otherwise the pixel logic of SpriteBatch.fx: raw-alpha window, then the rejection of a texel whose alpha is at most 0.01.

float4x4 ViewProj;
float4x4 World;
float4 Color;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texel and the colour are display colours.
float ColorPipelineIsLinear = 0.0f;

#include "ColorPipeline.fxh"

// Size of the viewport in pixels.
float2 ViewportSize = float2(1.0f, 1.0f);

// Grid of the sprite on the screen, in pixels of the viewport: top-left corner of the first texel, size of a texel.
float2 GridOrigin = float2(0.0f, 0.0f);
float2 GridTexelSize = float2(1.0f, 1.0f);

// Source rectangle in the texture, in texels: x, y, width, height.
float4 SourceRectangle = float4(0.0f, 0.0f, 1.0f, 1.0f);

// Size of the bound texture in texels.
float2 TextureSize = float2(1.0f, 1.0f);

// Raw-alpha window (min, max] of the texels this draw keeps (ADR-0051), as in SpriteBatch.fx.
float2 AlphaWindow = float2(-1.0f, 2.0f);

Texture2D Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
};

struct VS_INPUT
{
    float3 position : POSITION;
    float2 textureCoordinates: TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 position : POSITION;
    float4 clipPosition : TEXCOORD0;
};

VS_OUTPUT VS(VS_INPUT vertex)
{
    VS_OUTPUT Out = (VS_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.clipPosition = Out.position;
    return Out;
}

float4 PS(VS_OUTPUT input) : COLOR
{
    float2 ndc = input.clipPosition.xy / input.clipPosition.w;
    float2 screen = float2(ndc.x + 1.0f, 1.0f - ndc.y) * 0.5f * ViewportSize;
    float2 centre = floor(screen) + 0.5f;

    float2 texel = floor((centre - GridOrigin) / GridTexelSize + 1.0f / 4096.0f);
    if (texel.x < 0.0f || texel.y < 0.0f || texel.x >= SourceRectangle.z || texel.y >= SourceRectangle.w)
    {
        discard;
    }

    // No derivative is needed: the texel is chosen, the read is at its centre.
    float4 sampled = tex2Dlod(TextureSampler, float4((SourceRectangle.xy + texel + 0.5f) / TextureSize, 0.0f, 0.0f));
    if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y)
    {
        discard;
    }

    float4 result = sampled * Color;
    if (result.a <= 0.01f)
    {
        discard;
    }

    return DecodeColor4(result);
}

technique Simple
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PS();
    }
}

// Depth of the 2D layers of a view drawn in two resolutions (ADR-0333): the texel choice of PS, the same rejection, and the
// window depth of the pixel, from the clip position PS already interpolates, written in the red channel of a floating-point
// target.
float4 PSDepth(VS_OUTPUT input) : COLOR
{
    float2 ndc = input.clipPosition.xy / input.clipPosition.w;
    float2 screen = float2(ndc.x + 1.0f, 1.0f - ndc.y) * 0.5f * ViewportSize;
    float2 centre = floor(screen) + 0.5f;

    float2 texel = floor((centre - GridOrigin) / GridTexelSize + 1.0f / 4096.0f);
    if (texel.x < 0.0f || texel.y < 0.0f || texel.x >= SourceRectangle.z || texel.y >= SourceRectangle.w)
    {
        discard;
    }

    float4 sampled = tex2Dlod(TextureSampler, float4((SourceRectangle.xy + texel + 0.5f) / TextureSize, 0.0f, 0.0f));
    if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y)
    {
        discard;
    }

    if ((sampled * Color).a <= 0.01f)
    {
        discard;
    }

    return float4(input.clipPosition.z / input.clipPosition.w, 0.0f, 0.0f, 1.0f);
}

technique Depth
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PSDepth();
    }
}
