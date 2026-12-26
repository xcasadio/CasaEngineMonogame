using System.Text;
using CasaEngine.Editor.ContentBrowser;
using CasaEngine.EditorServices;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A file written beside the old one then exchanged with it is never left half written.</summary>
public sealed class SafeFileWriteTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CasaEngineSafeFileWrite", Guid.NewGuid().ToString("N"));

    public SafeFileWriteTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(_folder))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_folder, true);
    }

    private string Target => Path.Combine(_folder, "a.material");

    [Fact]
    public void ANewFile_IsWritten()
    {
        SafeFileWrite.Write(Target, Encoding.UTF8.GetBytes("new"));

        Assert.Equal("new", File.ReadAllText(Target));
        AssertOnlyTheTarget();
    }

    [Fact]
    public void AnExistingFile_IsReplaced()
    {
        File.WriteAllText(Target, "old, and longer than the new one");

        SafeFileWrite.Write(Target, Encoding.UTF8.GetBytes("new"));

        Assert.Equal("new", File.ReadAllText(Target));
        AssertOnlyTheTarget();
    }

    [Fact]
    public void AFailureWhileWriting_KeepsTheOldContent()
    {
        File.WriteAllText(Target, "old");

        Assert.Throws<InvalidOperationException>(() => SafeFileWrite.Write(Target, stream =>
        {
            stream.Write(Encoding.UTF8.GetBytes("half of the n"));
            stream.Flush();
            throw new InvalidOperationException("stopped");
        }));

        Assert.Equal("old", File.ReadAllText(Target));
        AssertOnlyTheTarget();
    }

    [Fact]
    public void AHeldFile_KeepsTheOldContent()
    {
        File.WriteAllText(Target, "old");

        using (new FileStream(Target, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            AssertRefused();
        }

        Assert.Equal("old", File.ReadAllText(Target));
        AssertOnlyTheTarget();
    }

    [Fact]
    public void AReadOnlyFile_KeepsTheOldContent()
    {
        File.WriteAllText(Target, "old");
        File.SetAttributes(Target, FileAttributes.ReadOnly);

        AssertRefused();

        Assert.Equal("old", File.ReadAllText(Target));
        AssertOnlyTheTarget();
    }

    [Fact]
    public void TheTemporaryFile_IsBesideTheFile_AndTheContentBrowserIgnoresIt()
    {
        string staged = SafeFileWrite.Stage(Target, Encoding.UTF8.GetBytes("new"));

        Assert.False(File.Exists(Target));
        Assert.Equal(_folder, Path.GetDirectoryName(staged));
        Assert.Contains(Path.GetExtension(staged), new ContentBrowserConfig().ExcludedExtensions);
    }

    private void AssertRefused()
    {
        var exception = Record.Exception(() => SafeFileWrite.Write(Target, Encoding.UTF8.GetBytes("new")));

        Assert.True(exception is IOException or UnauthorizedAccessException, exception?.ToString() ?? "No exception.");
    }

    private void AssertOnlyTheTarget() => Assert.Equal(Target, Assert.Single(Directory.GetFiles(_folder)));
}
