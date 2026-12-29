using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using XnaButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.Input;

/// <summary>
/// What the player and the game read while dialogue boxes are open (ADR-0569): a box can block the player, and the press a
/// non-modal box used is hidden until its release. Each frame runs in the order of the game: the UI, then the
/// <see cref="InputComponent"/>. The game reads the devices of the frame before.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueBoxInputTests
{
    private const string Act = "Act";
    private const string Fire = "Fire";

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack;
    private readonly UINavigationInput _navigation;
    private readonly Devices _devices = new();
    private readonly InputComponent _input;
    private readonly InputMapping _act;
    private readonly FakeUi _ui;
    private readonly InputRouter _router;
    private readonly PlayerInput _player;
    private int _frame;

    public DialogueBoxInputTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _stack = new ScreenStack(null, _desktop);
        _ui = new FakeUi(_stack);

        _input = new InputComponent(new HeadlessGameRig().Game);
        _input.SetProviders(_devices, _devices, _devices);
        _act = Digital(Act, new KeyButton(Keys.Z), new KeyButton(Buttons.A));
        _input.InputMappingManager.AddInputMapping(_act);
        _input.InputMappingManager.AddInputMapping(Digital(Fire, new KeyButton(MouseButtons.LeftButton), new KeyButton()));

        var viewManager = new ViewManager();
        var view = new RenderView(new World(), new PerspectiveCameraComponent(), new Surface()) { UIView = _ui };
        viewManager.Add(view);
        _router = new InputRouter(viewManager);
        _router.AssignPlayer(PlayerIndex.One, view.Id);
        _input.InputRouter = _router;
        _player = new PlayerInput(new PlayerController { IsInputEnable = true }, _input);

        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Digital("Submit", new KeyButton(Keys.Z), new KeyButton(Buttons.A)));
        mapping.Buttons.Add(Digital("Cancel", new KeyButton(Keys.X), new KeyButton()));
        mapping.Buttons.Add(Digital("NavigateUp", new KeyButton(Keys.Up), new KeyButton()));
        mapping.Buttons.Add(Digital("NavigateDown", new KeyButton(Keys.Down), new KeyButton()));
        mapping.Buttons.Add(Digital("NavigateLeft", new KeyButton(Keys.Left), new KeyButton()));
        mapping.Buttons.Add(Digital("NavigateRight", new KeyButton(Keys.Right), new KeyButton()));
        _navigation = new UINavigationInput(_desktop, mapping);
        _navigation.SubmitOrCancelActionPressed =
            action => UIRoot.HandleSubmitOrCancel(_stack, action, _navigation, _input);
    }

    // ---- Blocking the player ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABox_BlocksOrLeavesTheThreeDevices(bool blocks)
    {
        _devices.Connected = true;
        var (screen, _) = Open(blocksPlayer: blocks, acceptsInput: false);
        Frame();
        _devices.Down = [Keys.Z];
        _devices.Pad = Buttons.X;
        _devices.Stick = new Vector2(1f, 0f);
        _devices.IsLeftDown = true;
        Frame();

        Assert.Equal(!blocks, _player.IsKeyboardAvailable);
        Assert.Equal(!blocks, _player.IsMouseAvailable);
        Assert.Equal(!blocks, _player.IsGamePadAvailable);
        Assert.Equal(!blocks, _player.IsKeyPressed(Keys.Z));
        Assert.Equal(!blocks, _player.LeftButtonPressed);
        Assert.Equal(!blocks, _player.IsButtonJustPressed(Buttons.X));
        Assert.Equal(blocks ? 0f : 1f, _player.ThumbStickLeft.X);
        Assert.Equal(!blocks, _player.GetButtonState(Act).IsKeyPressed);
        Assert.Equal(!blocks, _player.GetButtonState(Fire).IsKeyPressed);
        Assert.True(_player.IsGamePadConnected);

        _stack.Remove(screen);
        Assert.True(_player.IsKeyPressed(Keys.Z));
        Frame();
        Assert.False(_player.GetButtonState(Act).IsKeyJustPressed);
    }

    [Fact]
    public void ABoxBlocksThePlayer_ByDefault_AndAModalOneChangesNothing()
    {
        Assert.True(new DialogueScreen(new DialogueService(), static () => { }).BlocksPlayer);

        _devices.Connected = true;
        Open(modal: true);
        Frame();

        Assert.False(_stack.BlocksPlayer);
        Assert.True(_player.IsGamePadAvailable);
    }

    [Fact]
    public void Choices_AlwaysBlockThePlayer_SoTheStickMovesOnlyTheFocus()
    {
        _devices.Connected = true;
        var (_, service) = Open(blocksPlayer: false);
        Frame();
        Assert.True(_player.IsGamePadAvailable);

        service.ShowChoices(["Yes", "No"]);
        _devices.Stick = new Vector2(0f, -1f);
        Frame();
        Assert.Equal(Vector2.Zero, _player.ThumbStickLeft);

        service.ShowLine(new DialogueLine("Go."));
        Frame();
        Assert.Equal(-1f, _player.ThumbStickLeft.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExitOnInput_StillReadsTheDevices_WhileABoxBlocksThePlayer(bool isPad)
    {
        _devices.Connected = isPad;
        Open(blocksPlayer: true, acceptsInput: false);
        var watch = Watch(Digital("Skip", new KeyButton(Keys.Escape), new KeyButton(Buttons.Start)));
        Assert.True(watch.MoveNext());
        Frame();
        Assert.True(watch.MoveNext());

        _devices.Down = isPad ? [] : [Keys.Escape];
        _devices.Pad = isPad ? Buttons.Start : 0;
        Frame();

        Assert.False(watch.MoveNext());
    }

    // ---- The press a box used ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APressThatMovesABoxOn_IsNotReadByTheGame(bool isPad)
    {
        _devices.Connected = isPad;
        var (screen, _) = Open(blocksPlayer: false);
        var watch = Watch(Digital("Skip", new KeyButton(Keys.Z), new KeyButton(Buttons.A)));
        watch.MoveNext();
        Frame();

        Hold(isPad);
        Frame();
        Assert.False(screen.IsRevealing);
        AssertHidden();
        Assert.True(watch.MoveNext());
        Frame();
        AssertHidden();

        Release();
        Frame();
        AssertHidden();

        // The next press closes the box; then the game reads the one after.
        Hold(isPad);
        Frame();
        Assert.Empty(_stack.Screens);
        AssertHidden();
        Assert.True(watch.MoveNext());
        Release();
        Frame();
        Hold(isPad);
        Frame();
        Assert.True(_player.GetButtonState(Act).IsKeyJustPressed);
        Assert.False(watch.MoveNext());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APressThatChooses_IsNotReadByTheGame(bool isPad)
    {
        _devices.Connected = isPad;
        var (_, service) = Open(blocksPlayer: false);
        int selected = -1;
        service.ChoiceSelected += (_, e) => selected = e.SelectedIndex;
        service.ShowChoices(["Yes", "No"]);
        for (int i = 0; i < 4; i++)
        {
            Frame();
        }

        Hold(isPad);
        Frame();

        Assert.Equal(0, selected);
        Assert.True(_player.IsKeyboardAvailable);
        AssertHidden();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APressABoxDoesNotUse_IsReadByTheGame(bool isPad)
    {
        _devices.Connected = isPad;
        var (screen, _) = Open(blocksPlayer: false);
        screen.ContinueOnSubmit = false;
        Frame();

        Hold(isPad);
        Frame();

        Assert.True(screen.IsRevealing);
        Assert.True(_act.Pressed);
        Assert.True(_player.GetButtonState(Act).IsKeyJustPressed);
    }

    [Fact]
    public void APressWhileABoxOpensOrCloses_IsReadByTheGame()
    {
        var (screen, _) = Open(blocksPlayer: false);
        screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 10 };
        screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 10 };
        screen.Show();
        Frame();
        Hold(isPad: false);
        Frame();
        Assert.True(screen.IsOpening);
        Assert.True(_act.Pressed);

        Release();
        Frame();
        screen.Close();
        Hold(isPad: false);
        Frame();
        Assert.True(screen.IsClosing);
        Assert.True(_act.Pressed);
    }

    [Fact]
    public void APressAScreenLetsGoOn_IsHidden_OnlyWhenAnElementUsesIt()
    {
        _stack.PushBuilt(new PassingScreen());
        Frame();
        Hold(isPad: false);
        Frame();
        Assert.True(_act.Pressed);
        Release();
        Frame();

        var window = new MGWindow(_desktop, 0, 0, 100, 80);
        var button = new MGButton(window);
        int presses = 0;
        button.AddCommandHandler((_, _) => presses++);
        window.SetContent(button);
        _desktop.Windows.Add(window);
        Frame();
        button.Focus();
        Frame();
        Frame();
        Hold(isPad: false);
        Frame();
        Assert.Equal(1, presses);
        AssertHidden();
    }

    [Fact]
    public void APressNothingUsed_LeavesNothingToHideForTheNextOne()
    {
        var passing = new PassingScreen();
        _stack.PushBuilt(passing);
        Frame();
        Hold(isPad: false);
        Frame();
        Assert.True(_act.Pressed);
        Release();
        Frame();
        _stack.RemoveBuilt(passing);

        // No screen asks for this one to be hidden.
        var window = new MGWindow(_desktop, 0, 0, 100, 80);
        var button = new MGButton(window);
        int presses = 0;
        button.AddCommandHandler((_, _) => presses++);
        window.SetContent(button);
        _desktop.Windows.Add(window);
        Frame();
        button.Focus();
        Frame();
        Frame();
        Hold(isPad: false);
        Frame();
        Assert.Equal(1, presses);
        Assert.True(_act.Pressed);
    }

    [Fact]
    public void APadPressTheGameReadJustBeforeTheUI_IsTakenBack()
    {
        // Each reader polls the pad: a press between the two reads of a frame reaches the devices of the game first.
        _devices.Connected = true;
        Open(blocksPlayer: false);
        Frame();
        Hold(isPad: true);
        InputFrame();
        Assert.True(_act.Pressed);

        UIFrame();

        AssertHidden();
        Assert.False(_player.IsButtonJustPressed(Buttons.A));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldPress_StaysHidden_WhateverClosesOrOpens(bool isPad)
    {
        _devices.Connected = isPad;
        var (screen, _) = Open(blocksPlayer: false);
        Frame();
        Hold(isPad);
        Frame();

        _stack.Remove(screen);
        Frame();
        AssertHidden();

        // A modal menu: its view has no source of its own, so the game is given an empty keyboard.
        _router.RegisterFallbackInput(new FallbackSource(_devices));
        _ui.IsModal = true;
        Frame();
        Assert.False(_input.KeyboardManager.IsKeyPressed(Keys.Z));
        _ui.IsModal = false;
        Frame();
        AssertHidden();

        // Another world: another view, another router.
        _input.InputRouter = new InputRouter(new ViewManager());
        Frame();
        AssertHidden();

        Release();
        Frame();
        Hold(isPad);
        Frame();
        Assert.True(_act.Pressed);
        Assert.False(_act.PressedPreviousFrame);
    }

    [Fact]
    public void AKeyReadAsReleasedByAWindowWithoutFocus_IsReadAgain()
    {
        Open(blocksPlayer: false);
        Frame();
        Hold(isPad: false);
        Frame();
        AssertHidden();

        Release();
        Frame();
        Hold(isPad: false);
        InputFrame();

        Assert.True(_act.Pressed);
    }

    [Fact]
    public void AKeyReleasedWhileTheGameIsPaused_IsANewPressAfterwards()
    {
        Open(blocksPlayer: false);
        Frame();
        Hold(isPad: false);
        Frame();
        var clock = _game.SimulationClock;
        clock.Pause();
        clock.BeginFrame(new GameTime(), 1f / 60f);
        Release();
        InputFrame();
        clock.Resume();
        clock.BeginFrame(new GameTime(), 1f / 60f);

        Hold(isPad: false);
        InputFrame();

        Assert.True(_act.Pressed);
    }

    [Fact]
    public void TheOtherKeysAndTheRestOfThePad_AreStillRead()
    {
        _devices.Connected = true;
        Open(blocksPlayer: false);
        Frame();
        _devices.Pad = Buttons.A | Buttons.DPadLeft | Buttons.RightShoulder;
        _devices.Stick = new Vector2(1f, 0.5f);
        _devices.RightTrigger = 0.75f;
        _devices.Down = [Keys.Q];
        Frame();

        GamePadState pad = _input.GamePadManager.GamePadState(PlayerIndex.One);
        Assert.False(pad.IsButtonDown(Buttons.A));
        Assert.True(pad.IsConnected);
        Assert.True(pad.IsButtonDown(Buttons.DPadLeft));
        Assert.True(pad.IsButtonDown(Buttons.RightShoulder));
        Assert.Equal(new Vector2(1f, 0.5f), pad.ThumbSticks.Left);
        Assert.Equal(0.75f, pad.Triggers.Right);
        Assert.False(_input.GamePadManager.GetGamePad(PlayerIndex.One).RawState.IsButtonDown(Buttons.A));
        Assert.True(_input.KeyboardManager.IsKeyPressed(Keys.Q));
        AssertHidden();
    }

    [Fact]
    public void APressUsedByAModalBox_IsReadByTheDevices_AsBefore()
    {
        var (screen, _) = Open(modal: true);
        Frame();
        Hold(isPad: false);
        Frame();

        Assert.False(screen.IsRevealing);
        Assert.True(_input.KeyboardManager.IsKeyPressed(Keys.Z));
    }

    [Fact]
    public void FilteringAHeldPress_AllocatesNothing()
    {
        Open(blocksPlayer: false);
        Frame();
        _devices.Down = [Keys.Z, Keys.Q];
        Frame();
        AssertHidden();
        _devices.FreezeKeyboard();
        InputFrame();
        var time = new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(16));
        _input.Update(time);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            _input.Update(time);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        AssertHidden();
        Assert.Equal(0, allocated);
    }

    private void AssertHidden()
    {
        Assert.False(_input.KeyboardManager.IsKeyPressed(Keys.Z));
        Assert.False(_input.KeyboardManager.IsKeyReleased(Keys.Z));
        Assert.False(_input.GamePadManager.GetGamePad(PlayerIndex.One).ButtonPressed(Buttons.A));
        Assert.False(_act.Pressed);
        Assert.False(_player.GetButtonState(Act).IsKeyPressed);
    }

    private void Hold(bool isPad)
    {
        _devices.Down = isPad ? [] : [Keys.Z];
        _devices.Pad = isPad ? Buttons.A : 0;
    }

    private void Release()
    {
        _devices.Down = [];
        _devices.Pad = 0;
    }

    private (DialogueScreen Screen, DialogueService Service) Open(bool blocksPlayer = true, bool acceptsInput = true, bool modal = false)
    {
        var service = new DialogueService();
        DialogueScreen screen = null;
        screen = new DialogueScreen(service, () => _stack.Remove(screen))
        {
            Modal = modal,
            AcceptsInput = acceptsInput,
            BlocksPlayer = blocksPlayer,
            ShowCloseButton = false,
            CharactersPerSecond = 10f,
        };
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        _stack.PushBuilt(screen);
        screen.Show();
        service.ShowLine(new DialogueLine("A line that is typed slowly."));
        return (screen, service);
    }

    private System.Collections.IEnumerator Watch(InputMapping input)
        => new CutsceneInputWatch(
            new World().CutsceneDirector, [input], _input.KeyboardManager, _input.MouseManager, _input.GamePadManager,
            new CutsceneAsset { Name = "next" }).Run();

    private CasaEngine.Framework.Application.CasaEngineGame _game => (CasaEngine.Framework.Application.CasaEngineGame)_input.Game;

    private void Frame()
    {
        UIFrame();
        InputFrame();
    }

    private void UIFrame()
    {
        _frame++;
        var total = TimeSpan.FromMilliseconds(16 * _frame);
        _runtime.ApplyFrame(new UpdateBaseArgs(
            total,
            TimeSpan.FromMilliseconds(16),
            new MouseState(-100, -100, 0, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released),
            default));
        _desktop.Update();
        _navigation.NavigationDirections = _stack.NavigationDirections;
        _navigation.Update(total, _devices.IsHeld);
        _stack.Update(new GameTime(total, TimeSpan.FromMilliseconds(16)));
    }

    private void InputFrame()
        => _input.Update(new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));

    private static InputMapping Digital(string name, KeyButton first, KeyButton second)
        => new() { Name = name, ButtonBehavior = ButtonBehaviors.DigitalInput, KeyButton = first, AlternativeKeyButton = second };

    private sealed class Devices : IKeyboardStateProvider, IMouseStateProvider, IGamePadStateProvider
    {
        private KeyboardState? _frozen;

        public Keys[] Down { get; set; } = [];
        public Buttons Pad { get; set; }
        public Vector2 Stick { get; set; }
        public float RightTrigger { get; set; }
        public bool Connected { get; set; }
        public bool IsLeftDown { get; set; }

        public KeyboardState Keyboard => _frozen ?? new KeyboardState(Down);

        /// <summary>Gives the same state from now on: building one allocates.</summary>
        public void FreezeKeyboard() => _frozen = new KeyboardState(Down);

        public bool IsHeld(KeyButton input)
            => input.InputDevice == InputDevices.Keyboard ? Down.Contains(input.Key) : Connected && (Pad & input.GamePadButton) != 0;

        KeyboardState IKeyboardStateProvider.GetState() => Keyboard;

        MouseState IMouseStateProvider.GetState()
            => new(
                5, 5, 0, IsLeftDown ? XnaButtonState.Pressed : XnaButtonState.Released, XnaButtonState.Released,
                XnaButtonState.Released, XnaButtonState.Released, XnaButtonState.Released);

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => Connected && playerIndex == PlayerIndex.One
                ? new GamePadState(
                    new GamePadThumbSticks(Stick, Vector2.Zero),
                    new GamePadTriggers(0f, RightTrigger),
                    new GamePadButtons(Pad),
                    new GamePadDPad(
                        XnaButtonState.Released,
                        XnaButtonState.Released,
                        (Pad & Buttons.DPadLeft) != 0 ? XnaButtonState.Pressed : XnaButtonState.Released,
                        XnaButtonState.Released))
                : default;
    }

    /// <summary>A screen that lets a press go on to its elements, and wants it hidden from the game.</summary>
    private sealed class PassingScreen : IUIScreen, IUIScreenSubmitHandler
    {
        public UILayer Layer => UILayer.Menu;
        public bool IsModal => false;
        public bool BlocksViewsBelow => false;
        public bool HidesSubmitFromGame => true;
        public bool HandleSubmit() => false;
        public IEnumerable<MGWindow> GetWindows() => [];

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
        }
    }

    private sealed class FallbackSource(Devices devices) : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => new(devices.Keyboard, default);
    }

    private sealed class FakeUi(ScreenStack stack) : IUIViewRuntime
    {
        public bool IsModal { get; set; }
        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => false;
        public bool HasModalInput => IsModal;
        public bool BlocksPlayer => stack.BlocksPlayer;
        public UIViewInputState InputState => new(false, false, false, IsModal);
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
