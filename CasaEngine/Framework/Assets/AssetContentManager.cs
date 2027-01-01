using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Assets;

/// <summary>
/// Loads catalogued assets and keeps one shared instance of each, for as long as someone holds it
/// (ADR-0036, ADR-0037).
/// <list type="bullet">
/// <item><description><see cref="Acquire{T}(Guid)"/> gives a counted hold on the shared instance of an asset.</description></item>
/// <item><description><see cref="LoadCopy{T}(Guid)"/> reads a fresh copy that the caller alone owns (templates).</description></item>
/// <item><description><see cref="Register{T}(Guid, T)"/> and <see cref="Replace{T}(Guid, T)"/> store objects made at run time.</description></item>
/// <item><description><see cref="CollectUnreferenced"/> frees what nobody holds; the engine calls it when a world change starts.</description></item>
/// <item><description><see cref="LoadFromFile{T}(string)"/> reads an uncatalogued file for tools and demos.</description></item>
/// </list>
/// </summary>
public class AssetContentManager
{
    private readonly Dictionary<Type, IAssetLoader> _assetLoaderByType = new();

    // One shared instance per id, and who holds it. Every entry has a lease: nothing is pinned.
    private readonly Dictionary<Guid, object> _assets = new();
    private readonly Dictionary<Guid, AssetLease> _leases = new();
    private readonly List<Guid> _collectCandidates = new();

    // ADR-0515: instances taken out of the cache by a model reload, each with the lease of its own holders.
    private readonly List<RetiredAsset> _retired = new();
    private readonly List<IDisposable> _releasedAtNextCollection = new();

    // ADR-0637: the static models freed since the last ReleaseFreedModelBuffers.
    private readonly List<StaticModel> _freedModels = new();

    public GraphicsDevice GraphicsDevice { get; private set; }

    public string RootDirectory { get; set; }

    public EngineRuntimeContext RuntimeContext { get; set; }

    public TypedDataSchemaRegistry TypedDataSchemas { get; } = new();

    public AssetContentManager()
    {
        RootDirectory = Environment.CurrentDirectory;
    }

    public void Initialize(GraphicsDevice device)
    {
        GraphicsDevice = device;
        GraphicsDevice.DeviceReset += OnDeviceReset;
    }

    public void RegisterAssetLoader(Type type, IAssetLoader loader)
    {
        _assetLoaderByType.Add(type, loader);
    }

    /// <summary>The types that have a loader.</summary>
    internal IReadOnlyCollection<Type> LoaderTypes => _assetLoaderByType.Keys;

    /// <summary>
    /// Removes <paramref name="loader"/> and the cached assets of its type (ADR-0406): the ones nobody holds are freed, the
    /// others leave the cache without being disposed under their holders. Does nothing for a loader that is not registered.
    /// </summary>
    /// <returns>The ids of the assets still held.</returns>
    internal IReadOnlyList<Guid> WithdrawAssetLoader(Type type, IAssetLoader loader)
    {
        if (!_assetLoaderByType.TryGetValue(type, out var registered) || !ReferenceEquals(registered, loader))
        {
            return Array.Empty<Guid>();
        }

        try
        {
            return RemoveFromCache((asset, lease) => lease.AssetType == type || asset.GetType() == type);
        }
        finally
        {
            _assetLoaderByType.Remove(type);
        }
    }

    /// <summary>
    /// Removes <paramref name="schema"/> and the cached documents that use it, by the rules of
    /// <see cref="WithdrawAssetLoader"/>. Does nothing for a schema that is not registered.
    /// </summary>
    /// <returns>The ids of the documents still held.</returns>
    internal IReadOnlyList<Guid> WithdrawTypedDataSchema(TypedDataSchema schema)
    {
        if (!TypedDataSchemas.Contains(schema))
        {
            return Array.Empty<Guid>();
        }

        try
        {
            return RemoveFromCache((asset, _) => asset is TypedDataAsset document && ReferenceEquals(document.Schema, schema));
        }
        finally
        {
            TypedDataSchemas.Remove(schema);
        }
    }

    // Frees the withdrawn assets nobody holds, takes the others out of the cache and returns their ids. An asset that fails to be
    // freed is reported and stops nothing: the code that made it is about to go. The other assets of the cache are not touched.
    private List<Guid> RemoveFromCache(Func<object, AssetLease, bool> isWithdrawn)
    {
        bool freedThisPass;
        do
        {
            freedThisPass = false;
            foreach (var id in FindInCache((asset, lease) => lease.HandleCount == 0 && isWithdrawn(asset, lease)))
            {
                // Freeing an earlier asset may have acquired this one again.
                if (!_leases.TryGetValue(id, out var lease) || lease.HandleCount > 0 || !_assets.Remove(id, out var asset))
                {
                    continue;
                }

                _leases.Remove(id);
                freedThisPass = true;
                try
                {
                    // It may give back its hold on another withdrawn asset: the next pass frees that one.
                    DisposeFreedAsset(asset);
                }
                catch (Exception exception)
                {
                    Logs.WriteError($"Asset '{id}' of type '{asset.GetType().FullName}' could not be freed: {exception}");
                }
            }
        }
        while (freedThisPass);

        // Before the held ones leave the cache, whose meshes stay.
        ReleaseFreedModelBuffers();

        var heldIds = FindInCache(isWithdrawn);
        foreach (var id in heldIds)
        {
            _assets.Remove(id);
            _leases.Remove(id);
        }

        return heldIds;
    }

    private List<Guid> FindInCache(Func<object, AssetLease, bool> isMatch)
    {
        var ids = new List<Guid>();
        foreach (var pair in _assets)
        {
            if (isMatch(pair.Value, _leases[pair.Key]))
            {
                ids.Add(pair.Key);
            }
        }

        return ids;
    }

    public bool IsFileSupported(string fileName)
    {
        return _assetLoaderByType.Values.Any(assetLoader => assetLoader.IsFileSupported(fileName));
    }

    /// <summary>
    /// Takes a counted hold on the asset <paramref name="id"/> (ADR-0036). Every hold on an id shares one
    /// instance, loaded once: an asset already present — held, or pending since its last hold was given back —
    /// is returned without loading anything.
    /// <para/>
    /// Disposing the returned handle gives the hold back. An asset nobody holds any more stays pending in
    /// memory and is only freed by <see cref="CollectUnreferenced"/>, which the engine calls when a world
    /// change starts; acquiring it again before then returns the same instance.
    /// </summary>
    /// <exception cref="InvalidOperationException">No loader for <typeparamref name="T"/>, an id missing from
    /// the catalog, or an <see cref="Entity"/> (entities are instantiated per use: see
    /// <see cref="LoadCopy{T}(Guid)"/>).</exception>
    public AssetHandle<T> Acquire<T>(Guid id) where T : class
    {
        if (typeof(T) == typeof(Entity))
        {
            throw new InvalidOperationException(
                $"Entity assets are instantiated per use and cannot be shared through a handle (asset '{id}').");
        }

        T asset;
        if (_assets.TryGetValue(id, out var cached))
        {
            if ((cached is TypedDataAsset) != (typeof(T) == typeof(TypedDataAsset)))
            {
                throw new InvalidOperationException($"Cached asset '{id}' is '{cached.GetType().FullName}', not '{typeof(T).FullName}'.");
            }

            asset = cached as T
                ?? throw new InvalidOperationException($"Cached asset '{id}' is '{cached.GetType().FullName}', not '{typeof(T).FullName}'.");
        }
        else
        {
            asset = LoadNew<T>(id, out _);
            _assets[id] = asset;
            _leases[id] = new AssetLease { AssetType = typeof(T) };
        }

        var lease = _leases[id];
        lease.HandleCount++;
        return new AssetHandle<T>(id, asset, this, lease);
    }

    /// <summary>
    /// Reads a fresh <typeparamref name="T"/> from the asset's file (ADR-0037), for templates that every use
    /// needs its own copy of: entities, worlds, cutscenes, authoring materials, hot-reload reads. The copy is
    /// neither cached nor counted: the caller alone owns it.
    /// </summary>
    /// <exception cref="InvalidOperationException">No loader for <typeparamref name="T"/>, or an id missing
    /// from the catalog.</exception>
    public T LoadCopy<T>(Guid id) where T : class
    {
        return LoadNew<T>(id, out _);
    }

    /// <summary>
    /// Stores an object made at run time (a generated cubemap, the default texture) under <paramref name="id"/>
    /// and returns a hold on it (ADR-0037). Its maker holds it, and it is freed like any acquired asset once
    /// nobody holds it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The id is already present, held or pending: use
    /// <see cref="Replace{T}(Guid, T)"/> to swap an instance.</exception>
    public AssetHandle<T> Register<T>(Guid id, T asset) where T : class
    {
        ArgumentNullException.ThrowIfNull(asset);
        ValidateTypedDataId(id, asset);

        if (!_assets.TryAdd(id, asset))
        {
            throw new InvalidOperationException(
                $"An asset is already present under '{id}'; use Replace to swap its instance.");
        }

        var lease = new AssetLease { AssetType = typeof(T), HandleCount = 1 };
        _leases[id] = lease;
        return new AssetHandle<T>(id, asset, this, lease);
    }

    /// <summary>
    /// Swaps the shared instance of <paramref name="id"/> for <paramref name="asset"/> (ADR-0037), for hot
    /// reload and editor saves. An id already present keeps its holders; later acquisitions return the new
    /// instance. Existing handles keep returning the instance they were given, and the old instance is not
    /// disposed: its users are refreshed by whoever replaces it. An absent id is stored as a pending asset that
    /// nobody holds yet.
    /// </summary>
    public void Replace<T>(Guid id, T asset) where T : class
    {
        ArgumentNullException.ThrowIfNull(asset);
        ValidateTypedDataId(id, asset);

        _assets[id] = asset;
        ReplacementCount++;
        if (!_leases.TryGetValue(id, out var lease))
        {
            lease = new AssetLease();
            _leases[id] = lease;
        }

        lease.AssetType = typeof(T);
    }

    /// <summary>
    /// Frees every asset that nobody holds (ADR-0036): disposes it when it is <see cref="IDisposable"/> or
    /// <see cref="IAssetable"/> (ADR-0037), once, and drops it from the cache. An asset freed here may give back
    /// holds on its own dependencies; those are freed in the same call when nobody else holds them. Called by
    /// the engine at the very start of every world change; a game may also call it.
    /// </summary>
    /// <returns>The number of assets freed.</returns>
    public int CollectUnreferenced()
    {
        foreach (IDisposable holds in _releasedAtNextCollection)
        {
            holds.Dispose();
        }

        _releasedAtNextCollection.Clear();
        var freed = 0;
        bool freedThisPass;
        do
        {
            _collectCandidates.Clear();
            foreach (var pair in _leases)
            {
                if (pair.Value.HandleCount == 0)
                {
                    _collectCandidates.Add(pair.Key);
                }
            }

            freedThisPass = false;
            for (var i = 0; i < _collectCandidates.Count; i++)
            {
                var id = _collectCandidates[i];

                // Freeing an earlier candidate may have acquired this one again.
                if (!_leases.TryGetValue(id, out var lease) || lease.HandleCount > 0)
                {
                    continue;
                }

                _leases.Remove(id);
                freedThisPass = true;

                if (_assets.Remove(id, out var asset))
                {
                    // Disposing may release holds on dependencies: the next pass frees them.
                    DisposeFreedAsset(asset);
                }

                freed++;
            }
        }
        while (freedThisPass);

        _collectCandidates.Clear();
        FreeRetired();
        return freed;
    }

    /// <summary>The assets present in the cache, held or pending.</summary>
    internal IReadOnlyDictionary<Guid, object> CachedAssets => _assets;

    /// <summary>The number of replaced instances that someone still holds (ADR-0515).</summary>
    internal int RetiredCount => _retired.Count;

    /// <summary>
    /// Takes the instance of <paramref name="id"/> out of the cache with its own count of holders (ADR-0515), so that the next
    /// acquisition loads a fresh one; null when nothing is cached. Give the result to <see cref="Retire"/> or <see cref="Restore"/>.
    /// Unlike <see cref="Replace{T}(Guid, T)"/>, the holders of the old instance are not counted with those of the new one.
    /// </summary>
    internal RetiredAsset Evict(Guid id)
    {
        if (!_assets.Remove(id, out var asset))
        {
            return null;
        }

        _leases.Remove(id, out var lease);
        return new RetiredAsset(id, asset, lease);
    }

    /// <summary>Frees the evicted instance once nobody holds it, at the next <see cref="FreeRetired"/>.</summary>
    internal void Retire(RetiredAsset retired) => _retired.Add(retired);

    /// <summary>Puts an evicted instance back; what was loaded under its id meanwhile is retired.</summary>
    internal void Restore(RetiredAsset retired)
    {
        if (Evict(retired.Id) is { } loaded)
        {
            Retire(loaded);
        }

        _assets[retired.Id] = retired.Asset;
        _leases[retired.Id] = retired.Lease;
    }

    /// <summary>
    /// Keeps <paramref name="holds"/> until the next <see cref="CollectUnreferenced"/> (ADR-0515): what was compiled with
    /// them may still be drawn by a holder a model reload did not reach.
    /// </summary>
    internal void ReleaseAtNextCollection(IDisposable holds) => _releasedAtNextCollection.Add(holds);

    /// <summary>Frees the retired instances nobody holds, and those that this releases.</summary>
    internal void FreeRetired()
    {
        bool freedThisPass;
        do
        {
            freedThisPass = false;
            for (var index = _retired.Count - 1; index >= 0; index--)
            {
                var retired = _retired[index];
                if (retired.Lease.HandleCount > 0)
                {
                    continue;
                }

                _retired.RemoveAt(index);
                freedThisPass = true;
                try
                {
                    DisposeFreedAsset(retired.Asset);
                }
                catch (Exception exception)
                {
                    Logs.WriteError($"Replaced asset '{retired.Id}' of type '{retired.Asset.GetType().FullName}' could not be freed: {exception}");
                }
            }
        }
        while (freedThisPass);

        ReleaseFreedModelBuffers();
    }

    /// <summary>Grows at each <see cref="Replace{T}(Guid, T)"/>: a holder compares it to know when to look for new instances.</summary>
    internal int ReplacementCount { get; private set; }

    /// <summary>The instance present under <paramref name="id"/>, or null.</summary>
    internal object GetCached(Guid id) => _assets.GetValueOrDefault(id);

    /// <summary>True when an instance of <typeparamref name="T"/> is present under <paramref name="id"/>, held or pending.</summary>
    internal bool IsCached<T>(Guid id) where T : class => _assets.TryGetValue(id, out var asset) && asset is T;

    /// <summary>True when the catalog this manager resolves ids with has an entry for <paramref name="id"/>.</summary>
    internal bool IsCatalogued(Guid id) => ResolveAssetInfo(id) != null;

    private static void ValidateTypedDataId(Guid id, object asset)
    {
        if (asset is TypedDataAsset document && document.Id != id)
        {
            throw new ArgumentException($"Typed data document '{document.Id}' cannot be cached under '{id}'.", nameof(id));
        }
    }

    // IAssetable declares its own Dispose without deriving from IDisposable (IAssetable.cs); a type that
    // implements both usually satisfies them with one method, so it is called once.
    private void DisposeFreedAsset(object asset)
    {
        if (asset is IDisposable disposable)
        {
            disposable.Dispose();
        }
        else if (asset is IAssetable assetable)
        {
            assetable.Dispose();
        }

        // ADR-0637: Dispose of a static model only gives back its textures; its GPU buffers go with it, once everything
        // of this pass is freed (ReleaseFreedModelBuffers).
        if (asset is StaticModel model)
        {
            _freedModels.Add(model);
        }
    }

    /// <summary>How many times the models of the cache were gone through to find the meshes that stay.</summary>
    internal int KeptMeshScanCount { get; private set; }

    // Releases the buffers of the models just freed, except those of the meshes a remaining model also holds. The remaining
    // meshes are gathered once for all of them: a large world frees thousands of models.
    private void ReleaseFreedModelBuffers()
    {
        if (_freedModels.Count == 0)
        {
            return;
        }

        KeptMeshScanCount++;
        var keptMeshes = new HashSet<StaticModelMesh>();
        foreach (var asset in _assets.Values)
        {
            if (asset is StaticModel model)
            {
                keptMeshes.UnionWith(model.Meshes);
            }
        }

        foreach (var retired in _retired)
        {
            if (retired.Asset is StaticModel model)
            {
                keptMeshes.UnionWith(model.Meshes);
            }
        }

        foreach (var model in _freedModels)
        {
            var released = false;
            foreach (var mesh in model.Meshes)
            {
                if (!keptMeshes.Contains(mesh))
                {
                    mesh.ReleaseGraphicsBuffers();
                    released = true;
                }
            }

            if (released)
            {
                model.ForgetGraphicsBuffers();
            }
        }

        _freedModels.Clear();
    }

    internal static void Release(AssetLease lease)
    {
        if (lease.HandleCount > 0)
        {
            lease.HandleCount--;
        }
    }

    private T LoadNew<T>(Guid id, out AssetInfo assetInfo) where T : class
    {
        var type = typeof(T);

        if (!_assetLoaderByType.ContainsKey(type))
        {
            throw new InvalidOperationException($"IAssetLoader not found for the type {type.FullName}");
        }

        assetInfo = ResolveAssetInfo(id);

        if (assetInfo == null)
        {
            throw new InvalidOperationException($"Asset not found with id '{id}'");
        }

        var kind = string.IsNullOrWhiteSpace(assetInfo.AssetType) ? AssetInfo.InferAssetType(assetInfo.FileName) : assetInfo.AssetType;
        var isTypedData = string.Equals(kind, TypedDataAsset.AssetType, StringComparison.OrdinalIgnoreCase);
        if (isTypedData != (type == typeof(TypedDataAsset)))
        {
            throw new InvalidOperationException($"Asset '{id}' has catalog type '{kind}' and cannot be loaded as '{type.FullName}'.");
        }

        var fullFileName = ResolveAssetPath(assetInfo.FileName);
        Logs.WriteTrace($"Load asset {fullFileName}");
        var newAsset = (T)_assetLoaderByType[type].LoadAsset(fullFileName, this) ?? throw new InvalidOperationException($"IAssetLoader can't load {fullFileName}");

        if (newAsset is TypedDataAsset typedData && (typedData.Id != id || assetInfo.Id != id))
        {
            throw new InvalidDataException(
                $"Typed data asset '{fullFileName}' declares '{typedData.Id}', but was requested as '{id}' (catalog entry '{assetInfo.Id}').");
        }

        if (newAsset is ObjectBase gameObject)
        {
            gameObject.AssetId = id;
            gameObject.Name = assetInfo.Name;
            gameObject.FileName = assetInfo.FileName;
        }

        return newAsset;
    }

    /// <summary>
    /// Loads an asset from a file path relative to the active project root
    /// (<see cref="EngineRuntimeContext.ProjectPath"/>), without going through the
    /// project's asset catalog. Intended for demos, samples and tools that load
    /// files which are not declared in an editor project.
    /// The result is not cached and is not tracked for device reset: the caller
    /// owns the returned object's lifetime. For catalogued assets, prefer
    /// <see cref="Acquire{T}(Guid)"/> or <see cref="LoadCopy{T}(Guid)"/>.
    /// </summary>
    public T LoadFromFile<T>(string assetFileName)
    {
        var type = typeof(T);

        if (!_assetLoaderByType.ContainsKey(type))
        {
            throw new InvalidOperationException("IAssetLoader not found for the type " + type.FullName);
        }

        var fullFileName = ResolveAssetPath(assetFileName);
        Logs.WriteTrace($"Load asset {fullFileName}");
        var newAsset = (T)_assetLoaderByType[type].LoadAsset(fullFileName, this) ?? throw new InvalidOperationException($"IAssetLoader can't load {fullFileName}");

        if (newAsset is ObjectBase gameObject && string.IsNullOrEmpty(gameObject.FileName))
        {
            gameObject.FileName = assetFileName;
        }

        return newAsset;
    }

    /// <summary>The catalog entry of <paramref name="id"/>, or null.</summary>
    internal AssetInfo FindAssetInfo(Guid id) => ResolveAssetInfo(id);

    private AssetInfo ResolveAssetInfo(Guid id)
    {
        if (RuntimeContext?.ResolveAssetInfo != null)
        {
            return RuntimeContext.ResolveAssetInfo(id);
        }

        return AssetCatalog.Get(id);
    }

    /// <summary>
    /// Full path of an asset file, resolved the same way the loaders' paths are. Needed by the systems that
    /// must open the file themselves rather than go through a loader, typically audio streaming.
    /// </summary>
    public string ResolveAssetFullPath(string relativeFileName)
    {
        return ResolveAssetPath(relativeFileName);
    }

    private string ResolveAssetPath(string relativeFileName)
    {
        if (RuntimeContext != null)
        {
            return RuntimeContext.GetAssetPath(relativeFileName);
        }

        return Path.Combine(ProjectRoot, relativeFileName);
    }

    /// <summary>
    /// The root folder of the active project, against which catalogued file names are resolved: the
    /// <see cref="EngineRuntimeContext.ProjectPath"/> of <see cref="RuntimeContext"/> when there is one, otherwise the
    /// global project path. A loader that reads a file derived from its asset, such as the compiled form of an effect
    /// source (ADR-0297), locates it from here.
    /// </summary>
    public string ProjectRootPath => ProjectRoot;

    private string ProjectRoot => RuntimeContext != null
        ? RuntimeContext.ProjectPath
        : EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);

    /// <summary>
    /// The catalog entry of a file that an asset file references by a path relative to its own folder, such
    /// as a font's page texture (ADR-0036). Null when the catalog has no such file.
    /// </summary>
    /// <param name="fullFileName">The full path of the referencing asset file, as loaders receive it.</param>
    /// <param name="relativeFileName">The referenced path, relative to the folder of <paramref name="fullFileName"/>.</param>
    internal AssetInfo ResolveAssetInfoNextTo(string fullFileName, string relativeFileName)
    {
        var catalogFileName = Fonts.BitmapFontDescriptor.CatalogFileNameNextTo(ProjectRoot, fullFileName, relativeFileName);
        return RuntimeContext?.ResolveAssetInfoByFileName != null
            ? RuntimeContext.ResolveAssetInfoByFileName(catalogFileName)
            : AssetCatalog.FindByFileName(catalogFileName);
    }

    internal void OnDeviceReset(object sender, EventArgs e)
    {
        // Snapshot: a texture recovering its image acquires and replaces entries of this cache.
        foreach (var asset in _assets.Values.ToArray())
        {
            if (asset is IAssetable assetable)
            {
                assetable.OnDeviceReset(GraphicsDevice, this);
            }
        }
    }
}

/// <summary>An instance a model reload took out of the cache, with the lease its holders count in (ADR-0515).</summary>
internal sealed record RetiredAsset(Guid Id, object Asset, AssetLease Lease);

/// <summary>Who holds one cached asset. The handles keep it, so that a hold on a withdrawn asset never counts for its successor.</summary>
internal sealed class AssetLease
{
    public int HandleCount;

    /// <summary>The type the asset was acquired or stored as, which selects its loader.</summary>
    public Type AssetType;
}
