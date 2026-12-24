using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering.Environment;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.World;

/// <summary>
/// Reads the optional <c>virtual_resolution</c> object of a <c>.world</c> (ADR-0087): <c>width</c>, <c>height</c> and an
/// optional <c>mode</c>, or <c>{ "mode": "Window" }</c> alone: the world uses the whole window whatever the project
/// declares (ADR-0300). That mode accepts one more key, <c>scale_ui</c> (ADR-0429). The mode <c>LayeredIntegerFit</c> (ADR-0333) is read here only, never in the project setting. An
/// invalid declaration fails at load, naming the world and the key.
/// </summary>
internal static class WorldVirtualResolutionReader
{
    public const string Key = "virtual_resolution";

    /// <summary>The mode of a world that uses the whole window, with no size (ADR-0300).</summary>
    public const string WindowMode = "Window";

    /// <summary>
    /// The key of a world that uses the whole window and whose data-driven screens keep the design resolution of the
    /// project (ADR-0429). A JSON boolean, false when absent.
    /// </summary>
    public const string ScaleUIKey = "scale_ui";

    /// <summary>
    /// The world's declared resolution, or null. <paramref name="usesWindow"/> is true for <c>{ "mode": "Window" }</c>,
    /// which returns null too, and <paramref name="scalesUI"/> when it also declares <c>"scale_ui": true</c>.
    /// </summary>
    public static VirtualResolutionSettings Read(JToken token, string worldName, out bool usesWindow, out bool scalesUI)
    {
        usesWindow = false;
        scalesUI = false;
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token is not JObject declaration)
        {
            throw new InvalidDataException(
                $"World '{worldName}': '{Key}' must be an object with width, height and an optional mode, or the mode '{WindowMode}' alone.");
        }

        if (declaration["mode"] is { Type: JTokenType.String } windowToken && windowToken.Value<string>() == WindowMode)
        {
            if (declaration.ContainsKey("width") || declaration.ContainsKey("height"))
            {
                throw new InvalidDataException(
                    $"World '{worldName}': '{Key}' with the mode '{WindowMode}' takes no width and no height.");
            }

            if (declaration[ScaleUIKey] is { } scaleToken)
            {
                if (scaleToken.Type != JTokenType.Boolean)
                {
                    throw new InvalidDataException($"World '{worldName}': '{Key}.{ScaleUIKey}' must be true or false.");
                }

                scalesUI = scaleToken.Value<bool>();
            }

            usesWindow = true;
            return null;
        }

        if (declaration.ContainsKey(ScaleUIKey))
        {
            throw new InvalidDataException(
                $"World '{worldName}': '{Key}.{ScaleUIKey}' is accepted with the mode '{WindowMode}' only; "
                + "in the other modes the project's 'VirtualResolution.ScaleUI' applies.");
        }

        int width = ReadPositiveDimension(declaration, "width", worldName);
        int height = ReadPositiveDimension(declaration, "height", worldName);

        var mode = VirtualResolutionMode.IntegerFit;
        if (declaration["mode"] is { } modeToken)
        {
            string modeName = modeToken.Type == JTokenType.String ? modeToken.Value<string>() : null;
            if (modeName == null || !Enum.TryParse(modeName, ignoreCase: false, out mode) || !Enum.IsDefined(mode))
            {
                throw new InvalidDataException(
                    $"World '{worldName}': '{Key}.mode' is '{modeToken}'; the supported modes are '{nameof(VirtualResolutionMode.IntegerFit)}', "
                    + $"'{nameof(VirtualResolutionMode.BufferedIntegerFit)}', '{nameof(VirtualResolutionMode.BufferedFit)}', "
                    + $"'{nameof(VirtualResolutionMode.NativeFit)}', '{nameof(VirtualResolutionMode.LayeredIntegerFit)}' and '{WindowMode}' (alone).");
            }
        }

        return new VirtualResolutionSettings { Width = width, Height = height, Mode = mode };
    }

    /// <summary>
    /// A world of the mode <c>LayeredIntegerFit</c> is drawn with the legacy colour pipeline only (ADR-0333 D9): an environment
    /// that asks for <c>LinearHdr</c>, the SSAO or the FXAA, which run only in the HDR path, fails at load, naming the world and
    /// the key. Any other mode, or no block, is not checked.
    /// </summary>
    public static void ThrowIfUnsupportedEnvironment(VirtualResolutionSettings resolution, ColorPipelineSettings colorPipeline, string worldName)
    {
        if (resolution is not { Mode: VirtualResolutionMode.LayeredIntegerFit } || colorPipeline == null)
        {
            return;
        }

        string key = colorPipeline.Mode == ColorPipelineMode.LinearHdr ? "mode"
            : colorPipeline.SsaoEnabled ? "ssao_enabled"
            : colorPipeline.AntiAliasing != AntiAliasingMode.None ? "anti_aliasing"
            : null;
        if (key != null)
        {
            throw new InvalidDataException(
                $"World '{worldName}': 'environment.color_pipeline.{key}' is not supported with the '{Key}' mode "
                + $"'{nameof(VirtualResolutionMode.LayeredIntegerFit)}', which draws with the '{nameof(ColorPipelineMode.Legacy)}' colour "
                + "pipeline only (no HDR, SSAO or FXAA).");
        }
    }

    /// <summary>
    /// A world that declares <c>scale_ui</c> takes the design resolution of the project, so the project must have one: a
    /// <c>VirtualResolution</c> with <c>ScaleUI</c> (ADR-0079). Without it the load fails, naming the world and the key.
    /// </summary>
    public static void ThrowIfNoDesignResolution(World world, VirtualResolutionSettings project)
    {
        if (world is { UsesWindowResolution: true, ScalesUIInWindow: true } && project is not { ScaleUI: true })
        {
            throw new InvalidDataException(
                $"World '{world.Name}': '{Key}.{ScaleUIKey}' needs the design resolution of the project, "
                + "which declares no 'VirtualResolution' with 'ScaleUI'.");
        }
    }

    private static int ReadPositiveDimension(JObject declaration, string key, string worldName)
    {
        // Same rule as the project setting: only a JSON integer in 1..int.MaxValue.
        JToken token = declaration[key];
        long? value = token is JValue { Type: JTokenType.Integer, Value: int or long } ? token.Value<long>() : null;
        if (value is not (> 0 and <= int.MaxValue))
        {
            throw new InvalidDataException($"World '{worldName}': '{Key}.{key}' must be a positive integer.");
        }

        return (int)value.Value;
    }
}
