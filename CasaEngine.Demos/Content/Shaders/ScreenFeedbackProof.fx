#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

// Proof effect of the screen feedback pass (ADR-0284): a fixed similarity read with point sampling, and a 0.5 / 0.5 mix of
// the history and the transformed image. Every step of ScreenFeedbackDemo is predicted from the back buffer read before it
// with the same rule, so the arithmetic is kept small and exact:
//
//   p       = pixel centre of the output pixel, in pixels (uv * ViewSize)
//   s       = c + [A -B; B A] * (p - c) + T          (c is the centre of the view)
//   texel   = floor(s), read at its centre; the address mode is Clamp, so the texel is clamped to the view
//   source  = SceneTexture at texel on the first step (HistoryValid false), HistoryTexture at texel afterwards
//   output  = HistoryValid ? 0.5 * HistoryTexture at p + 0.5 * source : source
//
// The history is read at the centre of the output pixel (an exact texel). The effect is a pixel-shader-only effect drawn
// through SpriteBatch with the image of the view as texture 0; it writes an opaque colour.

static const float SimilarityA = 0.93f;
static const float SimilarityB = 0.11f;
static const float2 Translation = float2(6.0f, -4.0f);

Texture2D SceneTexture;
sampler2D SceneSampler = sampler_state
{
    Texture = <SceneTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

Texture2D HistoryTexture;
sampler2D HistorySampler = sampler_state
{
    Texture = <HistoryTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

float HistoryValid;
float2 ViewSize;

struct PS_INPUT
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 textureCoordinates : TEXCOORD0;
};

float4 PS_Proof(PS_INPUT input) : COLOR0
{
    float2 p = input.textureCoordinates * ViewSize;
    float2 centre = ViewSize * 0.5f;
    float2 d = p - centre;
    float2 s = centre + float2(SimilarityA * d.x - SimilarityB * d.y, SimilarityB * d.x + SimilarityA * d.y) + Translation;
    float2 uv = (floor(s) + 0.5f) / ViewSize;

    float4 fromScene = tex2D(SceneSampler, uv);
    float4 fromHistory = tex2D(HistorySampler, uv);
    float4 historyHere = tex2D(HistorySampler, input.textureCoordinates);

    // Every read stays in uniform flow control: the choice is made on the values.
    bool valid = HistoryValid > 0.5f;
    float4 source = valid ? fromHistory : fromScene;
    float4 mixed = valid ? 0.5f * historyHere + 0.5f * source : source;
    return float4(mixed.rgb, 1.0f);
}

technique Proof
{
    pass P0
    {
        PixelShader = compile PS_MODEL PS_Proof();
    }
}
