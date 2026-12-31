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
