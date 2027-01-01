using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public class SkinnedMeshAnimationRuntimeTests
{
    [Fact]
    public void OverrideRuntimeAnimationAssets_DoesNotCreateLegacyRuntimeByDefault()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();

        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero),
            });

        Assert.Same(skeleton, riggedModel.SkeletonDefinition);
        Assert.Null(riggedModel.AnimationController);
        Assert.Null(riggedModel.LocalPose);
        Assert.Null(riggedModel.ModelPose);
        Assert.Single(riggedModel.AnimationClips);
    }

    [Fact]
    public void RuntimeInstances_KeepPlaybackStateIndependentForSharedRiggedModel()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();

        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero),
                CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f)),
            });

        var firstRuntime = new SkinnedMeshAnimationRuntime(riggedModel);
        var secondRuntime = new SkinnedMeshAnimationRuntime(riggedModel);

        firstRuntime.PlayAnimation(0);
        firstRuntime.Update(0.5f);
        secondRuntime.PlayAnimation(1);
        secondRuntime.Update(0.5f);

        Assert.NotSame(firstRuntime.SkinningPalette, secondRuntime.SkinningPalette);
        Assert.Equal(Vector3.Zero, firstRuntime.LocalPose.GetTransform(0).Translation);
        Assert.Equal(new Vector3(4f, 0f, 0f), secondRuntime.LocalPose.GetTransform(0).Translation);
        Assert.Equal(Vector3.Zero, firstRuntime.SkinningPalette[0].Translation);
        Assert.Equal(new Vector3(4f, 0f, 0f), secondRuntime.SkinningPalette[0].Translation);
        Assert.Null(riggedModel.AnimationController);
    }

    [Fact]
    public void AnimationTimeSeconds_WrapsOnTheLoopPeriod_ForALoopingState()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[] { CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f)).WithLoopPeriod(1.25f) });

        var runtime = new SkinnedMeshAnimationRuntime(riggedModel);
        runtime.PlayAnimation(0);
        runtime.Update(1.125f);

        Assert.Equal(1.125f, runtime.AnimationTimeSeconds, 4);
        // 1 s -> x = 8, 1.25 s -> back to x = 0: halfway through the extra interval.
        Assert.Equal(4f, runtime.LocalPose.GetTransform(0).Translation.X, 3);

        runtime.Update(0.25f);
        Assert.Equal(0.125f, runtime.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void BeginAnimation_CreatesLegacyRuntimeOnDemand()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();

        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero),
                CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f)),
            });

        riggedModel.BeginAnimation(1);
        riggedModel.Update(0.5f);

        Assert.NotNull(riggedModel.AnimationController);
        Assert.NotNull(riggedModel.LocalPose);
        Assert.NotNull(riggedModel.ModelPose);
        Assert.Equal(new Vector3(4f, 0f, 0f), riggedModel.LocalPose!.GetTransform(0).Translation);
    }

    [Fact]
    public void PlayAnimation_WithLoopFalse_HoldsTheLastPoseAndStopsPlaying()
    {
        var runtime = CreateRuntimeWithIdleAndMove();

        runtime.PlayAnimation(1, loop: false);
        runtime.Update(0.5f);
        Assert.True(runtime.IsAnimationPlaying);

        runtime.Update(2f);

        Assert.False(runtime.IsAnimationPlaying);
        Assert.Equal(1, runtime.CurrentPlayingAnimationIndex);
        Assert.Equal(new Vector3(8f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);
    }

    [Fact]
    public void PlayAnimation_ByNameWithLoopFalse_HoldsTheLastPoseAndStopsPlaying()
    {
        var runtime = CreateRuntimeWithIdleAndMove();

        Assert.True(runtime.PlayAnimation("Move", loop: false));
        Assert.False(runtime.PlayAnimation("Missing", loop: false));

        runtime.Update(2f);

        Assert.False(runtime.IsAnimationPlaying);
        Assert.Equal(new Vector3(8f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);
    }

    [Fact]
    public void PlayAnimation_ExistingSignatures_StillLoop()
    {
        var runtime = CreateRuntimeWithIdleAndMove();

        runtime.PlayAnimation(1);
        runtime.Update(1.5f);

        Assert.True(runtime.IsAnimationPlaying);
        Assert.Equal(new Vector3(4f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);

        Assert.True(runtime.PlayAnimation("Move"));
        runtime.Update(1.5f);

        Assert.True(runtime.IsAnimationPlaying);
        Assert.Equal(new Vector3(4f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFadeToAnimation_WithLoopFalse_HoldsTheLastPoseOfTheTarget()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        runtime.PlayAnimation(0);

        runtime.CrossFadeToAnimation(1, 0.25f, loop: false);
        runtime.Update(0.25f);
        runtime.Update(2f);

        Assert.False(runtime.IsAnimationPlaying);
        Assert.Equal(new Vector3(8f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFadeToAnimation_WithSettingsAndLoopFalse_HoldsTheLastPoseOfTheTarget()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        runtime.PlayAnimation(0);

        runtime.CrossFadeToAnimation(1, 0.25f, AnimationCrossFadeSettings.Default, loop: false);
        runtime.Update(0.25f);
        runtime.Update(2f);

        Assert.False(runtime.IsAnimationPlaying);
        Assert.Equal(new Vector3(8f, 0f, 0f), runtime.LocalPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFadeToAnimation_ExistingSignatures_StillLoop()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        runtime.PlayAnimation(0);

        runtime.CrossFadeToAnimation(1, 0.25f);
        runtime.Update(0.25f);
        runtime.Update(1.5f);

        Assert.True(runtime.IsAnimationPlaying);

        runtime.CrossFadeToAnimation(0, 0.25f, AnimationCrossFadeSettings.Default);
        runtime.Update(0.25f);
        runtime.Update(1.5f);

        Assert.True(runtime.IsAnimationPlaying);
    }

    [Fact]
    public void AnimationFinished_IsRelayedWithTheClipOfAFinishedNonLoopingAnimation()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        var finished = new List<AnimationClip>();
        runtime.AnimationFinished += finished.Add;

        runtime.PlayAnimation(1, loop: false);
        runtime.Update(0.6f);
        Assert.Empty(finished);

        runtime.Update(0.6f);
        Assert.Single(finished);
        Assert.Same(runtime.AnimationClips[1], finished[0]);
    }

    [Fact]
    public void AnimationFinished_IsRelayedWhenAdvanceAnimationReachesTheEnd()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        var finished = new List<AnimationClip>();
        runtime.AnimationFinished += finished.Add;

        runtime.PlayAnimation(1, loop: false);
        runtime.PauseAnimation();
        runtime.AdvanceAnimation(1.5f);

        Assert.Single(finished);
    }

    [Fact]
    public void AnimationLooped_IsRelayedOncePerTurnOfALoopingAnimation()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        var looped = new List<AnimationClip>();
        var finished = new List<AnimationClip>();
        runtime.AnimationLooped += looped.Add;
        runtime.AnimationFinished += finished.Add;

        runtime.PlayAnimation(1);
        runtime.Update(0.6f);
        Assert.Empty(looped);

        runtime.Update(1.6f);
        Assert.Equal(new[] { runtime.AnimationClips[1], runtime.AnimationClips[1] }, looped);
        Assert.Empty(finished);
    }

    [Fact]
    public void Signals_AreNotRelayedAfterTheRuntimeIsDisposed()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        var raised = 0;
        runtime.AnimationFinished += _ => raised++;
        runtime.AnimationLooped += _ => raised++;

        runtime.PlayAnimation(1, loop: false);
        var controller = runtime.AnimationController;
        runtime.Dispose();
        controller.Update(1.5f);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void StopAnimation_FromTheRelayedAnimationEvent_DoesNotThrowAndRaisesNoSignal()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[] { CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f), new AnimationEventTrack(new[] { new AnimationEventKeyframe(0.25f, "Event") })) });
        var runtime = new SkinnedMeshAnimationRuntime(riggedModel);
        var signals = 0;
        runtime.AnimationEventTriggered += _ => runtime.StopAnimation();
        runtime.AnimationFinished += _ => signals++;
        runtime.AnimationLooped += _ => signals++;

        runtime.PlayAnimation(0);
        var exception = Record.Exception(() => runtime.Update(0.3f));

        Assert.Null(exception);
        Assert.Null(runtime.AnimationController.CurrentState);
        Assert.Equal(0, signals);
    }

    [Fact]
    public void TenPauses_LeaveThePoseThatIsShown()
    {
        var runtime = CreateRuntimeWithIdleAndMove();
        // Stands for a constraint of partial weight: each pass over the same pose moves it further.
        runtime.PosePostProcessing += (local, _) =>
        {
            var joint = local.GetTransform(0);
            local.SetTransform(0, joint with { Translation = joint.Translation + Vector3.UnitY });
        };
        runtime.PlayAnimation(1);
        runtime.Update(0.25f);
        var shown = runtime.ModelPose.GetTransform(0).Translation;

        for (var pause = 0; pause < 10; pause++)
        {
            runtime.PauseAnimation();
            Assert.False(runtime.IsAnimationPlaying);
            runtime.ResumeAnimation();
        }

        Assert.Equal(shown, runtime.ModelPose.GetTransform(0).Translation);
    }

    private static SkinnedMeshAnimationRuntime CreateRuntimeWithIdleAndMove()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = CreateSkeleton();
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero),
                CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f)),
            });

        return new SkinnedMeshAnimationRuntime(riggedModel);
    }

    private static RiggedModel CreateRiggedModel()
    {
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
        return riggedModel;
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            });
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, Vector3 start, Vector3 end, AnimationEventTrack? eventTrack = null)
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
                            new AnimationKeyframe<Vector3>(0f, start),
                            new AnimationKeyframe<Vector3>(1f, end),
                        }),
                    null,
                    null),
            },
            1f,
            eventTrack);
    }
}
