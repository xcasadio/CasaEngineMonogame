using CasaEngine.EditorServices.Publishing;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>
/// Finds which files of a project cite which assets, by looking for the ids, names and file names of the catalogue in
/// every text file and assembly, without knowing their formats (ADR-0603). In doubt a link is added: an extra link shows
/// a name too many, a missing one may let a used asset be deleted. Nothing is written.
/// </summary>
public sealed class AssetDependencyIndex
{
    // Files that name assets without using them: the catalogue itself and the settings of the editor.
    private static readonly string[] IgnoredRootFiles = [PublishPlan.CatalogueFileName, PublishSettings.FileName];
    private const string ImportSourcesFileName = "ImportSources.json";
    private const string EditorStateSuffix = ".editor.json";

    private readonly string _folder;
    private readonly Func<string, IReadOnlyList<string>>? _effectSources;

    /// <param name="projectFolder">The folder of the project file.</param>
    /// <param name="effectSources">
    /// The sources a compiled effect was built from, by the path of its source relative to the project; the includes
    /// written in the source are read in any case.
    /// </param>
    public AssetDependencyIndex(string projectFolder, Func<string, IReadOnlyList<string>>? effectSources = null)
    {
        _folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder));
        _effectSources = effectSources;
    }

    /// <param name="catalogue">A copy of the catalogue.</param>
    /// <param name="assemblies">The scripts and plugin assemblies; one that does not exist is ignored.</param>
    public AssetDependencyGraph Compute(
        IReadOnlyCollection<AssetDependencyAsset> catalogue, IEnumerable<string> assemblies,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(assemblies);

        var files = new List<string>();
        var unreadable = new List<string>();
        Walk(new DirectoryInfo(_folder), string.Empty, files, unreadable);
        var lookup = new Lookup(catalogue, files);

        var nodes = new Dictionary<string, AssetDependencyGraph.Node>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            cancellation.ThrowIfCancellationRequested();
            if (Read(file, Path.Combine(_folder, file), unreadable, AssetFileCitations.ReadFile) is { } citations)
            {
                var node = new AssetDependencyGraph.Node(file, isAssembly: false);
                lookup.Link(node, citations);
                AddEffectSources(lookup, node);
                nodes[file] = node;
            }
        }

        foreach (var assembly in assemblies.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellation.ThrowIfCancellationRequested();
            if (File.Exists(assembly)
                && Read(assembly, assembly, unreadable, AssetFileCitations.ReadAssembly) is { } citations)
            {
                var node = new AssetDependencyGraph.Node(assembly, isAssembly: true);
                lookup.Link(node, citations);
                nodes[assembly] = node;
            }
        }

        unreadable.Sort(StringComparer.Ordinal);
        return new AssetDependencyGraph(nodes, lookup.Assets, unreadable);
    }

    private static AssetFileCitations? Read(
        string name, string path, List<string> unreadable, Func<string, AssetFileCitations> read)
    {
        try
        {
            return read(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            unreadable.Add(name);
            return null;
        }
    }

    private void AddEffectSources(Lookup lookup, AssetDependencyGraph.Node node)
    {
        if (_effectSources != null && node.Path.EndsWith(PublishExclusions.EffectSourceExtension, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var source in _effectSources(node.Path))
            {
                lookup.LinkFile(node, AssetFileCitations.Normalize(source));
            }
        }
    }

    private static void Walk(DirectoryInfo directory, string prefix, List<string> files, List<string> unreadable)
    {
        FileInfo[] found;
        DirectoryInfo[] children;
        try
        {
            found = directory.GetFiles();
            children = directory.GetDirectories();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            unreadable.Add(prefix);
            return;
        }

        foreach (var file in found)
        {
            var ignored = prefix.Length == 0 && IgnoredRootFiles.Contains(file.Name, StringComparer.OrdinalIgnoreCase)
                || string.Equals(file.Name, ImportSourcesFileName, StringComparison.OrdinalIgnoreCase)
                || file.Name.EndsWith(EditorStateSuffix, StringComparison.OrdinalIgnoreCase)
                || SafeFileWrite.IsLeftover(file.Name);
            if (!ignored)
            {
                files.Add(prefix + file.Name);
            }
        }

        foreach (var child in children)
        {
            // A link could lead out of the project, and a build output holds copies of it.
            if (child.LinkTarget == null && !PublishExclusions.IsExcludedFolder(child.Name, false, directory.Name, false))
            {
                Walk(child, prefix + child.Name + "/", files, unreadable);
            }
        }
    }

    // The catalogue by everything a file may call an asset.
    private sealed class Lookup
    {
        private readonly Dictionary<string, List<Guid>> _byText = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<Guid>> _byFile = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _files;

        public Lookup(IReadOnlyCollection<AssetDependencyAsset> catalogue, List<string> files)
        {
            _files = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            foreach (var asset in catalogue)
            {
                Assets[asset.Id] = asset;
                var file = AssetFileCitations.Normalize(asset.FileName);
                Add(_byFile, file, asset.Id);
                var leaf = file[(file.LastIndexOf('/') + 1)..];
                var extension = Path.GetExtension(leaf);
                Add(_byText, AssetFileCitations.Normalize(asset.Name), asset.Id);
                Add(_byText, file, asset.Id);
                Add(_byText, file[..^extension.Length], asset.Id);
                Add(_byText, leaf, asset.Id);
                Add(_byText, leaf[..^extension.Length], asset.Id);
            }
        }

        public Dictionary<Guid, AssetDependencyAsset> Assets { get; } = new();

        public void Link(AssetDependencyGraph.Node node, AssetFileCitations citations)
        {
            foreach (var id in citations.Ids)
            {
                Cite(node, id, AssetCitationKind.Certain);
            }

            var folder = node.IsAssembly ? string.Empty : node.Path[..(node.Path.LastIndexOf('/') + 1)];
            foreach (var text in citations.Texts)
            {
                if (_byText.TryGetValue(text, out var ids))
                {
                    foreach (var id in ids)
                    {
                        Cite(node, id, AssetCitationKind.Probable);
                    }
                }

                // A file beside the one that cites it: a screen source, a font page, a glTF buffer, an include.
                if (Neighbour(folder, text) is { } neighbour)
                {
                    LinkFile(node, neighbour);
                }
            }
        }

        public void LinkFile(AssetDependencyGraph.Node node, string path)
        {
            if (string.Equals(path, node.Path, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            node.Files.Add(path);
            if (_byFile.TryGetValue(path, out var there))
            {
                foreach (var id in there)
                {
                    Cite(node, id, AssetCitationKind.Probable);
                }
            }
        }

        private void Cite(AssetDependencyGraph.Node node, Guid id, AssetCitationKind kind)
        {
            // An asset file writes its own id and name: that is not a use.
            if (Assets.TryGetValue(id, out var asset)
                && !string.Equals(AssetFileCitations.Normalize(asset.FileName), node.Path, StringComparison.OrdinalIgnoreCase)
                && (!node.Assets.TryGetValue(id, out var known) || known < kind))
            {
                node.Assets[id] = kind;
            }
        }

        // The project file named by a text, from the folder of the citing file, or null. The text of a glTF is a URI.
        private string? Neighbour(string folder, string text)
        {
            if (!text.Contains('.'))
            {
                return null;
            }

            return Find(text) ?? (text.Contains('%') ? Find(Uri.UnescapeDataString(text)) : null);

            string? Find(string name)
            {
                var parts = new List<string>();
                foreach (var part in (folder + name).Split('/'))
                {
                    if (part == "..")
                    {
                        if (parts.Count == 0)
                        {
                            return null;
                        }

                        parts.RemoveAt(parts.Count - 1);
                    }
                    else if (part is not ("" or "."))
                    {
                        parts.Add(part);
                    }
                }

                var path = string.Join('/', parts);
                return _files.TryGetValue(path, out var existing) ? existing : null;
            }
        }

        private static void Add(Dictionary<string, List<Guid>> index, string key, Guid id)
        {
            if (key.Length == 0)
            {
                return;
            }

            if (!index.TryGetValue(key, out var ids))
            {
                index.Add(key, ids = []);
            }

            if (!ids.Contains(id))
            {
                ids.Add(id);
            }
        }
    }
}
