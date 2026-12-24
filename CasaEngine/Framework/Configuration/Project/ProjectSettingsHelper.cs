using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Application;
using CasaEngine.Engine.Plugins;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Configuration.Project;

public static class ProjectSettingsHelper
{
    private const string AllUIGamePads = "All";

    public static void Load(string fileName, EngineRuntimeContext runtimeContext = null)
    {
        // The code of the previous project stops before anything of the next one is read.
        GameSettings.AssemblyManager.ReleaseRegistrations();
        GameSettings.PluginManager.Unload();

        var context = runtimeContext ?? GameSettings.CreateRuntimeContext();
        var projectSettings = context.ProjectSettings;
        context.ProjectPath = Path.GetDirectoryName(fileName) ?? EngineEnvironment.ResolveProjectPath(null);
        EngineEnvironment.ProjectPath = context.ProjectPath;

        var rootElement = JObject.Parse(File.ReadAllText(fileName));

        projectSettings.WindowTitle = rootElement["WindowTitle"].GetString();
        projectSettings.ProjectName = rootElement["ProjectName"].GetString();
        projectSettings.FirstScreenName = rootElement["FirstScreenName"].GetString();
        projectSettings.AllowUserResizing = rootElement["AllowUserResizing"]?.GetBoolean() ?? projectSettings.AllowUserResizing;
        projectSettings.IsFixedTimeStep = rootElement["IsFixedTimeStep"]?.GetBoolean() ?? projectSettings.IsFixedTimeStep;
        projectSettings.IsMouseVisible = rootElement["IsMouseVisible"]?.GetBoolean() ?? projectSettings.IsMouseVisible;

        // Absent means the default rate (60 steps, no cap), never the previous project's (ADR-0349).
        projectSettings.FixedStepsPerSecond = rootElement["FixedStepsPerSecond"]?.Value<double>() ?? DisplayRateSettings.DefaultFixedStepsPerSecond;
        projectSettings.MaxFramesPerSecond = rootElement["MaxFramesPerSecond"]?.Value<double>() ?? 0d;

        projectSettings.FirstWorldLoaded = rootElement["FirstWorldLoaded"].GetString();
        projectSettings.GameplayDllName = rootElement["GameplayDllName"].GetString();
        projectSettings.GameplayCsprojName = rootElement["GameplayCsprojName"]?.GetString() ?? string.Empty;

        // Absent means no game instance, never the previous project's.
        projectSettings.GameInstanceClass = rootElement["GameInstanceClass"]?.GetString() ?? string.Empty;

        // Absent means no plugin, never the previous project's list.
        ReadPlugins(rootElement["Plugins"], projectSettings.Plugins);

        projectSettings.DialogueScreenAsset = rootElement["DialogueScreenAsset"]?.GetString() ?? string.Empty;
        projectSettings.UIInputMapping = rootElement["UIInputMapping"]?.GetString() ?? string.Empty;
        projectSettings.PlayerInputMapping = rootElement["PlayerInputMapping"]?.GetString() ?? string.Empty;

        // Absent means the first gamepad (null), never the previous project's choice.
        projectSettings.UIGamePads = ReadUIGamePads(rootElement["UIGamePads"], projectSettings.UIInputMapping);

        projectSettings.UserSettings = rootElement["UserSettings"]?.GetString() ?? string.Empty;
        projectSettings.ExternalToolsDirectory = rootElement["ExternalToolsDirectory"]?.GetString() ?? projectSettings.ExternalToolsDirectory;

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
        projectSettings.DebugIsFullScreen = rootElement["DebugIsFullScreen"]?.GetBoolean() ?? projectSettings.DebugIsFullScreen;
        projectSettings.DebugHeight = rootElement["DebugHeight"]?.GetInt32() ?? projectSettings.DebugHeight;
        projectSettings.DebugWidth = rootElement["DebugWidth"]?.GetInt32() ?? projectSettings.DebugWidth;
        projectSettings.VSyncEnabled = rootElement["VSyncEnabled"]?.GetBoolean() ?? projectSettings.VSyncEnabled;
#endif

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

        var assetInfoFileName = Path.Combine(Path.GetDirectoryName(fileName), "AssetInfos.json");
        if (!File.Exists(assetInfoFileName))
        {
            return;
        }

        AssetCatalog.Load(assetInfoFileName);
    }

    private static UIGamePadSelection ReadUIGamePads(JToken token, string uiInputMapping)
    {
        if (token == null)
        {
            return null;
        }

        var selection = ParseUIGamePads(token);

        if (string.IsNullOrWhiteSpace(uiInputMapping))
        {
            throw new InvalidDataException("Project setting 'UIGamePads' needs a 'UIInputMapping': without one, MGUI reads the first gamepad only.");
        }

        return selection;
    }

    private static UIGamePadSelection ParseUIGamePads(JToken token)
    {
        if (token.Type == JTokenType.String && (string)token == AllUIGamePads)
        {
            return UIGamePadSelection.All;
        }

        if (token is not JArray { Count: > 0 } numbers)
        {
            throw InvalidUIGamePads(token, "is not accepted");
        }

        var playerIndices = new PlayerIndex[numbers.Count];
        for (int i = 0; i < playerIndices.Length; i++)
        {
            // Only a JSON integer: no numeric string, boolean or float.
            if (numbers[i] is not JValue { Type: JTokenType.Integer, Value: long and >= 1 and <= 4 } number)
            {
                throw InvalidUIGamePads(token, $"holds {numbers[i].ToString(Formatting.None)}, which is not a gamepad number");
            }

            playerIndices[i] = (PlayerIndex)(number.Value<int>() - 1);
            if (Array.IndexOf(playerIndices, playerIndices[i], 0, i) >= 0)
            {
                throw InvalidUIGamePads(token, $"names gamepad {number.Value<int>()} twice");
            }
        }

        return UIGamePadSelection.Of(playerIndices);
    }

    private static InvalidDataException InvalidUIGamePads(JToken token, string problem)
        => new($"Project setting 'UIGamePads' is {token.ToString(Formatting.None)}, which {problem}: "
               + $"it must be \"{AllUIGamePads}\" or a list, not empty, of distinct numbers from 1 to 4.");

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

    public static void Save(string fileName, ProjectSettings projectSettings = null)
    {
        var settings = projectSettings ?? GameSettings.ProjectSettings;
        string directoryName = Path.GetDirectoryName(fileName);
        if (!string.IsNullOrWhiteSpace(directoryName))
        {
            Directory.CreateDirectory(directoryName);
        }

        var rootElement = new JObject
        {
            ["WindowTitle"] = settings.WindowTitle,
            ["ProjectName"] = settings.ProjectName,
            ["FirstScreenName"] = settings.FirstScreenName,
            ["AllowUserResizing"] = settings.AllowUserResizing,
            ["IsFixedTimeStep"] = settings.IsFixedTimeStep,
            ["IsMouseVisible"] = settings.IsMouseVisible,
            ["FirstWorldLoaded"] = settings.FirstWorldLoaded,
            ["GameplayDllName"] = settings.GameplayDllName,
            ["ExternalToolsDirectory"] = settings.ExternalToolsDirectory,
        };

        // Written only when they differ from the default, so that a project that never set them keeps the same file.
        if (settings.FixedStepsPerSecond != DisplayRateSettings.DefaultFixedStepsPerSecond)
        {
            rootElement["FixedStepsPerSecond"] = settings.FixedStepsPerSecond;
        }

        if (settings.MaxFramesPerSecond != 0d)
        {
            rootElement["MaxFramesPerSecond"] = settings.MaxFramesPerSecond;
        }

        if (!string.IsNullOrWhiteSpace(settings.GameplayCsprojName))
        {
            rootElement["GameplayCsprojName"] = settings.GameplayCsprojName;
        }

        if (!string.IsNullOrWhiteSpace(settings.GameInstanceClass))
        {
            rootElement["GameInstanceClass"] = settings.GameInstanceClass;
        }

        if (settings.Plugins.Count > 0)
        {
            var plugins = new JArray();
            foreach (var plugin in settings.Plugins)
            {
                var entry = new JObject { ["Path"] = plugin.Path };
                if (!plugin.Enabled)
                {
                    entry["Enabled"] = false;
                }

                plugins.Add(entry);
            }

            rootElement["Plugins"] = plugins;
        }

        if (!string.IsNullOrWhiteSpace(settings.DialogueScreenAsset))
        {
            rootElement["DialogueScreenAsset"] = settings.DialogueScreenAsset;
        }

        if (!string.IsNullOrWhiteSpace(settings.UIInputMapping))
        {
            rootElement["UIInputMapping"] = settings.UIInputMapping;
        }

        if (!string.IsNullOrWhiteSpace(settings.PlayerInputMapping))
        {
            rootElement["PlayerInputMapping"] = settings.PlayerInputMapping;
        }

        if (settings.UIGamePads != null)
        {
            rootElement["UIGamePads"] = settings.UIGamePads.IsAll
                ? AllUIGamePads
                : new JArray(settings.UIGamePads.PlayerIndices.Select(index => (int)index + 1));
        }

        if (!string.IsNullOrWhiteSpace(settings.UserSettings))
        {
            rootElement["UserSettings"] = settings.UserSettings;
        }

        if (settings.IsAudioMuted)
        {
            rootElement["IsAudioMuted"] = true;
        }

        if (settings.IsMasterLimiterEnabled.HasValue)
        {
            rootElement["IsMasterLimiterEnabled"] = settings.IsMasterLimiterEnabled.Value;
        }

        if (!string.IsNullOrWhiteSpace(settings.AudioMixerAsset))
        {
            rootElement["AudioMixerAsset"] = settings.AudioMixerAsset;
        }

        if (settings.AudioBackend.HasValue)
        {
            rootElement["AudioBackend"] = settings.AudioBackend.Value.ToString();
        }

        if (settings.VirtualResolution != null)
        {
            var virtualResolution = new JObject
            {
                ["Width"] = settings.VirtualResolution.Width,
                ["Height"] = settings.VirtualResolution.Height,
                ["Mode"] = settings.VirtualResolution.Mode.ToString(),
            };

            if (settings.VirtualResolution.ScaleUI)
            {
                virtualResolution["ScaleUI"] = true;
            }

            rootElement["VirtualResolution"] = virtualResolution;
        }

#if !FINAL
        rootElement["DebugIsFullScreen"] = settings.DebugIsFullScreen;
        rootElement["DebugHeight"] = settings.DebugHeight;
        rootElement["DebugWidth"] = settings.DebugWidth;
        rootElement["VSyncEnabled"] = settings.VSyncEnabled;
#endif

        File.WriteAllText(fileName, rootElement.ToString());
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
