using System.Diagnostics;

namespace CasaEngine.Core.Logging;

/// <summary>
/// Writes the log to a file. The log never stops the game: a file that cannot be created or written leaves the logger
/// silent, with one message in the debug output. Each line is written whole, whatever the thread.
/// </summary>
public class FileLogger : ILogger
{
    private readonly object _gate = new();
    private TextWriter _stream;
    private readonly string _trace = "[Trace] ";
    private readonly string _debug = "[Debug] ";
    private readonly string _info = "[Info] ";
    private readonly string _warning = "[Warning] ";
    private readonly string _error = "[Error] ";

    /// <summary>Creates <paramref name="fileName"/>, and its folder, or replaces the file.</summary>
    public FileLogger(string fileName)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(fileName));
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            _stream = new StreamWriter(fileName, false) { AutoFlush = true };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"No log file, '{fileName}' cannot be created: {exception.Message}");
        }
    }

    /// <summary>A logger on a writer the caller built (tests).</summary>
    internal FileLogger(TextWriter writer)
    {
        _stream = writer;
    }

    public void Close()
    {
        lock (_gate)
        {
            Release();
        }
    }

    private void Release()
    {
        try
        {
            _stream?.Dispose();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // What the writer still held is lost.
        }

        _stream = null;
    }

    private void Write(string prefix, string msg)
    {
        lock (_gate)
        {
            if (_stream == null)
            {
                return;
            }

            try
            {
                _stream.Write($"{DateTime.Now:T} {prefix}{msg}{Environment.NewLine}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Trace.WriteLine($"The log file stops here, it cannot be written: {exception.Message}");
                Release();
            }
        }
    }

    public void WriteTrace(string msg)
    {
        Write(_trace, msg);
    }

    public void WriteDebug(string msg)
    {
        Write(_debug, msg);
    }

    public void WriteInfo(string msg)
    {
        Write(_info, msg);
    }

    public void WriteWarning(string msg)
    {
        Write(_warning, msg);
    }

    public void WriteError(string msg)
    {
        Write(_error, msg);
    }
}
