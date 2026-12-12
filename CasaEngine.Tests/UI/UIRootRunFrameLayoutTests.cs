using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// <see cref="UIRoot.RunFrame"/> lays out what the screens changed in their update before the frame is drawn (ADR-0307): an element a screen
/// shows and moves in its <see cref="IUIScreen.Update"/> has its layout bounds at its new place when the frame ends.
/// </summary>
public sealed class UIRootRunFrameLayoutTests
{
    /// <summary>A screen with one window holding a canvas and a 10 x 10 border, hidden at (20, 30), that a frame can show and move.</summary>
    private sealed class MovingScreen : IUIScreen
    {
        public MovingScreen(MGDesktop desktop)
        {
            Window = new MGWindow(desktop, 0, 0, 300, 200) { IsTitleBarVisible = false, IsCloseButtonVisible = false };
            MGCanvas canvas = new(Window);
            Border = new MGBorder(Window) { PreferredWidth = 10, PreferredHeight = 10, Visibility = Visibility.Hidden };
            Assert.True(canvas.TryAddChild(Border, 20, 30));
            Window.SetContent(canvas);
        }

        public MGWindow Window { get; }

        public MGBorder Border { get; }

        /// <summary>When set, the next update shows the border and moves it here.</summary>
        public Point? MoveTo { get; set; }

        public UILayer Layer => default;

        public bool IsModal => false;

        public bool BlocksViewsBelow => false;

        public void Initialize(UIRoot root)
        {
        }

        public void Show()
        {
        }

        public void Hide()
        {
        }

        public void Update(GameTime gameTime)
        {
            if (MoveTo is Point place)
            {
                Border.CanvasLeft = place.X;
                Border.CanvasTop = place.Y;
                Border.Visibility = Visibility.Visible;
                MoveTo = null;
            }
        }

        public IEnumerable<MGWindow> GetWindows()
        {
            yield return Window;
        }
    }

    private static void RunFrame(HeadlessUiTestHarness.HeadlessRuntime runtime, MGDesktop desktop, ScreenStack stack, int frame)
    {
        runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            default));
        UIRoot.RunFrame(desktop, null, stack, new GameTime(TimeSpan.FromMilliseconds(16 * frame), TimeSpan.FromMilliseconds(16)));
    }

    [Fact]
    public void AnElementAScreenShowsAndMovesInItsUpdate_IsLaidOutAtItsNewPlace_BeforeTheFrameIsDrawn()
    {
        (MGDesktop desktop, HeadlessUiTestHarness.HeadlessRuntime runtime) = HeadlessUiTestHarness.NewDesktop();
        MovingScreen screen = new(desktop);
        desktop.Windows.Add(screen.Window);
        ScreenStack stack = new(null);
        stack.PushBuilt(screen);
        RunFrame(runtime, desktop, stack, 1);
        RunFrame(runtime, desktop, stack, 2);
        Rectangle before = screen.Border.LayoutBounds;

        screen.MoveTo = new Point(70, 90);
        RunFrame(runtime, desktop, stack, 3);

        Assert.Equal(Visibility.Visible, screen.Border.Visibility);
        Assert.Equal(new Rectangle(before.Left + 50, before.Top + 60, 10, 10), screen.Border.LayoutBounds);
    }
}
