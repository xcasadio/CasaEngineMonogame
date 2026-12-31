using System.Text.RegularExpressions;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The playback buttons of a document are those of the bar of its timeline, and no other (ADR-0550).</summary>
public sealed class TimelineTransportGuardTests
{
    private static readonly string[] Documents =
    [
        "Animation2dAssetInspectorPanel.cs",
        "CutsceneAssetInspectorPanel.cs",
        "ParticleAssetInspectorPanel.cs",
        "VisualEffectAssetInspectorPanel.cs",
        "AnimationClipPreviewPanel.cs",
    ];

    [Fact]
    public void NoDocument_MakesAPlaybackButtonOfItsOwn()
    {
        var button = new Regex(
            @"(Create\w*Button|new MGButton|new MGToggleButton)\(.*""(Play|Pause|Stop|Restart|Replay|Rewind|Next image|Previous image)""" +
            @"|EditorIcons\.(Play|Pause|Stop|SkipBack|SkipForward|StepBack|StepForward)\b");
        var files = Documents.Concat(["ParticlePreviewViewport.cs", "VisualEffectPreviewViewport.cs"]);

        var found = files.Where(file => File.ReadLines(Source(file)).Any(line => button.IsMatch(line))).ToList();

        Assert.True(found.Count == 0, "Leave playback to TimelineTransportBar:\n" + string.Join("\n", found));
    }

    [Fact]
    public void EveryDocument_GivesSpaceToItsViewport()
    {
        var missing = Documents.Where(file => !File.ReadAllText(Source(file)).Contains("PlayPauseKey = ")).ToList();

        Assert.True(missing.Count == 0, "Set PlayPauseKey on the viewport of:\n" + string.Join("\n", missing));
    }

    private static string Source(string file)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return Path.Combine(root.FullName, "CasaEngine.Editor", "Controls", file);
    }
}
