using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>Anchors placed at a bone while their axes come from the root of the target, or from its heading (ADR-0396).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static readonly Quaternion ThirtyPitch = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.ToRadians(30f));

    private static VisualEffectMeshElement OnHand(Fixture fixture, EffectAnchorAxes axes, bool offsetInAxes = false, Vector3 offset = default)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData
        {
            Target = "Actor", Bone = "Hand", InheritBoneRotation = true, OffsetInBoneSpace = offsetInAxes, Offset = offset, Axes = axes,
        };
        return mesh;
    }

    [Fact]
    public void RootAxes_KeepThePositionOfTheBone_AndTakeTheAxesOfTheRoot()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = QuarterYaw;
        SetHandPose(actor, actor.CurrentModelPose.Skeleton.CreateLocalBindPose(), Vector3.UnitX, Vector3.UnitX);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, OnHand(fixture, EffectAnchorAxes.Bone), OnHand(fixture, EffectAnchorAxes.Root))) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        AssertNear(elements[0].RootComponent!.LocalPosition, elements[1].RootComponent!.LocalPosition);
        AssertSameRotation(QuarterYaw, elements[1].RootComponent!.LocalOrientation);
        Assert.False(QuaternionsMatch(QuarterYaw, elements[0].RootComponent!.LocalOrientation));
    }

    [Fact]
    public void RootAxes_OffsetInTheFrameOfTheRoot_WhileTheBoneTurns()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = QuarterYaw;
        SkeletonPoseLocal pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitZ);
        var back = new Vector3(0f, 0f, 0.5f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, OnHand(fixture, EffectAnchorAxes.Bone), OnHand(fixture, EffectAnchorAxes.Root, true, back))) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        // A quarter turn about +Y takes +Z to +X: half a metre behind the hand in the frame of the root is half a metre along +X.
        AssertNear(elements[0].RootComponent!.LocalPosition + new Vector3(0.5f, 0f, 0f), elements[1].RootComponent!.LocalPosition);

        // The bone turns, the root does not: the element keeps the axes of the root and its offset.
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitY);
        director.Step();
        AssertSameRotation(QuarterYaw, elements[1].RootComponent!.LocalOrientation);
        AssertNear(elements[0].RootComponent!.LocalPosition + new Vector3(0.5f, 0f, 0f), elements[1].RootComponent!.LocalPosition);
    }

    [Fact]
    public void RootAxes_KeepTheTiltOfTheRoot_NotOnlyItsHeading()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        Quaternion tilted = Quaternion.Concatenate(ThirtyPitch, QuarterYaw);
        actor.LocalOrientation = tilted;
        SetHandPose(actor, actor.CurrentModelPose.Skeleton.CreateLocalBindPose(), Vector3.UnitX, Vector3.UnitZ);
        var back = new Vector3(0f, 0f, 0.5f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0,
            OnHand(fixture, EffectAnchorAxes.Bone),
            OnHand(fixture, EffectAnchorAxes.Root, true, back),
            OnHand(fixture, EffectAnchorAxes.RootYaw, true, back))) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();
        Vector3 hand = elements[0].RootComponent!.LocalPosition;

        // The axes of the root keep its pitch: the offset turns with the whole root, not only with its heading.
        AssertSameRotation(tilted, elements[1].RootComponent!.LocalOrientation);
        AssertNear(hand + Vector3.Transform(back, tilted), elements[1].RootComponent!.LocalPosition);

        // The heading alone drops the pitch: the two placements differ.
        AssertSameRotation(QuarterYaw, elements[2].RootComponent!.LocalOrientation);
        AssertNear(hand + Vector3.Transform(back, QuarterYaw), elements[2].RootComponent!.LocalPosition);
        Assert.False(QuaternionsMatch(tilted, elements[2].RootComponent!.LocalOrientation));
    }

    [Fact]
    public void RootYaw_KeepsOnlyTheHeadingOfATiltedRoot()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Hero", new StaticModelComponent { LocalOrientation = Quaternion.Concatenate(ThirtyPitch, QuarterYaw) });
        VisualEffectMeshElement withoutBone = Mesh(fixture, 0.0, null);
        withoutBone.Anchor = new EffectAnchorData
        {
            Target = "Hero", InheritBoneRotation = true, OffsetInBoneSpace = true, Offset = Vector3.UnitZ, Axes = EffectAnchorAxes.RootYaw,
        };
        VisualEffectMeshElement fullRoot = Mesh(fixture, 0.0, null);
        fullRoot.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, withoutBone, fullRoot)) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        AssertSameRotation(QuarterYaw, elements[0].RootComponent!.LocalOrientation);
        AssertNear(Vector3.UnitX, elements[0].RootComponent!.LocalPosition);
        Assert.False(QuaternionsMatch(QuarterYaw, elements[1].RootComponent!.LocalOrientation));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(45f)]
    [InlineData(-120f)]
    [InlineData(179f)]
    public void Heading_IsTheYawAboutUp(float degrees)
    {
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(degrees));
        Quaternion tilted = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(20f)), Quaternion.Concatenate(ThirtyPitch, yaw));
        Assert.True(VisualEffectRuntime.TryReduceToHeading(tilted, Vector3.UnitY, out Quaternion heading));
        AssertSameRotation(yaw, heading);
    }

    [Fact]
    public void RootYaw_OfARootWhoseForwardIsUp_IsUnreadable()
    {
        var fixture = new Fixture();
        var root = new StaticModelComponent { LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2) };
        fixture.EnterRoot("Hero", root);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true, Axes = EffectAnchorAxes.RootYaw };
        CutsceneDirector director = fixture.Director();

        // At the start the element needs a valid placement, as any anchor on rigid axes.
        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh)));
        Assert.Contains("cannot provide a valid rigid pose", director.LastEffectFailure);

        // Later, the element keeps its last placement and warns once.
        root.LocalOrientation = QuarterYaw;
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = fixture.Elements()[^1];
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            root.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);
            director.Step();
            director.Step();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Single(logger.Warnings);
        Assert.Contains("cannot provide a valid rigid pose", logger.Warnings[0]);
        AssertSameRotation(QuarterYaw, element.RootComponent!.LocalOrientation);
    }

    [Fact]
    public void RootAxes_WorkWithABoneWalk()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = QuarterYaw;
        SetHandPose(actor, actor.CurrentModelPose.Skeleton.CreateLocalBindPose(), Vector3.UnitX, Vector3.UnitX);
        VisualEffectMeshElement onBone = OnHand(fixture, EffectAnchorAxes.Bone);
        VisualEffectMeshElement drawn = Mesh(fixture, 0.0, null);
        drawn.Anchor = new EffectAnchorData { Target = "Actor", BoneWalk = "hand", InheritBoneRotation = true, Axes = EffectAnchorAxes.Root };
        VisualEffectAsset effect = Effect(2.0, onBone, drawn);
        effect.BoneWalks.Add(new VisualEffectBoneWalk { Name = "hand", Target = "Actor", Law = VisualEffectBoneWalkLaw.Uniform, Bones = ["Hand"] });
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        AssertNear(elements[0].RootComponent!.LocalPosition, elements[1].RootComponent!.LocalPosition);
        AssertSameRotation(QuarterYaw, elements[1].RootComponent!.LocalOrientation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RootAxes_FollowTheRoot_OrKeepWhatTheyReadAtTheStart(bool follow)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        VisualEffectMeshElement mesh = OnHand(fixture, EffectAnchorAxes.Root);
        mesh.Anchor!.Follow = follow;
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        AssertSameRotation(Quaternion.Identity, element.RootComponent!.LocalOrientation);

        actor.LocalOrientation = QuarterYaw;
        director.Step();
        AssertSameRotation(follow ? QuarterYaw : Quaternion.Identity, element.RootComponent.LocalOrientation);
    }

    [Fact]
    public void RootAxes_WithAStepStartPose_TakeTheBoneAtTheStartOfTheStep_AndTheRootAtItsLogicMatrix()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = AddStepPoseActor(fixture, rotateHand: true);
        actor.LocalOrientation = QuarterYaw;
        CutsceneDirector producer = StartStepPoseClip(fixture);
        CutsceneDirector effects = fixture.World.RuntimeSystems.CreateCutsceneDirector(15);
        VisualEffectMeshElement onBone = OnHand(fixture, EffectAnchorAxes.Bone);
        onBone.Anchor!.BonePoseSample = EffectBonePoseSample.StepStart;
        VisualEffectMeshElement onRoot = OnHand(fixture, EffectAnchorAxes.Root);
        onRoot.Anchor!.BonePoseSample = EffectBonePoseSample.StepStart;
        Assert.True(effects.PlayEffect(Effect(1.0, onBone, onRoot)) > 0, effects.LastEffectFailure);
        SceneComponent[] roots = fixture.Elements().Select(element => element.RootComponent!).ToArray();
        AssertNear(roots[0].LocalPosition, roots[1].LocalPosition);
        AssertSameRotation(QuarterYaw, roots[1].LocalOrientation);

        producer.Step();
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(30f));
        actor.LocalOrientation = turned;
        effects.Step();
        AssertNear(roots[0].LocalPosition, roots[1].LocalPosition);
        AssertSameRotation(turned, roots[1].LocalOrientation);
    }

    [Fact]
    public void RootAxes_AllocateNothingByStep()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        VisualEffectMeshElement root = OnHand(fixture, EffectAnchorAxes.Root, true, Vector3.UnitZ);
        VisualEffectMeshElement yaw = OnHand(fixture, EffectAnchorAxes.RootYaw, true, Vector3.UnitZ);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, root, yaw)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            actor.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, step * 0.01f);
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>An anchor on the heading of the root drawn at the render time of a clock (ADR-0378, ADR-0396).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectAnchorAxesRenderClockTests
{
    [Fact]
    public void RootYaw_IsDrawnBySlerpBetweenTwoSteps()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body", InheritBoneRotation = true, Axes = EffectAnchorAxes.RootYaw });
        Entity element = scene.PlayOne(mesh);
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.ToRadians(20f));
        Quaternion stepOne = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(10f));
        Quaternion stepTwo = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(30f));

        scene.Body.LocalOrientation = Quaternion.Concatenate(tilt, stepOne);
        scene.Frame();
        scene.Body.LocalOrientation = Quaternion.Concatenate(tilt, stepTwo);
        scene.Frame();
        Assert.True(Math.Abs(Quaternion.Dot(stepTwo, element.RootComponent!.LocalOrientation)) >= 1f - 1e-5f);

        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        scene.Drawn(() =>
        {
            Quaternion drawn = Quaternion.CreateFromRotationMatrix(element.RootComponent.WorldMatrixWithScale);
            Quaternion expected = Quaternion.Slerp(stepOne, stepTwo, (float)scene.Clock.Alpha);
            Assert.True(Math.Abs(Quaternion.Dot(expected, drawn)) >= 1f - 1e-5f, $"Expected {expected}, got {drawn}.");
        });
    }
}
