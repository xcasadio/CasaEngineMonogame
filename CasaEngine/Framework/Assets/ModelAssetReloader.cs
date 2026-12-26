using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Assets.Loaders;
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
    /// component changes: when a load fails, the caches are put back and the worlds keep the old instances. A component that
    /// cannot take its new model is left without one and logged.
    /// </summary>
    public static void Reload(AssetContentManager assets, IReadOnlyCollection<Guid> changedAssetIds, IReadOnlyList<World> worlds)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(changedAssetIds);
        ArgumentNullException.ThrowIfNull(worlds);

        HashSet<Guid> affected = FindAffected(assets, changedAssetIds, out bool hasTextures);
        var statics = new List<StaticModelComponent>();
        var skinned = new List<SkinnedMeshComponent>();
        var particles = new List<ParticleSystemComponent>();
        var otherStatics = new List<StaticModelComponent>();
        CollectUsers(worlds, affected, statics, skinned, particles, otherStatics);

        var changedMaterials = new List<Guid>();
        foreach (Guid id in changedAssetIds)
        {
            if (IsMaterial(assets, id))
            {
                changedMaterials.Add(id);
            }
        }

        var evicted = new List<RetiredAsset>();
        foreach (Guid id in affected)
        {
            if (assets.Evict(id) is { } retired)
            {
                evicted.Add(retired);
            }
        }

        // The compiled materials hold the old textures: they are set aside, not released, until everything is loaded.
        bool recompile = hasTextures || changedMaterials.Count > 0;
        MaterialCache materialCache = assets.RuntimeContext?.MaterialCache;
        MaterialCache.Snapshot oldMaterials = null;
        var oldAuthoringMaterials = new List<MaterialAsset>();

        var preloaded = new List<IDisposable>();
        var swaps = new List<ParticleMeshSwap>();
        try
        {
            if (recompile)
            {
                oldMaterials = materialCache?.Detach();
                var authoring = assets.RuntimeContext?.MaterialAuthoringCache;
                foreach (Guid id in changedMaterials)
                {
                    if (authoring != null && authoring.TryGet(id, out MaterialAsset old))
                    {
                        oldAuthoringMaterials.Add(old);
                        authoring.Invalidate(id);
                    }
                }
            }

            VerifyChanged(assets, changedAssetIds, preloaded);
            Preload(assets, evicted, statics, skinned, preloaded);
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

            if (oldMaterials != null)
            {
                materialCache.Restore(oldMaterials);
            }

            foreach (MaterialAsset old in oldAuthoringMaterials)
            {
                assets.RuntimeContext.MaterialAuthoringCache.Set(old);
            }

            assets.FreeRetired();
            throw;
        }

        foreach (StaticModelComponent component in statics)
        {
            try
            {
                component.ReloadStaticModel();
            }
            catch (Exception exception)
            {
                component.DropStaticModel();
                LogComponentFailure(component, component.StaticModelAssetId, exception);
            }
        }

        foreach (SkinnedMeshComponent component in skinned)
        {
            try
            {
                component.ReloadSkinnedMesh();
            }
            catch (Exception exception)
            {
                component.DropSkinnedMesh();
                LogComponentFailure(component, component.SkinnedMeshAssetId, exception);
            }
        }

        foreach (ParticleMeshSwap swap in swaps)
        {
            swap.Apply();
        }

        if (recompile)
        {
            RefreshKeptModels(assets, otherStatics);
        }

        if (oldMaterials != null)
        {
            assets.ReleaseAtNextCollection(oldMaterials);
        }

        ReleaseAll(preloaded);
        foreach (RetiredAsset retired in evicted)
        {
            assets.Retire(retired);
        }

        assets.FreeRetired();
    }

    internal static bool IsMaterial(AssetContentManager assets, Guid id)
        => assets.FindAssetInfo(id) is { } info
            && string.Equals(
                string.IsNullOrWhiteSpace(info.AssetType) ? AssetInfo.InferAssetType(info.FileName) : info.AssetType,
                "material",
                StringComparison.OrdinalIgnoreCase);

    private static HashSet<Guid> FindAffected(AssetContentManager assets, IReadOnlyCollection<Guid> changedAssetIds, out bool hasTextures)
    {
        var affected = new HashSet<Guid>(changedAssetIds);
        affected.Remove(Guid.Empty);

        // The instances of the affected assets: a clip or a retarget profile knows its skeleton, not its id.
        var instances = new HashSet<object>(ReferenceEqualityComparer.Instance);
        bool added;
        do
        {
            added = false;
            foreach (Guid id in affected)
            {
                if (assets.GetCached(id) is { } instance)
                {
                    instances.Add(instance);
                }
            }

            foreach (var (id, asset) in assets.CachedAssets)
            {
                if (!affected.Contains(id) && IsMadeOf(asset, affected, instances))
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

    private static bool IsMadeOf(object asset, HashSet<Guid> ids, HashSet<object> instances)
    {
        switch (asset)
        {
            case SkinnedMesh mesh:
                return ids.Contains(mesh.RiggedModelAssetId) || ids.Contains(mesh.SkeletonAssetId)
                    || ids.Contains(mesh.DefaultAnimationClipAssetId) || mesh.AnimationClipAssetIds.Any(ids.Contains);
            case AnimationClip clip:
                return instances.Contains(clip.Skeleton);
            case RetargetProfile profile:
                return instances.Contains(profile.SourceSkeleton) || instances.Contains(profile.TargetSkeleton);
            case StaticModel model:
                return model.ReferencesAnyMaterialAsset(ids) || model.Meshes.Any(modelMesh => ids.Contains(modelMesh.TextureAssetId));
            case Texture texture:
                return ids.Contains(texture.ImageAssetId);
            default:
                return false;
        }
    }

    private static void CollectUsers(IReadOnlyList<World> worlds, HashSet<Guid> affected, List<StaticModelComponent> statics,
        List<SkinnedMeshComponent> skinned, List<ParticleSystemComponent> particles, List<StaticModelComponent> otherStatics)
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
                // Also one whose model could not be loaded: the file may be repaired now.
                case StaticModelComponent model when model.StaticModelAssetId != Guid.Empty && affected.Contains(model.StaticModelAssetId):
                    statics.Add(model);
                    break;
                case StaticModelComponent { StaticModel: not null } model:
                    otherStatics.Add(model);
                    break;
                case SkinnedMeshComponent mesh when mesh.SkinnedMeshAssetId != Guid.Empty && affected.Contains(mesh.SkinnedMeshAssetId):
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

    // The loaders of textures and materials are only reached through code that logs and carries on: a changed file that
    // cannot be read is found here.
    private static void VerifyChanged(AssetContentManager assets, IReadOnlyCollection<Guid> changedAssetIds, List<IDisposable> preloaded)
    {
        foreach (Guid id in changedAssetIds)
        {
            if (assets.FindAssetInfo(id) is not { } info)
            {
                continue;
            }

            if (Texture2DLoader.IsTextureFile(info.FileName))
            {
                preloaded.Add(assets.Acquire<Texture2D>(id));
            }
            else if (string.Equals(Path.GetExtension(info.FileName), Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase))
            {
                LoadTexture(assets, id, preloaded);
            }
            else if (IsMaterial(assets, id))
            {
                var compiled = new MaterialCompiler().CompileBoth(assets.LoadCopy<MaterialAsset>(id), assets);
                foreach (IDisposable hold in compiled.TextureHolds)
                {
                    hold.Dispose();
                }
            }
        }
    }

    private static void LoadTexture(AssetContentManager assets, Guid id, List<IDisposable> preloaded)
    {
        var texture = assets.Acquire<Texture>(id);
        preloaded.Add(texture);
        texture.Asset.Load(assets);
    }

    // Loads and initialises the new assets, which loads what they are made of: a broken file is found before anything changes.
    // An evicted instance nobody held is not read again, nor one whose entry left the catalogue (a reimport taken back).
    private static void Preload(AssetContentManager assets, List<RetiredAsset> evicted, List<StaticModelComponent> statics,
        List<SkinnedMeshComponent> skinned, List<IDisposable> preloaded)
    {
        foreach (RetiredAsset retired in evicted)
        {
            if (retired.Lease.HandleCount == 0 || assets.FindAssetInfo(retired.Id) == null)
            {
                continue;
            }

            switch (retired.Asset)
            {
                case Texture2D:
                    preloaded.Add(assets.Acquire<Texture2D>(retired.Id));
                    break;
                case Texture:
                    LoadTexture(assets, retired.Id, preloaded);
                    break;
                case StaticModel:
                    LoadModel(assets, retired.Id, preloaded);
                    break;
                case SkinnedMesh:
                    LoadSkinnedMesh(assets, retired.Id, preloaded);
                    break;
                case RiggedModel:
                    preloaded.Add(assets.Acquire<RiggedModel>(retired.Id));
                    break;
                case SkeletonDefinition:
                    preloaded.Add(assets.Acquire<SkeletonDefinition>(retired.Id));
                    break;
                case AnimationClip:
                    preloaded.Add(assets.Acquire<AnimationClip>(retired.Id));
                    break;
                case RetargetProfile:
                    preloaded.Add(assets.Acquire<RetargetProfile>(retired.Id));
                    break;
            }
        }

        // The models a component could not load before are not in the cache.
        foreach (StaticModelComponent component in statics)
        {
            LoadModel(assets, component.StaticModelAssetId, preloaded);
        }

        foreach (SkinnedMeshComponent component in skinned)
        {
            LoadSkinnedMesh(assets, component.SkinnedMeshAssetId, preloaded);
        }
    }

    private static void LoadModel(AssetContentManager assets, Guid id, List<IDisposable> preloaded)
    {
        var model = assets.Acquire<StaticModel>(id);
        preloaded.Add(model);
        model.Asset.Initialize(assets);
    }

    private static void LoadSkinnedMesh(AssetContentManager assets, Guid id, List<IDisposable> preloaded)
    {
        var mesh = assets.Acquire<SkinnedMesh>(id);
        preloaded.Add(mesh);
        mesh.Asset.Initialize(assets);
    }

    // What was not replaced keeps materials compiled with the old textures: the cached models, and the components that
    // show a model given by code.
    private static void RefreshKeptModels(AssetContentManager assets, List<StaticModelComponent> components)
    {
        foreach (var asset in assets.CachedAssets.Values.ToArray())
        {
            if (asset is StaticModel { IsInitialized: true } model)
            {
                model.RefreshResolvedMaterials(assets);
            }
        }

        foreach (StaticModelComponent component in components)
        {
            component.RefreshResolvedMaterials(assets);
        }
    }

    private static void LogComponentFailure(EntityComponent component, Guid assetId, Exception exception)
        => Logs.WriteError($"[ModelReload] component '{component.Name}' cannot take the reloaded model '{assetId}' and shows none: {exception}");

    private static void ReleaseAll(List<IDisposable> handles)
    {
        foreach (IDisposable handle in handles)
        {
            handle.Dispose();
        }

        handles.Clear();
    }
}
