using System.Collections.Concurrent;
using CasaEngine.Core.Logging;

namespace CasaEngine.Tests.Serialization;

/// <summary>
/// Records the warnings and errors of the engine log for the tests that assert them. Each test starts its own and disposes it,
/// which removes that logger alone.
/// </summary>
internal sealed class WarningCapture : ILogger, IDisposable
{
    private readonly ConcurrentQueue<string> _messages = new();
    private readonly ConcurrentQueue<string> _errors = new();

    /// <summary>Starts recording: call it before the code under test.</summary>
    public static WarningCapture Start()
    {
        var capture = new WarningCapture();
        Logs.AddLogger(capture);
        return capture;
    }

    public string[] Containing(string text)
        => _messages.Where(message => message.Contains(text, StringComparison.Ordinal)).ToArray();

    public string[] ErrorsContaining(string text)
        => _errors.Where(message => message.Contains(text, StringComparison.Ordinal)).ToArray();

    public void Dispose() => Logs.RemoveLogger(this);

    public void Close() { }
    public void WriteTrace(string msg) { }
    public void WriteDebug(string msg) { }
    public void WriteInfo(string msg) { }
    public void WriteWarning(string msg) => _messages.Enqueue(msg);
    public void WriteError(string msg) => _errors.Enqueue(msg);
}
