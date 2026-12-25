using System.Text.Json;
using Microsoft.Xna.Framework;

namespace CasaEngine.Remote;

/// <summary>The value of a property as a remote client sends it, limited to the types of the inspector (ADR-0092).</summary>
internal static class RemoteValueConversion
{
    public const int MaxTextLength = 4096;

    /// <summary>Converts a JSON value to <paramref name="propertyType"/>, one of the inspector's types; throws on anything else.</summary>
    public static object Convert(JsonElement value, Type propertyType, string propertyName)
    {
        Type underlying = Nullable.GetUnderlyingType(propertyType);
        if (underlying != null && value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        Type type = underlying ?? propertyType;
        if (type == typeof(string))
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            string text = value.ValueKind == JsonValueKind.String ? value.GetString() : throw Invalid(propertyName, "a string");
            return text.Length <= MaxTextLength ? text : throw Invalid(propertyName, $"a string of at most {MaxTextLength} characters");
        }

        if (type == typeof(bool))
        {
            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => throw Invalid(propertyName, "true or false"),
            };
        }

        if (type == typeof(int))
        {
            return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : throw Invalid(propertyName, "a 32-bit integer");
        }

        if (type == typeof(float))
        {
            double number = ReadFinite(value, propertyName);
            return Math.Abs(number) <= float.MaxValue ? (float)number : throw Invalid(propertyName, "a number in the float range");
        }

        if (type == typeof(double))
        {
            return ReadFinite(value, propertyName);
        }

        if (type == typeof(Vector2))
        {
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2)
            {
                throw Invalid(propertyName, "an array [x, y]");
            }

            return new Vector2(ReadFloat(value[0], propertyName), ReadFloat(value[1], propertyName));
        }

        if (type == typeof(Vector3))
        {
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
            {
                throw Invalid(propertyName, "an array [x, y, z]");
            }

            return new Vector3(ReadFloat(value[0], propertyName), ReadFloat(value[1], propertyName), ReadFloat(value[2], propertyName));
        }

        if (type == typeof(Color))
        {
            int length = value.ValueKind == JsonValueKind.Array ? value.GetArrayLength() : 0;
            if (length is not (3 or 4))
            {
                throw Invalid(propertyName, "an array [r, g, b] or [r, g, b, a] of integers from 0 to 255");
            }

            int r = ReadByte(value[0], propertyName);
            int g = ReadByte(value[1], propertyName);
            int b = ReadByte(value[2], propertyName);
            int a = length == 4 ? ReadByte(value[3], propertyName) : 255;
            return new Color(r, g, b, a);
        }

        if (type == typeof(Guid))
        {
            return value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out Guid guid) ? guid : throw Invalid(propertyName, "a GUID string");
        }

        if (type.IsEnum)
        {
            string name = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            string[] names = Enum.GetNames(type);
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], name, StringComparison.Ordinal))
                {
                    return Enum.Parse(type, name);
                }
            }

            throw Invalid(propertyName, "one of " + string.Join(", ", names));
        }

        throw Invalid(propertyName, "a supported value");
    }

    private static double ReadFinite(JsonElement value, string propertyName)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out double number) || !double.IsFinite(number))
        {
            throw Invalid(propertyName, "a finite number");
        }

        return number;
    }

    private static float ReadFloat(JsonElement value, string propertyName)
    {
        double number = ReadFinite(value, propertyName);
        return Math.Abs(number) <= float.MaxValue ? (float)number : throw Invalid(propertyName, "numbers in the float range");
    }

    private static int ReadByte(JsonElement value, string propertyName)
    {
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number is >= 0 and <= 255
            ? number
            : throw Invalid(propertyName, "integers from 0 to 255");
    }

    private static RemoteArgumentException Invalid(string propertyName, string expected)
        => new($"Property '{propertyName}' expects {expected}.");
}
