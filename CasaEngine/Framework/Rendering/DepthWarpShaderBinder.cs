using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Writes the constants of the render-only depth warp (ADR-0322, <c>DepthWarp.fxh</c>) on a shader that declares them; a shader
/// that does not ignores them. Every draw site calls it itself, from the <see cref="RenderFrame"/> it draws with: nothing here
/// depends on <c>ShaderBindCache.BindGlobals</c>, which the depth and shadow passes never call. The three constants are written on
/// every call, so a draw of a view without warp neutralises what a previous view left in the same effect.
/// </summary>
public static class DepthWarpShaderBinder
{
    /// <summary>
    /// The unit direction the camera of <paramref name="view"/> looks along, in world space: the third axis of the camera
    /// basis (the view matrix looks down -Z), negated.
    /// </summary>
    public static Vector3 GetCameraForward(in Matrix view)
    {
        return new Vector3(-view.M13, -view.M23, -view.M33);
    }

    /// <summary>The Y row of a view-projection matrix: the clip-space image of a one-unit altitude shift.</summary>
    public static Vector4 GetViewProjectionRowY(in Matrix viewProjection)
    {
        return new Vector4(viewProjection.M21, viewProjection.M22, viewProjection.M23, viewProjection.M24);
    }

    /// <summary>
    /// Binds the warp of the view drawn with <paramref name="context"/> (colour passes): the camera and the environment of the
    /// view, and the Y row of the view-projection of the frame.
    /// </summary>
    public static void Bind(ShaderWrapper shader, in RenderContext context)
    {
        Bind(shader, in context.Frame, in context.Environment, context.Frame.ViewProjection);
    }

    /// <summary>
    /// Binds the warp of the view of <paramref name="frame"/> (its camera, with the settings of <paramref name="environment"/>)
    /// for a pass whose view-projection is <paramref name="passViewProjection"/>: the one of the camera for the colour and the
    /// depth passes, the one of the light for the shadow pass.
    /// </summary>
    public static void Bind(
        ShaderWrapper shader,
        in RenderFrame frame,
        in ResolvedEnvironmentSettings environment,
        in Matrix passViewProjection)
    {
        ArgumentNullException.ThrowIfNull(shader);

        var view = DepthWarpView.Create(in environment, frame.CameraPosition, GetCameraForward(frame.View));
        shader.SetParameter(ShaderParameterNames.WarpEyeStrength, new Vector4(view.Eye, view.Strength));
        shader.SetParameter(ShaderParameterNames.WarpForwardPivot, new Vector4(view.Forward, view.PivotHeight));
        shader.SetParameter(ShaderParameterNames.WarpViewProjRowY, GetViewProjectionRowY(in passViewProjection));
    }
}
