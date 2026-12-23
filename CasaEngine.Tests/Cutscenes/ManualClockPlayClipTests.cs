using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// PlayClip under a director on a game-driven clock (ADR-0304 P3, P5, P6), without a graphics device: the meshes are the
/// CPU-only ones of <see cref="PlayClipCutsceneActionTests"/>. At 15 steps per second, "Clip" lasts 10 steps and has an event
/// keyframe "hit" at 3 steps, and "Loop" lasts 4 steps.
/// </summary>
public sealed class ManualClockPlayClipTests
{
    private const int Rate = 15;

    /// <summary>A wait of <paramref name="steps"/> steps of the director: N / rate seconds last exactly N steps (StepsFor, ADR-0304).</summary>
    private static WaitCutsceneActionData StepsWait(int steps) => new() { Seconds = (float)steps / Rate };

    [Fact]
    public void AClipOfNSteps_ShowsTheMiddleOfEachStep_AndEndsAfterNSteps()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var action = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" };
        var times = new List<float>();
        long started = -1;
        long ended = -1;
        director.ActionStarted += (in CutsceneActionNotification n) => { if (ReferenceEquals(n.Action, action)) started = n.ElapsedFrames; };
        director.ActionEnded += (in CutsceneActionNotification n) => { if (ReferenceEquals(n.Action, action)) ended = n.ElapsedFrames; };

        director.Play(new CutsceneAsset { Name = "Clip", RootAction = action });
        for (int index = 0; index < 20 && ended < 0; index++)
        {
            director.Step();
            times.Add(mesh.AnimationTimeSeconds);
        }

        Assert.Equal(10, ended - started);
        for (int step = 0; step < 10; step++)
        {
            Assert.Equal((step + 0.5f) / Rate, times[step], 5);
        }

        Assert.Equal(10f / Rate, times[10], 5);
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
    }

    [Fact]
    public void TheEventKeyframeAndTheEnd_AreRaisedOnceEach_OnTheStepsThatCrossThem()
    {
        List<string> trace = Run(world => { });

        Assert.Equal(["hit@3", "finished@10"], trace);
    }

    [Fact]
    public void WorldUpdatesBetweenSteps_ChangeNothing()
    {
        List<string> quiet = Run(world => { });
        List<string> busy = Run(world =>
        {
            for (int index = 0; index < 3; index++)
            {
                world.Update(CasaEngine.Core.Time.FrameTime.FromElapsedTime(0.037f * (index + 1), index));
            }
        });

        Assert.Equal(quiet, busy);
    }

    [Fact]
    public void AnotherCaller_TakesTheComponent_AndEndsTheActionWithoutFailure()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        director.Step();
        director.Step();

        mesh.PlayAnimation("Idle", false);
        director.Step();

        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        Assert.Equal(0, mesh.CurrentAnimationIndex);
    }

    [Fact]
    public void ALoopThatDoesNotWait_LoopsOnTheSteps_AndStopsOnItsLastPoseWhenThePlayEnds()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        int loops = 0;
        mesh.AnimationLooped += _ => loops++;
        director.Play(new CutsceneAsset
        {
            Name = "Loop",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Loop", Loop = true, Wait = PlayClipWait.None },
                    StepsWait(9),
                },
            },
        });

        for (int index = 0; index < 10; index++)
        {
            director.Step();
        }

        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        float last = mesh.AnimationTimeSeconds;
        Assert.Equal(2, loops);
        for (int index = 0; index < 5; index++)
        {
            director.Step();
            mesh.Update(0.1f);
        }

        Assert.Equal(last, mesh.AnimationTimeSeconds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClipThatDoesNotWait_ShowsStepKOnStepK_InASequenceOrAParallel(bool inParallel)
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var track = new SequenceCutsceneActionData
        {
            Actions =
            {
                new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", Wait = PlayClipWait.None },
                StepsWait(9),
            },
        };
        CutsceneActionData root = inParallel ? new ParallelCutsceneActionData { Actions = { track } } : track;
        director.Play(new CutsceneAsset { Name = "NoWait", RootAction = root });

        for (int step = 0; step < 9; step++)
        {
            director.Step();
            Assert.Equal((step + 0.5f) / Rate, mesh.AnimationTimeSeconds, 5);
        }
    }

    /// <summary>Plays "Clip" for 12 steps and returns "name@step" for each clip event and end, after calling <paramref name="between"/> between steps.</summary>
    private static List<string> Run(Action<World> between)
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var trace = new List<string>();
        int step = -1;
        mesh.AnimationEventTriggered += keyframe => trace.Add($"{keyframe.EventName}@{step}");
        mesh.AnimationFinished += _ => trace.Add($"finished@{step}");
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        for (step = 0; step < 12; step++)
        {
            director.Step();
            between(world);
        }

        return trace;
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
                CreateClip(skeleton, "Idle", 1f, null),
                CreateClip(skeleton, "Clip", 10f / Rate, new AnimationEventTrack([new AnimationEventKeyframe(3f / Rate, "hit")])),
                CreateClip(skeleton, "Loop", 4f / Rate, null),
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
