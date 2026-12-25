using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary><c>perf.gpu</c> with a card that answers when the test says.</summary>
public sealed class GpuFrameTimerTests
{
    private sealed class FakeQueries : IGpuQueries
    {
        private readonly Dictionary<int, ulong> _written = new(1024);
        private int _names;

        public ulong Clock;
        public int Frame;
        public int Latency = 2;
        public readonly Dictionary<int, int> WrittenIn = new(1024);
        public int Alive;

        public int Create()
        {
            Alive++;
            return ++_names;
        }

        public void Delete(int query) => Alive--;

        public void Timestamp(int query)
        {
            _written[query] = Clock;
            WrittenIn[query] = Frame;
        }

        public bool IsReady(int query) => Frame - WrittenIn[query] >= Latency;

        public ulong Nanoseconds(int query)
        {
            Assert.True(IsReady(query), "A result read before it was there would block.");
            return _written[query];
        }
    }

    private readonly FakeQueries _queries = new();

    private void DrawFrame(FrameRecorder recorder, ulong sceneNanoseconds)
    {
        _queries.Frame++;
        recorder.BeginFrame();
        recorder.Begin("update");
        recorder.End();
        recorder.Begin("draw");
        _queries.Clock += 100_000;
        recorder.Begin("scene");
        _queries.Clock += sceneNanoseconds;
        recorder.End();
        recorder.End();
        recorder.EndFrame();
    }

    [Fact]
    public void DrawnSteps_AreTimedAFewFramesLater_AndNothingElse()
    {
        using var timer = new GpuFrameTimer(_queries);
        var recorder = new FrameRecorder(() => 0, 1000) { Gpu = timer };

        DrawFrame(recorder, 2_000_000);
        DrawFrame(recorder, 2_000_000);
        Assert.Equal(0, timer.SampleCount);
        DrawFrame(recorder, 2_000_000);

        Assert.Equal(1, timer.SampleCount);
        Assert.Equal(2f, timer.AverageLatency());
        // update is step 0, draw 1, scene 2.
        Assert.False(recorder.IsDrawnStep(0));
        Assert.Equal(0f, timer.Average(0));
        Assert.Equal(2.1f, timer.Average(1), 3);
        Assert.Equal(2f, timer.Average(2), 3);
    }

    [Fact]
    public void ACardTooFarBehind_SkipsFrames_AndTheQueriesAreGivenBack()
    {
        var timer = new GpuFrameTimer(_queries);
        var recorder = new FrameRecorder(() => 0, 1000) { Gpu = timer };
        _queries.Latency = 1000;

        for (var i = 0; i < GpuFrameTimer.SlotCount + 3; i++)
        {
            DrawFrame(recorder, 1_000_000);
        }

        Assert.Equal(3, timer.SkippedFrames);
        Assert.Equal(0, timer.SampleCount);
        timer.Dispose();
        Assert.Equal(0, _queries.Alive);
    }

    [Fact]
    public void StepsBeyondTheCapacity_AreCountedAsNotTimed()
    {
        using var timer = new GpuFrameTimer(_queries);
        timer.BeginFrame();

        for (var i = 0; i < GpuFrameTimer.MaxPairs + 2; i++)
        {
            timer.Open(0);
            timer.Close();
        }

        timer.EndFrame(true);

        Assert.Equal(2, timer.UntimedSteps);
    }

    [Fact]
    public void AWarmTimer_AllocatesNothing()
    {
        using var timer = new GpuFrameTimer(_queries);
        var recorder = new FrameRecorder(() => 0, 1000) { Gpu = timer };
        for (var i = 0; i < 20; i++)
        {
            DrawFrame(recorder, 1_000_000);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 100; i++)
        {
            DrawFrame(recorder, 1_000_000);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void ACardWithoutTimestamps_MakesTheToolUnavailableWithItsReason()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        var measurement = new MeasurementTools(rig.Game) { OpenGpuQueries = () => new GpuQuerySupport(null, "No timer queries.", true) };
        var tools = new DebugToolRegistry { IsEnabled = true };
        measurement.Register(tools);
        Assert.True(tools.TryFind("perf.gpu", out var gpu));

        Assert.Equal("No timer queries.", tools.UnavailableReason(gpu));
        measurement.SetOn(true);
        Assert.Null(measurement.Recorder.Gpu);
    }
}
