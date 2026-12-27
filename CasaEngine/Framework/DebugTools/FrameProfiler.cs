using System.Diagnostics;

namespace CasaEngine.Framework.DebugTools;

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

    /// <summary>Closes the step opened last.</summary>
    [Conditional("CASAENGINE_DEBUG_TOOLS")]
    public static void End()
    {
#if CASAENGINE_DEBUG_TOOLS
        _recorder?.End();
#endif
    }
}
