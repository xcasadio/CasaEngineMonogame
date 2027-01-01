using System.Text;
using CasaEngine.EditorServices.Dependencies;

namespace CasaEngine.Tests.EditorServices.Dependencies;

/// <summary>A project folder and its catalogue, written to a temporary folder.</summary>
internal sealed class DependencyProject : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("casaengine-dependencies-").FullName;

    public List<AssetDependencyAsset> Catalogue { get; } = [];

    public string Write(string relativePath, string content = "x")
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public string Write(string relativePath, byte[] content)
    {
        var path = Write(relativePath, string.Empty);
        File.WriteAllBytes(path, content);
        return path;
    }

    /// <summary>A catalogued asset; its file holds <paramref name="content"/>, or is not written when it is null.</summary>
    public AssetDependencyAsset Asset(string relativePath, string? content = "x", string? name = null)
    {
        // Not a fixed one: the tests also search the assembly that holds them.
        var id = Guid.NewGuid();
        var asset = new AssetDependencyAsset(id, name ?? Path.GetFileNameWithoutExtension(relativePath), relativePath.Replace('/', '\\'));
        Catalogue.Add(asset);
        if (content != null)
        {
            Write(relativePath, content);
        }

        return asset;
    }

    public AssetDependencyGraph Compute(params string[] assemblies) => new AssetDependencyIndex(Root).Compute(Catalogue, assemblies);

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
