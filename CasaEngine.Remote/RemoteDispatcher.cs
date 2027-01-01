using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Remote.Protocol;

namespace CasaEngine.Remote;

/// <summary>
/// Runs remote calls on the game thread (ADR-0092, plan P10). The pipe thread enqueues; <see cref="Pump"/>, called
/// once per editor frame, executes at most <see cref="MaxCallsPerPump"/> new calls and polls the deferred ones. No
/// exception of a command leaves <see cref="Pump"/>, and an idle pump allocates nothing.
/// </summary>
internal sealed class RemoteDispatcher
{
    public const int MaxCallsPerPump = 4;

    private readonly RemoteCommandRegistry _registry;
    private readonly ConcurrentQueue<RemoteCall> _incoming = new();
    private readonly List<RemoteCall> _deferred = new();
    private readonly Func<double> _clockSeconds;
    private readonly Action<string> _warn;

    private readonly IRemoteCommandGuard _guard;

    public RemoteDispatcher(
        RemoteCommandRegistry registry, Func<double> clockSeconds = null, Action<string> warn = null, IRemoteCommandGuard guard = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _clockSeconds = clockSeconds ?? StopwatchSeconds;
        _warn = warn ?? Logs.WriteWarning;
        _guard = guard;
    }

    private readonly ConcurrentQueue<(LogVerbosity Verbosity, string Message)> _pendingLogs = new();

    /// <summary>
    /// Why a command is not served now, or null; asked before it reads anything, and again while it is deferred. Null to
    /// serve them all, as the editor does.
    /// </summary>
    public Func<RemoteCommand, RemoteError> Refusal { get; set; }

    public int DeferredCount => _deferred.Count;

    /// <summary>
    /// Thread-safe: queues a log line written by the next <see cref="Pump"/> on the game thread. The pipe thread logs
    /// through here because the editor logger is not thread-safe.
    /// </summary>
    public void PostLog(LogVerbosity verbosity, string message)
    {
        _pendingLogs.Enqueue((verbosity, message));
    }

    /// <summary>Thread-safe: called by the pipe thread.</summary>
    public void Enqueue(RemoteCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        _incoming.Enqueue(call);
    }

    /// <summary>Game thread, once per frame.</summary>
    public void Pump()
    {
        if (_incoming.IsEmpty && _deferred.Count == 0 && _pendingLogs.IsEmpty)
        {
            return;
        }

        while (_pendingLogs.TryDequeue(out (LogVerbosity Verbosity, string Message) log))
        {
            if (log.Verbosity >= LogVerbosity.Warning)
            {
                _warn(log.Message);
            }
            else
            {
                Logs.WriteInfo(log.Message);
            }
        }

        for (int i = 0; i < MaxCallsPerPump && _incoming.TryDequeue(out RemoteCall call); i++)
        {
            Execute(call);
        }

        if (_deferred.Count == 0)
        {
            return;
        }

        double now = _clockSeconds();
        for (int i = _deferred.Count - 1; i >= 0; i--)
        {
            RemoteCall call = _deferred[i];
            if (call.IsCompleted)
            {
                // Answered by someone else (the pipe thread timed it out): the command is told, so that nothing it started
                // outlives the call.
                Abandon(call);
            }
            else if (Refusal != null && _registry.TryGet(call.Method, out var command)
                && Refusal(command) is { } refused)
            {
                call.Fail(refused);
                Abandon(call);
            }

            if (!call.IsCompleted)
            {
                Poll(call, now);
            }

            if (call.IsCompleted)
            {
                _deferred.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Game thread: runs one call at once, for the in-process executor of the automation options (ADR-0093 P9). A
    /// deferred call joins the deferred list like any other.
    /// </summary>
    public void ExecuteNow(RemoteCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Execute(call);
    }

    /// <summary>Fails every call still waiting, for instance when the server stops.</summary>
    public void CancelAll(string message)
    {
        while (_incoming.TryDequeue(out RemoteCall call))
        {
            call.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, message));
        }

        for (int i = 0; i < _deferred.Count; i++)
        {
            _deferred[i].Fail(RemoteError.Refused(RemoteErrorReasons.Failed, message));
        }

        _deferred.Clear();
    }

    private void Execute(RemoteCall call)
    {
        if (call.IsCompleted || !call.TryStart())
        {
            // Answered already (the pipe thread timed it out): never run it late.
            return;
        }

        if (!_registry.TryGet(call.Method, out RemoteCommand command))
        {
            call.Fail(new RemoteError { Code = RemoteErrorCodes.MethodNotFound, Message = $"Unknown command '{call.Method}'. Call '{RemoteProtocol.ListCommandsMethod}' for the list." });
            return;
        }

        if (Refusal?.Invoke(command) is { } notServed)
        {
            call.Fail(notServed);
            return;
        }

        if (FindUnknownArgument(command.InputSchema, call.Request.Params) is { } unknown)
        {
            call.Fail(new RemoteError { Code = RemoteErrorCodes.InvalidParams, Message = $"'{command.Name}' takes no argument '{unknown}'. {DescribeArguments(command.InputSchema)}", Data = new RemoteErrorData { Reason = RemoteErrorReasons.InvalidArgument } });
            return;
        }

        // Before the command reads anything (ADR-0441).
        object state = _guard?.Before(command);

        try
        {
            command.Handler(call);
        }
        catch (Exception ex)
        {
            FailWith(call, ex);
        }

        _guard?.After(state, call.IsCompleted && call.Completion.Result.Error != null);

        if (call.IsCompleted)
        {
            return;
        }

        if (call.IsDeferred)
        {
            call.DeferredDeadline = _clockSeconds() + call.DeferredTimeoutSeconds;
            _deferred.Add(call);
            return;
        }

        call.Fail(new RemoteError { Code = RemoteErrorCodes.InternalError, Message = $"'{call.Method}' returned without an answer." });
    }

    // An argument the command does not know is a mistake of the client: it is said rather than ignored.
    private static string FindUnknownArgument(JsonElement schema, JsonElement? parameters)
    {
        if (parameters is not { ValueKind: JsonValueKind.Object } given)
        {
            return null;
        }

        bool hasProperties = schema.TryGetProperty("properties", out JsonElement properties);
        foreach (JsonProperty argument in given.EnumerateObject())
        {
            if (!hasProperties || !properties.TryGetProperty(argument.Name, out _))
            {
                return argument.Name;
            }
        }

        return null;
    }

    private static string DescribeArguments(JsonElement schema)
    {
        var names = new List<string>();
        if (schema.TryGetProperty("properties", out JsonElement properties))
        {
            foreach (JsonProperty property in properties.EnumerateObject())
            {
                names.Add(property.Name);
            }
        }

        return names.Count == 0 ? "It takes no argument." : $"Its arguments are: {string.Join(", ", names)}.";
    }

    private void Poll(RemoteCall call, double now)
    {
        try
        {
            if (!call.DeferredPoll(call) && !call.IsCompleted && now >= call.DeferredDeadline)
            {
                call.Fail(RemoteError.Refused(RemoteErrorReasons.Timeout, $"'{call.Method}' did not finish in time."));
                Abandon(call);
            }
        }
        catch (Exception ex)
        {
            FailWith(call, ex);
            Abandon(call);
        }
    }

    // A cleanup that fails is logged: it must neither leave the pump nor keep the call in the deferred list.
    private void Abandon(RemoteCall call)
    {
        try
        {
            call.Abandoned?.Invoke();
        }
        catch (Exception ex)
        {
            _warn($"[Remote] '{call.Method}' failed to clean up: {ex}");
        }
    }

    private void FailWith(RemoteCall call, Exception exception)
    {
        switch (exception)
        {
            case RemoteArgumentException argument:
                call.Fail(new RemoteError { Code = RemoteErrorCodes.InvalidParams, Message = argument.Message, Data = new RemoteErrorData { Reason = RemoteErrorReasons.InvalidArgument } });
                break;
            case RemoteRefusedException refused:
                call.Fail(RemoteError.Refused(refused.Reason, refused.Message));
                break;
            default:
                _warn($"[Remote] '{call.Method}' failed: {exception}");
                call.Fail(new RemoteError { Code = RemoteErrorCodes.InternalError, Message = $"'{call.Method}' failed: {exception.Message}" });
                break;
        }
    }

    private static double StopwatchSeconds() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
