using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The keyboard focus when a screen written in code leaves the <see cref="ScreenStack"/>. MGUI has to know that the window is
/// gone: an element of it that keeps the focus captures the keyboard of the view, and the game reads no key any more.
/// </summary>
public class ScreenStackFocusTests
{
    private static readonly Point Away = new(-100, -100);

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack;
    private int _frame;

    public ScreenStackFocusTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _stack = new ScreenStack(null, _desktop);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARemovedScreen_GivesTheKeyboardBack(bool isPop)
    {
        var screen = PushAndClick(0);

        if (isPop)
        {
            _stack.Pop();
        }
        else
        {
            _stack.Remove(screen);
        }

        Assert.Null(_desktop.FocusedKeyboardHandler);
        Step(Away);
        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AScreenThatRemovesItselfOnAClick_GivesTheKeyboardBack()
    {
        var screen = Push(0);
        screen.Clicked = () => _stack.Remove(screen);

        Click(screen);
        Step(Away);

        Assert.Empty(_stack.Screens);
        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AReplacedScreen_GivesTheKeyboardBack()
    {
        PushAndClick(0);

        _stack.Pop();
        Push(400);

        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AClearedStack_GivesTheKeyboardBack()
    {
        PushAndClick(0);
        PushAndClick(400);

        _stack.Clear();
        Step(Away);

        Assert.Null(_desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void TheScreenBelow_KeepsItsFocus_WhenTheOneAboveHadNone()
    {
        var below = PushAndClick(0);
        Push(400);

        _stack.Pop();
        Step(Away);

        Assert.Same(below.Button, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void TheScreenBelow_GetsItsOwnFocusBack()
    {
        var below = PushAndClick(0);
        PushAndClick(400);

        _stack.Pop();
        Step(Away);

        Assert.Same(below.Button, _desktop.FocusedKeyboardHandler);
    }

    /// <summary>The mark comes back with the focus: a player who only uses the mouse never sees it, one who uses the keyboard
    /// at one end of the way at least does.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void AFocusGivenBack_IsShown_OnlyWhenTheKeyboardWasUsed(bool opensWithTheKeyboard, bool closesWithTheKeyboard, bool isShown)
    {
        ButtonScreen above = null;
        var below = Push(0);
        below.Clicked = () =>
        {
            above = new ButtonScreen(_desktop, 400);
            above.Clicked = () => _stack.Remove(above);
            _stack.Push(above);
        };

        Activate(below, opensWithTheKeyboard);
        Assert.NotNull(above);
        Assert.Contains(above, _stack.Screens);
        Activate(above, closesWithTheKeyboard);
        Assert.Same(below, Assert.Single(_stack.Screens));

        // The mouse moves on the very frame the focus comes back.
        Step(new Point(900, 700));
        Step(new Point(900, 700));

        Assert.Same(below.Button, _desktop.FocusedKeyboardHandler);
        Assert.Equal(isShown, below.Button.VisualState.IsFocused);
    }

    private void Activate(ButtonScreen screen, bool isKeyboard)
    {
        Step(Away);
        if (!isKeyboard)
        {
            var centre = screen.Button.LayoutBounds.Center;
            Step(centre);
            Step(centre, button: ButtonState.Pressed);
            Step(centre);
            Step(Away);
            return;
        }

        screen.Button.Focus(KeyboardFocusSource.Keyboard);
        Step(Away);
        Step(Away, Keys.Enter);
        Step(Away);
    }

    [Fact]
    public void TheScreenBelow_GetsItsOwnFocusBack_AfterAReplacementAbove()
    {
        var below = PushAndClick(0);
        PushAndClick(400);

        _stack.Pop();
        PushAndClick(400);
        _stack.Pop();
        Step(Away);

        Assert.Same(below.Button, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void TheFocusGoesPastAScreenRemovedFromTheMiddle()
    {
        var below = PushAndClick(0);
        var middle = PushAndClick(300);
        PushAndClick(600);

        _stack.Remove(middle);
        _stack.Pop();
        Step(Away);

        Assert.Same(below.Button, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ANeverFocusedScreenBelow_CanBeReachedWithTheKeyboardAgain()
    {
        var below = Push(0);
        PushAndClick(400);

        _stack.Pop();
        Step(Away);
        Assert.Null(_desktop.FocusedKeyboardHandler);

        Step(Away, Keys.Tab);
        Step(Away);
        Assert.Same(below.Window, _desktop.FocusedKeyboardHandler?.SelfOrParentWindow);
    }

    [Fact]
    public void ARemovedScreen_RaisesNoCloseEvent_AndCanBePushedAgain()
    {
        int closed = 0;
        var screen = PushAndClick(0);
        screen.Window.WindowClosed += (_, _) => closed++;

        _stack.Pop();
        _stack.Push(screen);
        Step(Away);
        Step(Away);
        Click(screen);

        Assert.Equal(0, closed);
        Assert.Contains(screen.Window, _desktop.Windows);
        Assert.Same(screen.Button, _desktop.FocusedKeyboardHandler);
    }

    private ButtonScreen PushAndClick(int left)
    {
        var screen = Push(left);
        Click(screen);
        Assert.Same(screen.Button, _desktop.FocusedKeyboardHandler);
        return screen;
    }

    private ButtonScreen Push(int left)
    {
        var screen = new ButtonScreen(_desktop, left);
        _stack.Push(screen);
        Step(Away);
        Step(Away);
        return screen;
    }

    private void Click(ButtonScreen screen)
    {
        var centre = screen.Button.LayoutBounds.Center;
        Step(centre);
        Step(centre, button: ButtonState.Pressed);
        Step(centre);
        Step(Away);
    }

    private void Step(Point mouse, Keys? key = null, ButtonState button = ButtonState.Released)
    {
        _frame++;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame),
            TimeSpan.FromMilliseconds(16),
            new MouseState(mouse.X, mouse.Y, 0, button, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            key is { } pressed ? new KeyboardState(pressed) : new KeyboardState()));
        UIRoot.RunFrame(_desktop, null, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    private sealed class ButtonScreen : XamlUIScreenBase
    {
        private readonly MGDesktop _desktop;

        public ButtonScreen(MGDesktop desktop, int left)
            : base(XamlDocumentSource.FromString($"""
                <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                        Left="{left}" Top="0" Width="250" Height="150" IsTitleBarVisible="False">
                  <Button Name="btn" Content="Go" />
                </Window>
                """, "button-screen.xaml"))
        {
            _desktop = desktop;
        }

        public MGButton Button { get; private set; }

        public new MGWindow Window => base.Window;

        public Action Clicked { get; set; }

        public override UILayer Layer => UILayer.Menu;

        protected override void OnInitialize(UIRoot root) => BuildWindow(_desktop);

        protected override void OnWindowLoaded(MGWindow window)
        {
            Button = FindControl<MGButton>("btn");
            Button.AddCommandHandler((_, _) => Clicked?.Invoke());
        }
    }
}
