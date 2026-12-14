using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public class AnimationClipSamplerTests
{
    [Fact]
    public void AnimationClip_UsesLastKeyframeToComputeDuration_WhenNoDurationIsProvided()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "walk",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(0.75f, new Vector3(3f, 0f, 0f)),
                        }),
                    null,
                    null),
            });

        Assert.Equal(0.75f, clip.DurationSeconds);
    }

    [Fact]
    public void AnimationClipSampler_SamplesInterpolatedPoseIntoDestination()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        destination.ClearDirty();
        sampler.Sample(clip, 0.5f, destination, loop: false);

        Assert.True(destination.IsDirty);
        Assert.Equal(0, destination.DirtyStartIndex);
        Assert.Equal(new Vector3(5f, 0f, 0f), destination.GetTransform(0).Translation);
        Assert.Equal(new Vector3(0f, 1f, 0f), destination.GetTransform(1).Translation);
    }

    [Fact]
    public void AnimationClipSampler_ClampsWhenLoopingIsDisabled()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        sampler.Sample(clip, 2f, destination, loop: false);

        Assert.Equal(new Vector3(10f, 0f, 0f), destination.GetTransform(0).Translation);
    }

    [Fact]
    public void AnimationClipSampler_WrapsNegativeTimeWhenLooping()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        sampler.Sample(clip, -0.25f, destination, loop: true);

        Assert.Equal(new Vector3(7.5f, 0f, 0f), destination.GetTransform(0).Translation);
    }

    [Fact]
    public void AnimationClip_LoopPeriod_DefaultsToDuration_AndRejectsShorterPeriods()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton);

        Assert.Equal(clip.DurationSeconds, clip.LoopPeriodSeconds);

        var extended = clip.WithLoopPeriod(1.25f);
        Assert.Equal(1f, extended.DurationSeconds);
        Assert.Equal(1.25f, extended.LoopPeriodSeconds);
        Assert.Equal(clip.Name, extended.Name);
        Assert.Same(clip.Skeleton, extended.Skeleton);
        Assert.True(extended.TryGetJointTrack(0, out var track));
        Assert.True(clip.TryGetJointTrack(0, out var sourceTrack));
        Assert.Same(sourceTrack, track);
        Assert.Equal(1f, clip.LoopPeriodSeconds); // the source clip is untouched

        Assert.Throws<ArgumentException>(() => clip.WithLoopPeriod(0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => clip.WithLoopPeriod(-1f));
    }

    [Fact]
    public void AnimationClipSampler_InterpolatesFromLastKeyBackToFirst_OverTheExtraLoopPeriod()
    {
        // Keys at 0 s (x = 0) and 1 s (x = 10), cycle length 1.25 s: between 1 s and 1.25 s the
        // sampler must walk back from the last key to the first instead of jumping at the seam.
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton).WithLoopPeriod(1.25f);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        sampler.Sample(clip, 1f, destination, loop: true);
        Assert.Equal(10f, destination.GetTransform(0).Translation.X, 3);

        sampler.Sample(clip, 1.125f, destination, loop: true);
        Assert.Equal(5f, destination.GetTransform(0).Translation.X, 3);

        sampler.Sample(clip, 1.25f, destination, loop: true);
        Assert.Equal(0f, destination.GetTransform(0).Translation.X, 3);

        // Second cycle, same phase as 0.5 s.
        sampler.Sample(clip, 1.75f, destination, loop: true);
        Assert.Equal(5f, destination.GetTransform(0).Translation.X, 3);

        // Not looping: the clip still ends at its duration.
        sampler.Sample(clip, 1.125f, destination, loop: false);
        Assert.Equal(10f, destination.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void AnimationTracks_DefaultToLinearInterpolation_AndRejectUndefinedModes()
    {
        var translation = new Vector3AnimationTrack(new[] { new AnimationKeyframe<Vector3>(0f, Vector3.Zero) });
        var rotation = new QuaternionAnimationTrack(new[] { new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity) });
        var stepTranslation = new Vector3AnimationTrack(new[] { new AnimationKeyframe<Vector3>(0f, Vector3.Zero) }, AnimationInterpolationMode.Step);
        var stepRotation = new QuaternionAnimationTrack(new[] { new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity) }, AnimationInterpolationMode.Step);

        Assert.Equal(AnimationInterpolationMode.Linear, translation.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Linear, rotation.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Step, stepTranslation.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Step, stepRotation.InterpolationMode);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Vector3AnimationTrack(Array.Empty<AnimationKeyframe<Vector3>>(), (AnimationInterpolationMode)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuaternionAnimationTrack(Array.Empty<AnimationKeyframe<Quaternion>>(), (AnimationInterpolationMode)99));
    }

    [Fact]
    public void AnimationClipSampler_StepTranslation_HoldsEachKeyUntilTheNextOne()
    {
        // Keys at 0 s (x = 0), 1 s (x = 10), 2 s (x = 30).
        var skeleton = CreateSkeleton();
        var clip = CreateStepTranslationClip(skeleton, 0f, 1f, 2f);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        AssertTranslationX(sampler, clip, destination, 0f, 0f, loop: false);
        AssertTranslationX(sampler, clip, destination, 0.5f, 0f, loop: false);
        AssertTranslationX(sampler, clip, destination, 0.999f, 0f, loop: false);
        // At the exact time of a key, the value is that key's: [t(k), t(k+1)).
        AssertTranslationX(sampler, clip, destination, 1f, 10f, loop: false);
        AssertTranslationX(sampler, clip, destination, 1.5f, 10f, loop: false);
        AssertTranslationX(sampler, clip, destination, 2f, 30f, loop: false);
        AssertTranslationX(sampler, clip, destination, 5f, 30f, loop: false);
    }

    [Fact]
    public void AnimationClipSampler_StepTranslation_HoldsTheLastKeyToTheEndOfTheLoopPeriodThenRestartsOnTheFirst()
    {
        // Keys at 0 s (x = 0) and 1 s (x = 10), cycle length 1.25 s.
        var skeleton = CreateSkeleton();
        var clip = CreateStepTranslationClip(skeleton, 0f, 1f).WithLoopPeriod(1.25f);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        AssertTranslationX(sampler, clip, destination, 0.5f, 0f, loop: true);
        AssertTranslationX(sampler, clip, destination, 1f, 10f, loop: true);
        AssertTranslationX(sampler, clip, destination, 1.2f, 10f, loop: true);
        // The seam: the second cycle starts exactly on the first key.
        AssertTranslationX(sampler, clip, destination, 1.25f, 0f, loop: true);
        AssertTranslationX(sampler, clip, destination, 1.6f, 0f, loop: true);
        AssertTranslationX(sampler, clip, destination, 2.25f, 10f, loop: true);
        AssertTranslationX(sampler, clip, destination, 2.5f, 0f, loop: true);
        // Negative time wraps into the held tail of the previous cycle.
        AssertTranslationX(sampler, clip, destination, -0.1f, 10f, loop: true);
        // Not looping: the clip ends on its last key.
        AssertTranslationX(sampler, clip, destination, 1.2f, 10f, loop: false);
    }

    [Fact]
    public void AnimationClipSampler_StepTranslation_HoldsTheLastKeyBeforeAFirstKeyThatStartsLate()
    {
        // Keys at 0.25 s (x = 3) and 1 s (x = 10), cycle length 1 s: before the first key, the previous cycle's last key is held.
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "late",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0.25f, new Vector3(3f, 0f, 0f)),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(10f, 0f, 0f)),
                        },
                        AnimationInterpolationMode.Step),
                    null,
                    null),
            },
            durationSeconds: 1f);
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        AssertTranslationX(sampler, clip, destination, 0.1f, 10f, loop: true);
        AssertTranslationX(sampler, clip, destination, 0.25f, 3f, loop: true);
        AssertTranslationX(sampler, clip, destination, 0.9f, 3f, loop: true);
        AssertTranslationX(sampler, clip, destination, 1.1f, 10f, loop: true);
        AssertTranslationX(sampler, clip, destination, 1.25f, 3f, loop: true);
    }

    [Fact]
    public void AnimationClipSampler_StepRotation_HoldsKeysAndNeverBlends()
    {
        // Keys at 0 s (identity), 1 s (90 degrees around Y), 2 s (180 degrees around Y).
        var skeleton = CreateSkeleton();
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
        var half = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi);
        var clip = new AnimationClip(
            "turn",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    null,
                    new QuaternionAnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                            new AnimationKeyframe<Quaternion>(1f, quarter),
                            new AnimationKeyframe<Quaternion>(2f, half),
                        },
                        AnimationInterpolationMode.Step),
                    null),
            });
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        AssertRotation(sampler, clip, destination, 0.5f, Quaternion.Identity);
        AssertRotation(sampler, clip, destination, 1f, quarter);
        AssertRotation(sampler, clip, destination, 1.99f, quarter);
        AssertRotation(sampler, clip, destination, 2f, half);

        // Looped with a cycle of 2.5 s: the last key is held to the end of the cycle, then the first key comes back.
        var looping = clip.WithLoopPeriod(2.5f);
        AssertRotation(sampler, looping, destination, 2.4f, half, loop: true);
        AssertRotation(sampler, looping, destination, 2.5f, Quaternion.Identity, loop: true);
    }

    [Fact]
    public void AnimationClipSampler_MixesStepAndLinearTracks_InTheSameClipAndTheSameJoint()
    {
        // Joint 0: translation by steps, rotation linear. Joint 1: translation linear.
        var skeleton = CreateSkeleton();
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
        var clip = new AnimationClip(
            "mixed",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(10f, 0f, 0f)),
                        },
                        AnimationInterpolationMode.Step),
                    new QuaternionAnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                            new AnimationKeyframe<Quaternion>(1f, quarter),
                        }),
                    null),
                new JointAnimationTrack(
                    1,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, new Vector3(0f, 1f, 0f)),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(0f, 3f, 0f)),
                        }),
                    null,
                    null),
            });
        var destination = skeleton.CreateLocalBindPose();
        var sampler = new AnimationClipSampler();

        sampler.Sample(clip, 0.5f, destination, loop: false);

        Assert.Equal(0f, destination.GetTransform(0).Translation.X, 3);
        AssertQuaternionEqual(Quaternion.Slerp(Quaternion.Identity, quarter, 0.5f), destination.GetTransform(0).Rotation);
        Assert.Equal(2f, destination.GetTransform(1).Translation.Y, 3);
    }

    private static void AssertTranslationX(
        AnimationClipSampler sampler,
        AnimationClip clip,
        SkeletonPoseLocal destination,
        float timeSeconds,
        float expectedX,
        bool loop)
    {
        sampler.Sample(clip, timeSeconds, destination, loop);
        Assert.Equal(expectedX, destination.GetTransform(0).Translation.X, 3);
    }

    private static void AssertRotation(
        AnimationClipSampler sampler,
        AnimationClip clip,
        SkeletonPoseLocal destination,
        float timeSeconds,
        Quaternion expected,
        bool loop = false)
    {
        sampler.Sample(clip, timeSeconds, destination, loop);
        AssertQuaternionEqual(expected, destination.GetTransform(0).Rotation);
    }

    private static void AssertQuaternionEqual(Quaternion expected, Quaternion actual)
    {
        // q and -q are the same rotation.
        var dot = Math.Abs(Quaternion.Dot(expected, actual));
        Assert.True(dot > 0.9999f, $"Expected rotation {expected}, got {actual}.");
    }

    /// <summary>Joint 0 translation track by steps: key 0 at x = 0, key 1 at x = 10, key 2 (if any) at x = 30.</summary>
    private static AnimationClip CreateStepTranslationClip(SkeletonDefinition skeleton, params float[] keyTimes)
    {
        var values = new[] { 0f, 10f, 30f };
        var keys = new AnimationKeyframe<Vector3>[keyTimes.Length];
        for (var index = 0; index < keyTimes.Length; index++)
        {
            keys[index] = new AnimationKeyframe<Vector3>(keyTimes[index], new Vector3(values[index], 0f, 0f));
        }

        return new AnimationClip(
            "step",
            skeleton,
            new[] { new JointAnimationTrack(0, new Vector3AnimationTrack(keys, AnimationInterpolationMode.Step), null, null) });
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition(
                    "Child",
                    0,
                    new BoneTransform(new Vector3(0f, 1f, 0f), Quaternion.Identity, Vector3.One),
                    Matrix.Identity),
            });
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton)
    {
        return new AnimationClip(
            "walk",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(10f, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            durationSeconds: 1f);
    }
}