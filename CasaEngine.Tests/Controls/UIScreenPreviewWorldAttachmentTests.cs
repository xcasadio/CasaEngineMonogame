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
/// The elements of <c>world_attachments</c> in the preview of the screen editor (ADR-0399): shown on their preview point as the
/// game would place them there, picked where they are shown, and not moved by a drag.
/// </summary>
public sealed class UIScreenPreviewWorldAttachmentTests : IDisposable
{
    private const string Entry = """[{ "element": "Badge", "pivot": [0.5, 1.0], "offset": [0, -4], "preview_point": [0.25, 0.5] }]""";

    private readonly string _directory = Directory.CreateTempSubdirectory("preview-world-attachments-").FullName;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGDesktop _desktop;
    private readonly UIScreenPreviewPanel _panel;
    private int _time;
    private Point _mouse;

    public UIScreenPreviewWorldAttachmentTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(3000, 2000);
        // A window marks the start of every drag as handled, and the panel then does not hear its end: the drag is let through
        // here, so that a test sees what the panel makes of it.
        var window = new MGWindow(_desktop, 0, 0, 3000, 2000) { AllowsClickThrough = true };
        _desktop.Windows.Add(window);
        var design = new VirtualResolutionSettings { Width = 320, Height = 180, ScaleUI = true };
        _panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => design };
        window.SetContent(_panel.CreateContent());
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>The design is 320 x 180, so 960 x 540 is drawn at 3 and 1280 x 720 at 4; the zoom scales what is shown.</summary>
    [Theory]
    [InlineData(true, 960, 540, 3, 1f)]
    [InlineData(true, 1280, 720, 4, 1f)]
    [InlineData(true, 960, 540, 3, 0.5f)]
    [InlineData(true, 960, 540, 3, 2f)]
    [InlineData(false, 960, 540, 3, 1f)]
    [InlineData(false, 1280, 720, 4, 0.5f)]
    public void AHiddenElement_IsShownWithItsPivotOnThePreviewPoint_AndItsChildFollows(bool fillView, int width, int height, int scale, float zoom)
    {
        Load(Entry, fillView, width, height);
        _panel.SetZoomForTests(zoom);
        Show();

        var element = ElementOf("Badge");
        Assert.Equal(Visibility.Visible, element.Visibility);
        AssertBadgeAt(width * 0.25f, height * 0.5f - 4 * scale, scale, zoom);

        var badge = _panel.GetElementBounds(IdOf("Badge"))!.Value;
        var child = _panel.GetElementBounds(IdOf("Dot"))!.Value;
        Assert.InRange(child.X - badge.X, 6 * scale * zoom - 1.01f, 6 * scale * zoom + 1.01f);
        Assert.InRange(child.Y - badge.Y, 5 * scale * zoom - 1.01f, 5 * scale * zoom + 1.01f);
    }

    [Fact]
    public void AnotherResolution_PlacesTheElementAgain()
    {
        Load(Entry, fillView: true, 960, 540);
        Show();
        AssertBadgeAt(240, 270 - 12, 3, 1f);

        _panel.SetPreviewResolutionForTests(1280, 720);
        Show();

        AssertBadgeAt(320, 360 - 16, 4, 1f);
    }

    [Fact]
    public void AnEditOfTheElement_AndARebuild_KeepItOnItsPoint()
    {
        Load(Entry, fillView: true, 960, 540);
        Show();

        // The edit lays the element out again: the pivot, at the middle of its bottom edge, stays on the point.
        Assert.True(_panel.TryApplyPropertyUpdate(IdOf("Badge"), "Width", "60"));
        Show();
        var bounds = _panel.GetElementBounds(IdOf("Badge"))!.Value;
        Assert.InRange(bounds.Width, 180, 181);
        Assert.InRange(bounds.Center.X - _panel.ScreenPivotForTests.X, 238, 242);

        _panel.RefreshPreviewOnly();
        Show();
        AssertBadgeAt(240, 270 - 12, 3, 1f);
    }

    [Fact]
    public void ThePreviewUsesTheBoundsOfTheGame()
    {
        Load("""[{ "element": "Badge", "bounds": { "mode": "clamp", "left": 100 }, "preview_point": [0, 0.5] }]""", fillView: true, 960, 540);
        Show();
        // 100 design pixels from the left, the pivot at the centre of the 40 x 20 badge.
        AssertBadgeAt(300, 270 + 30, 3, 1f);

        Load("""[{ "element": "Badge", "bounds": { "mode": "hide", "left": 100 }, "preview_point": [0, 0.5] }]""", fillView: true, 960, 540);
        Show();
        Assert.Equal(Visibility.Hidden, ElementOf("Badge").Visibility);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void AClickOnTheShownElement_PicksIt_AndOnItsChildPicksTheChild(float zoom)
    {
        Load(Entry, fillView: true, 960, 540);
        _panel.SetZoomForTests(zoom);
        Show();
        DocumentNodeId? picked = null;
        _panel.NodePicked += id => picked = id;

        var badge = _panel.GetElementBounds(IdOf("Badge"))!.Value;
        Click(new Point(badge.Right - 3, badge.Bottom - 3));
        Assert.Equal(IdOf("Badge"), picked);

        Click(_panel.GetElementBounds(IdOf("Dot"))!.Value.Center);
        Assert.Equal(IdOf("Dot"), picked);
    }

    [Fact]
    public void ADrag_MovesAnotherElement_AndNotTheAttachedOne()
    {
        Load(Entry, fillView: true, 960, 540);
        Show();
        var moved = new List<DocumentNodeId>();
        _panel.NodeMoveRequested += (id, _, _) => moved.Add(id);

        Drag(IdOf("Badge"));
        Assert.Empty(moved);

        Drag(IdOf("Other"));
        Assert.Equal(new[] { IdOf("Other") }, moved);
    }

    [Fact]
    public void AMalformedPreviewPoint_IsReported_AndTheElementIsShownAtTheCentre()
    {
        Load("""[{ "element": "Badge", "preview_point": [2, 0] }]""", fillView: true, 960, 540);
        Show();

        Assert.Contains("preview_point", _panel.StatusTextForTests);
        AssertBadgeAt(480, 270 + 30, 3, 1f);
    }

    [Theory]
    [InlineData("""[{ "element": "Nobody" }]""", "'Nobody'")]
    [InlineData("""[{ "element": "Other" }]""", "Visible")]
    [InlineData("""[{ "element": "Badge" }, { "element": "Dot" }]""", "'Badge', attached too")]
    [InlineData("""[{ "element": "Badge", "pivot": 4 }]""", "pivot")]
    public void WhatTheGameRefuses_IsOnTheStatusLine_AndThePreviewIsStillBuilt(string entries, string expected)
    {
        Load(entries, fillView: true, 960, 540);
        Show();

        Assert.Contains(expected, _panel.StatusTextForTests);
        Assert.NotNull(_panel.ShownPreviewWindowForTests);
    }

    [Fact]
    public void AScreenWithoutAttachments_KeepsItsHiddenElements()
    {
        Load(null, fillView: true, 960, 540);
        Show();

        Assert.Equal(Visibility.Hidden, ElementOf("Badge").Visibility);
        Assert.False(ElementOf("Badge").RenderTransform.Translation != Vector2.Zero);
    }

    /// <summary>
    /// Checks the middle of the bottom edge of the badge, 40 x 20 design pixels, against a point of the previewed game given in
    /// its own pixels: within a pixel of the game and a pixel of the editor.
    /// </summary>
    private void AssertBadgeAt(float gameX, float gameBottom, int scale, float zoom)
    {
        var bounds = _panel.GetElementBounds(IdOf("Badge"))!.Value;
        var corner = bounds.Location - _panel.ScreenPivotForTests;
        float tolerance = zoom + 1f;
        Assert.InRange(corner.X + bounds.Width * 0.5f, gameX * zoom - tolerance, gameX * zoom + tolerance);
        Assert.InRange(corner.Y + bounds.Height, gameBottom * zoom - tolerance, gameBottom * zoom + tolerance);
        Assert.InRange(bounds.Width, 40 * scale * zoom - 0.01f, 40 * scale * zoom + 1.01f);
        Assert.InRange(bounds.Height, 20 * scale * zoom - 0.01f, 20 * scale * zoom + 1.01f);
    }

    private UIScreenNode NodeOf(string name) => Find(_panel.CurrentDocument!.Root!, name)!;

    private DocumentNodeId IdOf(string name) => NodeOf(name).Id;

    private MGElement ElementOf(string name)
    {
        Assert.True(_panel.ShownPreviewWindowForTests.TryGetElementByName(
            CasaEngine.EditorServices.ScreenEditor.Preview.UIScreenPreviewBuilder.NodeIdNamePrefix + IdOf(name).Value.ToString("N"), out var element));
        return element;
    }

    private static UIScreenNode? Find(UIScreenNode node, string name)
        => node.Name == name ? node : node.Children.Select(child => Find(child, name)).FirstOrDefault(found => found != null);

    private void Load(string? entries, bool fillView, int width, int height)
    {
        string xamlPath = Path.Combine(_directory, "Hud.xaml");
        string assetPath = Path.Combine(_directory, "Hud.uiscreen");
        File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="7" Top="5" Width="200" Height="120" WindowStyle="None" Padding="0" BorderThickness="0">
  <Canvas>
    <Border Name="Badge" Width="40" Height="20" CanvasLeft="11" CanvasTop="13" BorderThickness="0" Visibility="Hidden">
      <Border Name="Dot" Width="10" Height="8" Margin="6,5,0,0" HorizontalAlignment="Left" VerticalAlignment="Top" BorderThickness="0" />
    </Border>
    <Border Name="Other" Width="40" Height="20" CanvasLeft="100" CanvasTop="80" BorderThickness="0" />
  </Canvas>
</Window>
""");
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Hud",
            ["source_xaml_file"] = xamlPath,
            ["fill_view"] = fillView,
            ["preview_resolution"] = new JObject { ["x"] = width, ["y"] = height },
        };
        if (entries != null)
        {
            envelope["world_attachments"] = JArray.Parse(entries);
        }

        File.WriteAllText(assetPath, envelope.ToString());
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.FileName = "Hud.uiscreen";
        _panel.LoadAsset(asset, assetPath);
        _panel.SetPreviewResolutionForTests(width, height);
    }

    /// <summary>Lays the editor out, then does what the draw of the preview begins with.</summary>
    private void Show()
    {
        Frame(pressed: false);
        Frame(pressed: false);
        _panel.PlaceWorldAttachments();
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

    private void Drag(DocumentNodeId nodeId)
    {
        _panel.SelectedNodeId = nodeId;
        _mouse = _panel.GetElementBounds(nodeId)!.Value.Center;
        Frame(pressed: false);
        Frame(pressed: true);
        for (int i = 0; i < 6; i++)
        {
            _mouse += new Point(10, 0);
            Frame(pressed: true);
        }

        Frame(pressed: false);
        Frame(pressed: false);
    }
}
