using System.Text.Json;
using CasaEngine.Framework.Assets.Data;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>Creates and edits typed data documents for <see cref="EditorAssetWriterService"/>.</summary>
public static class TypedDataAssetSerializer
{
    public static TypedDataAsset Create<T>(TypedDataSchemaRegistry schemas, Guid id, string schemaId, int version,
        T data, JObject provenance) where T : class
    {
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(provenance);
        var schema = schemas.Resolve(schemaId, version).RequireType<T>(schemaId, version);
        return schemas.ReadDocument(new JObject
        {
            ["id"] = id.ToString("D"),
            ["schema"] = schemaId,
            ["version"] = version,
            ["data"] = SerializeData(schema, data),
            ["provenance"] = provenance.DeepClone(),
        });
    }

    /// <summary>Applies changes to known fields without mutating the source document.</summary>
    public static TypedDataAsset WithData<T>(TypedDataAsset asset, T data) where T : class
    {
        ArgumentNullException.ThrowIfNull(asset);
        var schema = asset.RequireSchema<T>();
        var previous = SerializeData(schema, asset.ReadData<T>());
        var edited = SerializeData(schema, data);
        var payload = (JObject)ApplyEdits(asset.Payload, previous, edited);
        schema.Validate(payload);
        var document = asset.CopyDocument();
        document["data"] = payload;
        return new TypedDataAsset(asset.Id, asset.SchemaId, asset.SchemaVersion, document, schema);
    }

    private static JObject SerializeData<T>(TypedDataSchema<T> schema, T data) where T : class
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.GetType() != typeof(T))
        {
            throw new ArgumentException($"The payload must be an instance of '{typeof(T).FullName}'.", nameof(data));
        }

        return TypedDataJson.ParseObject(JsonSerializer.Serialize(data, schema.Options));
    }

    private static JToken ApplyEdits(JToken? source, JToken? previous, JToken edited)
    {
        if (source is JObject sourceObject && previous is JObject previousObject && edited is JObject editedObject)
        {
            var result = (JObject)sourceObject.DeepClone();
            foreach (var property in previousObject.Properties())
            {
                if (!editedObject.ContainsKey(property.Name))
                {
                    RequireNoUnknownFields(sourceObject[property.Name], property.Value);
                    result.Remove(property.Name);
                }
            }

            foreach (var property in editedObject.Properties())
            {
                var previousValue = previousObject[property.Name];
                if (!JToken.DeepEquals(previousValue, property.Value))
                {
                    result[property.Name] = ApplyEdits(sourceObject[property.Name], previousValue, property.Value);
                }
            }

            return result;
        }

        if (source is JArray sourceArray && previous is JArray previousArray && edited is JArray editedArray
            && sourceArray.Count == previousArray.Count && sourceArray.Count == editedArray.Count)
        {
            var result = (JArray)sourceArray.DeepClone();
            for (var index = 0; index < result.Count; index++)
            {
                if (!JToken.DeepEquals(previousArray[index], editedArray[index]))
                {
                    result[index] = ApplyEdits(sourceArray[index], previousArray[index], editedArray[index]);
                }
            }

            return result;
        }

        RequireNoUnknownFields(source, previous);
        return edited.DeepClone();
    }

    private static void RequireNoUnknownFields(JToken? source, JToken? projected)
    {
        if (HasUnknownFields(source, projected))
        {
            throw new InvalidOperationException($"Cannot replace '{source!.Path}' because it contains unknown data fields.");
        }
    }

    private static bool HasUnknownFields(JToken? source, JToken? projected)
    {
        return source switch
        {
            JObject obj => projected is not JObject knownObject
                || obj.Properties().Any(property => !knownObject.ContainsKey(property.Name)
                    || HasUnknownFields(property.Value, knownObject[property.Name])),
            JArray array => projected is not JArray knownArray || array.Count != knownArray.Count
                || array.Where((item, index) => HasUnknownFields(item, knownArray[index])).Any(),
            _ => false,
        };
    }
}
