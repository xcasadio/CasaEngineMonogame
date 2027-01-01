using System.Text;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

public static class EditorAssetCatalogService
{
    public static IEnumerable<AssetInfo> AssetInfos => AssetCatalog.AssetInfos;

    public static event EventHandler<AssetInfo>? AssetAdded;
    public static event EventHandler<AssetInfo>? AssetRemoved;
    public static event EventHandler<Core.Design.EventArgs<AssetInfo, string>>? AssetRenamed;
    public static event EventHandler? AssetCleared;

    public static void Add(AssetInfo assetInfo)
    {
        AssetCatalog.AddInternal(assetInfo);
        AssetAdded?.Invoke(null, assetInfo);
    }

    public static void Add(ObjectBase objectBase)
    {
        AssetCatalog.AddInternal(objectBase.Id, objectBase.Name, objectBase.FileName);
        var assetInfo = AssetCatalog.Get(objectBase.Id)!;
        AssetAdded?.Invoke(null, assetInfo);
    }

    public static void Add(Guid id, string name, string fileName)
    {
        AssetCatalog.AddInternal(id, name, fileName);
        var assetInfo = AssetCatalog.Get(id)!;
        AssetAdded?.Invoke(null, assetInfo);
    }

    /// <summary>
    /// Adds the entry of a new asset and saves the catalog. When the save fails (AssetInfos.json held by another program,
    /// for one) the entry is removed again and the exception goes to the caller.
    /// </summary>
    public static void AddAndSave(ObjectBase objectBase)
    {
        Add(objectBase);
        try
        {
            Save();
        }
        catch
        {
            if (AssetCatalog.RemoveInternal(objectBase.Id, out var assetInfo))
            {
                AssetRemoved?.Invoke(null, assetInfo!);
            }

            throw;
        }
    }

    public static bool TryRemoveEntry(Guid id, out AssetInfo? assetInfo)
        => AssetCatalog.RemoveInternal(id, out assetInfo);

    public static void RestoreEntry(AssetInfo assetInfo)
    {
        ArgumentNullException.ThrowIfNull(assetInfo);
        AssetCatalog.AddInternal(assetInfo);
    }

    public static void Remove(Guid id)
    {
        if (!AssetCatalog.RemoveInternal(id, out var assetInfo) || assetInfo == null)
        {
            return;
        }

        DeleteFile(assetInfo);
        Save();
        AssetRemoved?.Invoke(null, assetInfo);
    }

    public static bool CanRename(string newName) => AssetCatalog.CanRenameInternal(newName);

    public static bool Rename(Guid id, string newName)
    {
        if (!AssetCatalog.RenameInternal(id, newName, out var assetInfo, out var oldName)
            || assetInfo == null
            || oldName == null)
        {
            return false;
        }

        AssetRenamed?.Invoke(null, new Core.Design.EventArgs<AssetInfo, string>(assetInfo, oldName));
        return true;
    }

    public static void Rename(AssetInfo assetInfo, string newName)
    {
        var oldName = AssetCatalog.RenameInternal(assetInfo, newName);
        AssetRenamed?.Invoke(null, new Core.Design.EventArgs<AssetInfo, string>(assetInfo, oldName));
    }

    public static void Save()
    {
        string fileName = Path.Combine(EngineEnvironment.ProjectPath, "AssetInfos.json");
        SafeFileWrite.Write(fileName, Serialize([], new HashSet<Guid>()));
    }

    /// <summary>
    /// The bytes <see cref="Save"/> would write with <paramref name="added"/> in the catalog and without
    /// <paramref name="removed"/>, for a caller that writes the file itself; the catalog is not touched.
    /// </summary>
    public static byte[] Serialize(IReadOnlyList<AssetInfo> added, IReadOnlySet<Guid> removed)
    {
        using var text = new StringWriter();
        Write(text, AssetCatalog.AssetInfos.Where(info => !removed.Contains(info.Id)).Concat(added));
        return Encoding.UTF8.GetBytes(text.ToString());
    }

    private static void Write(TextWriter output, IEnumerable<AssetInfo> assetInfos)
    {
        JObject root = new();
        var assetInfoJArray = new JArray();

        // A fixed order, so that two branches that add assets seldom conflict (ADR-0633). By name and nothing else: the
        // sort is stable, so homonyms keep the order a look-up by name depends on (AssetCatalog keeps the last).
        foreach (var assetInfo in assetInfos.OrderBy(info => info.Name, StringComparer.OrdinalIgnoreCase))
        {
            var entityObject = new JObject();
            EditorJsonSaveHelper.SaveAssetInfo(assetInfo, entityObject);
            assetInfoJArray.Add(entityObject);
        }

        root.Add("asset_infos", assetInfoJArray);

        using JsonTextWriter writer = new(output) { Formatting = Formatting.Indented, CloseOutput = false };
        root.WriteTo(writer);
    }

    public static void Clear()
    {
        AssetCatalog.ClearInternal();
        AssetCleared?.Invoke(null, EventArgs.Empty);
    }

    private static void DeleteFile(AssetInfo assetInfo)
    {
        var fullFileName = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);
        if (File.Exists(fullFileName))
        {
            File.Delete(fullFileName);
        }
    }
}