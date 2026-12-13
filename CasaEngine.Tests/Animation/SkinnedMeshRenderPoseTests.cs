using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0318: a skinned mesh whose entity is drawn interpolated keeps a render pose per committed step and draws a palette
/// blended between its two last steps; the animation runtime is never changed.
/// </summary>
public sealed class SkinnedMeshRenderPoseTests
{
    private const float Step = 0.25f;

    // One joint moved from x = 0 to x = 4 in one second, looped.
    private static SkinnedMeshAnimationRuntime CreateRuntime()
    {
        var riggedModel = CreateRiggedModel();
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, new[] { CreateClip(skeleton) });
        var runtime = new SkinnedMeshAnimationRuntime(riggedModel);
        runtime.PlayAnimation(0, true);
        return runtime;
    }

    private static float DrawnX(RenderInterpolationClock clock, SkinnedMeshRenderPose pose)
    {
        clock.OpenRenderScope();
        try
        {
            return pose.SkinningPalette[0].Translation.X;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void BetweenTwoSteps_ThePaletteIsBetweenTheirPoses_AndAtAlphaOneItIsTheLogicPalette()
    {
        var runtime = CreateRuntime();
        var clock = new RenderInterpolationClock(Step);
        runtime.Update(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        clock.Commit();
        Assert.Equal(1f, DrawnX(clock, pose), 4);

        clock.Advance(Step);
        runtime.Update(Step);
        clock.Commit();
        Assert.Equal(1f, DrawnX(clock, pose), 4);
        clock.Advance(Step / 2f);
        Assert.Equal(1.5f, DrawnX(clock, pose), 4);
        clock.Advance(Step / 2f);

        clock.OpenRenderScope();
        try
        {
            Assert.Equal(1f, clock.Alpha);
            Assert.Equal(runtime.SkinningPalette, pose.SkinningPalette);
            Assert.Equal(runtime.DualQuaternionSkinningPalette, pose.DualQuaternionSkinningPalette);
            Assert.Equal(runtime.CanUseDualQuaternionSkinning, pose.CanUseDualQuaternionSkinning);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void AStepCommittedBeforeTheMeshIsUpdated_TakesThePoseOfItsFrame()
    {
        var runtime = CreateRuntime();
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        clock.Commit();
        DrawnX(clock, pose);

        // A gameplay mode commits first in the frame, the mesh is updated after: the step is drawn at the updated pose.
        clock.Advance(Step);
        clock.Commit();
        runtime.Update(3f * Step);
        clock.Advance(Step);

        Assert.Equal(3f, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void OutsideTheScope_TheLogicPalettesAreGiven()
    {
        var runtime = CreateRuntime();
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);

        Assert.Same(runtime.SkinningPalette, pose.SkinningPalette);
        Assert.Same(runtime.DualQuaternionSkinningPalette, pose.DualQuaternionSkinningPalette);
    }

    [Fact]
    public void TheRenderPose_NeverChangesTheStateOfTheAnimation()
    {
        var plain = CreateRuntime();
        var drawn = CreateRuntime();
        int plainLoops = 0, drawnLoops = 0;
        plain.AnimationLooped += _ => plainLoops++;
        drawn.AnimationLooped += _ => drawnLoops++;
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(drawn, clock);
        clock.Attach(pose);

        for (int frame = 0; frame < 40; frame++)
        {
            float delta = frame % 5 == 0 ? 0.11f : 0.07f;
            if (frame == 13)
            {
                plain.SeekAnimation(0.6f);
                drawn.SeekAnimation(0.6f);
            }
            else if (frame == 27)
            {
                plain.DriveAnimation(0.3f, delta);
                drawn.DriveAnimation(0.3f, delta);
            }
            else
            {
                plain.Update(delta);
                drawn.Update(delta);
            }

            clock.Advance(delta);
            if (frame % 3 == 0)
            {
                clock.Commit();
            }

            DrawnX(clock, pose);

            Assert.Equal(plain.AnimationTimeSeconds, drawn.AnimationTimeSeconds);
            Assert.Equal(plain.ConsumeRootMotionDelta(), drawn.ConsumeRootMotionDelta());
            Assert.Equal(plain.SkinningPalette, drawn.SkinningPalette);
            Assert.Equal(plainLoops, drawnLoops);
        }

        Assert.True(plainLoops > 0);
    }

    [Fact]
    public void DrawingTheRenderPose_AllocatesNothing()
    {
        var runtime = CreateRuntime();
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        clock.Commit();
        runtime.Update(Step);
        clock.Advance(Step);
        clock.Commit();
        DrawnX(clock, pose);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 1000; index++)
        {
            clock.Advance(0.0001d);
            clock.OpenRenderScope();
            _ = pose.SkinningPalette;
            _ = pose.DualQuaternionSkinningPalette;
            clock.CloseRenderScope();
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Theory]
    [InlineData(true, 0.5f, 2f)]
    [InlineData(true, 1.25f, 1f)]
    [InlineData(false, 3f, 4f)]
    public void ARenderTime_SamplesTheClipOfTheStateForOneStep_WithoutChangingTheState(bool loop, float renderTime, float expectedX)
    {
        var runtime = CreateRuntime();
        runtime.PlayAnimation(0, loop);
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        runtime.Update(0.3f);
        float logicTime = runtime.AnimationTimeSeconds;
        var logicPalette = (Matrix[])runtime.SkinningPalette.Clone();

        pose.SetRenderAnimationTime(renderTime);
        clock.Commit();
        clock.Advance(Step);
        Assert.Equal(expectedX, DrawnX(clock, pose), 4);
        Assert.Equal(logicTime, runtime.AnimationTimeSeconds);
        Assert.Equal(logicPalette, runtime.SkinningPalette);

        // The time was for one step: the next one draws the logic pose.
        clock.Commit();
        clock.Advance(Step);
        Assert.Equal(1.2f, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void ARenderTime_DuringACrossFade_IsIgnored()
    {
        var runtime = CreateRuntime();
        runtime.Update(0.3f);
        runtime.CrossFadeToAnimation(0, 0.5f, true);
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        float logicX = runtime.SkinningPalette[0].Translation.X;

        pose.SetRenderAnimationTime(0.75f);
        clock.Commit();
        clock.Advance(Step);

        Assert.True(runtime.IsAnimationTransitioning);
        Assert.Equal(logicX, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void SetRenderAnimationTime_OnAComponentWithoutAClock_DoesNothing()
    {
        var component = CreateEnteredComponent();
        component.Update(Step);
        float time = component.AnimationTimeSeconds;

        component.SetRenderAnimationTime(0.5f);

        Assert.Null(GetRenderPose(component));
        Assert.Equal(time, component.AnimationTimeSeconds);
    }

    [Fact]
    public void ASkinnedMeshComponent_KeepsARenderPoseWhileItsRootIsAttached()
    {
        var component = CreateEnteredComponent();
        var clock = new RenderInterpolationClock(Step);

        component.AttachRenderInterpolation(clock);
        component.Update(Step);
        Assert.Equal(2, clock.AttachedCount);
        Assert.NotNull(GetRenderPose(component));

        component.DetachRenderInterpolation();
        component.Update(Step);
        Assert.Equal(0, clock.AttachedCount);
        Assert.Null(GetRenderPose(component));

        component.AttachRenderInterpolation(clock);
        component.Update(Step);
        component.Detach();
        Assert.Equal(0, clock.AttachedCount);
    }

    private static SkinnedMeshRenderPose GetRenderPose(SkinnedMeshComponent component)
    {
        var field = typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (SkinnedMeshRenderPose)field.GetValue(component);
    }

    private static SkinnedMeshComponent CreateEnteredComponent()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField.SetValue(game, new GameComponentCollection());

        var world = new World();
        var worldGameField = typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(worldGameField);
        worldGameField.SetValue(world, game);

        var riggedModel = CreateRiggedModel();
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, new[] { CreateClip(skeleton) });
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        var component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        var entity = new Entity { Name = "Dancer", RootComponent = component };
        entity.InitializeWithWorld(world);
        return component;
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

    private static AnimationClip CreateClip(SkeletonDefinition skeleton)
    {
        return new AnimationClip(
            "Move",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(4f, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            1f);
    }
}
