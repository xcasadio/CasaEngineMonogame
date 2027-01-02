using System.Text.RegularExpressions;
using CasaEngine.Framework.Configuration;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// What a published game holds, written in one place: never a secret, never a source; otherwise what the engine reads,
/// what the catalogue names and what <c>publish.json</c> includes. Paths are relative to the project folder, with
/// <c>/</c>; nothing here depends on the case.
/// </summary>
internal sealed class PublishExclusions
{
    public const string PluginManifestPattern = "*.casaplugin";
    public const string EffectSourceExtension = ".fx";

    private static readonly HashSet<string> Folders = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "node_modules" };

    private static readonly HashSet<string> ToolFolders = new(StringComparer.OrdinalIgnoreCase) { ".git", ".vs", ".casaeditor" };

    // Sources of effects, material graphs, scripts, Tiled and Yarn, then tooling. No loader of the runtime reads one of them but .fx, and a
    // published game gets that one compiled.
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        EffectSourceExtension, Constants.FileNameExtensions.MaterialGraph, ".fxh", ".cs", ".csproj", ".props", ".targets", ".sln", ".tmj", ".tsx", ".yarn",
        ".pdb", ".md", ".ps1", ".sh", ".py",
    };

    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "ImportSources.json", PublishSettings.FileName,
    };

    // The formats of the engine, what its loaders read, and what is read beside such a file (screen source, glTF buffer,
    // font, compiled effect). Anything else is published only if the catalogue or 'Include' names it.
    private static readonly HashSet<string> EngineExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.FileNameExtensions.Entity, Constants.FileNameExtensions.World, Constants.FileNameExtensions.PlayerStartupSettings,
        Constants.FileNameExtensions.GameplayMode, Constants.FileNameExtensions.ButtonsMapping,
        Constants.FileNameExtensions.Texture, Constants.FileNameExtensions.Sprite, Constants.FileNameExtensions.Animation2d,
        Constants.FileNameExtensions.TileMap, Constants.FileNameExtensions.TileSet, Constants.FileNameExtensions.UIScreen,
        Constants.FileNameExtensions.Model, Constants.FileNameExtensions.StaticModel, Constants.FileNameExtensions.Skeleton,
        Constants.FileNameExtensions.SkeletonAnimation, Constants.FileNameExtensions.RetargetProfile,
        Constants.FileNameExtensions.Material, Constants.FileNameExtensions.MaterialDefinition, Constants.FileNameExtensions.Environment, Constants.FileNameExtensions.Shader,
        Constants.FileNameExtensions.Particle, Constants.FileNameExtensions.VisualEffect, Constants.FileNameExtensions.Cutscene,
        Constants.FileNameExtensions.Dialogue, Constants.FileNameExtensions.Sound, Constants.FileNameExtensions.AudioMixer,
        Constants.FileNameExtensions.MdecVideo, Constants.FileNameExtensions.CameraTrack,
        Constants.FileNameExtensions.CollisionMesh, Constants.FileNameExtensions.Spline, Constants.FileNameExtensions.Plugin,
        Constants.FileNameExtensions.TextureFlipbooks,
        ".png", ".gif", ".jpg", ".jpeg", ".bmp", ".tga", ".dds", ".hdr", ".wav", ".ogg", ".cur", ".gltf", ".glb", ".bin",
        ".fnt", ".ttf", ".otf", ".xaml", ".mgfxc",
    };

    private static readonly HashSet<string> SecretExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".env", ".key", ".pem", ".pfx", ".p12", ".snk", ".ppk", ".keystore", ".jks", ".kdbx", ".user",
        ".publishsettings", ".pubxml",
    };

    private static readonly HashSet<string> SecretNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id_rsa", "id_dsa", "id_ecdsa", "id_ed25519", ".npmrc", ".netrc", ".pypirc", ".git-credentials", "NuGet.config",
        "launchSettings.json", "secrets.json", "credentials.json",
    };

    private readonly List<Regex> _patterns;
    private readonly List<Regex> _included;
    private readonly List<string> _includeTexts;
    private readonly string? _icon;

    public PublishExclusions(IEnumerable<string> patterns, IEnumerable<string> included, string? relativeIconPath)
    {
        _patterns = patterns.Select(ToRegex).ToList();
        _includeTexts = included.ToList();
        _included = _includeTexts.Select(ToRegex).ToList();
        _icon = relativeIconPath;
    }

    internal static IReadOnlyCollection<string> ExcludedExtensions => Extensions;

    /// <summary>The types the engine reads; the dependency index must declare how it reads each one.</summary>
    internal static IReadOnlyCollection<string> ReadExtensions => EngineExtensions;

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

    /// <summary>
    /// A folder left out for its name that may hold what the author means to ship: not the build output of a C# project,
    /// and not the state of a tool.
    /// </summary>
    public static bool IsUnreadFolder(string name, DirectoryInfo parent)
    {
        if (ToolFolders.Contains(name))
        {
            return false;
        }

        var isBuildOutput = string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "obj", StringComparison.OrdinalIgnoreCase);
        return isBuildOutput ? !parent.EnumerateFiles("*.csproj").Any() : name.StartsWith('.') || Folders.Contains(name);
    }

    /// <summary>A file that usually holds a key, a password or the settings of a machine.</summary>
    public static bool IsSecret(string relativePath)
    {
        var name = Path.GetFileName(relativePath);
        var isJson = name.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        return SecretExtensions.Contains(Path.GetExtension(name))
            || SecretNames.Contains(name)
            || name.StartsWith(".env", StringComparison.OrdinalIgnoreCase)
            || isJson && (name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)
                          || name.StartsWith("client_secret", StringComparison.OrdinalIgnoreCase)
                          || name.StartsWith("service-account", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A file published although the catalogue does not name it.</summary>
    public bool IsTakenUncatalogued(string relativePath)
    {
        return EngineExtensions.Contains(Path.GetExtension(relativePath))
            || _included.Exists(pattern => pattern.IsMatch(relativePath));
    }

    /// <summary>
    /// For each <c>Include</c> pattern: the files it names that are left out all the same, or, when it names none at all,
    /// the pattern. A secret has its own warning. A folder nothing is taken from is named once when a pattern matches
    /// something in it.
    /// </summary>
    public IReadOnlyList<string> IncludeWarnings(
        IReadOnlyList<string> published, IReadOnlyList<string> leftOut,
        IEnumerable<(string Folder, IEnumerable<string> Files)> unread)
    {
        var folders = unread.ToList();
        var warnings = new List<string>();
        foreach (var (text, pattern) in _includeTexts.Zip(_included))
        {
            var refused = leftOut.Where(file => !file.EndsWith('/') && pattern.IsMatch(file)).Order(StringComparer.Ordinal).ToList();
            warnings.AddRange(refused.Select(file =>
                $"Not published although 'Include' names it (a source, an editing file, or 'Exclude' names it too): {file}"));
            var unreadMatches = folders
                .Where(folder => folder.Files.Any(file => pattern.IsMatch(file) && !IsMatchedByPattern(file)))
                .Select(folder =>
                    $"Not published although 'Include' matches files in it (nothing is taken from bin, obj, node_modules or a folder whose name starts with a dot): {folder.Folder}")
                .ToList();
            warnings.AddRange(unreadMatches);
            if (refused.Count == 0 && unreadMatches.Count == 0 && !published.Any(pattern.IsMatch))
            {
                warnings.Add(
                    $"The 'Include' pattern '{text}' publishes nothing: check its spelling. Nothing is taken from bin, obj, node_modules or a folder whose name starts with a dot.");
            }
        }

        return warnings.Distinct().ToList();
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
    internal static Regex ToRegex(string pattern)
    {
        var expression = Regex.Escape(pattern.Replace('\\', '/'))
            .Replace(@"\*\*/", "(.*/)?")
            .Replace(@"\*\*", ".*")
            .Replace(@"\*", "[^/]*")
            .Replace(@"\?", "[^/]");
        return new Regex($@"\A{expression}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
