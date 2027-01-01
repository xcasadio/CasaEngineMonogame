namespace CasaEngine.EditorServices.Dependencies;

/// <summary>An entry of the catalogue, as the index needs it.</summary>
public sealed record AssetDependencyAsset(Guid Id, string Name, string FileName);

/// <summary>By a name or a file name, which may be chance; or by the id, which is not.</summary>
public enum AssetCitationKind
{
    Probable,
    Certain,
}

/// <param name="Path">Relative to the project folder with <c>/</c>; the full path for an assembly.</param>
public sealed record AssetUser(string Path, AssetCitationKind Kind, bool IsAssembly);

/// <summary>Who cites what in a project, at the time it was computed. Immutable.</summary>
public sealed class AssetDependencyGraph
{
    private readonly IReadOnlyDictionary<string, Node> _nodes;
    private readonly IReadOnlyDictionary<Guid, AssetDependencyAsset> _assets;
    private readonly Dictionary<Guid, List<Node>> _citing = new();
    private readonly Dictionary<string, List<Node>> _citingFiles = new(StringComparer.OrdinalIgnoreCase);

    internal sealed class Node(string path, bool isAssembly)
    {
        public string Path { get; } = path;
        public bool IsAssembly { get; } = isAssembly;
        public Dictionary<Guid, AssetCitationKind> Assets { get; } = new();

        /// <summary>The files of the project cited by their path.</summary>
        public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    // Files read with another one, on whose behalf they cite: the user of an asset is the file they belong to.
    private static readonly string[] CompanionExtensions = [".xaml", ".fxh"];

    internal AssetDependencyGraph(
        IReadOnlyDictionary<string, Node> nodes, IReadOnlyDictionary<Guid, AssetDependencyAsset> assets,
        IReadOnlyList<string> unreadableFiles)
    {
        _nodes = nodes;
        _assets = assets;
        UnreadableFiles = unreadableFiles;
        foreach (var node in nodes.Values)
        {
            foreach (var id in node.Assets.Keys)
            {
                Add(_citing, id, node);
            }

            foreach (var file in node.Files)
            {
                Add(_citingFiles, file, node);
            }
        }

        static void Add<TKey>(Dictionary<TKey, List<Node>> index, TKey key, Node node) where TKey : notnull
        {
            if (!index.TryGetValue(key, out var list))
            {
                index.Add(key, list = []);
            }

            list.Add(node);
        }
    }

    public IReadOnlyCollection<AssetDependencyAsset> Assets => (IReadOnlyCollection<AssetDependencyAsset>)_assets.Values;

    /// <summary>The project files that were read, as in <see cref="AssetUser.Path"/>.</summary>
    public IEnumerable<string> Files => _nodes.Values.Where(node => !node.IsAssembly).Select(node => node.Path);

    /// <summary>What the search could not read: it is then incomplete.</summary>
    public IReadOnlyList<string> UnreadableFiles { get; }

    /// <summary>The files and assemblies that cite <paramref name="assetId"/>, the certain ones first, then by path.</summary>
    public IReadOnlyList<AssetUser> UsersOf(Guid assetId)
    {
        var users = new Dictionary<string, AssetUser>(StringComparer.OrdinalIgnoreCase);
        var self = _assets.TryGetValue(assetId, out var asset) ? AssetFileCitations.Normalize(asset.FileName) : null;
        if (_citing.TryGetValue(assetId, out var nodes))
        {
            foreach (var node in nodes)
            {
                Report(node, node.Assets[assetId], new HashSet<Node>());
            }
        }

        return users.Values
            .OrderByDescending(user => user.Kind)
            .ThenBy(user => user.Path, StringComparer.Ordinal)
            .ToList();

        void Report(Node node, AssetCitationKind kind, HashSet<Node> seen)
        {
            if (!seen.Add(node))
            {
                return;
            }

            if (CompanionExtensions.Contains(System.IO.Path.GetExtension(node.Path), StringComparer.OrdinalIgnoreCase)
                && _citingFiles.TryGetValue(node.Path, out var owners))
            {
                foreach (var owner in owners)
                {
                    Report(owner, kind, seen);
                }
            }
            else if (!string.Equals(node.Path, self, StringComparison.OrdinalIgnoreCase)
                     && (!users.TryGetValue(node.Path, out var known) || known.Kind < kind))
            {
                users[node.Path] = new AssetUser(node.Path, kind, node.IsAssembly);
            }
        }
    }

    /// <summary>The files that cite the project file <paramref name="path"/> by its path.</summary>
    public IReadOnlyList<AssetUser> UsersOfFile(string path)
    {
        return _citingFiles.TryGetValue(path, out var nodes)
            ? nodes.Select(node => new AssetUser(node.Path, AssetCitationKind.Probable, node.IsAssembly))
                .OrderBy(user => user.Path, StringComparer.Ordinal).ToList()
            : [];
    }

    /// <summary>
    /// The assets that can be reached from <paramref name="rootFiles"/> (paths as in <see cref="AssetUser.Path"/>) and from
    /// <paramref name="rootAssets"/>, following the citations.
    /// </summary>
    public IReadOnlySet<Guid> Reached(IEnumerable<string> rootFiles, IEnumerable<Guid>? rootAssets = null)
    {
        var reached = new HashSet<Guid>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>(rootFiles);
        foreach (var id in rootAssets ?? [])
        {
            Reach(id);
        }

        while (pending.TryPop(out var path))
        {
            if (!visited.Add(path) || !_nodes.TryGetValue(path, out var node))
            {
                continue;
            }

            foreach (var id in node.Assets.Keys)
            {
                Reach(id);
            }

            foreach (var file in node.Files)
            {
                pending.Push(file);
            }
        }

        return reached;

        void Reach(Guid id)
        {
            if (_assets.TryGetValue(id, out var asset) && reached.Add(id))
            {
                pending.Push(AssetFileCitations.Normalize(asset.FileName));
            }
        }
    }
}
