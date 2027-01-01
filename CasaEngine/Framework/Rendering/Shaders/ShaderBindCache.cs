using CasaEngine.Framework.Rendering.Environment;

namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Tracks the last shader that had its per-frame globals (view, projection, eye position, lights)
/// pushed onto the GPU. When the same shader is used for consecutive draw calls those globals
/// are not re-uploaded, reducing CPU–GPU bandwidth. When the lights alone change, from a model of one lighting layer to one of
/// another (ADR-0608), the lights alone are sent again.
/// Reset at the start of each frame via <see cref="ResetFrame"/>.
/// </summary>
public sealed class ShaderBindCache
{
    private ShaderWrapper _lastShader;
    private LightingContext _lastLighting;
    private ulong _lastLightingStamp;
    private readonly ForwardLightBinder _forwardLightBinder = new();

    /// <summary>
    /// Sets the per-frame global parameters on <paramref name="shader"/> if it differs
    /// from the last bound shader.
    /// Returns <c>true</c> when the shader changed and globals were re-uploaded.
    /// </summary>
    public bool BindGlobals(ShaderWrapper shader, in RenderContext context)
    {
        ulong stamp = context.Lighting?.SelectionStamp ?? 0;
        bool sameLights = ReferenceEquals(context.Lighting, _lastLighting) && stamp == _lastLightingStamp;
        if (ReferenceEquals(shader, _lastShader))
        {
            if (!sameLights)
            {
                BindLights(shader, in context, stamp);
            }

            return false;
        }

        _lastShader = shader;

        // Per-frame global parameters
        shader.SetParameter(ShaderParameterNames.EyePosition, context.Frame.CameraPosition);

        BindLights(shader, in context, stamp);
        EnvironmentShaderBinder.Bind(shader, in context.Environment, context.Stats, context.Ibl);

        if (context.Stats is not null)
        {
            context.Stats.EffectBinds++;
        }

        return true;
    }

    private void BindLights(ShaderWrapper shader, in RenderContext context, ulong stamp)
    {
        _lastLighting = context.Lighting;
        _lastLightingStamp = stamp;
        _forwardLightBinder.Bind(shader, context.Lighting, context.Shadows, context.Stats, context.Environment.LinearColorActive);

        if (context.Stats is not null)
        {
            context.Stats.LightBinds++;
        }
    }

    /// <summary>Forces the next call to <see cref="BindGlobals"/> to re-upload, even for the same shader.</summary>
    public void ResetFrame()
    {
        _lastShader = null;
        _lastLighting = null;
    }
}
