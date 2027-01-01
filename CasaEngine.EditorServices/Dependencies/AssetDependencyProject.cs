using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Framework.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>What the index and the report take from a project on disk.</summary>
public static class AssetDependencyProject
{
    /// <summary>The entries of <c>AssetInfos.json</c> in the order of the file, which decides what a name finds.</summary>
    /// <exception cref="PublishException">The catalogue cannot be read.</exception>
    public static IReadOnlyList<AssetDependencyAsset> ReadCatalogue(string projectFolder)
    {
        var path = Path.Combine(projectFolder, PublishPlan.CatalogueFileName);
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var entries = JsonHelper.ParseObject(File.ReadAllText(path))["asset_infos"] as JArray
                ?? throw new PublishException($"{PublishPlan.CatalogueFileName} has no 'asset_infos' array.");
            var assets = new List<AssetDependencyAsset>(entries.Count);
            var ids = new HashSet<Guid>();
            foreach (var entry in entries.OfType<JObject>())
            {
                if (!Guid.TryParse((string?)entry["id"], out var id))
                {
                    throw new PublishException($"{PublishPlan.CatalogueFileName} has an entry without an id.");
                }

                var file = (string?)entry["file_name"] ?? string.Empty;
                var name = (string?)entry["name"];
                // The same defaults and the same handling of a repeated entry as the catalogue of the engine.
                if (ids.Add(id))
                {
                    assets.Add(new AssetDependencyAsset(
                        id, string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(file) : name, file));
                }
            }

            return assets;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidCastException)
        {
            throw new PublishException($"{PublishPlan.CatalogueFileName} cannot be read: {exception.Message}", exception);
        }
    }

    /// <summary>The scripts and runtime plugin assemblies the project file names, built or not.</summary>
    /// <exception cref="PublishException">The project file or a plugin cannot be read.</exception>
    public static IReadOnlyList<string> ReadAssemblies(string projectFile)
    {
        projectFile = Path.GetFullPath(projectFile);
        return PublishScripts.FindModules(projectFile, Path.GetDirectoryName(projectFile)!)
            .Select(module => module.AssemblyPath)
            .ToList();
    }

    // What the game starts from: the project file, the worlds, the plugins and the scripts.
    internal static bool IsRoot(string relativePath, string projectFileName)
    {
        var extension = Path.GetExtension(relativePath);
        return string.Equals(relativePath, projectFileName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, Constants.FileNameExtensions.World, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, Constants.FileNameExtensions.Plugin, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".cs", StringComparison.OrdinalIgnoreCase);
    }
}
