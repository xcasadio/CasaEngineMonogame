using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>
/// The model a file of the project can be reimported into: the copy of its source, the model that source made, and what is
/// known of it (ADR-0514). When nothing may be guessed, <see cref="Refusal"/> says why.
/// </summary>
public sealed record ModelReimportTarget(Guid SourceId, Guid ModelId, bool IsRigged, bool HasRecord, string? Refusal)
{
    private static readonly string[] SourceExtensions = [".gltf", ".glb", ".fbx", ".dae", ".obj"];

    /// <summary>Null for a file that is neither a model nor the source of one.</summary>
    public static ModelReimportTarget? Find(string fullPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        string? projectDirectory = EngineEnvironment.ProjectPath;
        if (projectDirectory == null)
        {
            return null;
        }

        var entry = AssetCatalog.GetByFileName(Path.GetRelativePath(projectDirectory, fullPath));
        if (entry == null)
        {
            return null;
        }

        string extension = Path.GetExtension(entry.FileName);
        bool isStatic = Is(extension, Constants.FileNameExtensions.StaticModel);
        bool isModel = isStatic || Is(extension, Constants.FileNameExtensions.Model);
        if (!isModel && !SourceExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        // An unreadable file of records is for the reimport to say.
        ImportSourceStore.TryLoadRecords(projectDirectory, out var records, out _);
        return isModel
            ? FindFromModel(projectDirectory, entry, !isStatic, records)
            : FindFromSource(projectDirectory, entry, records);
    }

    private static ModelReimportTarget? FindFromSource(string projectDirectory, AssetInfo source,
        IReadOnlyList<ImportSourceRecord> records)
    {
        var record = records.FirstOrDefault(candidate => candidate.SourceId == source.Id && candidate.Products.Count > 0);
        if (record != null)
        {
            var made = record.Products.FirstOrDefault(product => product.Role is ImportedProductRole.StaticModel or ImportedProductRole.Model);
            return made == null
                ? null
                : new ModelReimportTarget(source.Id, made.AssetId, made.Role == ImportedProductRole.Model, true, null);
        }

        // Without a record, the model of the same name that no other source holds.
        string full = Path.Combine(projectDirectory, source.FileName);
        var models = new[] { Constants.FileNameExtensions.StaticModel, Constants.FileNameExtensions.Model }
            .Select(extension => AssetCatalog.GetByFileName(Path.GetRelativePath(projectDirectory, Path.ChangeExtension(full, extension))))
            .Where(model => model != null && !records.Any(other => Holds(other, model.Id)))
            .Select(model => model!)
            .ToList();
        if (models.Count == 0)
        {
            return null;
        }

        return new ModelReimportTarget(source.Id, models[0].Id, Is(Path.GetExtension(models[0].FileName), Constants.FileNameExtensions.Model), false,
            models.Count == 1 ? null : $"'{Path.GetFileName(source.FileName)}' may have made {Names(models)}: reimport from the model to choose.");
    }

    private static ModelReimportTarget? FindFromModel(string projectDirectory, AssetInfo model, bool isRigged,
        IReadOnlyList<ImportSourceRecord> records)
    {
        var holders = records.Where(record => Holds(record, model.Id) && AssetCatalog.Get(record.SourceId) != null).ToList();
        if (holders.Count > 0)
        {
            return new ModelReimportTarget(holders[0].SourceId, model.Id, isRigged, true,
                holders.Count == 1
                    ? null
                    : $"Several sources made '{Path.GetFileName(model.FileName)}': {Names(holders.Select(record => AssetCatalog.Get(record.SourceId)!))}. Reimport from one of them.");
        }

        string full = Path.Combine(projectDirectory, model.FileName);
        var geometry = isRigged ? ReadGeometry(full) : null;
        string directory = Path.GetDirectoryName(full)!;
        string stem = Path.GetFileNameWithoutExtension(full);
        var sources = !Directory.Exists(directory)
            ? new List<AssetInfo>()
            : Directory.EnumerateFiles(directory)
                .Where(path => SourceExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
                    && Is(Path.GetFileNameWithoutExtension(path), stem))
                .Select(path => AssetCatalog.GetByFileName(Path.GetRelativePath(projectDirectory, path)))
                .Where(entry => entry != null && records.All(record => record.SourceId != entry.Id))
                .Select(entry => entry!)
                .ToList();
        if (geometry != null && SourceExtensions.Contains(Path.GetExtension(geometry.FileName), StringComparer.OrdinalIgnoreCase))
        {
            if (!Is(Path.GetExtension(geometry.FileName), ".glb"))
            {
                // A copy of the source that the game reads itself.
                if (sources.All(entry => entry.Id != geometry.Id) && records.All(record => record.SourceId != geometry.Id))
                {
                    sources.Add(geometry);
                }
            }
            else if (sources.Any(entry => entry.Id != geometry.Id))
            {
                // A .glb beside another source of that name was converted from it.
                sources.RemoveAll(entry => entry.Id == geometry.Id);
            }
            else if (sources.Count == 0 && records.All(record => record.SourceId != geometry.Id))
            {
                sources.Add(geometry);
            }
        }

        if (sources.Count == 0)
        {
            return null;
        }

        return new ModelReimportTarget(sources[0].Id, model.Id, isRigged, false,
            sources.Count == 1
                ? null
                : $"Nothing says which source made '{Path.GetFileName(model.FileName)}': {Names(sources)}. Keep only one of them in the folder, or move the others.");
    }

    private static AssetInfo? ReadGeometry(string modelPath)
    {
        try
        {
            return File.Exists(modelPath) && Guid.TryParse((string?)JObject.Parse(File.ReadAllText(modelPath))["geometry_asset_id"], out var id)
                ? AssetCatalog.Get(id)
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // The reimport reads the model again and says what is wrong with it.
            return null;
        }
    }

    private static bool Holds(ImportSourceRecord record, Guid modelId)
        => record.Products.Any(product => product.AssetId == modelId
            && product.Role is ImportedProductRole.StaticModel or ImportedProductRole.Model);

    private static string Names(IEnumerable<AssetInfo> entries)
        => string.Join(", ", entries.Select(entry => $"'{Path.GetFileName(entry.FileName)}'").Order(StringComparer.OrdinalIgnoreCase));

    private static bool Is(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
