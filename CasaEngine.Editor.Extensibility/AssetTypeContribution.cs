namespace CasaEngine.Editor.Extensibility;

/// <summary>A kind of asset file of a plugin, recognised by its extension.</summary>
public sealed class AssetTypeContribution
{
    /// <summary>The extension with its dot, compared without case.</summary>
    public required string Extension { get; init; }

    /// <summary>The name of the type in the content browser.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Opens the file in a document tab; null when the type has no editor.</summary>
    public Func<IAssetEditorContext, IAssetEditorDocument> OpenEditor { get; init; }

    /// <summary>The label of the creation entry in the menu of a folder; "New [display name]" when null.</summary>
    public string CreateLabel { get; init; }

    /// <summary>
    /// Creates a file in the folder whose full path is given, and returns the full path of the file, or null when nothing was
    /// created. Null when the type cannot be created from the content browser.
    /// </summary>
    public Func<string, string> CreateAsset { get; init; }
}
