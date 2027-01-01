using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using CasaEngine.Editor.Docking;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;

namespace CasaEngine.Editor;

// The document of a .textureFlipbooks asset (ADR-0611), wired like that of a .sound asset.
public partial class GameEditor
{
    private readonly Dictionary<string, TextureFlipbooksAssetInspectorPanel> _textureFlipbooksPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _textureFlipbooksPanelTitles = new(StringComparer.Ordinal);
    private TextureFlipbooksAssetInspectorPanel _activeTextureFlipbooksPanel;
    private MGStackPanel _textureFlipbooksInspectorView;

    private bool TryGetTextureFlipbooksPanel(string panelId, out TextureFlipbooksAssetInspectorPanel panel)
    {
        panel = null!;
        return panelId.StartsWith(EditorPanelIds.TextureFlipbooksAssetDocumentPrefix, StringComparison.Ordinal)
            && _textureFlipbooksPanels.TryGetValue(panelId, out panel);
    }

    // "Open asset" of the inspector of a Skinned Mesh: the thumbnails come from the textures of that model.
    private void OpenTextureFlipbooksWithPreview(Guid assetId, Guid previewModelId)
    {
        var assetInfo = Framework.Assets.AssetCatalog.Get(assetId);
        if (assetInfo == null || string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            Logs.WriteWarning($"The texture flipbooks asset '{assetId}' is not in the catalog of the project.");
            return;
        }

        TryOpenEditorAsset(Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName));
        if (previewModelId != Guid.Empty
            && _textureFlipbooksPanels.TryGetValue($"{EditorPanelIds.TextureFlipbooksAssetDocumentPrefix}{assetId:N}", out var panel))
        {
            panel.SetPreviewModel(previewModelId);
        }
    }

    // A saved asset reaches the cache, then the open worlds (ADR-0611). During Play, the worlds keep their list.
    private void HandleSavedTextureFlipbooksAsset(EditorAssetSavedEventArgs e)
    {
        if (_editorRuntime == null || string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return;
        }

        Guid assetId = Framework.Assets.AssetCatalog.GetByFileName(e.RelativePath)?.Id ?? e.AssetId;
        if (assetId == Guid.Empty
            || !TextureFlipbooksAssetInspectorPanel.TryLoadAsset(Path.Combine(EngineEnvironment.ProjectPath, e.RelativePath), out var asset))
        {
            return;
        }

        bool playing = _playModeService?.IsPlaySessionActive == true || _playSessionController?.Host != null;
        _editorRuntime.ReloadTextureFlipbooksAsset(assetId, asset, refreshShownWorlds: !playing);
    }

    private bool TryOpenTextureFlipbooksAsset(string fullPath)
    {
        if (!TextureFlipbooksAssetInspectorPanel.TryLoadAsset(fullPath, out var asset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = asset.AssetId != Guid.Empty ? asset.AssetId : asset.Id;
        var panelId = $"{EditorPanelIds.TextureFlipbooksAssetDocumentPrefix}{documentId:N}";
        if (!_textureFlipbooksPanels.TryGetValue(panelId, out var panel))
        {
            panel = new TextureFlipbooksAssetInspectorPanel(_mainWindow, _editorRuntime);
            panel.DirtyStateChanged += OnTextureFlipbooksDirtyStateChanged;
            panel.SetHistoryContextId(panelId);
            var reloadable = panel;
            panel.IsModifiedSource = () => IsTextureFlipbooksDocumentModified(panelId, reloadable);
            panel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            _textureFlipbooksPanels.Add(panelId, panel);
        }

        if (!IsTextureFlipbooksDocumentModified(panelId, panel))
        {
            panel.LoadAsset(asset, fullPath);
        }

        _textureFlipbooksPanelTitles[panelId] = string.IsNullOrWhiteSpace(asset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : asset.Name;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetTextureFlipbooksDocumentTitle(panelId),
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
            existingPanel.Title = GetTextureFlipbooksDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        return true;
    }

    private void ActivateTextureFlipbooksDocument(string panelId, TextureFlipbooksAssetInspectorPanel panel)
    {
        _activeTextureFlipbooksPanel = panel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.TextureFlipbooks,
            panelId,
            _textureFlipbooksPanelTitles.TryGetValue(panelId, out var title) ? title : "Texture Flipbooks",
            panel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshTextureFlipbooksViews();
    }

    private MGElement GetOrCreateTextureFlipbooksInspectorContent()
    {
        _textureFlipbooksInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshTextureFlipbooksViews();
        return _textureFlipbooksInspectorView;
    }

    private void RefreshTextureFlipbooksViews()
    {
        if (_textureFlipbooksInspectorView == null)
        {
            return;
        }

        _textureFlipbooksInspectorView.TryRemoveAll();
        if (_activeTextureFlipbooksPanel != null)
        {
            _textureFlipbooksInspectorView.TryAddChild(_activeTextureFlipbooksPanel.CreateInspectorContent());
        }
    }

    private void CloseTextureFlipbooksDocument(string panelId)
    {
        if (!_textureFlipbooksPanels.TryGetValue(panelId, out var panel))
        {
            return;
        }

        if (ReferenceEquals(_activeTextureFlipbooksPanel, panel))
        {
            _activeTextureFlipbooksPanel = null;
            RefreshTextureFlipbooksViews();
        }

        panel.DirtyStateChanged -= OnTextureFlipbooksDirtyStateChanged;
        panel.Dispose();
        _textureFlipbooksPanels.Remove(panelId);
        _textureFlipbooksPanelTitles.Remove(panelId);
        _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.TextureFlipbooks, panelId));
        _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.TextureFlipbooks, panelId));
    }

    private bool IsTextureFlipbooksDocumentModified(string panelId, TextureFlipbooksAssetInspectorPanel panel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.TextureFlipbooks, panelId))
           || (panel != null && panel.IsDirty);

    private string GetTextureFlipbooksDocumentTitle(string panelId)
    {
        var title = _textureFlipbooksPanelTitles.TryGetValue(panelId, out var value) ? value : "Texture Flipbooks";
        TryGetTextureFlipbooksPanel(panelId, out var panel);
        return IsTextureFlipbooksDocumentModified(panelId, panel) ? $"{title} *" : title;
    }

    private void OnTextureFlipbooksDirtyStateChanged(TextureFlipbooksAssetInspectorPanel panel)
    {
        foreach (var pair in _textureFlipbooksPanels)
        {
            if (ReferenceEquals(pair.Value, panel))
            {
                UpdateDockPanelTitle(pair.Key, GetTextureFlipbooksDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private bool TrySaveTextureFlipbooksDocument(string panelId, TextureFlipbooksAssetInspectorPanel panel)
    {
        if (!IsTextureFlipbooksDocumentModified(panelId, panel))
        {
            return true;
        }

        if (!panel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.TextureFlipbooks, panelId));
        UpdateDockPanelTitle(panelId, GetTextureFlipbooksDocumentTitle(panelId));
        Logs.WriteInfo($"Texture flipbooks asset saved: {panel.LoadedRelativePath}");
        return !IsTextureFlipbooksDocumentModified(panelId, panel);
    }

    private void SaveDirtyTextureFlipbooksDocuments()
    {
        foreach (var pair in _textureFlipbooksPanels)
        {
            TrySaveTextureFlipbooksDocument(pair.Key, pair.Value);
        }
    }

    private EditorSavableDocument CreateTextureFlipbooksSavableDocument(string panelId, TextureFlipbooksAssetInspectorPanel panel)
        => new(panelId, "Texture Flipbooks", GetTableTitle(_textureFlipbooksPanelTitles, panelId, "Texture Flipbooks"),
            () => IsTextureFlipbooksDocumentModified(panelId, panel),
            () => TrySaveTextureFlipbooksDocument(panelId, panel));

    private void CreateTextureFlipbooksAssetInFolder(ContentItem folderItem)
    {
        if (folderItem == null || !folderItem.IsDirectory || string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return;
        }

        if (TryCreateTextureFlipbooksAssetInFolder(folderItem.FullPath, out var fullPath, out _, out var errorMessage))
        {
            _contentBrowserPanel?.Refresh();
            TryOpenEditorAsset(fullPath);
            return;
        }

        _contentBrowserPanel?.Refresh();
        Logs.WriteWarning(errorMessage);
    }

    internal static bool TryCreateTextureFlipbooksAssetInFolder(
        string folderPath,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
        => TryCreateTextureFlipbooksAssetInFolder(folderPath, null, out fullPath, out relativePath, out errorMessage);

    internal static bool TryCreateTextureFlipbooksAssetInFolder(
        string folderPath,
        IReadOnlyList<SkinnedMeshTextureFlipbook> flipbooks,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
    {
        fullPath = string.Empty;
        relativePath = string.Empty;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            errorMessage = $"Cannot create the texture flipbooks asset because folder '{folderPath}' does not exist.";
            return false;
        }

        try
        {
            const string baseName = "NewTextureFlipbooks";
            fullPath = Path.Combine(folderPath, baseName + Constants.FileNameExtensions.TextureFlipbooks);
            for (int suffix = 2; File.Exists(fullPath); suffix++)
            {
                fullPath = Path.Combine(folderPath, $"{baseName}_{suffix}{Constants.FileNameExtensions.TextureFlipbooks}");
            }

            relativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
            var asset = new TextureFlipbooksAsset { Name = Path.GetFileNameWithoutExtension(fullPath), FileName = relativePath };
            if (flipbooks != null)
            {
                asset.SetFlipbooks(flipbooks);
            }

            SaveNewAssetFile(fullPath, relativePath, asset, EditorAssetSaveSource.TextureFlipbooksEditorPanel);
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            return false;
        }
    }
}
