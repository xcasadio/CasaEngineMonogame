using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The root motion when the playback changes: a fade to a clip whose root starts turned otherwise, and a handler that changes the
/// playback on the update that wraps the loop (ADR-0579).
/// </summary>
public class AnimationRootMotionChangeTests
{
    private const float Step = 1f / 60f;

    [Theory]
    [InlineData(AnimationTransitionMode.CrossFade)]
    [InlineData(AnimationTransitionMode.Inertialize)]
    public void AfterAFade_TheClipMovesTheCharacterAsWhenItIsPlayed(AnimationTransitionMode mode)
    {
        var skeleton = CreateSkeleton();
        var idle = CreateClip(skeleton, "Idle", 0f, Vector3.Zero, Vector3.Zero);
        var walk = CreateClip(skeleton, "Walk", MathHelper.PiOver2, Vector3.Zero, new Vector3(0f, 0f, 2f));
        var played = CreateApplyingController(skeleton);
        var faded = CreateApplyingController(skeleton);
        played.Play(walk);
        faded.Play(idle);
        faded.CrossFade(walk, 0.2f, new AnimationCrossFadeSettings { TransitionMode = mode });
        Advance(faded, 30);
        Advance(played, 30);

        AssertSameMoves(played, faded, 120);
    }

    [Fact]
    public void AGraphBlendedToAClip_MovesTheCharacterAsThatClipPlayed()
    {
        var skeleton = CreateSkeleton();
        var idle = CreateClip(skeleton, "Idle", 0f, Vector3.Zero, Vector3.Zero);
        var walk = CreateClip(skeleton, "Walk", MathHelper.PiOver2, Vector3.Zero, new Vector3(0f, 0f, 2f));
        var played = CreateApplyingController(skeleton);
        var blended = CreateApplyingController(skeleton);
        var blend = new LinearBlendAnimationNode(new AnimationClipNode(idle), new AnimationClipNode(walk), 0f);
        played.Play(walk);
        blended.PlayGraph(blend);
        Advance(blended, 30);
        Advance(played, 30);
        blend.Weight = 1f;

        AssertSameMoves(played, blended, 120);
    }

    [Fact]
    public void AfterAFade_AMoveReadFromThePoseFacesAsTheClipFadedIn()
    {
        var skeleton = CreateSkeleton();
        var idle = CreateClip(skeleton, "Idle", 0f, Vector3.Zero, Vector3.Zero);
        var walk = CreateClip(skeleton, "Walk", MathHelper.PiOver2, Vector3.Zero, new Vector3(0f, 0f, 2f));
        var played = CreateApplyingController(skeleton);
        var faded = CreateApplyingController(skeleton);
        played.Play(walk);
        faded.Play(idle);
        faded.CrossFade(walk, 0.2f);
        Advance(faded, 30);
        Advance(played, 30);

        // A layer that writes the root: from here the move is measured on the output pose.
        played.SetLayerAnimation(0, walk);
        faded.SetLayerAnimation(0, walk);

        AssertSameMoves(played, faded, 30);
    }

    [Fact]
    public void ACrossFadeStartedByAnEventOfTheLoop_DoesNotStepBack()
    {
        var skeleton = CreateSkeleton();
        var walk = CreateWalkWithEvent(skeleton);
        var other = CreateClip(skeleton, "Other", 0f, Vector3.Zero, new Vector3(2f, 0f, 0f));
        var controller = CreateApplyingController(skeleton);
        controller.Play(walk);
        OnFirstEvent(controller, () => controller.CrossFade(other, 0.2f));

        var total = 0f;
        for (var index = 0; index < 120; index++)
        {
            controller.Update(Step);
            var move = controller.ConsumeRootMotionDelta().Translation.X;
            Assert.InRange(move, 2f * Step - 0.0001f, 2f * Step + 0.0001f);
            total += move;
        }

        Assert.Equal(4f, total, 3);
    }

    [Theory]
    [InlineData("Play")]
    [InlineData("Stop")]
    [InlineData("Seek")]
    [InlineData("PlayGraph")]
    public void APlaybackRestartedByAnEventOfTheLoop_DoesNotStepBack(string change)
    {
        var skeleton = CreateSkeleton();
        var walk = CreateWalkWithEvent(skeleton);
        var away = CreateClip(skeleton, "Away", 0f, new Vector3(1f, 0f, 0f), new Vector3(3f, 0f, 0f));
        var controller = CreateApplyingController(skeleton);
        controller.Play(walk);
        OnFirstEvent(controller, () => Change(controller, change, away));

        for (var index = 0; index < 90; index++)
        {
            controller.Update(Step);
            Assert.InRange(controller.ConsumeRootMotionDelta().Translation.X, -0.0001f, 2f * Step + 0.0001f);
        }
    }

    [Theory]
    [InlineData("CrossFade")]
    [InlineData("Play")]
    [InlineData("Stop")]
    [InlineData("Seek")]
    [InlineData("PlayGraph")]
    public void APlaybackChangedByAnEventOfALayer_DoesNotStepBack(string change)
    {
        var skeleton = CreateArmSkeleton();
        var walk = CreateClip(skeleton, "Walk", 0f, Vector3.Zero, new Vector3(2f, 0f, 0f));
        var wave = CreateWalkWithEvent(skeleton);
        var away = CreateClip(skeleton, "Away", 0f, new Vector3(1f, 0f, 0f), new Vector3(3f, 0f, 0f));
        var mask = new BoneMask(skeleton);
        mask.SetWeight(1, 1f);
        var controller = CreateApplyingController(skeleton);
        controller.Play(walk);
        controller.SetLayerAnimation(0, wave, mask);
        OnFirstEvent(controller, () => Change(controller, change, away));

        for (var index = 0; index < 90; index++)
        {
            controller.Update(Step);
            Assert.InRange(controller.ConsumeRootMotionDelta().Translation.X, -0.0001f, 2f * Step + 0.0001f);
        }
    }

    [Fact]
    public void AnAdditiveLayerWithoutATrackForTheRoot_KeepsTheStrideOfEveryTurn()
    {
        var skeleton = CreateArmSkeleton();
        var walk = CreateClip(skeleton, "Walk", 0f, Vector3.Zero, new Vector3(2f, 0f, 0f));
        var breathe = new AnimationClip(
            "Breathe",
            skeleton,
            new[] { new JointAnimationTrack(1, CreateTranslation(Vector3.Zero, Vector3.Up), null, null) },
            1f);
        var controller = CreateApplyingController(skeleton);
        controller.Play(walk);
        controller.SetLayerAnimation(0, breathe, blendMode: AnimationLayerBlendMode.Additive);

        var total = 0f;
        for (var index = 0; index < 180; index++)
        {
            controller.Update(Step);
            total += controller.ConsumeRootMotionDelta().Translation.X;
        }

        Assert.Equal(6f, total, 3);
    }

    [Fact]
    public void ALayerPlayingBackward_RaisesEachEventOncePerTurn()
    {
        var skeleton = CreateSkeleton();
        var controller = new AnimationController(skeleton);
        controller.Play(CreateClip(skeleton, "Walk", 0f, Vector3.Zero, Vector3.Zero));
        var step = new AnimationEventTrack(new[] { new AnimationEventKeyframe(0.5f, "Step") });
        controller.SetLayerAnimation(0, CreateClip(skeleton, "Wave", 0f, Vector3.Zero, Vector3.Zero, step), speed: -1f);
        var raised = 0;
        controller.AnimationEventTriggered += _ => raised++;

        Advance(controller, 180);

        Assert.Equal(3, raised);
    }

    [Fact]
    public void AClipPlayingBackward_RaisesEachEventWhenItIsCrossed_InReverseOrder()
    {
        var (controller, raised) = PlayBackward(loop: true);

        controller.Update(0.5f);
        Assert.Equal(new[] { "B" }, raised);
        controller.Update(0.5f);

        Assert.Equal(new[] { "B", "A" }, raised);
    }

    [Fact]
    public void AStepOfSeveralTurnsBackward_RaisesEveryTurn()
    {
        var (controller, raised) = PlayBackward(loop: true);

        controller.Update(3f);

        Assert.Equal(new[] { "B", "A", "B", "A", "B", "A" }, raised);
    }

    [Fact]
    public void AClipWithoutLoop_PlayedBackwardFromItsEnd_RaisesTheCrossedEventsInReverseOrder()
    {
        var (controller, raised) = PlayBackward(loop: false);
        controller.Seek(1f);

        controller.Update(0.6f);
        controller.Update(2f);

        Assert.Equal(new[] { "B", "A" }, raised);
    }

    [Fact]
    public void TurningBackOnAnEvent_DoesNotRaiseItASecondTime()
    {
        var (controller, raised) = PlayBackward(loop: true);
        controller.PlaybackSpeed = 1f;
        controller.Update(0.25f);

        controller.PlaybackSpeed = -1f;
        controller.Update(0.1f);

        Assert.Equal(new[] { "A" }, raised);
    }

    private static (AnimationController Controller, List<string> Raised) PlayBackward(bool loop)
    {
        var skeleton = CreateSkeleton();
        var events = new AnimationEventTrack(new[] { new AnimationEventKeyframe(0.25f, "A"), new AnimationEventKeyframe(0.75f, "B") });
        var controller = new AnimationController(skeleton);
        controller.Play(CreateClip(skeleton, "Walk", 0f, Vector3.Zero, Vector3.Zero, events), loop, speed: -1f);
        var raised = new List<string>();
        controller.AnimationEventTriggered += keyframe => raised.Add(keyframe.EventName);
        return (controller, raised);
    }

    private static void Change(AnimationController controller, string change, AnimationClip clip)
    {
        switch (change)
        {
            case "CrossFade":
                controller.CrossFade(clip, 0.2f);
                break;
            case "Play":
                controller.Play(clip);
                break;
            case "Stop":
                controller.Stop();
                break;
            case "Seek":
                controller.Seek(0.5f);
                break;
            default:
                controller.PlayGraph(new AnimationClipNode(clip));
                break;
        }
    }

    private static void OnFirstEvent(AnimationController controller, Action action)
    {
        var done = false;
        controller.AnimationEventTriggered += _ =>
        {
            if (!done)
            {
                done = true;
                action();
            }
        };
    }

    private static void Advance(AnimationController controller, int updates)
    {
        for (var index = 0; index < updates; index++)
        {
            controller.Update(Step);
            controller.ConsumeRootMotionDelta();
        }
    }

    private static void AssertSameMoves(AnimationController expected, AnimationController actual, int updates)
    {
        for (var index = 0; index < updates; index++)
        {
            expected.Update(Step);
            actual.Update(Step);
            var expectedDelta = expected.ConsumeRootMotionDelta();
            var actualDelta = actual.ConsumeRootMotionDelta();
            Assert.True(
                Vector3.Distance(expectedDelta.Translation, actualDelta.Translation) <= 0.0001f,
                $"Update {index}: expected {expectedDelta.Translation}, got {actualDelta.Translation}");
        }
    }

    private static AnimationController CreateApplyingController(SkeletonDefinition skeleton)
    {
        return new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity) });
    }

    private static SkeletonDefinition CreateArmSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition("Arm", 0, BoneTransform.Identity, Matrix.Identity),
            });
    }

    private static Vector3AnimationTrack CreateTranslation(Vector3 start, Vector3 end)
    {
        return new Vector3AnimationTrack(
            new[] { new AnimationKeyframe<Vector3>(0f, start), new AnimationKeyframe<Vector3>(1f, end) });
    }

    private static AnimationClip CreateClip(
        SkeletonDefinition skeleton,
        string name,
        float yaw,
        Vector3 start,
        Vector3 end,
        AnimationEventTrack events = null)
    {
        var facing = Quaternion.CreateFromAxisAngle(Vector3.Up, yaw);
        var rotation = new QuaternionAnimationTrack(
            new[] { new AnimationKeyframe<Quaternion>(0f, facing), new AnimationKeyframe<Quaternion>(1f, facing) });
        return new AnimationClip(
            name,
            skeleton,
            new[] { new JointAnimationTrack(0, CreateTranslation(start, end), rotation, null) },
            1f,
            events);
    }

    // The event sits at the end of the clip: it is raised on the update that wraps the loop.
    private static AnimationClip CreateWalkWithEvent(SkeletonDefinition skeleton)
    {
        var events = new AnimationEventTrack(new[] { new AnimationEventKeyframe(1f, "Step") });
        return CreateClip(skeleton, "WalkWithEvent", 0f, Vector3.Zero, new Vector3(2f, 0f, 0f), events);
    }
}
