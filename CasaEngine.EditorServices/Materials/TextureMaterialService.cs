using CasaEngine.Core.Serialization;
using CasaEngine.Engine;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using Newtonsoft.Json;

namespace CasaEngine.EditorServices.Materials;

/// <summary>The material that shows a texture, made beside it when a texture is dropped on an object (ADR-0539).</summary>
public static class TextureMaterialService
{
    private const string BaseColorTexture = "base_color_texture";

    /// <summary>
    /// The id of a material beside <paramref name="texture"/>, named after it, whose base colour is that texture: an existing
    /// one, else a new <c>lit-diffuse</c> one at the first free name. A file is never written over. A material
    /// <paramref name="hasUnsavedChanges"/> answers true for is not reused: its file no longer tells what it shows.
    /// </summary>
    /// <exception cref="IOException">The material or the catalog cannot be written; nothing is left behind.</exception>
    /// <exception cref="UnauthorizedAccessException">Likewise.</exception>
    public static Guid GetOrCreate(AssetInfo texture, Func<Guid, bool>? hasUnsavedChanges = null)
    {
        ArgumentNullException.ThrowIfNull(texture);

        string folder = Path.GetDirectoryName(texture.FileName) ?? string.Empty;
        string baseName = Path.GetFileNameWithoutExtension(texture.FileName);
        for (int number = 1; ; number++)
        {
            string name = number == 1 ? baseName : $"{baseName}-{number}";
            string fileName = Path.Combine(folder, name + Constants.FileNameExtensions.Material);
            string fullPath = Path.Combine(EngineEnvironment.ProjectPath, fileName);
            AssetInfo? known = AssetCatalog.GetByFileName(fileName) ?? AssetCatalog.GetByFileName(fileName.Replace('\\', '/'));
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath) && known == null)
            {
                return Create(name, fileName, fullPath, texture.Id);
            }

            if (known != null && File.Exists(fullPath) && hasUnsavedChanges?.Invoke(known.Id) != true
                && Shows(fullPath, texture.Id))
            {
                return known.Id;
            }
        }
    }

    private static bool Shows(string fullPath, Guid textureId)
    {
        try
        {
            var material = new MaterialAsset();
            MaterialAssetJsonSerializer.Load(material, JsonHelper.ParseObject(File.ReadAllText(fullPath)));
            return material.TryGetPropertyValue(BaseColorTexture, out var value)
                && value.TryGetTextureId(out Guid shown) && shown == textureId;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            // Not a material this can read: it is left alone and another name is taken.
            return false;
        }
    }

    private static Guid Create(string name, string fileName, string fullPath, Guid textureId)
    {
        // A name the catalog gives to another asset would take its place in the lookups by name.
        string assetName = name;
        for (int number = 1; AssetCatalog.Get(assetName) != null; number++)
        {
            assetName = number == 1 ? $"{name} material" : $"{name} material {number}";
        }

        var material = new MaterialAsset("lit-diffuse") { Name = assetName, FileName = fileName };
        material.AssetId = material.Id;
        material.SetPropertyValue(BaseColorTexture, MaterialValue.FromTextureId(textureId));
        try
        {
            EditorAssetWriterService.SaveAsset(fileName, material);
            EditorAssetCatalogService.AddAndSave(material);
        }
        catch
        {
            SafeFileWrite.TryDelete(fullPath);
            throw;
        }

        return material.Id;
    }
}
