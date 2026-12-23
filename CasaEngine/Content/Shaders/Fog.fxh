//-----------------------------------------------------------------------------
// Fog.fxh
//
// Per-pixel distance fog of the world environment (ADR-0321), shared by the effects that shade a surface.
//
// The including effect declares these constants in its cbuffer, BEFORE including this file, and declares EyePosition:
//   float  FogMode;                  0 = off, 1 = linear, 2 = exponential, 3 = exponential squared
//   float3 FogColor;                 the fog colour in the space of the output (decoded to linear light by the CPU when the view
//                                    draws through the HDR target, like the ambient colour)
//   float4 FogDistanceParameters;    x = start, y = end (linear), z = density (exponential modes), w = maximum opacity in [0, 1]
//   float4 FogHeightParameters;      x = 1 when the height attenuation is on, y = height, z = falloff rate
//   float  FogDisabled;              1 = the material of this draw ignores the fog (MaterialBase.DisableFog), 0 = it receives it
// EnvironmentShaderBinder writes the first four when the shader changes (ShaderBindCache.BindGlobals). The material writes FogDisabled
// at every draw, 0 included, so a material without fog never leaves its value to the next draw.
//
// The distance is the spherical distance from the eye to the surface, so the fog does not move when the camera turns. The height
// attenuation scales that distance by the mean of exp(-falloff * max(y - height, 0)) along the eye-to-surface segment: the density
// is 1 at and below `height` and decreases exponentially above it. The mean is the closed form of the integral over the part of
// the segment above `height`, plus the part below it, where the density is 1.
//
// With FogMode = 0 or FogDisabled = 1 ApplyFog returns its input untouched, bit for bit (an early return on a constant, the same shape as the other
// constant-driven branches of the effects), so a world without fog renders the image of the effect without this file.
//-----------------------------------------------------------------------------

#ifndef FOG_FXH
#define FOG_FXH

// The mean density factor along the segment between the eye and the surface, in (0, 1]. eyeHeight and pointHeight are world y.
float ComputeFogHeightScale(float eyeHeight, float pointHeight)
{
    float falloff = FogHeightParameters.z;
    float relativeEye = eyeHeight - FogHeightParameters.y;
    float relativePoint = pointHeight - FogHeightParameters.y;
    float low = min(relativeEye, relativePoint);
    float high = max(relativeEye, relativePoint);
    float span = high - low;

    // The portion of the segment at or below the height (density 1), then the integral over the portion above it.
    float belowFraction = saturate(-low / max(span, 0.0001f));
    float lowAbove = max(low, 0.0f);
    float highAbove = max(high, 0.0f);
    float integral = belowFraction + (exp(-falloff * lowAbove) - exp(-falloff * highAbove)) / max(falloff * span, 0.0001f);

    // A flat segment or a vanishing falloff: the closed form divides by ~0, the value at the middle of the segment is exact enough.
    float middle = exp(-falloff * max(0.5f * (relativeEye + relativePoint), 0.0f));

    return falloff * span > 0.001f ? integral : middle;
}

// The fog amount in [0, FogDistanceParameters.w] for a surface point.
float ComputeFogFactor(float3 positionWS)
{
    float distanceToEye = length(positionWS - EyePosition);
    if (FogHeightParameters.x > 0.5f)
    {
        distanceToEye *= ComputeFogHeightScale(EyePosition.y, positionWS.y);
    }

    float fogStart = FogDistanceParameters.x;
    float fogEnd = FogDistanceParameters.y;
    float scaledDistance = FogDistanceParameters.z * distanceToEye;

    float linearFactor = (distanceToEye - fogStart) / max(fogEnd - fogStart, 0.0001f);
    float exponentialFactor = 1.0f - exp(-scaledDistance);
    float exponentialSquaredFactor = 1.0f - exp(-scaledDistance * scaledDistance);

    float fog = FogMode < 1.5f ? linearFactor : (FogMode < 2.5f ? exponentialFactor : exponentialSquaredFactor);
    return saturate(fog) * FogDistanceParameters.w;
}

// Blends a surface colour toward the fog colour. fogColorScale is 1, except for a premultiplied colour whose diffuse terms were
// already scaled by an opacity: the fog colour is then scaled by the same opacity (LitPbr_Transparent, ShadePbr).
float3 ApplyFog(float3 color, float3 positionWS, float fogColorScale)
{
    if (FogMode < 0.5f || FogDisabled > 0.5f)
    {
        return color;
    }

    return lerp(color, FogColor * fogColorScale, ComputeFogFactor(positionWS));
}

#endif
