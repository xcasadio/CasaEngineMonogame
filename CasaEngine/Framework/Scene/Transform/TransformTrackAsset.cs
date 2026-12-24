using System.Globalization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;

namespace CasaEngine.Framework.Scene.Transform;

/// <summary>
/// Where a reader of a <see cref="TransformTrackAsset"/> stands in each channel, so that following a track does not search its
/// keys again at each update. The default value starts at the first keys. One cursor per reader: the asset is shared.
/// </summary>
public struct TransformTrackCursor
{
    internal int Position;
    internal int Rotation;
    internal int Scale;
}

/// <summary>The values of a <see cref="TransformTrackAsset"/> at an instant. A channel the track does not have keeps its neutral value.</summary>
public readonly struct TransformTrackSample
{
    internal TransformTrackSample(Vector3 position, Quaternion rotation, Vector3 scale, bool hasJumped)
    {
        Position = position;
        Rotation = rotation;
        Scale = scale;
        HasJumped = hasJumped;
    }

    public Vector3 Position { get; }

    /// <summary>Unit quaternion.</summary>
    public Quaternion Rotation { get; }

    public Vector3 Scale { get; }

    /// <summary>True when a <c>step</c> key ended on another value since the previous sample taken with the same cursor.</summary>
    public bool HasJumped { get; }
}

/// <summary>
/// A <c>.transformtrack</c> asset (ADR-0478): keys of position, rotation and scale, in seconds, each channel with its own times.
/// Immutable once loaded. Sampling allocates nothing; following a track costs the same whatever its number of keys, and a jump
/// to another instant costs a binary search.
/// </summary>
public sealed class TransformTrackAsset
{
    /// <summary>The only version of the format.</summary>
    public const int CurrentVersion = 1;

    /// <summary>An instant this close to a key, in seconds, takes the value of the key: the tolerance of the effect tracks.</summary>
    internal const double KeyTolerance = 1e-6;

    // The keys the cursor passes one by one before it searches: an update of the game passes a few keys at most.
    private const int LinearAdvance = 8;

    private readonly Key[] _position;
    private readonly Key[] _rotation;
    private readonly Key[] _scale;

    private TransformTrackAsset(string name, Key[] position, Key[] rotation, Key[] scale)
    {
        Name = name;
        _position = position;
        _rotation = rotation;
        _scale = scale;
        DurationSeconds = Math.Max(LastTime(position), Math.Max(LastTime(rotation), LastTime(scale)));
    }

    // Jumps counts the step keys left behind at this key whose value differs from the next one, so that the jumps between two
    // instants are found without reading the keys between them.
    private readonly struct Key
    {
        public Key(double time, Vector4 value, bool step, int jumps)
        {
            Time = time;
            Value = value;
            Step = step;
            Jumps = jumps;
        }

        public double Time { get; }
        public Vector4 Value { get; }
        public bool Step { get; }
        public int Jumps { get; }
    }

    /// <summary>Name of the asset, as given to <see cref="Parse"/>: its file path when loaded from a file.</summary>
    public string Name { get; }

    /// <summary>The time of the last key of all the channels, in seconds.</summary>
    public double DurationSeconds { get; }

    public bool HasPosition => _position != null;

    public bool HasRotation => _rotation != null;

    public bool HasScale => _scale != null;

    public int PositionKeyCount => _position?.Length ?? 0;

    public int RotationKeyCount => _rotation?.Length ?? 0;

    public int ScaleKeyCount => _scale?.Length ?? 0;

    /// <summary>
    /// The values at <paramref name="seconds"/>: in each channel the first key before it, the last key after it, and between two
    /// keys what the left one says, a straight line (the shortest arc for a rotation) or its own value until the next key.
    /// </summary>
    public TransformTrackSample Sample(double seconds, ref TransformTrackCursor cursor)
    {
        bool jumped = false;
        Vector3 position = Vector3.Zero;
        Quaternion rotation = Quaternion.Identity;
        Vector3 scale = Vector3.One;

        if (_position != null)
        {
            position = SampleVector(_position, seconds, ref cursor.Position, ref jumped);
        }

        if (_rotation != null)
        {
            int index = MoveTo(_rotation, seconds, ref cursor.Rotation, ref jumped);
            rotation = ToQuaternion(_rotation[index].Value);
            if (TryGetAmount(_rotation, index, seconds, out float amount))
            {
                rotation = Quaternion.Slerp(rotation, ToQuaternion(_rotation[index + 1].Value), amount);
            }
        }

        if (_scale != null)
        {
            scale = SampleVector(_scale, seconds, ref cursor.Scale, ref jumped);
        }

        return new TransformTrackSample(position, rotation, scale, jumped);
    }

    /// <summary>Reads the track file <paramref name="fileName"/>.</summary>
    public static TransformTrackAsset Load(string fileName)
    {
        using var reader = new StreamReader(fileName);
        return Parse(reader, fileName);
    }

    /// <summary>Reads a track from its JSON text. <paramref name="name"/> names the asset in errors.</summary>
    public static TransformTrackAsset Parse(string json, string name)
    {
        using var reader = new StringReader(json);
        return Parse(reader, name);
    }

    private static Vector3 SampleVector(Key[] keys, double seconds, ref int cursor, ref bool jumped)
    {
        int index = MoveTo(keys, seconds, ref cursor, ref jumped);
        Vector4 value = keys[index].Value;
        if (TryGetAmount(keys, index, seconds, out float amount))
        {
            value = Vector4.Lerp(value, keys[index + 1].Value, amount);
        }

        return new Vector3(value.X, value.Y, value.Z);
    }

    // The last key at or before the instant, or the first key.
    private static int MoveTo(Key[] keys, double seconds, ref int cursor, ref bool jumped)
    {
        double limit = seconds + KeyTolerance;
        int before = cursor;
        int index = before;
        int low = 0;
        int high = keys.Length - 1;
        if (keys[index].Time <= limit)
        {
            int last = Math.Min(high, index + LinearAdvance);
            while (index < last && keys[index + 1].Time <= limit)
            {
                index++;
            }

            low = index;
            if (index < last || index == high)
            {
                high = index;
            }
        }
        else
        {
            high = Math.Max(0, index - 1);
        }

        while (low < high)
        {
            int middle = (low + high + 1) >> 1;
            if (keys[middle].Time <= limit)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        cursor = low;
        jumped |= keys[low].Jumps != keys[before].Jumps;
        return low;
    }

    // False where the value is the one of the key itself: on it, before the first one, after the last one, or a step.
    private static bool TryGetAmount(Key[] keys, int index, double seconds, out float amount)
    {
        amount = 0f;
        double elapsed = seconds - keys[index].Time;
        if (keys[index].Step || index == keys.Length - 1 || elapsed <= KeyTolerance)
        {
            return false;
        }

        amount = (float)(elapsed / (keys[index + 1].Time - keys[index].Time));
        return true;
    }

    private static Quaternion ToQuaternion(Vector4 value) => new(value.X, value.Y, value.Z, value.W);

    private static double LastTime(Key[] keys) => keys == null ? 0d : keys[^1].Time;

    // Read token by token rather than as a tree of nodes: a long track has tens of thousands of numbers.
    private static TransformTrackAsset Parse(TextReader text, string name)
    {
        using var reader = new JsonTextReader(text) { FloatParseHandling = FloatParseHandling.Double, DateParseHandling = DateParseHandling.None };
        Key[] position = null;
        Key[] rotation = null;
        Key[] scale = null;
        bool hasVersion = false;
        try
        {
            if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
            {
                throw Invalid(name, "the file is not a JSON object");
            }

            while (reader.Read() && reader.TokenType != JsonToken.EndObject)
            {
                string property = (string)reader.Value;
                reader.Read();
                switch (property)
                {
                    case "version":
                        if (reader.TokenType != JsonToken.Integer || Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture) != CurrentVersion)
                        {
                            throw Invalid(name, $"invalid version: {Describe(reader)} is not {CurrentVersion}");
                        }

                        hasVersion = true;
                        break;
                    case "position":
                        position = ReadChannel(reader, name, property, position, 3);
                        break;
                    case "rotation":
                        rotation = ReadChannel(reader, name, property, rotation, 4);
                        break;
                    case "scale":
                        scale = ReadChannel(reader, name, property, scale, 3);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if (reader.TokenType != JsonToken.EndObject)
            {
                throw Invalid(name, "the JSON ends too early");
            }
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Transform track '{name}': invalid JSON. {exception.Message}", exception);
        }

        if (!hasVersion)
        {
            throw Invalid(name, "invalid version: missing");
        }

        if (position == null && rotation == null && scale == null)
        {
            throw Invalid(name, "it has none of the channels position, rotation and scale");
        }

        return new TransformTrackAsset(name, position, rotation, scale);
    }

    private static Key[] ReadChannel(JsonTextReader reader, string name, string channel, Key[] existing, int components)
    {
        if (existing != null)
        {
            throw Invalid(name, $"{channel} is given twice");
        }

        if (reader.TokenType != JsonToken.StartObject)
        {
            throw Invalid(name, $"invalid {channel}: not an object with keys");
        }

        List<Key> keys = null;
        while (reader.Read() && reader.TokenType != JsonToken.EndObject)
        {
            string property = (string)reader.Value;
            reader.Read();
            if (property != "keys")
            {
                reader.Skip();
                continue;
            }

            if (keys != null || reader.TokenType != JsonToken.StartArray)
            {
                throw Invalid(name, $"invalid {channel}: keys must be one list");
            }

            keys = [];
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                ReadKey(reader, name, channel, components, keys);
            }
        }

        if (keys == null || keys.Count == 0)
        {
            throw Invalid(name, $"invalid {channel}: keys is missing or empty");
        }

        return keys.ToArray();
    }

    // [time, x, y, z] or [time, x, y, z, w] for a rotation, then "linear" (the default) or "step".
    private static void ReadKey(JsonTextReader reader, string name, string channel, int components, List<Key> keys)
    {
        int index = keys.Count;
        if (reader.TokenType != JsonToken.StartArray)
        {
            throw Invalid(name, channel, index, "is not a list");
        }

        double time = ReadNumber(reader, name, channel, index, "the time");
        if (time < 0d)
        {
            throw Invalid(name, channel, index, $"the time {Format(time)} is negative");
        }

        if (index > 0 && time <= keys[index - 1].Time)
        {
            throw Invalid(name, channel, index, $"the time {Format(time)} is not greater than the time {Format(keys[index - 1].Time)} of the key before it");
        }

        Vector4 value = Vector4.Zero;
        value.X = ReadComponent(reader, name, channel, index, "x");
        value.Y = ReadComponent(reader, name, channel, index, "y");
        value.Z = ReadComponent(reader, name, channel, index, "z");
        if (components == 4)
        {
            value.W = ReadComponent(reader, name, channel, index, "w");
            value = NormalizeRotation(value, name, channel, index);
            if (index > 0 && Vector4.Dot(keys[index - 1].Value, value) < 0f)
            {
                // On the side of the key before it, so that the turn between them is the short one.
                value = -value;
            }
        }

        bool step = false;
        reader.Read();
        if (reader.TokenType != JsonToken.EndArray)
        {
            string interpolation = reader.TokenType == JsonToken.String ? (string)reader.Value : null;
            step = interpolation switch
            {
                "linear" => false,
                "step" => true,
                _ => throw Invalid(name, channel, index, $"{Describe(reader)} is not \"linear\" or \"step\""),
            };

            reader.Read();
            if (reader.TokenType != JsonToken.EndArray)
            {
                throw Invalid(name, channel, index, $"it has more than {components + 1} numbers and an interpolation");
            }
        }

        int jumps = 0;
        if (index > 0)
        {
            Key previous = keys[index - 1];
            jumps = previous.Jumps + (previous.Step && previous.Value != value ? 1 : 0);
        }

        keys.Add(new Key(time, value, step, jumps));
    }

    private static Vector4 NormalizeRotation(Vector4 value, string name, string channel, int index)
    {
        double length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z + (double)value.W * value.W);
        if (!(length > 1e-6))
        {
            throw Invalid(name, channel, index, "the quaternion is zero");
        }

        return new Vector4((float)(value.X / length), (float)(value.Y / length), (float)(value.Z / length), (float)(value.W / length));
    }

    private static float ReadComponent(JsonTextReader reader, string name, string channel, int index, string component)
    {
        float value = (float)ReadNumber(reader, name, channel, index, component);
        return float.IsFinite(value) ? value : throw Invalid(name, channel, index, $"{component} is not a finite number");
    }

    private static double ReadNumber(JsonTextReader reader, string name, string channel, int index, string what)
    {
        reader.Read();
        if (reader.TokenType is not (JsonToken.Float or JsonToken.Integer))
        {
            throw Invalid(name, channel, index, $"{what} is missing or not a number");
        }

        double value = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
        return double.IsFinite(value) ? value : throw Invalid(name, channel, index, $"{what} is not a finite number");
    }

    private static string Describe(JsonTextReader reader)
        => reader.Value == null ? reader.TokenType.ToString() : Convert.ToString(reader.Value, CultureInfo.InvariantCulture);

    private static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static InvalidDataException Invalid(string name, string detail)
        => new($"Transform track '{name}': {detail}.");

    private static InvalidDataException Invalid(string name, string channel, int index, string detail)
        => new($"Transform track '{name}': invalid {channel}, key {index}: {detail}.");
}
