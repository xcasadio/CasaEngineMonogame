using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>A focus the scrolling took out of view leaves the keyboard to the game, and a key never acts on both the game and the
/// interface. The interface is updated before the game reads, as the engine does.</summary>
public sealed class PlayerInputScrolledFocusTests
{
    private const string Act = "Act";

    private readonly KeyboardManager _keyboard = new();
    private readonly MouseManager _mouse = new();
    private readonly GamePadManager _pads = new();
    private readonly InputMappingManager _mappings = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGScrollViewer _viewer;
    private readonly List<MGButton> _buttons = new();
    private readonly PlayerInput _input;
    private int _time;
    private int _clicks;

    public PlayerInputScrolledFocusTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(_desktop, 0, 0, 300, 120) { WindowStyle = WindowStyle.None };
        _viewer = new MGScrollViewer(window);
        var stack = new MGStackPanel(window, Orientation.Vertical);
        for (int i = 0; i < 20; i++)
        {
            var button = new MGButton(window) { PreferredWidth = 100, PreferredHeight = 20, Command = _ => { _clicks++; return true; } };
            stack.TryAddChild(button);
            _buttons.Add(button);
        }

        _viewer.SetContent(stack);
        window.SetContent(_viewer);
        _desktop.Windows.Add(window);

        var viewManager = new ViewManager();
        var router = new InputRouter(viewManager);
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new Surface())
        {
            UIView = new DesktopUi(_desktop),
        };
        viewManager.Add(view);
        router.AssignPlayer(PlayerIndex.One, view.Id);
        _input = new PlayerInput(new PlayerController { IsInputEnable = true }, _keyboard, _mouse, _pads, _mappings, () => router);

        Frame();
        Frame();
        _desktop.QueueFocusedKeyboardHandler(_buttons[1], KeyboardFocusSource.Keyboard);
        Frame();
        _viewer.VerticalOffset = 0;
        Frame();
    }

    [Fact]
    public void AGameKey_IsBlockedWhileTheFocusIsInView_AndReceivedOnceItScrolledOut()
    {
        Assert.False(Press(Keys.Q));

        ScrollAway();

        Assert.Same(_buttons[1], _desktop.FocusedKeyboardHandler);
        Assert.True(Press(Keys.Q));
    }

    [Theory]
    [InlineData(Keys.Space)]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    [InlineData(Keys.Tab)]
    public void AKeyTheInterfaceActsOn_DoesNotReachTheGame(Keys key)
    {
        ScrollAway();
        object focused = _desktop.FocusedKeyboardHandler;
        float offset = _viewer.VerticalOffset;

        bool received = Press(key);

        Assert.True(!ReferenceEquals(focused, _desktop.FocusedKeyboardHandler) || offset != _viewer.VerticalOffset);
        Assert.False(received);
        Assert.Equal(0, _clicks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldTab_ThatHidesItsOwnTarget_NeverReachesTheGame_NorTheLettersTypedNext(bool backwards)
    {
        PutTheRowsInAContainerLowOnTheScreen();
        Keys[] tab = backwards ? [Keys.LeftShift, Keys.Tab] : [Keys.Tab];
        int hidden = 0;
        for (int press = 0; press < 12; press++)
        {
            Assert.False(Hold(Keys.Tab, 10, tab), $"Tab, press {press}");
            hidden += IsOutOfView((MGElement)_desktop.FocusedKeyboardHandler) ? 1 : 0;
            Assert.False(Hold(Keys.Q, 3, Keys.Q), $"Q, after press {press}");
        }

        // The former computation of Tab must have hidden its own target, or this test says nothing.
        Assert.True(hidden > 0);
    }

    [Fact]
    public void AnAutomaticFocus_HiddenAtOnce_KeepsTheKeyboardFromTheGame()
    {
        PutTheRowsInAContainerLowOnTheScreen();
        _desktop.QueueFocusedKeyboardHandler(null, KeyboardFocusSource.Programmatic);
        _desktop.ClearFocusedKeyboardHandler();
        ((MGWindow)_viewer.SelfOrParentWindow).DefaultFocusElement = _buttons[3];
        _viewer.VerticalOffset = 0;
        Frame();

        Assert.False(Hold(Keys.Q, 10, Keys.Q));

        Assert.Same(_buttons[3], _desktop.FocusedKeyboardHandler);
        Assert.True(IsOutOfView(_buttons[3]));
    }

    [Fact]
    public void TheWheel_AlwaysFreesTheKeyboard()
    {
        ScrollAway();
        Assert.True(Hold(Keys.Q, 3, Keys.Q));

        // Also after a focus that its own scrolling had hidden, once it was seen again.
        PutTheRowsInAContainerLowOnTheScreen();
        Hold(Keys.Tab, 1, Keys.Tab);
        var focused = (MGElement)_desktop.FocusedKeyboardHandler;
        Assert.True(IsOutOfView(focused));
        _viewer.VerticalOffset = focused.LayoutBounds.Top - _viewer.ContentViewport.Top;
        Frame();
        ScrollAway();

        Assert.True(Hold(Keys.Q, 3, Keys.Q));
    }

    private void PutTheRowsInAContainerLowOnTheScreen()
    {
        // The former computation adds the position of every parent between the element and the content of the viewer, so with a
        // container between them a window low on the screen scrolls much too far.
        _viewer.SelfOrParentWindow.Top = 200;
        var rows = (MGElement)_viewer.Content;
        var border = new MGBorder(_viewer.SelfOrParentWindow);
        using (_viewer.AllowChangingContentTemporarily())
        {
            _viewer.SetContent((MGElement)null);
            border.SetContent(rows);
            _viewer.SetContent(border);
        }

        _viewer.VerticalOffset = 0;
        Frame();
        Frame();
    }

    private bool IsOutOfView(MGElement element)
    {
        int top = element.LayoutBounds.Top - (int)Math.Round(_viewer.VerticalOffset);
        return top >= _viewer.ContentViewport.Bottom || top + element.LayoutBounds.Height <= _viewer.ContentViewport.Top;
    }

    /// <summary>The keys held for some frames then released; whether the game saw <paramref name="watched"/> on any of them.</summary>
    private bool Hold(Keys watched, int frames, params Keys[] keys)
    {
        string action = Act + watched;
        if (!_mappings.TryGet(action, out _))
        {
            _mappings.AddInputMapping(new InputMapping
            {
                Name = action,
                ButtonBehavior = ButtonBehaviors.DigitalInput,
                KeyButton = new KeyButton(watched),
                AlternativeKeyButton = new KeyButton(),
            });
        }

        bool received = false;
        for (int i = 0; i < frames; i++)
        {
            Frame(keys);
            received |= _input.GetButtonState(action).IsKeyPressed;
        }

        Frame();
        return received;
    }

    private void ScrollAway()
    {
        _viewer.VerticalOffset = _viewer.MaxVerticalOffset;
        Frame();
        Frame();
    }

    /// <summary>One frame with the key down; whether the game saw it.</summary>
    private bool Press(Keys key)
    {
        _mappings.AddInputMapping(new InputMapping
        {
            Name = Act + _time,
            ButtonBehavior = ButtonBehaviors.DigitalInput,
            KeyButton = new KeyButton(key),
            AlternativeKeyButton = new KeyButton(),
        });
        string action = Act + _time;
        Frame(key);
        bool received = _input.GetButtonState(action).IsKeyPressed;
        Frame();
        return received;
    }

    private void Frame(params Keys[] keys)
    {
        _time += 16;
        var state = new KeyboardState(keys);
        var mouse = new MouseState(798, 598, 0, default, default, default, default, default);
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_time), TimeSpan.FromMilliseconds(16), mouse, state));
        _desktop.Update();
        _keyboard.Update(state);
        _mouse.Update(mouse);
        _mappings.Update(_keyboard, _mouse, _pads, 1f / 60f);
    }

    private sealed class DesktopUi(MGDesktop desktop) : IUIViewRuntime
    {
        public float UIScale => 1f;
        public bool HasModalInput => false;
        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => UIRoot.IsKeyboardCapturedBy(desktop);
        public UIViewInputState InputState => new(IsPointerOverUI, IsPointerCaptured, IsKeyboardCaptured, HasModalInput);
        public UIViewMetrics Metrics => new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);
        public void Update(GameTime gameTime) { }
        public void Draw() { }
        public void UpdateMetrics(UIViewMetrics metrics) { }
        public void PushScreen(IUIScreen screen) { }
        public IUIScreen PopScreen() => null;
        public void RemoveScreen(IUIScreen screen) { }
        public void Dispose() { }
    }

    private sealed class Surface : IRenderSurface
    {
        public bool IsBackBuffer => false;
        public Rectangle ViewportRect => new(0, 0, 640, 480);
        public RenderTarget2D RenderTarget => null;
        public void Apply(GraphicsDevice graphicsDevice) { }
        public void Restore(GraphicsDevice graphicsDevice) { }
    }
}
