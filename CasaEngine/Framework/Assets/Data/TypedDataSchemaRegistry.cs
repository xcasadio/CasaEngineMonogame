#nullable enable
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace CasaEngine.Framework.Assets.Data;

/// <summary>Explicit schema registrations local to one content manager.</summary>
public sealed class TypedDataSchemaRegistry
{
    private readonly Dictionary<(string Id, int Version), TypedDataSchema> _schemas = new();

    /// <summary>Registers a trusted JSON object DTO for exactly one schema version.</summary>
    public void Register<T>(string schemaId, int version) where T : class => Add<T>(schemaId, version);

    /// <summary>Same as <see cref="Register{T}"/>, for a caller that withdraws the schema later.</summary>
    internal TypedDataSchema Add<T>(string schemaId, int version) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        var schema = new TypedDataSchema<T>();
        if (!_schemas.TryAdd((schemaId, version), schema))
        {
            throw new InvalidOperationException($"Typed data schema '{schemaId}' version {version} is already registered.");
        }

        return schema;
    }

    internal bool Contains(TypedDataSchema schema) => _schemas.ContainsValue(schema);

    internal void Remove(TypedDataSchema schema)
    {
        foreach (var pair in _schemas)
        {
            if (ReferenceEquals(pair.Value, schema))
            {
                _schemas.Remove(pair.Key);
                TypedDataTypeRelease.NotifyWithdrawn(schema.DataType);
                return;
            }
        }
    }

    internal TypedDataSchema Resolve(string schemaId, int version)
    {
        return _schemas.TryGetValue((schemaId, version), out var schema)
            ? schema
            : throw new InvalidDataException($"Typed data schema '{schemaId}' version {version} is not registered.");
    }

    internal TypedDataAsset ReadDocument(JObject document)
    {
        if (document["id"]?.Type != JTokenType.String
            || !Guid.TryParseExact((string?)document["id"], "D", out var id)
            || id == Guid.Empty)
        {
            throw new InvalidDataException("A typed data document requires a non-empty GUID in 'id'.");
        }

        var schemaId = document["schema"]?.Type == JTokenType.String ? (string?)document["schema"] : null;
        if (string.IsNullOrWhiteSpace(schemaId))
        {
            throw new InvalidDataException("A typed data document requires a schema identifier in 'schema'.");
        }

        if (document["version"]?.Type != JTokenType.Integer
            || !int.TryParse(document["version"]!.ToString(Formatting.None), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            || version <= 0)
        {
            throw new InvalidDataException("A typed data document requires a positive integer in 'version'.");
        }

        if (document["data"] is not JObject payload || document["provenance"] is not JObject)
        {
            throw new InvalidDataException("A typed data document requires JSON objects in 'data' and 'provenance'.");
        }

        var schema = Resolve(schemaId, version);
        schema.Validate(payload);
        return new TypedDataAsset(id, schemaId, version, document, schema);
    }
}

internal abstract class TypedDataSchema
{
    internal abstract Type DataType { get; }

    internal abstract void Validate(JObject payload);

    internal TypedDataSchema<T> RequireType<T>(string schemaId, int version) where T : class
    {
        return this as TypedDataSchema<T>
            ?? throw new InvalidOperationException(
                $"Typed data schema '{schemaId}' version {version} contains '{DataType.FullName}', not '{typeof(T).FullName}'.");
    }
}

internal sealed class TypedDataSchema<T> : TypedDataSchema where T : class
{
    // Each options instance caches the metadata of the types it reads. The default instance lives as long as the process: it
    // would keep the type of a plugin, and its load context, after the schema is withdrawn. Same settings as the default.
    internal JsonSerializerOptions Options { get; } = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    internal override Type DataType => typeof(T);

    internal T Read(JObject payload)
    {
        // The DTO is selected by trusted registration, never by JSON type metadata.
        var data = JsonSerializer.Deserialize<T>(payload.ToString(Formatting.None), Options);
        if (data is null || data.GetType() != typeof(T))
        {
            throw new InvalidDataException($"The payload must deserialize to '{typeof(T).FullName}'.");
        }

        return data;
    }

    internal override void Validate(JObject payload) => Read(payload);
}

internal static class TypedDataJson
{
    internal static JObject ParseObject(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A typed data JSON document must be an object.");
        }

        return ReadObject(document.RootElement);
    }

    private static JObject ReadObject(JsonElement element)
    {
        var result = new JObject();
        foreach (var property in element.EnumerateObject())
        {
            if (result.ContainsKey(property.Name))
            {
                throw new InvalidDataException($"Duplicate JSON property '{property.Name}' in typed data.");
            }

            result.Add(property.Name, ReadValue(property.Value));
        }

        return result;
    }

    private static JToken ReadValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => ReadObject(element),
        JsonValueKind.Array => new JArray(element.EnumerateArray().Select(ReadValue)),
        JsonValueKind.Number => ReadNumber(element),
        JsonValueKind.String => new JValue(element.GetString()),
        JsonValueKind.True => new JValue(true),
        JsonValueKind.False => new JValue(false),
        JsonValueKind.Null => JValue.CreateNull(),
        _ => throw new InvalidDataException($"Unsupported JSON value '{element.ValueKind}'."),
    };

    private static JToken ReadNumber(JsonElement element)
    {
        var literal = element.GetRawText();

        // Neither an integer nor a decimal keeps the sign of a negative zero, so its literal is kept.
        if (literal[0] == '-' && element.TryGetDouble(out var real) && real == 0d)
        {
            return new JRaw(literal);
        }

        if (literal.AsSpan().IndexOfAny('.', 'e', 'E') < 0)
        {
            return element.TryGetInt64(out var integer)
                ? new JValue(integer)
                : new JValue(BigInteger.Parse(literal, CultureInfo.InvariantCulture));
        }

        // A raw token preserves valid numbers that the editor's JSON DOM would otherwise round.
        if (element.TryGetDecimal(out var number) && JsonElement.DeepEquals(element, JsonSerializer.SerializeToElement(number)))
        {
            var value = new JValue(number);
            if (HasSameBits(element, value.ToString(Formatting.None)))
            {
                return value;
            }
        }

        return new JRaw(literal);
    }

    // Two literals of the same number can be read one bit apart: long digits followed by ".0" are, on .NET 9.0.
    private static bool HasSameBits(JsonElement element, string writtenLiteral)
    {
        using var written = JsonDocument.Parse(writtenLiteral);
        return BitConverter.DoubleToInt64Bits(element.GetDouble()) == BitConverter.DoubleToInt64Bits(written.RootElement.GetDouble())
            && BitConverter.SingleToInt32Bits(element.GetSingle()) == BitConverter.SingleToInt32Bits(written.RootElement.GetSingle());
    }
}
