using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote.Protocol;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// Runs remote calls on the game thread (ADR-0092, plan P10). The pipe thread enqueues; <see cref="Pump"/>, called
/// once per editor frame, executes at most <see cref="MaxCallsPerPump"/> new calls and polls the deferred ones. No
/// exception of a command leaves <see cref="Pump"/>, and an idle pump allocates nothing.
/// </summary>
internal sealed class EditorRemoteDispatcher
{
    public const int MaxCallsPerPump = 4;

    private readonly EditorRemoteCommandRegistry _registry;
    private readonly ConcurrentQueue<EditorRemoteCall> _incoming = new();
    private readonly List<EditorRemoteCall> _deferred = new();
    private readonly Func<double> _clockSeconds;
    private readonly Action<string> _warn;

    public EditorRemoteDispatcher(EditorRemoteCommandRegistry registry, Func<double> clockSeconds = null, Action<string> warn = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
        _clockSeconds = clockSeconds ?? StopwatchSeconds;
        _warn = warn ?? Logs.WriteWarning;
    }

    private readonly ConcurrentQueue<(LogVerbosity Verbosity, string Message)> _pendingLogs = new();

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
    public void Enqueue(EditorRemoteCall call)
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

        for (int i = 0; i < MaxCallsPerPump && _incoming.TryDequeue(out EditorRemoteCall call); i++)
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
            EditorRemoteCall call = _deferred[i];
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
    public void ExecuteNow(EditorRemoteCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        Execute(call);
    }

    /// <summary>Fails every call still waiting, for instance when the server stops.</summary>
    public void CancelAll(string message)
    {
        while (_incoming.TryDequeue(out EditorRemoteCall call))
        {
            call.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, message));
        }

        for (int i = 0; i < _deferred.Count; i++)
        {
            _deferred[i].Fail(RemoteError.Refused(RemoteErrorReasons.Failed, message));
        }

        _deferred.Clear();
    }

    private void Execute(EditorRemoteCall call)
    {
        if (call.IsCompleted)
        {
            // Answered already (the pipe thread timed it out): never run it late.
            return;
        }

        if (!_registry.TryGet(call.Method, out EditorRemoteCommand command))
        {
            call.Fail(new RemoteError { Code = RemoteErrorCodes.MethodNotFound, Message = $"Unknown command '{call.Method}'. Call '{RemoteProtocol.ListCommandsMethod}' for the list." });
            return;
        }

        // Before the command reads anything: it must not see the provisional pose of a drag (ADR-0441). Undo and redo apply
        // the rule of the history themselves: they cancel the edit and do nothing else.
        IEditorPointerGesture gesture = !command.ReadOnly && command.Name is not ("history.undo" or "history.redo")
            ? EditorHistoryService.Current.SuspendPointerGesture()
            : null;

        try
        {
            command.Handler(call);
        }
        catch (Exception ex)
        {
            FailWith(call, ex);
        }

        // A refused command changed nothing: the drag goes on.
        EditorHistoryService.Current.SettlePointerGesture(gesture, resume: call.IsCompleted && call.Completion.Result.Error != null);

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

    private void Poll(EditorRemoteCall call, double now)
    {
        try
        {
            if (!call.DeferredPoll(call) && !call.IsCompleted && now >= call.DeferredDeadline)
            {
                call.Fail(RemoteError.Refused(RemoteErrorReasons.Timeout, $"'{call.Method}' did not finish in time."));
            }
        }
        catch (Exception ex)
        {
            FailWith(call, ex);
        }
    }

    private void FailWith(EditorRemoteCall call, Exception exception)
    {
        switch (exception)
        {
            case EditorRemoteArgumentException argument:
                call.Fail(new RemoteError { Code = RemoteErrorCodes.InvalidParams, Message = argument.Message, Data = new RemoteErrorData { Reason = RemoteErrorReasons.InvalidArgument } });
                break;
            case EditorRemoteRefusedException refused:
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
