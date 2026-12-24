using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using PadButtons = Microsoft.Xna.Framework.Input.Buttons;
using XnaButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Input;

/// <summary>
/// What is held when a view gets its inputs back is held, never newly pressed (ADR-0430). A game registers the source of its
/// window as the fallback only: while a modal screen is open, its gameplay reads empty states.
/// </summary>
public class InputReturnTests
{
    [Fact]
    public void AKeyHeldWhenAModalCloses_IsHeld_NotNewlyPressed()
    {
        var rig = new Rig();
        rig.Frame();
        rig.IsModalOpen = true;
        rig.Frame();
        rig.Frame(Keys.D);
        Assert.False(rig.Keyboard.IsKeyPressed(Keys.D));

        rig.IsModalOpen = false;
        rig.Frame(Keys.D);
        AssertHeld();
        rig.Frame(Keys.D);
        AssertHeld();

        void AssertHeld()
        {
            Assert.True(rig.Keyboard.IsKeyPressed(Keys.D));
            Assert.True(rig.Keyboard.IsKeyHeld(Keys.D));
            Assert.False(rig.Keyboard.IsKeyJustPressed(Keys.D));
            Assert.False(rig.Keyboard.IsAnyKeyJustPressed());
            Assert.True(rig.Input.IsActionPressed("Attack"));
            Assert.False(rig.Input.IsActionJustPressed("Attack"));
            Assert.False(rig.Input.IsActionJustPressed("Any"));
            Assert.False(rig.Shared.GetButtonState("SharedAttack").IsKeyJustPressed);
        }
    }

    /// <summary>The snapshot of that frame went to the interface first: the press that closes the screen is not one for the game.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AKeyThatClosesTheModalOnItsOwnFrame_IsNotNewlyPressed(bool viewHasItsOwnSource)
    {
        var rig = new Rig(viewHasItsOwnSource);
        rig.IsModalOpen = true;
        rig.Frame();
        rig.Frame();

        rig.IsModalOpen = false;
        rig.Frame(Keys.D);

        Assert.True(rig.Input.IsActionPressed("Attack"));
        Assert.False(rig.Keyboard.IsKeyJustPressed(Keys.D));
        Assert.False(rig.Input.IsActionJustPressed("Attack"));
        Assert.False(rig.Input.IsActionJustPressed("Any"));
    }

    [Fact]
    public void AfterARelease_ANewPressCounts()
    {
        var rig = new Rig();
        rig.IsModalOpen = true;
        rig.Frame(Keys.D);
        rig.IsModalOpen = false;
        rig.Frame(Keys.D);

        rig.Frame();
        Assert.True(rig.Keyboard.IsKeyReleased(Keys.D));
        rig.Frame(Keys.D);

        Assert.True(rig.Keyboard.IsKeyJustPressed(Keys.D));
        Assert.True(rig.Input.IsActionJustPressed("Attack"));
        Assert.True(rig.Input.IsActionJustPressed("Any"));
        Assert.True(rig.Shared.GetButtonState("SharedAttack").IsKeyJustPressed);
    }

    [Fact]
    public void APressRightAfterTheReturn_Counts_EvenWithAnotherKeyHeld()
    {
        var rig = new Rig();
        rig.IsModalOpen = true;
        rig.Frame(Keys.Right);
        rig.IsModalOpen = false;
        rig.Frame(Keys.Right);
        Assert.True(rig.Input.IsActionPressed("Right"));

        rig.Frame(Keys.Right, Keys.D);

        Assert.True(rig.Input.IsActionPressed("Right"));
        Assert.False(rig.Input.IsActionJustPressed("Right"));
        Assert.True(rig.Input.IsActionJustPressed("Attack"));
        Assert.True(rig.Input.IsActionJustPressed("Any"));
    }

    [Fact]
    public void AKeyReleasedOnTheReturn_IsNotReportedAsReleased()
    {
        var rig = new Rig();
        rig.IsModalOpen = true;
        rig.Frame(Keys.D);
        rig.IsModalOpen = false;
        rig.Frame();

        Assert.False(rig.Keyboard.IsKeyReleased(Keys.D));
        rig.Frame(Keys.D);
        Assert.True(rig.Input.IsActionJustPressed("Attack"));
    }

    [Fact]
    public void AMouseButtonHeldWhenAModalCloses_IsHeld_NotNewlyPressed()
    {
        var rig = new Rig();
        rig.IsModalOpen = true;
        rig.Frame();
        rig.LeftButton = XnaButtonState.Pressed;
        rig.Frame();
        rig.IsModalOpen = false;
        rig.Frame();

        Assert.True(rig.Mouse.LeftButtonPressed);
        Assert.False(rig.Mouse.LeftButtonJustPressed);
        Assert.True(rig.Input.IsActionPressed("Click"));
        Assert.False(rig.Input.IsActionJustPressed("Click"));

        rig.LeftButton = XnaButtonState.Released;
        rig.Frame();
        rig.LeftButton = XnaButtonState.Pressed;
        rig.Frame();
        Assert.True(rig.Mouse.LeftButtonJustPressed);
        Assert.True(rig.Input.IsActionJustPressed("Click"));
    }

    [Fact]
    public void TheMouse_DoesNotJump_WhenTheInputsStopNorWhenTheyReturn()
    {
        var rig = new Rig { MousePosition = new Point(400, 300), Wheel = 1200 };
        rig.Frame();
        rig.Frame();
        rig.IsModalOpen = true;
        rig.Frame();
        AssertStill();
        rig.Frame();
        rig.MousePosition = new Point(420, 310);
        rig.Wheel = 1320;
        rig.IsModalOpen = false;
        rig.Frame();
        AssertStill();

        rig.MousePosition = new Point(425, 308);
        rig.Wheel = 1440;
        rig.Frame();
        Assert.Equal(5f, rig.Mouse.DeltaX);
        Assert.Equal(-2f, rig.Mouse.DeltaY);
        Assert.Equal(120, rig.Mouse.WheelDelta);

        void AssertStill()
        {
            Assert.Equal(0f, rig.Mouse.DeltaX);
            Assert.Equal(0f, rig.Mouse.DeltaY);
            Assert.False(rig.Mouse.HasMoved);
            Assert.Equal(0, rig.Mouse.WheelDelta);
        }
    }

    /// <summary>The gamepads are not routed: nothing is taken from them while a modal screen is open, so nothing returns.</summary>
    [Fact]
    public void TheGamePad_IsUnchanged()
    {
        var rig = new Rig();
        rig.IsModalOpen = true;
        rig.Frame();
        rig.Pad = PadButtons.A;
        rig.Frame();
        Assert.True(rig.Input.IsActionJustPressed("Attack"));
        rig.IsModalOpen = false;
        rig.Frame();
        Assert.True(rig.Input.IsActionPressed("Attack"));
        Assert.False(rig.Input.IsActionJustPressed("Attack"));

        // A press of the gamepad on the very frame of the return is new.
        rig.Pad = 0;
        rig.IsModalOpen = true;
        rig.Frame();
        rig.IsModalOpen = false;
        rig.Pad = PadButtons.A;
        rig.Frame();
        Assert.True(rig.Input.IsActionJustPressed("Attack"));
    }

    [Fact]
    public void ASequence_DoesNotCountAnActionHeldAtTheReturn()
    {
        var rig = new Rig();
        rig.Frame(Keys.Right);
        rig.Frame();
        rig.IsModalOpen = true;
        rig.Frame();
        rig.Frame(Keys.Right);
        rig.IsModalOpen = false;
        rig.Frame(Keys.Right);
        Assert.False(rig.Input.IsActionJustPressed("Dash"));
        Assert.True(rig.Input.IsActionPressed("Right"));
        for (int frame = 0; frame < 12; frame++)
        {
            rig.Frame(Keys.Right);
            Assert.False(rig.Input.IsActionJustPressed("Dash"));
        }

        rig.Frame();
        rig.Frame(Keys.Right);
        Assert.False(rig.Input.IsActionJustPressed("Dash"));
        rig.Frame();
        rig.Frame(Keys.Right);
        Assert.True(rig.Input.IsActionJustPressed("Dash"));
    }

    [Fact]
    public void AKeyHeldAcrossAChangeOfActiveView_StaysHeld_AndAClickOnTheNewViewCounts()
    {
        var rig = new Rig(viewHasItsOwnSource: true, hasSecondView: true) { MousePosition = new Point(10, 10) };
        rig.Frame();
        rig.Frame(Keys.D);
        Assert.True(rig.Keyboard.IsKeyJustPressed(Keys.D));

        rig.MousePosition = new Point(1010, 10);
        rig.LeftButton = XnaButtonState.Pressed;
        rig.Frame(Keys.D);
        Assert.Equal(rig.SecondView!.Id, rig.Component.CurrentViewInputContext.ViewId);
        Assert.True(rig.Keyboard.IsKeyHeld(Keys.D));
        Assert.False(rig.Keyboard.IsKeyJustPressed(Keys.D));
        Assert.True(rig.Mouse.LeftButtonJustPressed);

        rig.LeftButton = XnaButtonState.Released;
        rig.MousePosition = new Point(10, 10);
        rig.Frame(Keys.D);
        Assert.Equal(rig.View.Id, rig.Component.CurrentViewInputContext.ViewId);
        Assert.False(rig.Input.IsActionJustPressed("Attack"));
        Assert.True(rig.Input.IsActionPressed("Attack"));
    }

    [Fact]
    public void AKeyPressedWhileAnotherViewIsModal_IsHeldWhenTheFirstViewReturns()
    {
        var rig = new Rig(viewHasItsOwnSource: true, hasSecondView: true) { MousePosition = new Point(10, 10) };
        rig.Frame();
        rig.IsSecondModalOpen = true;
        rig.Frame();
        rig.IsSecondModalOpen = false;
        rig.Frame(Keys.D);

        Assert.Equal(rig.View.Id, rig.Component.CurrentViewInputContext.ViewId);
        Assert.True(rig.Input.IsActionPressed("Attack"));
        Assert.False(rig.Input.IsActionJustPressed("Attack"));
    }

    [Fact]
    public void TheReturn_AllocatesNothing()
    {
        var rig = new Rig();
        var cycle = new[] { new KeyboardState(Keys.D), new KeyboardState() };
        for (int i = 0; i < 20; i++)
        {
            Cycle(i);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 200; i++)
        {
            Cycle(i);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Cycle(int index)
        {
            rig.IsModalOpen = index % 2 == 0;
            rig.Frame(cycle[index / 2 % 2]);
        }
    }

    /// <summary>The input component of a game that never started, with one view and, on request, a second one on its right.</summary>
    private sealed class Rig : IWindowInputSource, IGamePadStateProvider
    {
        private readonly GameTime _time = new(TimeSpan.Zero, TimeSpan.FromSeconds(0.05));
        private readonly StubUi _ui = new();
        private readonly StubUi _secondUi = new();
        private KeyboardState _keyboard;

        public Rig(bool viewHasItsOwnSource = false, bool hasSecondView = false)
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            Component = new InputComponent(game);
            Component.SetProviders(null!, null!, this);
            var views = new ViewManager();
            Component.InputRouter = new InputRouter(views);
            Component.InputRouter.RegisterFallbackInput(this);
            View = AddView(views, new Rectangle(0, 0, 1000, 800), _ui);
            Component.InputRouter.AssignPlayer(PlayerIndex.One, View.Id);
            if (viewHasItsOwnSource)
            {
                Component.InputRouter.RegisterViewInput(View.Id, this);
            }

            if (hasSecondView)
            {
                SecondView = AddView(views, new Rectangle(1000, 0, 1000, 800), _secondUi);
                Component.InputRouter.RegisterViewInput(SecondView.Id, this);
            }

            Shared.AddInputMapping(Action("SharedAttack", new KeyButton(Keys.D)));
            Component.PlayerInputMappings.Load(() =>
            {
                var mapping = new ButtonsMapping { Name = "game" };
                mapping.Buttons.Add(Action("Attack", new KeyButton(Keys.D), new KeyButton(PadButtons.A)));
                mapping.Buttons.Add(Action("Right", new KeyButton(Keys.Right)));
                mapping.Buttons.Add(Action("Click", new KeyButton(MouseButtons.LeftButton)));
                mapping.Buttons.Add(Action("Any", new KeyButton { InputDevice = InputDevices.AnyKey }));
                mapping.Sequences.Add(new InputSequence("Dash", new[] { InputSequenceStep.Press("Right"), InputSequenceStep.Press("Right", 0.5f) }));
                return mapping;
            });
            Input = new PlayerInput(new PlayerController(), Component);
        }

        public InputComponent Component { get; }
        public PlayerInput Input { get; }
        public RenderView View { get; }
        public RenderView? SecondView { get; }
        public KeyboardManager Keyboard => Component.KeyboardManager;
        public MouseManager Mouse => Component.MouseManager;
        public InputMappingManager Shared => Component.InputMappingManager;
        public bool IsModalOpen { set => _ui.HasModalInput = value; }
        public bool IsSecondModalOpen { set => _secondUi.HasModalInput = value; }
        public Point MousePosition { get; set; }
        public int Wheel { get; set; }
        public XnaButtonState LeftButton { get; set; }
        public PadButtons Pad { get; set; }

        public void Frame(params Keys[] keys) => Frame(new KeyboardState(keys));

        public void Frame(KeyboardState keyboard)
        {
            _keyboard = keyboard;
            Component.Update(_time);
        }

        public WindowInputSnapshot GetSnapshot() => new(_keyboard, new MouseState(
            MousePosition.X, MousePosition.Y, Wheel, LeftButton, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released));

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => new(Vector2.Zero, Vector2.Zero, 0f, 0f, playerIndex == PlayerIndex.One ? Pad : 0);

        private static InputMapping Action(string name, KeyButton button, KeyButton? alternative = null)
            => new() { Name = name, KeyButton = button, AlternativeKeyButton = alternative ?? new KeyButton() };

        private static RenderView AddView(ViewManager views, Rectangle bounds, IUIViewRuntime ui)
        {
            var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new StubSurface(bounds))
            {
                Host = new StubHost(bounds),
                UIView = ui,
            };
            views.Add(view);
            return view;
        }
    }

    private sealed class StubSurface(Rectangle bounds) : IRenderSurface
    {
        public bool IsBackBuffer => false;
        public Rectangle ViewportRect { get; } = new(0, 0, bounds.Width, bounds.Height);
        public RenderTarget2D? RenderTarget => null;
        public void Apply(GraphicsDevice graphicsDevice) { }
        public void Restore(GraphicsDevice graphicsDevice) { }
    }

    private sealed class StubHost(Rectangle bounds) : IViewHost, IViewScreenBoundsHost
    {
        public ViewId ViewId => ViewId.Empty;
        public int Width => bounds.Width;
        public int Height => bounds.Height;
        public bool IsVisible => true;
        public Rectangle ScreenBounds => bounds;
        public event Action<IViewHost, int, int>? Resized;
        public event Action<IViewHost>? Closed;
        public void NotifyResized(int newWidth, int newHeight) => Resized?.Invoke(this, newWidth, newHeight);
        public void Dispose() => Closed?.Invoke(this);
    }

    private sealed class StubUi : IUIViewRuntime
    {
        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => false;
        public bool HasModalInput { get; set; }
        public UIViewInputState InputState => new(false, false, false, HasModalInput);
        public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);
        public void Update(GameTime gameTime) { }
        public void Draw() { }
        public void UpdateMetrics(UIViewMetrics metrics) => Metrics = metrics;
        public void PushScreen(IUIScreen screen) { }
        public IUIScreen? PopScreen() => null;
        public void RemoveScreen(IUIScreen screen) { }
        public void Dispose() { }
    }
}
