using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>Format, validation and copies of the <c>sound</c> of an animation event (ADR-0444).</summary>
public class AnimationEventSoundDataTests
{
    private static readonly Guid SoundId = new("6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60");

    [Fact]
    public void EventSerializer_RoundTripsASound_WithoutWritingTheDefaultKeys()
    {
        var animationEvent = new AnimationEventAsset(0.42f, "Footstep")
        {
            Sound = new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot", Group: "feet"),
        };

        var node = AnimationEventAssetJsonWriter.Save(animationEvent);
        var soundNode = Assert.IsType<JObject>(node["sound"]);

        Assert.Equal(SoundId.ToString(), soundNode["sound_asset_id"]!.Value<string>());
        Assert.Equal("LeftFoot", soundNode["bone"]!.Value<string>());
        Assert.Equal("feet", soundNode["group"]!.Value<string>());
        Assert.Null(soundNode["volume"]);
        Assert.Null(soundNode["follow"]);

        var loaded = AnimationEventAssetJsonSerializer.Load(JObject.Parse(node.ToString()));
        Assert.Equal(animationEvent, loaded);
    }

    [Fact]
    public void EventSerializer_RoundTripsEveryKeyOfASound()
    {
        var animationEvent = new AnimationEventAsset(0.1f, "Shout")
        {
            Sound = new AnimationEventSoundAsset(SoundId, 0.5f, "Head", true, "voice"),
        };

        var loaded = AnimationEventAssetJsonSerializer.Load(AnimationEventAssetJsonWriter.Save(animationEvent));

        Assert.Equal(animationEvent, loaded);
        Assert.Equal(0.5f, loaded.Sound.Volume);
        Assert.True(loaded.Sound.Follow);
    }

    [Fact]
    public void ClipSerializer_RewritesAClipWithoutSound_Identically()
    {
        var document = JObject.Parse("""
            {
              "id": "0c0e7d1e-3f39-4a37-9d38-2a3c9b9b0d11",
              "name": "Walk",
              "skeleton_asset_id": "1d1e7d1e-3f39-4a37-9d38-2a3c9b9b0d12",
              "duration_seconds": 1.0,
              "loop_period_seconds": 0.0,
              "joint_tracks": [],
              "events": [ { "time_seconds": 0.25, "event_name": "Footstep" } ]
            }
            """);
        var clipAsset = new AnimationClipAsset();
        clipAsset.Load(document);

        var rewritten = new JObject();
        AnimationClipAssetJsonWriter.Save(clipAsset, rewritten);

        Assert.True(JToken.DeepEquals(document["events"], rewritten["events"]), rewritten["events"]!.ToString());
        Assert.Null(clipAsset.Events[0].Sound);
    }

    [Theory]
    [InlineData("{ \"sound\": 3 }", "'sound' must be an object")]
    [InlineData("{ \"sound\": { \"sound_asset_id\": \"not-a-guid\" } }", "'sound.sound_asset_id' is not a valid asset id")]
    [InlineData("{ \"sound\": { \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60\", \"volume\": \"loud\" } }", "'sound.volume' must be a number")]
    [InlineData("{ \"sound\": { \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60\", \"follow\": \"yes\" } }", "'sound.follow' must be true or false")]
    [InlineData("{ \"sound\": { \"sound_asset_id\": \"6f3c2a10-94b1-4d7e-8a55-1b2c3d4e5f60\", \"bone\": 4 } }", "'sound.bone' must be a string")]
    public void ClipSerializer_RefusesAMalformedSound_NamingClipEventAndKey(string soundJson, string expectedMessage)
    {
        var eventNode = JObject.Parse(soundJson);
        eventNode["time_seconds"] = 0.25f;
        eventNode["event_name"] = "Footstep";
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Walk",
            ["events"] = new JArray { eventNode },
        };

        var exception = Assert.Throws<FormatException>(() => new AnimationClipAsset().Load(document));

        Assert.Contains("Animation clip 'Walk'", exception.Message);
        Assert.Contains("event 'Footstep'", exception.Message);
        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void Converter_ResolvesTheBone_AndConvertsTheSoundBackToTheAsset()
    {
        var skeleton = CreateSkeleton();
        var clipAsset = CreateClipAsset(new AnimationEventSoundAsset(SoundId, 0.75f, "LeftFoot", true, "feet"));

        var clip = AnimationAssetDataConverter.CreateAnimationClip(clipAsset, skeleton);
        var sound = clip.EventTrack!.GetKeyframe(0).Sound;

        Assert.NotNull(sound);
        Assert.Equal(SoundId, sound!.SoundAssetId);
        Assert.Equal(0.75f, sound.Volume);
        Assert.Equal("LeftFoot", sound.BoneName);
        Assert.Equal(1, sound.JointIndex);
        Assert.True(sound.Follow);
        Assert.Equal("feet", sound.Group);
        Assert.Null(sound.SoundAsset);

        var backToAsset = AnimationAssetDataConverter.CreateAnimationClipAsset(clip, Guid.NewGuid());
        Assert.Equal(clipAsset.Events[0], backToAsset.Events[0]);
    }

    [Fact]
    public void Converter_PlaysASoundWithoutBoneAtTheRoot()
    {
        var clip = AnimationAssetDataConverter.CreateAnimationClip(CreateClipAsset(new AnimationEventSoundAsset(SoundId)), CreateSkeleton());

        var sound = clip.EventTrack!.GetKeyframe(0).Sound!;
        Assert.Equal(-1, sound.JointIndex);
        Assert.Equal(string.Empty, sound.BoneName);
    }

    [Fact]
    public void Converter_KeepsAnEventWithoutSoundWithoutSound()
    {
        var clipAsset = CreateClipAsset(null);

        var clip = AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton());

        Assert.Null(clip.EventTrack!.GetKeyframe(0).Sound);
        Assert.Null(AnimationAssetDataConverter.CreateAnimationClipAsset(clip, Guid.Empty).Events[0].Sound);
    }

    [Fact]
    public void Converter_RefusesAnUnknownBone_NamingClipEventAndBone()
    {
        var clipAsset = CreateClipAsset(new AnimationEventSoundAsset(SoundId, BoneName: "Tail"));

        var exception = Assert.Throws<InvalidOperationException>(() => AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton()));

        Assert.Contains("'Walk'", exception.Message);
        Assert.Contains("'Footstep'", exception.Message);
        Assert.Contains("'sound.bone'", exception.Message);
        Assert.Contains("'Tail'", exception.Message);
    }

    [Fact]
    public void Converter_RefusesAnEmptySoundAssetId()
    {
        var clipAsset = CreateClipAsset(new AnimationEventSoundAsset(Guid.Empty));

        var exception = Assert.Throws<InvalidOperationException>(() => AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton()));

        Assert.Contains("'Walk'", exception.Message);
        Assert.Contains("'Footstep'", exception.Message);
        Assert.Contains("'sound.sound_asset_id'", exception.Message);
    }

    [Theory]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Converter_RefusesANegativeOrNonFiniteVolume(float volume)
    {
        var clipAsset = CreateClipAsset(new AnimationEventSoundAsset(SoundId, volume));

        var exception = Assert.Throws<InvalidOperationException>(() => AnimationAssetDataConverter.CreateAnimationClip(clipAsset, CreateSkeleton()));

        Assert.Contains("'Walk'", exception.Message);
        Assert.Contains("'Footstep'", exception.Message);
        Assert.Contains("'sound.volume'", exception.Message);
    }

    [Fact]
    public void Compressor_AndLoopPeriod_KeepTheEventSound()
    {
        var clip = AnimationAssetDataConverter.CreateAnimationClip(
            CreateClipAsset(new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot")),
            CreateSkeleton());

        var compressed = AnimationClipCompressor.Compress(clip);
        var looped = clip.WithLoopPeriod(1.5f);

        Assert.Same(clip.EventTrack!.GetKeyframe(0).Sound, compressed.EventTrack!.GetKeyframe(0).Sound);
        Assert.Same(clip.EventTrack.GetKeyframe(0).Sound, looped.EventTrack!.GetKeyframe(0).Sound);
    }

    [Fact]
    public void Retarget_MapsTheSoundBoneToTheTargetJoint()
    {
        var source = CreateSkeleton();
        var target = new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Pelvis", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Foot_L", 0, BoneTransform.Identity, Matrix.Identity, 1),
        });
        var profile = new RetargetProfile(
            source,
            target,
            new[]
            {
                new RetargetJointMapping(source, target, "Root", 0, "Pelvis", 0, 1f),
                new RetargetJointMapping(source, target, "LeftFoot", 1, "Foot_L", 1, 1f),
            });
        var clip = AnimationAssetDataConverter.CreateAnimationClip(
            CreateClipAsset(new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot", Group: "feet")),
            source);

        var retargeted = RetargetProcessor.RetargetClip(clip, profile);
        var sound = retargeted.EventTrack!.GetKeyframe(0).Sound!;

        Assert.Equal("Foot_L", sound.BoneName);
        Assert.Equal(1, sound.JointIndex);
        Assert.Equal(SoundId, sound.SoundAssetId);
        Assert.Equal("feet", sound.Group);
    }

    [Fact]
    public void Retarget_RefusesASoundBoneTheTargetLacks()
    {
        var source = CreateSkeleton();
        var target = new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Pelvis", -1, BoneTransform.Identity, Matrix.Identity, 0),
        });
        var profile = new RetargetProfile(
            source,
            target,
            new[] { new RetargetJointMapping(source, target, "Root", 0, "Pelvis", 0, 1f) });
        var clip = AnimationAssetDataConverter.CreateAnimationClip(
            CreateClipAsset(new AnimationEventSoundAsset(SoundId, BoneName: "LeftFoot")),
            source);

        var exception = Assert.Throws<InvalidOperationException>(() => RetargetProcessor.RetargetClip(clip, profile));

        Assert.Contains("'LeftFoot'", exception.Message);
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(new[]
        {
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("LeftFoot", 0, new BoneTransform(new Vector3(0.2f, 0f, 0f), Quaternion.Identity, Vector3.One), Matrix.Identity, 1),
        });
    }

    private static AnimationClipAsset CreateClipAsset(AnimationEventSoundAsset sound)
    {
        var clipAsset = new AnimationClipAsset
        {
            Name = "Walk",
            DurationSeconds = 1f,
        };
        clipAsset.Events.Add(new AnimationEventAsset(0.25f, "Footstep") { Sound = sound });
        return clipAsset;
    }
}
