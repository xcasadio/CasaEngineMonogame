using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private DebugToolRegistry _debugTools;

    /// <summary>The debug tools of this game. Those a game adds during a session leave with it.</summary>
    public DebugToolRegistry DebugTools => _debugTools ??= CreateDebugTools();

    private DebugToolRegistry CreateDebugTools()
    {
        var registry = new DebugToolRegistry();
#if CASAENGINE_DEBUG_TOOLS
        global::CasaEngine.Framework.DebugTools.Internal.BuiltInDebugTools.Register(this, registry);
#endif
        return registry;
    }
}
