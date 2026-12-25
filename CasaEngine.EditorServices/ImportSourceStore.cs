using System.Security.Cryptography;
using System.Text;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>
/// A product of an import and the hash of what the import left in its file; empty for a part. <paramref name="Created"/> is
/// false for a file that was there before the import, and for a part: a reimport never writes over such a file.
/// </summary>
public sealed record ImportSourceProduct(Guid AssetId, string Role, string SourceName, string Hash, bool Created);

/// <summary>
/// What the project remembers of one imported source: the copy of the source, its option and its products.
/// <paramref name="NextSlotIndex"/> is the material slot index a new part of the model takes, so that the index of a part that is
/// gone is never given to another one; 0 when it is the highest index of the model plus one.
/// </summary>
public sealed record ImportSourceRecord(Guid SourceId, string MaterialTemplate, IReadOnlyList<ImportSourceProduct> Products,
    int NextSlotIndex = 0);

/// <summary>
/// Remembers where an imported model comes from and what the import produced, by asset id, so that it can be imported
/// again (ADR-0513). The products go to <c>ImportSources.json</c>, shared with the project; the full path of the original
/// file only goes to <c>.casaeditor/import-sources.editor.json</c>, which <c>.casaeditor/.gitignore</c> keeps out of git.
/// A file that cannot be read, or that a newer editor wrote, is never written over.
/// </summary>
public static class ImportSourceStore
{
    public const string FileName = "ImportSources.json";
    public const string LocalFileName = "import-sources.editor.json";

    private const int Version = 1;
    private const string LocalFolderName = ".casaeditor";
    private const string IgnoreFileName = ".gitignore";

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.FileNameExtensions.Material, Constants.FileNameExtensions.Texture, Constants.FileNameExtensions.StaticModel,
        Constants.FileNameExtensions.Model, Constants.FileNameExtensions.Skeleton, Constants.FileNameExtensions.SkeletonAnimation,
    };

    // The star takes the temporary file the local file is written through.
    private const string IgnoreLine = LocalFileName + "*";

    public static string GetPath(string projectDirectory) => Path.Combine(projectDirectory, FileName);

    public static string GetLocalPath(string projectDirectory) => Path.Combine(projectDirectory, LocalFolderName, LocalFileName);

    /// <summary>
    /// The record of one import: the hash of each product is that of its file now, so call it right after the import. Null
    /// when the products hold no model, or when the source copy has no catalog entry.
    /// </summary>
    public static ImportSourceRecord? CreateRecord(string projectDirectory, string sourceCopyFullPath, string materialTemplate,
        IReadOnlyList<ImportedProduct> products)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceCopyFullPath);
        ArgumentNullException.ThrowIfNull(materialTemplate);
        ArgumentNullException.ThrowIfNull(products);

        if (!products.Any(product => product.Role is ImportedProductRole.StaticModel or ImportedProductRole.Model)
            || AssetCatalog.GetByFileName(Path.GetRelativePath(projectDirectory, sourceCopyFullPath)) is not { } source)
        {
            return null;
        }

        var recorded = new List<ImportSourceProduct>(products.Count);
        foreach (var product in products)
        {
            var entry = AssetCatalog.Get(product.AssetId);
            string hash = product.Role == ImportedProductRole.Part || entry == null
                ? string.Empty
                : ComputeHash(Path.Combine(projectDirectory, entry.FileName));
            recorded.Add(new ImportSourceProduct(product.AssetId, product.Role, product.SourceName, hash, product.Created));
        }

        return new ImportSourceRecord(source.Id, materialTemplate, recorded.Distinct().ToList());
    }

    /// <summary>The hash of a file, as <see cref="ComputeHash(string, byte[])"/>; empty when there is no file.</summary>
    public static string ComputeHash(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return string.Empty;
        }

        try
        {
            return ComputeHash(filePath, File.ReadAllBytes(filePath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // As unknown as a missing one: a reimport then keeps the file.
            return string.Empty;
        }
    }

    /// <summary>
    /// The SHA-256, in lower case hexadecimal, of the content of <paramref name="filePath"/>. The text files the engine writes
    /// for a model are hashed with LF line endings, so that git checking them out with CRLF does not make them look changed;
    /// every other file is hashed byte for byte. Use it for any content compared with a recorded hash.
    /// </summary>
    public static string ComputeHash(string filePath, byte[] content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(content);

        string extension = Path.GetExtension(filePath);
        if (TextExtensions.Contains(extension))
        {
            content = WithoutCarriageReturns(content);
        }

        return Convert.ToHexStringLower(SHA256.HashData(content));
    }

    // A carriage return before a line feed; alone it is part of the content.
    private static byte[] WithoutCarriageReturns(byte[] content)
    {
        var kept = new byte[content.Length];
        int length = 0;
        for (int i = 0; i < content.Length; i++)
        {
            if (content[i] != '\r' || i + 1 >= content.Length || content[i + 1] != '\n')
            {
                kept[length++] = content[i];
            }
        }

        return kept.AsSpan(0, length).ToArray();
    }

    /// <summary>
    /// Writes the records of an import and the path of the file each source came from. Never throws for a file it cannot
    /// read or write: the import stays, and the returned warnings say what was not remembered.
    /// </summary>
    public static IReadOnlyList<string> Save(string projectDirectory,
        IReadOnlyList<(ImportSourceRecord Record, string OriginalPath)> imports)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentNullException.ThrowIfNull(imports);

        var warnings = new List<string>();
        if (imports.Count == 0)
        {
            return warnings;
        }

        SaveLocalPaths(projectDirectory, imports, warnings);
        SaveRecords(projectDirectory, imports, warnings);
        return warnings;
    }

    /// <summary>Remembers where the source of a reimport was read from; the warnings say when it is not.</summary>
    internal static IReadOnlyList<string> SaveOriginalPath(string projectDirectory, Guid sourceId, string originalPath)
    {
        var warnings = new List<string>();
        var record = new ImportSourceRecord(sourceId, string.Empty, Array.Empty<ImportSourceProduct>(), 0);
        SaveLocalPaths(projectDirectory, [(record, originalPath)], warnings);
        return warnings;
    }

    /// <summary>
    /// Reads the records of a project. False, with the reason, when the file cannot be read or comes from a newer editor; a
    /// project without the file has no record.
    /// </summary>
    public static bool TryLoadRecords(string projectDirectory, out IReadOnlyList<ImportSourceRecord> records, out string? error)
    {
        records = Array.Empty<ImportSourceRecord>();
        if (!TryLoad(GetPath(projectDirectory), out var root, out error))
        {
            return false;
        }

        if (root == null)
        {
            return true;
        }

        var read = new List<ImportSourceRecord>();
        var bySource = new Dictionary<Guid, ImportSourceRecord>();
        try
        {
            foreach (var source in Objects(root, "sources"))
            {
                var record = new ImportSourceRecord(Id(source, "id"), Text(source, "material_template"), Objects(source, "products")
                    .Select(product => new ImportSourceProduct(Id(product, "id"), Text(product, "role"), Text(product, "name"),
                        Text(product, "hash"), Flag(product, "created")))
                    .Distinct()
                    .ToList(), Number(source, "next_slot_index"));
                if (record.Products.DistinctBy(product => (product.AssetId, product.Role, product.SourceName)).Count() != record.Products.Count)
                {
                    throw new FormatException($"A product of the source {record.SourceId} is listed twice with two contents.");
                }

                if (!bySource.TryGetValue(record.SourceId, out var known))
                {
                    bySource.Add(record.SourceId, record);
                    read.Add(record);
                }
                else if (!IsSame(known, record))
                {
                    throw new FormatException($"The source {record.SourceId} is listed twice with two contents.");
                }
            }
        }
        catch (FormatException exception)
        {
            error = $"'{GetPath(projectDirectory)}' cannot be read: {exception.Message}";
            return false;
        }

        records = read;
        return true;
    }

    /// <summary>The records that produced an asset, or whose source it is. Empty when nothing is known or readable.</summary>
    public static IReadOnlyList<ImportSourceRecord> FindRecords(string projectDirectory, Guid assetId)
    {
        TryLoadRecords(projectDirectory, out var records, out _);
        return records.Where(record => record.SourceId == assetId
                || record.Products.Any(product => product.AssetId == assetId && product.Role != ImportedProductRole.Part))
            .ToList();
    }

    /// <summary>The full path the source was imported from on this computer; null when it is not known here.</summary>
    public static string? FindOriginalPath(string projectDirectory, Guid sourceId)
    {
        return TryLoadPaths(GetLocalPath(projectDirectory), out var paths, out _)
            ? (string?)paths?[sourceId.ToString()]
            : null;
    }

    // The paths of the local file; null when there is no file. False when the file holds anything else than texts.
    private static bool TryLoadPaths(string path, out JObject? paths, out string? error)
    {
        paths = null;
        if (!TryLoad(path, out var root, out error))
        {
            return false;
        }

        if (root == null)
        {
            return true;
        }

        if (root["paths"] is not JObject read || read.Properties().Any(property => property.Value.Type != JTokenType.String))
        {
            error = $"'{path}' has no list of paths.";
            return false;
        }

        paths = read;
        return true;
    }

    // Two records that say the same thing, their products compared one by one.
    internal static bool IsSame(ImportSourceRecord? first, ImportSourceRecord? second)
        => first == null || second == null
            ? first == null && second == null
            : (first with { Products = second.Products }).Equals(second) && first.Products.SequenceEqual(second.Products);

    private static IEnumerable<JObject> Objects(JObject owner, string name)
    {
        if (owner[name] is not JArray array || array.Any(element => element is not JObject))
        {
            throw new FormatException($"'{name}' is not a list of objects.");
        }

        return array.Cast<JObject>();
    }

    private static string Text(JObject owner, string name)
        => owner[name] is { Type: JTokenType.String } value
            ? (string)value!
            : throw new FormatException($"'{name}' is not a text.");

    private static bool Flag(JObject owner, string name)
        => owner[name] is { Type: JTokenType.Boolean } value
            ? (bool)value
            : throw new FormatException($"'{name}' is not true or false.");

    // A count that may be absent, then 0.
    private static int Number(JObject owner, string name)
    {
        if (owner[name] is not { } value)
        {
            return 0;
        }

        return value is JValue { Type: JTokenType.Integer, Value: long number } && number is >= 0 and <= int.MaxValue
            ? (int)number
            : throw new FormatException($"'{name}' is not a positive whole number.");
    }

    private static Guid Id(JObject owner, string name) => Guid.Parse(Text(owner, name));

    private static void SaveLocalPaths(string projectDirectory,
        IReadOnlyList<(ImportSourceRecord Record, string OriginalPath)> imports, List<string> warnings)
    {
        string path = GetLocalPath(projectDirectory);
        try
        {
            if (!TryLoadPaths(path, out var known, out var error))
            {
                warnings.Add($"The path of the imported file is not remembered. {error}");
                return;
            }

            // Before the path is written anywhere: it must never be in a file git tracks.
            string directory = Path.GetDirectoryName(path)!;
            if (!TryEnsureIgnored(directory))
            {
                warnings.Add("The path of the imported file is not remembered. "
                             + $"'{Path.Combine(directory, IgnoreFileName)}' is not UTF-8 text, and git would take the path.");
                return;
            }

            var paths = known ?? new JObject();
            foreach (var import in imports)
            {
                paths[import.Record.SourceId.ToString()] = Path.GetFullPath(import.OriginalPath);
            }

            Write(path, new JObject
            {
                ["version"] = Version,
                ["paths"] = new JObject(paths.Properties().OrderBy(property => property.Name, StringComparer.Ordinal)),
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warnings.Add($"The path of the imported file is not remembered: {exception.Message}");
        }
    }

    private static void SaveRecords(string projectDirectory,
        IReadOnlyList<(ImportSourceRecord Record, string OriginalPath)> imports, List<string> warnings)
    {
        try
        {
            if (!TryLoadRecords(projectDirectory, out var existing, out var error))
            {
                warnings.Add($"The source of the import is not remembered. {error}");
                return;
            }

            var records = existing.ToDictionary(record => record.SourceId);
            foreach (var import in imports)
            {
                records[import.Record.SourceId] = import.Record;
            }

            Write(GetPath(projectDirectory), ToJson(records.Values));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warnings.Add($"The source of the import is not remembered: {exception.Message}");
        }
    }

    /// <summary>
    /// The content <c>ImportSources.json</c> takes when the record of one source is set, or removed with a null record,
    /// and the record it had before. False, with the reason, when the file cannot be read.
    /// </summary>
    internal static bool TryBuildRecords(string projectDirectory, Guid sourceId, ImportSourceRecord? record,
        out byte[] content, out ImportSourceRecord? previous, out string? error)
    {
        content = Array.Empty<byte>();
        previous = null;
        if (!TryLoadRecords(projectDirectory, out var existing, out error))
        {
            return false;
        }

        var records = existing.ToDictionary(entry => entry.SourceId);
        records.TryGetValue(sourceId, out previous);
        if (record == null)
        {
            records.Remove(sourceId);
        }
        else
        {
            records[sourceId] = record;
        }

        content = Encoding.UTF8.GetBytes(ToJson(records.Values).ToString(Formatting.Indented));
        return true;
    }

    private static JObject ToJson(IEnumerable<ImportSourceRecord> records)
    {
        var sources = records
                .OrderBy(record => record.SourceId.ToString(), StringComparer.Ordinal)
                .Select(record =>
                {
                    var source = new JObject
                    {
                        ["id"] = record.SourceId.ToString(),
                        ["material_template"] = record.MaterialTemplate,
                    };
                    if (record.NextSlotIndex > 0)
                    {
                        source["next_slot_index"] = record.NextSlotIndex;
                    }

                    source["products"] = new JArray(record.Products.Select(product => new JObject
                    {
                        ["id"] = product.AssetId.ToString(),
                        ["role"] = product.Role,
                        ["name"] = product.SourceName,
                        ["hash"] = product.Hash,
                        ["created"] = product.Created,
                    }));
                    return source;
                });
        return new JObject { ["version"] = Version, ["sources"] = new JArray(sources) };
    }

    // A missing file is a null root.
    private static bool TryLoad(string path, out JObject? root, out string? error)
    {
        root = null;
        error = null;
        if (!File.Exists(path))
        {
            return true;
        }

        try
        {
            var read = Parse(File.ReadAllText(path));
            if (read["version"] is not { Type: JTokenType.Integer } version || (int)version < 1)
            {
                error = $"'{path}' has no version.";
                return false;
            }

            if ((int)version > Version)
            {
                error = $"'{path}' was written by a newer editor (version {(int)version}).";
                return false;
            }

            root = read;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
            or OverflowException)
        {
            error = $"'{path}' cannot be read: {exception.Message}";
            return false;
        }
    }

    // Like JObject.Parse, but a text stays a text even when it looks like a date, and a key given twice is refused.
    private static JObject Parse(string text)
    {
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
        var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment)
            {
                throw new JsonReaderException("Text follows the end of the document.");
            }
        }

        return root;
    }

    // The lines and line ending of an existing .gitignore are kept. False when it is not UTF-8 text: it is left alone.
    private static bool TryEnsureIgnored(string directory)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, IgnoreFileName);
        string text;
        try
        {
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : Array.Empty<byte>();
            text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        // UTF-16 without its mark decodes as UTF-8, with null characters.
        if (text.Contains('\0'))
        {
            return false;
        }

        var lines = text.Split('\n').Select(line => line.TrimEnd()).ToList();
        int ignored = lines.FindLastIndex(line => line is IgnoreLine or "/" + IgnoreLine);
        // A "!" rule after it could take the file back.
        if (ignored >= 0 && !lines.Skip(ignored + 1).Any(line => line.StartsWith('!')))
        {
            return true;
        }

        string newLine = text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : Environment.NewLine;
        string separator = text.Length == 0 || text.EndsWith('\n') ? string.Empty : newLine;
        // Appended, so that what is there is not rewritten.
        File.AppendAllText(path, separator + IgnoreLine + newLine, new UTF8Encoding(false));
        return true;
    }

    // Written beside the file, then exchanged with it: a file of the project is never half written.
    private static void Write(string path, JObject root)
    {
        string temporaryPath = path + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, root.ToString(Formatting.Indented));
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
