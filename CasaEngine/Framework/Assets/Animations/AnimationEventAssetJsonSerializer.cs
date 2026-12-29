using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

public static class AnimationEventAssetJsonSerializer
{
    internal const string SoundKey = "sound";
    internal const string SoundAssetIdKey = "sound_asset_id";
    internal const string VolumeKey = "volume";
    internal const string BoneKey = "bone";
    internal const string FollowKey = "follow";
    internal const string GroupKey = "group";
    internal const string SurfacesKey = "surfaces";
    internal const string SurfaceKey = "surface";

    public static AnimationEventAsset Load(JObject node)
        => Load(node, "an animation asset");

    /// <param name="node">The event as written in the file.</param>
    /// <param name="container">The asset that holds the event, as the warnings name it: "animation clip 'Walk'".</param>
    internal static AnimationEventAsset Load(JObject node, string container)
    {
        ArgumentNullException.ThrowIfNull(node);

        var eventName = node["event_name"]?.Value<string>() ?? string.Empty;
        return new AnimationEventAsset(
            node["time_seconds"]?.Value<float>() ?? 0f,
            eventName,
            node["sprite_asset_id"]?.GetGuid() ?? Guid.Empty,
            node["target_part_id"]?.Value<string>() ?? string.Empty)
        {
            Sound = LoadSound(node[SoundKey], eventName, container),
        };
    }

    private static AnimationEventSoundAsset LoadSound(JToken token, string eventName, string container)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return null;
        }

        if (token is not JObject node)
        {
            throw new FormatException($"Animation event '{eventName}': key '{SoundKey}' must be an object.");
        }

        var owner = $"sound of the event '{eventName}' of {container}";
        return new AnimationEventSoundAsset(
            ReadSoundAssetId(node[SoundAssetIdKey], eventName),
            ReadOptional(node, VolumeKey, owner, ReadNumber, 1f),
            ReadOptional(node, BoneKey, owner, ReadText, string.Empty),
            ReadOptional(node, FollowKey, owner, ReadFlag, false),
            ReadOptional(node, GroupKey, owner, ReadText, string.Empty))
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

            // An entry has these two keys and no other (ADR-0545): an unknown key would be lost at the next save.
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

    // ADR-0500: a wrong value takes its default, with a warning. An absent key is the default the writer leaves out (ADR-0444).
    private static T ReadOptional<T>(JObject node, string key, string owner, Func<JToken, T> read, T defaultValue)
        => node[key] is null or { Type: JTokenType.Null }
            ? defaultValue
            : node.ReadOptional(key, owner, read, defaultValue);

    // The conversions of JToken would read "0.5" as a number, 1 as true and 4 as a text: the type itself is checked.
    private static float ReadNumber(JToken token)
        => token.Type is JTokenType.Float or JTokenType.Integer ? token.Value<float>() : throw new FormatException("A number is expected.");

    private static bool ReadFlag(JToken token)
        => token.Type == JTokenType.Boolean ? token.Value<bool>() : throw new FormatException("True or false is expected.");

    private static string ReadText(JToken token)
        => token.Type == JTokenType.String ? token.Value<string>() ?? string.Empty : throw new FormatException("A text is expected.");
}
