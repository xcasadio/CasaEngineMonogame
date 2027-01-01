using System;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Application;
using CasaEngine.Engine.Plugins;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Configuration.Project;

public static class ProjectSettingsHelper
{
    public static void Load(string fileName, EngineRuntimeContext runtimeContext = null)
    {
        // The code of the previous project stops before anything of the next one is read.
        GameSettings.AssemblyManager.ReleaseRegistrations();
        GameSettings.PluginManager.Unload();

        var context = runtimeContext ?? GameSettings.CreateRuntimeContext();
        var projectSettings = context.ProjectSettings;
        // A file named without a folder is in the current one: .NET gives an empty text, not null, for its directory.
        var folder = Path.GetDirectoryName(fileName);
        context.ProjectPath = string.IsNullOrEmpty(folder) ? Path.GetDirectoryName(Path.GetFullPath(fileName)) : folder;
        EngineEnvironment.ProjectPath = context.ProjectPath;

        string text = File.ReadAllText(fileName);
        try
        {
            ReadSettings(JsonHelper.ParseObject(text), projectSettings, fileName);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !exception.Message.Contains(fileName))
        {
            throw new InvalidDataException($"The project file '{fileName}' cannot be read: {exception.Message}", exception);
        }

        if (PluginManager.HasEnabledPlugin(projectSettings))
        {
            GameSettings.AssemblyManager.UnregisterScriptAssembly();
            GameSettings.PluginManager.Load(projectSettings, context.ProjectPath, context.LaunchArguments);
        }
        else if (!string.IsNullOrWhiteSpace(projectSettings.GameplayDllName))
        {
            GameSettings.AssemblyManager.Load(
                projectSettings.GameplayDllName,
                new PluginContext(context.LaunchArguments, context.ProjectPath));
        }

        var assetInfoFileName = Path.Combine(context.ProjectPath, "AssetInfos.json");
        if (!File.Exists(assetInfoFileName))
        {
            return;
        }

        AssetCatalog.Load(assetInfoFileName);
    }

    private static void ReadSettings(JObject rootElement, ProjectSettings projectSettings, string fileName)
    {
        // An absent optional setting takes its default, never the value the previous project left.
        var defaults = new ProjectSettings();

        projectSettings.WindowTitle = ReadRequiredText(rootElement, "WindowTitle", fileName);
        projectSettings.ProjectName = ReadRequiredText(rootElement, "ProjectName", fileName);
        projectSettings.FirstScreenName = ReadRequiredText(rootElement, "FirstScreenName", fileName);
        projectSettings.AllowUserResizing = rootElement["AllowUserResizing"]?.GetBoolean() ?? defaults.AllowUserResizing;
        projectSettings.IsFixedTimeStep = rootElement["IsFixedTimeStep"]?.GetBoolean() ?? defaults.IsFixedTimeStep;
        projectSettings.IsMouseVisible = rootElement["IsMouseVisible"]?.GetBoolean() ?? defaults.IsMouseVisible;

        // Absent means the default rate (60 steps, no cap), never the previous project's (ADR-0349).
        projectSettings.FixedStepsPerSecond = rootElement["FixedStepsPerSecond"]?.Value<double>() ?? DisplayRateSettings.DefaultFixedStepsPerSecond;
        projectSettings.MaxFramesPerSecond = rootElement["MaxFramesPerSecond"]?.Value<double>() ?? 0d;

        projectSettings.FirstWorldLoaded = ReadRequiredText(rootElement, "FirstWorldLoaded", fileName);
        projectSettings.GameplayDllName = ReadRequiredText(rootElement, "GameplayDllName", fileName);
        projectSettings.GameplayCsprojName = rootElement["GameplayCsprojName"]?.GetString() ?? string.Empty;

        // Absent means no game instance, never the previous project's.
        projectSettings.GameInstanceClass = rootElement["GameInstanceClass"]?.GetString() ?? string.Empty;

        // Absent means no plugin, never the previous project's list.
        ReadPlugins(rootElement["Plugins"], projectSettings.Plugins);

        projectSettings.DialogueScreenAsset = rootElement["DialogueScreenAsset"]?.GetString() ?? string.Empty;
        projectSettings.UIInputMapping = rootElement["UIInputMapping"]?.GetString() ?? string.Empty;
        projectSettings.ExternalToolsDirectory = rootElement["ExternalToolsDirectory"]?.GetString() ?? defaults.ExternalToolsDirectory;

        // Absent means false, not "keep the previous value": otherwise opening an unmuted
        // project right after a muted one would leave the mute on.
        projectSettings.IsAudioMuted = rootElement["IsAudioMuted"]?.GetBoolean() ?? false;

        // Same rule: absent means "not set" (null, the limiter is on), never the previous project's value.
        projectSettings.IsMasterLimiterEnabled = rootElement["IsMasterLimiterEnabled"]?.GetBoolean();

        // Same rule: absent means no mixer asset (the engine's default mixer), never the previous project's value.
        projectSettings.AudioMixerAsset = rootElement["AudioMixerAsset"]?.GetString() ?? string.Empty;

        // Same rule: absent means "not set" (null), never the previous project's value.
        projectSettings.AudioBackend = ReadAudioBackend(rootElement["AudioBackend"]);

        // Same rule: absent means no virtual resolution (the full-window view), never the previous project's.
        projectSettings.VirtualResolution = ReadVirtualResolution(rootElement["VirtualResolution"]);

#if !FINAL
        projectSettings.DebugIsFullScreen = rootElement["DebugIsFullScreen"]?.GetBoolean() ?? defaults.DebugIsFullScreen;
        projectSettings.DebugHeight = rootElement["DebugHeight"]?.GetInt32() ?? defaults.DebugHeight;
        projectSettings.DebugWidth = rootElement["DebugWidth"]?.GetInt32() ?? defaults.DebugWidth;
        projectSettings.VSyncEnabled = rootElement["VSyncEnabled"]?.GetBoolean() ?? defaults.VSyncEnabled;
#endif
    }

    // The key has to be there; a null is a value, as before.
    private static string ReadRequiredText(JObject root, string key, string fileName)
        => root[key] is { } token
            ? token.GetString()
            : throw new InvalidDataException($"The project file '{fileName}' has no '{key}'.");

    /// <summary>
    /// The <c>ProjectName</c> of a project file and nothing else: no setting changes and no project code is loaded. Null
    /// when the file cannot be read or holds no name; <see cref="Load"/> reports what is wrong with it.
    /// </summary>
    public static string ReadProjectName(string fileName)
    {
        try
        {
            var name = JsonHelper.ParseObject(File.ReadAllText(fileName))["ProjectName"];
            return name?.Type == JTokenType.String ? (string)name : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                          or ArgumentException or NotSupportedException or JsonException)
        {
            return null;
        }
    }

    private static void ReadPlugins(JToken token, List<ProjectPluginReference> plugins)
    {
        plugins.Clear();
        if (token == null || token.Type == JTokenType.Null)
        {
            return;
        }

        if (token is not JArray entries)
        {
            throw new InvalidDataException("Project setting 'Plugins' must be an array of objects with Path and an optional Enabled.");
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var path = (entries[i] as JObject)?["Path"];
            if (path?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)path))
            {
                throw new InvalidDataException($"Project setting 'Plugins[{i}].Path' must be the path of a plugin manifest.");
            }

            var enabled = entries[i]["Enabled"];
            if (enabled != null && enabled.Type != JTokenType.Boolean)
            {
                throw new InvalidDataException($"Project setting 'Plugins[{i}].Enabled' must be a boolean.");
            }

            plugins.Add(new ProjectPluginReference { Path = (string)path, Enabled = enabled?.Value<bool>() ?? true });
        }
    }

    private static VirtualResolutionSettings ReadVirtualResolution(JToken token)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token is not JObject declaration)
        {
            throw new InvalidDataException("Project setting 'VirtualResolution' must be an object with Width, Height, an optional Mode and an optional ScaleUI.");
        }

        int width = ReadPositiveDimension(declaration, "Width");
        int height = ReadPositiveDimension(declaration, "Height");

        var mode = VirtualResolutionMode.IntegerFit;
        string modeName = (string)declaration["Mode"];
        if (modeName != null && (!Enum.TryParse(modeName, ignoreCase: false, out mode) || !Enum.IsDefined(mode)))
        {
            throw new InvalidDataException(
                $"Project setting 'VirtualResolution.Mode' is '{modeName}'; the supported modes are '{nameof(VirtualResolutionMode.IntegerFit)}', "
                + $"'{nameof(VirtualResolutionMode.BufferedIntegerFit)}', '{nameof(VirtualResolutionMode.BufferedFit)}' and '{nameof(VirtualResolutionMode.NativeFit)}'.");
        }

        // ADR-0333: the layered mode needs a perspective camera and the legacy colour pipeline in every world that uses it, so
        // it is declared by a world, never for the whole project.
        if (mode == VirtualResolutionMode.LayeredIntegerFit)
        {
            throw new InvalidDataException(
                $"Project setting 'VirtualResolution.Mode' is '{modeName}', which is accepted in the 'virtual_resolution' block of a .world only.");
        }

        return new VirtualResolutionSettings { Width = width, Height = height, Mode = mode, ScaleUI = ReadScaleUI(declaration) };
    }

    private static bool ReadScaleUI(JObject declaration)
    {
        // Only a JSON boolean: a "true" string would otherwise load as a project that silently ignores the key.
        if (declaration["ScaleUI"] is not { } token)
        {
            return false;
        }

        if (token.Type != JTokenType.Boolean)
        {
            throw new InvalidDataException("Project setting 'VirtualResolution.ScaleUI' must be a boolean.");
        }

        return token.Value<bool>();
    }

    private static int ReadPositiveDimension(JObject declaration, string key)
    {
        // Only a JSON integer in 1..int.MaxValue is a dimension: no numeric string, boolean, float or out-of-range integer.
        JToken token = declaration[key];
        long? value = token is JValue { Type: JTokenType.Integer, Value: int or long } ? token.Value<long>() : null;
        if (value is not (> 0 and <= int.MaxValue))
        {
            throw new InvalidDataException($"Project setting 'VirtualResolution.{key}' must be a positive integer.");
        }

        return (int)value.Value;
    }

    private static AudioBackendKind? ReadAudioBackend(JToken token)
    {
        string value = token?.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (Enum.TryParse(value.Trim(), ignoreCase: true, out AudioBackendKind kind)
            && Enum.IsDefined(kind)
            && !int.TryParse(value, out _))
        {
            return kind;
        }

        Logs.WriteWarning($"Project setting AudioBackend '{value}' is not a known audio backend (expected Software or MonoGame), ignored.");
        return null;
    }
}
