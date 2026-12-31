using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using XnaButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Input;

/// <summary>The actions of a player ignore the keyboard and the mouse the interface has taken, not the gamepad.</summary>
public sealed class PlayerInputUiCaptureTests
{
    private const string Jump = "Jump";
    private const string Fire = "Fire";
    private const string Look = "Look";

    private readonly KeyboardManager _keyboard = new();
    private readonly MouseManager _mouse = new();
    private readonly GamePadManager _pads = new();
    private readonly InputMappingManager _mappings = new();
    private readonly PadProvider _pad = new();
    private readonly FakeUi _ui = new();
    private readonly PlayerInput _input;

    public PlayerInputUiCaptureTests()
    {
        _mappings.AddInputMapping(new InputMapping
        {
            Name = Jump,
            ButtonBehavior = ButtonBehaviors.DigitalInput,
            KeyButton = new KeyButton(Keys.Space),
            AlternativeKeyButton = new KeyButton(Buttons.A),
        });
        _mappings.AddInputMapping(new InputMapping
        {
            Name = Fire,
            ButtonBehavior = ButtonBehaviors.DigitalInput,
            KeyButton = new KeyButton(MouseButtons.LeftButton),
            AlternativeKeyButton = new KeyButton(),
        });
        _mappings.AddInputMapping(new InputMapping
        {
            Name = Look,
            ButtonBehavior = ButtonBehaviors.AnalogInput,
            AnalogAxis = AnalogAxis.MouseWheel,
            KeyButton = new KeyButton(),
            AlternativeKeyButton = new KeyButton(),
        });
        _input = CreateInput(assigned: true);
    }

    [Fact]
    public void ACapturedKeyboard_IsIgnored_ButTheGamePadIsNot()
    {
        _pad.Connected = true;
        _ui.KeyboardCaptured = true;

        Update(keys: [Keys.Space]);
        Assert.False(_input.GetButtonState(Jump).IsKeyPressed);

        _pad.Down = Buttons.A;
        Update(keys: [Keys.Space]);
        Assert.True(_input.GetButtonState(Jump).IsKeyPressed);
        Assert.True(_input.GetButtonState(Jump).IsKeyJustPressed);
    }

    [Fact]
    public void ACapturedKeyboard_LeavesTheMouseActions_WithoutAGamePad()
    {
        _ui.KeyboardCaptured = true;

        Update(leftDown: true);

        Assert.True(_input.GetButtonState(Fire).IsKeyPressed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClickOnTheInterface_DoesNotFireTheMouseActions(bool padConnected)
    {
        _pad.Connected = padConnected;
        _ui.PointerOver = () => true;

        Update(leftDown: true, wheel: 120);

        Assert.False(_input.GetButtonState(Fire).IsKeyPressed);
        Assert.False(_input.GetButtonState(Fire).IsKeyJustPressed);
        Assert.Equal(0f, _input.GetButtonState(Look).Value);
    }

    [Fact]
    public void AClickOutsideTheInterface_FiresTheMouseActions()
    {
        Update(leftDown: true, wheel: 120);

        Assert.True(_input.GetButtonState(Fire).IsKeyJustPressed);
        Assert.NotEqual(0f, _input.GetButtonState(Look).Value);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AFullScreenDisplay_TakesTheClick_UnlessItIsNotHitTestVisible(bool isHitTestVisible, bool fires)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480) { IsHitTestVisible = isHitTestVisible };
        window.SetContent(new MGTextBlock(window, "HUD"));
        desktop.Windows.Add(window);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);
        _ui.PointerOver = () => desktop.Windows.Any(w => w.HoveredElement != null);

        Update(leftDown: true);

        Assert.Equal(fires, _input.GetButtonState(Fire).IsKeyPressed);
    }

    [Fact]
    public void AKeyOrButtonStillHeldWhenTheCaptureEnds_IsNotJustPressed()
    {
        _pad.Connected = true;
        _ui.KeyboardCaptured = true;
        _ui.PointerOver = () => true;
        Update(keys: [Keys.Space], leftDown: true);
        _ui.KeyboardCaptured = false;
        _ui.PointerOver = () => false;

        Update(keys: [Keys.Space], leftDown: true);

        foreach (string action in new[] { Jump, Fire })
        {
            Assert.True(_input.GetButtonState(action).IsKeyPressed);
            Assert.False(_input.GetButtonState(action).IsKeyJustPressed);
        }
    }

    [Fact]
    public void APlayerWithoutAView_ReadsEverythingAsBefore()
    {
        PlayerInput unassigned = CreateInput(assigned: false);
        _pad.Connected = true;
        _ui.KeyboardCaptured = true;
        _ui.PointerOver = () => true;

        Update(keys: [Keys.Space], leftDown: true);

        Assert.True(unassigned.GetButtonState(Jump).IsKeyJustPressed);
        Assert.True(unassigned.GetButtonState(Fire).IsKeyJustPressed);
    }

    private PlayerInput CreateInput(bool assigned)
    {
        var viewManager = new ViewManager();
        var router = new InputRouter(viewManager);
        var surface = new Surface();
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), surface)
        {
            UIView = _ui,
        };
        viewManager.Add(view);
        if (assigned)
        {
            router.AssignPlayer(PlayerIndex.One, view.Id);
        }

        return new PlayerInput(
            new PlayerController { IsInputEnable = true }, _keyboard, _mouse, _pads, _mappings, () => router);
    }

    private void Update(Keys[] keys = null, bool leftDown = false, int wheel = 0)
    {
        _pads.Update(_pad, 0.016f);
        _keyboard.Update(new KeyboardState(keys ?? []));
        var left = leftDown ? XnaButtonState.Pressed : XnaButtonState.Released;
        _mouse.Update(new MouseState(5, 5, wheel, left, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released));
        _mappings.Update(_keyboard, _mouse, _pads, 1f / 60f);
    }

    private sealed class PadProvider : IGamePadStateProvider
    {
        public bool Connected { get; set; }
        public Buttons Down { get; set; }

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => Connected ? new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, Down) : default;
    }

    private sealed class FakeUi : IUIViewRuntime
    {
        public Func<bool> PointerOver { get; set; } = static () => false;
        public bool KeyboardCaptured { get; set; }

        public bool IsPointerOverUI => PointerOver();
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => KeyboardCaptured;
        public bool HasModalInput => false;
        public UIViewInputState InputState => new(IsPointerOverUI, false, KeyboardCaptured, false);
        public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);

        public void Update(GameTime gameTime)
        {
        }

        public void Draw()
        {
        }

        public void UpdateMetrics(UIViewMetrics metrics) => Metrics = metrics;

        public void PushScreen(IUIScreen screen)
        {
        }

        public IUIScreen PopScreen() => null;

        public void RemoveScreen(IUIScreen screen)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class Surface : IRenderSurface
    {
        public bool IsBackBuffer => false;
        public Rectangle ViewportRect => new(0, 0, 640, 480);
        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }
}
