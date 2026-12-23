using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Workspaces;
using MGUI.Core.UI.Docking;
using MGUI.Core.UI.Docking.DockLayout;

namespace CasaEngine.Editor;

/// <summary>The documents of the <c>.buttonsMapping</c> assets (ADR-0400): one <see cref="ButtonsMappingDocumentPanel"/> per file.</summary>
public partial class GameEditor
{
    private readonly Dictionary<string, ButtonsMappingDocumentPanel> _buttonsMappingPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _buttonsMappingPanelTitles = new(StringComparer.Ordinal);

    private static EditorHistoryContext GetButtonsMappingHistoryContext(string panelId) => new(EditorHistoryContextKind.ButtonsMapping, panelId);

    private bool TryOpenButtonsMappingAsset(string fullPath)
    {
        if (!ButtonsMappingDocumentPanel.TryLoadAsset(fullPath, out var document, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        string panelId = EditorPanelIds.ButtonsMappingAssetDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        if (!_buttonsMappingPanels.TryGetValue(panelId, out var mappingPanel))
        {
            mappingPanel = new ButtonsMappingDocumentPanel(_mainWindow);
            mappingPanel.DirtyStateChanged += OnButtonsMappingDirtyStateChanged;
            mappingPanel.SetHistoryContextId(panelId);
            mappingPanel.LoadAsset(document, fullPath);
            _buttonsMappingPanels.Add(panelId, mappingPanel);
            _buttonsMappingPanelTitles[panelId] = Path.GetFileNameWithoutExtension(fullPath);
        }

        if (_dockHost?.LayoutModel?.FindPanelById(panelId) == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                CloseButtonsMappingPanel(panelId, mappingPanel);
                return false;
            }

            DockOperation.DockAsTab(_dockHost!.LayoutModel, CreateButtonsMappingPanelNode(panelId, mappingPanel), targetGroup);
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened buttons mapping asset='{Path.GetFileName(fullPath)}', panel='{panelId}'");
        return true;
    }

    private DockPanelNode CreateButtonsMappingPanelNode(string panelId, ButtonsMappingDocumentPanel mappingPanel) => new(panelId)
    {
        Title = GetButtonsMappingDocumentTitle(panelId),
        DockableType = DockableType.Document,
        CanClose = true,
        CanFloat = true,
        CanAutoHide = false,
        ContentFactory = mappingPanel.CreateContent,
    };

    private bool TryGetButtonsMappingPanel(string panelId, out ButtonsMappingDocumentPanel mappingPanel)
        => _buttonsMappingPanels.TryGetValue(panelId, out mappingPanel);

    private void ActivateButtonsMappingDocument(string panelId, ButtonsMappingDocumentPanel mappingPanel)
    {
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.ButtonsMapping,
            panelId,
            GetTableTitle(_buttonsMappingPanelTitles, panelId, "Buttons Mapping"),
            mappingPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void CloseButtonsMappingPanel(string panelId, ButtonsMappingDocumentPanel mappingPanel)
    {
        mappingPanel.DirtyStateChanged -= OnButtonsMappingDirtyStateChanged;
        _buttonsMappingPanels.Remove(panelId);
        _buttonsMappingPanelTitles.Remove(panelId);
        _editorHistory.Remove(GetButtonsMappingHistoryContext(panelId));
        _editorDirtyState.Remove(GetButtonsMappingHistoryContext(panelId));
    }

    private void OnButtonsMappingDirtyStateChanged(ButtonsMappingDocumentPanel mappingPanel)
    {
        foreach (var pair in _buttonsMappingPanels)
        {
            if (ReferenceEquals(pair.Value, mappingPanel))
            {
                RefreshButtonsMappingTitle(pair.Key);
            }
        }
    }

    private void RefreshButtonsMappingTitle(string panelId)
    {
        if (_buttonsMappingPanelTitles.ContainsKey(panelId))
        {
            UpdateDockPanelTitle(panelId, GetButtonsMappingDocumentTitle(panelId));
        }
    }

    private bool IsButtonsMappingDocumentModified(string panelId, ButtonsMappingDocumentPanel mappingPanel)
        => _editorDirtyState.IsDirty(GetButtonsMappingHistoryContext(panelId)) || mappingPanel is { IsDirty: true };

    private string GetButtonsMappingDocumentTitle(string panelId)
    {
        string title = GetTableTitle(_buttonsMappingPanelTitles, panelId, "Buttons Mapping");
        TryGetButtonsMappingPanel(panelId, out var mappingPanel);
        return IsButtonsMappingDocumentModified(panelId, mappingPanel) ? $"{title} *" : title;
    }

    private bool TrySaveButtonsMappingDocument(string panelId, ButtonsMappingDocumentPanel mappingPanel)
    {
        if (!IsButtonsMappingDocumentModified(panelId, mappingPanel))
        {
            return true;
        }

        if (!mappingPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        RefreshButtonsMappingTitle(panelId);
        Logs.WriteInfo($"Buttons mapping asset saved: {mappingPanel.LoadedRelativePath}");
        return !IsButtonsMappingDocumentModified(panelId, mappingPanel);
    }

    private void SaveDirtyButtonsMappings()
    {
        foreach (var pair in _buttonsMappingPanels)
        {
            TrySaveButtonsMappingDocument(pair.Key, pair.Value);
        }
    }

    private EditorSavableDocument CreateButtonsMappingSavableDocument(string panelId, ButtonsMappingDocumentPanel mappingPanel)
        => new(panelId, "Buttons Mapping", GetTableTitle(_buttonsMappingPanelTitles, panelId, "Buttons Mapping"),
            () => IsButtonsMappingDocumentModified(panelId, mappingPanel),
            () => TrySaveButtonsMappingDocument(panelId, mappingPanel));
}
