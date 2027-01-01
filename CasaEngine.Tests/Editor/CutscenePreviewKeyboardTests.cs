#nullable enable
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A click outside a view takes the keyboard from it: a view left with it would also act on a Delete or an Escape meant for the
/// panel that was clicked (ADR-0638, the previews of the cutscenes read input). Read in the sources: the editor needs a window
/// and a device.
/// </summary>
public sealed class CutscenePreviewKeyboardTests
{
    [Fact]
    public void TheCutscenePreviews_ReleaseTheirInputOnAClickElsewhere()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            root = root.Parent;
        }

        string source = File.ReadAllText(Path.Combine(root.FullName, "CasaEngine.Editor/GameEditor.cs"));
        int start = source.IndexOf("private void HookViewportInputCoordination()", StringComparison.Ordinal);
        int end = source.IndexOf("private void QueueProjectOpen", start, StringComparison.Ordinal);
        string hook = source[start..end];

        Assert.Matches(@"in _cutsceneInspectorPanels\.Values\)\s*\{\s*\w+\.ReleaseInputIfOutside\(", hook);
    }
}
