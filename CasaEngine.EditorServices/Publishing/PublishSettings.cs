using CasaEngine.Core.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// The optional <c>publish.json</c> beside a project file (ADR-0602): <c>Name</c>, <c>Icon</c>, <c>Include</c>,
/// <c>Exclude</c> and <c>AlwaysInclude</c> (ADR-0603).
/// </summary>
public sealed record PublishSettings(string Name, string? IconPath, IReadOnlyList<string> Include, IReadOnlyList<string> Exclude)
{
    public const string FileName = "publish.json";

    /// <summary>Patterns on the name or the path of assets that code finds by a name it builds.</summary>
    public IReadOnlyList<string> AlwaysInclude { get; init; } = [];

    private static readonly string[] ReservedNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>The settings of the project in <paramref name="projectFolder"/>; the name falls back to the project's.</summary>
    /// <exception cref="PublishException">The file is invalid, holds an unknown key, or names an absent icon.</exception>
    public static PublishSettings Read(string projectFolder, string projectName)
    {
        var path = Path.Combine(projectFolder, FileName);
        var name = projectName;
        string? icon = null;
        var include = new List<string>();
        var exclude = new List<string>();
        var alwaysInclude = new List<string>();

        if (File.Exists(path))
        {
            JObject document;
            try
            {
                document = JsonHelper.ParseObject(File.ReadAllText(path));
            }
            catch (JsonException exception)
            {
                throw new PublishException($"{FileName} is not a JSON object: {exception.Message}", exception);
            }

            foreach (var property in document.Properties())
            {
                switch (property.Name)
                {
                    case "Name":
                        name = ReadText(property);
                        break;
                    case "Icon":
                        icon = ReadIcon(projectFolder, ReadText(property));
                        break;
                    case "Include":
                        include.AddRange(ReadPatterns(property));
                        break;
                    case "Exclude":
                        exclude.AddRange(ReadPatterns(property));
                        break;
                    case "AlwaysInclude":
                        alwaysInclude.AddRange(ReadPatterns(property));
                        break;
                    default:
                        throw new PublishException($"{FileName}: unknown key '{property.Name}' (known: Name, Icon, Include, Exclude, AlwaysInclude).");
                }
            }
        }

        ThrowIfNotAFileName(name);
        return new PublishSettings(name, icon, include, exclude) { AlwaysInclude = alwaysInclude };
    }

    private static IEnumerable<string> ReadPatterns(JProperty property)
    {
        return property.Value is JArray patterns && patterns.All(entry => entry.Type == JTokenType.String)
            ? patterns.Select(entry => (string)entry!)
            : throw new PublishException($"{FileName}: '{property.Name}' must be an array of patterns.");
    }

    private static string ReadText(JProperty property)
    {
        return property.Value.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string?)property.Value)
            ? (string)property.Value!
            : throw new PublishException($"{FileName}: '{property.Name}' must be a non-empty text.");
    }

    private static string ReadIcon(string projectFolder, string relativePath)
    {
        var path = Path.GetFullPath(Path.Combine(projectFolder, relativePath));
        if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".ico", StringComparison.OrdinalIgnoreCase))
        {
            throw new PublishException($"{FileName}: the icon '{relativePath}' is not an existing .ico file of the project.");
        }

        return path;
    }

    // The name is the one of the executable.
    private static void ThrowIfNotAFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.EndsWith('.') || name.EndsWith(' ')
            || ReservedNames.Contains(name.Split('.')[0], StringComparer.OrdinalIgnoreCase))
        {
            throw new PublishException(
                $"'{name}' cannot name the executable of the game. Give one in {FileName} ('Name') or change ProjectName.");
        }
    }
}
