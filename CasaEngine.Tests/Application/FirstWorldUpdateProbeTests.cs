#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

public sealed class FirstWorldUpdateProbeTests
{
    [Theory]
    [InlineData(null, 0.125f)]
    [InlineData("0", 0f)]
    [InlineData("250", 0.25f)]
    [InlineData("500", 0.5f)]
    public void TheFirstDeltaReachesTheWorldComponentAndProxyWithoutRewritingClocks(string milliseconds, float seconds)
    {
        var records = new List<string>();
        var probe = Create(records, delta: milliseconds);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var manager = AttachProbe(world, probe);
        manager.TimeScale = 2f;
        var mode = new RecordingMode();
        world.SetGameplayMode(mode);
        var component = new RecordingComponent();
        EditorWorldEditingService.AddEntity(world, new Entity { RootComponent = component });
        var proxy = new RecordingProxy();
        typeof(World).GetProperty(nameof(World.GameplayProxy))!.SetValue(world, proxy);

        Assert.True(probe.BeforeWorldReady(world, world.Game.ExecutionPolicy));
        probe.WorldReadyReset(TimeSpan.Zero, TimeSpan.Zero);
        for (int i = 0; i < 3; i++)
        {
            var elapsed = TimeSpan.FromSeconds(0.125);
            var total = TimeSpan.FromSeconds(10 + i * 0.125);
            var gameTime = new GameTime(total, elapsed);
            manager.UpdateWorld(gameTime);

            var delivered = mode.Frames[i];
            float expected = i == 0 ? seconds : 0.125f;
            Assert.Equal(expected, delivered.UnscaledDeltaTime);
            Assert.Equal(expected * 2f, delivered.DeltaTime);
            Assert.Equal(delivered.DeltaTime, component.Deltas[i]);
            Assert.Equal(delivered.DeltaTime, proxy.Deltas[i]);
            Assert.Equal(0.25f * (i + 1), delivered.TotalTime);
            Assert.Equal((float)total.TotalSeconds, delivered.UnscaledTotalTime);
            Assert.Equal(2f, delivered.TimeScale);
            Assert.Equal(i + 1L, delivered.FrameIndex);
            Assert.Equal(elapsed, gameTime.ElapsedGameTime);
            Assert.Equal(total, gameTime.TotalGameTime);

            string record = Assert.Single(records, line => line.Contains($"event=U{i} "));
            Assert.Contains($"presentations={(i == 2 ? 1 : 0)} ", record);
            Assert.Contains($"u0_ms={milliseconds ?? "none"} ", record);
            if (i != 0)
            {
                probe.FramePresented();
            }
        }

        Assert.Equal(2, records.Count(line => line.Contains("event=presented ") && line.EndsWith("loop_updates=1")));
    }

    [Fact]
    public void AWorldReplacementStopsTheOldSamplesAndDoesNotRearmTheProbe()
    {
        var records = new List<string>();
        var probe = Create(records, delta: "500");
        var first = EntityLeavesWorldDetachTests.CreateWorld();
        var replacement = new World { ExecutionPolicyOverride = GameplayExecutionPolicies.Runtime };
        var manager = AttachProbe(first, probe);
        var firstMode = new RecordingMode();
        first.SetGameplayMode(firstMode);
        var replacementMode = new RecordingMode();
        replacement.SetGameplayMode(replacementMode);
        var elapsed = TimeSpan.FromSeconds(0.125);
        var time = new GameTime(elapsed, elapsed);

        Assert.True(probe.BeforeWorldReady(first, first.Game.ExecutionPolicy));
        manager.UpdateWorld(time);
        Assert.Equal(0.5f, Assert.Single(firstMode.Frames).DeltaTime);

        manager.RestoreWorld(replacement);
        Assert.False(probe.BeforeWorldReady(replacement, GameplayExecutionPolicies.Runtime));
        manager.UpdateWorld(time);
        Assert.Equal(0.125f, Assert.Single(replacementMode.Frames).DeltaTime);
        manager.RestoreWorld(first);
        manager.UpdateWorld(time);
        Assert.Equal(0.125f, firstMode.Frames[1].DeltaTime);
        probe.FramePresented();
        Assert.DoesNotContain(records, line => line.Contains("event=U1 ") || line.Contains("event=presented "));
    }

    [Theory]
    [InlineData(FirstWorldUpdateProbe.WallDelayVariable, "-1")]
    [InlineData(FirstWorldUpdateProbe.WallDelayVariable, "2001")]
    [InlineData(FirstWorldUpdateProbe.DeltaVariable, "501")]
    [InlineData(FirstWorldUpdateProbe.DeltaVariable, "2.5")]
    public void MalformedConfigurationIdentifiesTheInput(string variable, string value)
    {
        string Read(string name) => name == FirstWorldUpdateProbe.EnableVariable ? "1" : name == variable ? value : null;
        var error = Assert.Throws<InvalidOperationException>(() =>
            FirstWorldUpdateProbe.Create(GameplayExecutionPolicies.Runtime, Read, _ => { }));

        Assert.Contains(variable, error.Message);
    }

    [Fact]
    public void TheProbeIsOptInAndNotAvailableForHostedPlay()
    {
        var hosted = GameplayExecutionPolicies.EditorSimulation;
        Assert.Null(FirstWorldUpdateProbe.Create(hosted, _ => null, _ => throw new InvalidOperationException()));
        Assert.Throws<InvalidOperationException>(() =>
            FirstWorldUpdateProbe.Create(hosted, n => n == FirstWorldUpdateProbe.EnableVariable ? "1" : null, _ => { }));
        Assert.Throws<InvalidOperationException>(() =>
            FirstWorldUpdateProbe.Create(GameplayExecutionPolicies.Runtime, n => n == FirstWorldUpdateProbe.DeltaVariable ? "0" : null, _ => { }));

        var probe = Create([], delta: "500");
        Assert.False(probe.BeforeWorldReady(new World { ExecutionPolicyOverride = hosted }, GameplayExecutionPolicies.Runtime));
    }

    private static FirstWorldUpdateProbe Create(List<string> records, string delta)
    {
        return FirstWorldUpdateProbe.Create(GameplayExecutionPolicies.Runtime, name => name switch
        {
            FirstWorldUpdateProbe.EnableVariable => "1",
            FirstWorldUpdateProbe.DeltaVariable => delta,
            _ => null,
        }, records.Add);
    }

    private static GameManager AttachProbe(World world, FirstWorldUpdateProbe probe)
    {
        typeof(CasaEngineGame).GetProperty(nameof(CasaEngineGame.StartupUpdateProbe), BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(world.Game, probe);
        var manager = new GameManager(world.Game);
        manager.RestoreWorld(world);
        return manager;
    }

    private sealed class RecordingMode : GameplayMode
    {
        public List<FrameTime> Frames { get; } = [];
        public override void Update(FrameTime frameTime) => Frames.Add(frameTime);
    }

    private sealed class RecordingComponent : TransformComponent
    {
        public List<float> Deltas { get; } = [];
        public override void Update(float elapsedTime) => Deltas.Add(elapsedTime);
    }

    private sealed class RecordingProxy : GameplayProxy
    {
        public List<float> Deltas { get; } = [];
        public override void Update(float elapsedTime) => Deltas.Add(elapsedTime);
        public override void InitializeWithWorld(World world) { }
        public override void Draw() { }
        public override void OnHit(Collision collision) { }
        public override void OnHitEnded(Collision collision) { }
        public override void OnBeginPlay(World world) { }
        public override void OnEndPlay(World world) { }
        public override IGameplayProxy Clone() => throw new NotSupportedException();
    }
}
#endif
