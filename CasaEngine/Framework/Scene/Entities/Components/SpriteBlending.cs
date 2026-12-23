using CasaEngine.Framework.Rendering.Depth;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>Reads the blend keys that the sprite components share.</summary>
internal static class SpriteBlending
{
    /// <summary>Reads the 'blend_mode' key of a sprite component; <see cref="SpriteBlendMode.Opaque"/> without it.</summary>
    /// <exception cref="InvalidDataException">The value is not the exact name of a mode.</exception>
    public static SpriteBlendMode ReadBlendMode(JObject element, string componentName)
    {
        if (!element.TryGetValue("blend_mode", out var token))
        {
            return SpriteBlendMode.Opaque;
        }

        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            foreach (var candidate in Enum.GetValues<SpriteBlendMode>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidDataException(
            $"{componentName}: invalid 'blend_mode' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected one of {string.Join(", ", Enum.GetNames<SpriteBlendMode>())}.");
    }

    /// <summary>Reads the 'translucent' key of a sprite component; false without it.</summary>
    /// <exception cref="InvalidDataException">The value is not a boolean.</exception>
    public static bool ReadTranslucent(JObject element, string componentName)
    {
        if (!element.TryGetValue("translucent", out var token))
        {
            return false;
        }

        if (token.Type == JTokenType.Boolean)
        {
            return token.Value<bool>();
        }

        throw new InvalidDataException(
            $"{componentName}: invalid 'translucent' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON boolean.");
    }
}
