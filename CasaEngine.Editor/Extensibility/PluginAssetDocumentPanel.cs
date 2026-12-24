using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// The tab of an asset opened by a plugin. Every call to the plugin is guarded: a document that fails is reported, and never counts
/// as saved.
/// </summary>
internal sealed class PluginAssetDocumentPanel : IDisposable
{
    /// <summary>The start of the id of such a panel in the layout; the path of the file in the project follows.</summary>
    public const string PanelIdPrefix = "plugin-asset:";

    private readonly string _pluginId;
    private IAssetEditorDocument _document;
    private PluginContentGuard _content;
    private PluginContentGuard _inspectorContent;
    private bool _isInspectorCreated;
    private bool _isModifiedFailing;

    private PluginAssetDocumentPanel(string pluginId, string kind, string filePath, EditorHistoryContext historyContext, IAssetEditorDocument document)
    {
        _pluginId = pluginId;
        _document = document;
        Kind = kind;
        FilePath = filePath;
        HistoryContext = historyContext;
        document.ModifiedChanged += OnModifiedChanged;
    }

    /// <summary>The display name of the asset type.</summary>
    public string Kind { get; }

    public string FilePath { get; }

    public EditorHistoryContext HistoryContext { get; }

    public string Title => Path.GetFileNameWithoutExtension(FilePath);

    /// <summary>True when the document says so, and also when it fails to answer: closing it then asks first.</summary>
    public bool IsModified
    {
        get
        {
            try
            {
                var isModified = _document?.IsModified == true;
                _isModifiedFailing = false;
                return isModified;
            }
            catch (Exception exception)
            {
                // Asked often: logged once.
                if (!_isModifiedFailing)
                {
                    _isModifiedFailing = true;
                    Report("cannot tell whether it is modified", exception);
                }

                return true;
            }
        }
    }

    public event Action<PluginAssetDocumentPanel> ModifiedChanged;

    public static string GetPanelId(string relativePath) => PanelIdPrefix + relativePath.Replace('\\', '/').ToLowerInvariant();

    /// <summary>Opens the file with the editor of its type; null when the plugin fails, which is logged.</summary>
    public static PluginAssetDocumentPanel TryOpen(PluginAssetTypeEntry assetType, string filePath, string panelId, EditorHistoryService history)
    {
        var historyContext = new EditorHistoryContext(EditorHistoryContextKind.PluginAsset, panelId);
        try
        {
            var context = new AssetEditorContext(filePath, new EditorHistoryAdapter(history, historyContext));
            var document = assetType.Contribution.OpenEditor(context) ?? throw new InvalidOperationException("The editor of the type returned no document.");
            return new PluginAssetDocumentPanel(assetType.PluginId, assetType.Contribution.DisplayName, filePath, historyContext, document);
        }
        catch (Exception exception)
        {
            history.Remove(historyContext);
            Logs.WriteError($"Plugin '{assetType.PluginId}': '{filePath}' could not be opened: {exception}");
            return null;
        }
    }

    /// <summary>The content of the tab, created on the first call; null when the plugin fails.</summary>
    public MGElement GetContent(MGWindow window)
    {
        if (_content == null && _document != null)
        {
            try
            {
                _content = Guard(window, _document.CreateContent(window) ?? throw new InvalidOperationException("The document returned no content."));
            }
            catch (Exception exception)
            {
                Report("could not create its content", exception);
            }
        }

        return _content;
    }

    /// <summary>The content of the Details panel, created on the first call; null when the document has none or fails.</summary>
    public MGElement GetInspectorContent(MGWindow window)
    {
        if (!_isInspectorCreated && _document != null)
        {
            _isInspectorCreated = true;
            try
            {
                _inspectorContent = _document.CreateInspectorContent(window) is { } content ? Guard(window, content) : null;
            }
            catch (Exception exception)
            {
                Report("could not create its inspector", exception);
            }
        }

        return _inspectorContent;
    }

    /// <summary>Writes the file when the document is modified. False when it is still modified afterwards.</summary>
    public bool TrySave()
    {
        if (!IsModified)
        {
            return true;
        }

        try
        {
            if (!_document.TrySave())
            {
                Logs.WriteWarning($"'{FilePath}' could not be saved.");
                return false;
            }
        }
        catch (Exception exception)
        {
            Report("could not be saved", exception);
            return false;
        }

        Logs.WriteInfo($"{Kind} saved: {FilePath}");
        return !IsModified;
    }

    public void Dispose()
    {
        if (_document == null)
        {
            return;
        }

        var document = _document;
        _document = null;
        Empty(_content);
        Empty(_inspectorContent);
        _content = null;
        _inspectorContent = null;
        ModifiedChanged = null;
        try
        {
            document.ModifiedChanged -= OnModifiedChanged;
            document.Dispose();
        }
        catch (Exception exception)
        {
            Report("could not be closed cleanly", exception);
        }
    }

    private PluginContentGuard Guard(MGWindow window, MGElement content)
    {
        var guard = new PluginContentGuard(window, $"Plugin '{_pluginId}', document '{FilePath}'",
            broken => broken.SetContent(new MGTextBlock(window, "The plugin can no longer show this file: see the log.")));
        guard.SetContent(content);
        return guard;
    }

    // The elements belong to the document, which disposes them; the element of the editor must not hold them longer.
    private static void Empty(PluginContentGuard guard) => guard?.SetContent(new MGSpacer(guard.ParentWindow, 0, 0));

    private void OnModifiedChanged() => ModifiedChanged?.Invoke(this);

    private void Report(string problem, Exception exception)
        => Logs.WriteError($"Plugin '{_pluginId}': the document '{FilePath}' {problem}: {exception}");

    private sealed record AssetEditorContext(string FilePath, IEditorHistory History) : IAssetEditorContext;
}
