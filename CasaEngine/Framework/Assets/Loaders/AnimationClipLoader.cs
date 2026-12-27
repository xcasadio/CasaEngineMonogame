using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Loaders;

public sealed class AnimationClipLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.SkeletonAnimation, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        try
        {
            var jsonDocument = JsonHelper.ParseObject(File.ReadAllText(fileName));
            var animationClipAsset = new AnimationClipAsset { FileName = fileName };
            animationClipAsset.Load(jsonDocument);

            if (animationClipAsset.SkeletonAssetId == Guid.Empty)
            {
                throw new InvalidOperationException($"Animation clip asset '{fileName}' has no skeleton reference.");
            }

            // ADR-0037: the clip keeps its skeleton, so it holds it and gives it back when it is freed.
            var skeletonHold = assetContentManager.Acquire<SkeletonDefinition>(animationClipAsset.SkeletonAssetId);
            // ADR-0444: and the .sound assets its events play, so that crossing an event loads nothing.
            var soundHolds = AcquireEventSounds(animationClipAsset, fileName, assetContentManager);
            try
            {
                var animationClip = AnimationAssetDataConverter.CreateAnimationClip(
                    animationClipAsset,
                    skeletonHold.Asset,
                    soundAssetId => soundHolds.TryGetValue(soundAssetId, out var soundHold) ? soundHold.Asset : null);
                animationClip.HoldSkeleton(skeletonHold);
                if (soundHolds.Count > 0)
                {
                    animationClip.HoldEventSounds(soundHolds.Values.ToArray());
                }

                return animationClip;
            }
            catch
            {
                skeletonHold.Dispose();
                foreach (var soundHold in soundHolds.Values)
                {
                    soundHold.Dispose();
                }

                throw;
            }
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"[AnimationClipLoader] Cannot load animation clip asset '{fileName}'", exception));
            return null;
        }
    }

    /// <summary>
    /// Acquires each distinct <c>.sound</c> the events of the clip cite, the default sound and the sounds of the
    /// <c>surfaces</c> (ADR-0545). A sound that cannot be loaded is logged once here and left out: its events stay
    /// signalled and play nothing (ADR-0444).
    /// </summary>
    private static Dictionary<Guid, AssetHandle<SoundAsset>> AcquireEventSounds(
        AnimationClipAsset animationClipAsset,
        string fileName,
        AssetContentManager assetContentManager)
    {
        var soundHolds = new Dictionary<Guid, AssetHandle<SoundAsset>>();
        var failedSoundIds = new HashSet<Guid>();
        for (var eventIndex = 0; eventIndex < animationClipAsset.Events.Count; eventIndex++)
        {
            var animationEvent = animationClipAsset.Events[eventIndex];
            var sound = animationEvent.Sound;
            if (sound == null)
            {
                continue;
            }

            AcquireEventSound(sound.SoundAssetId, animationEvent.EventName, fileName, assetContentManager, soundHolds, failedSoundIds);
            var surfaces = sound.Surfaces;
            for (var surfaceIndex = 0; surfaceIndex < (surfaces?.Count ?? 0); surfaceIndex++)
            {
                AcquireEventSound(surfaces[surfaceIndex]?.SoundAssetId ?? Guid.Empty, animationEvent.EventName, fileName, assetContentManager, soundHolds, failedSoundIds);
            }
        }

        return soundHolds;
    }

    private static void AcquireEventSound(
        Guid soundAssetId,
        string eventName,
        string fileName,
        AssetContentManager assetContentManager,
        Dictionary<Guid, AssetHandle<SoundAsset>> soundHolds,
        HashSet<Guid> failedSoundIds)
    {
        if (soundAssetId == Guid.Empty || soundHolds.ContainsKey(soundAssetId) || failedSoundIds.Contains(soundAssetId))
        {
            return;
        }

        try
        {
            soundHolds.Add(soundAssetId, assetContentManager.Acquire<SoundAsset>(soundAssetId));
        }
        catch (Exception exception)
        {
            failedSoundIds.Add(soundAssetId);
            Logs.WriteError(
                $"[AnimationClipLoader] Animation clip '{fileName}', event '{eventName}': cannot load sound asset '{soundAssetId}', the event plays nothing where it would play it. {exception.Message}");
        }
    }
}
