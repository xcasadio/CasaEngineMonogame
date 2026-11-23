using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// Playback speed held by <see cref="SkinnedMeshComponent"/>, looping choice of the play overloads and
/// <see cref="SkinnedMeshComponent.CurrentAnimationIndex"/>. The clips are one-second clips on a single joint:
/// "Idle" stays at the origin, "Move" slides along X from 0 to 8.
/// </summary>
public class SkinnedMeshComponentPlaybackTests
{
    private const float QuarterSecond = 0.25f;

    [Fact]
    public void AnimationPlaybackSpeed_DefaultsToOne_WithoutRuntime()
    {
        var component = new SkinnedMeshComponent();

        Assert.Equal(1f, component.AnimationPlaybackSpeed);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SetBeforeTheRuntimeExists_IsKeptAndApplied()
    {
        var component = new SkinnedMeshComponent { AnimationPlaybackSpeed = 2f };
        component.SkinnedMesh = CreateSkinnedMesh();

        Assert.Equal(2f, component.AnimationPlaybackSpeed);

        component.PlayAnimation(1);
        component.Update(QuarterSecond);

        Assert.Equal(0.5f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SurvivesAnAnimationChange()
    {
        var component = CreateComponent();
        component.AnimationPlaybackSpeed = 2f;
        component.PlayAnimation(0);
        component.PlayAnimation(1);
        component.Update(QuarterSecond);

        Assert.Equal(2f, component.AnimationPlaybackSpeed);
        Assert.Equal(0.5f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SurvivesACrossFade()
    {
        var component = CreateComponent();
        component.AnimationPlaybackSpeed = 2f;
        component.PlayAnimation(0);
        component.CrossFadeToAnimation(1, 0.5f);
        component.Update(QuarterSecond);

        Assert.Equal(2f, component.AnimationPlaybackSpeed);
        Assert.Equal(0.5f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SurvivesStopAnimation()
    {
        var component = CreateComponent();
        component.AnimationPlaybackSpeed = 2f;
        component.PlayAnimation(1);
        component.StopAnimation();

        Assert.Equal(2f, component.AnimationPlaybackSpeed);

        component.PlayAnimation(1);
        component.Update(QuarterSecond);

        Assert.Equal(0.5f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SurvivesTheRecreationOfTheRuntime()
    {
        var component = CreateComponent();
        component.AnimationPlaybackSpeed = 2f;
        component.PlayAnimation(1);

        component.SkinnedMesh = CreateSkinnedMesh();

        Assert.Equal(2f, component.AnimationPlaybackSpeed);

        component.PlayAnimation(1);
        component.Update(QuarterSecond);

        Assert.Equal(0.5f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_IsCopiedByTheCopyConstructor()
    {
        var component = CreateComponent();
        component.AnimationPlaybackSpeed = 2f;

        var copy = new SkinnedMeshComponent(component);

        Assert.Equal(2f, copy.AnimationPlaybackSpeed);

        copy.PlayAnimation(1);
        copy.Update(QuarterSecond);

        Assert.Equal(0.5f, copy.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void AnimationPlaybackSpeed_SetWhilePlaying_AppliesToTheCurrentAnimation()
    {
        var component = CreateComponent();
        component.PlayAnimation(1);
        component.AnimationPlaybackSpeed = 0.5f;
        component.Update(0.5f);

        Assert.Equal(0.5f, component.AnimationPlaybackSpeed);
        Assert.Equal(0.25f, component.AnimationTimeSeconds, 4);
    }

    [Fact]
    public void PlayAnimation_WithLoopFalse_HoldsTheLastPoseAndStopsPlaying()
    {
        var component = CreateComponent();
        component.PlayAnimation(1, loop: false);

        component.Update(0.5f);
        Assert.True(component.IsAnimationPlaying);

        component.Update(2f);

        Assert.False(component.IsAnimationPlaying);
        Assert.Equal(8f, component.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void PlayAnimation_ByNameWithLoopFalse_HoldsTheLastPoseAndStopsPlaying()
    {
        var component = CreateComponent();

        Assert.True(component.PlayAnimation("Move", loop: false));
        Assert.False(component.PlayAnimation("Missing", loop: false));

        component.Update(2f);

        Assert.False(component.IsAnimationPlaying);
        Assert.Equal(8f, component.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void PlayAnimation_ExistingSignatures_StillLoop()
    {
        var byIndex = CreateComponent();
        byIndex.PlayAnimation(1);
        byIndex.Update(1.5f);

        var byName = CreateComponent();
        Assert.True(byName.PlayAnimation("Move"));
        byName.Update(1.5f);

        Assert.True(byIndex.IsAnimationPlaying);
        Assert.Equal(4f, byIndex.CurrentModelPose.GetTransform(0).Translation.X, 3);
        Assert.True(byName.IsAnimationPlaying);
        Assert.Equal(4f, byName.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void CrossFadeToAnimation_WithLoopFalse_HoldsTheLastPoseOfTheTargetAndStopsPlaying()
    {
        var component = CreateComponent();
        component.PlayAnimation(0);
        component.CrossFadeToAnimation(1, 0.25f, loop: false);

        component.Update(0.25f);
        component.Update(2f);

        Assert.False(component.IsAnimationPlaying);
        Assert.Equal(8f, component.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void CrossFadeToAnimation_WithSettingsAndLoopFalse_HoldsTheLastPoseOfTheTargetAndStopsPlaying()
    {
        var component = CreateComponent();
        component.PlayAnimation(0);
        component.CrossFadeToAnimation(1, 0.25f, AnimationCrossFadeSettings.Default, loop: false);

        component.Update(0.25f);
        component.Update(2f);

        Assert.False(component.IsAnimationPlaying);
        Assert.Equal(8f, component.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void CrossFadeToAnimation_ExistingSignatures_StillLoop()
    {
        var component = CreateComponent();
        component.PlayAnimation(0);
        component.CrossFadeToAnimation(1, 0.25f);
        component.Update(0.25f);
        component.Update(1.5f);

        // The target has played 0.25 s + 1.5 s = 1.75 s of a one-second looping clip: 0.75 s into the cycle.
        Assert.True(component.IsAnimationPlaying);
        Assert.Equal(6f, component.CurrentModelPose.GetTransform(0).Translation.X, 3);

        component.CrossFadeToAnimation(0, 0.25f, AnimationCrossFadeSettings.Default);
        component.Update(0.25f);
        component.Update(1.5f);

        Assert.True(component.IsAnimationPlaying);
    }

    [Fact]
    public void CurrentAnimationIndex_IsMinusOneBeforeAnyPlayback()
    {
        Assert.Equal(-1, new SkinnedMeshComponent().CurrentAnimationIndex);
        Assert.Equal(-1, CreateComponent().CurrentAnimationIndex);
    }

    [Fact]
    public void CurrentAnimationIndex_IsTheIndexOfTheCurrentClip()
    {
        var component = CreateComponent();

        component.PlayAnimation(1);
        Assert.Equal(1, component.CurrentAnimationIndex);

        component.PlayAnimation(0);
        Assert.Equal(0, component.CurrentAnimationIndex);

        Assert.True(component.PlayAnimation("Move", loop: false));
        Assert.Equal(1, component.CurrentAnimationIndex);
    }

    [Fact]
    public void CurrentAnimationIndex_DuringACrossFade_IsTheClipBeingFadedOutUntilThePromotion()
    {
        var component = CreateComponent();
        component.PlayAnimation(0);
        component.CrossFadeToAnimation(1, 0.5f);

        component.Update(0.25f);
        Assert.Equal(0, component.CurrentAnimationIndex);

        component.Update(0.25f);
        Assert.Equal(1, component.CurrentAnimationIndex);
    }

    [Fact]
    public void CurrentAnimationIndex_IsMinusOneAfterStopAnimation()
    {
        var component = CreateComponent();
        component.PlayAnimation(1);
        component.StopAnimation();

        Assert.Equal(-1, component.CurrentAnimationIndex);
    }

    [Fact]
    public void CurrentAnimationIndex_IsMinusOneWhileAGraphPlays()
    {
        var component = CreateComponent();
        component.PlayAnimation(1);
        component.PlayAnimationGraph(new AnimationClipNode(component.AnimationClips[0], loop: true));

        Assert.Equal(-1, component.CurrentAnimationIndex);
    }

    private static SkinnedMeshComponent CreateComponent()
    {
        return new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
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
                CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero),
                CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f)),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, Vector3 start, Vector3 end)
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
            1f);
    }
}
