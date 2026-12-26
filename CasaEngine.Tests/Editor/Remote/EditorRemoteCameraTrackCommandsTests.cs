using System.Text.Json;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cameras;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Cameras;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>
/// <c>camera_track.upgrade</c> (ADR-0393, D26): rewrites version 1 tracks as version 2, one by its reference or every
/// catalogued track; leaves version 2 tracks and invalid tracks as they are; refused in play mode.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteCameraTrackCommandsTests : IDisposable
{
    private const string Version1 = """
        { "frame_rate": { "numerator": 15, "denominator": 1 }, "interpolation": "linear", "keys": [
          { "frame": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 },
          { "frame": 15, "position": [1, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }
        """;

    private const string Version2 = """
        { "version": 2, "keys": [ { "time_seconds": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ], "duration_seconds": 1 }
        """;

    private const string Invalid = """
        { "frame_rate": { "numerator": 15, "denominator": 1 }, "keys": [ { "frame": -1, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }
        """;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-tracks-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host;
    private readonly EditorRemoteControl _control;
    private readonly List<Guid> _catalogEntries = new();

    public EditorRemoteCameraTrackCommandsTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "project"));
        _host = new RemoteTestHost { ProjectDirectory = Path.Combine(_directory, "project") };
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"));
    }

    public void Dispose()
    {
        _control.Dispose();
        foreach (Guid id in _catalogEntries)
        {
            AssetCatalog.RemoveInternal(id, out _);
        }

        PathSegmentJunctions.DeleteTreeWithoutLinks(_directory);
    }

    private string FullPath(string fileName) => Path.Combine(_host.ProjectDirectory!, fileName.Replace('/', Path.DirectorySeparatorChar));

    private Guid Catalog(string fileName, string content)
    {
        Guid id = Guid.NewGuid();
        AssetCatalog.AddInternal(id, "remote-tracks-test-" + id.ToString("N"), fileName);
        _catalogEntries.Add(id);
        Directory.CreateDirectory(Path.GetDirectoryName(FullPath(fileName))!);
        File.WriteAllText(FullPath(fileName), content);
        return id;
    }

    private RemoteResponse Call(object parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = "camera_track.upgrade",
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        Assert.True(call.IsCompleted);
        return call.Completion.Result;
    }

    private static JsonElement Ok(RemoteResponse response)
    {
        Assert.True(response.Error == null, response.Error?.ToString());
        return response.Result!.Value;
    }

    private static List<string> Files(JsonElement result, string name)
        => result.GetProperty(name).EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()! : item.GetProperty("file").GetString()!).ToList();

    [Fact]
    public void WithoutAnAsset_EveryCataloguedVersion1Track_IsWrittenAsVersion2_AndTheOthersAreLeftAsTheyAre()
    {
        Catalog("Tracks/b-old.cameratrack", Version1);
        Catalog("Tracks/a-old.cameratrack", Version1);
        Catalog("Tracks/new.cameratrack", Version2);
        Catalog("Tracks/broken.cameratrack", Invalid);
        Catalog("Tracks/notes.txt", "not a track");

        var announced = new List<string>();
        EventHandler<EditorAssetSavedEventArgs> onSaved = (_, e) => announced.Add(Path.GetFileName(e.FullPath));
        EditorAssetWriterService.AssetSaved += onSaved;
        var result = Ok(Call());
        EditorAssetWriterService.AssetSaved -= onSaved;

        // Announced once per file written, none for the others.
        Assert.Equal(["a-old.cameratrack", "b-old.cameratrack"], announced.Order());

        // Sorted by file; every list is relative to the project.
        Assert.Equal(["Tracks/a-old.cameratrack", "Tracks/b-old.cameratrack"], Files(result, "written"));
        Assert.Equal(["Tracks/new.cameratrack"], Files(result, "unchanged"));
        Assert.Equal(["Tracks/broken.cameratrack"], Files(result, "failed"));
        Assert.Contains("frame", result.GetProperty("failed")[0].GetProperty("error").GetString());

        Assert.Equal(CameraTrackAssetJsonWriter.WriteVersion2(Version1, "old", out _), File.ReadAllText(FullPath("Tracks/a-old.cameratrack")));
        Assert.Null(CameraTrackAsset.Load(FullPath("Tracks/b-old.cameratrack")).UpgradedFrom);
        Assert.Equal(Version2, File.ReadAllText(FullPath("Tracks/new.cameratrack")));
        Assert.Equal(Invalid, File.ReadAllText(FullPath("Tracks/broken.cameratrack")));
        Assert.Equal("not a track", File.ReadAllText(FullPath("Tracks/notes.txt")));

        // A second call has nothing left to write.
        var again = Ok(Call());
        Assert.Empty(Files(again, "written"));
        Assert.Equal(3, Files(again, "unchanged").Count);
    }

    [Fact]
    public void WithAnAsset_OnlyThatTrackIsWritten_ByIdOrByFile()
    {
        Guid first = Catalog("Tracks/first.cameratrack", Version1);
        Catalog("Tracks/second.cameratrack", Version1);

        Assert.Equal(["Tracks/first.cameratrack"], Files(Ok(Call(new { asset = first.ToString() })), "written"));
        Assert.Equal(Version1, File.ReadAllText(FullPath("Tracks/second.cameratrack")));

        Assert.Equal(["Tracks/second.cameratrack"], Files(Ok(Call(new { asset = "Tracks/second.cameratrack" })), "written"));
        Assert.Equal(["Tracks/second.cameratrack"], Files(Ok(Call(new { asset = "Tracks/second.cameratrack" })), "unchanged"));
    }

    [Fact]
    public void AnInvalidTrackGivenByItsReference_FailsWithTheMessageOfTheLoader_AndIsNotWritten()
    {
        Catalog("Tracks/broken.cameratrack", Invalid);

        var response = Call(new { asset = "Tracks/broken.cameratrack" });

        Assert.NotNull(response.Error);
        Assert.Contains("frame", response.Error!.Message);
        Assert.Equal(Invalid, File.ReadAllText(FullPath("Tracks/broken.cameratrack")));
    }

    [Fact]
    public void AnAssetOfAnotherType_IsRefused()
    {
        Catalog("Materials/Stone.material", "{}");

        Assert.NotNull(Call(new { asset = "Materials/Stone.material" }).Error);
        Assert.Equal("{}", File.ReadAllText(FullPath("Materials/Stone.material")));
    }

    [Fact]
    public void InPlayMode_NothingIsWritten()
    {
        Catalog("Tracks/old.cameratrack", Version1);
        _host.IsPlaySessionActive = true;

        var response = Call();

        Assert.NotNull(response.Error);
        Assert.Equal(Version1, File.ReadAllText(FullPath("Tracks/old.cameratrack")));
    }
}
