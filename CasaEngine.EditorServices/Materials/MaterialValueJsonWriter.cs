using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Materials;

public static class MaterialValueJsonWriter
{
    public static JToken Save(MaterialPropertyType type, MaterialValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return type switch
        {
            MaterialPropertyType.Float when value.TryGetFloat(out var floatValue) => new JValue(floatValue),
            MaterialPropertyType.Integer when value.TryGetInteger(out var integerValue) => new JValue(integerValue),
            MaterialPropertyType.Boolean when value.TryGetBoolean(out var booleanValue) => new JValue(booleanValue),
            MaterialPropertyType.Color when value.TryGetColor(out var colorValue) => SaveColor(colorValue),
            MaterialPropertyType.Vector2 when value.TryGetVector2(out var vector2Value) => SaveVector2(vector2Value),
            MaterialPropertyType.Vector3 when value.TryGetVector3(out var vector3Value) => SaveVector3(vector3Value),
            MaterialPropertyType.Vector4 when value.TryGetVector4(out var vector4Value) => SaveVector4(vector4Value),
            MaterialPropertyType.Texture when value.TryGetTextureId(out var textureAssetId) => new JValue(textureAssetId.ToString()),
            MaterialPropertyType.Enum when value.TryGetEnum(out var enumValue) => new JValue(enumValue),
            MaterialPropertyType.String when value.TryGetString(out var stringValue) => new JValue(stringValue),
            _ => throw new InvalidOperationException(
                $"Material value '{value}' is incompatible with '{type}'."),
        };
    }

    public static JObject SaveTyped(MaterialValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new JObject
        {
            ["type"] = value.Type.ToString(),
            ["value"] = Save(value.Type, value),
        };
    }

    private static JObject SaveColor(Color color)
        => new()
        {
            ["r"] = color.R,
            ["g"] = color.G,
            ["b"] = color.B,
            ["a"] = color.A,
        };

    private static JObject SaveVector2(Vector2 vector)
        => new()
        {
            ["x"] = vector.X,
            ["y"] = vector.Y,
        };

    private static JObject SaveVector3(Vector3 vector)
        => new()
        {
            ["x"] = vector.X,
            ["y"] = vector.Y,
            ["z"] = vector.Z,
        };

    private static JObject SaveVector4(Vector4 vector)
        => new()
        {
            ["x"] = vector.X,
            ["y"] = vector.Y,
            ["z"] = vector.Z,
            ["w"] = vector.W,
        };
}
