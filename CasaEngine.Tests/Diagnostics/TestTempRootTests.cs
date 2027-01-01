using System.Diagnostics;
using Xunit;

namespace CasaEngine.Tests.Diagnostics;

public sealed class TestTempRootTests : IDisposable
{
    // The names the run folders have, "<pid>-<6 hex digits>", with an identifier no process holds.
    private const string LeftoverName = "2000000000-0a1b2c";
    private const string OtherLeftoverName = "2000000004-3d4e5f";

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
        DirectoryInfo old = Directory.CreateDirectory(Path.Combine(_base, LeftoverName));
        string readOnly = Path.Combine(old.CreateSubdirectory("inner").FullName, "read-only.txt");
        File.WriteAllText(readOnly, "x");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        old.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);
        DirectoryInfo recent = Directory.CreateDirectory(Path.Combine(_base, OtherLeftoverName));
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
        DirectoryInfo old = Directory.CreateDirectory(Path.Combine(_base, LeftoverName));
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

    [Theory]
    [InlineData("old")]
    [InlineData("2000000000-0a1b2")]
    [InlineData("2000000000-0a1b2c3")]
    [InlineData("2000000000-notHex")]
    [InlineData("x2000000000-0a1b2c")]
    [InlineData("-0a1b2c")]
    public void Purge_KeepsAFolderWhoseNameIsNotOneTheRunsCreate(string name)
    {
        DirectoryInfo foreign = OldFolder(_base, name);

        TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2));

        Assert.True(Directory.Exists(foreign.FullName));
    }

    [Fact]
    public void Purge_KeepsTheFolderOfAProcessStillRunning()
    {
        DirectoryInfo running = OldFolder(_base, Environment.ProcessId + "-0a1b2c");

        TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2));

        Assert.True(Directory.Exists(running.FullName));
    }

    [Fact]
    public void Purge_RemovesNothing_WhenTheBaseFolderIsAJunction()
    {
        string target = Directory.CreateDirectory(Path.Combine(_base, "target")).FullName;
        DirectoryInfo behind = OldFolder(target, LeftoverName);
        File.WriteAllText(Path.Combine(behind.FullName, "kept.txt"), "kept");
        behind.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);
        string link = Path.Combine(_base, "link");
        CreateJunction(link, target);

        try
        {
            TestTempRoot.Purge(link, DateTime.UtcNow.AddDays(-2));

            Assert.True(File.Exists(Path.Combine(behind.FullName, "kept.txt")));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public void Purge_RemovesAJunctionInsideALeftover_AndNeverFollowsIt()
    {
        string target = Directory.CreateDirectory(Path.Combine(_base, "target")).FullName;
        File.WriteAllText(Path.Combine(target, "kept.txt"), "kept");
        DirectoryInfo old = OldFolder(_base, LeftoverName);
        CreateJunction(Path.Combine(old.FullName, "direct"), target);
        CreateJunction(Path.Combine(old.CreateSubdirectory("inner").FullName, "nested"), target);
        old.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);

        TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2));

        Assert.False(Directory.Exists(old.FullName));
        Assert.True(File.Exists(Path.Combine(target, "kept.txt")));
    }

    [Fact]
    public void Purge_ThatCannotRun_SaysWhy_AndDoesNotThrow()
    {
        string target = Directory.CreateDirectory(Path.Combine(_base, "target")).FullName;
        string link = Path.Combine(_base, "link");
        CreateJunction(link, target);

        try
        {
            Assert.Contains(link, TestTempRoot.Purge(link, DateTime.UtcNow));
        }
        finally
        {
            Directory.Delete(link);
        }

        Assert.Null(TestTempRoot.Purge(_base, DateTime.UtcNow.AddDays(-2)));
    }

    [Fact]
    public void Create_ThatFails_NamesTheFolder()
    {
        string file = Path.Combine(_base, "a-file");
        File.WriteAllText(file, "x");

        var error = Assert.Throws<InvalidOperationException>(() => TestTempRoot.Create(file));

        Assert.Contains(file, error.Message);
        Assert.Contains("temporary folder of the test run", error.Message);
    }

    private static DirectoryInfo OldFolder(string parent, string name)
    {
        DirectoryInfo folder = Directory.CreateDirectory(Path.Combine(parent, name));
        folder.CreationTimeUtc = DateTime.UtcNow.AddDays(-3);
        return folder;
    }

    private static void CreateJunction(string link, string target)
    {
        using Process process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
