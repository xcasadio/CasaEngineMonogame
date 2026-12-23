using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A PlayClip that starts at a given time (ADR-0305) under both kinds of director, without a graphics device. At 15 steps per
/// second, "Clip" lasts 10 steps with an event keyframe "hit" at 3 steps, and "Loop" lasts 4 steps. "Second" lasts one second,
/// with "early" at 0.25 s and "late" at 0.75 s, for the world's director, advanced by quarter seconds that a float adds exactly.
/// </summary>
public sealed class PlayClipStartPlaybackTests
{
    private const int Rate = 15;

    /// <summary>A wait of <paramref name="steps"/> steps of the director: N / rate seconds last exactly N steps (StepsFor, ADR-0304).</summary>
    private static WaitCutsceneActionData StepsWait(int steps) => new() { Seconds = (float)steps / Rate };
    private const float Quarter = 0.25f;

    private long _frame;

    [Fact]
    public void AFixedStart_ShiftsEveryStep_AndEndsTheClipAfterWhatRemains()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var times = new List<float>();
        List<string> trace = Trace(mesh, out Func<int> currentStep, out Action<int> setStep);

        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", StartSeconds = 2f / Rate } });
        for (int step = 0; step < 12; step++)
        {
            setStep(step);
            director.Step();
            times.Add(mesh.AnimationTimeSeconds);
        }

        for (int step = 0; step < 8; step++)
        {
            Assert.Equal((2 + step + 0.5f) / Rate, times[step], 5);
        }

        Assert.Equal(10f / Rate, times[8], 5);
        Assert.Equal(["hit@1", "finished@8"], trace);
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
    }

    [Fact]
    public void AStartFromTheFieldAndTheParameter_AddsThem_AndSkipsTheEventsBeforeIt()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        List<string> trace = Trace(mesh, out _, out Action<int> setStep);
        var action = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", StartSeconds = 1f / Rate, StartSecondsAddParameter = "phase" };

        director.Play(new CutsceneAsset { Name = "Clip", RootAction = action }, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["phase"] = 3f / Rate });
        for (int step = 0; step < 12; step++)
        {
            setStep(step);
            director.Step();
        }

        Assert.Equal(["finished@6"], trace);
    }

    [Fact]
    public void ALoop_StartsAtItsStartModuloItsCycle()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var loopedOn = new List<int>();
        int current = -1;
        mesh.AnimationLooped += _ => loopedOn.Add(current);
        director.Play(new CutsceneAsset
        {
            Name = "Loop",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    // 6 steps into a cycle of 4: the loop starts 2 steps in, so it first loops on step 2, then every 4 steps.
                    new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Loop", Loop = true, Wait = PlayClipWait.None, StartSeconds = 6f / Rate },
                    StepsWait(9),
                },
            },
        });

        for (current = 0; current < 10; current++)
        {
            director.Step();
        }

        Assert.Equal([2, 6], loopedOn);
    }

    [Fact]
    public void AStartPastTheEndOfAClipThatIsNotLooped_ShowsItsLastPose_AndEndsOnTheFirstStep()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        List<string> trace = Trace(mesh, out _, out Action<int> setStep);

        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", StartSeconds = 2f } });
        setStep(0);
        director.Step();

        Assert.Equal(10f / Rate, mesh.AnimationTimeSeconds, 5);
        Assert.Equal(["finished@0"], trace);
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
    }

    [Fact]
    public void ANegativeStart_FailsTheActionNamingIt()
    {
        var world = new World();
        AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var action = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", StartSecondsAddParameter = "phase" };

        director.Play(new CutsceneAsset { Name = "Clip", RootAction = action }, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["phase"] = -1f });
        director.Step();

        CutsceneDebugSnapshot snapshot = director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("PlayClip", snapshot.ActiveActionStopReason);
        Assert.Contains("'Clip'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void TheWorldsDirector_PosesTheClipAtTheStart_ThenPlaysWhatRemains()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        var events = new List<string>();
        mesh.AnimationEventTriggered += keyframe => events.Add(keyframe.EventName);

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Second", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Second", StartSeconds = 0.5f } });
        Start(world);
        Assert.Equal(0.5f, mesh.AnimationTimeSeconds);
        Assert.Equal(4f, mesh.CurrentModelPose.GetTransform(0).Translation.X, 3);

        StepAll(world, mesh);
        Assert.Equal(CutsceneRuntimeState.Playing, world.CutsceneDirector.GetDebugSnapshot().State);
        StepAll(world, mesh);

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(["late"], events);
    }

    [Fact]
    public void TheWorldsDirector_LoopsFromTheStartModuloTheCycle()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Second", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Second", Loop = true, Wait = PlayClipWait.None, StartSeconds = 2.25f } });
        Start(world);

        Assert.Equal(0.25f, mesh.AnimationTimeSeconds);
    }

    [Fact]
    public void WithoutAStart_TheClipStartsAtItsBeginning()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Second", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Second" } });
        Start(world);

        Assert.Equal(0f, mesh.AnimationTimeSeconds);
    }

    [Fact]
    public void Step_OfALoopWithAStart_DoesNotAllocate()
    {
        var world = new World();
        AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(
            new CutsceneAsset
            {
                Name = "Loop",
                RootAction = new SequenceCutsceneActionData
                {
                    Actions =
                    {
                        new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Loop", Loop = true, Wait = PlayClipWait.None, StartSecondsAddParameter = "phase" },
                        StepsWait(100000),
                    },
                },
            },
            new Dictionary<string, Entity>(),
            new Dictionary<string, float> { ["phase"] = 1f / Rate });
        for (int index = 0; index < 20; index++)
        {
            director.Step();
        }

        var before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);
    }

    /// <summary>"name@step" for each clip event and end; the step is the one <paramref name="setStep"/> last gave.</summary>
    private static List<string> Trace(SkinnedMeshComponent mesh, out Func<int> currentStep, out Action<int> setStep)
    {
        var trace = new List<string>();
        int step = -1;
        mesh.AnimationEventTriggered += keyframe => trace.Add($"{keyframe.EventName}@{step}");
        mesh.AnimationFinished += _ => trace.Add($"finished@{step}");
        currentStep = () => step;
        setStep = value => step = value;
        return trace;
    }

    /// <summary>A coroutine update that lets no time pass: it starts the action of the world's director.</summary>
    private void Start(World world)
    {
        _frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(0f, 0f, 1f, _frame));
    }

    /// <summary>One update of a quarter second: the meshes advance, then the coroutines of the world run.</summary>
    private void StepAll(World world, SkinnedMeshComponent mesh)
    {
        mesh.Update(Quarter);
        _frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(Quarter, Quarter, 1f, _frame));
    }

    private static SkinnedMeshComponent AddActor(World world, string name)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        world.Entities.Add(new Entity { Name = name, RootComponent = mesh });
        return mesh;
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
                CreateClip(skeleton, "Clip", 10f / Rate, new AnimationEventTrack([new AnimationEventKeyframe(3f / Rate, "hit")])),
                CreateClip(skeleton, "Loop", 4f / Rate, null),
                CreateClip(skeleton, "Second", 1f, new AnimationEventTrack([new AnimationEventKeyframe(0.25f, "early"), new AnimationEventKeyframe(0.75f, "late")])),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration, AnimationEventTrack events)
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
                            new AnimationKeyframe<Vector3>(duration, new Vector3(8f, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            duration,
            events);
    }
}
