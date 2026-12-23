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

    // The tips of the built-in tails, from the left edge of their element: the lowest point of each triangle plus half a pixel of stroke.
    private const float LeftTailTip = 6.5f;
    private const float RightTailTip = 14.5f;

    [Theory]
    [InlineData(DialogueTailSide.Left, LeftTailTip)]
    [InlineData(DialogueTailSide.Right, RightTailTip)]
    public void TheTip_StandsUnderTheAnchoredPoint(DialogueTailSide side, float tip)
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        screen.TailSide = side;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 3);

        Assert.InRange(TipX(screen, side, tip), Width / 2 - 1, Width / 2 + 1);
    }

    [Fact]
    public void ABoxHeldAtTheEdge_StillPointsItsTailAtThePoint()
    {
        var screen = Open();
        // 10 units right at a depth of 10: 240 pixels right of the middle, where a centred box of 320 would cross the edge.
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(10f, 0f, -10f), _camera);
        screen.TailSide = DialogueTailSide.Right;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 3);

        MGWindow window = screen.WindowForTests;
        Assert.Equal(Width - 8 - window.WindowWidth, window.Left);
        Assert.InRange(TipX(screen, DialogueTailSide.Right, RightTailTip), Width / 2 + 240 - 1, Width / 2 + 240 + 1);
    }

    [Fact]
    public void APointPastTheBox_PutsTheTailAtTheEndOfItsRow()
    {
        var screen = Open();
        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(20f, 0f, -10f), _camera);
        screen.TailSide = DialogueTailSide.Right;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 3);

        MGElement tail = Tail(screen, DialogueTailSide.Right);
        Assert.Equal(tail.AllocatedBounds.Right, tail.LayoutBounds.Right);
    }

    [Fact]
    public void TheTail_FollowsTheEntity()
    {
        var root = new PerspectiveCameraComponent();
        var entity = new Entity { Name = "Speaker", RootComponent = root };
        var screen = Open();
        screen.Anchor = DialogueAnchor.OnEntity(entity, Vector3.Zero, _camera);
        screen.TailSide = DialogueTailSide.Left;
        root.LocalPosition = new Vector3(8f, 0f, -10f);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 3);
        float before = TipX(screen, DialogueTailSide.Left, LeftTailTip);

        root.LocalPosition = new Vector3(9f, 0f, -10f);
        Frames(screen, 2);

        // Held at the right edge, the box does not move: only the tail does, by the 24 pixels of a world unit.
        Assert.InRange(before, Width / 2 + 192 - 1, Width / 2 + 192 + 1);
        Assert.InRange(TipX(screen, DialogueTailSide.Left, LeftTailTip), before + 23, before + 25);
    }

    [Fact]
    public void RemovingTheAnchor_PutsTheTailBackWhereTheMarkupPutsIt()
    {
        var screen = Open();
        screen.TailSide = DialogueTailSide.Right;
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 2);
        MGElement tail = Tail(screen, DialogueTailSide.Right);
        (var margin, var alignment) = (tail.Margin, tail.HorizontalAlignment);

        screen.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), _camera);
        Frames(screen, 3);
        Assert.NotEqual(margin, tail.Margin);

        screen.Anchor = null;
        Frames(screen, 1);
        Assert.Equal(margin, tail.Margin);
        Assert.Equal(alignment, tail.HorizontalAlignment);
    }

    [Fact]
    public void FollowingTheAnchorWithATailAtTheEdge_AllocatesNothing()
    {
        var root = new PerspectiveCameraComponent();
        var entity = new Entity { Name = "Speaker", RootComponent = root };
        var screen = Open();
        screen.Anchor = DialogueAnchor.OnEntity(entity, Vector3.Zero, _camera);
        screen.TailSide = DialogueTailSide.Left;
        root.LocalPosition = new Vector3(8f, 0f, -10f);
        _service.ShowLine(new DialogueLine(ShortLine));
        Frames(screen, 3);
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
        for (int i = 0; i < 10; i++)
        {
            root.LocalPosition = new Vector3(8f + (i & 1), 0f, -10f);
            screen.Update(frame);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            root.LocalPosition = new Vector3(8f + (i & 1), 0f, -10f);
            screen.Update(frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static MGElement Tail(DialogueScreen screen, DialogueTailSide side)
    {
        Assert.True(screen.WindowForTests.TryGetElementByName(side == DialogueTailSide.Left ? "imgTailLeft" : "imgTailRight", out MGElement tail));
        return tail;
    }

    // Where the tip is drawn on the screen: the window's place plus the tail's place in the window, from the last layout.
    private static float TipX(DialogueScreen screen, DialogueTailSide side, float tip)
    {
        MGWindow window = screen.WindowForTests;
        return window.Left + (Tail(screen, side).LayoutBounds.Left - window.LayoutBounds.Left) + tip;
    }

    private void Frames(DialogueScreen screen, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Frame(screen);
        }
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
