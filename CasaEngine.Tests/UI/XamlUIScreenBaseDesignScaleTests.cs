using Rectangle = Microsoft.Xna.Framework.Rectangle;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.XAML;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The design scale every screen of a view gets (ADR-0365): the whole factor of the design resolution in the bounds of the
/// desktop, applied to the window of a screen written in code that chooses to follow it. Drives
/// <see cref="ScreenStack.NotifyScreenBounds"/> and <see cref="XamlUIScreenBase.BuildWindow"/> on a headless desktop, as
/// <see cref="UIRoot"/> does each frame.
/// </summary>
public class XamlUIScreenBaseDesignScaleTests
{
    private static readonly Point Design = new(320, 224);

    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Left="10" Top="20" Width="100" Height="50">
          <TextBlock Name="lblTitle" Text="Hello" />
        </Window>
        """;

    private const string AlignedMarkup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Width="100" Height="50" ScreenHorizontalAlignment="Center">
          <TextBlock Name="lblTitle" Text="Hello" />
        </Window>
        """;

    [Theory]
    [InlineData(960, 672, 3)]
    [InlineData(1280, 896, 4)]
    [InlineData(1024, 768, 3)]
    [InlineData(300, 200, 1)]
    public void TheFactor_IsTheWholeFitOfTheDesignResolution(int width, int height, int expected)
    {
        Assert.Equal(expected, XamlUIScreenBase.ComputeDesignScale(new Rectangle(0, 0, width, height), Design));
    }

    [Fact]
    public void WithoutADesignResolution_TheFactorIsOne()
    {
        Assert.Equal(1, XamlUIScreenBase.ComputeDesignScale(new Rectangle(0, 0, 960, 672), null));
    }

    [Fact]
    public void AScreenThatFollows_IsDrawnAtTheFactor_ItsPlaceInDesignPixels()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: true) { DesignResolution = Design };

        MGWindow window = screen.BuildWindow(desktop);

        Assert.Equal(3, screen.DesignScale);
        Assert.Equal(3f, window.Scale);
        Assert.Equal(30, window.Left);
        Assert.Equal(60, window.Top);
    }

    [Fact]
    public void AScreenThatDoesNotFollow_KeepsItsScaleAndPlace()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: false) { DesignResolution = Design };

        MGWindow window = screen.BuildWindow(desktop);

        Assert.Equal(3, screen.DesignScale);
        Assert.Equal(1f, window.Scale);
        Assert.Equal(10, window.Left);
        Assert.Equal(20, window.Top);
    }

    [Fact]
    public void AScreenThatFollows_WithoutScaleUI_IsUnchanged()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: true);

        MGWindow window = screen.BuildWindow(desktop);

        Assert.Equal(1, screen.DesignScale);
        Assert.Equal(1f, window.Scale);
        Assert.Equal(10, window.Left);
        Assert.Equal(20, window.Top);
    }

    [Fact]
    public void AWindowPlacedByAlignment_CannotFollow()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: true, AlignedMarkup) { DesignResolution = Design };

        var error = Assert.Throws<InvalidOperationException>(() => screen.BuildWindow(desktop));

        Assert.Contains("alignment", error.Message);
    }

    [Fact]
    public void WithoutADesignResolution_AWindowPlacedByAlignment_IsLeftAsItsMarkupPlacesIt()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: true, AlignedMarkup);

        screen.BuildWindow(desktop);

        Assert.Equal(1, screen.DesignScale);
        Assert.Equal(1f, screen.WindowForTests.Scale);
    }

    [Fact]
    public void TheStack_GivesItsResolutionBeforeTheBuild_AndPlacesAgainWhenTheViewGrows()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var below = new CodeScreen(desktop, follows: true);
        var modal = new CodeScreen(desktop, follows: true) { Modal = true };
        var stack = new ScreenStack(null) { DesignResolution = Design };
        stack.Push(below);
        stack.Push(modal);

        Assert.Equal(3f, below.WindowForTests.Scale);

        stack.NotifyScreenBounds(new Rectangle(0, 0, 1280, 896));

        // The screen frozen under the modal one follows too.
        Assert.Equal(4, below.DesignScale);
        Assert.Equal(4f, below.WindowForTests.Scale);
        Assert.Equal(40, below.WindowForTests.Left);
        Assert.Equal(80, below.WindowForTests.Top);
        Assert.Equal(4f, modal.WindowForTests.Scale);
        Assert.Equal(new[] { new Rectangle(0, 0, 1280, 896) }, below.Changes);
    }

    [Fact]
    public void ANewResolutionWithTheSameBounds_ChangesTheFactor_WithoutABoundsChange()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var screen = new CodeScreen(desktop, follows: true);
        var stack = new ScreenStack(null);
        stack.Push(screen);
        Assert.Equal(1f, screen.WindowForTests.Scale);

        stack.DesignResolution = Design;
        stack.NotifyScreenBounds(desktop.ValidScreenBounds);

        Assert.Equal(3f, screen.WindowForTests.Scale);
        Assert.Empty(screen.Changes);
    }

    [Fact]
    public void NotifyingTheSameBoundsAndResolution_AllocatesNothing()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(960, 672);
        var stack = new ScreenStack(null) { DesignResolution = Design };
        stack.Push(new CodeScreen(desktop, follows: true));
        Rectangle bounds = desktop.ValidScreenBounds;
        stack.NotifyScreenBounds(bounds);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            stack.NotifyScreenBounds(bounds);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private sealed class CodeScreen : XamlUIScreenBase
    {
        private readonly MGDesktop _desktop;
        private readonly bool _follows;

        public CodeScreen(MGDesktop desktop, bool follows, string markup = Markup)
            : base(XamlDocumentSource.FromString(markup, "code-screen.xaml"))
        {
            _desktop = desktop;
            _follows = follows;
        }

        public List<Rectangle> Changes { get; } = new();

        public bool Modal { get; init; }

        public MGWindow WindowForTests => Window;

        public override UILayer Layer => UILayer.HUD;

        public override bool IsModal => Modal;

        protected override bool FollowsDesignScale => _follows;

        protected override void OnInitialize(UIRoot root) => BuildWindow(_desktop);

        // The stack registers windows with its UIRoot's desktop, which a test has not got.
        public override IEnumerable<MGWindow> GetWindows() => Enumerable.Empty<MGWindow>();

        protected override void OnWindowLoaded(MGWindow window)
        {
        }

        protected override void OnScreenBoundsChanged(Rectangle bounds) => Changes.Add(bounds);
    }
}
