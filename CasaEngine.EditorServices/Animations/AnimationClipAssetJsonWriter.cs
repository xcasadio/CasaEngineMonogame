using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class AnimationClipAssetJsonWriter
{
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

        SaveInterpolation(node, AnimationClipAssetJsonSerializer.TranslationInterpolationKey, track.TranslationInterpolation);
        SaveInterpolation(node, AnimationClipAssetJsonSerializer.RotationInterpolationKey, track.RotationInterpolation);
        SaveInterpolation(node, AnimationClipAssetJsonSerializer.ScaleInterpolationKey, track.ScaleInterpolation);
        return node;
    }

    private static void SaveInterpolation(JObject node, string key, AnimationInterpolationMode interpolationMode)
    {
        if (interpolationMode == AnimationInterpolationMode.Step)
        {
            node[key] = AnimationClipAssetJsonSerializer.StepInterpolationValue;
        }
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
                ["value"] = AnimationAuthoringJsonWriter.SaveVector3(keyframe.Value),
            });
        }

        return keyframesNode;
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
                ["value"] = AnimationAuthoringJsonWriter.SaveQuaternion(keyframe.Value),
            });
        }

        return keyframesNode;
    }

    private static JObject SaveEvent(AnimationEventAsset animationEvent)
    {
        return AnimationEventAssetJsonWriter.Save(animationEvent);
    }
}
