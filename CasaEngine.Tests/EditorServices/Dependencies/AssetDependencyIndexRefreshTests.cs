using CasaEngine.EditorServices.Dependencies;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Dependencies;

public sealed class AssetDependencyIndexRefreshTests : IDisposable
{
    private readonly DependencyProject _project = new();
    private readonly AssetDependencyIndex _index;
    private readonly AssetDependencyAsset _coin;

    public AssetDependencyIndexRefreshTests()
    {
        _index = new AssetDependencyIndex(_project.Root);
        _coin = _project.Asset("Images/coin.sprite", "{}");
        _project.Write("Main.world", """{ "sprite": "coin" }""");
        _project.Write("Other.world", "{}");
        Compute();
    }

    public void Dispose() => _project.Dispose();

    private AssetDependencyGraph Compute() => _index.Compute(_project.Catalogue, []);

    private string[] Users(AssetDependencyGraph graph) => graph.UsersOf(_coin.Id).Select(user => user.Path).ToArray();

    [Fact]
    public void Nothing_is_read_again_when_nothing_changed()
    {
        var read = _index.FilesRead;

        var graph = Compute();

        Assert.Equal(read, _index.FilesRead);
        Assert.Equal(["Main.world"], Users(graph));
    }

    [Fact]
    public void Only_a_changed_file_is_read_again()
    {
        var read = _index.FilesRead;
        _project.Write("Other.world", """{ "sprite": "coin" }""");

        var graph = Compute();

        Assert.Equal(read + 1, _index.FilesRead);
        Assert.Equal(["Main.world", "Other.world"], Users(graph));
    }

    [Fact]
    public void A_file_of_the_same_size_written_later_is_read_again()
    {
        var path = _project.Write("Main.world", """{ "sprite": "gold" }""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        Assert.Empty(Users(Compute()));
    }

    [Fact]
    public void An_added_file_is_read_and_a_removed_one_is_forgotten()
    {
        _project.Write("New.world", """{ "sprite": "coin" }""");
        File.Delete(Path.Combine(_project.Root, "Main.world"));

        Assert.Equal(["New.world"], Users(Compute()));
    }

    [Fact]
    public void A_catalogue_change_needs_no_file_to_be_read_again()
    {
        var read = _index.FilesRead;
        _project.Catalogue[0] = _coin with { Name = "gold", FileName = "Images\\gold.sprite" };

        Assert.Empty(Users(Compute()));
        Assert.Equal(read, _index.FilesRead);
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_named_and_tried_again()
    {
        var path = _project.Write("Locked.world", """{ "sprite": "coin" }""");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var graph = Compute();

            Assert.Equal(["Locked.world"], graph.UnreadableFiles);
            Assert.Equal(["Main.world"], Users(graph));
        }

        var after = Compute();

        Assert.Empty(after.UnreadableFiles);
        Assert.Equal(["Locked.world", "Main.world"], Users(after));
    }
}
