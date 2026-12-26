using CasaEngine.Core.Serialization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// The play options chosen in the editor, kept per project in <c>.casaeditor/play.editor.json</c> (ADR-0400). They are not
/// preferences of the editor: the arguments of a game would go to another one.
/// </summary>
public static class EditorPlayOptionsStore
{
    /// <summary>Name of the file inside the project's <c>.casaeditor</c> folder.</summary>
    public const string FileName = "play.editor.json";

    private const string ModeKey = "mode";
    private const string ArgumentsKey = "arguments";
    private const string OpenWorld = "open_world";
    private const string FullGame = "full_game";

    /// <summary>The path of the options file of a project folder.</summary>
    public static string GetPath(string projectDirectory)
        => Path.Combine(projectDirectory, ".casaeditor", FileName);

    /// <summary>
    /// Loads the options of a project folder. A missing file gives the default options; an unreadable one gives them too, with a
    /// warning in the log.
    /// </summary>
    public static EditorPlayOptions Load(string projectDirectory)
    {
        string path = GetPath(projectDirectory);
        if (!File.Exists(path))
        {
            return EditorPlayOptions.Default;
        }

        try
        {
            return Read(JsonHelper.ParseObject(File.ReadAllText(path)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Logs.WriteWarning($"Play options: the file '{path}' could not be read, the default options are used: {exception.Message}");
            return EditorPlayOptions.Default;
        }
    }

    /// <summary>Writes the options in the <c>.casaeditor</c> folder of a project, creating it when needed.</summary>
    public static void Save(string projectDirectory, EditorPlayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        string path = GetPath(projectDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var root = new JObject
        {
            [ModeKey] = GetModeName(options.Mode),
            [ArgumentsKey] = new JArray(options.LaunchArguments),
        };

        File.WriteAllText(path, root.ToString(Formatting.Indented));
    }

    /// <summary>The name of a mode in the file and in the remote commands.</summary>
    public static string GetModeName(GameStartMode mode) => mode == GameStartMode.FullGame ? FullGame : OpenWorld;

    /// <summary>Reads the name <see cref="GetModeName"/> gives; false for any other text.</summary>
    public static bool TryParseMode(string? name, out GameStartMode mode)
    {
        mode = name == FullGame ? GameStartMode.FullGame : GameStartMode.OpenWorld;
        return name is FullGame or OpenWorld;
    }

    /// <summary>
    /// Splits a line into arguments at the spaces. Double quotes keep the spaces of an argument and allow an empty one; a quote
    /// that is not closed goes to the end of the line. There is no escape: an argument cannot hold a double quote.
    /// </summary>
    public static IReadOnlyList<string> SplitArguments(string? line)
    {
        var arguments = new List<string>();
        var current = new StringBuilder();
        bool isQuoted = false;
        bool hasArgument = false;

        foreach (char character in line ?? string.Empty)
        {
            if (character == '"')
            {
                isQuoted = !isQuoted;
                hasArgument = true;
            }
            else if (char.IsWhiteSpace(character) && !isQuoted)
            {
                if (hasArgument)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                    hasArgument = false;
                }
            }
            else
            {
                current.Append(character);
                hasArgument = true;
            }
        }

        if (hasArgument)
        {
            arguments.Add(current.ToString());
        }

        return arguments;
    }

    /// <summary>The line <see cref="SplitArguments"/> splits back into <paramref name="arguments"/>.</summary>
    public static string JoinArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return string.Join(' ', arguments.Select(argument =>
            argument.Length == 0 || argument.Any(char.IsWhiteSpace) ? $"\"{argument}\"" : argument));
    }

    private static EditorPlayOptions Read(JObject root)
    {
        if (!TryParseMode((string?)(root[ModeKey] as JValue), out var mode))
        {
            throw new JsonException($"'{ModeKey}' must be '{OpenWorld}' or '{FullGame}'.");
        }

        var arguments = new List<string>();
        if (root[ArgumentsKey] is { } token)
        {
            if (token is not JArray items || items.Any(item => item.Type != JTokenType.String))
            {
                throw new JsonException($"'{ArgumentsKey}' must be an array of texts.");
            }

            arguments.AddRange(items.Select(item => (string)item!));
        }

        return new EditorPlayOptions { Mode = mode, LaunchArguments = arguments };
    }
}
