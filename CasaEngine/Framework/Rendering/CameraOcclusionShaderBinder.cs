using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Writes the dither of a camera occluder that fades (ADR-0394, <c>CameraOcclusionDither.fxh</c>) around one draw. A draw whose
/// occlusion is 0 writes nothing: the constant of an effect is 0 outside a fading draw, because <see cref="End"/> sets it back
/// right after, so a fading mesh never leaks into the next draw of the same effect, whoever makes it.
/// </summary>
internal static class CameraOcclusionShaderBinder
{
    private static readonly Vector4 Drawn = Vector4.Zero;

    /// <summary>
    /// True when a draw with this <paramref name="occlusion"/> can go through <paramref name="shader"/>: always for a mesh drawn
    /// whole, never for a mesh hidden (1 or more), and for a fading mesh only when the shader declares the dither. A fading mesh
    /// whose shader lacks it is shown hidden.
    /// </summary>
    public static bool CanDraw(ShaderWrapper shader, float occlusion)
    {
        if (occlusion <= 0f)
        {
            return true;
        }

        return occlusion < 1f && shader.HasParameter(ShaderParameterNames.CameraOcclusionDither);
    }

    /// <summary>
    /// Writes the dither of a fading draw, with the size of the viewport the device rasterizes into; returns true when it wrote
    /// it, and the caller then calls <see cref="End"/> after the draw. Call it before the passes are applied.
    /// </summary>
    public static bool Begin(ShaderWrapper shader, float occlusion, GraphicsDevice device)
    {
        if (occlusion <= 0f)
        {
            return false;
        }

        Viewport viewport = device.Viewport;
        shader.SetParameter(ShaderParameterNames.CameraOcclusionDither,
            new Vector4(MathHelper.Clamp(occlusion, 0f, 1f), viewport.Width, viewport.Height, 0f));
        return true;
    }

    /// <summary>Sets the dither back to 0 after a draw that <see cref="Begin"/> wrote.</summary>
    public static void End(ShaderWrapper shader)
    {
        shader.SetParameter(ShaderParameterNames.CameraOcclusionDither, Drawn);
    }
}
