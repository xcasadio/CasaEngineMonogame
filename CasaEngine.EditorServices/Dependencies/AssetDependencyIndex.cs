using CasaEngine.EditorServices.Publishing;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>
/// Finds which files of a project cite which assets, by looking for the ids, names and file names of the catalogue in
/// every text file and assembly, without knowing their formats (ADR-0603). In doubt a link is added: an extra link shows
/// a name too many, a missing one may let a used asset be deleted. Nothing is written.
/// </summary>
public sealed class AssetDependencyIndex
{
    private const int ParallelReads = 8;

    // Files that name assets without using them: the catalogue itself and the settings of the editor.
    private static readonly string[] IgnoredRootFiles = [PublishPlan.CatalogueFileName, PublishSettings.FileName];
    private const string ImportSourcesFileName = "ImportSources.json";
    private const string EditorStateSuffix = ".editor.json";

    private readonly string _folder;
    private readonly Func<string, IReadOnlyList<string>>? _effectSources;

    // What each file said, as long as its size and its date do not change. A computation at a time.
    private readonly Dictionary<string, Scan> _scans = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _computing = new();
    private int _filesRead;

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

    /// <summary>How many files have been read since the index was created.</summary>
    internal int FilesRead => _filesRead;

    /// <summary>
    /// Reads the files that are new or whose size or date changed since the last call, and links them all to the catalogue.
    /// It can be long on a large project: call it away from the thread of the interface.
    /// </summary>
    /// <param name="catalogue">A copy of the catalogue.</param>
    /// <param name="assemblies">The scripts and plugin assemblies; one that does not exist is ignored.</param>
    public AssetDependencyGraph Compute(
        IReadOnlyCollection<AssetDependencyAsset> catalogue, IEnumerable<string> assemblies,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(assemblies);

        lock (_computing)
        {
            var unreadable = new List<string>();
            var found = new List<Source>();
            Walk(new DirectoryInfo(_folder), string.Empty, found, unreadable);
            var files = found.ConvertAll(source => source.Name);
            var lookup = new Lookup(catalogue, files);

            foreach (var assembly in assemblies.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var file = new FileInfo(assembly);
                if (file.Exists)
                {
                    found.Add(new Source(assembly, file, IsAssembly: true));
                }
            }

            var citations = ReadChanged(found, unreadable, cancellation);

            var nodes = new Dictionary<string, AssetDependencyGraph.Node>(StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < found.Count; index++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (citations[index] is { } said)
                {
                    var node = new AssetDependencyGraph.Node(found[index].Name, found[index].IsAssembly);
                    lookup.Link(node, said);
                    AddEffectSources(lookup, node);
                    nodes[node.Path] = node;
                }
            }

            unreadable.Sort(StringComparer.Ordinal);
            return new AssetDependencyGraph(nodes, lookup.Assets, unreadable);
        }
    }

    // What each source says, in their order; null for one that cannot be read, which is tried again the next time.
    private AssetFileCitations?[] ReadChanged(List<Source> sources, List<string> unreadable, CancellationToken cancellation)
    {
        var citations = new AssetFileCitations?[sources.Count];
        var changed = new List<int>();
        for (var index = 0; index < sources.Count; index++)
        {
            var source = sources[index];
            if (_scans.TryGetValue(source.File.FullName, out var scan)
                && scan.Length == source.File.Length && scan.Written == source.File.LastWriteTimeUtc)
            {
                citations[index] = scan.Citations;
            }
            else
            {
                changed.Add(index);
            }
        }

        var options = new ParallelOptions { CancellationToken = cancellation, MaxDegreeOfParallelism = ParallelReads };
        Parallel.ForEach(changed, options, index =>
        {
            var source = sources[index];
            try
            {
                citations[index] = source.IsAssembly
                    ? AssetFileCitations.ReadAssembly(source.File.FullName)
                    : AssetFileCitations.ReadFile(source.File.FullName);
                Interlocked.Increment(ref _filesRead);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                citations[index] = null;
            }
        });

        var present = new HashSet<string>(sources.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            present.Add(source.File.FullName);
        }

        foreach (var gone in _scans.Keys.Where(path => !present.Contains(path)).ToList())
        {
            _scans.Remove(gone);
        }

        foreach (var index in changed)
        {
            var source = sources[index];
            if (citations[index] is { } said)
            {
                _scans[source.File.FullName] = new Scan(source.File.Length, source.File.LastWriteTimeUtc, said);
            }
            else
            {
                _scans.Remove(source.File.FullName);
                unreadable.Add(source.Name);
            }
        }

        return citations;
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

    private static void Walk(DirectoryInfo directory, string prefix, List<Source> files, List<string> unreadable)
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
                files.Add(new Source(prefix + file.Name, file, IsAssembly: false));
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

    // A file or an assembly, with its size and date as they were listed.
    private sealed record Source(string Name, FileInfo File, bool IsAssembly);

    private sealed record Scan(long Length, DateTime Written, AssetFileCitations Citations);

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
