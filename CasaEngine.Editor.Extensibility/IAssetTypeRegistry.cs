namespace CasaEngine.Editor.Extensibility;

/// <summary>The kinds of asset files of the plugin, for the content browser.</summary>
public interface IAssetTypeRegistry
{
    /// <exception cref="ArgumentException">The extension is not of the form <c>.name</c>.</exception>
    /// <exception cref="InvalidOperationException">The editor or a plugin already knows this extension.</exception>
    IDisposable Register(AssetTypeContribution assetType);
}
