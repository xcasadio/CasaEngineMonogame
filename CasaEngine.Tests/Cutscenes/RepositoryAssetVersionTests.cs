using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Cameras;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Every <c>.cutscene</c> and <c>.cameratrack</c> of the repository (samples, demos) is at the current version and is read
/// without an upgrade (ADR-0392, ADR-0393): the version 1 reading is kept for the files of users, not for the repository's own.
/// </summary>
public sealed class RepositoryAssetVersionTests
{
    public static TheoryData<string> Cutscenes => Files("*.cutscene");

    public static TheoryData<string> CameraTracks => Files("*.cameratrack");

    [Fact]
    public void TheRepository_HoldsCutscenesAndCameraTracks()
    {
        // The search below finds the files: an empty list would let every guard pass.
        Assert.True(Cutscenes.Count >= 26, $"Only {Cutscenes.Count} cutscenes were found.");
        Assert.True(CameraTracks.Count >= 7, $"Only {CameraTracks.Count} camera tracks were found.");
    }

    [Theory]
    [MemberData(nameof(Cutscenes))]
    public void EveryCutscene_IsAtTheCurrentVersion_AndReadWithoutAnUpgrade(string relative)
    {
        var node = JObject.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), relative)));
        var asset = new CutsceneAsset();

        CutsceneAssetJsonSerializer.Load(asset, node);

        Assert.Equal(CutsceneAsset.CurrentVersion, CutsceneAssetUpgrader.ReadVersion(node));
        Assert.Null(asset.UpgradedFrom);
        Assert.Null(node[CutsceneAssetUpgrader.FramesPerSecondKey]);
    }

    [Theory]
    [MemberData(nameof(CameraTracks))]
    public void EveryCameraTrack_IsAtTheCurrentVersion_AndReadWithoutAnUpgrade(string relative)
    {
        var path = Path.Combine(RepositoryRoot(), relative);
        var node = JObject.Parse(File.ReadAllText(path));

        var track = CameraTrackAsset.Load(path);

        Assert.Equal(CameraTrackAsset.CurrentVersion, node["version"]!.Value<int>());
        Assert.Null(track.UpgradedFrom);
    }

    private static TheoryData<string> Files(string pattern)
    {
        string root = RepositoryRoot();
        var data = new TheoryData<string>();
        foreach (var path in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (relative.Split('/').Any(segment => segment is "bin" or "obj" or ".git"))
            {
                continue;
            }

            data.Add(relative);
        }

        return data;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
