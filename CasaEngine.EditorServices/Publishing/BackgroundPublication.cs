using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>One publication at a time, away from the thread of the caller, which polls for what happens.</summary>
public sealed class BackgroundPublication
{
    private readonly Func<GamePublishRequest, Action<string>, CancellationToken, GamePublishReport> _publish;
    private CancellationTokenSource? _cancellation;
    private readonly ConcurrentQueue<string> _messages = new();
    private Task<GamePublishReport>? _task;

    public BackgroundPublication(Func<GamePublishRequest, Action<string>, CancellationToken, GamePublishReport> publish)
    {
        _publish = publish;
    }

    /// <summary>True until the result has been taken.</summary>
    public bool IsRunning => _task != null;

    /// <summary>Why a publication cannot start now, or null.</summary>
    public string? Refusal(IReadOnlyList<string> unsavedDocuments, bool isPlaying)
    {
        if (IsRunning)
        {
            return "A publication is already running.";
        }

        if (isPlaying)
        {
            return "Stop the play session before publishing the game.";
        }

        // The publication reads the files: what is not saved would not be in the game.
        return unsavedDocuments.Count > 0
            ? $"Save these documents before publishing the game:{Environment.NewLine}{string.Join(Environment.NewLine, unsavedDocuments)}"
            : null;
    }

    public void Start(GamePublishRequest request)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("A publication is already running.");
        }

        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;
        _task = Task.Run(() => _publish(request, _messages.Enqueue, token));
    }

    /// <summary>Asks the running publication to stop; its result says so.</summary>
    public void Cancel() => _cancellation?.Cancel();

    public bool TryTakeMessage([NotNullWhen(true)] out string? message) => _messages.TryDequeue(out message);

    /// <summary>True once, when the publication has ended: with its report, or with why it failed.</summary>
    public bool TryTakeResult(out GamePublishReport? report, out string? error)
    {
        report = null;
        error = null;
        if (_task is not { IsCompleted: true } task)
        {
            return false;
        }

        _task = null;
        _cancellation?.Dispose();
        _cancellation = null;
        if (task.IsCompletedSuccessfully)
        {
            report = task.Result;
        }
        else
        {
            // Whatever failed is shown to the author; the editor goes on.
            var failure = task.Exception?.InnerException;
            error = failure is null or OperationCanceledException ? "The publication was cancelled." : failure.Message;
        }

        return true;
    }
}
