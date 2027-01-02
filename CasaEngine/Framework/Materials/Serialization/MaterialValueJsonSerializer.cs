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
            MaterialPropertyType.Color => IsObjectOfSize(token, 4),
            MaterialPropertyType.Vector2 => IsObjectOfSize(token, 2),
            MaterialPropertyType.Vector3 => IsObjectOfSize(token, 3),
            MaterialPropertyType.Vector4 => IsObjectOfSize(token, 4),
            MaterialPropertyType.Texture => token.Type == JTokenType.Null
                || (token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out _)),
            _ => token.Type == JTokenType.String,
        };

    private static bool IsObjectOfSize(JToken token, int size)
        => token is JObject node && node.Count == size;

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