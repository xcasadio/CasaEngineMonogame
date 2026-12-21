//-----------------------------------------------------------------------------
// UvTransform.fxh
//
// Texture coordinate transform of the static mesh materials (ADR-0324): uv' = uv * UvTransform.xy + UvTransform.zw, applied in
// the vertex shader to TEXCOORD0, so to every texture the material reads (the detail texture then reads uv' * DetailTiling).
// MaterialBase.GetUvTransform is the C# reference: scale, then the fixed offset plus the scroll of the material at the scaled
// time of the world, reduced in double precision.
//
// The including effect declares this constant BEFORE including this file:
//   float4 UvTransform = float4(1, 1, 0, 0);   xy = scale, zw = offset
// The HLSL initial value is not kept by every build (DesktopGL reads (0, 0, 0, 0)), so the constant is always written: the
// material Bind methods write the identity and every site that draws a RenderItem then writes the transform of the item
// (UvTransformShaderBinder). With the identity, the coordinates are returned bit for bit.
//-----------------------------------------------------------------------------

#ifndef UV_TRANSFORM_FXH
#define UV_TRANSFORM_FXH

float2 ApplyUvTransform(float2 texCoord)
{
    return texCoord * UvTransform.xy + UvTransform.zw;
}

#endif // UV_TRANSFORM_FXH
