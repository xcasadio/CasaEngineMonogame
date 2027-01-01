#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// A sprite repeated over a whole rectangle with one quad (ADR-0612 D4). The texture coordinates of the quad are places in the
// layer, in texels of the image, from the top-left corner of one of its copies. The pixel shader brings each place back into one
// cell, rejects what lies between two copies, and reads the centre of the texel inside the source rectangle: two copies have no
// edge between them, and a neighbour in the sheet is never read. The mip level is chosen from the place before it is brought
// back, so that it does not jump from one copy to the next.
// With the screen texel snap (ADR-0301) the place comes from the position of the pixel on the screen and from the grid of that
// copy, as in ScreenTexelSprite.fx, and the read is at the first level: the layer picks the texels a snapped sprite would.
// Otherwise the pixel logic of SpriteBatch.fx: raw-alpha window, then the rejection of a texel whose alpha is at most 0.01.

float4x4 ViewProj;
float4x4 World;
float4 Color;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texel and the colour are display colours.
float ColorPipelineIsLinear = 0.0f;

#include "ColorPipeline.fxh"

// Distance between two copies, in texels of the image; 0 on an axis without repetition.
float2 Cell = float2(0.0f, 0.0f);

// Size of the viewport in pixels.
float2 ViewportSize = float2(1.0f, 1.0f);

// Grid of the copy the places are measured from, in pixels of the viewport: top-left corner of its first texel, size of a
// texel. A size of 0 is no screen texel snap.
float2 GridOrigin = float2(0.0f, 0.0f);
float2 GridTexelSize = float2(0.0f, 0.0f);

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
    float2 place : TEXCOORD0;
    float4 clipPosition : TEXCOORD1;
};

VS_OUTPUT VS(VS_INPUT vertex)
{
    VS_OUTPUT Out = (VS_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.place = vertex.textureCoordinates;
    Out.clipPosition = Out.position;
    return Out;
}

// The place in one cell. A place on the edge of a cell belongs to the copy that starts there, whatever its rounding.
float WrapAxis(float place, float cell)
{
    if (cell <= 0.0f)
    {
        return place;
    }

    return clamp(place - floor(place / cell) * cell, 0.0f, cell - 1.0f / 1024.0f);
}

float4 SampleLayer(VS_OUTPUT input)
{
    float2 place = input.place;
    float2 alongX = ddx(place);
    float2 alongY = ddy(place);
    float level = 0.5f * log2(max(max(dot(alongX, alongX), dot(alongY, alongY)), 1.0f));

    bool isSnapped = GridTexelSize.x != 0.0f;
    if (isSnapped)
    {
        float2 ndc = input.clipPosition.xy / input.clipPosition.w;
        float2 screen = float2(ndc.x + 1.0f, 1.0f - ndc.y) * 0.5f * ViewportSize;
        place = (floor(screen) + 0.5f - GridOrigin) / GridTexelSize;
        level = 0.0f;
    }

    float2 biased = place + 1.0f / 4096.0f;
    float2 texel = floor(float2(WrapAxis(biased.x, Cell.x), WrapAxis(biased.y, Cell.y)));

    // On an axis without repetition the quad ends with the image: what is past its edge is a rounding. On the screen grid it is
    // not: the grid says where the image ends.
    texel.x = Cell.x <= 0.0f && !isSnapped ? clamp(texel.x, 0.0f, SourceRectangle.z - 1.0f) : texel.x;
    texel.y = Cell.y <= 0.0f && !isSnapped ? clamp(texel.y, 0.0f, SourceRectangle.w - 1.0f) : texel.y;
    if (texel.x < 0.0f || texel.y < 0.0f || texel.x >= SourceRectangle.z || texel.y >= SourceRectangle.w)
    {
        discard;
    }

    float4 sampled = tex2Dlod(TextureSampler, float4((SourceRectangle.xy + texel + 0.5f) / TextureSize, 0.0f, level));
    if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y)
    {
        discard;
    }

    float4 result = sampled * Color;
    if (result.a <= 0.01f)
    {
        discard;
    }

    return result;
}

float4 PS(VS_OUTPUT input) : COLOR
{
    float4 result = SampleLayer(input);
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

// Depth of the 2D layers of a view drawn in two resolutions (ADR-0333): the texels PS keeps, and the window depth of the pixel
// in the red channel of a floating-point target.
float4 PSDepth(VS_OUTPUT input) : COLOR
{
    SampleLayer(input);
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
