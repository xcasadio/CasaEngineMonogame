using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>A dialogue box that follows a world point, its width and its tail (ADR-0347), on a headless desktop.</summary>
public sealed class DialogueScreenAnchorTests
{
    private const int Width = 640;
    private const int Height = 480;
    private const string ShortLine = "Hi.";
    private const string LongLine = "A line long enough to fill the widest box the screen allows, and then to wrap onto a second line of text in it.";

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly DialogueService _service = new();
    private readonly PerspectiveCameraComponent _camera = CreateCamera();
    private int _elapsedMs;

    public DialogueScreenAnchorTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(Width, Height);
    }

    [Fact]
    public void WithoutAnAnchor_TheBoxKeepsItsPlace()
    {
        var screen = Open();
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        // The built-in placement: 560 wide at most (the screen less 80), its left edge where a 560 box is centred, 48 above the bottom.
        MGWindow window = screen.WindowForTests;
        Assert.InRange(window.WindowWidth, 540, 560);
        Assert.Equal((Width - 560) / 2, window.Left);
        Assert.Equal(Height - 48 - window.WindowHeight, window.Top);
    }

    [Fact]
    public void AnAnchoredBox_PutsTheMiddleOfItsBottomEdgeOnThePoint()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        MGWindow window = screen.WindowForTests;
        Assert.InRange(window.Left + window.WindowWidth / 2, Width / 2 - 1, Width / 2 + 1);
        Assert.Equal(Height / 2, window.Top + window.WindowHeight);
    }

    [Fact]
    public void ABoxOnAnEntity_FollowsItAtTheNextUpdate()
    {
        var root = new PerspectiveCameraComponent();
        var entity = new Entity { Name = "Speaker", RootComponent = root };
        var screen = Open();
        screen.Anchor = DialogueAnchor.OnEntity(entity, new Vector3(0f, 1f, 0f), _camera);
        root.LocalPosition = new Vector3(0f, -1f, -10f);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);
        int left = screen.WindowForTests.Left;

        root.LocalPosition = new Vector3(2f, -1f, -10f);
        Frame(screen);

        // At a depth of 10, with a field of view of 90 degrees and an aspect of 4/3, a world unit is 24 pixels.
        Assert.InRange(screen.WindowForTests.Left, left + 47, left + 49);
        Assert.Equal(Height / 2, screen.WindowForTests.Top + screen.WindowForTests.WindowHeight);
    }

    [Fact]
    public void APointPastTheEdge_KeepsTheBoxInsideTheScreen()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(20f, 20f, -10f), _camera);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        MGWindow window = screen.WindowForTests;
        Assert.Equal(Width - 8 - window.WindowWidth, window.Left);
        Assert.Equal(8, window.Top);
    }

    [Fact]
    public void APointBehindTheCamera_LeavesTheBoxAtItsLastPlace()
    {
        var screen = Open();
        var point = DialogueAnchor.AtPoint(new Vector3(1f, 0f, -10f), _camera);
        screen.Anchor = point;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);
        int left = screen.WindowForTests.Left;
        int top = screen.WindowForTests.Top;

        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(1f, 0f, 10f), _camera);
        Frame(screen);

        Assert.Equal(left, screen.WindowForTests.Left);
        Assert.Equal(top, screen.WindowForTests.Top);
    }

    [Fact]
    public void AShortLine_GivesANarrowerBox_ButNoNarrowerThanTheMinimum()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        screen.MinWidth = 120;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);
        int shortWidth = screen.WindowForTests.WindowWidth;

        _service.ShowLine(new DialogueLine(LongLine));
        Frame(screen);
        int longWidth = screen.WindowForTests.WindowWidth;

        Assert.True(shortWidth >= 120, $"short line: {shortWidth}");
        Assert.True(shortWidth < longWidth, $"short line {shortWidth}, long line {longWidth}");
        Assert.True(longWidth <= 720 && longWidth <= Width - 16, $"long line: {longWidth}");
    }

    [Fact]
    public void TheMinimumWidth_HoldsForAShortLine()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        Assert.Equal(320, screen.WindowForTests.WindowWidth);
    }

    [Fact]
    public void RemovingTheAnchor_GivesTheBoxItsPlaceBack()
    {
        var reference = Open();
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(reference);
        (int width, int left, int top) = (reference.WindowForTests.WindowWidth, reference.WindowForTests.Left, reference.WindowForTests.Top);
        _desktop.Windows.Remove(reference.WindowForTests);
        reference.Dispose();

        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        screen.Anchor = null;
        Frame(screen);

        Assert.Equal(width, screen.WindowForTests.WindowWidth);
        Assert.Equal(left, screen.WindowForTests.Left);
        Assert.Equal(top, screen.WindowForTests.Top);
    }

    [Theory]
    [InlineData(DialogueTailSide.None, false, false)]
    [InlineData(DialogueTailSide.Left, true, false)]
    [InlineData(DialogueTailSide.Right, false, true)]
    public void OnlyTheTailOfTheChosenSide_IsVisible(DialogueTailSide side, bool left, bool right)
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        screen.TailSide = side;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);

        Assert.Equal(left, IsVisible(screen, "imgTailLeft"));
        Assert.Equal(right, IsVisible(screen, "imgTailRight"));
    }

    [Fact]
    public void AnAnchorThatDoesNotProject_KeepsThePivotOfTheBoxWhereItWas()
    {
        var screen = Open();
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);
        MGWindow window = screen.WindowForTests;
        (int x, int y) = (window.Left + window.WindowWidth / 2, window.Top + window.WindowHeight);

        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, 10f), _camera);
        Frame(screen);

        Assert.Equal(320, window.WindowWidth);
        Assert.InRange(window.Left + window.WindowWidth / 2, x - 1, x + 1);
        Assert.InRange(window.Top + window.WindowHeight, y - 1, y + 1);
    }

    [Fact]
    public void FollowingTheAnchor_AllocatesNothing()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frame(screen);
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
        screen.Update(frame);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            screen.Update(frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static bool IsVisible(DialogueScreen screen, string name)
        => screen.WindowForTests.TryGetElementByName(name, out MGElement element) && element.Visibility == Visibility.Visible;

    private DialogueScreen Open()
    {
        var screen = new DialogueScreen(_service, static () => { });
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private void Frame(DialogueScreen screen)
    {
        _elapsedMs += 16;
        HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _elapsedMs);
        screen.Update(new GameTime(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(16)));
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
