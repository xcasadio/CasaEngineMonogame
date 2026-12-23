using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;

namespace CasaEngine.Editor;

/// <summary>The documents of the <c>.directionalAnim2d</c> assets: creation, tab, Inspector content, save and close.</summary>
public partial class GameEditor
{
    private const string DirectionalAnimation2dDocumentLabel = "Directional Animation";

    private readonly Dictionary<string, DirectionalAnimation2dAssetInspectorPanel> _directionalAnimation2dPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _directionalAnimation2dPanelTitles = new(StringComparer.Ordinal);
    private MGStackPanel _directionalAnimation2dInspectorView;
    private DirectionalAnimation2dAssetInspectorPanel _activeDirectionalAnimation2dPanel;

    private static EditorHistoryContext GetDirectionalAnimation2dHistoryContext(string panelId)
        => new(EditorHistoryContextKind.DirectionalAnimation2d, panelId);

    private MGElement GetOrCreateDirectionalAnimation2dInspectorContent()
    {
        _directionalAnimation2dInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshDirectionalAnimation2dViews();
        return _directionalAnimation2dInspectorView;
    }

    private void RefreshDirectionalAnimation2dViews()
    {
        if (_directionalAnimation2dInspectorView == null)
        {
            return;
        }

        _directionalAnimation2dInspectorView.TryRemoveAll();
        if (_activeDirectionalAnimation2dPanel != null)
        {
            _directionalAnimation2dInspectorView.TryAddChild(_activeDirectionalAnimation2dPanel.CreateInspectorContent());
        }
    }

    private void ActivateDirectionalAnimation2dDocument(string panelId, DirectionalAnimation2dAssetInspectorPanel panel)
    {
        _activeDirectionalAnimation2dPanel = panel;
        panel.RefreshReferences();
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.DirectionalAnimation2d,
            panelId,
            GetTableTitle(_directionalAnimation2dPanelTitles, panelId, DirectionalAnimation2dDocumentLabel),
            panel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshDirectionalAnimation2dViews();
    }

    private void CreateDirectionalAnimation2dAssetInFolder(ContentItem folderItem)
    {
        if (folderItem == null || !folderItem.IsDirectory)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            Logs.WriteWarning("Cannot create directional animation asset because no project path is configured.");
            return;
        }

        if (TryCreateDirectionalAnimation2dAssetInFolder(folderItem.FullPath, out var fullPath, out var errorMessage))
        {
            _contentBrowserPanel?.Refresh();
            TryOpenEditorAsset(fullPath);
            Logs.WriteInfo($"Directional animation asset created: {fullPath}");
            return;
        }

        Logs.WriteWarning(errorMessage);
    }

    /// <summary>Writes a new set, without a direction, in a folder of the project and adds it to the catalog.</summary>
    internal static bool TryCreateDirectionalAnimation2dAssetInFolder(string folderPath, out string fullPath, out string errorMessage)
    {
        fullPath = string.Empty;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            errorMessage = $"Cannot create directional animation asset because folder '{folderPath}' does not exist.";
            return false;
        }

        try
        {
            fullPath = CreateUniqueDirectionalAnimation2dAssetPath(folderPath);
            string relativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
            var data = new DirectionalAnimation2dData
            {
                Name = Path.GetFileNameWithoutExtension(fullPath),
                FileName = relativePath,
            };

            bool addedToCatalog = false;
            if (AssetCatalog.GetByFileName(relativePath) == null
                && AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) == null)
            {
                EditorAssetCatalogService.Add(data);
                addedToCatalog = true;
            }

            try
            {
                if (addedToCatalog)
                {
                    EditorAssetCatalogService.Save();
                }

                EditorAssetWriterService.SaveAsset(relativePath, data, EditorAssetSaveSource.DirectionalAnimation2dEditorPanel);
            }
            catch
            {
                // A catalog entry whose file was never written would break every later load of the project.
                if (addedToCatalog)
                {
                    EditorAssetCatalogService.Remove(data.Id);
                    EditorAssetCatalogService.Save();
                }

                throw;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            return false;
        }
    }

    private static string CreateUniqueDirectionalAnimation2dAssetPath(string folderPath)
    {
        const string baseName = "NewDirectionalAnimation";

        string candidate = Path.Combine(folderPath, baseName + Constants.FileNameExtensions.DirectionalAnimation2d);
        for (int suffix = 2; File.Exists(candidate); suffix++)
        {
            candidate = Path.Combine(folderPath, $"{baseName}_{suffix}{Constants.FileNameExtensions.DirectionalAnimation2d}");
        }

        return candidate;
    }

    private bool TryOpenDirectionalAnimation2dAsset(string fullPath)
    {
        if (!DirectionalAnimation2dAssetInspectorPanel.TryLoadAsset(fullPath, out var data))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = data.AssetId != Guid.Empty ? data.AssetId : data.Id;
        var panelId = $"{EditorPanelIds.DirectionalAnimation2dAssetDocumentPrefix}{documentId:N}";
        if (!_directionalAnimation2dPanels.TryGetValue(panelId, out var panel))
        {
            panel = new DirectionalAnimation2dAssetInspectorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            panel.DirtyStateChanged += OnDirectionalAnimation2dDirtyStateChanged;
            panel.SetHistoryContextId(panelId);
            _directionalAnimation2dPanels.Add(panelId, panel);
        }

        if (panel.IsModified)
        {
            // Reopening a modified document keeps its unsaved changes, like the other asset documents.
            Logs.WriteInfo($"Unsaved changes kept for {panel.LoadedRelativePath}");
        }
        else
        {
            panel.LoadAsset(data, fullPath);
        }

        _directionalAnimation2dPanelTitles[panelId] = string.IsNullOrWhiteSpace(data.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : data.Name;

        var existingPanel = _dockHost?.LayoutModel?.FindPanelById(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetDirectionalAnimation2dDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = panel.CreateContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetDirectionalAnimation2dDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened directional animation asset='{data.Name}', panel='{panelId}'");
        return true;
    }

    /// <summary>An animation or a sprite was saved: the open documents check their set and build their preview again.</summary>
    private void RefreshDirectionalAnimation2dReferences()
    {
        foreach (var panel in _directionalAnimation2dPanels.Values)
        {
            panel.RefreshReferences();
        }
    }

    private void CloseDirectionalAnimation2dDocument(string panelId)
    {
        if (!_directionalAnimation2dPanels.Remove(panelId, out var panel))
        {
            return;
        }

        if (ReferenceEquals(_activeDirectionalAnimation2dPanel, panel))
        {
            _activeDirectionalAnimation2dPanel = null;
            RefreshDirectionalAnimation2dViews();
        }

        panel.DirtyStateChanged -= OnDirectionalAnimation2dDirtyStateChanged;
        panel.Dispose();
        _directionalAnimation2dPanelTitles.Remove(panelId);
        _editorHistory.Remove(GetDirectionalAnimation2dHistoryContext(panelId));
        _editorDirtyState.Remove(GetDirectionalAnimation2dHistoryContext(panelId));
    }

    private void OnDirectionalAnimation2dDirtyStateChanged(DirectionalAnimation2dAssetInspectorPanel panel)
    {
        foreach (var pair in _directionalAnimation2dPanels)
        {
            if (ReferenceEquals(pair.Value, panel))
            {
                UpdateDockPanelTitle(pair.Key, GetDirectionalAnimation2dDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private void SaveDirtyDirectionalAnimation2dDocuments()
    {
        foreach (var pair in _directionalAnimation2dPanels)
        {
            TrySaveDirectionalAnimation2dDocument(pair.Key, pair.Value);
        }
    }

    private bool TrySaveDirectionalAnimation2dDocument(string panelId, DirectionalAnimation2dAssetInspectorPanel panel)
    {
        // The panel writes the file at every call: the modified test must come first.
        if (!panel.IsModified)
        {
            return true;
        }

        if (!panel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        UpdateDockPanelTitle(panelId, GetDirectionalAnimation2dDocumentTitle(panelId));
        Logs.WriteInfo($"Directional animation asset saved: {panel.LoadedRelativePath}");
        return !panel.IsModified;
    }

    private EditorSavableDocument CreateDirectionalAnimation2dSavableDocument(string panelId, DirectionalAnimation2dAssetInspectorPanel panel)
        => new(panelId, DirectionalAnimation2dDocumentLabel,
            GetTableTitle(_directionalAnimation2dPanelTitles, panelId, DirectionalAnimation2dDocumentLabel),
            () => panel.IsModified,
            () => TrySaveDirectionalAnimation2dDocument(panelId, panel));

    private string GetDirectionalAnimation2dDocumentTitle(string panelId)
    {
        string title = GetTableTitle(_directionalAnimation2dPanelTitles, panelId, DirectionalAnimation2dDocumentLabel);
        return _directionalAnimation2dPanels.TryGetValue(panelId, out var panel) && panel.IsModified ? $"{title} *" : title;
    }
}
