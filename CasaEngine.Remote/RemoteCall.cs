using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CasaEngine.Editor.Remote.Protocol;

namespace CasaEngine.Remote;

/// <summary>
/// One request of a remote client, executed on the game thread by <see cref="RemoteDispatcher"/> (ADR-0092).
/// The handler answers with <see cref="Succeed{T}"/> or <see cref="Fail"/>, or defers the answer with
/// <see cref="Defer"/>; the pipe thread waits on <see cref="Completion"/>.
/// </summary>
internal sealed class RemoteCall
{
    private readonly TaskCompletionSource<RemoteResponse> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RemoteCall(RemoteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Request = request;
    }

    public RemoteRequest Request { get; }

    public long Id => Request.Id;

    public string Method => Request.Method;

    private const int Waiting = 0;
    private const int Started = 1;
    private const int GivenUp = 2;

    private int _state;

    public Task<RemoteResponse> Completion => _completion.Task;

    public bool IsCompleted => _completion.Task.IsCompleted;

    internal Func<RemoteCall, bool> DeferredPoll { get; private set; }

    internal double DeferredTimeoutSeconds { get; private set; }

    internal double DeferredDeadline { get; set; }

    internal Action Abandoned { get; private set; }

    public bool IsDeferred => DeferredPoll != null;

    /// <summary>Game thread, before the command runs: false when it was given up, so it must not run.</summary>
    internal bool TryStart() => Interlocked.CompareExchange(ref _state, Started, Waiting) != GivenUp;

    /// <summary>Pipe thread, when the client stops waiting: true when the command had not started, and now never will.</summary>
    internal bool TryGiveUp() => Interlocked.CompareExchange(ref _state, GivenUp, Waiting) != Started;

    public void Succeed<T>(T result)
    {
        _completion.TrySetResult(RemoteResponse.Success(Id, RemoteMessageCodec.ToElement(result)));
    }

    public void Fail(RemoteError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        _completion.TrySetResult(RemoteResponse.Failure(Id, error));
    }

    /// <summary>
    /// Answers later: <paramref name="poll"/> runs once per editor frame on the game thread and returns true once it
    /// has completed the call. After <paramref name="timeoutSeconds"/> the call fails with
    /// <see cref="RemoteErrorReasons.Timeout"/>. <paramref name="abandoned"/> cleans up what the command left whenever the
    /// call ends without <paramref name="poll"/> completing it: time out, refusal, exception, or an answer given elsewhere.
    /// </summary>
    public void Defer(Func<RemoteCall, bool> poll, double timeoutSeconds, Action abandoned = null)
    {
        ArgumentNullException.ThrowIfNull(poll);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timeoutSeconds);
        DeferredPoll = poll;
        DeferredTimeoutSeconds = timeoutSeconds;
        Abandoned = abandoned;
    }

    public bool HasArgument(string name)
        => Request.Params is { } parameters
            && parameters.TryGetProperty(name, out JsonElement value)
            && value.ValueKind != JsonValueKind.Null;

    public JsonElement GetArgument(string name)
    {
        if (Request.Params is { } parameters && parameters.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null)
        {
            return value;
        }

        throw new RemoteArgumentException($"Argument '{name}' is missing.");
    }

    public string GetString(string name, int maxLength = 1024)
    {
        JsonElement value = GetArgument(name);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new RemoteArgumentException($"Argument '{name}' must be a string.");
        }

        string text = value.GetString();
        if (text.Length > maxLength)
        {
            throw new RemoteArgumentException(string.Create(CultureInfo.InvariantCulture, $"Argument '{name}' is longer than {maxLength} characters."));
        }

        return text;
    }

    public string GetOptionalString(string name, int maxLength = 1024) => HasArgument(name) ? GetString(name, maxLength) : null;

    public Guid GetGuid(string name)
    {
        string text = GetString(name, 64);
        if (!Guid.TryParse(text, out Guid id))
        {
            throw new RemoteArgumentException($"Argument '{name}' is not a GUID: '{text}'.");
        }

        return id;
    }

    public Guid? GetOptionalGuid(string name) => HasArgument(name) ? GetGuid(name) : null;

    public bool GetOptionalBool(string name, bool fallback)
    {
        if (!HasArgument(name))
        {
            return fallback;
        }

        JsonElement value = GetArgument(name);
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new RemoteArgumentException($"Argument '{name}' must be true or false."),
        };
    }

    public long GetLong(string name, long min, long max)
    {
        JsonElement value = GetArgument(name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out long number) || number < min || number > max)
        {
            throw new RemoteArgumentException(string.Create(CultureInfo.InvariantCulture, $"Argument '{name}' must be an integer from {min} to {max}."));
        }

        return number;
    }

    public int GetOptionalInt(string name, int fallback, int min, int max)
    {
        if (!HasArgument(name))
        {
            return fallback;
        }

        JsonElement value = GetArgument(name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number) || number < min || number > max)
        {
            throw new RemoteArgumentException(string.Create(CultureInfo.InvariantCulture, $"Argument '{name}' must be an integer from {min} to {max}."));
        }

        return number;
    }
}

/// <summary>A missing or malformed argument; answered as <see cref="RemoteErrorCodes.InvalidParams"/>.</summary>
internal sealed class RemoteArgumentException : Exception
{
    public RemoteArgumentException(string message)
        : base(message)
    {
    }
}

/// <summary>A command the editor refuses in its current state; answered with a <see cref="RemoteErrorReasons"/> reason.</summary>
internal sealed class RemoteRefusedException : Exception
{
    public RemoteRefusedException(string reason, string message)
        : base(message)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
