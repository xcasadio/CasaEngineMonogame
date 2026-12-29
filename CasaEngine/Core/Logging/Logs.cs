namespace CasaEngine.Core.Logging;

public static class Logs
{
    // Replaced by a copy at each change, so a thread that writes keeps the array it started with.
    private static volatile ILogger[] _loggers = [];
    private static readonly object _gate = new();
    private static LogVerbosity _verbosity = LogVerbosity.Debug;

    [ThreadStatic]
    private static List<string>? _capturedErrors;

    /// <summary>
    /// Also adds to <paramref name="errors"/> the errors the calling thread writes, until the returned scope is disposed: for a
    /// caller that has to show why an operation that only logs has failed. Scopes are disposed in the reverse order of their
    /// creation, as nested <c>using</c> blocks do: disposing an outer one first restores a capture that is over.
    /// </summary>
    public static IDisposable CaptureErrors(List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        var scope = new ErrorCapture(_capturedErrors);
        _capturedErrors = errors;
        return scope;
    }

    private sealed class ErrorCapture(List<string>? previous) : IDisposable
    {
        public void Dispose() => _capturedErrors = previous;
    }

    public static LogVerbosity Verbosity
    {
        get => _verbosity;
        set => _verbosity = value;
    }

    public static void AddLogger(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        lock (_gate)
        {
            _loggers = [.. _loggers, logger];
        }
    }

    /// <summary>Stops writing to a logger, without closing it. False when it was not added.</summary>
    public static bool RemoveLogger(ILogger logger)
    {
        lock (_gate)
        {
            int index = Array.IndexOf(_loggers, logger);
            if (index < 0)
            {
                return false;
            }

            _loggers = [.. _loggers[..index], .. _loggers[(index + 1)..]];
            return true;
        }
    }

    public static void Close()
    {
        ILogger[] loggers;
        lock (_gate)
        {
            loggers = _loggers;
            _loggers = [];
        }

        foreach (var log in loggers)
        {
            log.Close();
        }
    }

    public static void WriteTrace(string msg)
    {
        if (_verbosity > LogVerbosity.Trace)
        {
            return;
        }

        foreach (var log in _loggers)
        {
            log.WriteTrace(msg);
        }
    }

    public static void WriteDebug(string msg)
    {
        if (_verbosity > LogVerbosity.Debug)
        {
            return;
        }

        foreach (var log in _loggers)
        {
            log.WriteDebug(msg);
        }
    }

    public static void WriteInfo(string msg)
    {
        if (_verbosity > LogVerbosity.Info)
        {
            return;
        }

        foreach (var log in _loggers)
        {
            log.WriteInfo(msg);
        }
    }

    public static void WriteWarning(string msg)
    {
        if (_verbosity > LogVerbosity.Warning)
        {
            return;
        }

        foreach (var log in _loggers)
        {
            log.WriteWarning(msg);
        }
    }

    public static void WriteError(string msg)
    {
        _capturedErrors?.Add(msg);

        if (_verbosity > LogVerbosity.Error)
        {
            return;
        }

        foreach (var log in _loggers)
        {
            log.WriteError(msg);
        }
    }

    public static void WriteException(Exception e)
    {
        if (_verbosity > LogVerbosity.Error && _capturedErrors == null)
        {
            return;
        }

        WriteError(e.ToString());
    }
}