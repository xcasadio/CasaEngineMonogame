using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// Reads an optional block of settings value by value, at load time only. An absent key keeps the current value in
/// silence; a wrong one keeps it with a warning; one that the setting corrects is warned about (ADR-0481).
/// </summary>
internal static class SettingsBlock
{
    /// <param name="applied">The value of the setting once set, for a setting that corrects what it is given.</param>
    public static void Read<T>(JObject block, string blockName, string key, Func<JToken, T> read, Action<T> apply,
        Func<T>? applied = null)
    {
        if (block.Property(key, StringComparison.OrdinalIgnoreCase) is not { } property)
        {
            return;
        }

        T value;
        try
        {
            value = block.ReadRequired(property.Name, $"block '{blockName}'", read);
        }
        catch (InvalidDataException exception)
        {
            Logs.WriteWarning($"{exception.Message} The default value is used.");
            return;
        }

        apply(value);

        if (applied != null && applied() is var result && !EqualityComparer<T>.Default.Equals(value, result))
        {
            Logs.WriteWarning($"The block '{blockName}' has a '{key}' out of range: {value}. {result} is used.");
        }
    }

    public static void ReadEnum<TEnum>(JObject block, string blockName, string key, Action<TEnum> apply)
        where TEnum : struct, Enum
        => Read(block, blockName, key, JsonHelper.ReadDefinedEnum<TEnum>, apply);

    /// <summary>The block of <paramref name="key"/>, or null when there is none; another shape is warned about.</summary>
    public static JObject? ReadBlock(JObject parent, string parentName, string key)
    {
        if (parent.GetValue(key, StringComparison.OrdinalIgnoreCase) is not { Type: not JTokenType.Null } token)
        {
            return null;
        }

        if (token is JObject block)
        {
            return block;
        }

        Logs.WriteWarning($"The {parentName} has a wrong '{key}': a block is expected. The default settings are used.");
        return null;
    }
}
