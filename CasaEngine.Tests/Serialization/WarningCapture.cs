using System.Collections.Concurrent;
using CasaEngine.Core.Logging;

namespace CasaEngine.Tests.Serialization;

/// <summary>
/// Records the warnings of the engine log for the tests that assert them. The log has no way to remove a logger, so one
/// is added for the whole run; a test reads the messages that name its own data.
/// </summary>
internal sealed class WarningCapture : ILogger
{
    private static readonly WarningCapture Instance = Register();
    private readonly ConcurrentQueue<string> _messages = new();

    private static WarningCapture Register()
    {
        var capture = new WarningCapture();
        Logs.AddLogger(capture);
        return capture;
    }

    /// <summary>Starts recording: call it before the code under test.</summary>
    public static void Start() => GC.KeepAlive(Instance);

    public static string[] Containing(string text)
        => Instance._messages.Where(message => message.Contains(text, StringComparison.Ordinal)).ToArray();

    public void Close() { }
    public void WriteTrace(string msg) { }
    public void WriteDebug(string msg) { }
    public void WriteInfo(string msg) { }
    public void WriteWarning(string msg) => _messages.Enqueue(msg);
    public void WriteError(string msg) { }
}
