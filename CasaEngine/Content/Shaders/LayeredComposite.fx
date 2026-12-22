#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// Composition of a view drawn in two resolutions (ADR-0333): one quad over the whole native target reads the colour of the 2D
// layers, drawn into a target of the virtual size, with point sampling, so each virtual pixel covers k x k native pixels.
// The technique ColourAndDepth also reads, at the same virtual pixel, the window depth of the 2D layers (red channel of a
// floating-point target, 1 where none was drawn) and writes it as the depth of the native pixel: the depth edges are the
// colour edges. The quad is given in clip space, with the texture coordinates (0, 0) at the top-left corner.

Texture2D ColorTexture;
sampler2D ColorSampler = sampler_state
{
    Texture = <ColorTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

Texture2D DepthTexture;
sampler2D DepthSampler = sampler_state
{
    Texture = <DepthTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VS_INPUT
{
    float4 position : POSITION0;
    float2 textureCoordinates : TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 position : POSITION0;
    float2 textureCoordinates : TEXCOORD0;
};

VS_OUTPUT VS(VS_INPUT input)
{
    VS_OUTPUT output;
    output.position = input.position;
    output.textureCoordinates = input.textureCoordinates;
    return output;
}

float4 PSColour(VS_OUTPUT input) : COLOR0
{
    return tex2D(ColorSampler, input.textureCoordinates);
}

technique Colour
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PSColour();
    }
}

struct PS_DEPTH_OUTPUT
{
    float4 color : COLOR0;
    float depth : DEPTH0;
};

PS_DEPTH_OUTPUT PSColourAndDepth(VS_OUTPUT input)
{
    PS_DEPTH_OUTPUT output;
    output.color = tex2D(ColorSampler, input.textureCoordinates);
    output.depth = tex2D(DepthSampler, input.textureCoordinates).r;
    return output;
}

technique ColourAndDepth
{
    pass
    {
        VertexShader = compile DEBUG_VS_SHADERMODEL VS();
        PixelShader = compile DEBUG_PS_SHADERMODEL PSColourAndDepth();
    }
}
