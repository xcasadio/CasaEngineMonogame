using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Audio;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Assets.Animations;

public static class AnimationAssetDataConverter
{
    public static SkeletonAsset CreateSkeletonAsset(SkeletonDefinition skeletonDefinition)
    {
        ArgumentNullException.ThrowIfNull(skeletonDefinition);

        var skeletonAsset = new SkeletonAsset();
        for (var jointIndex = 0; jointIndex < skeletonDefinition.Count; jointIndex++)
        {
            var joint = skeletonDefinition.GetJoint(jointIndex);
            skeletonAsset.Joints.Add(new SkeletonJointAsset
            {
                Name = joint.Name,
                ParentIndex = joint.ParentIndex,
                LocalBindTransform = joint.LocalBindTransform,
                InverseBindMatrix = joint.InverseBindMatrix,
                SkinPaletteIndex = joint.SkinPaletteIndex,
                IsDeclaredAttachPoint = joint.IsDeclaredAttachPoint,
            });
        }

        return skeletonAsset;
    }

    public static AnimationClipAsset CreateAnimationClipAsset(AnimationClip animationClip, Guid skeletonAssetId)
    {
        ArgumentNullException.ThrowIfNull(animationClip);

        var animationClipAsset = new AnimationClipAsset
        {
            SkeletonAssetId = skeletonAssetId,
            DurationSeconds = animationClip.DurationSeconds,
            LoopPeriodSeconds = animationClip.LoopPeriodSeconds > animationClip.DurationSeconds ? animationClip.LoopPeriodSeconds : 0f,
        };

        for (var jointIndex = 0; jointIndex < animationClip.Skeleton.Count; jointIndex++)
        {
            if (!animationClip.TryGetJointTrack(jointIndex, out var jointTrack) || jointTrack == null)
            {
                continue;
            }

            var jointTrackAsset = new AnimationJointTrackAsset
            {
                JointName = animationClip.Skeleton.GetJoint(jointIndex).Name,
            };

            CopyVector3Track(jointTrack.TranslationTrack, jointTrackAsset.TranslationKeyframes);
            CopyQuaternionTrack(jointTrack.RotationTrack, jointTrackAsset.RotationKeyframes);
            CopyVector3Track(jointTrack.ScaleTrack, jointTrackAsset.ScaleKeyframes);
            jointTrackAsset.TranslationInterpolation = jointTrack.TranslationTrack?.InterpolationMode ?? AnimationInterpolationMode.Linear;
            jointTrackAsset.RotationInterpolation = jointTrack.RotationTrack?.InterpolationMode ?? AnimationInterpolationMode.Linear;
            jointTrackAsset.ScaleInterpolation = jointTrack.ScaleTrack?.InterpolationMode ?? AnimationInterpolationMode.Linear;
            animationClipAsset.JointTracks.Add(jointTrackAsset);
        }

        if (animationClip.EventTrack != null)
        {
            for (var eventIndex = 0; eventIndex < animationClip.EventTrack.Count; eventIndex++)
            {
                var keyframe = animationClip.EventTrack.GetKeyframe(eventIndex);
                animationClipAsset.Events.Add(new AnimationEventAsset(keyframe.TimeSeconds, keyframe.EventName)
                {
                    Sound = CreateEventSoundAsset(keyframe.Sound),
                });
            }
        }

        return animationClipAsset;
    }

    public static SkeletonDefinition CreateSkeletonDefinition(SkeletonAsset skeletonAsset)
    {
        ArgumentNullException.ThrowIfNull(skeletonAsset);

        var joints = new SkeletonJointDefinition[skeletonAsset.Joints.Count];
        for (var jointIndex = 0; jointIndex < skeletonAsset.Joints.Count; jointIndex++)
        {
            var joint = skeletonAsset.Joints[jointIndex];
            joints[jointIndex] = new SkeletonJointDefinition(
                joint.Name,
                joint.ParentIndex,
                joint.LocalBindTransform,
                joint.InverseBindMatrix,
                joint.SkinPaletteIndex)
            {
                IsDeclaredAttachPoint = joint.IsDeclaredAttachPoint,
            };
        }

        return new SkeletonDefinition(joints);
    }

    public static AnimationClip CreateAnimationClip(AnimationClipAsset animationClipAsset, SkeletonDefinition skeletonDefinition)
        => CreateAnimationClip(animationClipAsset, skeletonDefinition, null);

    /// <summary>
    /// Builds the runtime clip of <paramref name="animationClipAsset"/>. The <c>sound</c> of each event is validated
    /// (ADR-0408: a valid <c>sound_asset_id</c>, a finite volume of zero or more, a bone of the skeleton) and
    /// <paramref name="soundAssetResolver"/>, when given, provides its loaded <see cref="SoundAsset"/> (null when it
    /// could not be loaded).
    /// </summary>
    /// <exception cref="InvalidOperationException">A joint track or an event sound is invalid; the message names
    /// the clip, the event and the key.</exception>
    public static AnimationClip CreateAnimationClip(
        AnimationClipAsset animationClipAsset,
        SkeletonDefinition skeletonDefinition,
        Func<Guid, SoundAsset> soundAssetResolver)
    {
        ArgumentNullException.ThrowIfNull(animationClipAsset);
        ArgumentNullException.ThrowIfNull(skeletonDefinition);

        var jointTracks = new List<JointAnimationTrack>(animationClipAsset.JointTracks.Count);
        for (var trackIndex = 0; trackIndex < animationClipAsset.JointTracks.Count; trackIndex++)
        {
            var trackAsset = animationClipAsset.JointTracks[trackIndex];
            if (!skeletonDefinition.TryGetJointIndex(trackAsset.JointName, out var jointIndex))
            {
                throw new InvalidOperationException($"Animation clip '{animationClipAsset.Name}' references unknown joint '{trackAsset.JointName}'.");
            }

            var translationTrack = CreateVector3Track(trackAsset.TranslationKeyframes, trackAsset.TranslationInterpolation);
            var rotationTrack = CreateQuaternionTrack(trackAsset.RotationKeyframes, trackAsset.RotationInterpolation);
            var scaleTrack = CreateVector3Track(trackAsset.ScaleKeyframes, trackAsset.ScaleInterpolation);

            if (translationTrack == null && rotationTrack == null && scaleTrack == null)
            {
                continue;
            }

            jointTracks.Add(new JointAnimationTrack(jointIndex, translationTrack, rotationTrack, scaleTrack));
        }

        var clipName = string.IsNullOrWhiteSpace(animationClipAsset.Name)
            ? "AnimationClip"
            : animationClipAsset.Name;

        AnimationEventTrack eventTrack = null;
        if (animationClipAsset.Events.Count > 0)
        {
            var eventKeyframes = new AnimationEventKeyframe[animationClipAsset.Events.Count];
            for (var eventIndex = 0; eventIndex < animationClipAsset.Events.Count; eventIndex++)
            {
                var animationEvent = animationClipAsset.Events[eventIndex];
                eventKeyframes[eventIndex] = CreateEventKeyframe(animationEvent, skeletonDefinition, clipName, soundAssetResolver);
            }

            eventTrack = new AnimationEventTrack(eventKeyframes);
        }

        return new AnimationClip(clipName, skeletonDefinition, jointTracks, animationClipAsset.DurationSeconds, eventTrack, animationClipAsset.LoopPeriodSeconds);
    }

    /// <summary>
    /// Builds the runtime keyframe of a file event, its <c>sound</c> validated against <paramref name="skeletonDefinition"/>
    /// (ADR-0408). Shared by the clips of a <c>.skeletonAnim</c> and the <c>animation_events</c> of a <c>.model</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The sound is invalid; the message names the clip, the event and the key.</exception>
    public static AnimationEventKeyframe CreateEventKeyframe(
        AnimationEventAsset animationEvent,
        SkeletonDefinition skeletonDefinition,
        string clipName,
        Func<Guid, SoundAsset> soundAssetResolver = null)
    {
        ArgumentNullException.ThrowIfNull(skeletonDefinition);

        return new AnimationEventKeyframe(animationEvent.TimeSeconds, animationEvent.EventName)
        {
            Sound = CreateEventSound(animationEvent, skeletonDefinition, clipName, soundAssetResolver),
        };
    }

    private static AnimationEventSound CreateEventSound(
        AnimationEventAsset animationEvent,
        SkeletonDefinition skeletonDefinition,
        string clipName,
        Func<Guid, SoundAsset> soundAssetResolver)
    {
        var soundAsset = animationEvent.Sound;
        if (soundAsset == null)
        {
            return null;
        }

        if (soundAsset.SoundAssetId == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.sound_asset_id' is missing or empty.");
        }

        if (!float.IsFinite(soundAsset.Volume) || soundAsset.Volume < 0f)
        {
            throw new InvalidOperationException(
                $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.volume' is {soundAsset.Volume}, it must be a finite number of zero or more.");
        }

        var jointIndex = -1;
        var boneName = soundAsset.BoneName ?? string.Empty;
        if (boneName.Length > 0 && !skeletonDefinition.TryGetJointIndex(boneName, out jointIndex))
        {
            throw new InvalidOperationException(
                $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.bone' references unknown joint '{boneName}'.");
        }

        return new AnimationEventSound(soundAsset.SoundAssetId, soundAsset.Volume, boneName, soundAsset.Follow, soundAsset.Group ?? string.Empty)
        {
            JointIndex = jointIndex,
            SoundAsset = soundAssetResolver?.Invoke(soundAsset.SoundAssetId),
            Surfaces = CreateSurfaceSounds(animationEvent, soundAsset.Surfaces, clipName, soundAssetResolver),
        };
    }

    /// <summary>
    /// Validates and converts the <c>surfaces</c> of an event sound (ADR-0418): a surface that is not blank, a
    /// <c>sound_asset_id</c> that is not empty, no two surfaces equal without case.
    /// </summary>
    private static IReadOnlyList<AnimationEventSurfaceSound> CreateSurfaceSounds(
        AnimationEventAsset animationEvent,
        IReadOnlyList<AnimationEventSurfaceSoundAsset> surfaceAssets,
        string clipName,
        Func<Guid, SoundAsset> soundAssetResolver)
    {
        if (surfaceAssets == null || surfaceAssets.Count == 0)
        {
            return Array.Empty<AnimationEventSurfaceSound>();
        }

        var surfaces = new AnimationEventSurfaceSound[surfaceAssets.Count];
        for (var index = 0; index < surfaceAssets.Count; index++)
        {
            var surfaceAsset = surfaceAssets[index];
            if (string.IsNullOrWhiteSpace(surfaceAsset?.Surface))
            {
                throw new InvalidOperationException(
                    $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.surfaces[{index}].surface' is empty.");
            }

            if (surfaceAsset.SoundAssetId == Guid.Empty)
            {
                throw new InvalidOperationException(
                    $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.surfaces[{index}].sound_asset_id' is missing or empty.");
            }

            for (var previous = 0; previous < index; previous++)
            {
                if (string.Equals(surfaces[previous].Surface, surfaceAsset.Surface, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'sound.surfaces' lists the surface '{surfaceAsset.Surface}' twice (surfaces are compared without case).");
                }
            }

            surfaces[index] = new AnimationEventSurfaceSound(surfaceAsset.Surface, surfaceAsset.SoundAssetId)
            {
                SoundAsset = soundAssetResolver?.Invoke(surfaceAsset.SoundAssetId),
            };
        }

        return surfaces;
    }

    private static AnimationEventSoundAsset CreateEventSoundAsset(AnimationEventSound sound)
    {
        if (sound == null)
        {
            return null;
        }

        var surfaces = Array.Empty<AnimationEventSurfaceSoundAsset>();
        if (sound.Surfaces is { Count: > 0 })
        {
            surfaces = new AnimationEventSurfaceSoundAsset[sound.Surfaces.Count];
            for (var index = 0; index < surfaces.Length; index++)
            {
                surfaces[index] = new AnimationEventSurfaceSoundAsset(sound.Surfaces[index].Surface, sound.Surfaces[index].SoundAssetId);
            }
        }

        return new AnimationEventSoundAsset(sound.SoundAssetId, sound.Volume, sound.BoneName, sound.Follow, sound.Group)
        {
            Surfaces = surfaces,
        };
    }

    private static void CopyVector3Track(Vector3AnimationTrack sourceTrack, List<Vector3AnimationKeyframeAsset> destinationKeyframes)
    {
        destinationKeyframes.Clear();
        if (sourceTrack == null)
        {
            return;
        }

        for (var keyframeIndex = 0; keyframeIndex < sourceTrack.KeyframeCount; keyframeIndex++)
        {
            var keyframe = sourceTrack.GetKeyframe(keyframeIndex);
            destinationKeyframes.Add(new Vector3AnimationKeyframeAsset(keyframe.TimeSeconds, keyframe.Value));
        }
    }

    private static void CopyQuaternionTrack(QuaternionAnimationTrack sourceTrack, List<QuaternionAnimationKeyframeAsset> destinationKeyframes)
    {
        destinationKeyframes.Clear();
        if (sourceTrack == null)
        {
            return;
        }

        for (var keyframeIndex = 0; keyframeIndex < sourceTrack.KeyframeCount; keyframeIndex++)
        {
            var keyframe = sourceTrack.GetKeyframe(keyframeIndex);
            destinationKeyframes.Add(new QuaternionAnimationKeyframeAsset(keyframe.TimeSeconds, keyframe.Value));
        }
    }

    private static Vector3AnimationTrack CreateVector3Track(IReadOnlyList<Vector3AnimationKeyframeAsset> keyframes, AnimationInterpolationMode interpolationMode)
    {
        if (keyframes.Count == 0)
        {
            return null;
        }

        var runtimeKeyframes = new AnimationKeyframe<Vector3>[keyframes.Count];
        for (var keyframeIndex = 0; keyframeIndex < keyframes.Count; keyframeIndex++)
        {
            var keyframe = keyframes[keyframeIndex];
            runtimeKeyframes[keyframeIndex] = new AnimationKeyframe<Vector3>(keyframe.TimeSeconds, keyframe.Value);
        }

        return new Vector3AnimationTrack(runtimeKeyframes, interpolationMode);
    }

    private static QuaternionAnimationTrack CreateQuaternionTrack(IReadOnlyList<QuaternionAnimationKeyframeAsset> keyframes, AnimationInterpolationMode interpolationMode)
    {
        if (keyframes.Count == 0)
        {
            return null;
        }

        var runtimeKeyframes = new AnimationKeyframe<Quaternion>[keyframes.Count];
        for (var keyframeIndex = 0; keyframeIndex < keyframes.Count; keyframeIndex++)
        {
            var keyframe = keyframes[keyframeIndex];
            runtimeKeyframes[keyframeIndex] = new AnimationKeyframe<Quaternion>(keyframe.TimeSeconds, keyframe.Value);
        }

        return new QuaternionAnimationTrack(runtimeKeyframes, interpolationMode);
    }
}