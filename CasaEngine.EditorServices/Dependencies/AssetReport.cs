using CasaEngine.EditorServices.Publishing;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>
/// What is worth a look in the catalogue of a project (ADR-0603). "No user found" does not mean useless: a name built by
/// code is not seen. Every list is in ordinal order; paths use <c>/</c>.
/// </summary>
public sealed class AssetReport
{
    public required int AssetCount { get; init; }

    /// <summary>Catalogued files that do not exist: the only thing that fails <c>casa-publish report</c>.</summary>
    public required IReadOnlyList<string> Missing { get; init; }

    /// <summary>For each name of several assets: the name, the file its lookup finds and the others.</summary>
    public required IReadOnlyList<string> Duplicates { get; init; }

    /// <summary>Assets the game does not reach.</summary>
    public required IReadOnlyList<string> NoUserFound { get; init; }

    /// <summary>Reached assets whose every user names them, none writes their id.</summary>
    public required IReadOnlyList<string> FoundByNameOnly { get; init; }

    /// <summary>Patterns of <c>AlwaysInclude</c> that match no asset.</summary>
    public required IReadOnlyList<string> UnusedPatterns { get; init; }

    /// <summary>What could not be searched: the report is then incomplete.</summary>
    public required IReadOnlyList<string> Unreadable { get; init; }

    /// <summary>The assemblies that were searched, with their date, and those that are not built.</summary>
    public required IReadOnlyList<string> Assemblies { get; init; }

    public bool HasMissingFiles => Missing.Count > 0;

    /// <param name="projectFile">The project file.</param>
    /// <param name="assemblies">The assemblies to search; by default those the project names, as they were last built.</param>
    /// <param name="effectSources">See <see cref="AssetDependencyIndex"/>.</param>
    /// <exception cref="PublishException">The project, its catalogue or its publication settings cannot be read.</exception>
    public static AssetReport Create(
        string projectFile, IReadOnlyList<string>? assemblies = null,
        Func<string, IReadOnlyList<string>>? effectSources = null, CancellationToken cancellation = default)
    {
        projectFile = Path.GetFullPath(projectFile);
        if (!File.Exists(projectFile))
        {
            throw new PublishException($"The project file does not exist: {projectFile}");
        }

        var folder = Path.GetDirectoryName(projectFile)!;
        var settings = PublishSettings.Read(folder, "Game");
        var catalogue = AssetDependencyProject.ReadCatalogue(folder);
        assemblies ??= AssetDependencyProject.ReadAssemblies(projectFile);
        var graph = new AssetDependencyIndex(folder, effectSources).Compute(catalogue, assemblies, cancellation);

        var projectFileName = Path.GetFileName(projectFile);
        var rootFiles = graph.Files.Where(file => AssetDependencyProject.IsRoot(file, projectFileName))
            .Concat(assemblies.Select(Path.GetFullPath))
            .ToList();

        var rootAssets = catalogue
            .Where(asset => AssetDependencyProject.IsRoot(AssetFileCitations.Normalize(asset.FileName), projectFileName))
            .Select(asset => asset.Id)
            .ToHashSet();
        var unusedPatterns = new List<string>();
        foreach (var pattern in settings.AlwaysInclude)
        {
            var expression = PublishExclusions.ToRegex(pattern);
            var named = catalogue
                .Where(asset => expression.IsMatch(asset.Name) || expression.IsMatch(AssetFileCitations.Normalize(asset.FileName)))
                .ToList();
            rootAssets.UnionWith(named.Select(asset => asset.Id));
            if (named.Count == 0)
            {
                unusedPatterns.Add(pattern);
            }
        }

        var reached = graph.Reached(rootFiles, rootAssets);
        var missing = new List<string>();
        var noUser = new List<string>();
        var byName = new List<string>();
        foreach (var asset in catalogue)
        {
            var file = AssetFileCitations.Normalize(asset.FileName);
            if (!File.Exists(Path.Combine(folder, file)))
            {
                missing.Add($"{file} ('{asset.Name}', {asset.Id})");
            }

            if (!reached.Contains(asset.Id))
            {
                noUser.Add(file);
            }
            else if (!rootAssets.Contains(asset.Id))
            {
                var users = graph.UsersOf(asset.Id);
                if (users.Count > 0 && users.All(user => user.Kind == AssetCitationKind.Probable))
                {
                    var first = users[0].IsAssembly ? Path.GetFileName(users[0].Path) : users[0].Path;
                    byName.Add($"{file} (named by {first}{(users.Count > 1 ? $" and {users.Count - 1} more" : string.Empty)})");
                }
            }
        }

        // The name index of the catalogue tells the case apart, and keeps the last asset of a name.
        var duplicates = catalogue.GroupBy(asset => asset.Name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group =>
            {
                var files = group.Select(asset => AssetFileCitations.Normalize(asset.FileName)).ToList();
                var others = files.Take(files.Count - 1).Order(StringComparer.Ordinal);
                return $"'{group.Key}': a lookup finds {files[^1]}, not {string.Join(", ", others)}";
            });

        return new AssetReport
        {
            AssetCount = catalogue.Count,
            Missing = Sorted(missing),
            Duplicates = Sorted(duplicates),
            NoUserFound = Sorted(noUser),
            FoundByNameOnly = Sorted(byName),
            UnusedPatterns = Sorted(unusedPatterns),
            Unreadable = graph.UnreadableFiles,
            Assemblies = Sorted(assemblies.Select(Describe)),
        };
    }

    /// <summary>The report as text, one line each; an empty section is left out.</summary>
    public IReadOnlyList<string> Lines()
    {
        var lines = new List<string> { $"Asset report: {AssetCount} assets in the catalogue." };
        Section("Assemblies searched", Assemblies);
        Section("Missing files", Missing);
        Section("Names of several assets", Duplicates);
        Section("No user found (a name built by code is not seen: see AlwaysInclude)", NoUserFound);
        Section("Found by name only (a rename would break the link)", FoundByNameOnly);
        Section("AlwaysInclude patterns that match no asset", UnusedPatterns);
        Section("Not searched, the report is incomplete", Unreadable);
        return lines;

        void Section(string title, IReadOnlyList<string> entries)
        {
            if (entries.Count > 0)
            {
                lines.Add($"{title} ({entries.Count}):");
                lines.AddRange(entries.Select(entry => "  " + entry));
            }
        }
    }

    private static string Describe(string assembly)
    {
        var name = Path.GetFileName(assembly);
        return File.Exists(assembly)
            ? $"{name}, built on {File.GetLastWriteTime(assembly).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)}"
            : $"{name}: not built, its strings are not searched";
    }

    private static IReadOnlyList<string> Sorted(IEnumerable<string> values) => values.Order(StringComparer.Ordinal).ToList();
}
