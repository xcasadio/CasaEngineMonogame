#nullable enable
using System.Text.RegularExpressions;
using CasaEngine.Editor.Controls;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A view that keeps the keyboard after a click elsewhere also acts on the keys meant for what was clicked. Every view that reads
/// input gives the keyboard up, and a click on a window drawn over a view is a click elsewhere.
/// </summary>
public sealed class ViewKeyboardReleaseTests
{
    [Fact]
    public void EveryViewThatReadsInput_ReleasesItOnAClickElsewhere()
    {
        string source = File.ReadAllText(Path.Combine(EditorFolder(), "GameEditor.cs"));
        int start = source.IndexOf("private void HookViewportInputCoordination()", StringComparison.Ordinal);
        int end = source.IndexOf("private void QueueProjectOpen", start, StringComparison.Ordinal);
        string hook = source[start..end];

        var views = Regex.Matches(source, @"\b(\w+Panel)\??\.UpdateInput\(").Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(views);
        Assert.Empty(views.Where(view => !Regex.IsMatch(hook, $@"\b{view}\??\.ReleaseInputIfOutside\(")));
    }

    [Fact]
    public void EveryReleaseMethod_HandsTheClickToItsView()
    {
        var methods = Directory.EnumerateFiles(Path.Combine(EditorFolder(), "Controls"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file),
                    @"void ReleaseInputIfOutside\(Point \w+\)\s*(?<body>=>[^;]*;|\{(?>[^{}]+|\{(?<depth>)|\}(?<-depth>))*(?(depth)(?!))\})")
                .Select(match => (File: Path.GetFileName(file), Body: match.Groups["body"].Value)))
            .ToList();

        Assert.NotEmpty(methods);
        // The view itself drops the keyboard; every document passes the click on to its view.
        Assert.Empty(methods
            .Where(method => !Regex.IsMatch(method.Body, method.File == "WorldViewportPanel.cs" ? @"\.ClearKeyboardFocus\(" : @"\.ReleaseInputIfOutside\("))
            .Select(method => method.File));
    }

    [Fact]
    public void APointUnderAWindowDrawnOverAView_IsNotOnThatView()
    {
        var harness = ContentBrowserViewTestHarness.Create();
        var view = new MGBorder(harness.Window);
        harness.Window.SetContent(view);
        harness.Window.AddNestedWindow(new MGWindow(harness.Window, 100, 50, 100, 80) { WindowStyle = WindowStyle.None });
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        Rectangle bounds = view.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, view.LayoutBounds);

        Assert.True(WorldViewportPanel.IsOnView(view, bounds, new Point(20, 20)));
        Assert.False(WorldViewportPanel.IsOnView(view, bounds, new Point(150, 90)));
        Assert.False(WorldViewportPanel.IsOnView(view, Rectangle.Empty, new Point(20, 20)));
    }

    // Read in the sources: the editor needs a window and a device.
    private static string EditorFolder()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            root = root.Parent;
        }

        return Path.Combine(root.FullName, "CasaEngine.Editor");
    }
}
