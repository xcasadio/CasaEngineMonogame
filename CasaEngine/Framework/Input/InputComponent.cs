
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Input;

public class InputComponent : GameComponent
{
    private IKeyboardStateProvider _keyboardStateProvider;
    private IGamePadStateProvider _gamePadStateProvider;
    private IMouseStateProvider _mouseStateProvider;

    // What the last update gave to the gameplay, to know when its inputs return (ADR-0483).
    private bool _hadNoInputs;
    private bool _hadModalView;

    private readonly AxisManager _axisManager = new();
    public InputMappingManager InputMappingManager { get; } = new();

    /// <summary>The gameplay actions of each player (ADR-0464), read by <see cref="PlayerInput"/> before the shared list.</summary>
    public PlayerInputMappings PlayerInputMappings { get; }

    public MouseManager MouseManager { get; } = new();
    public KeyboardManager KeyboardManager { get; } = new();
    public GamePadManager GamePadManager { get; } = new();
    public ViewInputContext CurrentViewInputContext { get; private set; } = ViewInputContext.Empty;

    /// <summary>
    /// Per-view input router. Set by <see cref="CasaEngineGame"/> after initialization.
    /// Provides player → view mapping and UI-first arbitration helpers.
    /// </summary>
    public InputRouter InputRouter { get; set; }

    /// <summary>
    /// Tells whether the window that receives the input is active, read at each update. While it is not, the input sequences in
    /// progress and the presses not taken are forgotten (ADR-0475). Null counts as always active. The host of the window sets it.
    /// </summary>
    public Func<bool> IsWindowActive { get; set; }

    public InputComponent(Game game)
        : base(game)
    {
        if (game == null)
        {
            throw new ArgumentNullException(nameof(game));
        }

        PlayerInputMappings = new PlayerInputMappings(InputMappingManager);

        Game.Components.Add(this);

        UpdateOrder = (int)ComponentUpdateOrder.Input;

        SetProviders(new KeyboardStateProvider(), new MouseStateProvider(), new GamePadStateProvider());
    }

    public void SetProviders(IKeyboardStateProvider keyboardStateProvider, IMouseStateProvider mouseStateProvider, IGamePadStateProvider gamePadStateProvider)
    {
        _keyboardStateProvider = keyboardStateProvider;
        _mouseStateProvider = mouseStateProvider;
        _gamePadStateProvider = gamePadStateProvider;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (this)
            {
                Game.RemoveGameComponent<InputComponent>();
            }
        }

        base.Dispose(disposing);
    }

    public override void Update(GameTime gameTime)
    {
        var elapsedTime = GameTimeHelper.ConvertElapsedTimeToSeconds(gameTime);
        KeyboardState keyboardState;
        MouseState mouseState;
        bool hasNoInputs = false;

        if (InputRouter != null)
        {
            if (InputRouter.TryDispatchContext(out var routedContext))
            {
                CurrentViewInputContext = routedContext;
                keyboardState = routedContext.KeyboardState;
                mouseState = routedContext.MouseState;
            }
            else if (InputRouter.HasAnyRegisteredInputSources)
            {
                CurrentViewInputContext = ViewInputContext.Empty;
                keyboardState = new KeyboardState();
                mouseState = new MouseState();
                hasNoInputs = true;
            }
            else
            {
                CurrentViewInputContext = ViewInputContext.Empty;
                keyboardState = _keyboardStateProvider.GetState();
                mouseState = _mouseStateProvider.GetState();
            }
        }
        else
        {
            CurrentViewInputContext = ViewInputContext.Empty;
            keyboardState = _keyboardStateProvider.GetState();
            mouseState = _mouseStateProvider.GetState();
        }

        // The gamepads are not routed: only the end of a modal view gives them back.
        bool hasModalView = InputRouter != null && !InputRouter.ModalViewId.IsEmpty;
        bool isModalClosing = _hadModalView && !hasModalView;
        _hadModalView = hasModalView;

        GamePadManager.Update(_gamePadStateProvider, isModalClosing);
        UpdateKeyboardAndMouse(keyboardState, mouseState, hasNoInputs, isModalClosing);

        _axisManager.Update(KeyboardManager, MouseManager, GamePadManager, elapsedTime);
        InputMappingManager.Update(KeyboardManager, MouseManager, GamePadManager);
        PlayerInputMappings.Update(KeyboardManager, MouseManager, GamePadManager, gameTime.ElapsedGameTime.TotalSeconds, IsWindowActive?.Invoke() ?? true);

        base.Update(gameTime);
    }

    // The interface updates first, so the press that closes a modal view is still in the state of the update of the return: what
    // is down there belongs to the interface, as what was already held before it (ADR-0483).
    private void UpdateKeyboardAndMouse(KeyboardState keyboardState, MouseState mouseState, bool hasNoInputs, bool isModalClosing)
    {
        bool isReturning = !hasNoInputs && (_hadNoInputs || isModalClosing);
        _hadNoInputs = hasNoInputs;

        KeyboardManager.Update(keyboardState, isReturning);
        if (hasNoInputs)
        {
            MouseManager.UpdateWithoutInputs();
        }
        else
        {
            MouseManager.Update(mouseState, isReturning);
        }
    }

    public KeyboardState Keyboard => KeyboardManager.State;
    public MouseState MouseState => MouseManager.State;

    public void SetFallbackInputSource(IWindowInputSource windowInputSource)
    {
        if (InputRouter != null)
        {
            InputRouter.RegisterFallbackInput(windowInputSource);
            return;
        }

        if (windowInputSource is not IKeyboardStateProvider keyboardStateProvider
            || windowInputSource is not IMouseStateProvider mouseStateProvider)
        {
            throw new InvalidOperationException("Fallback input source must implement keyboard and mouse state providers.");
        }

        SetProviders(keyboardStateProvider, mouseStateProvider, new GamePadStateProvider());
    }
}