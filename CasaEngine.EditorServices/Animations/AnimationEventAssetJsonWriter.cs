using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets.Animations;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class AnimationEventAssetJsonWriter
{
    public static JObject Save(AnimationEventAsset animationEvent)
    {
        var node = new JObject
        {
            ["time_seconds"] = animationEvent.TimeSeconds,
            ["event_name"] = animationEvent.EventName,
        };

        if (animationEvent.SpriteAssetId != Guid.Empty)
        {
            node["sprite_asset_id"] = animationEvent.SpriteAssetId;
        }

        if (!string.IsNullOrWhiteSpace(animationEvent.TargetPartId))
        {
            node["target_part_id"] = animationEvent.TargetPartId;
        }

        if (animationEvent.Sound != null)
        {
            node[AnimationEventAssetJsonSerializer.SoundKey] = SaveSound(animationEvent.Sound);
        }

        return node;
    }

    private static JObject SaveSound(AnimationEventSoundAsset sound)
    {
        // ADR-0444: a key at its default value is not written.
        var node = new JObject
        {
            [AnimationEventAssetJsonSerializer.SoundAssetIdKey] = sound.SoundAssetId.ToString(),
        };

        if (sound.Volume != 1f)
        {
            node[AnimationEventAssetJsonSerializer.VolumeKey] = sound.Volume;
        }

        if (!string.IsNullOrEmpty(sound.BoneName))
        {
            node[AnimationEventAssetJsonSerializer.BoneKey] = sound.BoneName;
        }

        if (sound.Follow)
        {
            node[AnimationEventAssetJsonSerializer.FollowKey] = true;
        }

        if (!string.IsNullOrEmpty(sound.Group))
        {
            node[AnimationEventAssetJsonSerializer.GroupKey] = sound.Group;
        }

        // ADR-0536: written only when not empty, in the order of the entries.
        if (sound.Surfaces is { Count: > 0 })
        {
            var surfaces = new JArray();
            for (var index = 0; index < sound.Surfaces.Count; index++)
            {
                var surface = sound.Surfaces[index];
                surfaces.Add(new JObject
                {
                    [AnimationEventAssetJsonSerializer.SurfaceKey] = surface.Surface,
                    [AnimationEventAssetJsonSerializer.SoundAssetIdKey] = surface.SoundAssetId.ToString(),
                });
            }

            node[AnimationEventAssetJsonSerializer.SurfacesKey] = surfaces;
        }

        return node;
    }
}
