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
/// ADR-0349: a skinned mesh whose entity is drawn interpolated keeps a render pose per committed step and draws a palette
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
    public void DrawnJoint_ComposesTheInterpolatedHierarchyAndMatchesThePalette()
    {
        var mesh = CreateRotatingJointActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.PlayAnimation(0, false);
        mesh.AttachRenderInterpolation(clock);
        clock.Commit();
        clock.Advance(Step);
        mesh.SeekAnimation(1f);
        clock.Commit();
        var renderPose = GetRenderPose(mesh);
        var logicJoint = mesh.CurrentModelPose.GetTransform(1);
        var inverseBind = mesh.SkeletonDefinition.GetInverseBindMatrix(1);

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter / 4f;
            Assert.Equal(alpha, clock.Alpha);
            var expected = Matrix.CreateTranslation(2f, 0f, 0f) * Matrix.CreateRotationZ(alpha * MathHelper.PiOver2);
            clock.OpenRenderScope();
            try
            {
                Assert.True(mesh.TryGetDrawnJoint(1, out var beforePalette));
                AssertMatrixNear(expected, beforePalette);
                AssertMatrixNear(inverseBind * beforePalette, renderPose.SkinningPalette[1]);
                beforePalette.Translation = Vector3.Zero;
                Assert.True(mesh.TryGetDrawnJoint(1, out var afterPalette));
                AssertMatrixNear(expected, afterPalette);
                Assert.Equal(logicJoint, mesh.CurrentModelPose.GetTransform(1));
            }
            finally
            {
                clock.CloseRenderScope();
            }

            clock.Advance(Step / 4d);
        }
    }

    [Fact]
    public void DrawnJoint_UsesExplicitRenderTimeAndResetWithoutChangingLogic()
    {
        var mesh = CreateCompensatedActor();
        mesh.PlayAnimation(0, false);
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        int events = 0;
        mesh.AnimationEventTriggered += _ => events++;
        mesh.DriveAnimation(0.25f, 0.25f);
        Assert.Equal(1, events);
        var logicPose = mesh.CurrentModelPose;
        var logicJoint = logicPose.GetTransform(0);
        Assert.Equal(3f, logicJoint.Translation.X);

        mesh.SetRenderAnimationTime(0.75f);
        clock.Commit();
        clock.Advance(Step);
        AssertDrawnPair(clock, mesh, -6f, 9f);

        mesh.SetRenderAnimationTime(0.5f);
        mesh.ResetInterpolation();
        AssertDrawnPair(clock, mesh, -6f, 6f);

        Assert.True(mesh.TryGetDrawnJoint(0, out var outsideScope));
        Assert.Equal(logicJoint, outsideScope);
        Assert.Same(logicPose, mesh.CurrentModelPose);
        Assert.Equal(logicJoint, mesh.CurrentModelPose.GetTransform(0));
        Assert.Equal(0.25f, mesh.AnimationTimeSeconds);
        Assert.Equal(1, events);
    }

    [Fact]
    public void DrawnJoint_HandlesInvalidIndicesMissingPoseAndDeferredAttachment()
    {
        var mesh = new SkinnedMeshComponent();
        _ = new Entity { RootComponent = mesh };
        var clock = new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(clock);
        clock.OpenRenderScope();
        try
        {
            Assert.False(mesh.TryGetDrawnJoint(0, out _));
        }
        finally
        {
            clock.CloseRenderScope();
        }

        mesh.SkinnedMesh = CreateCompensatedMesh();
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(0.5f);
        var logicJoint = mesh.CurrentModelPose.GetTransform(0);
        Assert.True(mesh.TryGetDrawnJoint(0, out var outsideScope));
        Assert.Equal(logicJoint, outsideScope);
        Assert.Null(GetRenderPose(mesh));

        clock.OpenRenderScope();
        try
        {
            Assert.False(mesh.TryGetDrawnJoint(-1, out _));
            Assert.False(mesh.TryGetDrawnJoint(1, out _));
            Assert.True(mesh.TryGetDrawnJoint(0, out var drawn));
            Assert.Equal(logicJoint, drawn);
            Assert.Equal(drawn, GetRenderPose(mesh).SkinningPalette[0]);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        mesh.DetachRenderInterpolation();
        mesh.SeekAnimation(0.25f);
        clock.OpenRenderScope();
        try
        {
            Assert.True(mesh.TryGetDrawnJoint(0, out var detached));
            Assert.Equal(mesh.CurrentModelPose.GetTransform(0), detached);
            Assert.NotEqual(logicJoint, detached);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void FirstAndRepeatedDrawnJointReads_AllocateNothingAcrossScopesAndResets()
    {
        var mesh = CreateRotatingJointActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.PlayAnimation(0, false);
        mesh.AttachRenderInterpolation(clock);
        clock.Commit();

        Assert.Equal(2400, ReadManyScopes());
        long before = AllocationWindow.Start();
        int reads = ReadManyScopes();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(2400, reads);
        Assert.Equal(0, allocated);

        int ReadManyScopes()
        {
            int successfulReads = 0;
            for (int frame = 0; frame < 1200; frame++)
            {
                int quarter = frame % 5;
                if (quarter == 0)
                {
                    mesh.SetRenderAnimationTime(frame % 10 == 0 ? 0f : 1f);
                    clock.Commit();
                }

                if (frame % 50 == 25)
                {
                    mesh.SetRenderAnimationTime(0.5f);
                    mesh.ResetInterpolation();
                }

                clock.OpenRenderScope();
                if (mesh.TryGetDrawnJoint(1, out _))
                {
                    successfulReads++;
                }
                if (mesh.TryGetDrawnJoint(1, out _))
                {
                    successfulReads++;
                }
                clock.CloseRenderScope();
                if (quarter < 4)
                {
                    clock.Advance(Step / 4d);
                }
            }

            return successfulReads;
        }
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

        long before = AllocationWindow.Start();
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

    // ADR-0378: a placement of the root compensated by the new pose cuts the skeleton with it. The compensated actor's root
    // is at 0 with its joint at 6 (body at 6) when the placement moves the root to 6.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACompensatedPlacement_IsDrawnAtThePoseOfItsStepOverTheWholeInterval(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        Place(mesh, clock, rootX: 6f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 0f);

        // The step after goes from that pose to its own, as any step.
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(0.25f);
        clock.Commit();
        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 3f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACompensatedPlacement_IsDrawnAtTheKeyOfItsRenderTime(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        // The logic is at 9, the key of the step at 1.2: the key is captured, and judged compensated (1.2 against 6).
        Place(mesh, clock, rootX: 6f);
        mesh.SeekAnimation(0.75f);
        mesh.SetRenderAnimationTime(0.1f);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 1.2f, 1.2f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACompensatedPlacement_WhoseStateIsReplacedBeforeTheCapture_FreezesTheLogicPose(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        Place(mesh, clock, rootX: 6f);
        mesh.SetRenderAnimationTime(0.1f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnUncompensatedPlacement_CutsTheRootAlone(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        // The clip goes on (joint 6 to 9): the body would jump by 9 when cut, by 6 when not.
        Place(mesh, clock, rootX: 6f);
        mesh.SeekAnimation(0.75f);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 6f, 9f);
    }

    [Theory]
    [InlineData(true, 2.94f, true)]
    [InlineData(true, 3.06f, false)]
    [InlineData(false, 2.94f, true)]
    [InlineData(false, 3.06f, false)]
    public void ThePlacementIsCompensated_WhenTheCutLeavesAtMostHalfTheJumpOfTheRoot(bool synchronous, float jointX, bool compensated)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        // The root alone jumps by 6; cut, the body jumps by the new joint.
        Place(mesh, clock, rootX: 6f);
        mesh.SeekAnimation(jointX / 12f);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, compensated ? jointX : 6f, jointX);
    }

    [Theory]
    [InlineData(true, 1.2e-4f, true)]
    [InlineData(true, 0.8e-4f, false)]
    [InlineData(false, 1.2e-4f, true)]
    [InlineData(false, 0.8e-4f, false)]
    public void APlacementUnderTheMinimumJump_IsNotJudged(bool synchronous, float jump, bool compensated)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        // A pose that compensates the jump exactly: cut only when the root jumps by more than the minimum.
        Place(mesh, clock, rootX: jump);
        mesh.SeekAnimation((6f - jump) / 12f);
        clock.Commit();

        float jointX = mesh.CurrentModelPose.GetTransform(0).Translation.X;
        AssertDrawnInterval(clock, mesh, jump, jump, compensated ? jointX : 6f, jointX);
    }

    [Fact]
    public void TheRule_ComparesTheMeanJumpsAtTheirBounds()
    {
        float minimum = SkinnedMeshRenderPose.PlacementMinimumJump;
        Assert.False(SkinnedMeshRenderPose.IsCompensated(minimum, 0f));
        Assert.False(SkinnedMeshRenderPose.IsCompensated(MathF.BitDecrement(minimum), 0f));
        Assert.True(SkinnedMeshRenderPose.IsCompensated(MathF.BitIncrement(minimum), 0f));
        Assert.True(SkinnedMeshRenderPose.IsCompensated(1f, 0.5f));
        Assert.True(SkinnedMeshRenderPose.IsCompensated(1f, 0.49f));
        Assert.False(SkinnedMeshRenderPose.IsCompensated(1f, MathF.BitIncrement(0.5f)));
        Assert.False(SkinnedMeshRenderPose.IsCompensated(0f, 0f));
    }

    [Fact]
    public void TheRuleWithAChangeOfAnimation_CutsAsSoonAsTheRootAloneMovesTheBody()
    {
        // ADR-0381: the jump with the cut is not read when the animation changed; the minimum jump still holds.
        float minimum = SkinnedMeshRenderPose.PlacementMinimumJump;
        Assert.True(SkinnedMeshRenderPose.ShouldCut(1f, 0.55f, animationChanged: true));
        Assert.True(SkinnedMeshRenderPose.ShouldCut(1f, float.MaxValue, animationChanged: true));
        Assert.True(SkinnedMeshRenderPose.ShouldCut(MathF.BitIncrement(minimum), 0f, animationChanged: true));
        Assert.False(SkinnedMeshRenderPose.ShouldCut(minimum, 0f, animationChanged: true));
        Assert.False(SkinnedMeshRenderPose.ShouldCut(0f, 0f, animationChanged: true));

        // Without a change, the rule of ADR-0378.
        Assert.False(SkinnedMeshRenderPose.ShouldCut(1f, 0.55f, animationChanged: false));
        Assert.True(SkinnedMeshRenderPose.ShouldCut(1f, 0.5f, animationChanged: false));
        Assert.False(SkinnedMeshRenderPose.ShouldCut(minimum, 0f, animationChanged: false));
    }

    [Theory]
    [InlineData(4f, true)]
    [InlineData(5.4f, false)]
    public void APlacementAfterAShortInterval_JudgesFromTheRootDrawnAtTheInstantOfTheCommit(float jointX, bool compensated)
    {
        // Committed half a step after the last one: the root is drawn from -3 and the joint from 9 (body at 6). Judged from
        // the root at 0 instead, the joint at 5.4 would pass as compensated.
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        CommitCompensatedMove(clock, mesh);
        clock.Advance(Step / 2d);

        Place(mesh, clock, rootX: 6f);
        mesh.SeekAnimation(jointX / 12f);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, compensated ? jointX : 9f, jointX);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoPlacementsInAStep_AreJudgedFromTheRootBeforeTheFirstToTheLast(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        Place(mesh, clock, rootX: 3f);
        Place(mesh, clock, rootX: 6f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APlacementThatDoesNotMoveTheRoot_IsNotCompensated(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        Place(mesh, clock, rootX: 0f);
        mesh.PlayAnimation(1, false);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 0f, 0f, 6f, 0f);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ATurn_IsCutWithTheSkeletonOnlyWhenAJointTurnsBack(bool synchronous, bool turnsBack)
    {
        var mesh = CreateRotatingJointActor(new Vector3(2f, 0f, 0f), Vector3.UnitY, -MathHelper.PiOver2);
        var clock = synchronous ? new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true) : new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(clock);
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(0f);
        if (!synchronous)
        {
            mesh.Update(0f);
        }

        clock.Commit();
        DrawJoint(clock, mesh, 1);
        clock.Advance(Step);

        // The root turns by a quarter; the joint turns back by a quarter, or stays.
        mesh.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
        NotePlacement(mesh, clock);
        mesh.ResetTransformInterpolation();
        mesh.SeekAnimation(turnsBack ? 1f : 0f);
        clock.Commit();

        Vector3 expectedTip = turnsBack ? new Vector3(2f, 0f, 0f) : Vector3.Transform(new Vector3(2f, 0f, 0f), mesh.Orientation);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Vector3 tip = DrawJoint(clock, mesh, 1);
            Assert.True(Vector3.Distance(expectedTip, tip) < 1e-4f, $"{tip} drawn at alpha {clock.Alpha}, {expectedTip} expected.");
            clock.Advance(Step / 4d);
        }
    }

    [Fact]
    public void DeferredCatchUp_JudgesThePlacementWithTheStepItWasNotedIn()
    {
        // Two commits without a drawing between them, the placement in the second: the first is flushed by the second commit
        // at its key (4.8) without the note, and the second is judged from there: the key 0 under the root at 6 leaves the
        // body where it was drawn (4.8 + 0 against 0 + 6, within half the jump of 6), so it is cut.
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous: false);
        mesh.SetRenderAnimationTime(0.4f);
        clock.Commit();
        clock.Advance(Step);

        Place(mesh, clock, rootX: 6f);
        mesh.SetRenderAnimationTime(0f);
        clock.Commit();

        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 0f);
    }

    [Fact]
    public void APlacementOnAMeshWithoutARenderPose_IsNotNoted()
    {
        // Deferred: the pose is built at the first update, from a reset.
        var mesh = CreateCompensatedActor();
        var clock = new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(clock);
        Assert.Null(GetRenderPose(mesh));
        mesh.Position = new Vector3(6f, 0f, 0f);
        NotePlacement(mesh, clock);
        mesh.ResetTransformInterpolation();
        mesh.PlayAnimation(1, false);
        mesh.Update(0f);
        clock.Commit();
        AssertDrawnInterval(clock, mesh, 6f, 6f, 0f, 0f);

        // A pose on another clock is not noted either.
        (SkinnedMeshComponent other, RenderInterpolationClock otherClock) = CreatePlacedActor(synchronous: true);
        other.Position = new Vector3(6f, 0f, 0f);
        NotePlacement(other, new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true));
        other.ResetTransformInterpolation();
        other.PlayAnimation(1, false);
        otherClock.Commit();
        AssertDrawnInterval(otherClock, other, 6f, 6f, 6f, 0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NotedPlacements_AllocateNothing(bool synchronous)
    {
        (SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreatePlacedActor(synchronous);

        PlaceManySteps();
        long before = AllocationWindow.Start();
        PlaceManySteps();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void PlaceManySteps()
        {
            for (int step = 0; step < 100; step++)
            {
                mesh.Position = new Vector3((step % 2) * 6f, 0f, 0f);
                NotePlacement(mesh, clock);
                mesh.ResetTransformInterpolation();
                mesh.SeekAnimation(step % 2 == 0 ? 0.5f : 0f);
                clock.Advance(Step);
                clock.Commit();
                clock.OpenRenderScope();
                mesh.TryGetDrawnJoint(0, out _);
                clock.CloseRenderScope();
            }
        }
    }

    // The compensated actor with its root at 0 and its joint at 6, committed and drawn at the end of its interval.
    private static (SkinnedMeshComponent Mesh, RenderInterpolationClock Clock) CreatePlacedActor(bool synchronous)
    {
        var mesh = CreateCompensatedActor();
        var clock = synchronous ? new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true) : new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(clock);
        if (!synchronous)
        {
            mesh.Update(0f);
        }

        CommitCompensatedMove(clock, mesh);
        if (!synchronous)
        {
            DrawJoint(clock, mesh, 0);
        }

        clock.Advance(Step);
        DrawJoint(clock, mesh, 0);
        return (mesh, clock);
    }

    // A gesture of no duration: the exact value is written, the placement noted, then the root reset (ADR-0378).
    private static void Place(SkinnedMeshComponent mesh, RenderInterpolationClock clock, float rootX)
    {
        mesh.Position = new Vector3(rootX, 0f, 0f);
        NotePlacement(mesh, clock);
        mesh.ResetTransformInterpolation();
    }

    private static void NotePlacement(SkinnedMeshComponent mesh, RenderInterpolationClock clock)
    {
        Assert.True(mesh.LocalTransform.TryGetRenderStates(out var previous, out var current));
        mesh.NotePlacement(clock, previous, current, mesh.LocalTransform.LogicSample, Matrix.Identity);
    }

    private static Vector3 DrawJoint(RenderInterpolationClock clock, SkinnedMeshComponent mesh, int joint)
    {
        clock.OpenRenderScope();
        try
        {
            Assert.True(mesh.TryGetDrawnJoint(joint, out var model));
            return Vector3.Transform(model.Translation, mesh.WorldMatrixWithScale);
        }
        finally
        {
            clock.CloseRenderScope();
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
            Assert.True(mesh.TryGetDrawnJoint(0, out var modelJoint));
            var joint = pose.SkinningPalette[0];
            Assert.Equal(joint, modelJoint);
            Assert.InRange(MathF.Abs(root.Translation.X - rootX), 0f, 1e-5f);
            Assert.InRange(MathF.Abs((modelJoint * root).Translation.X - (rootX + jointX)), 0f, 1e-5f);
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

    internal static SkinnedMeshComponent CreateRotatingJointActor() =>
        CreateRotatingJointActor(new Vector3(2f, 0f, 0f), Vector3.UnitZ, MathHelper.PiOver2);

    internal static SkinnedMeshComponent CreateRotatingJointActor(Vector3 bindTranslation, Vector3 axis, float angle)
    {
        var rigged = CreateRiggedModel();
        var child = new RiggedModel.RiggedModelNode
        {
            Name = "Child",
            Parent = rigged.RootNodeOfTree,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 1,
            BindLocalTransformMg = Matrix.CreateTranslation(bindTranslation),
            OffsetMatrixMg = Matrix.CreateTranslation(-bindTranslation),
        };
        rigged.RootNodeOfTree.Children.Add(child);
        rigged.FlatListToAllNodes.Add(child);
        rigged.FlatListToBoneNodes.Add(child);
        rigged.NumberOfNodesInUse = rigged.NumberOfBonesInUse = 2;
        var skeleton = new SkeletonDefinition([
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Child", 0, new BoneTransform(bindTranslation, Quaternion.Identity, Vector3.One), child.OffsetMatrixMg, 1),
        ]);
        var rotation = new QuaternionAnimationTrack([
            new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
            new AnimationKeyframe<Quaternion>(1f, Quaternion.CreateFromAxisAngle(axis, angle)),
        ]);
        var events = new AnimationEventTrack([new AnimationEventKeyframe(0.25f, "Turn")]);
        rigged.OverrideRuntimeAnimationAssets(skeleton,
            [new AnimationClip("Turn", skeleton, [new JointAnimationTrack(0, null, rotation, null)], 1f, events)]);
        var asset = new SkinnedMesh();
        asset.SetRiggedModel(rigged);
        var mesh = new SkinnedMeshComponent { SkinnedMesh = asset };
        _ = new Entity { RootComponent = mesh };
        return mesh;
    }

    private static void AssertMatrixNear(Matrix expected, Matrix actual)
    {
        for (int index = 0; index < 16; index++)
        {
            Assert.Equal(expected[index], actual[index], 1e-5f);
        }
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

    internal static SkinnedMeshRenderPose GetRenderPose(SkinnedMeshComponent component)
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
