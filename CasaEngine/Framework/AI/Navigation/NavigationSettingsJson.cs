using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.AI.Navigation;

/// <summary>Reads one value of the "settings" and "query" blocks of the navigation components (the editor writes them).</summary>
internal static class NavigationSettingsJson
{
    /// <summary>Returns false, with one warning, when the key is there but cannot be read; a missing key is silent.</summary>
    public static bool TryRead<T>(JObject block, string key, string owner, out T value)
    {
        value = default;
        if (block == null || !block.TryGetValue(key, out var token) || token.Type == JTokenType.Null)
        {
            return false;
        }

        try
        {
            value = typeof(T) == typeof(uint) ? (T)(object)token.GetUInt32() : (T)SerializedProperties.ReadValue(token, typeof(T));
            return true;
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or ArgumentException
                                              or OverflowException or Newtonsoft.Json.JsonException)
        {
            Logs.WriteWarning($"Cannot read '{key}' of {owner} from '{token.ToString(Newtonsoft.Json.Formatting.None)}': {exception.Message}");
            return false;
        }
    }
}
