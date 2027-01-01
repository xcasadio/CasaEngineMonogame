using CasaEngine.EditorServices.Animations;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>Log-capturing tests rely on the process-global <see cref="Logs"/>, hence the serialized collection.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AnimationInterpolationAssetTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void SkeletonAnimation_RoundTrip_KeepsTheInterpolationModeOfEachChannel()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "mixed",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(TranslationKeys(0f, 1f, 2f), AnimationInterpolationMode.Step),
                    new QuaternionAnimationTrack(RotationKeys(0f, 0.5f), AnimationInterpolationMode.Linear),
                    new Vector3AnimationTrack(TranslationKeys(1f, 2f), AnimationInterpolationMode.Step)),
                new JointAnimationTrack(
                    1,
                    null,
                    new QuaternionAnimationTrack(RotationKeys(0f, 0.5f), AnimationInterpolationMode.Step),
                    null),
            },
            durationSeconds: 2f);

        var readBack = RoundTrip(clip, skeleton);

        Assert.True(readBack.TryGetJointTrack(0, out var rootTrack));
        Assert.Equal(AnimationInterpolationMode.Step, rootTrack!.TranslationTrack!.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Linear, rootTrack.RotationTrack!.InterpolationMode);
        Assert.Equal(AnimationInterpolationMode.Step, rootTrack.ScaleTrack!.InterpolationMode);
        Assert.True(readBack.TryGetJointTrack(1, out var childTrack));
        Assert.Equal(AnimationInterpolationMode.Step, childTrack!.RotationTrack!.InterpolationMode);
    }

    [Fact]
    public void SkeletonAnimation_LinearClip_IsWrittenWithoutTheInterpolationKeys()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "linear",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(TranslationKeys(0f, 1f)),
                    new QuaternionAnimationTrack(RotationKeys(0f, 0.5f)),
                    null),
            },
            durationSeconds: 1f);

        var document = Save(clip);

        var jointTrack = (JObject)document["joint_tracks"]![0]!;
        Assert.False(jointTrack.ContainsKey("translation_interpolation"));
        Assert.False(jointTrack.ContainsKey("rotation_interpolation"));
        Assert.False(jointTrack.ContainsKey("scale_interpolation"));
    }

    [Fact]
    public void SkeletonAnimation_StepChannels_AreWrittenAsStepAndLinearOnesAreNot()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "step",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(TranslationKeys(0f, 1f), AnimationInterpolationMode.Step),
                    new QuaternionAnimationTrack(RotationKeys(0f, 0.5f)),
                    null),
            },
            durationSeconds: 1f);

        var document = Save(clip);

        var jointTrack = (JObject)document["joint_tracks"]![0]!;
        Assert.Equal("step", jointTrack["translation_interpolation"]!.Value<string>());
        Assert.False(jointTrack.ContainsKey("rotation_interpolation"));
        Assert.False(jointTrack.ContainsKey("scale_interpolation"));
    }

    [Fact]
    public void SkeletonAnimation_FileWithoutTheInterpolationKeys_ReadsLinear()
    {
        var skeleton = CreateSkeleton();
        var document = new JObject
        {
            ["duration_seconds"] = 1f,
            ["joint_tracks"] = new JArray
            {
                new JObject
                {
                    ["joint_name"] = "Root",
                    ["translation_keyframes"] = new JArray
                    {
                        new JObject { ["time_seconds"] = 0f, ["value"] = new JObject { ["x"] = 0f, ["y"] = 0f, ["z"] = 0f } },
                        new JObject { ["time_seconds"] = 1f, ["value"] = new JObject { ["x"] = 2f, ["y"] = 0f, ["z"] = 0f } },
                    },
                },
            },
        };
        var asset = new AnimationClipAsset { Name = "Old" };

        AnimationClipAssetJsonSerializer.Load(asset, document);

        var jointTrackAsset = Assert.Single(asset.JointTracks);
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrackAsset.TranslationInterpolation);
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrackAsset.RotationInterpolation);
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrackAsset.ScaleInterpolation);

        var clip = AnimationAssetDataConverter.CreateAnimationClip(asset, skeleton);
        Assert.True(clip.TryGetJointTrack(0, out var track));
        Assert.Equal(AnimationInterpolationMode.Linear, track!.TranslationTrack!.InterpolationMode);
    }

    [Fact]
    public void SkeletonAnimation_UnknownInterpolationValue_WarnsWithClipJointAndChannelAndReadsLinear()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "step",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    1,
                    new Vector3AnimationTrack(TranslationKeys(0f, 1f), AnimationInterpolationMode.Step),
                    new QuaternionAnimationTrack(RotationKeys(0f, 0.5f), AnimationInterpolationMode.Step),
                    null),
            },
            durationSeconds: 1f);
        var document = Save(clip);
        var jointTrackNode = (JObject)document["joint_tracks"]![0]!;
        jointTrackNode["rotation_interpolation"] = "cubic";

        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        AnimationClipAsset asset;
        try
        {
            asset = new AnimationClipAsset { Name = "Hop" };
            AnimationClipAssetJsonSerializer.Load(asset, document);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        var warning = Assert.Single(logger.Warnings);
        Assert.Contains("Hop", warning);
        Assert.Contains("Child", warning);
        Assert.Contains("rotation", warning);
        Assert.Contains("cubic", warning);

        var jointTrackAsset = Assert.Single(asset.JointTracks);
        Assert.Equal(AnimationInterpolationMode.Step, jointTrackAsset.TranslationInterpolation);
        Assert.Equal(AnimationInterpolationMode.Linear, jointTrackAsset.RotationInterpolation);
    }

    [Fact]
    public void ImportChain_CompressorThenConverter_KeepsTheModeAndTheHolds()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip(
            "stepWalk",
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(TranslationKeys(0f, 1f, 2f), AnimationInterpolationMode.Step),
                    null,
                    null),
            },
            durationSeconds: 3f);

        var compressed = AnimationClipCompressor.Compress(clip, AnimationClipCompressionSettings.Default);
        var readBack = RoundTrip(compressed, skeleton);

        Assert.True(readBack.TryGetJointTrack(0, out var track));
        Assert.Equal(AnimationInterpolationMode.Step, track!.TranslationTrack!.InterpolationMode);
        Assert.Equal(3, track.TranslationTrack.KeyframeCount);

        var sampler = new AnimationClipSampler();
        var originalPose = skeleton.CreateLocalBindPose();
        var readBackPose = skeleton.CreateLocalBindPose();
        for (var timeSeconds = 0f; timeSeconds <= 2.5f; timeSeconds += 0.25f)
        {
            sampler.Sample(clip, timeSeconds, originalPose, loop: false);
            sampler.Sample(readBack, timeSeconds, readBackPose, loop: false);
            Assert.Equal(originalPose.GetTransform(0).Translation, readBackPose.GetTransform(0).Translation);
        }
    }

    private static JObject Save(AnimationClip clip)
    {
        var asset = AnimationAssetDataConverter.CreateAnimationClipAsset(clip, Guid.NewGuid());
        asset.Name = clip.Name;
        var document = new JObject();
        AnimationClipAssetJsonWriter.Save(asset, document);
        return document;
    }

    private static AnimationClip RoundTrip(AnimationClip clip, SkeletonDefinition skeleton)
    {
        // Through the text of the file, as the editor writes it and the runtime reads it.
        var text = Save(clip).ToString(Newtonsoft.Json.Formatting.None);
        var asset = new AnimationClipAsset { Name = clip.Name };
        AnimationClipAssetJsonSerializer.Load(asset, JObject.Parse(text));
        return AnimationAssetDataConverter.CreateAnimationClip(asset, skeleton);
    }

    private static AnimationKeyframe<Vector3>[] TranslationKeys(params float[] xValues)
    {
        var keys = new AnimationKeyframe<Vector3>[xValues.Length];
        for (var index = 0; index < xValues.Length; index++)
        {
            keys[index] = new AnimationKeyframe<Vector3>(index, new Vector3(xValues[index], 0f, 0f));
        }

        return keys;
    }

    private static AnimationKeyframe<Quaternion>[] RotationKeys(params float[] angles)
    {
        var keys = new AnimationKeyframe<Quaternion>[angles.Length];
        for (var index = 0; index < angles.Length; index++)
        {
            keys[index] = new AnimationKeyframe<Quaternion>(index, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angles[index]));
        }

        return keys;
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
}
