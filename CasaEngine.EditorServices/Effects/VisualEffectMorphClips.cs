using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// The names of the morph clips of a catalogued static model (ADR-0410), read from its file for the lists of the editor: nothing of
/// the model is loaded. The names are kept until the file changes.
/// </summary>
public static class VisualEffectMorphClips
{
    private static readonly Dictionary<string, (DateTime WriteTimeUtc, long Length, IReadOnlyList<string> Names)> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The clip names in the order of the model; empty when it has none, or when its file cannot be read.</summary>
    public static IReadOnlyList<string> Read(Guid modelAssetId)
    {
        if (modelAssetId == Guid.Empty || AssetCatalog.Get(modelAssetId) is not { FileName.Length: > 0 } info || EngineEnvironment.ProjectPath == null)
        {
            return Array.Empty<string>();
        }

        var file = new FileInfo(Path.Combine(EngineEnvironment.ProjectPath, info.FileName));
        if (!file.Exists)
        {
            return Array.Empty<string>();
        }

        if (Cache.TryGetValue(file.FullName, out var known) && known.WriteTimeUtc == file.LastWriteTimeUtc && known.Length == file.Length)
        {
            return known.Names;
        }

        IReadOnlyList<string> names;
        try
        {
            using StreamReader text = file.OpenText();
            using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
            names = ReadNames(reader);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // The preview reports a model that cannot be loaded; the list only has nothing to offer.
            return Array.Empty<string>();
        }

        Cache[file.FullName] = (file.LastWriteTimeUtc, file.Length, names);
        return names;
    }

    // Walks the top level of the file and leaves out the meshes, which can hold megabytes.
    private static IReadOnlyList<string> ReadNames(JsonTextReader reader)
    {
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
        {
            bool isClips = string.Equals((string)reader.Value!, "morph_clips", StringComparison.Ordinal);
            reader.Read();
            if (!isClips)
            {
                reader.Skip();
                continue;
            }

            var names = new List<string>();
            if (JToken.Load(reader) is JArray clips)
            {
                foreach (JToken clip in clips)
                {
                    if (clip is JObject node && node["name"] is JValue { Value: string name })
                    {
                        names.Add(name);
                    }
                }
            }

            return names;
        }

        return Array.Empty<string>();
    }
}
