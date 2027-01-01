using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// What a publication takes from a project, decided without writing anything. Paths are relative to the project folder,
/// with <c>/</c>; an excluded folder is listed once, with a trailing <c>/</c>. Every list is in ordinal order.
/// </summary>
public sealed class PublishPlan
{
    public const string CatalogueFileName = "AssetInfos.json";

    public required string ProjectFile { get; init; }
    public required string ProjectFolder { get; init; }
    public required PublishSettings Settings { get; init; }

    /// <summary>Files copied under <c>Game/</c> as they are.</summary>
    public required IReadOnlyList<string> Files { get; init; }

    public required IReadOnlyList<string> Excluded { get; init; }

    /// <summary>Files left out because they usually hold a key, a password or the settings of a machine.</summary>
    public required IReadOnlyList<string> Secrets { get; init; }

    /// <summary>
    /// Files left out because the engine does not read their type and neither the catalogue nor <c>Include</c> names them.
    /// </summary>
    public required IReadOnlyList<string> Unknown { get; init; }

    /// <summary>Catalogued <c>.fx</c> sources: published compiled, with the same id and name.</summary>
    public required IReadOnlyList<string> Effects { get; init; }

    /// <summary>Catalogue files left out of the published catalogue.</summary>
    public required IReadOnlyList<string> RemovedAssets { get; init; }

    /// <summary>What <c>Include</c> asks for and the publication does not do, one sentence each.</summary>
    public required IReadOnlyList<string> IncludeWarnings { get; init; }

    /// <summary>Folders of the project that are junctions or symbolic links: they are not followed.</summary>
    public required IReadOnlyList<string> Links { get; init; }

    /// <summary>Published files the catalogue does not name.</summary>
    public required IReadOnlyList<string> Unlisted { get; init; }

    /// <summary>Catalogue files that do not exist.</summary>
    public required IReadOnlyList<string> Missing { get; init; }

    /// <summary>
    /// Fields of the project file whose name says they hold a key or a password, as paths; never their value.
    /// </summary>
    public IReadOnlyList<string> SecretFields { get; init; } = [];

    /// <exception cref="PublishException">The project or its publication settings cannot be used.</exception>
    public static PublishPlan Create(string projectFile)
    {
        projectFile = Path.GetFullPath(projectFile);
        var projectName = ProjectSettingsHelper.ReadProjectName(projectFile)
            ?? throw new PublishException($"'{projectFile}' is not a project file: it cannot be read or has no ProjectName.");
        var folder = Path.GetDirectoryName(projectFile)!;
        var settings = PublishSettings.Read(folder, projectName);
        var icon = settings.IconPath == null ? null : ToRelative(folder, settings.IconPath);
        var exclusions = new PublishExclusions(settings.Exclude, settings.Include, icon);

        var files = new List<string>();
        var excluded = new List<string>();
        var secrets = new List<string>();
        var links = new List<string>();
        // Where a wide 'Include' may name files the author wants and does not get.
        var unread = new List<string>();
        Walk(new DirectoryInfo(folder), string.Empty, parentName: string.Empty, parentIsPlugin: false, grandParentIsPlugin: false);

        var projectFileName = Path.GetFileName(projectFile);
        files.RemoveAll(file => string.Equals(file, projectFileName, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(file, CatalogueFileName, StringComparison.OrdinalIgnoreCase));

        var inCatalogue = ReadCatalogueFiles(folder).ToList();
        var catalogued = inCatalogue.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = files.Where(file => !catalogued.Contains(file) && !exclusions.IsTakenUncatalogued(file)).ToList();
        excluded.AddRange(unknown);
        files.RemoveAll(unknown.Contains);

        var published = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var effects = new List<string>();
        var removed = new List<string>();
        var missing = new List<string>();
        foreach (var asset in inCatalogue)
        {
            var path = Path.GetFullPath(Path.Combine(folder, asset));
            if (links.Find(link => asset.StartsWith(link, StringComparison.OrdinalIgnoreCase)) is { } through)
            {
                throw new PublishException(
                    $"The catalogue names '{asset}', which is behind the link '{through}': a publication does not follow links. Replace the link by a folder of the project.");
            }

            if (!File.Exists(path))
            {
                missing.Add(asset);
            }
            else if (!path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new PublishException($"The catalogue names '{asset}', which is outside the project folder.");
            }
            else if (published.Contains(asset))
            {
                continue;
            }
            else if (IsEffectToCompile(asset, excluded, exclusions))
            {
                effects.Add(asset);
            }
            else
            {
                removed.Add(asset);
            }
        }

        return new PublishPlan
        {
            ProjectFile = projectFile,
            ProjectFolder = folder,
            Settings = settings,
            Files = Sorted(files),
            Excluded = Sorted(excluded),
            Secrets = Sorted(secrets),
            Unknown = Sorted(unknown),
            Links = Sorted(links),
            IncludeWarnings = exclusions.IncludeWarnings(files.Concat(effects).ToList(), excluded.Except(secrets).ToList(),
                Sorted(unread).Select(relative => (relative, FilesOf(folder, relative)))),
            Effects = Sorted(effects),
            RemovedAssets = Sorted(removed),
            Unlisted = Sorted(files.Where(file => !catalogued.Contains(file))),
            Missing = Sorted(missing),
            SecretFields = ProjectSecrets.Find(projectFile),
        };

        void Walk(DirectoryInfo directory, string prefix, string parentName, bool parentIsPlugin, bool grandParentIsPlugin)
        {
            var isPlugin = directory.EnumerateFiles(PublishExclusions.PluginManifestPattern).Any();
            foreach (var file in directory.EnumerateFiles())
            {
                var relative = prefix + file.Name;
                if (PublishExclusions.IsSecret(relative))
                {
                    secrets.Add(relative);
                    excluded.Add(relative);
                }
                else
                {
                    (exclusions.IsExcludedFile(relative) ? excluded : files).Add(relative);
                }
            }

            foreach (var child in directory.EnumerateDirectories())
            {
                var relative = prefix + child.Name + "/";
                // A link could lead back into the project, or out of it. A cloud placeholder is not one.
                if (child.LinkTarget != null)
                {
                    links.Add(relative);
                    excluded.Add(relative);
                }
                else if (PublishExclusions.IsExcludedFolder(child.Name, isPlugin, directory.Name, parentIsPlugin))
                {
                    excluded.Add(relative);
                    if (PublishExclusions.IsUnreadFolder(child.Name, directory))
                    {
                        unread.Add(relative);
                    }
                }
                else
                {
                    Walk(child, relative, directory.Name, isPlugin, parentIsPlugin);
                }
            }
        }
    }

    // Read only when an 'Include' asks; links are not followed.
    private static IEnumerable<string> FilesOf(string projectFolder, string relativeFolder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return Directory.EnumerateFiles(Path.Combine(projectFolder, relativeFolder), "*", options)
            .Select(file => ToRelative(projectFolder, file));
    }

    // A catalogued effect source is compiled, unless the author excluded it or it lies in a folder nothing is taken from.
    private static bool IsEffectToCompile(string asset, List<string> excluded, PublishExclusions exclusions)
    {
        return asset.EndsWith(PublishExclusions.EffectSourceExtension, StringComparison.OrdinalIgnoreCase)
            && !exclusions.IsMatchedByPattern(asset)
            && !excluded.Exists(entry => entry.EndsWith('/') && asset.StartsWith(entry, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> ReadCatalogueFiles(string projectFolder)
    {
        var path = Path.Combine(projectFolder, CatalogueFileName);
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var entries = JsonHelper.ParseObject(File.ReadAllText(path))["asset_infos"] as JArray
                ?? throw new PublishException($"{CatalogueFileName} has no 'asset_infos' array.");
            if (entries.Any(entry => entry is not JObject document
                                     || document["file_name"] is { Type: not (JTokenType.String or JTokenType.Null) }))
            {
                throw new PublishException($"{CatalogueFileName} has an entry that is not an asset with a file name.");
            }

            return entries
                .Select(entry => ((string?)entry["file_name"])?.Replace('\\', '/'))
                .Where(file => !string.IsNullOrWhiteSpace(file))
                .Select(file => file!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (JsonException exception)
        {
            throw new PublishException($"{CatalogueFileName} cannot be read: {exception.Message}", exception);
        }
    }

    private static string ToRelative(string folder, string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');

    private static IReadOnlyList<string> Sorted(IEnumerable<string> values) => values.Order(StringComparer.Ordinal).ToList();
}
