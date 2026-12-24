namespace CasaEngine.Editor.Extensibility;

/// <summary>What the editor gives a document it opens.</summary>
public interface IAssetEditorContext
{
    /// <summary>The full path of the asset file.</summary>
    string FilePath { get; }

    /// <summary>The history of this document, apart from the one of the world.</summary>
    IEditorHistory History { get; }
}
