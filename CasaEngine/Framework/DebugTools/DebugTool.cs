namespace CasaEngine.Framework.DebugTools;

/// <summary>
/// One debug tool of a game: written once, then shown by the menu, the panel of the editor and the remote commands. Register it
/// in <see cref="DebugToolRegistry"/>, which validates it and is the only path that writes it (ADR-0485).
/// </summary>
public abstract class DebugTool
{
    private protected DebugTool(string id, string title, string category, string help)
    {
        Id = id;
        Title = title;
        Category = category;
        Help = help;
    }

    /// <summary>Lower case words separated by dots, for example <c>time.pause</c>.</summary>
    public string Id { get; }

    public string Title { get; }

    public string Category { get; }

    public string Help { get; }

    public abstract DebugToolKind Kind { get; }

    /// <summary>The reason the tool cannot be used now. A null function, or a null result, means available.</summary>
    public Func<string> Unavailable { get; init; }

    /// <summary>What is wrong with the description, or null.</summary>
    internal virtual string Validate()
    {
        if (!IsValidId(Id))
        {
            return "The id must be words of lower case letters, digits and underscores, separated by dots.";
        }

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Category) || string.IsNullOrWhiteSpace(Help))
        {
            return "The title, the category and the help are required.";
        }

        return null;
    }

    internal static bool IsValidId(string id)
    {
        if (string.IsNullOrEmpty(id) || id[^1] == '.')
        {
            return false;
        }

        char previous = '.';
        foreach (char character in id)
        {
            bool isWord = character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
            if (!isWord && (character != '.' || previous == '.'))
            {
                return false;
            }

            previous = character;
        }

        return true;
    }
}
