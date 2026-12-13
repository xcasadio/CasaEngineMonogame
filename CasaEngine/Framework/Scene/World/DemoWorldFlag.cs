using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.World;

/// <summary>
/// The optional <c>demo_world</c> key of a <c>.world</c> (ADR-0313): <c>true</c> marks a world made for the editor, which
/// opens, edits and plays it, and which the game refuses to load. Absent means a normal world; any value other than a
/// boolean fails at load, naming the world.
/// </summary>
public static class DemoWorldFlag
{
    public const string Key = "demo_world";

    /// <summary>The value of the key in a loaded document. Absent or null is false.</summary>
    /// <exception cref="InvalidOperationException">The value is not a boolean.</exception>
    public static bool Read(JToken token, string worldName)
    {
        if (token == null || token.Type == JTokenType.Null)
        {
            return false;
        }

        if (token.Type != JTokenType.Boolean)
        {
            throw new InvalidOperationException(
                $"World '{worldName}': '{Key}' must be true or false, not {token.Type} '{token}'.");
        }

        return token.Value<bool>();
    }

    /// <summary>
    /// Reads only the key at the top level of a <c>.world</c>, without loading the world. Only the boolean <c>true</c> gives
    /// true; any other value is left to <see cref="Read(JToken, string)"/>, which reports it when the world loads.
    /// </summary>
    public static bool ReadFromFile(TextReader worldJson)
    {
        ArgumentNullException.ThrowIfNull(worldJson);

        using var reader = new JsonTextReader(worldJson) { DateParseHandling = DateParseHandling.None, CloseInput = false };
        while (reader.Read())
        {
            if (reader.TokenType == JsonToken.PropertyName
                && reader.Depth == 1
                && string.Equals((string)reader.Value, Key, StringComparison.Ordinal))
            {
                return reader.Read() && reader.TokenType == JsonToken.Boolean && (bool)reader.Value;
            }
        }

        return false;
    }
}
