//-----------------------------------------------------------------------------
// DepthWarp.fxh
//
// Render-only depth-based height warp (ADR-0289): y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1), where d is the view depth of the
// vertex BEFORE the warp, measured from the eye of the camera of the view along its forward axis. DepthWarp.cs is the C#
// reference of this formula.
//
// The including effect declares these constants in its constant buffer, BEFORE including this file:
//   float4 WarpEyeStrength;     xyz = eye of the camera of the view, w = warp strength k (0 disables the warp)
//   float4 WarpForwardPivot;    xyz = unit forward axis of the camera of the view, w = pivot height y0
//   float4 WarpViewProjRowY;    the Y row (M21..M24) of the view-projection matrix of THE PASS being drawn
// Every draw site writes them itself from the current RenderFrame (DepthWarpShaderBinder): none of them depends on
// ShaderBindCache.BindGlobals, which the depth and shadow passes never call.
//
// The vertex shader keeps its WorldViewProj clip position and adds the clip-space image of the altitude shift:
//   clip' = clip + deltaY * WarpViewProjRowY      (the position is a row vector: the contribution of y is the Y row)
// and shades the warped world position (lighting, fog and shadow lookups are done on the geometry that is drawn). Normals are
// not corrected: that is a documented approximation.
//
// With the strength at 0 the scale is 1, deltaY is exactly 0 and the clip position is returned bit for bit.
//-----------------------------------------------------------------------------

#ifndef DEPTH_WARP_FXH
#define DEPTH_WARP_FXH

// The altitude shift y' - y of a world position.
float ComputeDepthWarpDeltaY(float3 positionWS)
{
    float depth = dot(positionWS - WarpEyeStrength.xyz, WarpForwardPivot.xyz);
    float scale = saturate(1.0f - WarpEyeStrength.w * depth);
    return (WarpForwardPivot.w - positionWS.y) * (1.0f - scale);
}

// The clip position of the same vertex once its world position is shifted up by deltaY.
float4 ApplyDepthWarpToClip(float4 clipPosition, float deltaY)
{
    return clipPosition + deltaY * WarpViewProjRowY;
}

#endif
