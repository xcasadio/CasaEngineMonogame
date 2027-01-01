using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// A dialogue box in a rectangle of the design resolution (ADR-0569, <see cref="DialogueScreen.Placement"/>), on a headless
/// desktop.
/// </summary>
// The log is shared by every test: these classes read its warnings, so they run alone.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueScreenPlacementTests
{
    private static readonly Point Design = new(320, 224);

    private readonly DialogueService _service = new();
    private MGDesktop _desktop;
    private HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private int _elapsedMs;

    [Theory]
    [InlineData(320, 224, true, 1)]
    [InlineData(640, 448, true, 2)]
    [InlineData(1000, 700, true, 3)]
    [InlineData(320, 224, false, 1)]
    [InlineData(640, 448, false, 1)]
    [InlineData(1000, 700, false, 1)]
    public void TheBox_IsTheRectangleTimesTheDesignScale(int width, int height, bool isScaled, int scale)
    {
        var screen = Open(width, height, isScaled ? Design : null, new Rectangle(8, 12, 140, 100));
        Show(screen, "Hi.");

        AssertDrawnAt(screen, 8 * scale, 12 * scale, 140 * scale, 100 * scale);
    }

    [Fact]
    public void ARectangleAsLargeAsTheDesign_FillsIt()
    {
        var screen = Open(640, 448, Design, new Rectangle(0, 0, 320, 224));
        Show(screen, "Hi.");

        AssertDrawnAt(screen, 0, 0, 640, 448);
    }

    [Theory]
    [InlineData(-50, -50, 0, 0)]
    [InlineData(300, 200, 180, 124)]
    public void ARectangleOutsideTheScreen_IsBroughtInside(int x, int y, int left, int top)
    {
        var screen = Open(320, 224, Design, new Rectangle(x, y, 140, 100));
        Show(screen, "Hi.");

        AssertDrawnAt(screen, left, top, 140, 100);
    }

    [Fact]
    public void ARectangleLargerThanTheScreen_TakesTheScreen()
    {
        var screen = Open(320, 224, designResolution: null, new Rectangle(10, 10, 900, 900));
        Show(screen, "Hi.");

        AssertDrawnAt(screen, 0, 0, 320, 224);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 1, false)]
    [InlineData(30, 20, true)]
    [InlineData(30, 20, false)]
    public void AViewWithNoRealSizeYet_StillOpensTheBox(int width, int height, bool isPlaced)
    {
        var screen = Open(width, height, Design, isPlaced ? new Rectangle(8, 12, 140, 100) : null);

        Show(screen, "Hi.");

        Assert.True(screen.WindowForTests.WindowWidth > 0);
    }

    [Fact]
    public void ANewFactor_PlacesTheBoxAgain_WithoutTypingTheLineAgain()
    {
        var screen = Open(960, 672, Design, new Rectangle(8, 12, 100, 100));
        screen.CharactersPerSecond = 20f;
        Show(screen, "Hello there.");
        int? typed = screen.VisibleCharacterLimitForTests;
        Assert.NotNull(typed);
        AssertDrawnAt(screen, 24, 36, 300, 300);

        // The headless desktop keeps its size: a smaller design resolution gives the view another factor, 4.
        screen.NotifyScreenBounds(_desktop.ValidScreenBounds, new Point(240, 168));

        AssertDrawnAt(screen, 32, 48, 400, 400);
        Assert.Equal(typed, screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void ATextTooHigh_MakesTheBoxGrow_StayOnScreen_AndWarnsOnce()
    {
        var log = new CapturingLogger();
        Logs.AddLogger(log);
        try
        {
            var screen = Open(640, 448, Design, new Rectangle(8, 180, 140, 40));
            string text = string.Join(' ', Enumerable.Repeat("words", 20));
            Show(screen, text);
            Show(screen, text + " again");

            MGWindow window = screen.WindowForTests;
            Assert.Equal(140, window.WindowWidth);
            Assert.True(window.WindowHeight > 40);
            Assert.Equal(16, window.Left);
            Assert.Equal(448 - window.WindowHeight * 2, window.Top);
            Assert.Single(log.Warnings, static warning => warning.Contains("higher than its Placement"));
        }
        finally
        {
            Logs.RemoveLogger(log);
        }
    }

    [Fact]
    public void ARectangleGivenToAnOpenBox_MovesIt_AndNullPutsItBack()
    {
        var screen = Open(960, 672, Design, null);
        Show(screen, "Hi.");
        MGWindow window = screen.WindowForTests;
        var before = new Rectangle(window.Left, window.Top, window.WindowWidth, window.WindowHeight);

        screen.Placement = new Rectangle(8, 12, 100, 90);
        AssertDrawnAt(screen, 24, 36, 300, 270);

        screen.Placement = null;
        Assert.Equal(before, new Rectangle(window.Left, window.Top, window.WindowWidth, window.WindowHeight));
    }

    [Fact]
    public void ARectangleAndAnAnchor_AreRefusedTogether()
    {
        var placed = Open(320, 224, null, new Rectangle(8, 8, 100, 90));
        Assert.Throws<InvalidOperationException>(() => placed.Anchor = DialogueAnchor.AtPoint(Vector3.Zero));
        Assert.Null(placed.Anchor);
        placed.Anchor = null;

        var anchored = new DialogueScreen(_service, static () => { }) { Anchor = DialogueAnchor.AtPoint(Vector3.Zero) };
        Assert.Throws<InvalidOperationException>(() => anchored.Placement = new Rectangle(8, 8, 100, 90));
        Assert.Null(anchored.Placement);
        anchored.Placement = null;
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    public void AnEmptyRectangle_IsRefused(int width, int height)
    {
        var screen = new DialogueScreen(_service, static () => { });

        Assert.Throws<ArgumentOutOfRangeException>(() => screen.Placement = new Rectangle(0, 0, width, height));
    }

    private DialogueScreen Open(int width, int height, Point? designResolution, Rectangle? placement)
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(width, height);
        var screen = new DialogueScreen(_service, static () => { }) { ShowCloseButton = false, Placement = placement };
        screen.DesignResolution = designResolution;
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private void Show(DialogueScreen screen, string text)
    {
        _service.ShowLine(new DialogueLine(text));
        for (int i = 0; i < 3; i++)
        {
            _elapsedMs += 16;
            HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _elapsedMs);
            screen.Update(new GameTime(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(16)));
        }
    }

    private static void AssertDrawnAt(DialogueScreen screen, int left, int top, int width, int height)
    {
        MGWindow window = screen.WindowForTests;
        Assert.Equal(
            new Rectangle(left, top, width, height),
            new Rectangle(window.Left, window.Top, (int)(window.WindowWidth * window.Scale), (int)(window.WindowHeight * window.Scale)));
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
