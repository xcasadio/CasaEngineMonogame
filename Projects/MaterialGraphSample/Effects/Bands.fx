// A hand-written effect of a project material type (Materials/Bands.matdef): coloured bands that climb the surface.
// The engine writes WorldViewProj and MaterialTime; the other parameters are the settings of the type.

#if OPENGL
#define SV_POSITION POSITION
#define VS_MODEL vs_3_0
#define PS_MODEL ps_3_0
#else
#define VS_MODEL vs_4_0
#define PS_MODEL ps_4_0
#endif

float4x4 WorldViewProj;
float MaterialTime;

float4 BandColor;
float BandCount;
float BandSpeed;

struct VS_INPUT
{
    float4 position : POSITION0;
    float3 normal : NORMAL0;
    float2 textureCoordinates : TEXCOORD0;
};

struct VS_OUTPUT
{
    float4 position : SV_POSITION;
    float height : TEXCOORD0;
};

VS_OUTPUT VS_Bands(VS_INPUT input)
{
    VS_OUTPUT output;
    output.position = mul(input.position, WorldViewProj);
    output.height = input.position.z + 0.25f * input.position.x;
    return output;
}

float4 PS_Bands(VS_OUTPUT input) : COLOR0
{
    float wave = 0.5f + 0.5f * sin((input.height * BandCount - MaterialTime * BandSpeed) * 6.2831853f);
    return float4(BandColor.rgb * (0.4f + 0.6f * wave), BandColor.a * (0.35f + 0.65f * wave));
}

technique Transparent
{
    pass P0
    {
        VertexShader = compile VS_MODEL VS_Bands();
        PixelShader = compile PS_MODEL PS_Bands();
    }
}
