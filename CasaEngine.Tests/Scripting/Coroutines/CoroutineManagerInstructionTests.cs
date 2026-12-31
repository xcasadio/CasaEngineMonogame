using System.Collections;
using CasaEngine.Framework.Scripting.Coroutines;
using Xunit;

namespace CasaEngine.Tests.Scripting.Coroutines;

public sealed class CoroutineManagerInstructionTests
{
    [Fact]
    public void WaitForSecondsUsesScaledDeltaTime()
    {
        var manager = new CoroutineManager();
        bool completed = false;

        CoroutineHandle handle = manager.StartCoroutine(WaitThenRun(new WaitForSeconds(0.3f), () => completed = true));

        manager.Update(Context(1, 0.1f, 0.5f, 0.2f));
        manager.Update(Context(2, 0.1f, 0.5f, 0.2f));
        Assert.False(completed);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(3, 0.1f, 0.5f, 0.2f));
        manager.Update(Context(4, 0.1f, 0.5f, 0.2f));

        Assert.True(completed);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void WaitForSecondsRealtimeUsesUnscaledDeltaTime()
    {
        var manager = new CoroutineManager();
        bool completed = false;

        CoroutineHandle handle = manager.StartCoroutine(WaitThenRun(new WaitForSecondsRealtime(1f), () => completed = true));

        manager.Update(Context(1, 0f, 0.5f, 0f));
        manager.Update(Context(2, 0f, 0.5f, 0f));
        Assert.False(completed);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(3, 0f, 0.5f, 0f));

        Assert.True(completed);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void WaitForFramesWaitsRequestedUpdates()
    {
        var manager = new CoroutineManager();
        bool completed = false;

        CoroutineHandle handle = manager.StartCoroutine(WaitThenRun(new WaitForFrames(2), () => completed = true));

        manager.Update(Context(1));
        manager.Update(Context(2));
        Assert.False(completed);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(3));

        Assert.True(completed);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void WaitUntilAndWaitWhileUsePredicateState()
    {
        var manager = new CoroutineManager();
        bool gate = false;
        int step = 0;

        CoroutineHandle handle = manager.StartCoroutine(Routine());

        manager.Update(Context(1));
        Assert.Equal(1, step);

        manager.Update(Context(2));
        Assert.Equal(1, step);
        gate = true;
        manager.Update(Context(3));
        Assert.Equal(2, step);

        manager.Update(Context(4));
        Assert.Equal(2, step);
        gate = false;
        manager.Update(Context(5));

        Assert.Equal(3, step);
        Assert.False(manager.IsRunning(handle));

        IEnumerator Routine()
        {
            step = 1;
            yield return new WaitUntil(() => gate);
            step = 2;
            yield return new WaitWhile(() => gate);
            step = 3;
        }
    }

    [Fact]
    public void NestedEnumeratorBlocksParentUntilCompleted()
    {
        var manager = new CoroutineManager();
        int step = 0;

        CoroutineHandle handle = manager.StartCoroutine(Parent());
        manager.Update(Context(1));
        Assert.Equal(2, step);
        Assert.True(manager.IsRunning(handle));

        manager.Update(Context(2));
        Assert.Equal(3, step);
        Assert.False(manager.IsRunning(handle));

        IEnumerator Parent()
        {
            step = 1;
            yield return Child();
            step = 3;
        }

        IEnumerator Child()
        {
            step = 2;
            yield return null;
        }
    }

    [Fact]
    public void CoroutineHandleYieldWaitsForTargetCoroutine()
    {
        var manager = new CoroutineManager();
        bool parentCompleted = false;

        CoroutineHandle childHandle = manager.StartCoroutine(WaitThenRun(new WaitForFrames(2), () => { }));
        CoroutineHandle parentHandle = manager.StartCoroutine(WaitForHandleThenRun(childHandle, () => parentCompleted = true));

        manager.Update(Context(1));
        manager.Update(Context(2));
        Assert.False(parentCompleted);
        Assert.True(manager.IsRunning(parentHandle));

        manager.Update(Context(3));
        manager.Update(Context(4));

        Assert.True(parentCompleted);
        Assert.False(manager.IsRunning(parentHandle));
    }

    [Fact]
    public void CompletedCoroutineHandleYieldResumesImmediately()
    {
        var manager = new CoroutineManager();
        bool completed = false;

        CoroutineHandle completedHandle = manager.StartCoroutine(CompleteImmediately());
        manager.Update(Context(1));

        CoroutineHandle parentHandle = manager.StartCoroutine(WaitForHandleThenRun(completedHandle, () => completed = true));
        manager.Update(Context(2));

        Assert.True(completed);
        Assert.False(manager.IsRunning(parentHandle));
    }

    [Fact]
    public void InvalidCoroutineHandleYieldResumesImmediatelyByDefault()
    {
        var manager = new CoroutineManager();
        bool completed = false;

        CoroutineHandle handle = manager.StartCoroutine(WaitForHandleThenRun(CoroutineHandle.Invalid, () => completed = true));
        manager.Update(Context(1));

        Assert.True(completed);
        Assert.False(manager.IsRunning(handle));
    }

    [Fact]
    public void CoroutineCannotWaitForItself()
    {
        var manager = new CoroutineManager();
        bool completed = false;
        CoroutineHandle handle = CoroutineHandle.Invalid;

        handle = manager.StartCoroutine(SelfWait());
        manager.Update(Context(1));

        Assert.False(completed);
        Assert.False(manager.IsRunning(handle));

        IEnumerator SelfWait()
        {
            yield return handle;
            completed = true;
        }
    }

    // ADR-0586: a finished wait that is yielded again waits its whole duration again.
    [Fact]
    public void AWaitForSecondsYieldedThreeTimesEndsAfterThreeDurations()
    {
        var manager = new CoroutineManager();
        bool completed = false;
        manager.StartCoroutine(WaitThreeTimes(new WaitForSeconds(1f), () => completed = true));

        // The first update starts the coroutine; each wait then takes two updates of half a second.
        for (int frame = 1; frame <= 6; frame++)
        {
            manager.Update(Context(frame, 0.5f));
        }

        Assert.False(completed);
        manager.Update(Context(7, 0.5f));
        Assert.True(completed);
    }

    [Fact]
    public void AWaitForSecondsRealtimeYieldedThreeTimesEndsAfterThreeDurations()
    {
        var manager = new CoroutineManager();
        bool completed = false;
        manager.StartCoroutine(WaitThreeTimes(new WaitForSecondsRealtime(1f), () => completed = true));

        // The first update starts the coroutine; each wait then takes two updates of half a second.
        for (int frame = 1; frame <= 6; frame++)
        {
            manager.Update(Context(frame, 0f, 0.5f));
        }

        Assert.False(completed);
        manager.Update(Context(7, 0f, 0.5f));
        Assert.True(completed);
    }

    [Fact]
    public void AWaitForFramesYieldedThreeTimesEndsAfterThreeCounts()
    {
        var manager = new CoroutineManager();
        bool completed = false;
        manager.StartCoroutine(WaitThreeTimes(new WaitForFrames(2), () => completed = true));

        // The first update starts the coroutine; each wait then takes two updates.
        for (int frame = 1; frame <= 6; frame++)
        {
            manager.Update(Context(frame));
        }

        Assert.False(completed);
        manager.Update(Context(7));
        Assert.True(completed);
    }

    [Fact]
    public void AWaitForSecondsRealtimeOfTenMinutesEndsOnTheUpdateTheDeltasAddUp()
    {
        var wait = new WaitForSecondsRealtime(600f);
        var context = Context(1, 0f, 1f / 60f);
        int updates = 1;
        while (!wait.IsCompleted(context) && updates < 40000)
        {
            updates++;
        }

        Assert.Equal(36000, updates);
    }

    [Fact]
    public void AnAbandonedWaitForSecondsRealtimeYieldedAgainKeepsWhatWasLeft()
    {
        var manager = new CoroutineManager();
        var wait = new WaitForSecondsRealtime(1f);
        CoroutineHandle abandoned = manager.StartCoroutine(WaitThenRun(wait, () => { }));
        manager.Update(Context(1, 0f, 0.25f));
        manager.Update(Context(2, 0f, 0.25f));
        manager.StopCoroutine(abandoned);
        bool completed = false;
        manager.StartCoroutine(WaitThenRun(wait, () => completed = true));

        // The first update starts the coroutine; three quarters of a second were left.
        for (int frame = 3; frame <= 5; frame++)
        {
            manager.Update(Context(frame, 0f, 0.25f));
        }

        Assert.False(completed);
        manager.Update(Context(6, 0f, 0.25f));
        Assert.True(completed);
    }

    private static IEnumerator WaitThreeTimes(ICoroutineInstruction instruction, Action action)
    {
        yield return instruction;
        yield return instruction;
        yield return instruction;
        action();
    }

    private static CoroutineUpdateContext Context(long frameIndex, float deltaTime = 0.1f, float unscaledDeltaTime = 0.1f, float timeScale = 1f)
    {
        return new CoroutineUpdateContext(deltaTime, unscaledDeltaTime, timeScale, frameIndex);
    }

    private static IEnumerator WaitThenRun(ICoroutineInstruction instruction, Action action)
    {
        yield return instruction;
        action();
    }

    private static IEnumerator WaitForHandleThenRun(CoroutineHandle handle, Action action)
    {
        yield return handle;
        action();
    }

    private static IEnumerator CompleteImmediately()
    {
        yield break;
    }
}