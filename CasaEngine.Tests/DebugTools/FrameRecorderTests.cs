using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

public class FrameRecorderTests
{
    private sealed class Clock
    {
        public long Ticks;
        public long Read() => Ticks;
    }

    private readonly Clock _clock = new();

    private FrameRecorder NewRecorder() => new(_clock.Read, 1000);

    private void Step(string name, long ticks)
    {
        FrameProfiler.Begin(name);
        _clock.Ticks += ticks;
        FrameProfiler.End();
    }

    private static int IndexOf(FrameRecorder recorder, string name, int parent = -1)
    {
        for (var i = 0; i < recorder.StepCount; i++)
        {
            if (recorder.GetStepName(i) == name && recorder.GetStepParent(i) == parent)
            {
                return i;
            }
        }

        return -1;
    }

    [Fact]
    public void NestedSteps_KeepTheirTotalTheirOwnTimeAndTheirCalls()
    {
        var recorder = NewRecorder();

        recorder.BeginFrame();
        FrameProfiler.Begin("draw");
        _clock.Ticks += 5;
        Step("shadows", 2);
        Step("shadows", 3);
        _clock.Ticks += 1;
        FrameProfiler.End();
        _clock.Ticks += 4;
        recorder.EndFrame();

        var draw = IndexOf(recorder, "draw");
        var shadows = IndexOf(recorder, "shadows", draw);
        Assert.Equal(1, recorder.FrameCount);
        Assert.Equal(15, recorder.GetFrameTicks(0));
        Assert.Equal(new FrameStepSample(11, 6, 1), recorder.GetStep(0, draw));
        Assert.Equal(new FrameStepSample(5, 5, 2), recorder.GetStep(0, shadows));
    }

    [Fact]
    public void AFrameThatEndsWithAnOpenStep_IsDiscarded()
    {
        var recorder = NewRecorder();

        recorder.BeginFrame();
        FrameProfiler.Begin("update");
        recorder.EndFrame();

        Assert.Equal(0, recorder.FrameCount);
        Assert.Equal(1, recorder.DiscardedFrames);

        // The next frame starts clean.
        recorder.BeginFrame();
        Step("update", 2);
        recorder.EndFrame();
        Assert.Equal(new FrameStepSample(2, 2, 1), recorder.GetStep(0, IndexOf(recorder, "update")));
    }

    [Fact]
    public void AnEndWithoutAStep_DiscardsTheFrame()
    {
        var recorder = NewRecorder();

        recorder.BeginFrame();
        FrameProfiler.End();
        recorder.EndFrame();

        Assert.Equal(0, recorder.FrameCount);
        Assert.Equal(1, recorder.DiscardedFrames);
    }

    [Fact]
    public void StepsAndLevelsBeyondTheCapacity_AreCountedAndTheFrameIsKept()
    {
        var recorder = NewRecorder();
        var names = Enumerable.Range(0, FrameRecorder.MaxSteps + 3).Select(i => "step" + i).ToArray();

        recorder.BeginFrame();
        foreach (var name in names)
        {
            Step(name, 1);
        }

        recorder.EndFrame();

        Assert.Equal(FrameRecorder.MaxSteps, recorder.StepCount);
        Assert.Equal(3, recorder.OverflowCount);
        Assert.Equal(1, recorder.FrameCount);

        var deep = NewRecorder();
        deep.BeginFrame();
        for (var i = 0; i < FrameRecorder.MaxDepth + 2; i++)
        {
            FrameProfiler.Begin(names[i]);
        }

        for (var i = 0; i < FrameRecorder.MaxDepth + 2; i++)
        {
            FrameProfiler.End();
        }

        deep.EndFrame();
        Assert.Equal(FrameRecorder.MaxDepth, deep.StepCount);
        Assert.Equal(2, deep.OverflowCount);
        Assert.Equal(1, deep.FrameCount);
    }

    [Fact]
    public void OnlyTheLastFramesAreKept()
    {
        var recorder = NewRecorder();

        for (var frame = 1; frame <= FrameRecorder.FrameCapacity + 1; frame++)
        {
            recorder.BeginFrame();
            Step("update", frame);
            recorder.EndFrame();
        }

        Assert.Equal(FrameRecorder.FrameCapacity, recorder.FrameCount);
        Assert.Equal(FrameRecorder.FrameCapacity + 1, recorder.GetFrameTicks(0));
        Assert.Equal(2, recorder.GetFrameTicks(FrameRecorder.FrameCapacity - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => recorder.GetFrameTicks(FrameRecorder.FrameCapacity));
    }

    [Fact]
    public void AnotherThread_AndTheTimeBetweenFrames_AreNotRecorded()
    {
        var recorder = NewRecorder();

        recorder.BeginFrame();
        var other = new Thread(() => Step("other", 1));
        other.Start();
        other.Join();
        recorder.EndFrame();
        Step("between", 1);

        Assert.Equal(0, recorder.StepCount);
    }

    [Fact]
    public void TwoRecorders_DoNotMix()
    {
        var first = NewRecorder();
        var second = NewRecorder();

        first.BeginFrame();
        Step("first", 1);
        first.EndFrame();
        second.BeginFrame();
        Step("second", 2);
        second.EndFrame();

        Assert.Equal("first", first.GetStepName(0));
        Assert.Equal("second", second.GetStepName(0));
        Assert.Equal(1, first.StepCount);
        Assert.Equal(1, second.StepCount);
    }

    [Fact]
    public void Off_AndOn_AllocateNothing()
    {
        var recorder = NewRecorder();
        recorder.BeginFrame();
        Step("update", 1);
        recorder.EndFrame();

        var before = AllocationWindow.Start();
        for (var frame = 0; frame < 100; frame++)
        {
            FrameProfiler.Begin("update");
            FrameProfiler.End();
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);

        before = AllocationWindow.Start();
        for (var frame = 0; frame < 100; frame++)
        {
            recorder.BeginFrame();
            FrameProfiler.Begin("update");
            FrameProfiler.End();
            recorder.EndFrame();
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
