using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private DebugToolRegistry _debugTools;

    /// <summary>The debug tools of this game. Those a game adds during a session leave with it.</summary>
    public DebugToolRegistry DebugTools => _debugTools ??= CreateDebugTools();

    /// <summary>What the debug tools take from the game this frame; the input component and the view interfaces read it.</summary>
    internal DebugInputCapture DebugInputCapture { get; set; }

    private DebugToolRegistry CreateDebugTools()
    {
        var registry = new DebugToolRegistry();
#if CASAENGINE_DEBUG_TOOLS
        global::CasaEngine.Framework.DebugTools.Internal.BuiltInDebugTools.Register(this, registry);
#endif
        return registry;
    }
}
