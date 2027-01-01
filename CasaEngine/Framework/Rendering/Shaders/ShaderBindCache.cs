using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Tracks the last shader that had its per-frame globals (view, projection, eye position, lights)
/// pushed onto the GPU. When the same shader is used for consecutive draw calls those globals
/// are not re-uploaded, reducing CPU–GPU bandwidth. When the lights alone change, from a model of one lighting layer to one of
/// another (ADR-0608), the lights alone are sent again; when its ambient alone changes, three constants are.
/// Reset at the start of each frame via <see cref="ResetFrame"/>.
/// </summary>
public sealed class ShaderBindCache
{
    private ShaderWrapper _lastShader;
    private LightingContext _lastLighting;
    private ulong _lastLightingStamp;
    private AmbientState _ambientState;
    private Vector3 _ambientOverride;
    private readonly ForwardLightBinder _forwardLightBinder = new();

    /// <summary>Which ambient the three ambient constants of the last shader hold.</summary>
    private enum AmbientState
    {
        /// <summary>The one of the world.</summary>
        World,

        /// <summary>The one of a model, in <see cref="_ambientOverride"/>.</summary>
        Model,

        /// <summary>The one of a model, partly replaced by the one of the world when the lights were sent again.</summary>
        Mixed,
    }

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
                if (_ambientState == AmbientState.Model)
                {
                    _ambientState = AmbientState.Mixed;
                }
            }

            BindAmbient(shader, in context);
            return false;
        }

        _lastShader = shader;

        // Per-frame global parameters
        shader.SetParameter(ShaderParameterNames.EyePosition, context.Frame.CameraPosition);

        BindLights(shader, in context, stamp);
        EnvironmentShaderBinder.Bind(shader, in context.Environment, context.Stats, context.Ibl);
        _ambientState = AmbientState.World;
        BindAmbient(shader, in context);

        if (context.Stats is not null)
        {
            context.Stats.EffectBinds++;
        }

        return true;
    }

    // The ambient of the model in place of the one of the world, or the one of the world back after such a model.
    private void BindAmbient(ShaderWrapper shader, in RenderContext context)
    {
        if (context.AmbientOverride is { } color)
        {
            Vector3 ambient = color.ToVector3();
            if (context.Environment.LinearColorActive)
            {
                ambient = ColorSpace.Decode(ambient);
            }

            if (_ambientState == AmbientState.Model && ambient == _ambientOverride)
            {
                return;
            }

            _ambientState = AmbientState.Model;
            _ambientOverride = ambient;
            SetAmbient(shader, in context, ambient, ambient, isFlat: true);
        }
        else if (_ambientState != AmbientState.World)
        {
            _ambientState = AmbientState.World;
            SetAmbient(shader, in context, context.Lighting?.AmbientColor ?? Vector3.Zero, context.Environment.EffectiveAmbientColor,
                context.Environment.UsesFlatAmbient);
        }
    }

    private static void SetAmbient(ShaderWrapper shader, in RenderContext context, Vector3 ambient, Vector3 environmentAmbient, bool isFlat)
    {
        shader.SetParameter(ShaderParameterNames.AmbientColor, ambient);
        shader.SetParameter(ShaderParameterNames.EnvironmentAmbientColor, environmentAmbient);
        shader.SetParameter(ShaderParameterNames.UseFlatAmbientSource, isFlat ? 1.0f : 0.0f);
        if (context.Stats is not null)
        {
            context.Stats.AmbientBinds++;
        }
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
