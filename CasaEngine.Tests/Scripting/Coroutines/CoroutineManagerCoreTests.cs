using System.Collections;
using CasaEngine.Framework.Scripting.Coroutines;
using Xunit;

namespace CasaEngine.Tests.Scripting.Coroutines;

public sealed class CoroutineManagerCoreTests
{
    [Fact]
    public void CompletedCoroutineIsNoLongerRunningAfterUpdate()
    {
        var manager = new CoroutineManager();
        bool executed = false;

        CoroutineHandle handle = manager.StartCoroutine(CompleteImmediately(() => executed = true));

        manager.Update(Context(1));

        Assert.True(executed);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void NullYieldResumesOnNextFrame()
    {
        var manager = new CoroutineManager();
        int step = 0;

        CoroutineHandle handle = manager.StartCoroutine(WaitOneFrame(() => step = 1, () => step = 2));

        manager.Update(Context(10));

        Assert.Equal(1, step);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(10));
        Assert.Equal(1, step);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(11));
        Assert.Equal(2, step);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void StopCoroutineStopsTargetCoroutine()
    {
        var manager = new CoroutineManager();
        int updates = 0;

        CoroutineHandle handle = manager.StartCoroutine(LoopForever(() => updates++));
        manager.StopCoroutine(handle);
        manager.Update(Context(1));

        Assert.Equal(0, updates);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void StaleHandleDoesNotStopReusedSlot()
    {
        var manager = new CoroutineManager();

        CoroutineHandle oldHandle = manager.StartCoroutine(CompleteImmediately(() => { }));
        manager.Update(Context(1));

        CoroutineHandle newHandle = manager.StartCoroutine(LoopForever(() => { }));
        manager.Update(Context(2));

        Assert.Equal(oldHandle.Slot, newHandle.Slot);
        Assert.NotEqual(oldHandle.Generation, newHandle.Generation);

        manager.StopCoroutine(oldHandle);

        Assert.False(manager.IsRunning(oldHandle));
        Assert.True(manager.IsRunning(newHandle));
    }

    [Fact]
    public void StopAllCoroutinesWithOwnerOnlyStopsMatchingOwner()
    {
        var manager = new CoroutineManager();
        var owner = new object();
        var otherOwner = new object();

        CoroutineHandle ownedHandle = manager.StartCoroutine(LoopForever(() => { }), owner);
        CoroutineHandle otherHandle = manager.StartCoroutine(LoopForever(() => { }), otherOwner);

        manager.Update(Context(1));
        manager.StopAllCoroutines(owner);

        Assert.False(manager.IsRunning(ownedHandle));
        Assert.True(manager.IsRunning(otherHandle));
    }

    // ADR-0586: the finally blocks run when the coroutine is stopped, not at a later update.
    [Fact]
    public void StoppingACoroutineRunsItsFinallyBlocksAtOnce_NestedFirst()
    {
        var manager = new CoroutineManager();
        var ended = new List<string>();
        CoroutineHandle handle = manager.StartCoroutine(Holding("outer", ended, Holding("inner", ended, LoopForever(() => { }))));
        manager.Update(Context(1));

        manager.StopCoroutine(handle);

        Assert.Equal(["inner", "outer"], ended);
        manager.Update(Context(2));
        Assert.Equal(2, ended.Count);
    }

    [Fact]
    public void ACoroutineThatStopsItselfRunsItsFinallyInTheSameUpdate_AndGoesNoFurther()
    {
        var manager = new CoroutineManager();
        var ended = new List<string>();
        CoroutineHandle handle = default;
        int after = 0;
        handle = manager.StartCoroutine(Holding("self", ended, StopSelf(() => manager.StopCoroutine(handle), () => after++)));

        manager.Update(Context(1));

        Assert.Equal(["self"], ended);
        Assert.Equal(0, after);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void ACoroutineStoppedByTheConditionItWaitsFor_GoesNoFurther()
    {
        var manager = new CoroutineManager();
        var ended = new List<string>();
        CoroutineHandle handle = default;
        int after = 0;
        var condition = new WaitUntil(() =>
        {
            manager.StopCoroutine(handle);
            return true;
        });
        handle = manager.StartCoroutine(Holding("self", ended, WaitThen(condition, () => after++)));
        manager.Update(Context(1));

        manager.Update(Context(2));

        Assert.Equal(0, after);
        Assert.Equal(["self"], ended);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void AnErrorInAFinallyBlockDoesNotKeepTheOthersFromRunning()
    {
        var manager = new CoroutineManager();
        var ended = new List<string>();
        manager.StartCoroutine(ThrowingOnStop());
        manager.StartCoroutine(Holding("other", ended, LoopForever(() => { })));
        manager.Update(Context(1));

        manager.StopAllCoroutines();

        Assert.Equal(["other"], ended);
    }

    [Fact]
    public void ACoroutineStartedByAFinallyBlockIsNotStoppedWithTheOthers()
    {
        var manager = new CoroutineManager();
        CoroutineHandle started = default;
        manager.StartCoroutine(OnStop(() => started = manager.StartCoroutine(LoopForever(() => { }))));
        manager.Update(Context(1));

        manager.StopAllCoroutines();

        Assert.True(manager.IsRunning(started));
    }

    private static IEnumerator Holding(string name, List<string> ended, IEnumerator body)
    {
        try
        {
            yield return body;
        }
        finally
        {
            ended.Add(name);
        }
    }

    private static IEnumerator StopSelf(Action stop, Action after)
    {
        stop();
        yield return CompleteImmediately(after);
        after();
    }

    private static IEnumerator WaitThen(ICoroutineInstruction wait, Action after)
    {
        yield return wait;
        after();
    }

    private static IEnumerator ThrowingOnStop()
    {
        try
        {
            yield return LoopForever(() => { });
        }
        finally
        {
            throw new InvalidOperationException("thrown by a finally block");
        }
    }

    private static IEnumerator OnStop(Action action)
    {
        try
        {
            yield return LoopForever(() => { });
        }
        finally
        {
            action();
        }
    }

    private static CoroutineUpdateContext Context(long frameIndex)
    {
        return new CoroutineUpdateContext(0.1f, 0.1f, 1f, frameIndex);
    }

    private static IEnumerator CompleteImmediately(Action action)
    {
        action();
        yield break;
    }

    private static IEnumerator WaitOneFrame(Action beforeWait, Action afterWait)
    {
        beforeWait();
        yield return null;
        afterWait();
    }

    private static IEnumerator LoopForever(Action action)
    {
        while (true)
        {
            action();
            yield return null;
        }
    }
}