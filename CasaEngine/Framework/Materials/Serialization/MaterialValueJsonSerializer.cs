using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Materials.Serialization;

public static class MaterialValueJsonSerializer
{
    public static MaterialValue Load(MaterialPropertyType type, JToken valueToken)
    {
        ArgumentNullException.ThrowIfNull(valueToken);

        return type switch
        {
            MaterialPropertyType.Float => MaterialValue.FromFloat(valueToken.Value<float>()),
            MaterialPropertyType.Integer => MaterialValue.FromInteger(valueToken.Value<int>()),
            MaterialPropertyType.Boolean => MaterialValue.FromBoolean(valueToken.Value<bool>()),
            MaterialPropertyType.Color => MaterialValue.FromColor(valueToken.GetColor()),
            MaterialPropertyType.Vector2 => MaterialValue.FromVector2(valueToken.GetVector2()),
            MaterialPropertyType.Vector3 => MaterialValue.FromVector3(valueToken.GetVector3()),
            MaterialPropertyType.Vector4 => MaterialValue.FromVector4(valueToken.GetVector4()),
            MaterialPropertyType.Texture => MaterialValue.FromTextureId(valueToken.Type == JTokenType.Null ? Guid.Empty : valueToken.GetGuid()),
            MaterialPropertyType.Enum => MaterialValue.FromEnum(valueToken.Value<string>() ?? string.Empty),
            MaterialPropertyType.String => MaterialValue.FromString(valueToken.Value<string>() ?? string.Empty),
            _ => throw new InvalidOperationException($"Material property type '{type}' is not supported."),
        };
    }

    /// <summary>True when <paramref name="token"/> has the shape a value of <paramref name="type"/> is written with.</summary>
    internal static bool IsTokenOfType(MaterialPropertyType type, JToken token)
        => type switch
        {
            MaterialPropertyType.Float => token.Type is JTokenType.Integer or JTokenType.Float,
            MaterialPropertyType.Integer => token.Type == JTokenType.Integer,
            MaterialPropertyType.Boolean => token.Type == JTokenType.Boolean,
            MaterialPropertyType.Color => IsObjectOf(token, "r", "g", "b", "a"),
            MaterialPropertyType.Vector2 => IsObjectOf(token, "x", "y"),
            MaterialPropertyType.Vector3 => IsObjectOf(token, "x", "y", "z"),
            MaterialPropertyType.Vector4 => IsObjectOf(token, "x", "y", "z", "w"),
            MaterialPropertyType.Texture => token.Type == JTokenType.Null
                || (token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out _)),
            _ => token.Type == JTokenType.String,
        };

    private static bool IsObjectOf(JToken token, params string[] fields)
        => token is JObject node && node.Count == fields.Length && Array.TrueForAll(fields, node.ContainsKey);

    /// <summary>Reads a value written by hand: false, with the reason, when <paramref name="token"/> is not one of <paramref name="type"/>.</summary>
    internal static bool TryLoad(MaterialPropertyType type, JToken token, out MaterialValue value, out string reason)
    {
        value = null;
        reason = $"it is not a value of type '{type}'";
        if (!IsTokenOfType(type, token))
        {
            return false;
        }

        try
        {
            value = Load(type, token);
            reason = null;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidCastException
                                           or InvalidOperationException or OverflowException or NullReferenceException)
        {
            reason += $": {exception.Message}";
            return false;
        }
    }

    public static MaterialValue LoadTyped(JObject node)
    {
        ArgumentNullException.ThrowIfNull(node);

        string typeName = node["type"]?.Value<string>()
            ?? throw new InvalidOperationException("Typed material value is missing 'type'.");
        if (!Enum.TryParse<MaterialPropertyType>(typeName, true, out var type))
        {
            throw new InvalidOperationException($"Unknown material property type '{typeName}'.");
        }

        var valueToken = node["value"]
            ?? throw new InvalidOperationException("Typed material value is missing 'value'.");
        return Load(type, valueToken);
    }
}