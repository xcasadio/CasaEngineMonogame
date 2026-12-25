using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>Turning the tools off while the game runs ends every effect of the tools of the engine.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DebugToolsTurnedOffTests
{
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly PhysicsDebugViewRendererComponent _volumes;
    private readonly CasaEngineGame _game;
    private readonly DebugToolRegistry _tools;

    public DebugToolsTurnedOffTests()
    {
        _game = _rig.Game;
        _volumes = new PhysicsDebugViewRendererComponent(_game);
        _rig.Set(typeof(CasaEngineGame), "<PhysicsDebugViewRendererComponent>k__BackingField", _volumes);
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        _rig.UpdateWorld();
        _rig.Update();
        _tools = _game.DebugTools;
        _tools.IsEnabled = true;
    }

    [Theory]
    [InlineData("physics.debug_draw")]
    [InlineData("time.pause")]
    [InlineData("camera.free")]
    [InlineData("errors.pause")]
    [InlineData("ui.inspect")]
    [InlineData("perf.measure")]
    [InlineData("perf.overlay")]
    public void EachToggle_IsOffOnceTheToolsAre_AndStaysOffWhenTheyComeBack(string id)
    {
        Set(id, DebugToolValue.Toggle(true));
        Assert.True(Read(id).AsBool());

        _tools.IsEnabled = false;
        Assert.False(Read(id).AsBool());

        _tools.IsEnabled = true;
        Assert.False(Read(id).AsBool());
    }

    [Fact]
    public void TheSpeed_TheStepsAndTheirPause_AreGivenBack()
    {
        Set("time.speed", DebugToolValue.Number(0.25f));
        Assert.True(_tools.TryRun(Find("time.step"), 5).Succeeded);

        _tools.IsEnabled = false;

        Assert.False(_game.SimulationClock.IsPaused);
        Assert.Equal(0, _game.SimulationClock.PendingSteps);
        Assert.Equal(1f, _game.SimulationClock.Speed);
    }

    [Fact]
    public void APauseOfTheToolsThenAStep_IsLifted()
    {
        Set("time.pause", DebugToolValue.Toggle(true));
        Assert.True(_tools.TryRun(Find("time.step"), 1).Succeeded);
        _rig.Update();

        _tools.IsEnabled = false;

        Assert.False(_game.SimulationClock.IsPaused);
    }

    [Fact]
    public void APauseOfTheGameThenAStepOfTheTools_Stays()
    {
        _game.SimulationClock.Pause();
        Assert.True(_tools.TryRun(Find("time.step"), 1).Succeeded);
        _rig.Update();

        _tools.IsEnabled = false;

        Assert.True(_game.SimulationClock.IsPaused);
    }

    [Fact]
    public void ThePauseOfAnError_IsLifted_AndALaterErrorPausesNothing()
    {
        Set("errors.pause", DebugToolValue.Toggle(true));
        Logs.WriteError("Turned off test error.");
        _rig.Update();
        Assert.True(_game.SimulationClock.IsPaused);

        _tools.IsEnabled = false;
        Assert.False(_game.SimulationClock.IsPaused);

        Logs.WriteError("Another turned off test error.");
        _tools.IsEnabled = true;
        _rig.Update();
        Assert.False(_game.SimulationClock.IsPaused);
    }

    [Fact]
    public void ThePauseAndTheSpeedOfTheGame_AreNotTouched()
    {
        _game.SimulationClock.Speed = 0.5f;
        _game.SimulationClock.Pause();
        _volumes.DisplayPhysics = true;
        Set("time.pause", DebugToolValue.Toggle(true));

        _tools.IsEnabled = false;

        Assert.True(_game.SimulationClock.IsPaused);
        Assert.Equal(0.5f, _game.SimulationClock.Speed);
        Assert.True(_volumes.DisplayPhysics);
    }

    private DebugTool Find(string id)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        return tool;
    }

    private void Set(string id, DebugToolValue value)
    {
        var result = _tools.TrySet(Find(id), value);
        Assert.True(result.Succeeded, result.Error);
    }

    private DebugToolValue Read(string id) => _tools.Read(Find(id));
}
