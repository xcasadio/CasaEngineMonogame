using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A clip file that does not open says which file and why.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipLoadWarningTests
{
    [Theory]
    [InlineData("{ not json", "line")]
    [InlineData("{ \"joint_tracks\": [] }", "skeleton_asset_id")]
    [InlineData("{ \"skeleton_asset_id\": \"00000000-0000-0000-0000-000000000000\" }", "joint_tracks")]
    public void AClipThatCannotBeRead_SaysTheFileAndTheCause(string content, string cause)
    {
        string path = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N") + ".skeletonAnim");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        var recorder = new WarningRecorder();
        Logs.AddLogger(recorder);
        try
        {
            Assert.False(GameEditor.TryLoadAnimationClipAsset(path, out _));
        }
        finally
        {
            Logs.RemoveLogger(recorder);
            File.Delete(path);
        }

        string warning = Assert.Single(recorder.Warnings, message => message.Contains(path));
        Assert.Contains(cause, warning);
    }
}
