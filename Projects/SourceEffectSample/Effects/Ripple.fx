// A short full-screen effect for the full-screen pass (ADR-0284), kept as text source in the project (ADR-0293).
// The editor compiles it into .cache/effects/Effects/Ripple.fx.cfx; the runtime loads that derived file.

#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

#include "Ripple.fxh"

Texture2D SceneTexture;
sampler2D SceneSampler = sampler_state { Texture = <SceneTexture>; MinFilter = Linear; MagFilter = Linear; AddressU = Clamp; AddressV = Clamp; };
float2 ViewSize;

// The effect's own parameter: the ripple amplitude, in pixels of the view.
float RippleStrength = 2.0f;

struct PS_INPUT
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 textureCoordinates : TEXCOORD0;
};

float4 PS_Ripple(PS_INPUT input) : COLOR0
{
    float2 uv = input.textureCoordinates + RippleOffset(input.textureCoordinates, ViewSize, RippleStrength, 0.25f);
    float4 scene = tex2D(SceneSampler, uv);
    return float4(scene.rgb, 1.0f);
}

technique Ripple
{
    pass P0
    {
        PixelShader = compile PS_MODEL PS_Ripple();
    }
}
