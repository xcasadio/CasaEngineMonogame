using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework.Graphics;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Assets;

/// <summary>
/// ADR-0515: replaces the cached models, and what they are made of, by fresh instances read from disk, and gives them to the
/// components of the worlds that show them. An editor operation, between two frames: not for a hot path.
/// </summary>
internal static class ModelAssetReloader
{
    /// <summary>
    /// Reloads <paramref name="changedAssetIds"/> and every cached asset made of one of them. Everything new is loaded before a
    /// component changes: when a load fails, the cache is put back and the worlds keep the old instances.
    /// </summary>
    /// <param name="texturesChanged">Called before the new models are loaded when a texture or an image is reloaded, to drop
    /// what was compiled with the old ones.</param>
    public static void Reload(AssetContentManager assets, IReadOnlyCollection<Guid> changedAssetIds, IReadOnlyList<World> worlds,
        Action texturesChanged = null)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(changedAssetIds);
        ArgumentNullException.ThrowIfNull(worlds);

        HashSet<Guid> affected = FindAffected(assets, changedAssetIds, out bool hasTextures);
        var statics = new List<StaticModelComponent>();
        var skinned = new List<SkinnedMeshComponent>();
        var particles = new List<ParticleSystemComponent>();
        CollectUsers(worlds, affected, statics, skinned, particles);

        var evicted = new List<RetiredAsset>();
        foreach (Guid id in affected)
        {
            if (assets.Evict(id) is { } retired)
            {
                evicted.Add(retired);
            }
        }

        var preloaded = new List<IDisposable>();
        var swaps = new List<ParticleMeshSwap>();
        try
        {
            if (hasTextures)
            {
                texturesChanged?.Invoke();
            }

            Preload(assets, evicted, preloaded);
            foreach (ParticleSystemComponent particle in particles)
            {
                particle.PrepareMeshModelReload(affected, assets, swaps);
            }
        }
        catch
        {
            foreach (ParticleMeshSwap swap in swaps)
            {
                swap.Resources.Dispose();
            }

            ReleaseAll(preloaded);
            foreach (RetiredAsset retired in evicted)
            {
                assets.Restore(retired);
            }

            assets.FreeRetired();
            throw;
        }

        foreach (StaticModelComponent component in statics)
        {
            component.ReloadStaticModel();
        }

        foreach (SkinnedMeshComponent component in skinned)
        {
            component.ReloadSkinnedMesh();
        }

        foreach (ParticleMeshSwap swap in swaps)
        {
            swap.Apply();
        }

        ReleaseAll(preloaded);
        foreach (RetiredAsset retired in evicted)
        {
            assets.Retire(retired);
        }

        assets.FreeRetired();
    }

    private static HashSet<Guid> FindAffected(AssetContentManager assets, IReadOnlyCollection<Guid> changedAssetIds, out bool hasTextures)
    {
        var affected = new HashSet<Guid>(changedAssetIds);
        affected.Remove(Guid.Empty);

        bool added;
        do
        {
            added = false;
            foreach (var (id, asset) in assets.CachedAssets)
            {
                if (!affected.Contains(id) && IsMadeOf(asset, affected))
                {
                    added = affected.Add(id) || added;
                }
            }
        }
        while (added);

        hasTextures = false;
        foreach (Guid id in affected)
        {
            hasTextures |= assets.GetCached(id) is Texture or Texture2D;
        }

        // A model holds the textures of its materials without listing them: any of them may show a reloaded one.
        if (hasTextures)
        {
            foreach (var (id, asset) in assets.CachedAssets)
            {
                if (asset is StaticModel)
                {
                    affected.Add(id);
                }
            }
        }

        return affected;
    }

    private static bool IsMadeOf(object asset, HashSet<Guid> ids)
    {
        switch (asset)
        {
            case SkinnedMesh mesh:
                return ids.Contains(mesh.RiggedModelAssetId) || ids.Contains(mesh.SkeletonAssetId) || mesh.AnimationClipAssetIds.Any(ids.Contains);
            case StaticModel model:
                return model.ReferencesAnyMaterialAsset(ids) || model.Meshes.Any(modelMesh => ids.Contains(modelMesh.TextureAssetId));
            case Texture texture:
                return ids.Contains(texture.ImageAssetId);
            default:
                return false;
        }
    }

    private static void CollectUsers(IReadOnlyList<World> worlds, HashSet<Guid> affected, List<StaticModelComponent> statics,
        List<SkinnedMeshComponent> skinned, List<ParticleSystemComponent> particles)
    {
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var entities = new Stack<Entity>();

        void Visit(EntityComponent component)
        {
            if (component == null || !visited.Add(component))
            {
                return;
            }

            switch (component)
            {
                case StaticModelComponent { StaticModel: not null } model when affected.Contains(model.StaticModelAssetId):
                    statics.Add(model);
                    break;
                case SkinnedMeshComponent { SkinnedMesh: not null } mesh when affected.Contains(mesh.SkinnedMeshAssetId):
                    skinned.Add(mesh);
                    break;
                case ParticleSystemComponent particle:
                    particles.Add(particle);
                    break;
            }

            if (component is SceneComponent scene)
            {
                for (int index = 0; index < scene.Children.Count; index++)
                {
                    Visit(scene.Children[index]);
                }
            }
        }

        foreach (World world in worlds)
        {
            foreach (Entity root in world.Entities)
            {
                entities.Push(root);
            }
        }

        while (entities.Count > 0)
        {
            Entity entity = entities.Pop();
            if (!visited.Add(entity))
            {
                continue;
            }

            Visit(entity.RootComponent);
            for (int index = 0; index < entity.ComponentList.Count; index++)
            {
                Visit(entity.ComponentList[index]);
            }

            foreach (Entity child in entity.Children)
            {
                entities.Push(child);
            }
        }
    }

    // Loads and initialises the new models, which loads what they are made of: a broken file is found before anything changes.
    private static void Preload(AssetContentManager assets, List<RetiredAsset> evicted, List<IDisposable> preloaded)
    {
        foreach (RetiredAsset retired in evicted)
        {
            switch (retired.Asset)
            {
                case StaticModel:
                    var model = assets.Acquire<StaticModel>(retired.Id);
                    preloaded.Add(model);
                    model.Asset.Initialize(assets);
                    break;
                case SkinnedMesh:
                    var mesh = assets.Acquire<SkinnedMesh>(retired.Id);
                    preloaded.Add(mesh);
                    mesh.Asset.Initialize(assets);
                    break;
                case RiggedModel:
                    preloaded.Add(assets.Acquire<RiggedModel>(retired.Id));
                    break;
            }
        }
    }

    private static void ReleaseAll(List<IDisposable> handles)
    {
        foreach (IDisposable handle in handles)
        {
            handle.Dispose();
        }

        handles.Clear();
    }
}
