#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

float4x4 ViewProj;
float4x4 World;
float4 Color;

// 1 when the view renders in the linear colour pipeline (ADR-0106): the texel and the colour are display colours.
float ColorPipelineIsLinear = 0.0f;

#include "ColorPipeline.fxh"

// Raw-alpha window (min, max] of the texels this draw keeps (ADR-0051). A texel whose own alpha, before the Color
// product, is outside the window is discarded. The neutral window (-1, 2) keeps everything, so a draw that does not set
// the window behaves exactly as before it existed. The test reads the sampled alpha as it is stored: it assumes the point
// sampling the sprite renderer sets (a filtered sample would blend the alpha of neighbours).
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
    float4 sampled = tex2D(TextureSampler, input.textureCoordinates);
    if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y)
    {
        discard;
    }

    float4 texel = sampled * Color;
    if (texel.a <= 0.01f)
    {
	    discard;
    }

    return DecodeColor4(texel);
}

technique Simple
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PS();
    }
}

// Depth of the 2D layers of a view drawn in two resolutions (ADR-0333): the same texels as PS are kept (same raw-alpha
// window, same rejection of an alpha at most 0.01), and the window depth of the pixel is written in the red channel of a
// floating-point target. The clip z and w are interpolated with the perspective and divided per pixel, which gives the depth
// the rasterizer computes.
struct VS_DEPTH_OUTPUT
{
    float4 position : POSITION;
    float2 textureCoordinates : TEXCOORD0;
    float2 depth : TEXCOORD1;
};

VS_DEPTH_OUTPUT VSDepth(VS_INPUT vertex)
{
    VS_DEPTH_OUTPUT Out = (VS_DEPTH_OUTPUT) 0;
    Out.position = mul(float4(vertex.position, 1.0f), mul(World, ViewProj));
    Out.textureCoordinates = vertex.textureCoordinates;
    Out.depth = Out.position.zw;
    return Out;
}

float4 PSDepth(VS_DEPTH_OUTPUT input) : COLOR
{
    float4 sampled = tex2D(TextureSampler, input.textureCoordinates);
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
