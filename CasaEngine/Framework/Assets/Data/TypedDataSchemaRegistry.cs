#nullable enable
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace CasaEngine.Framework.Assets.Data;

/// <summary>Explicit schema registrations of one project, owned by its runtime context.</summary>
public sealed class TypedDataSchemaRegistry
{
    private readonly Dictionary<(string Id, int Version), TypedDataSchema> _schemas = new();

    // The schemas the gameplay plugin declared while it initialized: they leave with it. The others belong to the host.
    private readonly List<(string Id, int Version)> _pluginSchemas = new();
    private bool _isPluginDeclaring;

    internal bool IsEmpty => _schemas.Count == 0;

    /// <summary>Registers a trusted JSON object DTO for exactly one schema version.</summary>
    public void Register<T>(string schemaId, int version) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        if (!_schemas.TryAdd((schemaId, version), new TypedDataSchema<T>()))
        {
            throw new InvalidOperationException($"Typed data schema '{schemaId}' version {version} is already registered.");
        }

        if (_isPluginDeclaring)
        {
            _pluginSchemas.Add((schemaId, version));
        }
    }

    /// <summary>From here to <see cref="EndPluginDeclaration"/>, every registration belongs to the gameplay plugin.</summary>
    internal void BeginPluginDeclaration()
    {
        RemovePluginSchemas();
        _isPluginDeclaring = true;
    }

    internal void EndPluginDeclaration(bool succeeded)
    {
        _isPluginDeclaring = false;
        if (!succeeded)
        {
            RemovePluginSchemas();
        }
    }

    /// <summary>Removes what the gameplay plugin declared, so that nothing here references its assembly any more.</summary>
    internal void RemovePluginSchemas()
    {
        foreach (var key in _pluginSchemas)
        {
            _schemas.Remove(key);
        }

        _pluginSchemas.Clear();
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

        Resolve(schemaId, version).Validate(payload);
        return new TypedDataAsset(id, schemaId, version, document, this);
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
    // The default contract, with a resolver of its own: the shared default options cache the metadata of T for the life of
    // the process, which would keep a reloaded gameplay assembly in memory (ADR-0404).
    private readonly JsonSerializerOptions _options = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    internal override Type DataType => typeof(T);

    internal string Serialize(T data) => JsonSerializer.Serialize(data, _options);

    internal T Read(JObject payload)
    {
        // The DTO is selected by trusted registration, never by JSON type metadata.
        var data = JsonSerializer.Deserialize<T>(payload.ToString(Formatting.None), _options);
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
        if (literal.AsSpan().IndexOfAny('.', 'e', 'E') < 0)
        {
            return element.TryGetInt64(out var integer)
                ? new JValue(integer)
                : new JValue(BigInteger.Parse(literal, CultureInfo.InvariantCulture));
        }

        // A raw token preserves valid numbers that the editor's JSON DOM would otherwise round.
        return element.TryGetDecimal(out var number) && JsonElement.DeepEquals(element, JsonSerializer.SerializeToElement(number))
            ? new JValue(number)
            : new JRaw(literal);
    }
}
