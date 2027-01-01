using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The crash report of the editor keeps the original error when its first place refuses the write.</summary>
public sealed class EditorCrashReportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineCrashReport_" + Guid.NewGuid().ToString("N"));

    public EditorCrashReportTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void AWritablePath_GetsTheReport()
    {
        var path = Path.Combine(_root, "out", "error.txt");

        var written = EditorCrashReport.Write(new InvalidOperationException("the original"), path, Path.Combine(_root, "data"));

        Assert.Equal(path, written);
        Assert.Contains("the original", File.ReadAllText(path));
        Assert.False(Directory.Exists(Path.Combine(_root, "data")));
    }

    [Fact]
    public void APathThatRefusesTheWrite_SendsTheReportToTheDataFolder()
    {
        // A file stands where the directory of the report should be, so nothing can be written below it.
        var blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, string.Empty);
        var data = Path.Combine(_root, "data");

        var written = EditorCrashReport.Write(new InvalidOperationException("the original"), Path.Combine(blocker, "error.txt"), data);

        Assert.Equal(Path.Combine(data, EditorCrashReport.FileName), written);
        Assert.Contains("the original", File.ReadAllText(written!));
    }

    [Fact]
    public void WhenNoPlaceAcceptsTheWrite_NothingIsThrown()
    {
        var blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, string.Empty);

        var written = EditorCrashReport.Write(new InvalidOperationException("the original"), Path.Combine(blocker, "error.txt"), blocker);

        Assert.Null(written);
    }
}
