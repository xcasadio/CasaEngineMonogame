using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Audio;
using Microsoft.Xna.Framework;
using NumericsVector3 = System.Numerics.Vector3;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Plays the sounds of the animation events a <see cref="SkinnedMeshComponent"/> crosses (ADR-0408). The component queues
/// the sound of each crossed event (<see cref="Enqueue"/>) and calls <see cref="Flush"/> once the pose of the update is
/// refreshed, so that a sound on a bone starts where that update put the bone.
/// <para/>
/// In one flush an event plays at most once and, within a group, only the last queued sound starts; starting a sound of a
/// group stops the voice the previous sound of that group started on this player. Followed voices are moved at each flush.
/// A sound with surfaces plays the entry of the surface tag under the entity, read once per flush, or its default sound
/// (ADR-0418, ADR-0419).
/// The buffers are sized from the clips of the runtime when the player is made, and only grow if a clip outside them plays.
/// </summary>
internal sealed class AnimationEventSoundPlayer
{
    private AnimationEventSound[] _pending;
    private int _pendingCount;

    private string[] _groupNames;
    private AudioVoiceHandle[] _groupVoices;
    private int _groupCount;

    private AudioVoiceHandle[] _followedVoices;
    private int[] _followedJoints;
    private int _followedCount;

    private AudioService _preloadedService;

    // The service that started the group and followed voices: a handle means nothing to another service.
    private AudioService _voiceService;
    private readonly AnimationEventSound[] _distinctSounds;

    public AnimationEventSoundPlayer(IReadOnlyList<AnimationClip> clips)
    {
        var distinctSounds = new List<AnimationEventSound>();
        var groupNames = new List<string>();
        for (var clipIndex = 0; clipIndex < clips.Count; clipIndex++)
        {
            var eventTrack = clips[clipIndex]?.EventTrack;
            if (eventTrack == null)
            {
                continue;
            }

            for (var eventIndex = 0; eventIndex < eventTrack.Count; eventIndex++)
            {
                var sound = eventTrack.GetKeyframe(eventIndex).Sound;
                // By reference, as Enqueue: two equal sounds of two events are two entries of the queue.
                if (sound == null || distinctSounds.Exists(known => ReferenceEquals(known, sound)))
                {
                    continue;
                }

                distinctSounds.Add(sound);
                if (!string.IsNullOrEmpty(sound.Group) && !groupNames.Exists(name => string.Equals(name, sound.Group, StringComparison.OrdinalIgnoreCase)))
                {
                    groupNames.Add(sound.Group);
                }
            }
        }

        _distinctSounds = distinctSounds.ToArray();
        _pending = new AnimationEventSound[Math.Max(1, _distinctSounds.Length)];
        _groupNames = groupNames.ToArray();
        _groupVoices = new AudioVoiceHandle[_groupNames.Length];
        _groupCount = _groupNames.Length;
        _followedVoices = new AudioVoiceHandle[Math.Max(1, _distinctSounds.Length)];
        _followedJoints = new int[_followedVoices.Length];
    }

    /// <summary>True when the clips of the runtime carry no sound: the component skips the player entirely then.</summary>
    public bool HasSounds => _distinctSounds.Length > 0;

    /// <summary>Number of sounds waiting for the next <see cref="Flush"/>.</summary>
    internal int PendingCount => _pendingCount;

    /// <summary>Number of voices moved with their bone or root.</summary>
    internal int FollowedCount => _followedCount;

    /// <summary>
    /// Queues the sound of a crossed event. A sound already queued is moved to the end; a queued sound of the same group is
    /// replaced. A null sound is ignored.
    /// </summary>
    public void Enqueue(AnimationEventSound sound)
    {
        if (sound == null)
        {
            return;
        }

        for (var index = 0; index < _pendingCount; index++)
        {
            var queued = _pending[index];
            if (ReferenceEquals(queued, sound) || IsSameGroup(queued.Group, sound.Group))
            {
                RemovePendingAt(index);
                break;
            }
        }

        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pending.Length * 2);
        }

        _pending[_pendingCount++] = sound;
    }

    /// <summary>
    /// Plays the queued sounds, then moves the followed voices. Plays nothing, and forgets the queue, without an audio
    /// service, in an editor preview world or on a component whose entity is disabled or out of a world. The service is
    /// the one of <see cref="ResolveAudioService"/>; when it changes, the voices started on the previous one are no longer
    /// stopped by a group nor followed.
    /// </summary>
    public void Flush(SkinnedMeshComponent component)
    {
        if (_pendingCount == 0 && _followedCount == 0)
        {
            return;
        }

        var owner = component.Owner;
        var world = owner?.World;
        var audioService = world == null ? null : ResolveAudioService(world);
        if (!ReferenceEquals(audioService, _voiceService))
        {
            ForgetVoices();
            _voiceService = audioService;

            // A host can give another service than the one of the game, preloaded by the component.
            Preload(audioService);
        }

        if (audioService == null || owner.IsEnabledInHierarchy == false)
        {
            ClearPending();
            StopFollowing();
            return;
        }

        if (world.ExecutionPolicy?.IsEditorPreview == true)
        {
            ClearPending();
            return;
        }

        // ADR-0419: the ground is read once per flush, and only when a queued sound depends on it.
        var surfaceRead = false;
        string surfaceTag = null;
        for (var index = 0; index < _pendingCount; index++)
        {
            var sound = _pending[index];
            if (!surfaceRead && sound.Surfaces is { Count: > 0 })
            {
                surfaceTag = EntityGroundSurface.GetSurfaceTag(owner);
                surfaceRead = true;
            }

            Play(component, world, audioService, sound, surfaceTag);
        }

        ClearPending();
        MoveFollowedVoices(component, audioService);
    }

    /// <summary>Loads the audio files of every sound of the clips once per audio service (ADR-0408).</summary>
    public void Preload(AudioService audioService)
    {
        if (audioService == null || ReferenceEquals(audioService, _preloadedService))
        {
            return;
        }

        _preloadedService = audioService;
        for (var index = 0; index < _distinctSounds.Length; index++)
        {
            var sound = _distinctSounds[index];
            if (sound.SoundAsset != null)
            {
                audioService.PreloadSound(sound.SoundAsset);
            }

            var surfaces = sound.Surfaces;
            for (var surfaceIndex = 0; surfaceIndex < (surfaces?.Count ?? 0); surfaceIndex++)
            {
                var surfaceSound = surfaces[surfaceIndex]?.SoundAsset;
                if (surfaceSound != null)
                {
                    audioService.PreloadSound(surfaceSound);
                }
            }
        }
    }

    /// <summary>
    /// The audio service the event sounds of <paramref name="world"/> play on: the one of the effect host of the world's
    /// cutscene director when a host is set, as for the sound actions of a play (a host that gives no service plays
    /// nothing), otherwise the one of the world's game.
    /// </summary>
    internal static AudioService ResolveAudioService(GameWorld world)
    {
        var host = world.CutsceneDirector?.EffectHost;
        return host != null ? host.Audio : world.Game?.AudioSystemComponent?.Service;
    }

    /// <summary>Stops moving the followed voices; they keep playing at their last position.</summary>
    public void StopFollowing()
    {
        for (var index = 0; index < _followedCount; index++)
        {
            _followedVoices[index] = AudioVoiceHandle.None;
        }

        _followedCount = 0;
    }

    /// <summary>Forgets the voices of the groups and the followed voices, without stopping them.</summary>
    private void ForgetVoices()
    {
        StopFollowing();
        for (var index = 0; index < _groupCount; index++)
        {
            _groupVoices[index] = AudioVoiceHandle.None;
        }
    }

    private void Play(SkinnedMeshComponent component, GameWorld world, AudioService audioService, AnimationEventSound sound, string surfaceTag)
    {
        var soundAsset = SelectSoundAsset(sound, surfaceTag);
        if (soundAsset == null)
        {
            return;
        }

        var joint = ResolveJoint(component, sound);
        if (sound.JointIndex >= 0 && joint < 0)
        {
            return;
        }

        if (!TryGetPosition(component, joint, out var position))
        {
            return;
        }

        var groupIndex = FindOrAddGroup(sound.Group);
        if (groupIndex >= 0 && _groupVoices[groupIndex].IsValid)
        {
            audioService.Stop(_groupVoices[groupIndex]);
            _groupVoices[groupIndex] = AudioVoiceHandle.None;
        }

        var overrides = new SoundPlaybackOverrides(volume: soundAsset.Volume * sound.Volume);
        var voice = audioService.PlaySoundAt(soundAsset, position, overrides, world);
        if (!voice.IsValid)
        {
            return;
        }

        if (groupIndex >= 0)
        {
            _groupVoices[groupIndex] = voice;
        }

        if (sound.Follow)
        {
            AddFollowedVoice(voice, joint);
        }
    }

    /// <summary>
    /// The <c>.sound</c> to play (ADR-0418): the one of the entry whose surface equals <paramref name="surfaceTag"/> without
    /// case, which may be null when it was not loaded, otherwise the default sound.
    /// </summary>
    private static SoundAsset SelectSoundAsset(AnimationEventSound sound, string surfaceTag)
    {
        var surfaces = sound.Surfaces;
        if (surfaceTag != null && surfaces != null)
        {
            for (var index = 0; index < surfaces.Count; index++)
            {
                var surface = surfaces[index];
                if (surface != null && string.Equals(surface.Surface, surfaceTag, StringComparison.OrdinalIgnoreCase))
                {
                    return surface.SoundAsset;
                }
            }
        }

        return sound.SoundAsset;
    }

    /// <summary>
    /// The joint of the sound in the skeleton of the current pose: the resolved index when it names the same bone there,
    /// otherwise the joint of that name. -1 for a sound at the root, or a bone the pose does not have.
    /// </summary>
    private static int ResolveJoint(SkinnedMeshComponent component, AnimationEventSound sound)
    {
        if (sound.JointIndex < 0)
        {
            return -1;
        }

        var skeleton = component.CurrentModelPose?.Skeleton;
        if (skeleton == null)
        {
            return -1;
        }

        if (sound.JointIndex < skeleton.Count && string.Equals(skeleton.GetJoint(sound.JointIndex).Name, sound.BoneName, StringComparison.Ordinal))
        {
            return sound.JointIndex;
        }

        return skeleton.TryGetJointIndex(sound.BoneName, out var joint) ? joint : -1;
    }

    /// <summary>
    /// World position of the origin of <paramref name="joint"/> in the current pose, placed by the world matrix of the
    /// component (ADR-0317), or of the root component of the entity for -1. False when it cannot be read.
    /// </summary>
    private static bool TryGetPosition(SkinnedMeshComponent component, int joint, out NumericsVector3 position)
    {
        if (joint < 0)
        {
            var root = component.Owner?.RootComponent;
            if (root == null)
            {
                position = default;
                return false;
            }

            position = AudioScenePose.GetWorldPosition(root);
            return true;
        }

        var pose = component.CurrentModelPose;
        if (pose == null || joint >= pose.Skeleton.Count)
        {
            position = default;
            return false;
        }

        position = AudioScenePose.GetJointWorldPosition(pose, joint, component.WorldMatrixWithScale);
        return true;
    }

    private void MoveFollowedVoices(SkinnedMeshComponent component, AudioService audioService)
    {
        var index = 0;
        while (index < _followedCount)
        {
            var voice = _followedVoices[index];
            if (audioService.IsAlive(voice) && TryGetPosition(component, _followedJoints[index], out var position))
            {
                audioService.SetVoicePosition(voice, position);
                index++;
                continue;
            }

            // The voice ended, or its bone or root can no longer be read: it is no longer followed.
            _followedCount--;
            _followedVoices[index] = _followedVoices[_followedCount];
            _followedJoints[index] = _followedJoints[_followedCount];
            _followedVoices[_followedCount] = AudioVoiceHandle.None;
        }
    }

    private void AddFollowedVoice(AudioVoiceHandle voice, int joint)
    {
        if (_followedCount == _followedVoices.Length)
        {
            Array.Resize(ref _followedVoices, _followedVoices.Length * 2);
            Array.Resize(ref _followedJoints, _followedJoints.Length * 2);
        }

        _followedVoices[_followedCount] = voice;
        _followedJoints[_followedCount] = joint;
        _followedCount++;
    }

    private int FindOrAddGroup(string group)
    {
        if (string.IsNullOrEmpty(group))
        {
            return -1;
        }

        for (var index = 0; index < _groupCount; index++)
        {
            if (string.Equals(_groupNames[index], group, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        // A group of a clip the player was not made from: kept from now on.
        if (_groupCount == _groupNames.Length)
        {
            Array.Resize(ref _groupNames, Math.Max(1, _groupNames.Length * 2));
            Array.Resize(ref _groupVoices, _groupNames.Length);
        }

        _groupNames[_groupCount] = group;
        _groupVoices[_groupCount] = AudioVoiceHandle.None;
        return _groupCount++;
    }

    private static bool IsSameGroup(string left, string right)
        => !string.IsNullOrEmpty(left) && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private void RemovePendingAt(int index)
    {
        _pendingCount--;
        for (var shiftIndex = index; shiftIndex < _pendingCount; shiftIndex++)
        {
            _pending[shiftIndex] = _pending[shiftIndex + 1];
        }

        _pending[_pendingCount] = null;
    }

    private void ClearPending()
    {
        for (var index = 0; index < _pendingCount; index++)
        {
            _pending[index] = null;
        }

        _pendingCount = 0;
    }
}
