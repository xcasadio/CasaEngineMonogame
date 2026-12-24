//-----------------------------------------------------------------------------
// GroupTint.fxh
//
// The tint of a render group (ADR-0436): the modulation colour m of a surface goes towards a target C by an amount A, in display
// colours, with the law of the base tint of ADR-0296:
//
//   rgb = texel * lerp(m, C, A)
//
// With A at 1 the surface is texel * C, not a flat colour. The alpha, the lighting and the light added to the surface
// (specular, emission, reflection) are not touched, and the fog comes after.
//
// The including effect declares this constant BEFORE including this file:
//   float4 GroupTint;   rgb = target C, a display colour whose components may be above 1, w = amount A (0, the default, tints nothing)
// GroupTintShaderBinder writes it around a tinted draw and sets it back to 0 after it.
//-----------------------------------------------------------------------------

#ifndef GROUP_TINT_FXH
#define GROUP_TINT_FXH

// The modulation colour after the tint, both display colours. A select: with the amount at 0 the value is returned untouched,
// bit for bit.
float3 ApplyGroupTint(float3 modulation)
{
    return GroupTint.w > 0.0f ? lerp(modulation, GroupTint.rgb, GroupTint.w) : modulation;
}

#endif
