using CasaEngine.Core.Logging;
using CasaEngine.Demos.Demos;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Remote;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The tools of the debug tools demo, which come and go with it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolsDemoTests
{
    [Fact]
    public void TheToolsOfTheDemo_AreAddedThenRemovedWithIt()
    {
        var registry = new HeadlessGameRig().Game.DebugTools;
        int dropped = 0;
        float spin = 1f;
        float load = 0f;
        var tools = new DebugToolsDemoTools(
            count => dropped += count, () => spin, value => spin = value, () => load, value => load = value);

        // Twice: the demo can be left and entered again.
        for (int i = 0; i < 2; i++)
        {
            tools.Add(registry);
            Assert.True(registry.TryFind("demo.drop_boxes", out var drop));
            Assert.True(registry.TryFind("demo.spin_speed", out var speed));

            Assert.True(registry.TryRun(drop, 3).Succeeded);
            Assert.True(registry.TrySet(speed, DebugToolValue.Number(2f)).Succeeded);
            Assert.Equal(2f, spin);
            Assert.True(registry.TryFind("demo.load_ms", out var work));
            Assert.True(registry.TrySet(work, DebugToolValue.Number(40f)).Succeeded);
            Assert.Equal(40f, load);

            Assert.True(registry.TryFind("demo.error", out var error));
            var logged = new DebugLogBuffer();
            Logs.AddLogger(logged);
            try
            {
                Assert.True(registry.TryRun(error, 1).Succeeded);
            }
            finally
            {
                Logs.RemoveLogger(logged);
            }

            var line = Assert.Single(logged.Read(null, 10).Entries, entry => entry.Level == "error");
            Assert.Equal(DebugToolsDemoTools.ErrorMessage, line.Message);

            tools.Remove(registry);
            Assert.False(registry.TryFind("demo.error", out _));
            Assert.False(registry.TryFind("demo.drop_boxes", out _));
            Assert.False(registry.TryFind("demo.spin_speed", out _));
            Assert.False(registry.TryFind("demo.load_ms", out _));
        }

        Assert.Equal(6, dropped);
    }

    [Fact]
    public void LeavingTheDemo_RemovesTheCategoryItsScriptDrewIn()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Game.DebugTools.IsEnabled = true;
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        rig.Update();
        var registry = rig.Game.DebugTools;
        var tools = new DebugToolsDemoTools(_ => { }, () => 0f, _ => { }, () => 0f, _ => { });
        tools.Add(registry);
        rig.Game.DebugDraw.Line(Vector3.Zero, Vector3.One, Color.Red,
            new DebugDrawOptions { Category = DebugToolsDemoTools.DrawCategory });
        Assert.True(registry.TryFind("draw.script." + DebugToolsDemoTools.DrawCategory, out _));

        tools.Remove(registry);

        Assert.False(registry.TryFind("draw.script." + DebugToolsDemoTools.DrawCategory, out _));
        rig.Game.DebugTools.IsEnabled = false;
    }

    [Fact]
    public void LeavingTheDemo_GivesBackTheTimeTheViewAndTheVolumes()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        var game = rig.Game;
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        rig.Update();
        // DemosGame draws the physics volumes.
        var volumes = new PhysicsDebugViewRendererComponent(game) { DisplayPhysics = true };
        rig.Set(typeof(CasaEngineGame), "<PhysicsDebugViewRendererComponent>k__BackingField", volumes);
        var registry = game.DebugTools;
        var tools = new DebugToolsDemoTools(_ => { }, () => 0f, _ => { }, () => 0f, _ => { });
        tools.Add(registry);
        Set("physics.debug_draw", DebugToolValue.Toggle(false));

        Set("time.speed", DebugToolValue.Number(0.25f));
        Set("time.pause", DebugToolValue.Toggle(true));
        Set("camera.free", DebugToolValue.Toggle(true));
        Set("perf.overlay", DebugToolValue.Toggle(true));
        game.UpdateDebugTools(default, default);
        var view = rig.Manager.ViewManager.ActiveView;
        Assert.NotNull(view.ViewpointOverride);

        tools.Remove(registry);

        Assert.False(game.SimulationClock.IsPaused);
        Assert.Equal(1f, game.SimulationClock.Speed);
        Assert.False(registry.Read(Find("camera.free")).AsBool());
        Assert.Null(view.ViewpointOverride);
        Assert.True(volumes.DisplayPhysics);
        Assert.False(registry.Read(Find("perf.overlay")).AsBool());
        Assert.False(registry.Read(Find("perf.measure")).AsBool());

        DebugTool Find(string id)
        {
            Assert.True(registry.TryFind(id, out var tool), id);
            return tool;
        }

        void Set(string id, DebugToolValue value)
        {
            var result = registry.TrySet(Find(id), value);
            Assert.True(result.Succeeded, result.Error);
        }
    }
}
