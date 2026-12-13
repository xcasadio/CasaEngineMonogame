using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The FadeEntity cutscene action (ADR-0319) without a graphics device. The actors have a skinned mesh component without a
/// model, which is all the action reads and writes. A step is a quarter of a second, which a float adds exactly: the action
/// starts during the first update, and the play clock reads a quarter of a second more at each update after it. With a duration
/// of one second, the fade is half way after three steps and has ended after five.
/// </summary>
public sealed class FadeEntityCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField_AndWritesBlendAndLayeringOnlyWhenGiven()
    {
        var action = new FadeEntityCutsceneActionData
        {
            EntityName = "$actor",
            Opacity = 0.25f,
            Seconds = 1.5f,
            Blend = RiggedMaterialBlendMode.Additive,
            Layering = SkinnedBlendLayering.AllLayers,
        };
        var asset = new CutsceneAsset { Roles = { "actor" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "opacity", "seconds", "blend", "layering"], root.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("FadeEntity", root["type"]!.ToString());
        Assert.Equal("Additive", root["blend"]!.ToString());
        Assert.Equal("AllLayers", root["layering"]!.ToString());
        var back = Assert.IsType<FadeEntityCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.Equal(0.25f, back.Opacity);
        Assert.Equal(1.5f, back.Seconds);
        Assert.Equal(RiggedMaterialBlendMode.Additive, back.Blend);
        Assert.Equal(SkinnedBlendLayering.AllLayers, back.Layering);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);
        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));

        var defaults = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = new FadeEntityCutsceneActionData { EntityName = "Actor", Opacity = 0f } }, defaults);
        Assert.Equal(["type", "entity", "opacity", "seconds"], ((JObject)defaults["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void Load_OfAnActionWithOnlyItsEntityAndOpacity_UsesTheDefaults()
    {
        FadeEntityCutsceneActionData action = Load("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 0 }""");

        Assert.Equal(0f, action.Seconds);
        Assert.Null(action.Blend);
        Assert.Null(action.Layering);
        Assert.Empty(action.FormatErrors);
        Assert.True(new CutsceneAsset { RootAction = action }.Validate().IsValid);
    }

    [Theory]
    [InlineData("""{ "type": "FadeEntity", "opacity": 0 }""", "FadeEntity.entity is required.")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor" }""", "FadeEntity.opacity is required.")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": "half" }""", "FadeEntity.opacity must be a number")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 1.5 }""", "FadeEntity.opacity must be between zero and one.")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": -0.1 }""", "FadeEntity.opacity must be between zero and one.")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 0, "seconds": -1 }""", "FadeEntity.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 0, "seconds": "slow" }""", "FadeEntity.seconds must be a number")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 0, "blend": "Multiply" }""", "FadeEntity.blend must be one of Alpha, Additive, Subtractive")]
    [InlineData("""{ "type": "FadeEntity", "entity": "Actor", "opacity": 0, "layering": "Both" }""", "FadeEntity.layering must be one of AllLayers, NearestLayer")]
    public void Validate_NamesTheKeyThatIsMissingOrWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsARole_AndRefusesOneTheAssetDoesNotDeclare()
    {
        var declared = new CutsceneAsset { Roles = { "actor" }, RootAction = new FadeEntityCutsceneActionData { EntityName = "$actor", Opacity = 0f } };
        var undeclared = new CutsceneAsset { Roles = { "actor" }, RootAction = new FadeEntityCutsceneActionData { EntityName = "$other", Opacity = 0f } };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("FadeEntity.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void TheEditor_ListsTheActionAndItsFields_SummarisesIt_AndGivesItADeclaredDuration()
    {
        var action = new FadeEntityCutsceneActionData { EntityName = "Actor", Opacity = 0.5f, Seconds = 2f };

        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "FadeEntity" && kind.Category == CutsceneActionCatalog.EntityCategory);
        Assert.IsType<FadeEntityCutsceneActionData>(CutsceneActionCatalog.Create("FadeEntity"));
        Assert.Equal(["entity", "opacity", "seconds", "blend", "layering"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        Assert.True(CutsceneActionPropertyEditor.FindProperty(action, "blend")!.IsNullable);
        Assert.True(CutsceneActionPropertyEditor.FindProperty(action, "layering")!.IsNullable);
        Assert.Equal("FadeEntity  Actor → 0.5 over 2 s", CutsceneActionSummary.Describe(action));
        Assert.True(CutsceneActionDuration.TryGetProperty(action, out CutsceneActionProperty seconds, out CutsceneDurationUnit unit));
        Assert.Equal("seconds", seconds.Key);
        Assert.Equal(CutsceneDurationUnit.Seconds, unit);

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(action);
        var item = Assert.Single(layout.Items);
        Assert.Equal(2d, item.DurationSeconds);
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsEveryField()
    {
        var action = new FadeEntityCutsceneActionData { EntityName = "Actor", Opacity = 0.5f, Seconds = 2f, Blend = RiggedMaterialBlendMode.Subtractive };

        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "Fade", RootAction = action }).RootAction!;

        Assert.Equal(
            ["entity=Actor", "opacity=0.5", "seconds=2", "blend=Subtractive", "layering="],
            node.Properties.Select(property => $"{property.Name}={property.Value}").ToArray());
    }

    [Fact]
    public void WithoutATime_TheOpacityIsAppliedAtOnce_AndTheComponentIsBlendedWithTheDefaults()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, Action("Actor", 0.4f, 0f));

        Assert.Equal(0.4f, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.NearestLayer, mesh.BlendLayering);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ADuration_FadesLinearlyOnThePlayClock_FromTheOpacityOfTheStart()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        mesh.Opacity = 0.8f;
        FadeEntityCutsceneActionData action = Action("Actor", 0f, 1f);

        Play(world, action);
        Tick(world);
        Assert.Equal(0.8f, mesh.Opacity);
        Tick(world);
        Assert.Equal(0.6f, mesh.Opacity, 5);
        Tick(world);
        Assert.Equal(0.4f, mesh.Opacity, 5);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, mesh.BlendModeOverride);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ADuration_EndsOnTheExactOpacity_WhateverTheInterpolationLandsOn()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        const float Target = 0.3f;

        Play(world, Action("Actor", Target, 1f));
        for (int index = 0; index < 4; index++)
        {
            Tick(world);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
            Assert.NotEqual(Target, mesh.Opacity);
        }

        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(Target, mesh.Opacity);
        Tick(world);
        Assert.Equal(Target, mesh.Opacity);
    }

    [Fact]
    public void TheGivenBlendAndLayering_AreUsedDuringTheFade()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        FadeEntityCutsceneActionData action = Action("Actor", 0f, 1f);
        action.Blend = RiggedMaterialBlendMode.Additive;
        action.Layering = SkinnedBlendLayering.AllLayers;

        Play(world, action);
        Tick(world);
        Tick(world);

        Assert.Equal(RiggedMaterialBlendMode.Additive, mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.AllLayers, mesh.BlendLayering);
    }

    [Fact]
    public void AFadeThatEndsAtOne_GivesBackWhatTheComponentHadBeforeTheFirstFade_AcrossTwoPlays()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        mesh.BlendModeOverride = RiggedMaterialBlendMode.Subtractive;
        mesh.BlendLayering = SkinnedBlendLayering.AllLayers;

        Play(world, Action("Actor", 0f, 0.5f));
        for (int index = 0; index < 3; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(0f, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.NearestLayer, mesh.BlendLayering);

        Play(world, Action("Actor", 1f, 0.5f));
        for (int index = 0; index < 2; index++)
        {
            Tick(world);
        }

        Assert.Equal(RiggedMaterialBlendMode.Alpha, mesh.BlendModeOverride);
        Tick(world);
        Tick(world);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(1f, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Subtractive, mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.AllLayers, mesh.BlendLayering);
    }

    [Fact]
    public void AFadeThatEndsBelowOne_LeavesTheBlendInPlace_AndALaterFadeToOneStillGivesBackTheFirstState()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, Action("Actor", 0.5f, 0f));
        FadeEntityCutsceneActionData second = Action("Actor", 0.25f, 0f);
        second.Blend = RiggedMaterialBlendMode.Additive;
        Play(world, second);
        Assert.Equal(0.25f, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Additive, mesh.BlendModeOverride);

        Play(world, Action("Actor", 1f, 0f));

        Assert.Equal(1f, mesh.Opacity);
        Assert.Null(mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.AllLayers, mesh.BlendLayering);
    }

    [Fact]
    public void AFadeToOneOnAComponentThatWasNeverFaded_ChangesNothingBut_TheOpacity()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        mesh.Opacity = 0.5f;
        mesh.BlendModeOverride = RiggedMaterialBlendMode.Additive;

        Play(world, Action("Actor", 1f, 0f));

        Assert.Equal(1f, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Additive, mesh.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.AllLayers, mesh.BlendLayering);
    }

    [Fact]
    public void TheMesh_IsTheRootOneOfTheEntity_OtherwiseTheFirstOne()
    {
        World world = new();
        var rootMesh = new SkinnedMeshComponent();
        var otherMesh = new SkinnedMeshComponent();
        var rooted = new Entity { Name = "Rooted", RootComponent = rootMesh };
        rooted.AddComponent(otherMesh);
        world.Entities.Add(rooted);
        var first = new SkinnedMeshComponent();
        var second = new SkinnedMeshComponent();
        var unrooted = new Entity { Name = "Unrooted", RootComponent = new TestSceneComponent() };
        unrooted.AddComponent(first);
        unrooted.AddComponent(second);
        world.Entities.Add(unrooted);

        Play(world, new SequenceCutsceneActionData { Actions = { Action("Rooted", 0f, 0f), Action("Unrooted", 0f, 0f) } });

        Assert.Equal(0f, rootMesh.Opacity);
        Assert.Equal(1f, otherMesh.Opacity);
        Assert.Equal(0f, first.Opacity);
        Assert.Equal(1f, second.Opacity);
    }

    [Fact]
    public void AnEntityWithoutASkinnedMesh_FailsTheActionNamingIt()
    {
        World world = new();
        world.Entities.Add(new Entity { Name = "Bare", RootComponent = new TestSceneComponent() });

        Play(world, Action("Bare", 0f, 1f));

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Bare'", snapshot.ActiveActionStopReason);
        Assert.Contains("SkinnedMeshComponent", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        World world = new();

        Play(world, Action("Ghost", 0f, 0f));

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void ARole_FadesTheBoundEntityOnly()
    {
        var world = new World();
        SkinnedMeshComponent twin = AddActor(world, "Twin");
        SkinnedMeshComponent bound = AddActor(world, "Twin");
        Entity boundEntity = bound.Owner!;
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", 0f, 0f) };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = boundEntity });
        Start(world);

        Assert.Equal(0f, bound.Opacity);
        Assert.Equal(1f, twin.Opacity);
        Assert.Null(twin.BlendModeOverride);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        Entity actor = mesh.Owner!;
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", 0f, 0f) };
        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        world.Entities.Remove(actor);

        Start(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.Equal(1f, mesh.Opacity);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheComponentWhereItIs_BlendedAtTheOpacityItReached()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, Action("Actor", 0f, 2f));
        Tick(world);
        Tick(world);
        Tick(world);
        float stopped = mesh.Opacity;
        Assert.InRange(stopped, 0.01f, 0.99f);

        world.CutsceneDirector.Stop();
        for (int index = 0; index < 10; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.Equal(stopped, mesh.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, mesh.BlendModeOverride);
    }

    [Fact]
    public void TheInterpolatingUpdate_AllocatesNothing()
    {
        World world = new();
        AddActor(world, "Actor");
        Play(world, Action("Actor", 0f, 1000f));
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        FrameTime frameTime = NextFrameTime();
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    private static FadeEntityCutsceneActionData Action(string entity, float opacity, float seconds)
        => new() { EntityName = entity, Opacity = opacity, Seconds = seconds };

    private static CutsceneAsset Asset(CutsceneActionData action)
        => new() { Name = "FadeEntity", RootAction = action };

    private static FadeEntityCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<FadeEntityCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static SkinnedMeshComponent AddActor(World world, string name)
    {
        var mesh = new SkinnedMeshComponent();
        world.Entities.Add(new Entity { Name = name, RootComponent = mesh });
        return mesh;
    }

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(Asset(action));
        Start(world);
    }

    /// <summary>
    /// The first update of a play, which lets no time pass: the coroutine starts and runs its first step. Whatever it does at
    /// start is done when this returns.
    /// </summary>
    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private FrameTime NextFrameTime()
    {
        _frame++;
        return FrameTime.FromElapsedTime(Step, _frame);
    }

    /// <summary>One update of the runtime of the world: the coroutines run, then the play clock advances by a step.</summary>
    private void Tick(World world) => world.RuntimeSystems.Update(NextFrameTime());

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
