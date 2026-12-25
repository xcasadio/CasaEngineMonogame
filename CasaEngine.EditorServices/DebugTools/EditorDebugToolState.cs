using CasaEngine.Framework.DebugTools;

namespace CasaEngine.EditorServices.DebugTools;

/// <summary>What the editor asks of a debug tool that the engine keeps internal.</summary>
internal static class EditorDebugToolState
{
    /// <summary>Read before and after a run of <paramref name="action"/>: a change means the run was given up.</summary>
    public static int Interruptions(DebugToolRegistry tools, DebugAction action) => tools.Interruptions(action);

    /// <summary>True while the runs of <paramref name="action"/> are not all done.</summary>
    public static bool IsPending(DebugToolRegistry tools, DebugAction action, out string error)
        => tools.IsPending(action, out error);
}
