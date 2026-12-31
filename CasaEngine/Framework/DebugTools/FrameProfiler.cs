using System.Diagnostics;

namespace CasaEngine.Framework.DebugTools;

/// <summary>What the search for the visible entities counts in a frame (<see cref="FrameProfiler.Count"/>).</summary>
internal enum FrameCounter
{
    /// <summary>Entities in the spatial index of a drawn world; the largest of the views of the frame.</summary>
    IndexedEntities,

    /// <summary>Entities of a drawn world whose bounds are not finite (ADR-0573); the largest of the views of the frame.</summary>
    UnboundedEntities,

    /// <summary>Views that drew a world.</summary>
    Views,

    /// <summary>Entities the searches of the views kept, added over the views.</summary>
    KeptForViews,

    /// <summary>Entities out of a view added for its shadow map, added over the views.</summary>
    AddedForShadows,

    /// <summary>Moves of an entity in the spatial index.</summary>
    ReindexedEntities,
}

/// <summary>
/// Marks the steps of a frame for the <c>FrameRecorder</c> of the game that is running on this thread (ADR-0506).
/// Without a recorder a call is one null test. In a build without the debug tools the calls are not compiled.
/// </summary>
internal static class FrameProfiler
{
#if CASAENGINE_DEBUG_TOOLS
    [ThreadStatic]
    private static Internal.FrameRecorder _recorder;

    internal static void Attach(Internal.FrameRecorder recorder) => _recorder = recorder;

    internal static void Detach(Internal.FrameRecorder recorder)
    {
        if (ReferenceEquals(_recorder, recorder))
        {
            _recorder = null;
        }
    }
#endif

    /// <summary>Opens a step, nested in the open one. <paramref name="step"/> is a constant: it names the step.</summary>
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    public static void Begin(string step)
    {
#if CASAENGINE_DEBUG_TOOLS
        _recorder?.Begin(step);
#endif
    }

    /// <summary>Records a count of the frame. Without a recorder the call is one null test.</summary>
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    public static void Count(FrameCounter counter, int value)
    {
#if CASAENGINE_DEBUG_TOOLS
        _recorder?.Count(counter, value);
#endif
    }

    /// <summary>Closes the step opened last.</summary>
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    public static void End()
    {
#if CASAENGINE_DEBUG_TOOLS
        _recorder?.End();
#endif
    }
}
