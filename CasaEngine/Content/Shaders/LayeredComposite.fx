#if OPENGL
#define DEBUG_VS_SHADERMODEL vs_3_0
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_VS_SHADERMODEL vs_4_0
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// Composition of a view drawn in two resolutions (ADR-0333): one quad over the whole native target reads the colour of the 2D
// layers, drawn into a target of the virtual size, with point sampling, so each virtual pixel covers k x k native pixels.
// The quad is given in clip space, with the texture coordinates (0, 0) at the top-left corner.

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
