using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The dialogue box at the design scale of its view (ADR-0411): a view of 960 x 672 for a design resolution of 320 x 224 has a
/// factor of 3, and the box is drawn at it, its place and margins in pixels of the box. On a headless desktop.
/// </summary>
public sealed class DialogueScreenDesignScaleTests
{
    private const int Width = 960;
    private const int Height = 672;
    private const float LeftTailTip = 6.5f;
    private static readonly Point Design = new(320, 224);

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly DialogueService _service = new();
    private readonly PerspectiveCameraComponent _camera = CreateCamera();
    private int _elapsedMs;

    public DialogueScreenDesignScaleTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(Width, Height);
    }

    [Fact]
    public void AnAnchoredBox_IsDrawnAtThree_ItsTailUnderThePoint()
    {
        var screen = Open(Design);
        // 7 units down at a depth of 10: 235 pixels under the middle (33.6 pixels a unit), room for a box three times as tall.
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, -7f, -10f), _camera);
        screen.TailSide = DialogueTailSide.Left;
        screen.MinWidth = 60;
        screen.MaxWidth = 150;
        _service.ShowLine(new DialogueLine("Hi."));
        Frames(screen, 3);

        MGWindow window = screen.WindowForTests;
        Assert.Equal(3, screen.DesignScale);
        Assert.Equal(3f, window.Scale);
        Assert.InRange(window.Top + window.WindowHeight * 3, Height / 2 + 235 - 1, Height / 2 + 235 + 1);
        Assert.InRange(TipX(screen), Width / 2 - 3, Width / 2 + 3);
    }

    [Fact]
    public void APointPastTheEdge_KeepsTheMarginInDesignPixels()
    {
        var screen = Open(Design);
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(40f, 40f, -10f), _camera);
        screen.MinWidth = 60;
        screen.MaxWidth = 150;
        _service.ShowLine(new DialogueLine("Hi."));
        Frames(screen, 2);

        MGWindow window = screen.WindowForTests;
        Assert.Equal(Width - 8 * 3 - window.WindowWidth * 3, window.Left);
        Assert.Equal(8 * 3, window.Top);
    }

    [Fact]
    public void AnUnanchoredBox_IsCentredAndBottomAnchored_AtThree()
    {
        var screen = Open(Design);
        _service.ShowLine(new DialogueLine("Hi."));
        Frames(screen, 2);

        // The room is 320 pixels of the box: the box is as wide, drawn 960, 48 pixels of the box above the bottom.
        MGWindow window = screen.WindowForTests;
        Assert.Equal(3f, window.Scale);
        // MGUI keeps a few pixels of a window as wide as the screen.
        Assert.InRange(window.WindowWidth, 314, 320);
        Assert.InRange(window.Left, 0, 3);
        Assert.Equal(Height - 48 * 3 - window.WindowHeight * 3, window.Top);
    }

    [Fact]
    public void AtScaleOne_TheUnanchoredBoxIsWhereItWas()
    {
        var screen = Open(designResolution: null);
        _service.ShowLine(new DialogueLine("Hi."));
        Frames(screen, 2);

        MGWindow window = screen.WindowForTests;
        Assert.Equal(1f, window.Scale);
        Assert.InRange(window.WindowWidth, 714, 720);
        Assert.Equal((Width - 720) / 2, window.Left);
        Assert.Equal(Height - 48 - window.WindowHeight, window.Top);
    }

    [Fact]
    public void ANewFactor_DrawsTheBoxAtIt_AndPlacesItAgain()
    {
        var screen = Open(Design);
        _service.ShowLine(new DialogueLine("Hi."));
        Frames(screen, 2);

        // The headless desktop keeps its size: a smaller design resolution gives the view another factor, 4.
        screen.NotifyScreenBounds(_desktop.ValidScreenBounds, new Point(240, 168));

        MGWindow window = screen.WindowForTests;
        Assert.Equal(4, screen.DesignScale);
        Assert.Equal(4f, window.Scale);
        // The room is 240 pixels of the box, less than the narrowest unanchored box: the box takes the room.
        Assert.InRange(window.WindowWidth, 234, 240);
        Assert.InRange(window.Left, 0, 3);
        // Bottom-anchored, but never above the top margin (20 pixels of the box): a box of 150 is taller than the room here.
        Assert.Equal(Math.Max(20 * 4, Height - 48 * 4 - window.WindowHeight * 4), window.Top);
    }

    [Fact]
    public void WhileItOpens_TheBoxStaysAtItsScaleTimesTheAnimation()
    {
        var screen = new DialogueScreen(_service, static () => { })
        {
            OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0.5f, Easing = "Linear" },
        };
        screen.DesignResolution = Design;
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        _service.ShowLine(new DialogueLine("Hi."));
        screen.Show();
        screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(0.1)));

        Assert.Equal(3f * 0.75f, screen.WindowForTests.Scale, 3);
    }

    private DialogueScreen Open(Point? designResolution)
    {
        var screen = new DialogueScreen(_service, static () => { });
        screen.DesignResolution = designResolution;
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    // Where the tip of the left tail is drawn: the window's place plus the tail's place in the window, both at the scale.
    private static float TipX(DialogueScreen screen)
    {
        MGWindow window = screen.WindowForTests;
        Assert.True(window.TryGetElementByName("imgTailLeft", out MGElement tail));
        return window.Left + (tail.LayoutBounds.Left - window.LayoutBounds.Left + LeftTailTip) * window.Scale;
    }

    private void Frames(DialogueScreen screen, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _elapsedMs += 16;
            HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _elapsedMs);
            screen.Update(new GameTime(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(16)));
        }
    }

    private static PerspectiveCameraComponent CreateCamera()
    {
        var camera = new PerspectiveCameraComponent();
        camera.FieldOfView = MathHelper.PiOver2;
        camera.OnScreenResized(Width, Height);
        camera.FarPlane = 100f;
        camera.NearPlane = 1f;
        return camera;
    }
}
