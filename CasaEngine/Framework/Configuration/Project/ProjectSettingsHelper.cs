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
        projectSettings.AllowUserResizing = ReadSetting(rootElement, "AllowUserResizing", defaults.AllowUserResizing, token => token.GetBoolean(), fileName);
        projectSettings.IsFixedTimeStep = ReadSetting(rootElement, "IsFixedTimeStep", defaults.IsFixedTimeStep, token => token.GetBoolean(), fileName);
        projectSettings.IsMouseVisible = ReadSetting(rootElement, "IsMouseVisible", defaults.IsMouseVisible, token => token.GetBoolean(), fileName);

        // Absent means the default rate (60 steps, no cap), never the previous project's (ADR-0349).
        projectSettings.FixedStepsPerSecond = ReadSetting(rootElement, "FixedStepsPerSecond", DisplayRateSettings.DefaultFixedStepsPerSecond, token => token.Value<double>(), fileName);
        projectSettings.MaxFramesPerSecond = ReadSetting(rootElement, "MaxFramesPerSecond", 0d, token => token.Value<double>(), fileName);

        projectSettings.FirstWorldLoaded = ReadRequiredText(rootElement, "FirstWorldLoaded", fileName);
        projectSettings.GameplayDllName = ReadRequiredText(rootElement, "GameplayDllName", fileName);
        projectSettings.GameplayCsprojName = ReadSetting(rootElement, "GameplayCsprojName", string.Empty, token => token.GetString(), fileName);

        // Absent means no game instance, never the previous project's.
        projectSettings.GameInstanceClass = ReadSetting(rootElement, "GameInstanceClass", string.Empty, token => token.GetString(), fileName);

        // Absent means no plugin, never the previous project's list.
        ReadPlugins(rootElement["Plugins"], projectSettings.Plugins);

        projectSettings.DialogueScreenAsset = ReadSetting(rootElement, "DialogueScreenAsset", string.Empty, token => token.GetString(), fileName);
        projectSettings.UIInputMapping = ReadSetting(rootElement, "UIInputMapping", string.Empty, token => token.GetString(), fileName);
        projectSettings.ExternalToolsDirectory = ReadSetting(rootElement, "ExternalToolsDirectory", defaults.ExternalToolsDirectory, token => token.GetString(), fileName);

        // Absent means false, not "keep the previous value": otherwise opening an unmuted
        // project right after a muted one would leave the mute on.
        projectSettings.IsAudioMuted = ReadSetting(rootElement, "IsAudioMuted", false, token => token.GetBoolean(), fileName);

        // Same rule: absent means "not set" (null, the limiter is on), never the previous project's value.
        projectSettings.IsMasterLimiterEnabled = ReadSetting<bool?>(rootElement, "IsMasterLimiterEnabled", null, token => token.GetBoolean(), fileName);

        // Same rule: absent means no mixer asset (the engine's default mixer), never the previous project's value.
        projectSettings.AudioMixerAsset = ReadSetting(rootElement, "AudioMixerAsset", string.Empty, token => token.GetString(), fileName);

        // Same rule: absent means "not set" (null), never the previous project's value.
        projectSettings.AudioBackend = ReadAudioBackend(ReadSetting<string>(rootElement, "AudioBackend", null, token => token.GetString(), fileName));

        // Same rule: absent means no virtual resolution (the full-window view), never the previous project's.
        projectSettings.VirtualResolution = ReadVirtualResolution(rootElement["VirtualResolution"]);

#if !FINAL
        projectSettings.DebugIsFullScreen = ReadSetting(rootElement, "DebugIsFullScreen", defaults.DebugIsFullScreen, token => token.GetBoolean(), fileName);
        projectSettings.DebugHeight = ReadSetting(rootElement, "DebugHeight", defaults.DebugHeight, token => token.GetInt32(), fileName);
        projectSettings.DebugWidth = ReadSetting(rootElement, "DebugWidth", defaults.DebugWidth, token => token.GetInt32(), fileName);
        projectSettings.VSyncEnabled = ReadSetting(rootElement, "VSyncEnabled", defaults.VSyncEnabled, token => token.GetBoolean(), fileName);
#endif
    }

    // The key has to be there; a null is a value, as before.
    private static string ReadRequiredText(JObject root, string key, string fileName)
        => root[key] is { } token
            ? ReadSetting<string>(root, key, null, value => value.GetString(), fileName)
            : throw new InvalidDataException($"The project file '{fileName}' has no '{key}'.");

    // An absent key or a null takes the default; a value that cannot be read is refused, naming the file and the key.
    private static T ReadSetting<T>(JObject root, string key, T defaultValue, Func<JToken, T> read, string fileName)
        => root[key] is { Type: not JTokenType.Null }
            ? root.ReadRequired(key, $"project file '{fileName}'", read)
            : defaultValue;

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

    private static AudioBackendKind? ReadAudioBackend(string value)
    {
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
