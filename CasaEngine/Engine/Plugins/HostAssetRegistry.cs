using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// Registers the schemas and loaders of a module at once on one content manager, for an executable, a cooker or a tool that
/// references the module at compile time and loads no plugin (ADR-0393). It may be used before or after the engine registers its
/// own loaders. When the project also loads the module as a plugin, only one of the two paths may be used.
/// </summary>
public sealed class HostAssetRegistry : IPluginAssetRegistry
{
    private readonly AssetContentManager _assets;
    private readonly string _ownerName;

    public HostAssetRegistry(AssetContentManager assetContentManager)
        : this(assetContentManager, "The host")
    {
    }

    /// <param name="ownerName">Who registers, for the warnings.</param>
    internal HostAssetRegistry(AssetContentManager assetContentManager, string ownerName)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);
        _assets = assetContentManager;
        _ownerName = ownerName;
    }

    public IDisposable RegisterTypedDataSchema<T>(string schemaId, int version) where T : class
    {
        var schema = _assets.TypedDataSchemas.Add<T>(schemaId, version);
        return new PluginRegistration(() =>
            WarnAboutHeldAssets(_assets.WithdrawTypedDataSchema(schema), $"typed data schema '{schemaId}' version {version}"));
    }

    public IDisposable RegisterAssetLoader(Type assetType, IAssetLoader loader)
    {
        ArgumentNullException.ThrowIfNull(assetType);
        ArgumentNullException.ThrowIfNull(loader);

        if (AssetLoaderRegistry.EngineAssetTypes.Contains(assetType))
        {
            throw new InvalidOperationException($"The loader of asset type '{assetType.FullName}' belongs to the engine and cannot be replaced.");
        }

        if (_assets.LoaderTypes.Contains(assetType))
        {
            throw new InvalidOperationException($"Asset type '{assetType.FullName}' already has a loader.");
        }

        _assets.RegisterAssetLoader(assetType, loader);
        return new PluginRegistration(() =>
            WarnAboutHeldAssets(_assets.WithdrawAssetLoader(assetType, loader), $"loader of asset type '{assetType.FullName}'"));
    }

    private void WarnAboutHeldAssets(IReadOnlyList<Guid> heldIds, string registration)
    {
        foreach (var id in heldIds)
        {
            Logs.WriteWarning($"{_ownerName} withdraws the {registration} while asset '{id}' is still held: it leaves the cache and is not disposed.");
        }
    }
}
