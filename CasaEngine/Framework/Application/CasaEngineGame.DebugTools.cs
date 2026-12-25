using CasaEngine.Framework.DebugTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private DebugToolRegistry _debugTools;

    /// <summary>The debug tools of this game. Those a game adds during a session leave with it.</summary>
    public DebugToolRegistry DebugTools => _debugTools ??= CreateDebugTools();

    /// <summary>What the debug tools take from the game this frame; the input component and the view interfaces read it.</summary>
    internal DebugInputCapture DebugInputCapture { get; set; }

#if CASAENGINE_DEBUG_TOOLS
    /// <summary>Made with the registry, which holds its tools.</summary>
    internal global::CasaEngine.Framework.DebugTools.Internal.FreeCamera FreeCamera { get; set; }

    private global::CasaEngine.Framework.DebugTools.Internal.DebugToolsMenu _debugMenu;

    /// <summary>What the in-game menu lives in; a test gives one without a window.</summary>
    internal Func<global::CasaEngine.Framework.DebugTools.Internal.IDebugMenuHost> CreateDebugMenuHost { get; set; }

    // What the menu took at its last reading of the devices: it holds until the next one.
    private DebugInputCapture _menuCapture;
#endif

    /// <summary>Once per update, before anything reads the devices.</summary>
    internal void UpdateDebugInputCapture()
    {
        var capture = DebugInputCapture.None;
#if CASAENGINE_DEBUG_TOOLS
        capture = _menuCapture;
        if (FreeCamera is { IsCapturing: true })
        {
            capture |= DebugInputCapture.Keyboard | DebugInputCapture.Mouse;
        }
#endif
        DebugInputCapture = capture;
    }

    /// <summary>What the tools do with the devices, as the input component read them, before the game receives them.</summary>
    internal void UpdateDebugTools(in KeyboardState keyboard, in MouseState mouse)
    {
#if CASAENGINE_DEBUG_TOOLS
        ReadDebugMenuInput(keyboard, mouse);
        if (FreeCamera is { IsOn: true })
        {
            // The camera does not receive what the menu takes.
            bool hasInput = (_menuCapture & DebugInputCapture.Mouse) == 0 && IsGivenToTheGame();
            var cameraKeyboard = (_menuCapture & DebugInputCapture.Keyboard) == 0 ? keyboard : default;
            FreeCamera.Update(cameraKeyboard, mouse, hasInput, SimulationClock.RealElapsedSeconds);
        }
#endif
    }

    internal void ResetFreeCamera()
    {
#if CASAENGINE_DEBUG_TOOLS
        FreeCamera?.Reset();
#endif
    }

#if CASAENGINE_DEBUG_TOOLS
    // Under a host, typing in one of its panels is not for the game.
    private bool IsGivenToTheGame()
    {
        var context = InputComponent.CurrentViewInputContext;
        if (context.ViewId.IsEmpty)
        {
            return !context.IsFallback || GameManager.Host == null;
        }

        var views = GameManager.GameViews;
        for (int index = 0; index < views.Count; index++)
        {
            if (views[index].Id.Equals(context.ViewId))
            {
                return true;
            }
        }

        return false;
    }
#endif

    /// <summary>True while the in-game menu of the debug tools is shown.</summary>
    internal bool IsDebugMenuOpen
#if CASAENGINE_DEBUG_TOOLS
        => _debugMenu?.IsOpen == true;
#else
        => false;
#endif

    /// <summary>The real keyboard and mouse of the frame, for the menu key; sets <see cref="DebugInputCapture"/>.</summary>
    internal void ReadDebugMenuInput(in KeyboardState keyboard, in MouseState mouse)
    {
#if CASAENGINE_DEBUG_TOOLS
        // Off, the tools answer no key and nothing is created.
        if (_debugMenu == null)
        {
            if (_debugTools?.IsEnabled != true || ExecutionPolicy.UseExternalViewManagement)
            {
                return;
            }

            _debugMenu = new global::CasaEngine.Framework.DebugTools.Internal.DebugToolsMenu(
                this, CreateDebugMenuHost ?? (() => new global::CasaEngine.Framework.DebugTools.Internal.UIRootMenuHost(this)));
        }

        _menuCapture = _debugMenu.UpdateInput(keyboard, mouse);
        UpdateDebugInputCapture();
#endif
    }

    internal void UpdateDebugMenu(GameTime realTime)
    {
#if CASAENGINE_DEBUG_TOOLS
        _debugMenu?.Update(realTime);
#endif
    }

    internal void DrawDebugMenu()
    {
#if CASAENGINE_DEBUG_TOOLS
        _debugMenu?.Draw();
#endif
    }

    internal void DisposeDebugMenu()
    {
#if CASAENGINE_DEBUG_TOOLS
        _debugMenu?.Dispose();
        _debugMenu = null;
        _menuCapture = DebugInputCapture.None;
#endif
    }

    private DebugToolRegistry CreateDebugTools()
    {
        var registry = new DebugToolRegistry();
#if CASAENGINE_DEBUG_TOOLS
        global::CasaEngine.Framework.DebugTools.Internal.BuiltInDebugTools.Register(this, registry);
#endif
        return registry;
    }
}
