using System.Text;
using System.Text.Json;
using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Assets;

public static class AssetCatalog
{
    private static readonly Dictionary<Guid, AssetInfo> _assetInfos = new();
    private static readonly Dictionary<string, AssetInfo> _assetInfosByName = new();
    private static readonly Dictionary<string, AssetInfo> _assetInfosByFileName = new();

    // The names already reported; see ReportNameLookups.
    private static readonly HashSet<string> _reportedNames = new();

    public static bool IsLoaded { get; private set; }

    /// <summary>
    /// When true, <see cref="Get(string)"/> and <see cref="GetByFileName"/> write a warning, once for each name: a lookup by
    /// name finds the wrong asset, or none, after a rename, and it is invisible to the dependency report (ADR-0603). The
    /// engine reads the names written in the files of a project without it. Off by default; the launcher turns it on in a
    /// build that has the debug tools.
    /// </summary>
    public static bool ReportNameLookups { get; set; }

    public static IEnumerable<AssetInfo> AssetInfos => _assetInfos.Values;

    internal static void AddInternal(AssetInfo assetInfo)
    {
        AddEntry(assetInfo);

        Logs.WriteTrace($"Add asset Id:{assetInfo.Id}, Name:{assetInfo.Name}, FileName:{assetInfo.FileName}");
    }

    private static void AddEntry(AssetInfo assetInfo)
    {
        NormalizeAssetInfo(assetInfo);
        _assetInfos.Add(assetInfo.Id, assetInfo);
        _assetInfosByName[assetInfo.Name] = assetInfo;
        _assetInfosByFileName[assetInfo.FileName] = assetInfo;
    }

    public static AssetInfo Get(Guid guid)
    {
        _assetInfos.TryGetValue(guid, out var assetInfo);
        return assetInfo;
    }

    public static AssetInfo Get(string name)
    {
        ReportNameLookup(name);
        return Find(name);
    }

    public static AssetInfo GetByFileName(string fileName)
    {
        ReportNameLookup(fileName);
        return FindByFileName(fileName);
    }

    /// <summary><see cref="Get(string)"/> for a name read from a file of the project: never reported.</summary>
    internal static AssetInfo Find(string name)
    {
        _assetInfosByName.TryGetValue(name, out var assetInfo);
        return assetInfo;
    }

    /// <summary><see cref="GetByFileName"/> for a name read from a file of the project: never reported.</summary>
    internal static AssetInfo FindByFileName(string fileName)
    {
        _assetInfosByFileName.TryGetValue(fileName, out var assetInfo);
        return assetInfo;
    }

    public static void Load(string fileName)
    {
        // Read aside: a file that cannot be read entirely leaves the current catalog as it is.
        var read = new Dictionary<Guid, AssetInfo>();
        int count;
        try
        {
            count = ParseAssetInfos(File.ReadAllBytes(fileName), fileName, read);
        }
        // InvalidOperationException: the reader cannot transcode a text that is not UTF-8. The errors of the file system
        // name the file themselves.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"Asset catalog {fileName} is not valid JSON: {exception.Message}", exception);
        }

        ClearInternal();
        foreach (var assetInfo in read.Values)
        {
            AddEntry(assetInfo);
        }

        IsLoaded = true;
        Logs.WriteInfo($"Asset catalog loaded: {count} assets from {fileName}");
    }

    private static int ParseAssetInfos(byte[] fileBytes, string fileName, Dictionary<Guid, AssetInfo> read)
    {
        var jsonBytes = fileBytes.AsSpan();
        if (jsonBytes.StartsWith(Encoding.UTF8.Preamble))
        {
            jsonBytes = jsonBytes[Encoding.UTF8.Preamble.Length..];
        }

        var readerOptions = new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        var reader = new Utf8JsonReader(jsonBytes, readerOptions);

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new InvalidDataException($"Asset catalog root must be a JSON object: {fileName}");
        }

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (!reader.ValueTextEquals("asset_infos"u8))
            {
                reader.Skip();
                continue;
            }

            reader.Read();
            if (reader.TokenType != JsonTokenType.StartArray)
            {
                // Read as an empty catalogue, the next save would drop every entry of the file.
                throw new InvalidDataException($"Asset catalog 'asset_infos' must be a list: {fileName}");
            }

            return ReadAssetInfoArray(ref reader, fileName, read);
        }

        return 0;
    }

    private static int ReadAssetInfoArray(ref Utf8JsonReader reader, string fileName, Dictionary<Guid, AssetInfo> read)
    {
        var count = 0;
        var entry = 0;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            entry++;
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                reader.Skip();
                continue;
            }

            if (AddReadEntry(ReadAssetInfo(ref reader, fileName, entry), fileName, read))
            {
                count++;
            }
        }

        return count;
    }

    // Two equal entries are the common trace of a merge: one is kept. Two assets under one id are refused, since keeping
    // one would drop the other at the next save.
    private static bool AddReadEntry(AssetInfo assetInfo, string fileName, Dictionary<Guid, AssetInfo> read)
    {
        NormalizeAssetInfo(assetInfo);
        if (read.TryAdd(assetInfo.Id, assetInfo))
        {
            return true;
        }

        var existing = read[assetInfo.Id];
        if (existing.Name == assetInfo.Name && existing.FileName == assetInfo.FileName && existing.AssetType == assetInfo.AssetType)
        {
            Logs.WriteWarning($"Asset catalog {fileName}: the entry '{assetInfo.Name}' ({assetInfo.Id}) is listed twice; one is kept.");
            return false;
        }

        throw new InvalidDataException(
            $"Asset catalog {fileName}: the id {assetInfo.Id} is shared by '{existing.Name}' ({existing.FileName}) and '{assetInfo.Name}' ({assetInfo.FileName}).");
    }

    private static AssetInfo ReadAssetInfo(ref Utf8JsonReader reader, string fileName, int entry)
    {
        var id = Guid.Empty;
        var hasId = false;
        string name = null;
        string assetFileName = null;
        string assetType = null;

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("id"u8))
            {
                reader.Read();
                var value = ReadString(ref reader, fileName, entry, "id");
                if (!Guid.TryParse(value, out id))
                {
                    throw new InvalidDataException($"Asset catalog {fileName}, entry {entry}: 'id' is not a GUID: '{value}'.");
                }

                hasId = true;
            }
            else if (reader.ValueTextEquals("name"u8))
            {
                reader.Read();
                name = ReadString(ref reader, fileName, entry, "name");
            }
            else if (reader.ValueTextEquals("file_name"u8))
            {
                reader.Read();
                assetFileName = ReadString(ref reader, fileName, entry, "file_name");
            }
            else if (reader.ValueTextEquals("asset_type"u8))
            {
                reader.Read();
                assetType = ReadString(ref reader, fileName, entry, "asset_type");
            }
            else
            {
                reader.Skip();
            }
        }

        if (!hasId)
        {
            throw new InvalidDataException($"Asset catalog {fileName}, entry {entry}: asset info without 'id'.");
        }

        return new AssetInfo(id)
        {
            Name = name ?? string.Empty,
            FileName = assetFileName ?? string.Empty,
            AssetType = assetType ?? string.Empty,
        };
    }

    private static string ReadString(ref Utf8JsonReader reader, string fileName, int entry, string key)
    {
        if (reader.TokenType is JsonTokenType.String or JsonTokenType.Null)
        {
            return reader.GetString();
        }

        var value = Encoding.UTF8.GetString(reader.ValueSpan);
        throw new InvalidDataException($"Asset catalog {fileName}, entry {entry}: '{key}' is not a text: {value}.");
    }

    internal static void AddInternal(Guid id, string name, string fileName)
    {
        var assetInfo = new AssetInfo(id)
        {
            Name = name,
            FileName = fileName,
            AssetType = AssetInfo.InferAssetType(fileName),
        };

        AddInternal(assetInfo);
    }

    internal static bool RemoveInternal(Guid id, out AssetInfo assetInfo)
    {
        if (!_assetInfos.TryGetValue(id, out var existingAssetInfo))
        {
            assetInfo = null;
            return false;
        }

        assetInfo = existingAssetInfo;

        Logs.WriteTrace($"Remove asset Id:{assetInfo.Id}, Name:{assetInfo.Name}, FileName:{assetInfo.FileName}");
        _assetInfos.Remove(id);
        ReleaseName(assetInfo, assetInfo.Name);
        ReleaseFileName(assetInfo);
        return true;
    }

    internal static void ClearInternal()
    {
        Logs.WriteTrace("Clear all assets");

        _assetInfos.Clear();
        _assetInfosByName.Clear();
        _assetInfosByFileName.Clear();
        lock (_reportedNames)
        {
            _reportedNames.Clear();
        }

        IsLoaded = false;
        MaterialDefinitionRegistry.ForgetProjectDefinitions();
    }

    /// <summary>Reports a name that game code gave; see <see cref="ReportNameLookups"/>.</summary>
    internal static void ReportNameLookup(string name)
    {
        // Nothing but this test when it is off: lookups happen during a game.
        if (!ReportNameLookups || name == null)
        {
            return;
        }

        lock (_reportedNames)
        {
            if (!_reportedNames.Add(name))
            {
                return;
            }
        }

        Logs.WriteWarning($"Asset looked up by name from game code: '{name}'. A rename breaks such a lookup; use the asset id.");
    }

    internal static bool CanRenameInternal(string newName)
    {
        return !_assetInfos.Any(x => string.Equals(x.Value.Name, newName, StringComparison.InvariantCultureIgnoreCase));
    }

    internal static bool RenameInternal(Guid id, string newName, out AssetInfo assetInfo, out string oldName)
    {
        assetInfo = Get(id);
        oldName = null;

        if (assetInfo == null)
        {
            Logs.WriteError($"Rename Entity : The id '{id}' is not present in the catalog. (new name is {newName})");
            return false;
        }

        oldName = assetInfo.Name;
        assetInfo.Name = newName;
        ReleaseName(assetInfo, oldName);
        _assetInfosByName[newName] = assetInfo;

        return true;
    }

    internal static string RenameInternal(AssetInfo assetInfo, string newName)
    {
        var oldName = assetInfo.Name;
        assetInfo.Name = newName;
        ReleaseName(assetInfo, oldName);
        _assetInfosByName[newName] = assetInfo;

        return oldName;
    }

    /// <summary>
    /// Takes <paramref name="assetInfo"/> off <paramref name="name"/>, which it no longer has or no longer is in the catalog
    /// to have. Several assets may carry a name: when the name pointed to this one, the homonym listed last takes it, the one a
    /// reload of the saved catalog would give it to (a save keeps homonyms in the order of <see cref="AssetInfos"/>, a load keeps the last).
    /// </summary>
    private static void ReleaseName(AssetInfo assetInfo, string name)
    {
        if (!_assetInfosByName.TryGetValue(name, out var indexed) || !ReferenceEquals(indexed, assetInfo))
        {
            return;
        }

        _assetInfosByName.Remove(name);

        AssetInfo heir = null;
        foreach (var other in _assetInfos.Values)
        {
            if (!ReferenceEquals(other, assetInfo) && string.Equals(other.Name, name, StringComparison.Ordinal))
            {
                heir = other;
            }
        }

        if (heir != null)
        {
            _assetInfosByName[name] = heir;
        }
    }

    // Same hand-over as ReleaseName, for the file name of an entry that left the catalog.
    private static void ReleaseFileName(AssetInfo assetInfo)
    {
        if (!_assetInfosByFileName.TryGetValue(assetInfo.FileName, out var indexed) || !ReferenceEquals(indexed, assetInfo))
        {
            return;
        }

        _assetInfosByFileName.Remove(assetInfo.FileName);

        foreach (var other in _assetInfos.Values)
        {
            if (string.Equals(other.FileName, assetInfo.FileName, StringComparison.Ordinal))
            {
                _assetInfosByFileName[assetInfo.FileName] = other;
            }
        }
    }

    private static void NormalizeAssetInfo(AssetInfo assetInfo)
    {
        assetInfo.Name = string.IsNullOrWhiteSpace(assetInfo.Name)
            ? Path.GetFileNameWithoutExtension(assetInfo.FileName)
            : assetInfo.Name;

        if (string.IsNullOrWhiteSpace(assetInfo.AssetType))
        {
            assetInfo.AssetType = AssetInfo.InferAssetType(assetInfo.FileName);
        }
    }
}