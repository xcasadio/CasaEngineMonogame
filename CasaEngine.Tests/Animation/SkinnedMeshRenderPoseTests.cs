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
/// ADR-0323: a skinned mesh whose entity is drawn interpolated keeps a render pose per committed step and draws a palette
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
        int plainEvents = 0, drawnEvents = 0;
        plain.AnimationLooped += _ => plainLoops++;
        drawn.AnimationLooped += _ => drawnLoops++;
        plain.AnimationEventTriggered += _ => plainEvents++;
        drawn.AnimationEventTriggered += _ => drawnEvents++;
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
            Assert.Equal(plainEvents, drawnEvents);
            if (frame % 4 == 0)
            {
                pose.SetRenderAnimationTime(frame * 0.05f);
            }
        }

        Assert.True(plainLoops > 0);
        Assert.True(plainEvents > 0);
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
    public void ARenderTime_UnderAppliedRootMotion_KeepsTheRootAtItsBind()
    {
        var runtime = CreateRuntime();
        runtime.RootMotionMode = RootMotionMode.Apply;
        runtime.Update(0.3f);
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        Assert.Equal(0f, runtime.SkinningPalette[0].Translation.X, 4);

        pose.SetRenderAnimationTime(0.5f);
        clock.Commit();
        clock.Advance(Step);

        Assert.Equal(0f, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void TwoStepsWithoutADrawing_EachKeepTheirRenderTime()
    {
        var runtime = CreateRuntime();
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);

        pose.SetRenderAnimationTime(0.25f);
        clock.Commit();
        clock.Advance(Step);
        pose.SetRenderAnimationTime(0.5f);
        clock.Commit();

        Assert.Equal(1f, DrawnX(clock, pose), 4);
        clock.Advance(Step / 2f);
        Assert.Equal(1.5f, DrawnX(clock, pose), 4);
        clock.Advance(Step / 2f);
        Assert.Equal(2f, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void ARenderTime_GivenBeforeTheStateIsReplaced_IsIgnored()
    {
        var runtime = CreateRuntime();
        runtime.Update(0.3f);
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);

        pose.SetRenderAnimationTime(0.75f);
        runtime.PlayAnimation(0, true);
        clock.Commit();
        clock.Advance(Step);

        Assert.Equal(runtime.SkinningPalette[0].Translation.X, DrawnX(clock, pose), 4);
        Assert.Equal(0f, DrawnX(clock, pose), 4);
    }

    [Fact]
    public void ARenderTime_WithAGraphOrAnEnabledLayer_IsIgnored()
    {
        var graphed = CreateRuntime();
        graphed.PlayAnimationGraph(new AnimationClipNode(graphed.AnimationClips[0], loop: true) { TimeSeconds = 0.25f });
        AssertRenderTimeIgnored(graphed);

        var layered = CreateRuntime();
        layered.Update(0.3f);
        layered.SetAnimationLayer(1, layered.AnimationClips[0], weight: 1f);
        layered.Update(0.1f);
        AssertRenderTimeIgnored(layered);
    }

    private static void AssertRenderTimeIgnored(SkinnedMeshAnimationRuntime runtime)
    {
        var clock = new RenderInterpolationClock(Step);
        var pose = new SkinnedMeshRenderPose(runtime, clock);
        clock.Attach(pose);
        float logicX = runtime.SkinningPalette[0].Translation.X;

        pose.SetRenderAnimationTime(0.9f);
        clock.Commit();
        clock.Advance(Step);

        Assert.Equal(logicX, DrawnX(clock, pose), 4);
        Assert.NotEqual(3.6f, logicX, 2);
    }

    [Fact]
    public void ResettingTheRoot_DrawsTheSkeletonAtThePoseOfTheFrame()
    {
        var component = CreateEnteredComponent();
        var clock = new RenderInterpolationClock(Step);
        component.AttachRenderInterpolation(clock);
        component.PlayAnimation(0, true);
        component.Update(Step);
        var pose = GetRenderPose(component);
        clock.Commit();
        DrawnX(clock, pose);

        clock.Advance(Step);
        component.Update(Step);
        clock.Commit();
        DrawnX(clock, pose);

        // A teleport before the mesh is updated: the reset takes the pose of this frame, at any alpha.
        component.ResetInterpolation();
        component.Update(Step);
        Assert.Equal(0.75f * 4f, DrawnX(clock, pose), 4);
        clock.Advance(Step / 2f);
        Assert.Equal(0.75f * 4f, DrawnX(clock, pose), 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResettingTheRoot_ResetsASkeletonOfTheEntityThatIsNotTheRoot(bool asSceneChild)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
        var world = new World();
        typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world, game);
        var riggedModel = CreateRiggedModel();
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, new[] { CreateClip(skeleton) });
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        var component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        var root = new PlayerStartComponent();
        var entity = new Entity { Name = "Dancer", RootComponent = root };
        if (asSceneChild)
        {
            root.AddChildComponent(component);
        }
        else
        {
            entity.AddComponent(component);
        }

        entity.InitializeWithWorld(world);
        var clock = new RenderInterpolationClock(Step);
        root.AttachRenderInterpolation(clock);
        component.PlayAnimation(0, true);
        component.Update(Step);
        var pose = GetRenderPose(component);
        Assert.NotNull(pose);
        clock.Commit();
        DrawnX(clock, pose);
        clock.Advance(Step);
        component.Update(Step);
        clock.Commit();
        DrawnX(clock, pose);

        root.ResetInterpolation();
        component.Update(Step);

        Assert.Equal(0.75f * 4f, DrawnX(clock, pose), 4);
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

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void TwoCommitsAcrossAClipChange_KeepTheirRootAndJointTogetherOnlyInSynchronousMode(bool synchronous, bool sampleFirst)
    {
        var mesh = CreateCompensatedActor();
        var clock = synchronous
            ? new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true)
            : new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(clock);
        if (!synchronous)
        {
            mesh.Update(0f);
            DrawnX(clock, GetRenderPose(mesh));
        }

        CommitCompensatedMove(clock, mesh, sampleFirst);
        clock.Advance(Step);
        mesh.Position = new Vector3(6f, 0f, 0f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, fromRootX: 0f, toRootX: 6f, fromJointX: synchronous ? 6f : 0f, toJointX: 0f);
        Assert.Equal(6f, mesh.WorldMatrixWithScale.Translation.X + mesh.CurrentModelPose.GetTransform(0).Translation.X);
    }

    [Theory]
    [InlineData(Step, 0f)]
    [InlineData(Step / 2f, -3f)]
    [InlineData(0f, -6f)]
    public void SynchronousAttachment_KeepsItsPoseThroughUnrenderedCommits(double delay, float fromRootX)
    {
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        CommitCompensatedMove(clock, mesh);

        clock.Advance(delay);
        mesh.Position = new Vector3(6f, 0f, 0f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, fromRootX, 6f, 6f - fromRootX, 0f);
    }

    [Fact]
    public void SynchronousAttachment_DoesNotDeferItsInitialPoseUntilTheFirstDraw()
    {
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        CommitCompensatedMove(clock, mesh);

        AssertDrawnInterval(clock, mesh, -6f, 0f, 12f, 6f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SynchronousReset_CapturesThePlacementAndConsumesItsRenderTime(bool replaceStateBeforeReset)
    {
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        CommitCompensatedMove(clock, mesh);

        mesh.Position = new Vector3(3f, 0f, 0f);
        mesh.SetRenderAnimationTime(0.25f);
        if (replaceStateBeforeReset)
        {
            mesh.PlayAnimation(0, false);
            mesh.SeekAnimation(0.25f);
        }
        mesh.ResetInterpolation();

        mesh.Position = Vector3.Zero;
        mesh.SeekAnimation(0.5f);
        AssertDrawnPair(clock, mesh, 3f, 3f);

        clock.Advance(Step);
        clock.Commit();
        AssertDrawnInterval(clock, mesh, 3f, 0f, 3f, 6f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewSynchronousRuntime_StartsFromTheRootOfItsFirstPose(bool replace)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = replace ? CreateCompensatedMesh() : null };
        _ = new Entity { RootComponent = mesh };
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        clock.Commit();
        var oldPose = GetRenderPose(mesh);
        Assert.Equal(replace ? 2 : 1, clock.AttachedCount);

        mesh.Position = new Vector3(2f, 0f, 0f);
        mesh.SkinnedMesh = CreateCompensatedMesh();
        Assert.NotSame(oldPose, GetRenderPose(mesh));
        Assert.Equal(2, clock.AttachedCount);

        mesh.Position = Vector3.Zero;
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(0.5f);
        clock.Advance(Step);
        clock.Commit();
        AssertDrawnInterval(clock, mesh, 2f, 0f, 0f, 6f);

        mesh.DetachRenderInterpolation();
        Assert.Equal(0, clock.AttachedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SynchronousCommitsWithoutDraws_AllocateNothing(bool sample)
    {
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);

        CommitManySteps();
        long before = AllocationWindow.Start();
        CommitManySteps();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void CommitManySteps()
        {
            for (int step = 0; step < 1200; step++)
            {
                if (sample)
                {
                    mesh.SetRenderAnimationTime((step % 5) * 0.25f);
                }

                clock.Advance(step % 3 == 0 ? 0d : step % 3 == 1 ? Step : Step / 2d);
                clock.Commit();
            }
        }
    }

    private static void CommitCompensatedMove(RenderInterpolationClock clock, SkinnedMeshComponent mesh, bool sample = false)
    {
        mesh.Position = Vector3.Zero;
        mesh.SeekAnimation(sample ? 0.75f : 0.5f);
        if (sample)
        {
            mesh.SetRenderAnimationTime(0.5f);
        }
        clock.Commit();
    }

    private static void AssertDrawnInterval(RenderInterpolationClock clock, SkinnedMeshComponent mesh,
        float fromRootX, float toRootX, float fromJointX, float toJointX)
    {
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            Assert.Equal(alpha, clock.Alpha);
            AssertDrawnPair(clock, mesh, MathHelper.Lerp(fromRootX, toRootX, alpha), MathHelper.Lerp(fromJointX, toJointX, alpha));
            if (quarter < 4)
            {
                clock.Advance(clock.IntervalSeconds / 4d);
            }
        }
    }

    private static void AssertDrawnPair(RenderInterpolationClock clock, SkinnedMeshComponent mesh, float rootX, float jointX)
    {
        var pose = GetRenderPose(mesh);
        Assert.NotNull(pose);
        clock.OpenRenderScope();
        try
        {
            var root = mesh.WorldMatrixWithScale;
            var joint = pose.SkinningPalette[0];
            Assert.InRange(MathF.Abs(root.Translation.X - rootX), 0f, 1e-5f);
            Assert.InRange(MathF.Abs((joint * root).Translation.X - (rootX + jointX)), 0f, 1e-5f);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static SkinnedMeshComponent CreateCompensatedActor()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateCompensatedMesh(), Position = new Vector3(-6f, 0f, 0f) };
        _ = new Entity { RootComponent = mesh };
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(1f);
        return mesh;
    }

    private static SkinnedMesh CreateCompensatedMesh()
    {
        var rigged = CreateRiggedModel();
        var skeleton = new SkeletonDefinition([new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0)]);
        rigged.OverrideRuntimeAnimationAssets(skeleton, [CreateClip(skeleton, "Move", 12f), CreateClip(skeleton, "Idle", 0f)]);
        var mesh = new SkinnedMesh();
        mesh.SetRiggedModel(rigged);
        return mesh;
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

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name = "Move", float endX = 4f)
    {
        var events = new AnimationEventTrack(new[] { new AnimationEventKeyframe(0.2f, "Step"), new AnimationEventKeyframe(0.7f, "Step") });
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
                            new AnimationKeyframe<Vector3>(1f, new Vector3(endX, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            1f,
            events);
    }
}
