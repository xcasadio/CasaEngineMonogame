using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The tools that show the time, the hitches and the memory of a game.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class MeasurementToolsTests
{
    private const long TicksPerSecond = 1000;

    private long _clock;
    private byte[] _kept = [];
    private readonly DebugToolRegistry _tools = new() { IsEnabled = true };

    private sealed class WorkComponent : EntityComponent
    {
        public Action Work { get; set; } = () => { };
        public override void Update(float elapsedTime) => Work();
        public override EntityComponent Clone() => new WorkComponent();
    }

    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);
    private readonly WorkComponent _component = new();

    public MeasurementToolsTests()
    {
        var view = HeadlessGameRig.NewView("Main");
        view.UIView = new FirstScreenTests.StubUIViewRuntime();
        _rig.Manager.ViewManager.Add(view);
        var world = HeadlessGameRig.NewWorld("First", "Camera");
        var entity = new Entity { Name = "Scripted" };
        entity.AddComponent(_component);
        world.AddEntity(entity);
        view.World = world;
        _rig.Manager.SetWorldToLoad(world);
        // A registry of the test's own: the tools of the game would read the real clock.
        _rig.Game.Measurement = new MeasurementTools(
            _rig.Game, () => _clock, TicksPerSecond, () => new DateTime(2026, 12, 25, 12, 30, 45));
        _rig.Game.Measurement.Register(_tools);
        Frame();
    }

    [Fact]
    public void AHitch_IsKeptWithItsTimeItsDurationAndItsSlowestStep()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        _component.Work = () => _clock += 80;

        Frame();
        _component.Work = () => _clock += 1;
        Frame();

        string hitches = Read("perf.hitches");
        Assert.Equal("12:30:45 frame", hitches[..14]);
        Assert.Contains("80.0 ms, slowest update/world/entities 80.0 ms", hitches);
        Assert.DoesNotContain("\n", hitches);
    }

    [Fact]
    public void Visibility_WritesTheCountsOfTheLastFrame_AndNothingOnceTheMeasureIsOff()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        var recorder = _rig.Game.Measurement.Recorder;
        recorder.BeginFrame();
        FrameProfiler.Count(FrameCounter.IndexedEntities, 512);
        FrameProfiler.Count(FrameCounter.Views, 1);
        FrameProfiler.Count(FrameCounter.KeptForViews, 87);
        FrameProfiler.Count(FrameCounter.AddedForShadows, 14);
        FrameProfiler.Count(FrameCounter.ReindexedEntities, 3);
        recorder.EndFrame();

        Assert.Equal(
            "512 indexed, 87 kept for 1 view, 14 more for shadows, 3 re-indexed, 0 without usable bounds",
            Read("perf.visibility"));

        Set("perf.measure", DebugToolValue.Toggle(false));

        Assert.Equal("Measurement is off: turn perf.measure on.", Read("perf.visibility"));
    }

    [Fact]
    public void TheHitchThreshold_IsATool()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        Set("perf.hitch_ms", DebugToolValue.Number(100));
        _component.Work = () => _clock += 80;

        Frame();

        Assert.Equal("No frame above 100 ms.", Read("perf.hitches"));
    }

    [Fact]
    public void AScriptThatAllocates_IsSeenInTheMemory()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        _component.Work = () => _kept = new byte[1_000_000];

        for (var i = 0; i < 5; i++)
        {
            Frame();
        }

        Assert.Matches(@"Game thread per frame: \d{7,} bytes on average", Read("perf.memory"));
        Assert.Equal(1_000_000, _kept.Length);
    }

    [Fact]
    public void Texts_AreRebuiltAtMostFourTimesASecond()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        Frame();
        string first = Read("perf.frame");
        _clock += 100;
        Frame();

        Assert.Same(first, Read("perf.frame"));

        _clock += 200;
        Assert.NotEqual(first, Read("perf.frame"));
    }

    [Fact]
    public void TheSteps_AreShownAsATree()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        _component.Work = () => _clock += 3;

        Frame();

        string steps = Read("perf.steps");
        Assert.Contains("\n  world 3.00 ms (own 0.00 ms) x1\n", steps);
        Assert.Contains("\n    entities 3.00 ms (own 3.00 ms) x1", steps);
    }

    [Fact]
    public void Off_NothingIsRecorded_AndTheReadoutsSaySo()
    {
        Frame();

        Assert.Null(_rig.Game.FrameRecorder);
        Assert.Contains("off", Read("perf.frame"));
    }

    [Fact]
    public void Measuring_AllocatesNothingPerFrame()
    {
        Set("perf.measure", DebugToolValue.Toggle(true));
        _component.Work = () => _clock += 80;
        for (var i = 0; i < 3; i++)
        {
            Frame();
        }

        var measurement = _rig.Game.Measurement;
        var recorder = measurement.Recorder;
        recorder.BeginFrame();
        recorder.EndFrame();
        measurement.AfterFrame();
        var before = AllocationWindow.Start();
        for (var i = 0; i < 100; i++)
        {
            recorder.BeginFrame();
            recorder.Begin("update");
            _clock += 80;
            recorder.End();
            recorder.EndFrame();
            measurement.AfterFrame();
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private void Frame()
    {
        _rig.Update();
        _rig.Draw();
    }

    private void Set(string id, DebugToolValue value)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        Assert.True(_tools.TrySet(tool, value).Succeeded);
    }

    private string Read(string id)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        return _tools.Read(tool).AsText();
    }
}
