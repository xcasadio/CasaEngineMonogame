#if OPENGL
#define DEBUG_PS_SHADERMODEL ps_3_0
#else
#define DEBUG_PS_SHADERMODEL ps_4_0
#endif

// The transparent background of a scene capture (ADR-0568). The same entities were drawn over black, then over white: what a
// surface lets through of its background is the difference of the two images, whatever the alpha its shader wrote. The output is
// the colour over black, premultiplied by nature, with the coverage as its alpha.
//
// It is a pixel-shader-only effect drawn through SpriteBatch.Begin(effect:), like Tonemap.fx: SpriteBatch binds the image over
// black as texture 0. Both images are read 1:1.
//
// The colour is not clamped: it can be above 1 in linear light, and below 0 under a subtractive surface.

Texture2D CaptureOnBlackTexture;
sampler2D CaptureOnBlackSampler = sampler_state
{
    Texture = <CaptureOnBlackTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

Texture2D CaptureOnWhiteTexture;
sampler2D CaptureOnWhiteSampler = sampler_state
{
    Texture = <CaptureOnWhiteTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct PS_INPUT
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 textureCoordinates : TEXCOORD0;
};

float4 PS_CaptureCoverage(PS_INPUT input) : COLOR0
{
    float3 onBlack = tex2D(CaptureOnBlackSampler, input.textureCoordinates).rgb;
    float3 onWhite = tex2D(CaptureOnWhiteSampler, input.textureCoordinates).rgb;

    // The three channels tell the same coverage, up to their rounding. These weights are exact in binary, unlike thirds: an opaque
    // surface covers by exactly 1, and nothing by exactly 0.
    float3 hidden = 1.0f - (onWhite - onBlack);
    return float4(onBlack, saturate(dot(hidden, float3(0.25f, 0.5f, 0.25f))));
}

technique CaptureCoverage
{
    pass P0
    {
        PixelShader = compile DEBUG_PS_SHADERMODEL PS_CaptureCoverage();
    }
}
