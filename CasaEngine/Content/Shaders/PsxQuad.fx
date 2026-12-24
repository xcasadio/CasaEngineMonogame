#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// Free PSX quad (ADR-0068). It draws the quads of SpriteRendererComponent.DrawPsxQuad at the resolution of the screen, with the
// rule of the plan of E19.g G2b: at the integer factor k (screen pixels per PS1 pixel), for the screen pixel (sx, sy),
//  - coverage: the top-left corner of the screen pixel, (sx / k, sy / k) in PS1 units, is tested against the quad (top-left rule).
//    The rasterizer samples the pixel centre, so the vertex shader moves the geometry half a SCREEN pixel right and down.
//  - texel: floor(u(p) + 1/2), p = ((sx + 1/2) / k - 1/2, (sy + 1/2) / k - 1/2), u the affine map of the triangle that covers.
//    The interpolated coordinate is the one at the top-left corner (the geometry shift); the CPU already added 1/2 texel plus
//    1/4096 texel to it; the pixel shader moves it to p with the term -(k / 2 - 1/2) (ddx + ddy) (zero at k = 1) and then
//    chooses the texel itself (floor, then a read at the centre of that texel): the sampler decides nothing, because Direct3D 11
//    only guarantees 8 sub-texel bits, so a pixel just under a texel boundary could flip.
//    ddy follows the convention of the back end (window y up under OpenGL, down under Direct3D): the vertex shader also passes the
//    screen row (increasing downward, one unit per pixel) and the pixel shader takes the sign of its ddy, so the derivative of
//    the texture coordinate is always the one along a screen row going down.
//  - upright quads (ADR-0404): when the edges are parallel to the axes, p is the PS1 pixel that holds the screen pixel,
//    (floor(sx / k), floor(sy / k)), counted from the top-left corner of the quad. Quads that overlap or touch then hand over to
//    each other on the same pixels as on the PS1. Only the other quads keep the rule above.
//  - window: the chosen texel is kept inside the image of the quad (ADR-0404). An enlarged quad has screen pixels beyond its last
//    PS1 sampling point: their coordinate runs past the last texel of the window, into its neighbour in the texture.
// Otherwise the pixel logic of SpriteBatch.fx: raw-alpha window, then the rejection of a texel whose alpha is at most 0.01.

float4x4 ViewProj;
float4x4 World;
float4 Color;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texel and the colour are display colours.
float ColorPipelineIsLinear = 0.0f;

#include "ColorPipeline.fxh"

// Half a screen pixel in clip space, to the right and down: (1 / viewport width, -1 / viewport height).
float2 HalfPixel;

// k: screen pixels per world unit (PS1 pixel).
float Scale = 1.0f;

// Size of the bound texture in texels.
float2 TextureSize = float2(1.0f, 1.0f);

// Upright quads: 1, else 0; their left and top edges in the space of the vertices; the texel coordinate of their first PS1 pixel;
// its change for one PS1 pixel to the right (x, y) and down (z, w).
float Upright = 0.0f;
float2 UprightOrigin = float2(0.0f, 0.0f);
float2 UprightTexel = float2(0.0f, 0.0f);
float4 UprightStep = float4(0.0f, 0.0f, 0.0f, 0.0f);

// First and last texel (x, y, then x, y, both included) a quad may show.
float4 TexelBounds = float4(0.0f, 0.0f, 16383.0f, 16383.0f);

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
    float2 textureCoordinates : TEXCOORD0;
    float screenRow : TEXCOORD1;
    float2 quadPosition : TEXCOORD2;
};

// The texel a pixel shows. A 1/64 of a PS1 pixel absorbs the rounding of the interpolated position on a pixel boundary.
float2 ChooseTexel(float2 textureCoordinates, float screenRow, float2 quadPosition)
{
    float2 t = textureCoordinates * TextureSize;
    t -= (0.5f * Scale - 0.5f) * (ddx(t) + ddy(t) * sign(ddy(screenRow)));

    float2 pixel = floor(quadPosition + 1.0f / 64.0f);
    t = lerp(t, UprightTexel + pixel.x * UprightStep.xy + pixel.y * UprightStep.zw, Upright);
    return clamp(floor(t), TexelBounds.xy, TexelBounds.zw);
}

// The PS1 pixels from the left and top edges of an upright quad.
float2 QuadPosition(float3 position)
{
    return float2(position.x - UprightOrigin.x, UprightOrigin.y - position.y);
}

VS_OUTPUT VS(VS_INPUT vertex)
{
    VS_OUTPUT Out = (VS_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.screenRow = Out.position.y / (2.0f * HalfPixel.y * Out.position.w);
    Out.position.xy += HalfPixel * Out.position.w;
    Out.textureCoordinates = vertex.textureCoordinates;
    Out.quadPosition = QuadPosition(vertex.position);
    return Out;
}

float4 PS(VS_OUTPUT input) : COLOR
{
    float2 texel = ChooseTexel(input.textureCoordinates, input.screenRow, input.quadPosition);
    float4 sampled = tex2D(TextureSampler, (texel + 0.5f) / TextureSize);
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

// Depth of the 2D layers of a view drawn in two resolutions (ADR-0333): the coverage and the texel of PS, the same rejection,
// and the window depth of the pixel written in the red channel of a floating-point target (clip z and w interpolated with the
// perspective, divided per pixel).
struct VS_DEPTH_OUTPUT
{
    float4 position : POSITION;
    float2 textureCoordinates : TEXCOORD0;
    float screenRow : TEXCOORD1;
    float2 quadPosition : TEXCOORD2;
    float2 depth : TEXCOORD3;
};

VS_DEPTH_OUTPUT VSDepth(VS_INPUT vertex)
{
    VS_DEPTH_OUTPUT Out = (VS_DEPTH_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.depth = Out.position.zw;
    Out.screenRow = Out.position.y / (2.0f * HalfPixel.y * Out.position.w);
    Out.position.xy += HalfPixel * Out.position.w;
    Out.textureCoordinates = vertex.textureCoordinates;
    Out.quadPosition = QuadPosition(vertex.position);
    return Out;
}

float4 PSDepth(VS_DEPTH_OUTPUT input) : COLOR
{
    float2 texel = ChooseTexel(input.textureCoordinates, input.screenRow, input.quadPosition);
    float4 sampled = tex2D(TextureSampler, (texel + 0.5f) / TextureSize);
    if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y)
    {
        discard;
    }

    if ((sampled * Color).a <= 0.01f)
    {
        discard;
    }

    return float4(input.depth.x / input.depth.y, 0.0f, 0.0f, 1.0f);
}

technique Depth
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VSDepth();
        PixelShader = compile DEBUG_PS_SHADERMODEL PSDepth();
    }
}
