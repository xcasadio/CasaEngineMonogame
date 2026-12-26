using MGUI.Core.UI;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// An asset open in a document tab. The editor asks whether to save it when its tab, the project or the editor is closed. Disposed
/// when the tab is closed.
/// </summary>
public interface IAssetEditorDocument : IDisposable
{
    /// <summary>True when the document differs from its file.</summary>
    bool IsModified { get; }

    /// <summary>Raised when <see cref="IsModified"/> changes.</summary>
    event Action ModifiedChanged;

    /// <summary>The content of the tab, asked once.</summary>
    MGElement CreateContent(MGWindow window);

    /// <summary>The content of the Details panel while the document is active; null when it has none.</summary>
    MGElement CreateInspectorContent(MGWindow window);

    /// <summary>Writes the file; false when it could not be written, and the document then stays open.</summary>
    bool TrySave();
}
