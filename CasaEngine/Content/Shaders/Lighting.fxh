//-----------------------------------------------------------------------------
// Lighting.fxh
//
// Shared lighting functions and common VS helpers.
// Originally split across Common.fxh + Lighting.fxh; merged for simplicity.
//-----------------------------------------------------------------------------


void AddSpecular(inout float4 color, float3 specular)
{
    color.rgb += specular * color.a;
}


// Material colours are display colours: they are decoded to linear light where they are used (the identity in the legacy
// pipeline). The lights, the ambient and the shadow tint arrive already decoded from the CPU, before their intensity.
float3 MaterialDiffuseColor()
{
    return DecodeColor(DiffuseColor.rgb);
}


float3 MaterialEmissiveColor()
{
    return DecodeColor(EmissiveColor);
}


float3 MaterialSpecularColor()
{
    return DecodeColor(SpecularColor);
}


// The decoded material diffuse and specular colours, computed once per pixel (or vertex) by the ComputeLights functions and
// read by every light accumulation: the decoding is not repeated in each of the light slots.
static float3 DecodedMaterialDiffuse;
static float3 DecodedMaterialSpecular;


struct CommonVSOutput
{
    float4 Pos_ps;
    float4 Diffuse;
    float3 Specular;
};


CommonVSOutput ComputeCommonVSOutput(float4 position)
{
    CommonVSOutput vout;
    
    // The depth warp (DepthWarp.fxh) shifts the clip position; this vertex shader does not shade the world position.
    float warpDeltaY = ComputeDepthWarpDeltaY(mul(position, World).xyz);
    vout.Pos_ps = ApplyDepthWarpToClip(mul(position, WorldViewProj), warpDeltaY);
    vout.Diffuse = float4(MaterialDiffuseColor(), DiffuseColor.a);
    vout.Specular = 0;
    
    return vout;
}


#define SetCommonVSOutputParams \
    vout.PositionPS = cout.Pos_ps; \
    vout.OcclusionClip = cout.Pos_ps; \
    vout.Diffuse = cout.Diffuse; \
    vout.Specular = float4(cout.Specular, 1);


struct ColorPair
{
    float3 Diffuse;
    float3 Specular;
    // Visibility of the shadow-casting directional light at the pixel (1 = lit, 0 = fully shadowed); 1 when the pixel has no
    // shadow. Computed once per pixel; ComputeLights only applies it to the light when ShadowApplyMode is 0.
    float ShadowFactor;
};


static const int MaxDirectionalLights = 8;
static const int MaxPointLights = 8;
static const int MaxSpotLights = 8;


float3 ComputeAmbientTerm(float3 globalAmbientColor, float3 materialAmbientColor)
{
    return globalAmbientColor * DecodeColor(materialAmbientColor);
}


#ifdef HAS_ENVIRONMENT_BINDINGS
// The environment cube is a display colour unless it was built from a .hdr panorama (EnvironmentCubeIsLinear = 1).
float3 DecodeEnvironmentCube(float3 c)
{
    if (EnvironmentCubeIsLinear < 0.5f)
    {
        c = DecodeColor(c);
    }

    return c;
}


float3 ComputeEnvironmentDiffuseTerm(float3 globalEnvironmentAmbientColor, float3 materialAmbientColor)
{
    return globalEnvironmentAmbientColor * DecodeColor(materialAmbientColor);
}


float3 SampleEnvironmentReflection(float3 reflectionVector)
{
    float3 globalReflection = 0;
    if (HasEnvironmentCubeTexture > 0.5f)
    {
        globalReflection = DecodeEnvironmentCube(SAMPLE_CUBEMAP(EnvironmentCubeTexture, reflectionVector).rgb);
    }

    float3 localReflection = 0;
    float localWeightTotal = 0;

    if (HasLocalReflectionProbeTexture > 0.5f)
    {
        localReflection += DecodeColor(SAMPLE_CUBEMAP(LocalReflectionProbeCubeTexture, reflectionVector).rgb) * LocalReflectionProbeWeight;
        localWeightTotal += LocalReflectionProbeWeight;
    }

    if (HasSecondaryLocalReflectionProbeTexture > 0.5f)
    {
        localReflection += DecodeColor(SAMPLE_CUBEMAP(SecondaryLocalReflectionProbeCubeTexture, reflectionVector).rgb) * SecondaryLocalReflectionProbeWeight;
        localWeightTotal += SecondaryLocalReflectionProbeWeight;
    }

    if (localWeightTotal > 0.0f)
    {
        localReflection /= max(localWeightTotal, 0.0001f);
        globalReflection = lerp(globalReflection, localReflection, saturate(LocalReflectionProbeInfluence));
    }

    return globalReflection * EnvironmentSpecularIntensity;
}


float3 SampleEnvironmentDiffuse(float3 worldNormal)
{
    if (HasEnvironmentCubeTexture <= 0.5f)
    {
        return 0;
    }

    return DecodeEnvironmentCube(SAMPLE_CUBEMAP(EnvironmentCubeTexture, normalize(worldNormal)).rgb);
}
#else
float3 ComputeEnvironmentDiffuseTerm(float3 globalEnvironmentAmbientColor, float3 materialAmbientColor)
{
    return globalEnvironmentAmbientColor * DecodeColor(materialAmbientColor);
}


float3 SampleEnvironmentReflection(float3 reflectionVector)
{
    return 0;
}


float3 SampleEnvironmentDiffuse(float3 worldNormal)
{
    return 0;
}
#endif


#ifdef HAS_FORWARD_SHADOW_BINDINGS
// Soft-edge filter used when ShadowFilterRadius > 0: the taps are scaled by the radius in texels. ShadowFilterTaps selects the
// disc: 64 or 32 (within half a unit) a Vogel disc of that many taps, any other value, 0 included, the fixed Poisson disc of
// 12 points (unit disc) below, which is the filter of earlier versions.
static const int ShadowPoissonTapCount = 12;
static const float2 ShadowPoissonDisc[12] =
{
    float2(-0.326212f, -0.405805f),
    float2(-0.840144f, -0.073580f),
    float2(-0.695914f,  0.457137f),
    float2(-0.203345f,  0.620716f),
    float2( 0.962340f, -0.194983f),
    float2( 0.473434f, -0.480026f),
    float2( 0.519456f,  0.767022f),
    float2( 0.185461f, -0.893124f),
    float2( 0.507431f,  0.064425f),
    float2( 0.896420f,  0.412458f),
    float2(-0.321940f, -0.932615f),
    float2(-0.791559f, -0.597705f)
};


// Vogel disc: tap i of tapCount is at radius sqrt((i + 0.5) / tapCount) and at angle i * golden angle (2.39996323 rad) on the
// unit disc, scaled by radiusUv. It is not rotated per pixel. tapCount is a literal at every call, so the loop unrolls.
float SampleShadowVogelDisc(float2 shadowUv, float shadowDepth, float2 radiusUv, int tapCount)
{
    float visibility = 0.0f;

    [unroll]
    for (int tap = 0; tap < tapCount; tap++)
    {
        float vogelRadius = sqrt((tap + 0.5f) / tapCount);
        float vogelAngle = tap * 2.39996323f;
        float2 vogelOffset = float2(cos(vogelAngle), sin(vogelAngle)) * vogelRadius;
        visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + vogelOffset * radiusUv, 0.0f).r);
    }

    return visibility * (1.0f / tapCount);
}


float SampleDirectionalShadowPcf(float2 shadowUv, float shadowDepth)
{
    float visibility = 0.0f;

    if (ShadowFilterRadius > 0.0f)
    {
        float2 radiusUv = ShadowMapTexelSize * ShadowFilterRadius;

        if (abs(ShadowFilterTaps - 64.0f) < 0.5f)
        {
            visibility = SampleShadowVogelDisc(shadowUv, shadowDepth, radiusUv, 64);
        }
        else if (abs(ShadowFilterTaps - 32.0f) < 0.5f)
        {
            visibility = SampleShadowVogelDisc(shadowUv, shadowDepth, radiusUv, 32);
        }
        else
        {
            [unroll]
            for (int tap = 0; tap < ShadowPoissonTapCount; tap++)
            {
                visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + ShadowPoissonDisc[tap] * radiusUv, 0.0f).r);
            }

            visibility *= 1.0f / ShadowPoissonTapCount;
        }
    }
    else
    {
        visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + ShadowMapTexelSize * float2(-0.5f, -0.5f), 0.0f).r);
        visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + ShadowMapTexelSize * float2(0.5f, -0.5f), 0.0f).r);
        visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + ShadowMapTexelSize * float2(-0.5f, 0.5f), 0.0f).r);
        visibility += step(shadowDepth, SAMPLE_TEXTURE_LEVEL(ShadowMapTexture, shadowUv + ShadowMapTexelSize * float2(0.5f, 0.5f), 0.0f).r);

        visibility *= 0.25f;
    }

    return visibility;
}


// worldNormal is the normal the lookup position is offset along (ShadowNormalBias): the callers pass the interpolated vertex
// normal, never a normal-mapped one, so that a normal map does not move the edge of the shadow.
float ComputeDirectionalShadowFactor(float3 worldPosition, float3 worldNormal)
{
    if (ActiveShadowLightCount <= 0.0f || ReceiveShadows <= 0.5f)
    {
        return 1.0f;
    }

    float3 biasedWorldPosition = worldPosition + worldNormal * ShadowNormalBias;
    float4 shadowClip = mul(float4(biasedWorldPosition, 1.0f), ShadowLightViewProjection);
    if (shadowClip.w <= 0.0f)
    {
        return 1.0f;
    }

    float3 shadowNdc = shadowClip.xyz / shadowClip.w;
    float2 shadowUv = float2(shadowNdc.x * 0.5f + 0.5f, -shadowNdc.y * 0.5f + 0.5f);
    if (shadowUv.x <= 0.0f || shadowUv.x >= 1.0f || shadowUv.y <= 0.0f || shadowUv.y >= 1.0f)
    {
        return 1.0f;
    }

    float shadowDepth = shadowNdc.z;

#if OPENGL
    shadowDepth = shadowDepth * 0.5f + 0.5f;
#endif

    // Perspective shadow map (ShadowLinearDepthScale > 0): compare the linear depth the casters wrote, measured from the near
    // plane, instead of the post-projection depth. 0 (default, orthographic map) skips this branch.
    if (ShadowLinearDepthScale > 0.0f)
    {
        shadowDepth = (shadowClip.w - ShadowLinearDepthNear) * ShadowLinearDepthScale;
    }

    shadowDepth -= ShadowDepthBias;
    if (shadowDepth <= 0.0f || shadowDepth >= 1.0f)
    {
        return 1.0f;
    }

    float visibility = SampleDirectionalShadowPcf(shadowUv, shadowDepth);

    // Fade to "lit" over the outer ShadowFadeWidth of the half-extent of the map, measured from the centre of the map in its
    // own plane as a square (the shape of the map): 0 at the start of the band, 1 at the edge. 0 (default) means no fade.
    if (ShadowFadeWidth > 0.0f)
    {
        float edgeDistance = max(abs(shadowNdc.x), abs(shadowNdc.y));
        visibility = lerp(visibility, 1.0f, saturate((edgeDistance - (1.0f - ShadowFadeWidth)) / ShadowFadeWidth));
    }

    return visibility;
}
#else
float ComputeDirectionalShadowFactor(float3 worldPosition, float3 worldNormal)
{
    return 1.0f;
}
#endif


// Shadow colour tint (ShadowApplyMode = 1, ShadowSettings.Mode = MultiplyLitColor). The pixel colour excluding the emissive
// part is multiplied by lerp(1, ShadowTintColor, 1 - shadowFactor). The emissive colour is never tinted. With
// ShadowApplyMode = 0 (default) the colour is returned unchanged.
#ifdef HAS_FORWARD_SHADOW_BINDINGS
float3 ComputeShadowTint(float shadowFactor)
{
    return lerp(float3(1.0f, 1.0f, 1.0f), ShadowTintColor, 1.0f - shadowFactor);
}


float3 ApplyShadowTint(float3 litColor, float3 emissiveColor, float shadowFactor)
{
    if (ShadowApplyMode > 0.5f)
    {
        litColor += (ComputeShadowTint(shadowFactor) - 1.0f) * (litColor - emissiveColor);
    }

    return litColor;
}
#else
float3 ApplyShadowTint(float3 litColor, float3 emissiveColor, float shadowFactor)
{
    return litColor;
}
#endif


float3 ComposeLitSurfaceColor(float3 albedo, float3 directDiffuse, float3 ambientTerm, float3 emissiveColor)
{
    return albedo * (directDiffuse + ambientTerm) + emissiveColor;
}


float3 GetDirectionalLightDirection(int index)
{
    if (index == 0) return DirLight0Direction;
    if (index == 1) return DirLight1Direction;
    if (index == 2) return DirLight2Direction;
    if (index == 3) return DirLight3Direction;
    if (index == 4) return DirLight4Direction;
    if (index == 5) return DirLight5Direction;
    if (index == 6) return DirLight6Direction;
    if (index == 7) return DirLight7Direction;
    return 0;
}


float3 GetDirectionalLightDiffuseColor(int index)
{
    if (index == 0) return DirLight0DiffuseColor;
    if (index == 1) return DirLight1DiffuseColor;
    if (index == 2) return DirLight2DiffuseColor;
    if (index == 3) return DirLight3DiffuseColor;
    if (index == 4) return DirLight4DiffuseColor;
    if (index == 5) return DirLight5DiffuseColor;
    if (index == 6) return DirLight6DiffuseColor;
    if (index == 7) return DirLight7DiffuseColor;
    return 0;
}


float3 GetDirectionalLightSpecularColor(int index)
{
    if (index == 0) return DirLight0SpecularColor;
    if (index == 1) return DirLight1SpecularColor;
    if (index == 2) return DirLight2SpecularColor;
    if (index == 3) return DirLight3SpecularColor;
    if (index == 4) return DirLight4SpecularColor;
    if (index == 5) return DirLight5SpecularColor;
    if (index == 6) return DirLight6SpecularColor;
    if (index == 7) return DirLight7SpecularColor;
    return 0;
}


void AccumulateLight(
    inout ColorPair result,
    float3 eyeVector,
    float3 worldNormal,
    float3 surfaceToLight,
    float attenuation,
    float3 lightDiffuse,
    float3 lightSpecular)
{
    float3 halfVector = normalize(eyeVector + surfaceToLight);
    float dotL = dot(surfaceToLight, worldNormal);
    float zeroL = step(0, dotL);
    float diffuse = zeroL * dotL * attenuation;
    float specular = pow(max(dot(halfVector, worldNormal), 0) * zeroL, SpecularPower) * attenuation;

    result.Diffuse += diffuse * lightDiffuse * DecodedMaterialDiffuse;
    result.Specular += specular * lightSpecular * DecodedMaterialSpecular;
}


void AccumulatePointLightSlot(
    inout ColorPair result,
    float3 eyeVector,
    float3 worldPosition,
    float3 worldNormal,
    float4 lightPositionAndRange,
    float4 lightDiffuse,
    float4 lightSpecular)
{
    float3 toLight = lightPositionAndRange.xyz - worldPosition;
    float distanceToLight = length(toLight);
    float range = lightPositionAndRange.w;
    if (distanceToLight <= 0.0001f || range <= 0.0f)
    {
        return;
    }

    float attenuation = saturate(1.0f - distanceToLight / range);
    attenuation *= attenuation;
    if (attenuation <= 0.0f)
    {
        return;
    }

    AccumulateLight(result, eyeVector, worldNormal, toLight / distanceToLight, attenuation, lightDiffuse.xyz, lightSpecular.xyz);
}


void AccumulatePointLightSlots(inout ColorPair result, float3 eyeVector, float3 worldPosition, float3 worldNormal)
{
    int count = (int)ActivePointLightCount;
    if (count > 0) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight0PositionAndRange, PointLight0DiffuseColor, PointLight0SpecularColor);
    if (count > 1) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight1PositionAndRange, PointLight1DiffuseColor, PointLight1SpecularColor);
    if (count > 2) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight2PositionAndRange, PointLight2DiffuseColor, PointLight2SpecularColor);
    if (count > 3) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight3PositionAndRange, PointLight3DiffuseColor, PointLight3SpecularColor);
    if (count > 4) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight4PositionAndRange, PointLight4DiffuseColor, PointLight4SpecularColor);
    if (count > 5) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight5PositionAndRange, PointLight5DiffuseColor, PointLight5SpecularColor);
    if (count > 6) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight6PositionAndRange, PointLight6DiffuseColor, PointLight6SpecularColor);
    if (count > 7) AccumulatePointLightSlot(result, eyeVector, worldPosition, worldNormal, PointLight7PositionAndRange, PointLight7DiffuseColor, PointLight7SpecularColor);
}


void AccumulateSpotLightSlot(
    inout ColorPair result,
    float3 eyeVector,
    float3 worldPosition,
    float3 worldNormal,
    float4 lightPositionAndRange,
    float4 directionAndInnerConeCos,
    float4 lightDiffuse,
    float4 specularAndOuterConeCos)
{
    float3 toLight = lightPositionAndRange.xyz - worldPosition;
    float distanceToLight = length(toLight);
    float range = lightPositionAndRange.w;
    if (distanceToLight <= 0.0001f || range <= 0.0f)
    {
        return;
    }

    float attenuation = saturate(1.0f - distanceToLight / range);
    attenuation *= attenuation;
    if (attenuation <= 0.0f)
    {
        return;
    }

    float3 surfaceToLight = toLight / distanceToLight;
    float spotCos = dot(directionAndInnerConeCos.xyz, -surfaceToLight);
    float coneAttenuation = saturate((spotCos - specularAndOuterConeCos.w) / max(directionAndInnerConeCos.w - specularAndOuterConeCos.w, 0.0001f));
    attenuation *= coneAttenuation;
    if (attenuation <= 0.0f)
    {
        return;
    }

    AccumulateLight(result, eyeVector, worldNormal, surfaceToLight, attenuation, lightDiffuse.xyz, specularAndOuterConeCos.xyz);
}


void AccumulateSpotLightSlots(inout ColorPair result, float3 eyeVector, float3 worldPosition, float3 worldNormal)
{
    int count = (int)ActiveSpotLightCount;
    if (count > 0) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight0PositionAndRange, SpotLight0DirectionAndInnerConeCos, SpotLight0DiffuseColor, SpotLight0SpecularColorAndOuterConeCos);
    if (count > 1) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight1PositionAndRange, SpotLight1DirectionAndInnerConeCos, SpotLight1DiffuseColor, SpotLight1SpecularColorAndOuterConeCos);
    if (count > 2) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight2PositionAndRange, SpotLight2DirectionAndInnerConeCos, SpotLight2DiffuseColor, SpotLight2SpecularColorAndOuterConeCos);
    if (count > 3) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight3PositionAndRange, SpotLight3DirectionAndInnerConeCos, SpotLight3DiffuseColor, SpotLight3SpecularColorAndOuterConeCos);
    if (count > 4) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight4PositionAndRange, SpotLight4DirectionAndInnerConeCos, SpotLight4DiffuseColor, SpotLight4SpecularColorAndOuterConeCos);
    if (count > 5) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight5PositionAndRange, SpotLight5DirectionAndInnerConeCos, SpotLight5DiffuseColor, SpotLight5SpecularColorAndOuterConeCos);
    if (count > 6) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight6PositionAndRange, SpotLight6DirectionAndInnerConeCos, SpotLight6DiffuseColor, SpotLight6SpecularColorAndOuterConeCos);
    if (count > 7) AccumulateSpotLightSlot(result, eyeVector, worldPosition, worldNormal, SpotLight7PositionAndRange, SpotLight7DirectionAndInnerConeCos, SpotLight7DiffuseColor, SpotLight7SpecularColorAndOuterConeCos);
}


ColorPair ComputeLightsNoShadows(float3 eyeVector, float3 worldPosition, float3 worldNormal, uniform int numDirectionalLights)
{
    ColorPair result;
    DecodedMaterialDiffuse = MaterialDiffuseColor();
    DecodedMaterialSpecular = MaterialSpecularColor();
    result.Diffuse = MaterialEmissiveColor();
    result.Specular = 0;
    result.ShadowFactor = 1.0f;

    [unroll]
    for (int directionalIndex = 0; directionalIndex < MaxDirectionalLights; directionalIndex++)
    {
        if (directionalIndex >= numDirectionalLights)
        {
            break;
        }

        float3 lightDirection = GetDirectionalLightDirection(directionalIndex);
        float3 lightDiffuse = GetDirectionalLightDiffuseColor(directionalIndex);
        float3 lightSpecular = GetDirectionalLightSpecularColor(directionalIndex);
        AccumulateLight(result, eyeVector, worldNormal, -lightDirection, 1.0f, lightDiffuse, lightSpecular);
    }

    AccumulatePointLightSlots(result, eyeVector, worldPosition, worldNormal);
    AccumulateSpotLightSlots(result, eyeVector, worldPosition, worldNormal);

    return result;
}


// worldNormal lights the pixel (it may be normal-mapped); shadowNormal, the interpolated vertex normal, offsets the shadow lookup.
ColorPair ComputeLights(float3 eyeVector, float3 worldPosition, float3 worldNormal, float3 shadowNormal, uniform int numDirectionalLights)
{
    ColorPair result;
    DecodedMaterialDiffuse = MaterialDiffuseColor();
    DecodedMaterialSpecular = MaterialSpecularColor();
    result.Diffuse = MaterialEmissiveColor();
    result.Specular = 0;

    // The shadow factor is computed once, outside the light loop. In the default mode it scales the shadowed light; in
    // MultiplyLitColor mode the light is left alone and the pixel shader tints the final colour with ShadowFactor.
#ifdef HAS_FORWARD_SHADOW_BINDINGS
    float shadowFactor = ComputeDirectionalShadowFactor(worldPosition, shadowNormal);
    float lightOcclusionFactor = ShadowApplyMode > 0.5f ? 1.0f : shadowFactor;
#else
    float shadowFactor = 1.0f;
    float lightOcclusionFactor = 1.0f;
#endif
    // A shadow-casting light that this variant does not shade (one-light techniques) casts no tint either.
    result.ShadowFactor = (int)ShadowedDirectionalLightIndex < numDirectionalLights ? shadowFactor : 1.0f;

    [unroll]
    for (int i = 0; i < MaxDirectionalLights; i++)
    {
        if (i >= numDirectionalLights)
        {
            break;
        }

        float3 lightDirection = GetDirectionalLightDirection(i);
        float3 lightDiffuse = GetDirectionalLightDiffuseColor(i);
        float3 lightSpecular = GetDirectionalLightSpecularColor(i);
        float directionalShadowFactor = i == (int)ShadowedDirectionalLightIndex ? lightOcclusionFactor : 1.0f;
        AccumulateLight(result, eyeVector, worldNormal, -lightDirection, directionalShadowFactor, lightDiffuse, lightSpecular);
    }

    AccumulatePointLightSlots(result, eyeVector, worldPosition, worldNormal);
    AccumulateSpotLightSlots(result, eyeVector, worldPosition, worldNormal);

    return result;
}


CommonVSOutput ComputeCommonVSOutputWithLighting(float4 position, float3 normal, uniform int numLights)
{
    CommonVSOutput vout;
    
    float4 pos_ws = mul(position, World);
    // The lighting is computed on the warped world position (DepthWarp.fxh).
    float warpDeltaY = ComputeDepthWarpDeltaY(pos_ws.xyz);
    pos_ws.y += warpDeltaY;
    float3 eyeVector = normalize(EyePosition - pos_ws.xyz);
    float3 worldNormal = normalize(mul(normal, WorldInverseTranspose));

    ColorPair lightResult = ComputeLightsNoShadows(eyeVector, pos_ws.xyz, worldNormal, numLights);
    
    vout.Pos_ps = ApplyDepthWarpToClip(mul(position, WorldViewProj), warpDeltaY);
    vout.Diffuse = float4(lightResult.Diffuse, DiffuseColor.a);
    vout.Specular = lightResult.Specular;
    
    return vout;
}


struct CommonVSOutputPixelLighting
{
    float4 Pos_ps;
    float3 Pos_ws;
    float3 Normal_ws;
};


CommonVSOutputPixelLighting ComputeCommonVSOutputPixelLighting(float4 position, float3 normal)
{
    CommonVSOutputPixelLighting vout;
    
    // The depth warp (DepthWarp.fxh): the clip position and the world position that is shaded both move by the same altitude shift.
    float3 positionWS = mul(position, World).xyz;
    float warpDeltaY = ComputeDepthWarpDeltaY(positionWS);
    vout.Pos_ps = ApplyDepthWarpToClip(mul(position, WorldViewProj), warpDeltaY);
    vout.Pos_ws = positionWS + float3(0.0f, warpDeltaY, 0.0f);
    vout.Normal_ws = normalize(mul(normal, WorldInverseTranspose));
    
    return vout;
}


#define SetCommonVSOutputParamsPixelLighting \
    vout.PositionPS = cout.Pos_ps; \
    vout.OcclusionClip = cout.Pos_ps; \
    vout.PositionWS = float4(cout.Pos_ws, 1); \
    vout.NormalWS = cout.Normal_ws;