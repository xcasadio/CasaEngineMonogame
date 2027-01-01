using System.Text.RegularExpressions;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// What a published game never holds, written in one place, and the patterns <c>publish.json</c> adds. Paths are
/// relative to the project folder, with <c>/</c>; nothing here depends on the case.
/// </summary>
internal sealed class PublishExclusions
{
    public const string PluginManifestPattern = "*.casaplugin";
    public const string EffectSourceExtension = ".fx";

    private static readonly HashSet<string> Folders = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj" };

    // Sources of effects, scripts, Tiled and Yarn, then tooling. No loader of the runtime reads one of them but .fx, and a
    // published game gets that one compiled.
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        EffectSourceExtension, ".fxh", ".cs", ".csproj", ".props", ".targets", ".sln", ".tmj", ".tsx", ".yarn",
        ".pdb", ".md", ".ps1", ".sh", ".py",
    };

    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "ImportSources.json", PublishSettings.FileName,
    };

    private readonly List<Regex> _patterns;
    private readonly string? _icon;

    public PublishExclusions(IEnumerable<string> patterns, string? relativeIconPath)
    {
        _patterns = patterns.Select(ToRegex).ToList();
        _icon = relativeIconPath;
    }

    internal static IReadOnlyCollection<string> ExcludedExtensions => Extensions;

    /// <summary>A folder nothing is taken from: hidden, build output, or the parts of a plugin a game does not get.</summary>
    public static bool IsExcludedFolder(string name, bool parentIsPlugin, string parentName, bool grandParentIsPlugin)
    {
        return name.StartsWith('.')
            || Folders.Contains(name)
            || parentIsPlugin && string.Equals(name, "Source", StringComparison.OrdinalIgnoreCase)
            || grandParentIsPlugin
                && string.Equals(parentName, "Binaries", StringComparison.OrdinalIgnoreCase)
                && string.Equals(name, "Editor", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsMatchedByPattern(string relativePath) => _patterns.Exists(pattern => pattern.IsMatch(relativePath));

    public bool IsExcludedFile(string relativePath)
    {
        var name = Path.GetFileName(relativePath);
        return Extensions.Contains(Path.GetExtension(name))
            || Names.Contains(name)
            || name.EndsWith(".editor.json", StringComparison.OrdinalIgnoreCase)
            || SafeFileWrite.IsLeftover(name)
            || string.Equals(relativePath, _icon, StringComparison.OrdinalIgnoreCase)
            || IsMatchedByPattern(relativePath);
    }

    // ** crosses folders, * and ? stay inside one name.
    private static Regex ToRegex(string pattern)
    {
        var expression = Regex.Escape(pattern.Replace('\\', '/'))
            .Replace(@"\*\*/", "(.*/)?")
            .Replace(@"\*\*", ".*")
            .Replace(@"\*", "[^/]*")
            .Replace(@"\?", "[^/]");
        return new Regex($@"\A{expression}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
