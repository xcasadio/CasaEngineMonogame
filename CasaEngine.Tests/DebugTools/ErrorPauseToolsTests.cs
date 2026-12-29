using CasaEngine.Core.Logging;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary><c>errors.*</c> and <see cref="DebugToolRegistry.RequestPause"/>.</summary>
// The loggers are global: no other test may close them meanwhile.
[Collection(ProjectEnvironmentCollection.Name)]
public class ErrorPauseToolsTests
{
    private sealed class Scene : IDisposable
    {
        public Scene(bool pauseOnError = true, bool enabled = true)
        {
            Rig = new HeadlessGameRig(null);
            Tools.IsEnabled = enabled;
            if (pauseOnError)
            {
                Set("errors.pause", true);
            }
        }

        public HeadlessGameRig Rig { get; }
        public DebugToolRegistry Tools => Rig.Game.DebugTools;
        public bool IsPaused => Rig.Game.SimulationClock.IsPaused;

        public void Set(string id, bool value)
        {
            Assert.True(Tools.TryFind(id, out var tool));
            Tools.TrySet(tool, DebugToolValue.Toggle(value));
        }

        public string Read(string id)
        {
            Assert.True(Tools.TryFind(id, out var tool));
            var value = Tools.Read(tool);
            return value.Kind == DebugToolKind.Readout ? value.AsText() : value.AsBool().ToString();
        }

        public void Update() => Rig.Update();

        public void Resume() => Rig.Game.SimulationClock.Resume();

        public void Dispose() => Set("errors.pause", false);
    }

    [Fact]
    public void ByDefault_AnErrorDoesNotPause()
    {
        using var scene = new Scene(pauseOnError: false);

        Logs.WriteError("broken");
        scene.Update();

        Assert.Equal("False", scene.Read("errors.pause"));
        Assert.False(scene.IsPaused);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APauseDueWhileSteppingDropsTheStepsLeft_AndCountsTheInterruption(bool byAnError)
    {
        using var scene = new Scene();
        var clock = scene.Rig.Game.SimulationClock;
        clock.RequestSteps(10);
        scene.Update();
        scene.Update();
        int interruptions = clock.StepInterruptions;

        if (byAnError)
        {
            Logs.WriteError("broken while stepping");
        }
        else
        {
            scene.Tools.RequestPause("stop stepping");
        }

        scene.Update();

        Assert.Equal(0, clock.PendingSteps);
        Assert.True(clock.IsFrameHalted);
        Assert.Equal(interruptions + 1, clock.StepInterruptions);
    }

    [Fact]
    public void BeforeThePause_TheLastErrorSaysItWaitsForTheNextFrame()
    {
        using var scene = new Scene();
        Logs.WriteError("first");
        scene.Update();
        scene.Resume();

        Logs.WriteError("second");

        Assert.Equal("Pausing before the next frame: second", scene.Read("errors.last"));
        scene.Update();
        Assert.Matches(@"^Frame \d+: second$", scene.Read("errors.last"));
    }

    [Fact]
    public void AnError_PausesBeforeTheNextFrame_AndKeepsItsMessage()
    {
        using var scene = new Scene();

        Logs.WriteError("broken");

        Assert.False(scene.IsPaused);
        scene.Update();
        Assert.True(scene.IsPaused);
        Assert.True(scene.Rig.Game.SimulationClock.IsFrameHalted);
        Assert.EndsWith(": broken", scene.Read("errors.last"), StringComparison.Ordinal);
        Assert.Equal("1", scene.Read("errors.count"));
    }

    [Fact]
    public void AnErrorOfAnotherThread_PausesToo()
    {
        using var scene = new Scene();
        var thread = new Thread(() => Logs.WriteError("from the sound"));

        thread.Start();
        thread.Join();
        scene.Update();

        Assert.True(scene.IsPaused);
    }

    [Fact]
    public void TheSameMessage_DoesNotPauseAgain_AndAnotherOneDoes()
    {
        using var scene = new Scene();
        Logs.WriteError("broken");
        scene.Update();
        scene.Resume();

        Logs.WriteError("broken");
        scene.Update();

        Assert.False(scene.IsPaused);
        Assert.Equal("2", scene.Read("errors.count"));

        Logs.WriteError("something else");
        scene.Update();
        Assert.True(scene.IsPaused);
    }

    [Fact]
    public void ForgettingTheErrors_OrEndingTheSession_LetsAMessagePauseAgain()
    {
        using var scene = new Scene();
        Logs.WriteError("broken");
        scene.Update();
        scene.Resume();

        Assert.True(scene.Tools.TryFind("errors.clear", out var clear));
        scene.Tools.TryRun(clear);

        Assert.Equal("No error.", scene.Read("errors.last"));
        Logs.WriteError("broken");
        scene.Update();
        Assert.True(scene.IsPaused);

        scene.Rig.Game.SimulationClock.Reset();

        Assert.Equal("0", scene.Read("errors.count"));
    }

    [Fact]
    public void AScript_PausesWithAReason_EachTimeItAsks()
    {
        using var scene = new Scene(pauseOnError: false);

        scene.Tools.RequestPause("health below zero");
        scene.Update();

        Assert.True(scene.IsPaused);
        Assert.EndsWith(": health below zero", scene.Read("errors.last"), StringComparison.Ordinal);

        scene.Resume();
        scene.Tools.RequestPause("health below zero");
        scene.Update();
        Assert.True(scene.IsPaused);
    }

    [Fact]
    public void WithTheToolsOff_ARequestDoesNothing()
    {
        using var scene = new Scene(pauseOnError: false, enabled: false);

        scene.Tools.RequestPause("health below zero");
        scene.Update();

        Assert.False(scene.IsPaused);
    }
}
