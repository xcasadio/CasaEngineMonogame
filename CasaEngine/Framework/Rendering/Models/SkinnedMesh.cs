using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Models;

public class SkinnedMesh : ObjectBase, IDisposable
{
    private readonly List<Guid> _animationClipAssetIds = new();

    // ADR-0037: the rigged model, its skeleton and its animation clips are shared assets, held through
    // counted handles for as long as this SkinnedMesh references them. Given back in Dispose, called by
    // the asset manager when it frees this SkinnedMesh (P10). RiggedModel is freed by the collection as an
    // IAssetable once nobody holds it any more (T1.1).
    private AssetHandle<RiggedModel> _riggedModelHandle;
    private AssetHandle<SkeletonDefinition> _skeletonHandle;
    private readonly List<AssetHandle<AnimationClip>> _animationClipHandles = new();

    // ADR-0445: the events the .model adds to its clips, and the .sound assets they play, held like the clips.
    private readonly List<SkinnedMeshClipEventsAsset> _animationEvents = new();
    private readonly List<AssetHandle<SoundAsset>> _eventSoundHandles = new();

    // ADR-0492: set together, only for a model with its own clips. The geometry is shared and is never rewritten.
    private SkeletonDefinition _ownSkeletonDefinition;
    private List<AnimationClip> _ownAnimationClips;

    public RiggedModel RiggedModel { get; private set; }
    public Guid RiggedModelAssetId { get; set; } = Guid.Empty;
    public Guid SkeletonAssetId { get; private set; } = Guid.Empty;
    public Guid DefaultAnimationClipAssetId { get; private set; } = Guid.Empty;
    public IReadOnlyList<Guid> AnimationClipAssetIds => _animationClipAssetIds;

    /// <summary>The <c>animation_events</c> of the <c>.model</c>: events added to its clips by name (ADR-0445).</summary>
    public IReadOnlyList<SkinnedMeshClipEventsAsset> AnimationEvents => _animationEvents;

    /// <summary>
    /// The skeleton of this model: its own when the <c>.model</c> declares separated clips or adds events (ADR-0492),
    /// else the one of <see cref="RiggedModel"/>.
    /// </summary>
    public SkeletonDefinition SkeletonDefinition => _ownSkeletonDefinition ?? RiggedModel?.SkeletonDefinition;

    /// <summary>The clips of this model, with the same rule as <see cref="SkeletonDefinition"/>.</summary>
    public IReadOnlyList<AnimationClip> AnimationClips => _ownAnimationClips ?? RiggedModel?.AnimationClips ?? Array.Empty<AnimationClip>();

    public void Initialize(AssetContentManager assetContentManager)
    {
        if (_isInitialized)
        {
            return;
        }

        if (RiggedModelAssetId != Guid.Empty)
        {
            _riggedModelHandle = assetContentManager.Acquire<RiggedModel>(RiggedModelAssetId);
            RiggedModel = _riggedModelHandle.Asset;
        }

        ApplySeparatedAnimationAssets(assetContentManager);
        ApplyModelAnimationEvents(assetContentManager);

        _isInitialized = true;
    }

    /// <summary>
    /// Gives back the handles held on the rigged model, its skeleton and its animation clips (ADR-0037).
    /// The asset manager calls it when it frees this SkinnedMesh (<see cref="IDisposable"/>).
    /// </summary>
    public void Dispose()
    {
        _riggedModelHandle?.Dispose();
        _riggedModelHandle = null;

        _skeletonHandle?.Dispose();
        _skeletonHandle = null;

        for (var index = 0; index < _animationClipHandles.Count; index++)
        {
            _animationClipHandles[index].Dispose();
        }

        _animationClipHandles.Clear();

        for (var index = 0; index < _eventSoundHandles.Count; index++)
        {
            _eventSoundHandles[index].Dispose();
        }

        _eventSoundHandles.Clear();
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var skinnedMeshAsset = new SkinnedMeshAsset();
        skinnedMeshAsset.Load(element);

        RiggedModelAssetId = skinnedMeshAsset.GeometryAssetId;
        SkeletonAssetId = skinnedMeshAsset.SkeletonAssetId;
        DefaultAnimationClipAssetId = skinnedMeshAsset.DefaultAnimationClipAssetId;

        _animationClipAssetIds.Clear();
        for (var clipIndex = 0; clipIndex < skinnedMeshAsset.AnimationClipAssetIds.Count; clipIndex++)
        {
            _animationClipAssetIds.Add(skinnedMeshAsset.AnimationClipAssetIds[clipIndex]);
        }

        _animationEvents.Clear();
        _animationEvents.AddRange(skinnedMeshAsset.AnimationEvents);
    }

    private bool _isInitialized;

    public void SetRiggedModel(RiggedModel riggedModel)
    {
        if (!ReferenceEquals(RiggedModel, riggedModel))
        {
            _ownSkeletonDefinition = null;
            _ownAnimationClips = null;
        }

        RiggedModel = riggedModel;
    }

    private void ApplySeparatedAnimationAssets(AssetContentManager assetContentManager)
    {
        if (RiggedModel == null
            || SkeletonAssetId == Guid.Empty
            || (DefaultAnimationClipAssetId == Guid.Empty && _animationClipAssetIds.Count == 0))
        {
            return;
        }

        _skeletonHandle = assetContentManager.Acquire<SkeletonDefinition>(SkeletonAssetId);
        var skeletonDefinition = _skeletonHandle.Asset;
        var animationClips = new List<AnimationClip>();
        var loadedAnimationClipAssetIds = new List<Guid>();

        if (DefaultAnimationClipAssetId != Guid.Empty)
        {
            AddAnimationClipAsset(assetContentManager, animationClips, loadedAnimationClipAssetIds, DefaultAnimationClipAssetId);
        }

        for (var clipIndex = 0; clipIndex < _animationClipAssetIds.Count; clipIndex++)
        {
            AddAnimationClipAsset(assetContentManager, animationClips, loadedAnimationClipAssetIds, _animationClipAssetIds[clipIndex]);
        }

        if (animationClips.Count > 0)
        {
            RiggedModel.CheckRuntimeAnimationAssets(skeletonDefinition, animationClips);
            _ownSkeletonDefinition = skeletonDefinition;
            _ownAnimationClips = animationClips;
        }
    }

    /// <summary>
    /// ADR-0445: adds the <c>animation_events</c> of the model to its clips, glTF or separated, by name. The added events
    /// follow the own events of the clip at the same time. A clip name the model lacks, or an invalid event sound, is
    /// logged with the model and the clip, and the other clips still get their events. The clips that get events are
    /// copies held by this model (ADR-0492): the other models of the same geometry do not see them.
    /// </summary>
    private void ApplyModelAnimationEvents(AssetContentManager assetContentManager)
    {
        if (_animationEvents.Count == 0 || SkeletonDefinition == null)
        {
            return;
        }

        var clips = new List<AnimationClip>(AnimationClips);

        var soundAssets = new Dictionary<Guid, SoundAsset>();
        var changed = false;
        for (var entryIndex = 0; entryIndex < _animationEvents.Count; entryIndex++)
        {
            var clipEvents = _animationEvents[entryIndex];
            var clipIndex = FindClip(clips, clipEvents.ClipName);
            if (clipIndex < 0)
            {
                Logs.WriteError($"[SkinnedMesh] Model '{Name}': key 'animation_events' names clip '{clipEvents.ClipName}', which the model does not have.");
                continue;
            }

            try
            {
                var source = clips[clipIndex];
                var eventTrack = MergeEvents(source, clipEvents, id => ResolveEventSound(assetContentManager, soundAssets, id, clipEvents.ClipName));
                clips[clipIndex] = source.WithModelEvents(eventTrack);
                changed = true;
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
            {
                // ArgumentException: an empty event name or a negative time, refused by the event track.
                Logs.WriteError($"[SkinnedMesh] Model '{Name}', clip '{clipEvents.ClipName}': the events of key 'animation_events' are not added. {exception.Message}");
            }
        }

        if (changed)
        {
            _ownSkeletonDefinition = SkeletonDefinition;
            _ownAnimationClips = clips;
        }
    }

    private static int FindClip(List<AnimationClip> clips, string clipName)
    {
        for (var clipIndex = 0; clipIndex < clips.Count; clipIndex++)
        {
            if (string.Equals(clips[clipIndex].Name, clipName, StringComparison.Ordinal))
            {
                return clipIndex;
            }
        }

        return -1;
    }

    private static AnimationEventTrack MergeEvents(AnimationClip clip, SkinnedMeshClipEventsAsset clipEvents, Func<Guid, SoundAsset> soundAssetResolver)
    {
        var added = new List<AnimationEventKeyframe>(clipEvents.Events.Count);
        for (var eventIndex = 0; eventIndex < clipEvents.Events.Count; eventIndex++)
        {
            added.Add(AnimationAssetDataConverter.CreateEventKeyframe(clipEvents.Events[eventIndex], clip.Skeleton, clip.Name, soundAssetResolver));
        }

        // Stable: the added events keep their order among themselves, after the own events of the clip at the same time.
        var addedInOrder = added.OrderBy(keyframe => keyframe.TimeSeconds).ToList();
        var ownCount = clip.EventTrack?.Count ?? 0;
        var merged = new List<AnimationEventKeyframe>(ownCount + addedInOrder.Count);
        var addedIndex = 0;
        for (var ownIndex = 0; ownIndex < ownCount; ownIndex++)
        {
            var own = clip.EventTrack!.GetKeyframe(ownIndex);
            while (addedIndex < addedInOrder.Count && addedInOrder[addedIndex].TimeSeconds < own.TimeSeconds)
            {
                merged.Add(addedInOrder[addedIndex++]);
            }

            merged.Add(own);
        }

        while (addedIndex < addedInOrder.Count)
        {
            merged.Add(addedInOrder[addedIndex++]);
        }

        return new AnimationEventTrack(merged);
    }

    private SoundAsset ResolveEventSound(AssetContentManager assetContentManager, Dictionary<Guid, SoundAsset> soundAssets, Guid soundAssetId, string clipName)
    {
        if (soundAssets.TryGetValue(soundAssetId, out var soundAsset))
        {
            return soundAsset;
        }

        try
        {
            var soundHandle = assetContentManager.Acquire<SoundAsset>(soundAssetId);
            _eventSoundHandles.Add(soundHandle);
            soundAsset = soundHandle.Asset;
        }
        catch (Exception exception)
        {
            Logs.WriteError($"[SkinnedMesh] Model '{Name}', clip '{clipName}': cannot load sound asset '{soundAssetId}', the events that cite it play nothing where they would play it. {exception.Message}");
            soundAsset = null;
        }

        soundAssets[soundAssetId] = soundAsset;
        return soundAsset;
    }

    private void AddAnimationClipAsset(
        AssetContentManager assetContentManager,
        List<AnimationClip> animationClips,
        List<Guid> loadedAnimationClipAssetIds,
        Guid animationClipAssetId)
    {
        for (var clipIndex = 0; clipIndex < loadedAnimationClipAssetIds.Count; clipIndex++)
        {
            if (loadedAnimationClipAssetIds[clipIndex] == animationClipAssetId)
            {
                return;
            }
        }

        var animationClipHandle = assetContentManager.Acquire<AnimationClip>(animationClipAssetId);
        _animationClipHandles.Add(animationClipHandle);
        animationClips.Add(animationClipHandle.Asset);
        loadedAnimationClipAssetIds.Add(animationClipAssetId);
    }
}