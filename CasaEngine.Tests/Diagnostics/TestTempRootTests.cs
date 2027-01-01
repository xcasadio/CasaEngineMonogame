using Xunit;

namespace CasaEngine.Tests.Diagnostics;

public sealed class TestTempRootTests : IDisposable
{
    private readonly string _base = Directory.CreateTempSubdirectory("temp-root-tests-").FullName;

    public void Dispose() => Directory.Delete(_base, recursive: true);

    [Fact]
    public void TheTemporaryFolderOfTheRun_IsTheOneOfTheProcess()
    {
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(TestTempRoot.Directory),
            Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        Assert.Equal(TestTempRoot.Directory, Environment.GetEnvironmentVariable("TEMP"));
        Assert.StartsWith(Environment.ProcessId + "-", Path.GetFileName(TestTempRoot.Directory));
        Assert.Equal("casa-test-run", Path.GetFileName(Path.GetDirectoryName(TestTempRoot.Directory)));
    }

    [Fact]
    public void Purge_RemovesTheOldFolders_ReadOnlyFilesIncluded_AndKeepsTheRest()
    {
        DirectoryInfo old = Directory.CreateDirectory(Path.Combine(_base, "old"));
        string readOnly = Path.Combine(old.CreateSubdirectory("inner").FullName, "read-only.txt");
        File.WriteAllText(readOnly, "x");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        old.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);
        DirectoryInfo recent = Directory.CreateDirectory(Path.Combine(_base, "recent"));
        string looseFile = Path.Combine(_base, "loose.txt");
        File.WriteAllText(looseFile, "x");

        TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2));

        Assert.False(Directory.Exists(old.FullName));
        Assert.True(Directory.Exists(recent.FullName));
        Assert.True(File.Exists(looseFile));
    }

    [Fact]
    public void Purge_LeavesAFileStillOpen_AndRemovesItsNeighbours()
    {
        DirectoryInfo old = Directory.CreateDirectory(Path.Combine(_base, "old"));
        string held = Path.Combine(old.FullName, "held.bin");
        string free = Path.Combine(old.FullName, "free.bin");
        File.WriteAllText(free, "x");
        old.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);

        using (new FileStream(held, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2));

            Assert.True(File.Exists(held));
            Assert.False(File.Exists(free));
        }
    }
}
