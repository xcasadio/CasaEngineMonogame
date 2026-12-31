using System.Collections;
using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Scripting.Coroutines;

internal sealed class CoroutineInstance : IDisposable
{
    public CoroutineInstance(CoroutineHandle handle, IEnumerator routine, object owner)
    {
        Handle = handle;
        Owner = owner;
        Stack.Push(routine);
    }

    public CoroutineHandle Handle { get; }

    public object Owner { get; }

    public Stack<IEnumerator> Stack { get; } = new();

    public object CurrentYield { get; set; }

    public ICoroutineInstruction CurrentInstruction { get; set; }

    public CoroutineHandle WaitingHandle { get; set; } = CoroutineHandle.Invalid;

    public long ResumeFrameIndex { get; set; } = -1;

    public bool IsStopped { get; set; }

    public bool IsCompleted { get; set; }

    public Exception Fault { get; set; }

    public string Name { get; set; }

    /// <summary>The update in which this coroutine last ran from its start of update (managers that run started coroutines in the same update).</summary>
    public int LastUpdateSerial { get; set; }

    /// <summary>The update during which this coroutine was started to run from the next update only; 0 for none.</summary>
    public int DeferredInUpdateSerial { get; set; }

    /// <summary>True while the manager runs this coroutine: its enumerators cannot be disposed then.</summary>
    public bool IsExecuting { get; set; }

    private bool _isDisposing;

    /// <summary>
    /// Runs the finally blocks, the nested enumerator first. An error thrown by one is logged and does not keep the others
    /// from running (ADR-0586).
    /// </summary>
    public void Dispose()
    {
        // A finally block may stop its own coroutine.
        if (_isDisposing)
        {
            return;
        }

        _isDisposing = true;
        while (Stack.Count > 0)
        {
            try
            {
                DisposeEnumerator(Stack.Pop());
            }
            catch (Exception exception)
            {
                Logs.WriteException(new Exception($"A finally block of coroutine '{Name ?? "<unnamed>"}' failed.", exception));
            }
        }

        _isDisposing = false;

        CurrentYield = null;
        CurrentInstruction = null;
        WaitingHandle = CoroutineHandle.Invalid;
    }

    public static void DisposeEnumerator(IEnumerator enumerator)
    {
        if (enumerator is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}