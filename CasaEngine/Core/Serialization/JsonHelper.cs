using CasaEngine.Core.Logging;
using CasaEngine.Core.Math;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Core.Serialization;

public static class JsonHelper
{
    //================================ Named reads ===============================
    // Reads by object and key, so that a file at fault is explained (ADR-0500). A required value is one without which the
    // object has no sense: it is refused. Any other takes its default, with a warning, once per load. owner names the object.

    internal static T ReadRequired<T>(this JObject node, string key, string owner, Func<JToken, T> read)
    {
        if (node[key] is not { Type: not JTokenType.Null } token)
        {
            throw new InvalidDataException($"The {owner} has no '{key}'.");
        }

        try
        {
            return read(token);
        }
        catch (Exception exception) when (IsWrongValue(exception))
        {
            throw new InvalidDataException($"The {owner} has a wrong '{key}': {Describe(token)}.", exception);
        }
    }

    internal static T ReadOptional<T>(this JObject node, string key, string owner, Func<JToken, T> read, T defaultValue)
    {
        try
        {
            return node.ReadRequired(key, owner, read);
        }
        catch (InvalidDataException exception)
        {
            Logs.WriteWarning($"{exception.Message} The default value is used.");
            return defaultValue;
        }
    }

    // A text that may be empty: a null is what the writer saves for "none", so it is read without a warning.
    internal static string? ReadOptionalText(this JObject node, string key, string owner, string? defaultValue)
        => node[key] is { Type: JTokenType.Null }
            ? defaultValue
            : node.ReadOptional(key, owner, ReadText, defaultValue);

    // A list: absent it is empty, with a warning. Another shape is refused, since reading it as empty would drop its
    // content at the next save.
    internal static JArray ReadOptionalList(this JObject node, string key, string owner)
    {
        if (node[key] is not { Type: not JTokenType.Null } token)
        {
            Logs.WriteWarning($"The {owner} has no '{key}'. An empty list is used.");
            return new JArray();
        }

        return token as JArray ?? throw new InvalidDataException($"The {owner} has a wrong '{key}': a list is expected.");
    }

    private static string? ReadText(JToken token) => token.GetString();

    internal static TEnum ReadRequiredEnum<TEnum>(this JObject node, string key, string owner) where TEnum : struct, Enum
        => node.ReadRequired(key, owner, ReadDefinedEnum<TEnum>);

    internal static TEnum ReadOptionalEnum<TEnum>(this JObject node, string key, string owner, TEnum defaultValue) where TEnum : struct, Enum
        => node.ReadOptional(key, owner, ReadDefinedEnum<TEnum>, defaultValue);

    internal static TEnum ReadDefinedEnum<TEnum>(JToken token) where TEnum : struct, Enum => token.GetEnum<TEnum>();

    private static bool IsWrongValue(Exception exception)
        => exception is FormatException or InvalidCastException or ArgumentException or NullReferenceException
            or OverflowException or InvalidOperationException or KeyNotFoundException;

    private static string Describe(JToken token)
    {
        string text = token.ToString(Newtonsoft.Json.Formatting.None);
        return text.Length <= 80 ? text : text[..80] + "...";
    }

    //================================ Parse =====================================
    /// <summary>
    /// Reads the text of a JSON document of a project: like <see cref="JObject.Parse(string)"/>, but a text stays a text even
    /// when it looks like a date (ADR-0535).
    /// </summary>
    public static JObject ParseObject(string json, JsonLoadSettings? settings = null)
    {
        using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
        var document = JObject.Load(reader, settings);
        while (reader.Read())
        {
            // Only comments may follow the document: anything else makes the reader throw.
        }

        return document;
    }

    /// <summary>Reads any JSON value, object or not, keeping a text that looks like a date as a text.</summary>
    public static JToken ParseToken(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
        var token = JToken.Load(reader);
        while (reader.Read())
        {
            // Only comments may follow the value: anything else makes the reader throw.
        }

        return token;
    }

    //================================ Load ======================================
    public static string GetString(this JToken element)
    {
        return element.Value<string>();
    }

    public static Guid GetGuid(this JToken element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Type == JTokenType.Guid)
        {
            return element.Value<Guid>();
        }

        return Guid.Parse(element.Value<string>()!);
    }

    public static float GetSingle(this JToken element)
    {
        return element.Value<float>();
    }

    public static int GetInt32(this JToken element)
    {
        return element.Value<int>();
    }

    public static uint GetUInt32(this JToken element)
    {
        return element.Value<uint>();
    }

    public static byte GetByte(this JToken element)
    {
        return element.Value<byte>();
    }

    public static bool GetBoolean(this JToken element)
    {
        return element.Value<bool>();
    }

    public static Rectangle GetRectangle(this JToken element)
    {
        return new Rectangle
        {
            X = element["x"].GetInt32(),
            Y = element["y"].GetInt32(),
            Width = element["w"].GetInt32(),
            Height = element["h"].GetInt32()
        };
    }

    public static Point GetPoint(this JToken element)
    {
        return new Point
        {
            X = element["x"].GetInt32(),
            Y = element["y"].GetInt32()
        };
    }

    public static Size GetSize(this JToken element)
    {
        return new Size
        {
            Width = element["w"].GetInt32(),
            Height = element["h"].GetInt32()
        };
    }

    public static Vector2 GetVector2(this JToken element)
    {
        return new Vector2
        {
            X = element["x"].GetSingle(),
            Y = element["y"].GetSingle()
        };
    }

    public static Vector3 GetVector3(this JToken element)
    {
        return new Vector3
        {
            X = element["x"].GetSingle(),
            Y = element["y"].GetSingle(),
            Z = element["z"].GetSingle()
        };
    }

    public static Vector4 GetVector4(this JToken element)
    {
        return new Vector4
        {
            X = element["x"].GetSingle(),
            Y = element["y"].GetSingle(),
            Z = element["z"].GetSingle(),
            W = element["w"].GetSingle()
        };
    }

    public static Quaternion GetQuaternion(this JToken element)
    {
        return new Quaternion
        {
            X = element["x"].GetSingle(),
            Y = element["y"].GetSingle(),
            Z = element["z"].GetSingle(),
            W = element["w"].GetSingle()
        };
    }

    public static Color GetColor(this JToken element)
    {
        return new Color
        {
            R = element["r"].GetByte(),
            G = element["g"].GetByte(),
            B = element["b"].GetByte(),
            A = element["a"].GetByte()
        };
    }

    public static Viewport GetViewPort(this JToken element)
    {
        var viewport = new Viewport();
        viewport.X = element["x"].GetInt32();
        viewport.Y = element["y"].GetInt32();
        viewport.Width = element["w"].GetInt32();
        viewport.Height = element["h"].GetInt32();
        viewport.MinDepth = element["min_depth"].GetSingle();
        viewport.MaxDepth = element["max_depth"].GetSingle();
        return viewport;
    }

    public static VertexPositionNormalTexture GetVertexPositionNormalTexture(this JToken element)
    {
        var obj = new VertexPositionNormalTexture();
        obj.Position = element["position"].GetVector3();
        obj.Normal = element["normal"].GetVector3();
        obj.TextureCoordinate = element["texture_coordinate"].GetVector2();
        return obj;
    }

    public static SamplerState GetSamplerState(this JToken element)
    {
        var samplerState = new SamplerState();
        samplerState.Filter = element["texture_filter"].GetEnum<TextureFilter>();
        samplerState.AddressU = element["address_u"].GetEnum<TextureAddressMode>();
        samplerState.AddressV = element["address_v"].GetEnum<TextureAddressMode>();
        samplerState.AddressW = element["address_w"].GetEnum<TextureAddressMode>();
        samplerState.BorderColor = element["border_color"].GetColor();
        samplerState.MaxAnisotropy = element["max_anisotropy"].GetInt32();
        samplerState.MaxMipLevel = element["max_mip_level"].GetInt32();
        samplerState.MipMapLevelOfDetailBias = element["mip_map_level_of_detail_bias"].GetSingle();
        samplerState.ComparisonFunction = element["comparison_function"].GetEnum<CompareFunction>();
        samplerState.FilterMode = element["filter_mode"].GetEnum<TextureFilterMode>();

        return samplerState;
    }

    public static LocalTransform GetLocalTransform(this JToken element)
    {
        var c = new LocalTransform();
        c.Position    = element["position"].GetVector3();
        c.Scale       = element["scale"].GetVector3();
        c.Orientation = element["rotation"].GetQuaternion();
        return c;
    }

    public static IEnumerable<T> GetElements<T>(this JToken element, string arrayName, Func<JToken, T> loadElementFunc)
    {
        return element[arrayName].Select(loadElementFunc);
    }

    /// <summary>
    /// Reads a value of a list, by name or by number. Only a value of the list is accepted: for a
    /// <see cref="FlagsAttribute"/> type, any combination of its values, and the empty one (ADR-0625).
    /// </summary>
    /// <exception cref="FormatException">The value is not one of the list; the message names the field.</exception>
    public static T GetEnum<T>(this JToken element) where T : struct => (T)element.GetEnum(typeof(T));

    internal static object GetEnum(this JToken element, Type type)
    {
        var text = element.GetString();
        if (Enum.TryParse(type, text, true, out var value) && IsInTheList(type, value!))
        {
            return value!;
        }

        throw new FormatException($"The value '{text}' of '{element.Path}' is not a value of {type.Name}.");
    }

    private static bool IsInTheList(Type type, object value)
    {
        if (Enum.IsDefined(type, value))
        {
            return true;
        }

        if (!type.IsDefined(typeof(FlagsAttribute), false))
        {
            return false;
        }

        // A combination is written as names; a number that stays a number has a bit that no name covers.
        var written = value.ToString()!;
        return written == "0" || !(char.IsDigit(written[0]) || written[0] == '-');
    }

}