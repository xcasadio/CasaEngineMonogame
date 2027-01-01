using CasaEngine.Framework.Assets;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>
/// The dependency search of the open project, away from the thread of the caller. The index is kept while the project stays
/// the same, so a later search reads only what changed.
/// </summary>
public sealed class AssetDependencySearch
{
    private readonly Func<string?> _projectFile;
    private AssetDependencyIndex? _index;
    private string? _indexed;

    /// <param name="projectFile">The project file open now, or null.</param>
    public AssetDependencySearch(Func<string?> projectFile)
    {
        _projectFile = projectFile;
    }

    /// <summary>
    /// Call it from the thread that owns the catalogue: the catalogue is copied before the search starts. Null when no
    /// project is open.
    /// </summary>
    public (Task<AssetDependencyGraph> Graph, string ProjectFolder)? Start()
    {
        var projectFile = _projectFile();
        if (string.IsNullOrEmpty(projectFile))
        {
            return null;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(projectFile))!;
        if (!string.Equals(folder, _indexed, StringComparison.OrdinalIgnoreCase))
        {
            _index = new AssetDependencyIndex(folder);
            _indexed = folder;
        }

        var index = _index!;
        var catalogue = AssetCatalog.AssetInfos
            .Select(asset => new AssetDependencyAsset(asset.Id, asset.Name, asset.FileName))
            .ToList();
        return (Task.Run(() => index.Compute(catalogue, AssetDependencyProject.ReadAssemblies(projectFile))), folder);
    }
}
