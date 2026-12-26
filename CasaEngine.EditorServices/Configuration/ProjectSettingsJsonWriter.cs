using System.Text;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Configuration;

/// <summary>Writes the project file that <see cref="ProjectSettingsHelper.Load"/> reads (ADR-0527).</summary>
public static class ProjectSettingsJsonWriter
{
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

        SafeFileWrite.Write(fileName, Encoding.UTF8.GetBytes(rootElement.ToString()));
    }
}
