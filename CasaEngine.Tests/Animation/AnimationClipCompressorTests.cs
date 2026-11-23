using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public class AnimationClipCompressorTests
{
    [Fact]
    public void AnimationClipCompressor_RemovesLinearVector3Keyframes()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "linear",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(0.25f, new Vector3(2.5f, 0f, 0f)),
                            new AnimationKeyframe<Vector3>(0.5f, new Vector3(5f, 0f, 0f)),
                            new AnimationKeyframe<Vector3>(0.75f, new Vector3(7.5f, 0f, 0f)),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(10f, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            durationSeconds: 1f);

        var compressedClip = AnimationClipCompressor.Compress(
            clip,
            new AnimationClipCompressionSettings
            {
                TranslationTolerance = 0.00001f,
                ScaleTolerance = 0f,
                RotationToleranceRadians = 0f,
            });

        Assert.True(compressedClip.TryGetJointTrack(0, out var jointTrack));
        Assert.NotNull(jointTrack);
        Assert.NotNull(jointTrack.TranslationTrack);
        Assert.Equal(2, jointTrack.TranslationTrack!.KeyframeCount);
    }

    [Fact]
    public void AnimationClipCompressor_RemovesTracksMatchingBindPose()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "bind",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    1,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, new Vector3(0f, 1f, 0f)),
                        }),
                    null,
                    null),
            },
            durationSeconds: 1f);

        var compressedClip = AnimationClipCompressor.Compress(
            clip,
            new AnimationClipCompressionSettings
            {
                TranslationTolerance = 0.00001f,
                ScaleTolerance = 0f,
                RotationToleranceRadians = 0f,
            });

        Assert.False(compressedClip.TryGetJointTrack(1, out _));
    }

    [Fact]
    public void AnimationClipCompressor_PreservesPoseWithinConfiguredTolerance()
    {
        var skeleton = CreateSkeleton();
        var originalClip = CreateSlightlyCurvedClip(skeleton);
        var settings = new AnimationClipCompressionSettings
        {
            TranslationTolerance = 0.02f,
            ScaleTolerance = 0.00001f,
            RotationToleranceRadians = MathHelper.ToRadians(0.5f),
        };

        var compressedClip = AnimationClipCompressor.Compress(originalClip, settings);
        var sampler = new AnimationClipSampler();
        var originalPose = skeleton.CreateLocalBindPose();
        var compressedPose = skeleton.CreateLocalBindPose();

        Assert.True(GetVector3KeyframeCount(compressedClip, 0) < GetVector3KeyframeCount(originalClip, 0));
        Assert.True(GetQuaternionKeyframeCount(compressedClip, 0) < GetQuaternionKeyframeCount(originalClip, 0));

        for (var timeSeconds = 0f; timeSeconds <= 1f; timeSeconds += 0.05f)
        {
            sampler.Sample(originalClip, timeSeconds, originalPose, loop: false);
            sampler.Sample(compressedClip, timeSeconds, compressedPose, loop: false);

            var originalTransform = originalPose.GetTransform(0);
            var compressedTransform = compressedPose.GetTransform(0);

            Assert.True(
                Vector3.Distance(originalTransform.Translation, compressedTransform.Translation) <= settings.TranslationTolerance + 0.0001f,
                $"Translation error exceeded tolerance at t={timeSeconds}.");
            Assert.True(
                GetQuaternionErrorRadians(originalTransform.Rotation, compressedTransform.Rotation) <= settings.RotationToleranceRadians + 0.0001f,
                $"Rotation error exceeded tolerance at t={timeSeconds}.");
        }
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_KeepsEveryKeyThatChangesTheHeldValue()
    {
        var clip = CreateStepTranslationClip(0f, 1f, 2f);

        var compressedClip = Compress(clip);

        var track = GetTranslationTrack(compressedClip);
        Assert.Equal(AnimationInterpolationMode.Step, track.InterpolationMode);
        Assert.Equal(3, track.KeyframeCount);
        AssertSameStepPose(clip, compressedClip, 2f);
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_DropsAKeyThatRepeatsTheHeldValue()
    {
        var clip = CreateStepTranslationClip(0f, 0f, 2f);

        var compressedClip = Compress(clip);

        var track = GetTranslationTrack(compressedClip);
        Assert.Equal(AnimationInterpolationMode.Step, track.InterpolationMode);
        Assert.Equal(2, track.KeyframeCount);
        Assert.Equal(0f, track.GetKeyframe(0).TimeSeconds);
        Assert.Equal(2f, track.GetKeyframe(1).TimeSeconds);
        Assert.Equal(2f, track.GetKeyframe(1).Value.X);
        AssertSameStepPose(clip, compressedClip, 2f);
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_KeepsTheValueOfAnIntermediateKeyThatLinearReductionWouldDrop()
    {
        // 0, 1, 2 lie on a line: a linear track drops the middle key, a step track must keep it.
        var linearClip = CreateStepTranslationClip(AnimationInterpolationMode.Linear, 0f, 1f, 2f);
        var stepClip = CreateStepTranslationClip(AnimationInterpolationMode.Step, 0f, 1f, 2f);

        Assert.Equal(2, GetTranslationTrack(Compress(linearClip)).KeyframeCount);
        Assert.Equal(3, GetTranslationTrack(Compress(stepClip)).KeyframeCount);
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_DropsTrailingKeysThatRepeatTheHeldValue()
    {
        var clip = CreateStepTranslationClip(0f, 2f, 2f, 2f);

        var compressedClip = Compress(clip);

        var track = GetTranslationTrack(compressedClip);
        Assert.Equal(2, track.KeyframeCount);
        Assert.Equal(1f, track.GetKeyframe(1).TimeSeconds);
        AssertSameStepPose(clip, compressedClip, 3f);
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_RespectsTheTolerance()
    {
        var clip = CreateStepTranslationClip(0f, 0.001f, 2f);

        var compressedClip = Compress(clip, translationTolerance: 0.01f);

        Assert.Equal(2, GetTranslationTrack(compressedClip).KeyframeCount);
    }

    [Fact]
    public void AnimationClipCompressor_StepVector3Track_MatchingTheBindPoseIsRemoved()
    {
        var clip = CreateStepTranslationClip(0f, 0f, 0f);

        Assert.False(Compress(clip).TryGetJointTrack(0, out _));
    }

    [Fact]
    public void AnimationClipCompressor_StepQuaternionTrack_KeepsChangesAndDropsRepeats()
    {
        var skeleton = CreateSkeleton();
        var turned = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(30f));
        var turnedMore = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(60f));
        var clip = new AnimationClip(
            "stepRotation",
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
                            new AnimationKeyframe<Quaternion>(1f, turned),
                            new AnimationKeyframe<Quaternion>(2f, turned),
                            new AnimationKeyframe<Quaternion>(3f, turnedMore),
                        },
                        AnimationInterpolationMode.Step),
                    null),
            },
            durationSeconds: 3f);

        var compressedClip = Compress(clip, rotationToleranceRadians: 0.001f);

        Assert.True(compressedClip.TryGetJointTrack(0, out var jointTrack));
        var track = jointTrack.RotationTrack;
        Assert.NotNull(track);
        Assert.Equal(AnimationInterpolationMode.Step, track.InterpolationMode);
        Assert.Equal(3, track.KeyframeCount);
        Assert.Equal(0f, track.GetKeyframe(0).TimeSeconds);
        Assert.Equal(1f, track.GetKeyframe(1).TimeSeconds);
        Assert.Equal(3f, track.GetKeyframe(2).TimeSeconds);
    }

    [Fact]
    public void AnimationClipCompressor_StepScaleTrack_KeepsItsModeAndDropsRepeats()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "stepScale",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    null,
                    null,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, new Vector3(2f)),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(2f)),
                            new AnimationKeyframe<Vector3>(2f, new Vector3(3f)),
                        },
                        AnimationInterpolationMode.Step)),
            },
            durationSeconds: 2f);

        var compressedClip = Compress(clip);

        Assert.True(compressedClip.TryGetJointTrack(0, out var jointTrack));
        Assert.Equal(AnimationInterpolationMode.Step, jointTrack.ScaleTrack.InterpolationMode);
        Assert.Equal(2, jointTrack.ScaleTrack.KeyframeCount);
    }

    [Fact]
    public void AnimationClipCompressor_LinearTracks_KeepTheLinearMode()
    {
        var compressedClip = Compress(CreateSlightlyCurvedClip(CreateSkeleton()), translationTolerance: 0.02f);

        Assert.True(compressedClip.TryGetJointTrack(0, out var jointTrack));
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrack.TranslationTrack.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrack.RotationTrack.InterpolationMode);
    }

    private static AnimationClip Compress(AnimationClip clip, float translationTolerance = 0.00001f, float rotationToleranceRadians = 0f)
    {
        return AnimationClipCompressor.Compress(
            clip,
            new AnimationClipCompressionSettings
            {
                TranslationTolerance = translationTolerance,
                ScaleTolerance = 0f,
                RotationToleranceRadians = rotationToleranceRadians,
            });
    }

    private static AnimationClip CreateStepTranslationClip(params float[] xValues)
    {
        return CreateStepTranslationClip(AnimationInterpolationMode.Step, xValues);
    }

    private static AnimationClip CreateStepTranslationClip(AnimationInterpolationMode mode, params float[] xValues)
    {
        var keys = new AnimationKeyframe<Vector3>[xValues.Length];
        for (var index = 0; index < xValues.Length; index++)
        {
            keys[index] = new AnimationKeyframe<Vector3>(index, new Vector3(xValues[index], 0f, 0f));
        }

        return new AnimationClip(
            "stepTranslation",
            CreateSkeleton(),
            new[] { new JointAnimationTrack(0, new Vector3AnimationTrack(keys, mode), null, null) },
            durationSeconds: xValues.Length - 1);
    }

    private static Vector3AnimationTrack GetTranslationTrack(AnimationClip clip)
    {
        Assert.True(clip.TryGetJointTrack(0, out var jointTrack));
        Assert.NotNull(jointTrack.TranslationTrack);
        return jointTrack.TranslationTrack;
    }

    private static void AssertSameStepPose(AnimationClip original, AnimationClip compressed, float endSeconds)
    {
        var sampler = new AnimationClipSampler();
        var originalPose = original.Skeleton.CreateLocalBindPose();
        var compressedPose = compressed.Skeleton.CreateLocalBindPose();

        for (var timeSeconds = 0f; timeSeconds <= endSeconds; timeSeconds += 0.25f)
        {
            sampler.Sample(original, timeSeconds, originalPose, loop: false);
            sampler.Sample(compressed, timeSeconds, compressedPose, loop: false);

            Assert.Equal(originalPose.GetTransform(0).Translation, compressedPose.GetTransform(0).Translation);
        }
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

    private static AnimationClip CreateSlightlyCurvedClip(SkeletonDefinition skeleton)
    {
        return new AnimationClip(
            "curved",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(0.5f, new Vector3(5.01f, 0f, 0f)),
                            new AnimationKeyframe<Vector3>(1f, new Vector3(10f, 0f, 0f)),
                        }),
                    new QuaternionAnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                            new AnimationKeyframe<Quaternion>(0.5f, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(45.2f))),
                            new AnimationKeyframe<Quaternion>(1f, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(90f))),
                        }),
                    null),
            },
            durationSeconds: 1f);
    }

    private static int GetVector3KeyframeCount(AnimationClip clip, int jointIndex)
    {
        return clip.TryGetJointTrack(jointIndex, out var jointTrack) && jointTrack?.TranslationTrack != null
            ? jointTrack.TranslationTrack.KeyframeCount
            : 0;
    }

    private static int GetQuaternionKeyframeCount(AnimationClip clip, int jointIndex)
    {
        return clip.TryGetJointTrack(jointIndex, out var jointTrack) && jointTrack?.RotationTrack != null
            ? jointTrack.RotationTrack.KeyframeCount
            : 0;
    }

    private static float GetQuaternionErrorRadians(Quaternion first, Quaternion second)
    {
        var normalizedFirst = NormalizeQuaternion(first);
        var normalizedSecond = NormalizeQuaternion(second);
        var dot = Math.Abs(Quaternion.Dot(normalizedFirst, normalizedSecond));
        dot = Math.Clamp(dot, -1f, 1f);
        return 2f * MathF.Acos(dot);
    }

    private static Quaternion NormalizeQuaternion(Quaternion rotation)
    {
        return rotation.LengthSquared() <= float.Epsilon
            ? Quaternion.Identity
            : Quaternion.Normalize(rotation);
    }
}