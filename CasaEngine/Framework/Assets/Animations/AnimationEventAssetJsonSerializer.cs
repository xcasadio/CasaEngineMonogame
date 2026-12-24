using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

public static class AnimationEventAssetJsonSerializer
{
    private const string SoundKey = "sound";
    private const string SoundAssetIdKey = "sound_asset_id";
    private const string VolumeKey = "volume";
    private const string BoneKey = "bone";
    private const string FollowKey = "follow";
    private const string GroupKey = "group";
    private const string SurfacesKey = "surfaces";
    private const string SurfaceKey = "surface";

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
            node[SoundKey] = SaveSound(animationEvent.Sound);
        }

        return node;
    }

    public static AnimationEventAsset Load(JObject node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var eventName = node["event_name"]?.Value<string>() ?? string.Empty;
        return new AnimationEventAsset(
            node["time_seconds"]?.Value<float>() ?? 0f,
            eventName,
            node["sprite_asset_id"]?.GetGuid() ?? Guid.Empty,
            node["target_part_id"]?.Value<string>() ?? string.Empty)
        {
            Sound = LoadSound(node[SoundKey], eventName),
        };
    }

    private static JObject SaveSound(AnimationEventSoundAsset sound)
    {
        // ADR-0408: a key at its default value is not written.
        var node = new JObject
        {
            [SoundAssetIdKey] = sound.SoundAssetId.ToString(),
        };

        if (sound.Volume != 1f)
        {
            node[VolumeKey] = sound.Volume;
        }

        if (!string.IsNullOrEmpty(sound.BoneName))
        {
            node[BoneKey] = sound.BoneName;
        }

        if (sound.Follow)
        {
            node[FollowKey] = true;
        }

        if (!string.IsNullOrEmpty(sound.Group))
        {
            node[GroupKey] = sound.Group;
        }

        // ADR-0418: written only when not empty, in the order of the entries.
        if (sound.Surfaces is { Count: > 0 })
        {
            var surfaces = new JArray();
            for (var index = 0; index < sound.Surfaces.Count; index++)
            {
                var surface = sound.Surfaces[index];
                surfaces.Add(new JObject
                {
                    [SurfaceKey] = surface.Surface,
                    [SoundAssetIdKey] = surface.SoundAssetId.ToString(),
                });
            }

            node[SurfacesKey] = surfaces;
        }

        return node;
    }

    private static AnimationEventSoundAsset LoadSound(JToken token, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token is not JObject node)
        {
            throw new FormatException($"Animation event '{eventName}': key '{SoundKey}' must be an object.");
        }

        return new AnimationEventSoundAsset(
            ReadSoundAssetId(node[SoundAssetIdKey], eventName),
            ReadVolume(node[VolumeKey], eventName),
            ReadString(node[BoneKey], BoneKey, eventName),
            ReadFollow(node[FollowKey], eventName),
            ReadString(node[GroupKey], GroupKey, eventName))
        {
            Surfaces = ReadSurfaces(node[SurfacesKey], eventName),
        };
    }

    private static IReadOnlyList<AnimationEventSurfaceSoundAsset> ReadSurfaces(JToken token, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return Array.Empty<AnimationEventSurfaceSoundAsset>();
        }

        if (token is not JArray array)
        {
            throw new FormatException($"Animation event '{eventName}': key '{SoundKey}.{SurfacesKey}' must be an array.");
        }

        if (array.Count == 0)
        {
            return Array.Empty<AnimationEventSurfaceSoundAsset>();
        }

        var surfaces = new AnimationEventSurfaceSoundAsset[array.Count];
        for (var index = 0; index < array.Count; index++)
        {
            var entryKey = $"{SoundKey}.{SurfacesKey}[{index}]";
            if (array[index] is not JObject entry)
            {
                throw new FormatException($"Animation event '{eventName}': key '{entryKey}' must be an object.");
            }

            // An entry has these two keys and no other (ADR-0418): an unknown key would be lost at the next save.
            foreach (var property in entry.Properties())
            {
                if (property.Name != SurfaceKey && property.Name != SoundAssetIdKey)
                {
                    throw new FormatException(
                        $"Animation event '{eventName}': key '{entryKey}.{property.Name}' is not a key of a surface entry; an entry has '{SurfaceKey}' and '{SoundAssetIdKey}' only.");
                }
            }

            var surfaceToken = entry[SurfaceKey];
            string surface;
            if (surfaceToken == null || surfaceToken.Type == JTokenType.Null)
            {
                surface = string.Empty;
            }
            else if (surfaceToken.Type == JTokenType.String)
            {
                surface = surfaceToken.Value<string>() ?? string.Empty;
            }
            else
            {
                throw new FormatException($"Animation event '{eventName}': key '{entryKey}.{SurfaceKey}' must be a string.");
            }

            surfaces[index] = new AnimationEventSurfaceSoundAsset(surface, ReadAssetId(entry[SoundAssetIdKey], $"{entryKey}.{SoundAssetIdKey}", eventName));
        }

        return surfaces;
    }

    private static Guid ReadSoundAssetId(JToken token, string eventName)
        => ReadAssetId(token, $"{SoundKey}.{SoundAssetIdKey}", eventName);

    private static Guid ReadAssetId(JToken token, string key, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return Guid.Empty;
        }

        if (token.Type == JTokenType.Guid)
        {
            return token.Value<Guid>();
        }

        if (token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out var soundAssetId))
        {
            return soundAssetId;
        }

        throw new FormatException($"Animation event '{eventName}': key '{key}' is not a valid asset id.");
    }

    private static float ReadVolume(JToken token, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return 1f;
        }

        if (token.Type is JTokenType.Float or JTokenType.Integer)
        {
            return token.Value<float>();
        }

        throw new FormatException($"Animation event '{eventName}': key '{SoundKey}.{VolumeKey}' must be a number.");
    }

    private static bool ReadFollow(JToken token, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return false;
        }

        if (token.Type == JTokenType.Boolean)
        {
            return token.Value<bool>();
        }

        throw new FormatException($"Animation event '{eventName}': key '{SoundKey}.{FollowKey}' must be true or false.");
    }

    private static string ReadString(JToken token, string key, string eventName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return string.Empty;
        }

        if (token.Type == JTokenType.String)
        {
            return token.Value<string>() ?? string.Empty;
        }

        throw new FormatException($"Animation event '{eventName}': key '{SoundKey}.{key}' must be a string.");
    }
}
