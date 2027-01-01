using System.Diagnostics.CodeAnalysis;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// One compilation at a time away from the thread of the caller, which polls for its result. The work given to it reads no
/// state of the editor: what it needs was read before, and what it produces is loaded after.
/// </summary>
public sealed class BackgroundScriptBuild<TResult> where TResult : class
{
    private Task<TResult>? _task;

    /// <summary>True until the result has been taken or abandoned.</summary>
    public bool IsRunning => _task != null;

    public void Start(Func<TResult> compile)
    {
        ArgumentNullException.ThrowIfNull(compile);
        if (IsRunning)
        {
            throw new InvalidOperationException("A build is already running.");
        }

        _task = Task.Run(compile);
    }

    /// <summary>True once, when the build has ended: with its result, or with why it could not run.</summary>
    public bool TryTakeResult(out TResult? result, [NotNullWhen(false)] out string? error)
    {
        result = null;
        error = string.Empty;
        if (_task is not { IsCompleted: true } task)
        {
            return false;
        }

        _task = null;
        if (task.IsCompletedSuccessfully)
        {
            result = task.Result;
            error = null;
        }
        else
        {
            error = task.Exception?.InnerException?.Message ?? "The build was cancelled.";
        }

        return true;
    }

    /// <summary>
    /// Forgets the running build, which goes on to its end: its result is never given. <paramref name="discard"/> receives it,
    /// on another thread, to remove what it left.
    /// </summary>
    public void Abandon(Action<TResult>? discard = null)
    {
        if (_task is not { } task)
        {
            return;
        }

        _task = null;
        task.ContinueWith(
            ended =>
            {
                if (ended.IsCompletedSuccessfully)
                {
                    discard?.Invoke(ended.Result);
                }
                else
                {
                    // Read, so that it is not raised again when the task is collected.
                    _ = ended.Exception;
                }
            },
            TaskScheduler.Default);
    }
}
