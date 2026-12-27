using CasaEngine.Editor.ProjectLauncher;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class RecentProjectsStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("casa-recent-").FullName;
    private readonly List<string> _warnings = new();

    private string UserFile => Path.Combine(_root, "user", RecentProjectsStore.FileName);

    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void TheListIsTheSameFromTwoCurrentFolders()
    {
        Store("first").Save(new[] { "a.json", "b.json" });

        Assert.Equal(new[] { "a.json", "b.json" }, Store("second").Load());
        Assert.Empty(_warnings);
    }

    [Fact]
    public void TheFileOfTheCurrentFolderIsTakenOverAndKept()
    {
        var previous = Previous("first");
        Directory.CreateDirectory(Path.GetDirectoryName(previous));
        File.WriteAllText(previous, "[\"old.json\"]");

        Assert.Equal(new[] { "old.json" }, Store("first").Load());

        Assert.True(File.Exists(previous));
        Assert.Equal(new[] { "old.json" }, Store("second").Load());
    }

    [Fact]
    public void AFailedWriteIsReported()
    {
        Directory.CreateDirectory(UserFile);

        Store("first").Save(new[] { "a.json" });

        var warning = Assert.Single(_warnings);
        Assert.Contains(UserFile, warning);
    }

    [Fact]
    public void AnUnreadableFileIsReported()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(UserFile));
        File.WriteAllText(UserFile, "{ not a list");

        Assert.Empty(Store("first").Load());

        Assert.Contains(UserFile, Assert.Single(_warnings));
    }

    private string Previous(string currentFolder) => Path.Combine(_root, currentFolder, RecentProjectsStore.FileName);

    private RecentProjectsStore Store(string currentFolder) => new(UserFile, Previous(currentFolder), _warnings.Add);
}
