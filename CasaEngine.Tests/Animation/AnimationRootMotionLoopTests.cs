using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>The root motion of a looping clip is the same at every turn, whatever the update rate (ADR-0579).</summary>
public class AnimationRootMotionLoopTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(120)]
    public void Update_OverThreeTurns_SumsTheStrideOfEveryTurn(int updatesPerSecond)
    {
        var controller = CreateWalkingController(out _);

        var (position, _) = Integrate(controller, 3 * updatesPerSecond, 1f / updatesPerSecond);

        AssertClose(new Vector3(6f, 0f, 0f), position);
    }

    [Fact]
    public void Update_CoveringTwoTurnsAndAHalf_CountsTheWholeTurnsAndTheHalf()
    {
        var controller = CreateWalkingController(out _);

        controller.Update(2.5f);

        AssertClose(new Vector3(5f, 0f, 0f), controller.ConsumeRootMotionDelta().Translation);
    }

    [Fact]
    public void Update_PlayingBackward_WalksBackAtEveryTurn()
    {
        var controller = CreateWalkingController(out var clip);
        controller.Play(clip, speed: -1f);

        var (position, _) = Integrate(controller, 90, 1f / 30f);

        AssertClose(new Vector3(-6f, 0f, 0f), position);
    }

    [Fact]
    public void Update_WithALoopPeriodLongerThanTheClip_NeverStepsBack()
    {
        var controller = CreateWalkingController(out var clip);
        controller.Play(clip.WithLoopPeriod(1.25f));
        var total = 0f;

        for (var index = 0; index < 150; index++)
        {
            controller.Update(0.025f);
            var step = controller.ConsumeRootMotionDelta().Translation.X;
            Assert.True(step >= -0.0001f, $"Step {index} goes back: {step}");
            total += step;
        }

        Assert.Equal(6f, total, 3);
    }

    [Fact]
    public void Update_OfATurningClip_GivesTheSamePathInOneUpdateOrInMany()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateTurningClip(skeleton);
        var once = new AnimationController(skeleton);
        var often = new AnimationController(skeleton);
        once.Play(clip);
        often.Play(clip);

        var expected = Integrate(once, 1, 3f);
        var actual = Integrate(often, 360, 3f / 360f);

        // One step is a chord of the whole path: compose the deltas, then compare the end of both walks.
        AssertClose(expected.Position, actual.Position, 0.01f);
        Assert.True(MathF.Abs(Quaternion.Dot(expected.Orientation, actual.Orientation)) > 0.9999f);
        Assert.True(MathF.Abs(expected.Orientation.W) < 0.99f, "three turns of 45 degrees leave the character turned");
    }

    [Fact]
    public void CrossFade_AcrossTheLoop_MixesTheStrideOfBothClips()
    {
        var controller = CreateWalkingController(out var walk);
        var run = CreateClip(walk.Skeleton, "Run", Vector3.Zero, new Vector3(4f, 0f, 0f));
        for (var index = 0; index < 90; index++)
        {
            controller.Update(1f / 120f);
        }

        controller.ConsumeRootMotionDelta();
        controller.CrossFade(run, 0.5f);

        for (var index = 0; index < 120; index++)
        {
            controller.Update(1f / 120f);
            var step = controller.ConsumeRootMotionDelta().Translation.X;
            Assert.InRange(step, 2f / 120f - 0.0001f, 4f / 120f + 0.0001f);
        }
    }

    [Fact]
    public void Update_WithALayerThatLeavesTheRootAlone_KeepsTheStrideOfEveryTurn()
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition("Arm", 0, BoneTransform.Identity, Matrix.Identity),
            });
        var walk = CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(2f, 0f, 0f));
        var mask = new BoneMask(skeleton);
        mask.SetWeight(1, 1f);
        var controller = new AnimationController(skeleton);
        controller.Play(walk);
        controller.SetLayerAnimation(0, walk, mask);

        var (position, _) = Integrate(controller, 90, 1f / 30f);

        AssertClose(new Vector3(6f, 0f, 0f), position);
    }

    private static (Vector3 Position, Quaternion Orientation) Integrate(AnimationController controller, int updates, float elapsedSeconds)
    {
        var position = Vector3.Zero;
        var orientation = Quaternion.Identity;
        for (var index = 0; index < updates; index++)
        {
            controller.Update(elapsedSeconds);
            var delta = controller.ConsumeRootMotionDelta();
            position += Vector3.Transform(delta.Translation, orientation);
            orientation = Quaternion.Normalize(orientation * delta.Rotation);
        }

        return (position, orientation);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = 0.001f)
    {
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, got {actual}");
    }

    private static AnimationController CreateWalkingController(out AnimationClip clip)
    {
        var skeleton = CreateSkeleton();
        clip = CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(2f, 0f, 0f));
        var controller = new AnimationController(skeleton);
        controller.Play(clip);
        return controller;
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity) });
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, Vector3 start, Vector3 end)
    {
        var translation = new Vector3AnimationTrack(
            new[] { new AnimationKeyframe<Vector3>(0f, start), new AnimationKeyframe<Vector3>(1f, end) });
        return new AnimationClip(name, skeleton, new[] { new JointAnimationTrack(0, translation, null, null) }, 1f);
    }

    private static AnimationClip CreateTurningClip(SkeletonDefinition skeleton)
    {
        var translation = new Vector3AnimationTrack(
            new[] { new AnimationKeyframe<Vector3>(0f, Vector3.Zero), new AnimationKeyframe<Vector3>(1f, new Vector3(0f, 0f, 2f)) });
        var rotation = new QuaternionAnimationTrack(
            new[]
            {
                new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                new AnimationKeyframe<Quaternion>(1f, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver4)),
            });
        return new AnimationClip("Turn", skeleton, new[] { new JointAnimationTrack(0, translation, rotation, null) }, 1f);
    }
}
