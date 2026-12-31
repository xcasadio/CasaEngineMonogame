using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Controls;

/// <summary>
/// The place of the window of a screen in the preview of the screen editor: from the size of the preview, as the game places it
/// in its view, and once. The editor desktop is larger than every preview here.
/// </summary>
public sealed class UIScreenPreviewPlacementTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("preview-placement-").FullName;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGDesktop _desktop;
    private readonly UIScreenPreviewPanel _panel;
    private int _time;
    private Point _mouse;

    public UIScreenPreviewPlacementTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(3000, 2000);
        var window = new MGWindow(_desktop, 0, 0, 3000, 2000) { AllowsClickThrough = true };
        _desktop.Windows.Add(window);
        _panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => null };
        window.SetContent(_panel.CreateContent());
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData(1280, 720, 480, 260)]
    [InlineData(960, 540, 320, 170)]
    [InlineData(375, 667, 27, 233)]
    public void ACentredWindow_IsCentredInThePreview(int width, int height, int x, int y)
    {
        Load(width, height, Centred);

        AssertWindowAt(x, y, 320, 200);
    }

    [Theory]
    [InlineData(1280, 720, 12, 642)]
    [InlineData(375, 667, 12, 589)]
    public void ABottomWindow_WithASimpleMargin_IsAboveTheBottomOfThePreview(int width, int height, int x, int y)
    {
        Load(width, height, "Width=\"230\" Height=\"66\" ScreenMargin=\"12\" ScreenHorizontalAlignment=\"Left\" ScreenVerticalAlignment=\"Bottom\"");

        AssertWindowAt(x, y, 230, 66);
    }

    [Fact]
    public void ARightWindow_IsAgainstTheRightOfThePreview()
    {
        Load(1280, 720, "Width=\"230\" Height=\"66\" ScreenMargin=\"12\" ScreenHorizontalAlignment=\"Right\" ScreenVerticalAlignment=\"Top\"");

        AssertWindowAt(1038, 12, 230, 66);
    }

    [Fact]
    public void AStretchedWindow_TakesTheWidthOfThePreview_AndAWindowWiderThanThePreviewIsShrunk()
    {
        Load(1280, 720, "Width=\"230\" Height=\"66\" ScreenMargin=\"10\" ScreenHorizontalAlignment=\"Stretch\" ScreenVerticalAlignment=\"Top\"");
        AssertWindowAt(10, 10, 1260, 66);

        _panel.SetPreviewResolutionForTests(375, 667);
        Show();
        AssertWindowAt(10, 10, 355, 66);

        Load(375, 667, "Width=\"600\" Height=\"100\" ScreenHorizontalAlignment=\"Center\" ScreenVerticalAlignment=\"Top\"");
        AssertWindowAt(0, 0, 375, 100);

        // The declared width comes back when the preview has room for it again.
        _panel.SetPreviewResolutionForTests(1280, 720);
        Show();
        AssertWindowAt(340, 0, 600, 100);
    }

    [Fact]
    public void AWindowWithItsLeftAndTop_IsThereOnce()
    {
        Load(1280, 720, "Left=\"100\" Top=\"50\" Width=\"320\" Height=\"200\"");

        AssertWindowAt(100, 50, 320, 200);

        _panel.SetPreviewResolutionForTests(375, 667);
        Show();
        // The bounds are those of the visible part: 375 - 100 of the 320.
        AssertWindowAt(100, 50, 275, 200);
    }

    [Fact]
    public void AnotherResolution_PlacesTheWindowAgain_AndAZoomKeepsItsPlace()
    {
        Load(1280, 720, Centred);
        AssertWindowAt(480, 260, 320, 200);

        _panel.SetPreviewResolutionForTests(375, 667);
        Show();
        AssertWindowAt(27, 233, 320, 200);

        _panel.SetPreviewResolutionForTests(1280, 720);
        Show();
        AssertWindowAt(480, 260, 320, 200);

        _panel.SetZoomForTests(0.5f);
        Show();
        AssertWindowAt(240, 130, 160, 100);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(375, 667)]
    public void AClickAndADrag_AreWhereTheElementIsDrawn(int width, int height)
    {
        Load(width, height, "Width=\"320\" Height=\"200\" ScreenHorizontalAlignment=\"Center\" ScreenVerticalAlignment=\"Bottom\"");
        DocumentNodeId? picked = null;
        var moved = new List<(DocumentNodeId Id, int X, int Y)>();
        _panel.NodePicked += id => picked = id;
        _panel.NodeMoveRequested += (id, x, y) => moved.Add((id, x, y));
        var badge = IdOf("Badge");

        // The Badge is at (11, 13) in the window.
        var drawn = new Rectangle((width - 320) / 2 + 11, height - 200 + 13, 40, 20);
        Click(_panel.ScreenPivotForTests + drawn.Center);
        Assert.Equal(badge, picked);

        _panel.SelectedNodeId = badge;
        _mouse = _panel.ScreenPivotForTests + drawn.Center;
        Frame(pressed: false);
        Frame(pressed: true);
        for (int i = 0; i < 6; i++)
        {
            _mouse += new Point(10, 0);
            Frame(pressed: true);
        }

        Frame(pressed: false);
        Assert.Equal(badge, Assert.Single(moved).Id);
        Assert.Equal(60, moved[0].X);
    }

    private const string Centred = "Width=\"320\" Height=\"200\" ScreenHorizontalAlignment=\"Center\" ScreenVerticalAlignment=\"Center\"";

    /// <summary>Checks the window, and the Badge at (11, 13) in it, in editor pixels from the corner of the screen.</summary>
    private void AssertWindowAt(int x, int y, int width, int height)
    {
        var bounds = _panel.GetElementBounds(IdOf("Surface"))!.Value;
        var corner = bounds.Location - _panel.ScreenPivotForTests;
        Assert.Equal(new Rectangle(x, y, width, height), new Rectangle(corner, bounds.Size));

        float zoom = _panel.Layout.Zoom;
        var badge = _panel.GetElementBounds(IdOf("Badge"))!.Value.Location - bounds.Location;
        Assert.InRange(badge.X, 11 * zoom - 1, 11 * zoom + 1);
        Assert.InRange(badge.Y, 13 * zoom - 1, 13 * zoom + 1);
    }

    private void Load(int width, int height, string windowAttributes)
    {
        string xamlPath = Path.Combine(_directory, "Hud.xaml");
        string assetPath = Path.Combine(_directory, "Hud.uiscreen");
        File.WriteAllText(xamlPath, $"""
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" {windowAttributes} WindowStyle="None" Padding="0" BorderThickness="0">
  <Canvas Name="Surface">
    <Border Name="Badge" Width="40" Height="20" CanvasLeft="11" CanvasTop="13" BorderThickness="0" />
  </Canvas>
</Window>
""");
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Hud",
            ["source_xaml_file"] = xamlPath,
            ["preview_resolution"] = new JObject { ["x"] = width, ["y"] = height },
        };
        File.WriteAllText(assetPath, envelope.ToString());
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.FileName = "Hud.uiscreen";
        _panel.LoadAsset(asset, assetPath);
        _panel.SetPreviewResolutionForTests(width, height);
        Show();
    }

    private void Show()
    {
        Frame(pressed: false);
        Frame(pressed: false);
    }

    private void Frame(bool pressed)
    {
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(_time += 16),
            TimeSpan.FromMilliseconds(16),
            new MouseState(_mouse.X, _mouse.Y, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released, ButtonState.Released),
            new KeyboardState()));
        _desktop.Update();
    }

    private void Click(Point position)
    {
        _mouse = position;
        Frame(pressed: false);
        Frame(pressed: true);
        Frame(pressed: false);
    }

    private DocumentNodeId IdOf(string name) => Find(_panel.CurrentDocument!.Root!, name)!.Id;

    private static UIScreenNode? Find(UIScreenNode node, string name)
        => node.Name == name ? node : node.Children.Select(child => Find(child, name)).FirstOrDefault(found => found != null);
}
