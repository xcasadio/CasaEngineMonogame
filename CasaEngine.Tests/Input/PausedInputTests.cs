using System.Reflection;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.DebugTools;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>What the game receives while paused, stepped or observed by a tool (design D4 of add-debug-tools-foundation).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class PausedInputTests
{
    private const float Step = 1f / 60f;

    private sealed class Devices : IKeyboardStateProvider, IMouseStateProvider, IGamePadStateProvider
    {
        public Keys[] Down { get; set; } = [];
        public MouseState Mouse { get; set; }
        public bool PadA { get; set; }

        KeyboardState IKeyboardStateProvider.GetState() => new(Down);

        MouseState IMouseStateProvider.GetState() => Mouse;

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => new(
                new GamePadThumbSticks(),
                new GamePadTriggers(),
                new GamePadButtons(PadA && playerIndex == PlayerIndex.One ? Buttons.A : 0),
                new GamePadDPad());
    }

    private sealed class Rig
    {
        private TimeSpan _total;

        public Rig()
        {
            var headless = new HeadlessGameRig();
            Game = headless.Game;
            Input = new InputComponent(Game);
            Input.SetProviders(Devices, Devices, Devices);
        }

        public Devices Devices { get; } = new();
        public CasaEngineGame Game { get; }
        public InputComponent Input { get; }
        public SimulationClock Clock => Game.SimulationClock;

        public void Frame()
        {
            var elapsed = TimeSpan.FromMilliseconds(20);
            _total += elapsed;
            Input.Update(Clock.BeginFrame(new GameTime(_total, elapsed), Step));
        }

        public void StepFrame()
        {
            Clock.RequestSteps(1);
            Frame();
        }
    }

    private static MouseState Mouse(int x, int y, int wheel = 0, ButtonState left = ButtonState.Released)
        => new(x, y, wheel, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [Fact]
    public void ThePauseOfTheClock_StopsTheRumbleOfThePads()
    {
        var rig = new Rig();
        rig.Game.GetType().GetField("<InputComponent>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(rig.Game, rig.Input);
        var output = new List<float>();
        var pad = rig.Input.GamePadManager.GetGamePad(PlayerIndex.One);
        pad.VibrationOutput = (_, left, _) => output.Add(left);
        pad.SetVibration(0.5f, 0.5f);

        rig.Clock.Pause();
        rig.StepFrame();
        rig.Clock.Resume();

        Assert.Equal([0.5f, 0f, 0.5f], output);
    }

    [Fact]
    public void TheMenuOfTheTools_OpensFromTheRealKeyboardAndThenTakesIt()
    {
        var rig = new Rig();
        rig.Game.DebugTools.IsEnabled = true;
        rig.Game.CreateDebugMenuHost = () => new DebugToolsMenuTests.Host();

        rig.Devices.Down = [Keys.F10];
        rig.Frame();
        Assert.True(rig.Game.IsDebugMenuOpen);
        Assert.True(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.F10));

        rig.Devices.Down = [Keys.A];
        rig.Frame();
        Assert.False(rig.Input.KeyboardManager.IsKeyPressed(Keys.A));

        // Read on the real keyboard: the key closes the menu that holds it, paused too.
        rig.Clock.Pause();
        rig.Devices.Down = [Keys.F10];
        rig.Frame();
        Assert.False(rig.Game.IsDebugMenuOpen);
    }

    [Fact]
    public void AKeyHeldOverTwoSteps_IsPressedAtTheFirstAndOnlyHeldAtTheSecond()
    {
        var rig = new Rig();
        rig.Clock.Pause();
        rig.Frame();
        rig.Devices.Down = [Keys.A];

        rig.StepFrame();
        Assert.True(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.A));

        rig.Frame();
        Assert.False(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.A));
        rig.StepFrame();

        Assert.False(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.A));
        Assert.True(rig.Input.KeyboardManager.IsKeyHeld(Keys.A));
    }

    [Fact]
    public void Paused_NothingIsPressedAgainAndHeldKeysStayHeld()
    {
        var rig = new Rig();
        rig.Devices.Down = [Keys.A];
        rig.Frame();
        Assert.True(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.A));

        rig.Clock.Pause();
        for (int i = 0; i < 3; i++)
        {
            rig.Frame();
            Assert.False(rig.Input.KeyboardManager.IsKeyJustPressed(Keys.A));
            Assert.True(rig.Input.KeyboardManager.IsKeyPressed(Keys.A));
        }

        rig.Devices.Down = [Keys.B];
        rig.Frame();

        Assert.False(rig.Input.KeyboardManager.IsKeyPressed(Keys.B));
        Assert.True(rig.Input.KeyboardManager.IsKeyPressed(Keys.A));
        Assert.False(rig.Input.KeyboardManager.IsKeyReleased(Keys.A));
    }

    [Fact]
    public void TheWheelAndTheMouseMovedWhilePaused_MakeNoMovementOnResume()
    {
        var rig = new Rig();
        rig.Devices.Mouse = Mouse(10, 10);
        rig.Frame();
        rig.Frame();
        rig.Clock.Pause();
        rig.Devices.Mouse = Mouse(300, 200, wheel: 480);
        rig.Frame();
        Assert.Equal(new Point(10, 10), rig.Input.MouseManager.Position);
        Assert.Equal(0, rig.Input.MouseManager.WheelDelta);

        rig.Clock.Resume();
        rig.Frame();

        Assert.Equal(new Point(300, 200), rig.Input.MouseManager.Position);
        Assert.Equal(0f, rig.Input.MouseManager.DeltaX);
        Assert.Equal(0f, rig.Input.MouseManager.DeltaY);
        Assert.Equal(0, rig.Input.MouseManager.WheelDelta);
    }

    [Fact]
    public void APadButtonPressedWhilePaused_IsSeenByTheNextStepOnly()
    {
        var rig = new Rig();
        rig.Frame();
        rig.Clock.Pause();
        rig.Devices.PadA = true;
        rig.Frame();
        var pad = rig.Input.GamePadManager.GetGamePad(PlayerIndex.One);
        Assert.False(pad.APressed);

        rig.StepFrame();
        Assert.True(pad.AJustPressed);
        rig.Frame();

        Assert.False(pad.AJustPressed);
        Assert.True(pad.APressed);
    }

    [Fact]
    public void AKeyboardTakenByATool_LooksReleasedOnceToTheGame()
    {
        var rig = new Rig();
        rig.Devices.Down = [Keys.A];
        rig.Frame();

        rig.Game.DebugInputCapture = DebugInputCapture.Keyboard;
        rig.Frame();
        Assert.True(rig.Input.KeyboardManager.IsKeyReleased(Keys.A));
        rig.Frame();

        Assert.False(rig.Input.KeyboardManager.IsKeyReleased(Keys.A));
        Assert.False(rig.Input.KeyboardManager.IsKeyPressed(Keys.A));
    }

    [Fact]
    public void AMouseTakenByATool_StaysWhereItWasWithItsButtonsReleased()
    {
        var rig = new Rig();
        rig.Devices.Mouse = Mouse(10, 10, wheel: 120, left: ButtonState.Pressed);
        rig.Frame();

        rig.Game.DebugInputCapture = DebugInputCapture.Mouse;
        rig.Devices.Mouse = Mouse(300, 200, wheel: 480, left: ButtonState.Pressed);
        rig.Frame();

        Assert.True(rig.Input.MouseManager.LeftButtonJustReleased);
        Assert.Equal(new Point(10, 10), rig.Input.MouseManager.Position);
        Assert.Equal(120, rig.Input.MouseManager.WheelValue);
        Assert.Equal(0, rig.Input.MouseManager.WheelDelta);

        rig.Game.DebugInputCapture = DebugInputCapture.None;
        rig.Devices.Mouse = Mouse(300, 200, wheel: 480);
        rig.Frame();

        Assert.Equal(new Point(300, 200), rig.Input.MouseManager.Position);
        Assert.Equal(0f, rig.Input.MouseManager.DeltaX);
        Assert.Equal(0, rig.Input.MouseManager.WheelDelta);
    }

    [Fact]
    public void TheGamePad_StaysWithTheGameWhenAToolTakesTheKeyboardAndTheMouse()
    {
        var rig = new Rig();
        rig.Frame();
        rig.Game.DebugInputCapture = DebugInputCapture.Keyboard | DebugInputCapture.Mouse;
        rig.Devices.PadA = true;

        rig.Frame();

        Assert.True(rig.Input.GamePadManager.GetGamePad(PlayerIndex.One).AJustPressed);
    }
}
