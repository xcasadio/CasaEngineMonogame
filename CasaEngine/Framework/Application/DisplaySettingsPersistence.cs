using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Application;

public static class DisplaySettingsPersistence
{
    public static DisplaySettings Load(string fileName, DisplaySettings fallbackSettings)
    {
        try
        {
            if (!File.Exists(fileName))
            {
                return fallbackSettings;
            }

            JObject rootElement = JsonHelper.ParseObject(File.ReadAllText(fileName));
            int width = rootElement["Width"]?.Value<int>() ?? fallbackSettings.Width;
            int height = rootElement["Height"]?.Value<int>() ?? fallbackSettings.Height;
            bool isFullScreen = rootElement["IsFullScreen"]?.Value<bool>() ?? fallbackSettings.IsFullScreen;
            bool isVSyncEnabled = rootElement["IsVSyncEnabled"]?.Value<bool>() ?? fallbackSettings.IsVSyncEnabled;
            return new DisplaySettings(width, height, isFullScreen, isVSyncEnabled, LoadRate(rootElement, fallbackSettings.Rate));
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return fallbackSettings;
        }
    }

    public static void Save(string fileName, DisplaySettings displaySettings)
    {
        string directoryName = Path.GetDirectoryName(fileName);
        if (!string.IsNullOrWhiteSpace(directoryName))
        {
            Directory.CreateDirectory(directoryName);
        }

        var rootElement = new JObject
        {
            ["Width"] = displaySettings.Width,
            ["Height"] = displaySettings.Height,
            ["IsFullScreen"] = displaySettings.IsFullScreen,
            ["IsVSyncEnabled"] = displaySettings.IsVSyncEnabled,
        };

        // A file written by settings without a rate has no rate fields: loaded, it keeps the rate of the fallback.
        if (displaySettings.Rate is { } rate)
        {
            rootElement["IsFixedTimeStep"] = rate.IsFixedTimeStep;
            rootElement["FixedStepsPerSecond"] = rate.FixedStepsPerSecond;
            rootElement["MaxFramesPerSecond"] = rate.MaxFramesPerSecond;
        }

        File.WriteAllText(fileName, rootElement.ToString());
    }

    // Each rate field the file does not give comes from the fallback, or from the default rate without one.
    private static DisplayRateSettings? LoadRate(JObject rootElement, DisplayRateSettings? fallbackRate)
    {
        JToken isFixedTimeStep = rootElement["IsFixedTimeStep"];
        JToken fixedStepsPerSecond = rootElement["FixedStepsPerSecond"];
        JToken maxFramesPerSecond = rootElement["MaxFramesPerSecond"];
        if (isFixedTimeStep == null && fixedStepsPerSecond == null && maxFramesPerSecond == null)
        {
            return fallbackRate;
        }

        var fallback = fallbackRate ?? new DisplayRateSettings(false, DisplayRateSettings.DefaultFixedStepsPerSecond);
        return new DisplayRateSettings(
            isFixedTimeStep?.Value<bool>() ?? fallback.IsFixedTimeStep,
            fixedStepsPerSecond?.Value<double>() ?? fallback.FixedStepsPerSecond,
            maxFramesPerSecond?.Value<double>() ?? fallback.MaxFramesPerSecond);
    }
}
