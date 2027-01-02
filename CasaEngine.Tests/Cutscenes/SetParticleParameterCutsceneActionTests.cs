using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The SetParticleParameter cutscene action (ADR-0657) without a graphics device. A play runs one update of no time, during
/// which the action starts, then updates of a given length.
/// </summary>
public sealed class SetParticleParameterCutsceneActionTests
{
    private long _frame;

    [Theory]
    [InlineData(0.125f)]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    public void The_Value_Goes_From_The_Present_One_By_Elapsed_Time_Whatever_The_Rate(float delta)
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");

        Play(world, Action("Fire", 3f, 2f));
        Tick(world, delta);
        Assert.Equal(1f, Value(particles));
        Ticks(world, delta, 1f);
        Assert.Equal(2f, Value(particles), 5);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        Ticks(world, delta, 1f);

        Assert.Equal(3f, Value(particles));
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void A_Game_Driven_Clock_Counts_Steps(int rate)
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(rate);

        director.Play(Asset(Action("Fire", 3f, 2f)));
        for (int step = 0; step < rate + 1; step++)
        {
            director.Step();
        }

        Assert.Equal(2f, Value(particles), 5);
        for (int step = 0; step < rate; step++)
        {
            director.Step();
        }

        Assert.Equal(3f, Value(particles));
    }

    [Fact]
    public void Without_A_Duration_The_Value_Is_Applied_At_Once_And_Stays()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");

        Play(world, Action("Fire", 3f, 0f));

        Assert.Equal(3f, Value(particles));
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void A_Skipped_Play_Gives_The_Final_Value_At_Once()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        Play(world, Action("Fire", 3f, 10f));
        Ticks(world, 0.25f, 1f);
        Assert.InRange(Value(particles), 1f, 2f);

        world.CutsceneDirector.Stop();

        Assert.Equal(3f, Value(particles));
        particles.SetParameter("density", 0.5f);
        Ticks(world, 0.25f, 1f);
        Assert.Equal(0.5f, Value(particles));
    }

    [Fact]
    public void A_Failed_Play_Gives_The_Final_Value_At_Once()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        SetParticleParameterCutsceneActionData action = Action("Fire", 3f, 10f);
        action.Wait = false;

        Play(world, new SequenceCutsceneActionData { Actions = { action, new WaitCutsceneActionData { Seconds = 0.5f }, Action("Ghost", 0f, 0f) } });
        Ticks(world, 0.25f, 1f);

        Assert.Equal(CutsceneRuntimeState.Failed, State(world));
        Assert.Equal(3f, Value(particles));
    }

    [Fact]
    public void A_Replaced_Play_Gives_The_Final_Value_Before_The_Next_One_Starts()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        Play(world, Action("Fire", 3f, 10f));
        Ticks(world, 0.25f, 1f);

        Play(world, Action("Fire", 0f, 10f));
        Assert.Equal(3f, Value(particles));
        Ticks(world, 0.25f, 5.25f);

        Assert.Equal(1.5f, Value(particles), 5);
    }

    [Fact]
    public void A_Change_That_Is_Not_Waited_For_Goes_On_With_The_Sequence_And_Ends_With_The_Play()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        SetParticleParameterCutsceneActionData action = Action("Fire", 3f, 2f);
        action.Wait = false;

        Play(world, new SequenceCutsceneActionData { Actions = { action, new WaitCutsceneActionData { Seconds = 1f } } });
        Ticks(world, 0.25f, 0.75f);
        Assert.InRange(Value(particles), 1.25f, 2f);
        Ticks(world, 0.25f, 1f);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(3f, Value(particles));
    }

    [Fact]
    public void A_Later_Action_Takes_The_Parameter_From_The_Change_In_Progress()
    {
        World world = new();
        ParticleSystemComponent particles = AddEmitter(world, "Fire");
        SetParticleParameterCutsceneActionData first = Action("Fire", 4f, 10f);
        first.Wait = false;

        Play(world, new SequenceCutsceneActionData
        {
            Actions = { first, new WaitCutsceneActionData { Seconds = 0.5f }, Action("Fire", 0f, 0f), new WaitCutsceneActionData { Seconds = 1f } },
        });
        Ticks(world, 0.25f, 3f);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(0f, Value(particles));
    }

    [Theory]
    [InlineData("Ghost", "density", "'Ghost' was not found")]
    [InlineData("Bare", "density", "exactly one ParticleSystemComponent, but has 0")]
    [InlineData("Twice", "density", "exactly one ParticleSystemComponent, but has 2")]
    [InlineData("Fire", "nobody", "no number parameter 'nobody'")]
    public void A_Target_That_Cannot_Take_The_Value_Fails_The_Action(string entity, string parameter, string message)
    {
        World world = new();
        AddEmitter(world, "Fire");
        world.Entities.Add(new Entity { Name = "Bare", RootComponent = new SkinnedMeshComponent() });
        ParticleSystemComponent first = AddEmitter(world, "Twice");
        first.Owner!.AddComponent(new ParticleSystemComponent());
        SetParticleParameterCutsceneActionData action = Action(entity, 3f, 1f);
        action.Parameter = parameter;

        Play(world, action);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains(message, snapshot.ActiveActionStopReason);
        Assert.Equal(1f, Value(first));
    }

    [Fact]
    public void The_Steps_Of_A_Change_Allocate_Nothing()
    {
        World world = new();
        AddEmitter(world, "Fire");
        Play(world, Action("Fire", 3f, 1000f));
        for (int index = 0; index < 5; index++)
        {
            Tick(world, 0.25f);
        }

        FrameTime frameTime = NextFrameTime(0.25f);
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void SaveLoad_RoundTrips_And_The_Loader_Uses_The_Defaults()
    {
        var action = new SetParticleParameterCutsceneActionData { EntityName = "$actor", Parameter = "density", Value = 2f, Duration = 1.5f, Wait = false };
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { Roles = { "actor" }, RootAction = action }, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "parameter", "value", "duration", "wait"], root.Properties().Select(property => property.Name).ToArray());
        var back = Assert.IsType<SetParticleParameterCutsceneActionData>(loaded.RootAction);
        Assert.Equal(("$actor", "density", (float?)2f, 1.5f, false), (back.EntityName, back.Parameter, back.Value, back.Duration, back.Wait));
        Assert.True(loaded.Validate().IsValid);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(back));

        var defaults = Assert.IsType<SetParticleParameterCutsceneActionData>(
            Load("""{ "type": "SetParticleParameter", "entity": "Fire", "parameter": "density", "value": 0 }""").RootAction);
        Assert.Equal((0f, true), (defaults.Duration, defaults.Wait));
    }

    [Theory]
    [InlineData("""{ "type": "SetParticleParameter", "parameter": "density", "value": 0 }""", "SetParticleParameter.entity is required.")]
    [InlineData("""{ "type": "SetParticleParameter", "entity": "Fire", "value": 0 }""", "SetParticleParameter.parameter is required.")]
    [InlineData("""{ "type": "SetParticleParameter", "entity": "Fire", "parameter": "density" }""", "SetParticleParameter.value is required.")]
    [InlineData("""{ "type": "SetParticleParameter", "entity": "Fire", "parameter": "two words", "value": 0 }""", "SetParticleParameter.parameter 'two words' is not a parameter name")]
    [InlineData("""{ "type": "SetParticleParameter", "entity": "Fire", "parameter": "density", "value": "much" }""", "SetParticleParameter.value must be a number")]
    [InlineData("""{ "type": "SetParticleParameter", "entity": "Fire", "parameter": "density", "value": 0, "duration": -1 }""", "SetParticleParameter.duration must be greater than or equal to zero.")]
    public void Validate_Names_The_Key_That_Is_Missing_Or_Wrong(string json, string message)
    {
        var error = Assert.Single(Load(json).Validate().Messages);

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void The_Editor_Lists_The_Action_And_Its_Fields_Summarises_It_And_Places_It()
    {
        var action = new SetParticleParameterCutsceneActionData { EntityName = "Fire", Parameter = "density", Value = 3f, Duration = 2f };

        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "SetParticleParameter" && kind.Category == CutsceneActionCatalog.EntityCategory);
        Assert.IsType<SetParticleParameterCutsceneActionData>(CutsceneActionCatalog.Create("SetParticleParameter"));
        Assert.Equal(["entity", "parameter", "value", "duration", "wait"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        Assert.Equal("SetParticleParameter  Fire density → 3 over 2 s", CutsceneActionSummary.Describe(action));
        Assert.True(CutsceneActionDuration.TryGetProperty(action, out CutsceneActionProperty duration, out _));
        Assert.Equal("duration", duration.Key);
        Assert.Equal(2d, Assert.Single(CutsceneTimelineProjection.Build(action).Items).DurationSeconds);
        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "P", RootAction = action }).RootAction!;
        Assert.Equal(5, node.Properties.Count);
    }

    private static SetParticleParameterCutsceneActionData Action(string entity, float value, float duration)
        => new() { EntityName = entity, Parameter = "density", Value = value, Duration = duration };

    private static CutsceneAsset Asset(CutsceneActionData action) => new() { Name = "Particles", RootAction = action };

    private static CutsceneAsset Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return asset;
    }

    private static ParticleSystemComponent AddEmitter(World world, string name)
    {
        var effect = new ParticleEffectAsset();
        effect.Emitters.Add(new ParticleEmitterDefinition());
        effect.Parameters.Add(new ParticleParameter { Name = "density", DefaultNumber = 1f });
        var particles = new ParticleSystemComponent();
        particles.SetParticleEffectAsset(effect);
        world.Entities.Add(new Entity { Name = name, RootComponent = particles });
        return particles;
    }

    private static float Value(ParticleSystemComponent particles)
    {
        Assert.True(particles.TryGetParameter("density", out float value));
        return value;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(Asset(action));
        Tick(world, 0f);
    }

    private FrameTime NextFrameTime(float delta)
    {
        _frame++;
        return FrameTime.FromElapsedTime(delta, _frame);
    }

    private void Tick(World world, float delta) => world.RuntimeSystems.Update(NextFrameTime(delta));

    private void Ticks(World world, float delta, float seconds)
    {
        for (int index = 0; index < (int)MathF.Round(seconds / delta); index++)
        {
            Tick(world, delta);
        }
    }
}
