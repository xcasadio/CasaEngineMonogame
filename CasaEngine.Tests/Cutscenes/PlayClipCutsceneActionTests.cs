using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The PlayClip cutscene action (ADR-0303) without a graphics device: the skinned meshes are the CPU-only ones of
/// <c>SkinnedMeshComponentPlaybackTests</c>. "Idle" and "Swing" last one second ("Swing" slides along X from 0 to 8) and
/// "Long" lasts a thousand. A step is a quarter of a second, which a float adds exactly.
/// </summary>
public sealed class PlayClipCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var action = new PlayClipCutsceneActionData
        {
            EntityName = "$actor",
            Clip = "Swing",
            Loop = true,
            Wait = PlayClipWait.None,
            Hold = true,
            Speed = 1.5f,
            FadeSeconds = 0.25f,
        };
        var asset = new CutsceneAsset { Roles = { "actor" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal("PlayClip", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        Assert.Equal("Swing", root["clip"]!.ToString());
        Assert.Equal("none", root["wait"]!.ToString());
        var back = Assert.IsType<PlayClipCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.Equal("Swing", back.Clip);
        Assert.True(back.Loop);
        Assert.Equal(PlayClipWait.None, back.Wait);
        Assert.True(back.Hold);
        Assert.Equal(1.5f, back.Speed);
        Assert.Equal(0.25f, back.FadeSeconds);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);
    }

    [Fact]
    public void Load_OfAnActionWithOnlyItsRequiredFields_UsesTheDefaults()
    {
        PlayClipCutsceneActionData action = Load("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing" }""");

        Assert.False(action.Loop);
        Assert.Equal(PlayClipWait.End, action.Wait);
        Assert.False(action.Hold);
        Assert.Equal(1f, action.Speed);
        Assert.Equal(0f, action.FadeSeconds);
        Assert.Empty(action.FormatErrors);
    }

    [Fact]
    public void Validate_RefusesALoopThatWaitsForItsEnd_ButNotWithWaitNone()
    {
        var waiting = ValidateAction(JObject.Parse("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "loop": true }"""));
        var defaultWait = Assert.Single(waiting);
        Assert.StartsWith("PlayClip.loop with wait \"end\"", defaultWait.Message);

        Assert.Single(ValidateAction(JObject.Parse("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "loop": true, "wait": "end" }""")));
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "loop": true, "wait": "none" }""")));
    }

    [Theory]
    [InlineData("""{ "type": "PlayClip", "clip": "Swing" }""", "PlayClip.entity is required.")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor" }""", "PlayClip.clip is required.")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "" }""", "PlayClip.clip must be a non-empty string")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "wait": "later" }""", "PlayClip.wait must be \"end\" or \"none\"")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "loop": "yes", "wait": "none" }""", "PlayClip.loop must be true or false")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "hold": 1 }""", "PlayClip.hold must be true or false")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "speed": 0 }""", "PlayClip.speed must be greater than zero.")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "speed": "fast" }""", "PlayClip.speed must be a number")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "fade_seconds": -1 }""", "PlayClip.fade_seconds must be greater than or equal to zero.")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_RefusesARoleTheAssetDoesNotDeclare()
    {
        var asset = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new PlayClipCutsceneActionData { EntityName = "$other", Clip = "Swing", Wait = PlayClipWait.None },
        };

        var error = Assert.Single(asset.Validate().Messages);

        Assert.Equal("PlayClip.entity '$other' is not a declared role of the cutscene.", error.Message);
    }

    [Fact]
    public void TheCatalog_ListsTheActionUnderAnimation_AndTheSummaryNamesTheEntityAndTheClip()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "PlayClip" && kind.Category == CutsceneActionCatalog.AnimationCategory);
        Assert.IsType<PlayClipCutsceneActionData>(CutsceneActionCatalog.Create("PlayClip"));
        Assert.Equal("PlayClip  Actor: Swing", CutsceneActionSummary.Describe(new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Swing" }));
        Assert.Equal("PlayClip  (none): (none)", CutsceneActionSummary.Describe(new PlayClipCutsceneActionData()));
    }

    [Fact]
    public void TheEditor_ListsEveryFieldOfTheAction()
    {
        var action = new PlayClipCutsceneActionData();

        string[] keys = CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray();

        Assert.Equal(["entity", "clip", "loop", "wait", "hold", "speed", "fade_seconds", "start_seconds", "start_seconds_add"], keys);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void WaitEnd_EndsWhenTheClipEnds_NotBefore()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);

        Play(world, Action("Actor", "Swing"));
        for (int index = 0; index < 3; index++)
        {
            StepAll(world, mesh);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        }

        StepAll(world, mesh);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(8f, mesh.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void AfterTheEnd_TheLastPoseIsHeld_WhateverHoldSays()
    {
        // O2: a clip that is not looped keeps its last pose in the controller, so Hold needs no code at run time.
        foreach (bool hold in new[] { true, false })
        {
            World world = NewWorld(out SkinnedMeshComponent mesh, out _);
            PlayClipCutsceneActionData action = Action("Actor", "Swing");
            action.Hold = hold;
            Play(world, action);
            for (int index = 0; index < 4; index++)
            {
                StepAll(world, mesh);
            }

            Assert.Equal(CutsceneRuntimeState.Completed, State(world));
            for (int index = 0; index < 5; index++)
            {
                StepAll(world, mesh);
            }

            Assert.False(mesh.IsAnimationPlaying);
            Assert.Equal(1f, mesh.AnimationTimeSeconds, 4);
            Assert.Equal(8f, mesh.CurrentModelPose.GetTransform(0).Translation.X, 3);
        }
    }

    [Fact]
    public void WaitNone_EndsAtOnce_AndTheClipKeepsPlaying()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        PlayClipCutsceneActionData action = Action("Actor", "Swing");
        action.Wait = PlayClipWait.None;

        Play(world, action);
        StepAll(world, mesh);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.True(mesh.IsAnimationPlaying);
        Assert.Equal(0.25f, mesh.AnimationTimeSeconds, 4);
        StepAll(world, mesh);
        Assert.Equal(0.5f, mesh.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void ALoop_WithWaitNone_RunsOnAfterTheAction()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        PlayClipCutsceneActionData action = Action("Actor", "Swing");
        action.Loop = true;
        action.Wait = PlayClipWait.None;

        Play(world, action);
        for (int index = 0; index < 10; index++)
        {
            StepAll(world, mesh);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.True(mesh.IsAnimationPlaying);
    }

    [Fact]
    public void TheSpeed_IsAppliedToTheComponent_AndTheEndComesAtDurationOverSpeed()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        PlayClipCutsceneActionData action = Action("Actor", "Swing");
        action.Speed = 2f;

        Play(world, action);
        StepAll(world, mesh);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        StepAll(world, mesh);

        Assert.Equal(2f, mesh.AnimationPlaybackSpeed);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TheFade_CrossFadesIn_AndItsOwnFadeDoesNotEndTheAction()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        // The outgoing clip has reached its end before the fade starts: that end must not count for the action.
        mesh.PlayAnimation("Idle", loop: false);
        for (int index = 0; index < 4; index++)
        {
            mesh.Update(Step);
        }

        PlayClipCutsceneActionData action = Action("Actor", "Swing");
        action.FadeSeconds = 0.5f;
        Play(world, action);
        StepAll(world, mesh);

        Assert.True(mesh.IsAnimationTransitioning);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        StepAll(world, mesh);
        StepAll(world, mesh);
        Assert.False(mesh.IsAnimationTransitioning);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        StepAll(world, mesh);
        StepAll(world, mesh);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(1f, mesh.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AMissingClip_FailsTheActionNamingTheEntityAndTheClip()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);

        Play(world, Action("Actor", "Dance"));
        StepAll(world, mesh);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Dance'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, mesh.AnimationPlayGeneration);
    }

    [Fact]
    public void AnEntityWithoutASkeleton_FailsTheActionNamingTheEntityAndTheClip()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Plain", RootComponent = new StaticSpriteComponent() });

        Play(world, Action("Plain", "Swing"));
        StepAll(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Plain'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Swing'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void AnUnknownEntity_FailsTheActionNamingTheEntityAndTheClip()
    {
        var world = new World();

        Play(world, Action("Ghost", "Swing"));
        StepAll(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Swing'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void WithoutARootSkinnedMesh_TheFirstOneAmongTheComponentsPlaysTheClip()
    {
        var world = new World();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        var entity = new Entity { Name = "Actor", RootComponent = new StaticSpriteComponent() };
        entity.AddComponent(mesh);
        world.Entities.Add(entity);

        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);

        Assert.True(mesh.IsAnimationPlaying);
        Assert.Equal(0.25f, mesh.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheClipRunning()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);

        world.CutsceneDirector.Stop();
        StepAll(world, mesh);
        StepAll(world, mesh);

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.True(mesh.IsAnimationPlaying);
        Assert.Equal(0.75f, mesh.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void ARole_PlaysTheClipOnTheBoundEntityOnly()
    {
        var world = new World();
        Entity first = AddActor(world, "Twin", out SkinnedMeshComponent firstMesh);
        Entity second = AddActor(world, "Twin", out SkinnedMeshComponent secondMesh);
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", "Swing") };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = second });
        Start(world);
        StepAll(world, firstMesh, secondMesh);

        Assert.NotSame(first, second);
        Assert.False(firstMesh.IsAnimationPlaying);
        Assert.Equal(0, firstMesh.AnimationPlayGeneration);
        Assert.True(secondMesh.IsAnimationPlaying);
        Assert.Equal(0.25f, secondMesh.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void TwoPlaysOfTheSameAsset_PlayTheirOwnClipOnTheirOwnEntity()
    {
        var world = new World();
        Entity left = AddActor(world, "Left", out SkinnedMeshComponent leftMesh);
        Entity right = AddActor(world, "Right", out SkinnedMeshComponent rightMesh);
        CutsceneDirector rightDirector = world.RuntimeSystems.CreateCutsceneDirector();
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", "Swing") };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = left });
        rightDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = right });
        Start(world);
        StepAll(world, leftMesh, rightMesh);
        StepAll(world, leftMesh, rightMesh);

        Assert.Equal(0.5f, leftMesh.AnimationTimeSeconds, 4);
        Assert.Equal(0.5f, rightMesh.AnimationTimeSeconds, 4);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        Assert.Equal(CutsceneRuntimeState.Playing, rightDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void TheCounter_RisesOnEachCallThatTakesTheComponent()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        Assert.Equal(0, mesh.AnimationPlayGeneration);

        int last = 0;
        void Rose(string call)
        {
            Assert.True(mesh.AnimationPlayGeneration > last, call);
            last = mesh.AnimationPlayGeneration;
        }

        Assert.True(mesh.PlayAnimation("Idle"));
        Rose("PlayAnimation(name)");
        Assert.True(mesh.PlayAnimation("Idle", loop: false));
        Rose("PlayAnimation(name, loop)");
        mesh.PlayAnimation(1);
        Rose("PlayAnimation(index)");
        mesh.PlayAnimation(1, loop: false);
        Rose("PlayAnimation(index, loop)");
        mesh.CrossFadeToAnimation(0, 0.5f);
        Rose("CrossFadeToAnimation(index, seconds)");
        mesh.CrossFadeToAnimation(0, 0.5f, loop: false);
        Rose("CrossFadeToAnimation(index, seconds, loop)");
        mesh.CrossFadeToAnimation(0, 0.5f, AnimationCrossFadeSettings.Default);
        Rose("CrossFadeToAnimation(index, seconds, settings)");
        mesh.CrossFadeToAnimation(0, 0.5f, AnimationCrossFadeSettings.Default, loop: false);
        Rose("CrossFadeToAnimation(index, seconds, settings, loop)");
        mesh.PlayAnimationGraph(new AnimationClipNode(mesh.AnimationClips[0], loop: true));
        Rose("PlayAnimationGraph");
        mesh.StopAnimation();
        Rose("StopAnimation");
        mesh.PauseAnimation();
        Rose("PauseAnimation");
        mesh.AnimationPlaybackSpeed = 0.5f;
        Rose("AnimationPlaybackSpeed changed");

        mesh.AnimationPlaybackSpeed = 0.5f;
        Assert.Equal(last, mesh.AnimationPlayGeneration);
        mesh.ResumeAnimation();
        Assert.Equal(last, mesh.AnimationPlayGeneration);
    }

    [Fact]
    public void APauseByAnotherCaller_EndsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));

        mesh.PauseAnimation();
        world.CoroutineManager.Update(Context());

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ASpeedSetToZeroByAnotherCaller_EndsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));

        mesh.AnimationPlaybackSpeed = 0f;
        world.CoroutineManager.Update(Context());

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TheCounter_DoesNotRiseForAClipThatDoesNotExist_AndOutlivesTheRuntime()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        mesh.PlayAnimation("Idle");
        int generation = mesh.AnimationPlayGeneration;

        Assert.False(mesh.PlayAnimation("Missing"));
        Assert.Equal(generation, mesh.AnimationPlayGeneration);

        mesh.SkinnedMesh = CreateSkinnedMesh();

        Assert.Equal(generation, mesh.AnimationPlayGeneration);
        mesh.PlayAnimation("Idle");
        Assert.Equal(generation + 1, mesh.AnimationPlayGeneration);
    }

    [Fact]
    public void ADifferentClipPlayedByAnotherCaller_EndsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));

        mesh.PlayAnimation("Idle", loop: true);
        world.CoroutineManager.Update(Context());

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.True(mesh.IsAnimationPlaying);
    }

    [Fact]
    public void StopAnimationByAnotherCaller_EndsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);

        mesh.StopAnimation();
        world.CoroutineManager.Update(Context());

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TheSameClipRelaunchedInALoopByAnotherCaller_EndsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);

        mesh.PlayAnimation("Swing", loop: true);
        world.CoroutineManager.Update(Context());

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.True(mesh.IsAnimationPlaying);
    }

    [Fact]
    public void AnEntityRemovedFromTheWorld_FailsTheActionInTheNextUpdate()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out Entity actor);
        Play(world, Action("Actor", "Swing"));
        StepAll(world, mesh);

        world.Entities.Remove(actor);
        world.CoroutineManager.Update(Context());

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Swing'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void WaitingForTheEnd_AllocatesNothing()
    {
        World world = NewWorld(out SkinnedMeshComponent mesh, out _);
        Play(world, Action("Actor", "Long"));
        for (int index = 0; index < 5; index++)
        {
            StepAll(world, mesh);
        }

        CoroutineUpdateContext context = Context();
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.CoroutineManager.Update(context);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    private static PlayClipCutsceneActionData Action(string entity, string clip)
        => new() { EntityName = entity, Clip = clip };

    private static PlayClipCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<PlayClipCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static World NewWorld(out SkinnedMeshComponent mesh, out Entity actor)
    {
        var world = new World();
        actor = AddActor(world, "Actor", out mesh);
        return world;
    }

    private static Entity AddActor(World world, string name, out SkinnedMeshComponent mesh)
    {
        mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        var entity = new Entity { Name = name, RootComponent = mesh };
        world.Entities.Add(entity);
        return entity;
    }

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Clip", RootAction = action });
        Start(world);
    }

    /// <summary>
    /// A coroutine update that lets no time pass: it starts the action, so that the next steps see the clip advance by whole steps
    /// (a mesh updated before its clip is started has nothing to advance).
    /// </summary>
    private void Start(World world)
    {
        _frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(0f, 0f, 1f, _frame));
    }

    private CoroutineUpdateContext Context()
    {
        _frame++;
        return new CoroutineUpdateContext(Step, Step, 1f, _frame);
    }

    /// <summary>One update: the meshes advance, then the coroutines of the world run.</summary>
    private void StepAll(World world, params SkinnedMeshComponent[] meshes)
    {
        foreach (SkinnedMeshComponent mesh in meshes)
        {
            mesh.Update(Step);
        }

        world.CoroutineManager.Update(Context());
    }

    private static SkinnedMesh CreateSkinnedMesh()
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            });

        var riggedModel = new RiggedModel();
        var rootNode = new RiggedModel.RiggedModelNode
        {
            Name = "Root",
            IsTheRootNode = true,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 0,
            BindLocalTransformMg = Matrix.Identity,
            LocalTransformMg = Matrix.Identity,
            CombinedTransformMg = Matrix.Identity,
            OffsetMatrixMg = Matrix.Identity,
        };

        riggedModel.RootNodeOfTree = rootNode;
        riggedModel.FirstRealBoneInTree = rootNode;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.FlatListToAllNodes.Add(rootNode);
        riggedModel.FlatListToBoneNodes.Add(rootNode);
        riggedModel.NumberOfBonesInUse = 1;
        riggedModel.NumberOfNodesInUse = 1;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", 1f, Vector3.Zero),
                CreateClip(skeleton, "Swing", 1f, new Vector3(8f, 0f, 0f)),
                CreateClip(skeleton, "Long", 1000f, new Vector3(8f, 0f, 0f)),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration, Vector3 end)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(duration, end),
                        }),
                    null,
                    null),
            },
            duration);
    }
}
