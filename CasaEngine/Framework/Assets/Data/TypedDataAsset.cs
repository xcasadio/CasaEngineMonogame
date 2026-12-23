#nullable enable
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Data;

/// <summary>A catalogued, versioned data document. An acquired document is safe to share.</summary>
public sealed class TypedDataAsset
{
    public const string AssetType = "typeddata";

    private readonly JObject _document;
    private readonly TypedDataSchema _schema;

    internal TypedDataAsset(Guid id, string schemaId, int schemaVersion, JObject document, TypedDataSchema schema)
    {
        Id = id;
        SchemaId = schemaId;
        SchemaVersion = schemaVersion;
        _document = document;
        _schema = schema;
    }

    public Guid Id { get; }
    public string SchemaId { get; }
    public int SchemaVersion { get; }

    /// <summary>Returns a copy of the source metadata, not a view into the shared document.</summary>
    public JObject Provenance => (JObject)_document["provenance"]!.DeepClone();

    /// <summary>Reads an independent typed snapshot. Keep the snapshot if it is needed repeatedly.</summary>
    public T ReadData<T>() where T : class => RequireSchema<T>().Read(Payload);

    internal TypedDataSchema Schema => _schema;

    internal JObject Payload => (JObject)_document["data"]!;

    internal JObject CopyDocument() => (JObject)_document.DeepClone();

    internal TypedDataSchema<T> RequireSchema<T>() where T : class => _schema.RequireType<T>(SchemaId, SchemaVersion);
}
