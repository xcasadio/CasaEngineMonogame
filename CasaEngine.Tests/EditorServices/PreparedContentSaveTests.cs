using System.Text;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A content a caller composed is written through the asset writer, byte for byte, and announced once.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PreparedContentSaveTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-prepared-save-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly List<EditorAssetSavedEventArgs> _announced = new();

    public PreparedContentSaveTests()
    {
        EngineEnvironment.ProjectPath = _root.FullName;
        EditorAssetWriterService.AssetSaved += OnSaved;
    }

    public void Dispose()
    {
        EditorAssetWriterService.AssetSaved -= OnSaved;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    private void OnSaved(object? sender, EditorAssetSavedEventArgs e) => _announced.Add(e);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBytes_AreWrittenAsGiven_AndAnnouncedOnce(bool byFullPath)
    {
        // A byte order mark and both line endings: nothing is re-encoded.
        byte[] content = [0xEF, 0xBB, 0xBF, (byte)'a', (byte)'\r', (byte)'\n', (byte)'b', (byte)'\n', 0xC3, 0xA9];
        string path = Path.Combine(_root.FullName, "screen.uiscreen");
        var id = Guid.NewGuid();

        EditorAssetWriterService.SaveContent(byFullPath ? path : "screen.uiscreen", content, id);

        Assert.Equal(content, File.ReadAllBytes(path));
        var saved = Assert.Single(_announced);
        Assert.Equal("screen.uiscreen", saved.RelativePath);
        Assert.Equal(path, saved.FullPath);
        Assert.Equal(id, saved.AssetId);
    }

    [Fact]
    public void AContentThatCannotBeWritten_IsNotAnnounced()
    {
        string path = Path.Combine(_root.FullName, "screen.uiscreen");
        File.WriteAllText(path, "old");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.Throws<IOException>(() => EditorAssetWriterService.SaveContent(path, Encoding.UTF8.GetBytes("new")));
        }

        Assert.Equal("old", File.ReadAllText(path));
        Assert.Empty(_announced);
    }

    // The bytes a document had when it was written through a text file.
    [Fact]
    public void ADocument_KeepsTheBytesItHad()
    {
        var document = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "é ✓", ["list"] = new JArray(1.5, true, null) };
        string expected = Path.Combine(_root.FullName, "expected.json");
        using (StreamWriter file = File.CreateText(expected))
        using (var writer = new JsonTextWriter(file) { Formatting = Formatting.Indented })
        {
            document.WriteTo(writer);
        }

        EditorAssetWriterService.SaveDocument("actual.json", document);

        Assert.Equal(File.ReadAllBytes(expected), File.ReadAllBytes(Path.Combine(_root.FullName, "actual.json")));
    }
}
