using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

public sealed class AnimationClipAsset : ObjectBase
{
    public Guid SkeletonAssetId { get; set; } = Guid.Empty;

    public float DurationSeconds { get; set; }

    /// <summary>Loop cycle length; 0 (default, and when absent from older assets) means <see cref="DurationSeconds"/>.</summary>
    public float LoopPeriodSeconds { get; set; }

    public List<AnimationJointTrackAsset> JointTracks { get; } = new();

    public List<AnimationEventAsset> Events { get; } = new();

    public override void Load(JObject element)
    {
        base.Load(element);
        AnimationClipAssetJsonSerializer.Load(this, element);
    }
}

public sealed class AnimationJointTrackAsset
{
    public string JointName { get; set; } = string.Empty;

    public List<Vector3AnimationKeyframeAsset> TranslationKeyframes { get; } = new();

    public List<QuaternionAnimationKeyframeAsset> RotationKeyframes { get; } = new();

    public List<Vector3AnimationKeyframeAsset> ScaleKeyframes { get; } = new();

    /// <summary>How the translation keyframes are interpolated; not written to the file, and read back as linear when absent, for <see cref="AnimationInterpolationMode.Linear"/>.</summary>
    public AnimationInterpolationMode TranslationInterpolation { get; set; } = AnimationInterpolationMode.Linear;

    /// <summary>How the rotation keyframes are interpolated; see <see cref="TranslationInterpolation"/>.</summary>
    public AnimationInterpolationMode RotationInterpolation { get; set; } = AnimationInterpolationMode.Linear;

    /// <summary>How the scale keyframes are interpolated; see <see cref="TranslationInterpolation"/>.</summary>
    public AnimationInterpolationMode ScaleInterpolation { get; set; } = AnimationInterpolationMode.Linear;
}

public readonly record struct Vector3AnimationKeyframeAsset(float TimeSeconds, Vector3 Value);

public readonly record struct QuaternionAnimationKeyframeAsset(float TimeSeconds, Quaternion Value);

public readonly record struct AnimationEventAsset(float TimeSeconds, string EventName, Guid SpriteAssetId = default, string TargetPartId = "")
{
    /// <summary>Optional <c>sound</c> object of the event (ADR-0408); null for an event without sound.</summary>
    public AnimationEventSoundAsset Sound { get; init; }
}

/// <summary>
/// <c>sound</c> object of an animation event, as written in the file (ADR-0408): keys <c>sound_asset_id</c>,
/// <c>volume</c>, <c>bone</c>, <c>follow</c>, <c>group</c> and <c>surfaces</c> (ADR-0418). Validated when a skeletal clip
/// is built from it.
/// </summary>
public sealed record AnimationEventSoundAsset(
    Guid SoundAssetId,
    float Volume = 1f,
    string BoneName = "",
    bool Follow = false,
    string Group = "")
{
    /// <summary>
    /// Entries of the <c>surfaces</c> key (ADR-0418), in the order of the file: the sound played instead of
    /// <see cref="SoundAssetId"/> on a ground of that surface tag. Empty by default; never null.
    /// </summary>
    public IReadOnlyList<AnimationEventSurfaceSoundAsset> Surfaces { get; init; } = Array.Empty<AnimationEventSurfaceSoundAsset>();

    /// <summary>Equal when every key is equal, the <see cref="Surfaces"/> compared entry by entry.</summary>
    public bool Equals(AnimationEventSoundAsset other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null
            || SoundAssetId != other.SoundAssetId
            || !Volume.Equals(other.Volume)
            || !string.Equals(BoneName, other.BoneName, StringComparison.Ordinal)
            || Follow != other.Follow
            || !string.Equals(Group, other.Group, StringComparison.Ordinal))
        {
            return false;
        }

        var surfaces = Surfaces ?? Array.Empty<AnimationEventSurfaceSoundAsset>();
        var otherSurfaces = other.Surfaces ?? Array.Empty<AnimationEventSurfaceSoundAsset>();
        if (surfaces.Count != otherSurfaces.Count)
        {
            return false;
        }

        for (var index = 0; index < surfaces.Count; index++)
        {
            if (!Equals(surfaces[index], otherSurfaces[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
        => HashCode.Combine(SoundAssetId, Volume, BoneName, Follow, Group, Surfaces?.Count ?? 0);
}

/// <summary>
/// One entry of the <c>surfaces</c> of an event sound, as written in the file (ADR-0418): keys <c>surface</c> (a surface tag
/// of the ground) and <c>sound_asset_id</c> (the <c>.sound</c> played on that surface).
/// </summary>
public sealed record AnimationEventSurfaceSoundAsset(string Surface, Guid SoundAssetId);

public static class AnimationClipAssetJsonSerializer
{
    private const string TranslationInterpolationKey = "translation_interpolation";
    private const string RotationInterpolationKey = "rotation_interpolation";
    private const string ScaleInterpolationKey = "scale_interpolation";
    private const string StepInterpolationValue = "step";
    private const string LinearInterpolationValue = "linear";

    public static void Save(AnimationClipAsset animationClipAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(animationClipAsset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = animationClipAsset.Id.ToString();
        node["name"] = animationClipAsset.Name;
        node["skeleton_asset_id"] = animationClipAsset.SkeletonAssetId.ToString();
        node["duration_seconds"] = animationClipAsset.DurationSeconds;
        if (animationClipAsset.LoopPeriodSeconds > 0f)
        {
            node["loop_period_seconds"] = animationClipAsset.LoopPeriodSeconds;
        }

        var jointTracksNode = new JArray();
        for (var index = 0; index < animationClipAsset.JointTracks.Count; index++)
        {
            jointTracksNode.Add(SaveJointTrack(animationClipAsset.JointTracks[index]));
        }

        node["joint_tracks"] = jointTracksNode;

        var eventsNode = new JArray();
        for (var index = 0; index < animationClipAsset.Events.Count; index++)
        {
            eventsNode.Add(SaveEvent(animationClipAsset.Events[index]));
        }

        node["events"] = eventsNode;
    }

    public static void Load(AnimationClipAsset animationClipAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(animationClipAsset);
        ArgumentNullException.ThrowIfNull(node);

        animationClipAsset.SkeletonAssetId = node["skeleton_asset_id"]?.GetGuid() ?? Guid.Empty;
        animationClipAsset.DurationSeconds = node["duration_seconds"]?.Value<float>() ?? 0f;
        animationClipAsset.LoopPeriodSeconds = node["loop_period_seconds"]?.Value<float>() ?? 0f;

        animationClipAsset.JointTracks.Clear();
        if (node["joint_tracks"] is JArray jointTracksNode)
        {
            for (var index = 0; index < jointTracksNode.Count; index++)
            {
                if (jointTracksNode[index] is JObject jointTrackNode)
                {
                    animationClipAsset.JointTracks.Add(LoadJointTrack(jointTrackNode, animationClipAsset.Name));
                }
            }
        }

        animationClipAsset.Events.Clear();
        if (node["events"] is JArray eventsNode)
        {
            for (var index = 0; index < eventsNode.Count; index++)
            {
                if (eventsNode[index] is JObject eventNode)
                {
                    animationClipAsset.Events.Add(LoadEvent(eventNode, animationClipAsset.Name));
                }
            }
        }
    }

    private static JObject SaveJointTrack(AnimationJointTrackAsset track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var node = new JObject
        {
            ["joint_name"] = track.JointName,
            ["translation_keyframes"] = SaveVector3Keyframes(track.TranslationKeyframes),
            ["rotation_keyframes"] = SaveQuaternionKeyframes(track.RotationKeyframes),
            ["scale_keyframes"] = SaveVector3Keyframes(track.ScaleKeyframes),
        };

        SaveInterpolation(node, TranslationInterpolationKey, track.TranslationInterpolation);
        SaveInterpolation(node, RotationInterpolationKey, track.RotationInterpolation);
        SaveInterpolation(node, ScaleInterpolationKey, track.ScaleInterpolation);
        return node;
    }

    private static void SaveInterpolation(JObject node, string key, AnimationInterpolationMode interpolationMode)
    {
        if (interpolationMode == AnimationInterpolationMode.Step)
        {
            node[key] = StepInterpolationValue;
        }
    }

    /// <summary>
    /// Reads an optional interpolation key: absent or "linear" gives linear, "step" gives step. Any other
    /// value logs a warning naming the clip, the joint and the channel, and is played linearly.
    /// </summary>
    private static AnimationInterpolationMode LoadInterpolation(JObject node, string key, string clipName, string jointName, string channelName)
    {
        var value = node[key]?.Value<string>();
        if (string.IsNullOrEmpty(value) || string.Equals(value, LinearInterpolationValue, StringComparison.OrdinalIgnoreCase))
        {
            return AnimationInterpolationMode.Linear;
        }

        if (string.Equals(value, StepInterpolationValue, StringComparison.OrdinalIgnoreCase))
        {
            return AnimationInterpolationMode.Step;
        }

        Logs.WriteWarning($"Animation clip '{clipName}' joint '{jointName}' {channelName} channel has an unknown interpolation '{value}' (expected 'step' or 'linear'); it is played with linear interpolation.");
        return AnimationInterpolationMode.Linear;
    }

    private static AnimationJointTrackAsset LoadJointTrack(JObject node, string clipName)
    {
        ArgumentNullException.ThrowIfNull(node);

        var track = new AnimationJointTrackAsset
        {
            JointName = node["joint_name"]?.Value<string>() ?? string.Empty,
        };

        LoadVector3Keyframes(node["translation_keyframes"] as JArray, track.TranslationKeyframes);
        LoadQuaternionKeyframes(node["rotation_keyframes"] as JArray, track.RotationKeyframes);
        LoadVector3Keyframes(node["scale_keyframes"] as JArray, track.ScaleKeyframes);
        track.TranslationInterpolation = LoadInterpolation(node, TranslationInterpolationKey, clipName, track.JointName, "translation");
        track.RotationInterpolation = LoadInterpolation(node, RotationInterpolationKey, clipName, track.JointName, "rotation");
        track.ScaleInterpolation = LoadInterpolation(node, ScaleInterpolationKey, clipName, track.JointName, "scale");
        return track;
    }

    private static JArray SaveVector3Keyframes(IReadOnlyList<Vector3AnimationKeyframeAsset> keyframes)
    {
        var keyframesNode = new JArray();
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = AnimationAuthoringJsonSerialization.SaveVector3(keyframe.Value),
            });
        }

        return keyframesNode;
    }

    private static void LoadVector3Keyframes(JArray keyframesNode, List<Vector3AnimationKeyframeAsset> keyframes)
    {
        keyframes.Clear();
        if (keyframesNode is null)
        {
            return;
        }

        for (var index = 0; index < keyframesNode.Count; index++)
        {
            if (keyframesNode[index] is not JObject keyframeNode)
            {
                continue;
            }

            var value = keyframeNode["value"] is { } valueToken
                ? valueToken.GetVector3()
                : Vector3.Zero;
            keyframes.Add(new Vector3AnimationKeyframeAsset(
                keyframeNode["time_seconds"]?.Value<float>() ?? 0f,
                value));
        }
    }

    private static JArray SaveQuaternionKeyframes(IReadOnlyList<QuaternionAnimationKeyframeAsset> keyframes)
    {
        var keyframesNode = new JArray();
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = AnimationAuthoringJsonSerialization.SaveQuaternion(keyframe.Value),
            });
        }

        return keyframesNode;
    }

    private static void LoadQuaternionKeyframes(JArray keyframesNode, List<QuaternionAnimationKeyframeAsset> keyframes)
    {
        keyframes.Clear();
        if (keyframesNode is null)
        {
            return;
        }

        for (var index = 0; index < keyframesNode.Count; index++)
        {
            if (keyframesNode[index] is not JObject keyframeNode)
            {
                continue;
            }

            var value = keyframeNode["value"] is { } valueToken
                ? valueToken.GetQuaternion()
                : Quaternion.Identity;
            keyframes.Add(new QuaternionAnimationKeyframeAsset(
                keyframeNode["time_seconds"]?.Value<float>() ?? 0f,
                value));
        }
    }

    private static JObject SaveEvent(AnimationEventAsset animationEvent)
    {
        return AnimationEventAssetJsonSerializer.Save(animationEvent);
    }

    private static AnimationEventAsset LoadEvent(JObject node, string clipName)
    {
        try
        {
            return AnimationEventAssetJsonSerializer.Load(node);
        }
        catch (FormatException exception)
        {
            throw new FormatException($"Animation clip '{clipName}': {exception.Message}", exception);
        }
    }
}