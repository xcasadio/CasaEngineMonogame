using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.EditorServices.StaticModels;

/// <summary>Which files a static model is made of (ADR-0515).</summary>
public static class StaticModelDependencies
{
    /// <summary>
    /// True when one of <paramref name="changedAssetIds"/> is the model, or a material, a parent material, a texture or an
    /// image it depends on. An asset that cannot be read is skipped.
    /// </summary>
    public static bool Touches(StaticModel model, Guid modelAssetId, IReadOnlyCollection<Guid> changedAssetIds, AssetContentManager assets)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(changedAssetIds);
        ArgumentNullException.ThrowIfNull(assets);

        var changed = new HashSet<Guid>(changedAssetIds);
        changed.Remove(Guid.Empty);
        if (changed.Contains(modelAssetId))
        {
            return true;
        }

        var materials = new HashSet<Guid>();
        var textures = new HashSet<Guid>();
        foreach (StaticModelMesh mesh in model.Meshes)
        {
            materials.Add(mesh.MaterialAssetId);
            textures.Add(mesh.TextureAssetId);
            foreach (SubMesh subMesh in mesh.SubMeshes)
            {
                materials.Add(subMesh.MaterialAssetId);
            }
        }

        var pending = new Queue<Guid>(materials);
        while (pending.Count > 0)
        {
            Guid id = pending.Dequeue();
            if (id == Guid.Empty)
            {
                continue;
            }

            if (changed.Contains(id))
            {
                return true;
            }

            if (Read<MaterialAsset>(assets, id) is not { } material)
            {
                continue;
            }

            if (materials.Add(material.ParentMaterialAssetId))
            {
                pending.Enqueue(material.ParentMaterialAssetId);
            }

            AddTextures(material, textures);
        }

        foreach (Guid id in textures)
        {
            if (id != Guid.Empty
                && (changed.Contains(id) || Read<Texture>(assets, id) is { } texture && changed.Contains(texture.ImageAssetId)))
            {
                return true;
            }
        }

        return false;
    }

    // The values a material sets itself: those it inherits are added when its parent is read.
    private static void AddTextures(MaterialAsset material, HashSet<Guid> textures)
    {
        foreach (var value in material.PropertyValues.Values)
        {
            if (value.TryGetTextureId(out Guid textureId))
            {
                textures.Add(textureId);
            }
        }
    }

    private static T Read<T>(AssetContentManager assets, Guid id) where T : class
    {
        try
        {
            return assets.LoadCopy<T>(id);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
