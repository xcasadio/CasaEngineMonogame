using CasaEngine.Core.Logging;

namespace CasaEngine.Tests.ContentBrowser;

internal sealed class WarningRecorder : ILogger
{
    public List<string> Warnings { get; } = new();
    public List<string> Errors { get; } = new();

    public void Close() { }
    public void WriteTrace(string msg) { }
    public void WriteDebug(string msg) { }
    public void WriteInfo(string msg) { }
    public void WriteWarning(string msg) => Warnings.Add(msg);
    public void WriteError(string msg) => Errors.Add(msg);
}
