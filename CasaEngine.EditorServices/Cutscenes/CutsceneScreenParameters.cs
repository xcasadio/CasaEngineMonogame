using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The values an <c>OpenScreen</c> action gives to the parameters of its screen (ADR-0419), in the form the <c>parameters</c>
/// property of the action holds them: one <c>name=value</c> entry per parameter, in the order of the file. A backslash
/// precedes an equals sign of a name, and a comma or a backslash of a name or a value: the entries, and their text separated by
/// commas, read back to the same names and values.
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
        catch (Exception exception)
        {
            // The file is the author's work in progress: whatever is wrong in it, the parameters are then edited as a text.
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
        string escapedName = Escape(name, isName: true);
        int index = entries.FindIndex(entry => entry.StartsWith(escapedName + "=", StringComparison.Ordinal));
        if (value.Length == 0)
        {
            if (index >= 0)
            {
                entries.RemoveAt(index);
            }
        }
        else if (index >= 0)
        {
            entries[index] = $"{escapedName}={Escape(value, isName: false)}";
        }
        else
        {
            entries.Add($"{escapedName}={Escape(value, isName: false)}");
        }

        return entries;
    }

    internal static List<string> Format(OpenScreenCutsceneActionData action)
    {
        var entries = new List<string>(action.Parameters.Count);
        foreach (var (name, value) in action.Parameters)
        {
            entries.Add($"{Escape(name, isName: true)}={Escape(value, isName: false)}");
        }

        return entries;
    }

    internal static void Write(OpenScreenCutsceneActionData action, IEnumerable<string> entries)
    {
        var copy = new List<string>(entries);
        action.Parameters.Clear();
        foreach (string entry in copy)
        {
            int separator = IndexOfUnescaped(entry, '=', 0);
            action.Parameters[Unescape(entry[..separator].Trim())] = Unescape(entry[(separator + 1)..].Trim());
        }
    }

    /// <summary>Why the entries cannot be written, or null.</summary>
    internal static string? FindProblem(IEnumerable<string> entries)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string entry in entries)
        {
            int separator = IndexOfUnescaped(entry, '=', 0);
            if (separator < 0 || entry[..separator].Trim().Length == 0 || entry[(separator + 1)..].Trim().Length == 0)
            {
                return $"{PropertyKey} must hold name=value entries, but has '{entry}'.";
            }

            string name = Unescape(entry[..separator].Trim());
            if (!names.Add(name))
            {
                return $"{PropertyKey} gives '{name}' twice.";
            }
        }

        return null;
    }

    /// <summary>The entries of a text, cut at the commas that no backslash precedes. They keep their backslashes.</summary>
    internal static string[] Split(string text)
    {
        var entries = new List<string>();
        int start = 0;
        for (int comma = IndexOfUnescaped(text, ',', 0); comma >= 0; comma = IndexOfUnescaped(text, ',', start))
        {
            entries.Add(text[start..comma]);
            start = comma + 1;
        }

        entries.Add(text[start..]);
        return entries.ToArray();
    }

    private static int IndexOfUnescaped(string text, char searched, int start)
    {
        for (int index = start; index < text.Length; index++)
        {
            if (IsEscape(text, index))
            {
                index++;
            }
            else if (text[index] == searched)
            {
                return index;
            }
        }

        return -1;
    }

    // A backslash before any other character is a plain one, as an author types it.
    private static bool IsEscape(string text, int index)
        => text[index] == '\\' && index + 1 < text.Length && (text[index + 1] is '\\' or ',' or '=');

    private static string Escape(string text, bool isName)
    {
        text = text.Replace("\\", "\\\\").Replace(",", "\\,");
        return isName ? text.Replace("=", "\\=") : text;
    }

    private static string Unescape(string text)
    {
        var plain = new StringBuilder(text.Length);
        for (int index = 0; index < text.Length; index++)
        {
            if (IsEscape(text, index))
            {
                index++;
            }

            plain.Append(text[index]);
        }

        return plain.ToString();
    }
}
