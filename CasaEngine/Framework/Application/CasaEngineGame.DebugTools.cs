using CasaEngine.Framework.DebugTools;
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
#endif

    /// <summary>Once per update, before anything reads the devices.</summary>
    internal void UpdateDebugInputCapture()
    {
        var capture = DebugInputCapture.None;
#if CASAENGINE_DEBUG_TOOLS
        if (FreeCamera is { IsCapturing: true })
        {
            capture = DebugInputCapture.Keyboard | DebugInputCapture.Mouse;
        }
#endif
        DebugInputCapture = capture;
    }

    /// <summary>What the tools do with the devices, as the input component read them, before the game receives them.</summary>
    internal void UpdateDebugTools(in KeyboardState keyboard, in MouseState mouse)
    {
#if CASAENGINE_DEBUG_TOOLS
        FreeCamera?.Update(keyboard, mouse, IsGivenToTheGame(), SimulationClock.RealElapsedSeconds);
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

    private DebugToolRegistry CreateDebugTools()
    {
        var registry = new DebugToolRegistry();
#if CASAENGINE_DEBUG_TOOLS
        global::CasaEngine.Framework.DebugTools.Internal.BuiltInDebugTools.Register(this, registry);
#endif
        return registry;
    }
}
