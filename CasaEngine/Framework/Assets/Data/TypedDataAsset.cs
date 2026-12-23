#nullable enable
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Data;

/// <summary>A catalogued, versioned data document. An acquired document is safe to share.</summary>
public sealed class TypedDataAsset
{
    public const string AssetType = "typeddata";

    private readonly JObject _document;

    // The registry, not the schema: a schema holds a type of the gameplay assembly, which the editor reloads (ADR-0428).
    private readonly TypedDataSchemaRegistry _schemas;

    internal TypedDataAsset(Guid id, string schemaId, int schemaVersion, JObject document, TypedDataSchemaRegistry schemas)
    {
        Id = id;
        SchemaId = schemaId;
        SchemaVersion = schemaVersion;
        _document = document;
        _schemas = schemas;
    }

    public Guid Id { get; }
    public string SchemaId { get; }
    public int SchemaVersion { get; }

    /// <summary>Returns a copy of the source metadata, not a view into the shared document.</summary>
    public JObject Provenance => (JObject)_document["provenance"]!.DeepClone();

    /// <summary>
    /// Reads an independent typed snapshot, with the type currently registered for the schema of the document. Keep the
    /// snapshot if it is needed repeatedly.
    /// </summary>
    /// <exception cref="InvalidDataException">The schema is no longer registered, or the content does not fit its type: the
    /// gameplay plugin was reloaded since the document was loaded.</exception>
    public T ReadData<T>() where T : class
    {
        try
        {
            return RequireSchema<T>().Read(Payload);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"Cannot read typed data document '{Id}' with schema '{SchemaId}' version {SchemaVersion}: {ex.Message}", ex);
        }
    }

    internal JObject Payload => (JObject)_document["data"]!;

    internal JObject CopyDocument() => (JObject)_document.DeepClone();

    internal TypedDataSchema<T> RequireSchema<T>() where T : class
        => _schemas.Resolve(SchemaId, SchemaVersion).RequireType<T>(SchemaId, SchemaVersion);

    /// <summary>The same document with another content.</summary>
    internal TypedDataAsset WithDocument(JObject document) => new(Id, SchemaId, SchemaVersion, document, _schemas);
}
