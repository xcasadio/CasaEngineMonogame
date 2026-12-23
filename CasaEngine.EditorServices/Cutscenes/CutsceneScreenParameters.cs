using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The values an <c>OpenScreen</c> action gives to the parameters of its screen (ADR-0413), in the form the <c>parameters</c>
/// property of the action holds them: one <c>name=value</c> entry per parameter, in the order of the file.
/// </summary>
public static class CutsceneScreenParameters
{
    /// <summary>The key of the property in <see cref="CutsceneActionPropertyEditor"/>.</summary>
    public const string PropertyKey = "parameters";

    /// <summary>
    /// The parameters the catalogued screen of that name or GUID declares, read from its file. Null when there is no such screen
    /// or its file cannot be read.
    /// </summary>
    public static IReadOnlyList<UIScreenParameterData>? ReadDeclared(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        var info = Guid.TryParse(target, out Guid id) ? AssetCatalog.Get(id) : AssetCatalog.Get(target);
        if (info == null || CutsceneReferenceOptions.GetAssetType(CutsceneActionPropertySemantic.Screen) != info.AssetType?.ToLowerInvariant())
        {
            return null;
        }

        try
        {
            var asset = new UIScreenAsset();
            asset.Load(JObject.Parse(File.ReadAllText(Path.Combine(EngineEnvironment.ProjectPath, info.FileName))));
            return asset.Parameters;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Logs.WriteWarning($"The parameters of the screen '{info.Name}' cannot be read: {exception.Message}");
            return null;
        }
    }

    /// <summary>
    /// The entries of the action with another value for one parameter. An empty value removes the entry, so that the screen takes
    /// its default. The others keep their place.
    /// </summary>
    public static List<string> With(OpenScreenCutsceneActionData action, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(action);

        var entries = Format(action);
        int index = entries.FindIndex(entry => entry.StartsWith(name + "=", StringComparison.Ordinal));
        if (value.Length == 0)
        {
            if (index >= 0)
            {
                entries.RemoveAt(index);
            }
        }
        else if (index >= 0)
        {
            entries[index] = $"{name}={value}";
        }
        else
        {
            entries.Add($"{name}={value}");
        }

        return entries;
    }

    internal static List<string> Format(OpenScreenCutsceneActionData action)
    {
        var entries = new List<string>(action.Parameters.Count);
        foreach (var (name, value) in action.Parameters)
        {
            entries.Add($"{name}={value}");
        }

        return entries;
    }

    internal static void Write(OpenScreenCutsceneActionData action, IEnumerable<string> entries)
    {
        var copy = new List<string>(entries);
        action.Parameters.Clear();
        foreach (string entry in copy)
        {
            int separator = entry.IndexOf('=');
            action.Parameters[entry[..separator].Trim()] = entry[(separator + 1)..].Trim();
        }
    }

    /// <summary>Why the entries cannot be written, or null.</summary>
    internal static string? FindProblem(IEnumerable<string> entries)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string entry in entries)
        {
            int separator = entry.IndexOf('=');
            if (separator < 0 || entry[..separator].Trim().Length == 0 || entry[(separator + 1)..].Trim().Length == 0)
            {
                return $"{PropertyKey} must hold name=value entries, but has '{entry}'.";
            }

            if (!names.Add(entry[..separator].Trim()))
            {
                return $"{PropertyKey} gives '{entry[..separator].Trim()}' twice.";
            }
        }

        return null;
    }
}
