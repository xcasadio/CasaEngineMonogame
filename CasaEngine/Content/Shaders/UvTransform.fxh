//-----------------------------------------------------------------------------
// UvTransform.fxh
//
// Texture coordinate transform of the static mesh materials (ADR-0324): uv' = uv * UvTransform.xy + UvTransform.zw, applied in
// the vertex shader to TEXCOORD0, so to every texture the material reads (the detail texture then reads uv' * DetailTiling).
// MaterialBase.GetUvTransform is the C# reference: scale, then the fixed offset plus the scroll of the material at the scaled
// time of the world, reduced in double precision.
//
// The including effect declares these constants BEFORE including this file:
//   float4 UvTransform = float4(1, 1, 0, 0);   xy = scale, zw = offset
//   float4 UvWrapRect;                          xy = min, zw = size of the wrap sub-rectangle (ADR-0325), size 0 = off
//   float4 UvWrapClamp;                         xy = lower, zw = upper bound of the wrapped coordinate (half texel inside)
// The HLSL initial value is not kept by every build (DesktopGL reads (0, 0, 0, 0)), so the constant is always written: the
// material Bind methods write the identity and every site that draws a RenderItem then writes the transform of the item
// (UvTransformShaderBinder). With the identity, the coordinates are returned bit for bit.
//
// ApplyUvWrap (ADR-0325) runs at the start of every pixel shader that reads the coordinates: a coordinate interpolated across
// the border of the sub-rectangle must wrap inside the triangle, which the vertex shader cannot do. With the rectangle off
// (UvWrapRect.z == 0, what the material Bind methods write) the coordinate is returned bit for bit.
//-----------------------------------------------------------------------------

#ifndef UV_TRANSFORM_FXH
#define UV_TRANSFORM_FXH

float2 ApplyUvTransform(float2 texCoord)
{
    return texCoord * UvTransform.xy + UvTransform.zw;
}

float2 ApplyUvWrap(float2 texCoord)
{
    // A size of 0 would divide by zero: the off branch divides by 1 and its result is not selected.
    float2 size = UvWrapRect.z > 0.0f ? UvWrapRect.zw : float2(1.0f, 1.0f);
    float2 wrapped = UvWrapRect.xy + frac((texCoord - UvWrapRect.xy) / size) * size;
    wrapped = clamp(wrapped, UvWrapClamp.xy, UvWrapClamp.zw);
    return UvWrapRect.z > 0.0f ? wrapped : texCoord;
}

#endif // UV_TRANSFORM_FXH
