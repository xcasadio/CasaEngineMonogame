using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Dependencies;
using CasaEngine.Tests.EditorServices.Dependencies;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public sealed class AssetUsersLookupTests : IDisposable
{
    private readonly DependencyProject _project = new();
    private readonly TaskCompletionSource<AssetDependencyGraph> _search = new();
    private readonly List<string> _written = [];
    private readonly AssetUsersLookup _lookup;

    public AssetUsersLookupTests()
    {
        _project.Asset("Sprites/hero.sprite");
        _lookup = new AssetUsersLookup(_written.Add);
        _lookup.Find(_search.Task, _project.Root, Path.Combine(_project.Root, "Sprites", "hero.sprite"), []);
    }

    public void Dispose() => _project.Dispose();

    [Fact]
    public void TheResultIsWrittenOnce_WhenTheSearchEnds()
    {
        _lookup.Update();
        Assert.Equal("[Find Users] Looking for the files that use Sprites/hero.sprite...", Assert.Single(_written));

        _search.SetResult(_project.Compute());
        _lookup.Update();
        _lookup.Update();

        Assert.Equal(2, _written.Count);
        Assert.Equal("[Find Users] Sprites/hero.sprite: no user found.", _written[1]);
    }

    [Fact]
    public void ASearchThatFails_IsWritten()
    {
        _search.SetException(new IOException("disk gone"));

        _lookup.Update();

        Assert.Equal("[Find Users] Sprites/hero.sprite could not be searched: disk gone", _written[^1]);
    }
}
