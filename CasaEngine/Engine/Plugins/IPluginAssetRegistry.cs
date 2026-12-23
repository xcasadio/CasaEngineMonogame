using CasaEngine.Framework.Assets;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// The typed data schemas and the asset loaders of a game module (ADR-0393). One registration function of the module takes it, so
/// that a plugin host and a host that references the module directly (<see cref="HostAssetRegistry"/>) register the same things.
/// </summary>
public interface IPluginAssetRegistry
{
    /// <summary>Registers <typeparamref name="T"/> as the data of one version of a typed data schema.</summary>
    /// <returns>Withdraws the schema and its cached documents.</returns>
    /// <exception cref="InvalidOperationException">The schema version is already registered.</exception>
    IDisposable RegisterTypedDataSchema<T>(string schemaId, int version) where T : class;

    /// <summary>Registers the loader of an asset type that belongs to the module.</summary>
    /// <returns>Withdraws the loader and the cached assets of its type.</returns>
    /// <exception cref="InvalidOperationException">The type already has a loader, or belongs to the engine.</exception>
    IDisposable RegisterAssetLoader(Type assetType, IAssetLoader loader);
}
