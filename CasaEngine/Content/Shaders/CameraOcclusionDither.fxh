//-----------------------------------------------------------------------------
// CameraOcclusionDither.fxh
//
// The dithered fade of a camera occluder (ADR-0394, P11): a mesh that gives way to the camera keeps a visibility v in [0, 1],
// and its pixel is kept only where v is above an ordered 4 x 4 Bayer threshold read at the position of the pixel on the screen.
// The colour and the depth passes reject the same pixels; the shadow pass never reads this.
//
// The including effect declares this constant BEFORE including this file:
//   float4 CameraOcclusionDither;   x = occlusion 1 - v (0, the default, draws every pixel), yz = size of the viewport in pixels
// Every draw site writes it itself (CameraOcclusionShaderBinder): 0 when the mesh is drawn whole, so a fading mesh never leaks
// into the next draw.
//
// The position of the pixel comes from the clip position the vertex shader passes as a plain varying, divided by w and scaled by
// the size of the viewport (the ScreenTexelSprite.fx precedent, ADR-0301): no system value is read (VPOS under OpenGL has its
// own vertical convention), and the varying is taken before the back end adjusts the position it rasterizes.
//
// With x at 0 the test is one branch on a constant: the pixel is the one of before.
//-----------------------------------------------------------------------------

#ifndef CAMERA_OCCLUSION_DITHER_FXH
#define CAMERA_OCCLUSION_DITHER_FXH

// The 2 x 2 Bayer rank of a cell whose coordinates are 0 or 1: (0, 0) 0, (1, 0) 2, (0, 1) 3, (1, 1) 1.
float CameraOcclusionBayer2(float2 cell)
{
    return fmod(2.0f * cell.x + 3.0f * cell.y, 4.0f);
}

// Rejects the pixel when the visibility of the draw is under the Bayer threshold of its position on the screen.
void ClipCameraOcclusion(float4 clipPosition)
{
    [branch]
    if (CameraOcclusionDither.x > 0.0f)
    {
        float2 ndc = clipPosition.xy / clipPosition.w;
        float2 pixel = floor(float2(ndc.x + 1.0f, 1.0f - ndc.y) * 0.5f * CameraOcclusionDither.yz);
        // The 4 x 4 rank, from 0 to 15: four times the rank of the pixel in its 2 x 2 cell plus the rank of the cell.
        float rank = 4.0f * CameraOcclusionBayer2(fmod(pixel, 2.0f)) + CameraOcclusionBayer2(fmod(floor(pixel * 0.5f), 2.0f));
        clip((1.0f - CameraOcclusionDither.x) - (rank + 0.5f) / 16.0f);
    }
}

#endif
