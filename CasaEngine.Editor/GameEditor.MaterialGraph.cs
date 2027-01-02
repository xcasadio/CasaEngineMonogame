using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Docking;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Common;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor;

// The document of a .materialgraph file (ADR-0659), keyed by its path as a visual effect is.
public partial class GameEditor
{
    private readonly Dictionary<string, MaterialGraphPanel> _materialGraphPanels = new(StringComparer.Ordinal);

    private EditorDocumentViewHost _materialGraphInspectorView;

    private int _materialGraphQuestions;

    private MaterialGraphRegeneration _materialGraphRegeneration;

    // A remote save reads what was refused from the panel: a box would wait for nobody.
    private bool _isQuietMaterialGraphSave;

    private bool TryGetMaterialGraphPanel(string panelId, out MaterialGraphPanel panel)
    {
        panel = null;
        return panelId != null
            && panelId.StartsWith(EditorPanelIds.MaterialGraphDocumentPrefix, StringComparison.Ordinal)
            && _materialGraphPanels.TryGetValue(panelId, out panel);
    }

    private static EditorHistoryContext MaterialGraphContext(string panelId) => new(EditorHistoryContextKind.MaterialGraph, panelId);

    private bool TryOpenMaterialGraphAsset(string fullPath)
    {
        EnsureDockHostInitialized();

        var panelId = FindMaterialGraphPanelId(_materialGraphPanels, fullPath);
        var panel = panelId != null ? _materialGraphPanels[panelId] : null;
        bool created = false;
        if (panel == null)
        {
            panelId = NewMaterialGraphPanelId(fullPath);
            panel = new MaterialGraphPanel(_mainWindow, _editorHistory, MaterialGraphContext(panelId),
                createPreview: () => new MaterialGraphPreview(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource));
            if (!panel.TryLoad(fullPath, out string loadError))
            {
                panel.Dispose();
                Logs.WriteWarning(loadError);
                return false;
            }

            panel.Generated += OnMaterialGraphGenerated;
            panel.NotGenerated += OnMaterialGraphNotGenerated;
            _materialGraphPanels.Add(panelId, panel);
            created = true;
            // Once only, whatever the number of documents opened: a deleted graph marks its tab at once.
            EditorAssetCatalogService.AssetRemoved -= OnMaterialGraphAssetsChanged;
            EditorAssetCatalogService.AssetRemoved += OnMaterialGraphAssetsChanged;
            EditorAssetCatalogService.AssetAdded -= OnMaterialGraphAssetsChanged;
            EditorAssetCatalogService.AssetAdded += OnMaterialGraphAssetsChanged;
        }

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                if (created)
                {
                    CloseMaterialGraphDocument(panelId);
                }

                return false;
            }

            DockOperation.DockAsTab(_dockHost!.LayoutModel, new DockPanelNode(panelId)
            {
                Title = GetMaterialGraphDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = panel.CreateContent,
            }, targetGroup);
        }

        RefreshMaterialGraphTitles();
        ActivateDockPanel(panelId);
        return true;
    }

    // By the file a document has now: a renamed graph is still the same document, under the id of its first path. A tab that
    // cannot follow its file is not that file's: a graph created again under the name of a deleted one gets its own tab.
    internal static string FindMaterialGraphPanelId(IReadOnlyDictionary<string, MaterialGraphPanel> panels, string fullPath)
    {
        string wanted = Path.GetFullPath(fullPath);
        foreach (var pair in panels)
        {
            if (pair.Value.TryFollowFile(out _) && string.Equals(Path.GetFullPath(pair.Value.FullPath), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Key;
            }
        }

        return null;
    }

    // A renamed document keeps its id, so a new graph under its first name needs another one.
    private string NewMaterialGraphPanelId(string fullPath)
    {
        string first = EditorPanelIds.MaterialGraphDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        string panelId = first;
        for (int suffix = 2; _materialGraphPanels.ContainsKey(panelId); suffix++)
        {
            panelId = $"{first}#{suffix}";
        }

        return panelId;
    }

    private MGElement GetOrCreateMaterialGraphInspectorContent()
    {
        _materialGraphInspectorView ??= new EditorDocumentViewHost(_mainWindow, "No material graph selected.");
        RefreshMaterialGraphInspector();
        return _materialGraphInspectorView.CreateContent();
    }

    private void RefreshMaterialGraphInspector()
    {
        var panel = _editorContext.ActiveDocument?.Payload as MaterialGraphPanel;
        _materialGraphInspectorView?.Show(panel == null ? null : panel.Inspector.CreateContent);
    }

    private void CommitMaterialGraphEdits()
    {
        // Null on the editor the tests build without running its initializers.
        foreach (var panel in _materialGraphPanels?.Values ?? Enumerable.Empty<MaterialGraphPanel>())
        {
            panel.CommitPendingEdit();
        }
    }

    private void ActivateMaterialGraphDocument(string panelId, MaterialGraphPanel panel)
    {
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.MaterialGraph, panelId, Path.GetFileNameWithoutExtension(panel.FullPath), panel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void CloseMaterialGraphDocument(string panelId)
    {
        if (!_materialGraphPanels.Remove(panelId, out var panel))
        {
            return;
        }

        panel.Dispose();
        _editorHistory.Remove(MaterialGraphContext(panelId));
        _editorDirtyState.Remove(MaterialGraphContext(panelId));
        RefreshMaterialGraphTitles();
    }

    private string GetMaterialGraphDocumentTitle(string panelId)
    {
        if (!_materialGraphPanels.TryGetValue(panelId, out var panel))
        {
            return "Material Graph";
        }

        string title = GetMaterialGraphName(panel);
        return _editorDirtyState.IsDirty(MaterialGraphContext(panelId)) ? $"{title} *" : title;
    }

    // Two tabs can carry the same file name: a deleted graph says so, and graphs of two folders add theirs.
    private string GetMaterialGraphName(MaterialGraphPanel panel)
    {
        bool followed = panel.TryFollowFile(out _);
        string name = Path.GetFileNameWithoutExtension(panel.FullPath);
        if (!followed)
        {
            return $"{name} (deleted)";
        }

        bool shared = _materialGraphPanels.Values.Any(other => !ReferenceEquals(other, panel) && other.TryFollowFile(out _)
            && string.Equals(Path.GetFileNameWithoutExtension(other.FullPath), name, StringComparison.OrdinalIgnoreCase));
        if (!shared)
        {
            return name;
        }

        string folder = Path.GetDirectoryName(panel.RelativePath);
        return $"{name} ({(string.IsNullOrEmpty(folder) ? "." : folder)})";
    }

    private void RefreshMaterialGraphTitles()
    {
        foreach (string panelId in _materialGraphPanels.Keys)
        {
            UpdateDockPanelTitle(panelId, GetMaterialGraphDocumentTitle(panelId));
        }
    }

    private void OnMaterialGraphAssetsChanged(object sender, AssetInfo assetInfo) => RefreshMaterialGraphTitles();

    private bool IsMaterialGraphInConflict(string panelId, MaterialGraphPanel panel)
    {
        panel.CommitPendingEdit();
        return _editorDirtyState.IsDirty(MaterialGraphContext(panelId)) && panel.HasExternalConflict();
    }

    private void AskToOverwriteMaterialGraph(MaterialGraphPanel panel, Action<bool> answered)
    {
        // Taken when the question is asked, as for a screen.
        string version = panel.ReadExternalVersion();
        _messageBoxes.Show("Graph changed on disk",
            $"{Path.GetFileName(panel.FullPath)} changed on disk since it was loaded. Save the graph anyway?",
            new[] { "Yes", "No" }, defaultButtonIndex: 1, cancelButtonIndex: 1,
            answeredButton =>
            {
                bool overwrite = answeredButton == 0;
                panel.OverwriteDeclined = !overwrite;
                if (overwrite)
                {
                    panel.AcceptExternalVersion(version);
                }

                answered(overwrite);
            });
    }

    // Saving the graph the author is in brings its generated files up to date even when the graph is not modified: that is
    // how the question about files changed by hand comes back after No, and after a regeneration that kept them.
    internal static bool MaterialGraphNeedsSave(bool dirty, bool active, MaterialGraphPanel panel)
        => dirty || (active && panel.ReadOnlyReason == null && panel.TryFollowFile(out _) && !panel.HasExternalConflict()
            && File.Exists(panel.FullPath));

    private bool TrySaveMaterialGraphDocument(string panelId, MaterialGraphPanel panel)
    {
        panel.CommitPendingEdit();
        bool declined = panel.OverwriteDeclined;
        panel.OverwriteDeclined = false;
        bool active = ReferenceEquals(_editorContext?.ActiveDocument?.Payload, panel);
        if (!MaterialGraphNeedsSave(_editorDirtyState.IsDirty(MaterialGraphContext(panelId)), active, panel))
        {
            return true;
        }

        if (!panel.TrySave(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            // The way out is in the message, which the log alone does not show.
            if (!_automationOptions.HasAutomation && !(declined && panel.HasExternalConflict()))
            {
                _messageBoxes.ShowMessage("Material Graph", errorMessage);
            }

            return false;
        }

        _editorDirtyState.MarkSaved(MaterialGraphContext(panelId));
        UpdateDockPanelTitle(panelId, GetMaterialGraphDocumentTitle(panelId));
        Logs.WriteInfo($"Material graph saved: {panel.RelativePath}");
        return true;
    }

    private void SaveDirtyMaterialGraphDocuments()
    {
        foreach (var pair in _materialGraphPanels)
        {
            TrySaveMaterialGraphDocument(pair.Key, pair.Value);
        }
    }

    private MaterialGraphPanel OpenMaterialGraphDocument(string fullPath)
        => TryOpenMaterialGraphAsset(fullPath)
            ? _materialGraphPanels[FindMaterialGraphPanelId(_materialGraphPanels, fullPath)]
            : null;

    private bool SaveMaterialGraphQuietly(MaterialGraphPanel panel, out string error)
    {
        error = null;
        string panelId = _materialGraphPanels.First(pair => ReferenceEquals(pair.Value, panel)).Key;
        panel.CommitPendingEdit();
        _isQuietMaterialGraphSave = true;
        try
        {
            // Asked for this graph: saved even when not modified, so that the answer tells what this save did.
            if (!panel.TrySave(out error))
            {
                return false;
            }

            _editorDirtyState.MarkSaved(MaterialGraphContext(panelId));
            UpdateDockPanelTitle(panelId, GetMaterialGraphDocumentTitle(panelId));
            panel.CompleteGeneration();
            return true;
        }
        finally
        {
            _isQuietMaterialGraphSave = false;
        }
    }

    private bool TryGetMaterialGraphContext(string fullPath, out EditorHistoryContext context)
    {
        string panelId = FindMaterialGraphPanelId(_materialGraphPanels, fullPath);
        context = panelId != null ? MaterialGraphContext(panelId) : default;
        return panelId != null;
    }

    private EditorSavableDocument CreateMaterialGraphSavableDocument(string panelId, MaterialGraphPanel panel)
        => new(panelId, "Material Graph", GetMaterialGraphName(panel),
            () =>
            {
                // Closing or quitting asks about the text still being typed too.
                panel.CommitPendingEdit();
                return _editorDirtyState.IsDirty(MaterialGraphContext(panelId));
            },
            () => TrySaveMaterialGraphDocument(panelId, panel));

    private void UpdateMaterialGraphs(GameTime gameTime)
    {
        foreach (var panel in _materialGraphPanels.Values)
        {
            panel.Update(gameTime);
        }

        UpdateMaterialGraphRegeneration();
    }

    private bool CanRegenerateMaterialGraphs
        => _materialGraphRegeneration == null && _playModeService?.IsPlaySessionActive != true
            && !string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath);

    // Opening a project rewrites nothing: the author is told, and asks for it.
    private void ReportOutdatedMaterialGraphs()
    {
        int count = MaterialGraphRegeneration.FindOutdated().Count;
        if (count == 0)
        {
            return;
        }

        string message = $"{count} material graph(s) of this project were generated from an older template. Their effects still "
            + "work. Tools > Regenerate material graphs updates them.";
        Logs.WriteWarning(message);
        if (!_automationOptions.HasAutomation)
        {
            _messageBoxes.ShowMessage("Material Graph", message);
        }
    }

    private void RegenerateMaterialGraphs()
    {
        var outdated = MaterialGraphRegeneration.FindOutdated();
        if (outdated.Count == 0)
        {
            _messageBoxes.ShowMessage("Material Graph", "No material graph needs to be regenerated.");
            return;
        }

        _materialGraphRegeneration = new MaterialGraphRegeneration(outdated);
    }

    private void UpdateMaterialGraphRegeneration()
    {
        if (_materialGraphRegeneration == null || !_materialGraphRegeneration.Update())
        {
            return;
        }

        string summary = _materialGraphRegeneration.Summary;
        _materialGraphRegeneration = null;
        Logs.WriteInfo(summary);
        _contentBrowserPanel?.Refresh();
        _messageBoxes.ShowMessage("Material Graph", summary);
    }

    /// <summary>True when finishing the compilations asked the author something.</summary>
    private bool CompleteMaterialGraphGenerations()
    {
        int questions = _materialGraphQuestions;
        // Null on the editor the tests build without running its initializers.
        foreach (var panel in _materialGraphPanels?.Values ?? Enumerable.Empty<MaterialGraphPanel>())
        {
            panel.CompleteGeneration();
        }

        return _materialGraphQuestions != questions;
    }

    private void OnMaterialGraphGenerated(MaterialGraphPanel panel, MaterialGraphGeneration generation)
    {
        var (build, result) = generation;
        foreach (string warning in build.Warnings)
        {
            Logs.WriteWarning($"Material graph '{panel.RelativePath}': {warning}");
        }

        if (result.Written.Count > 0)
        {
            _contentBrowserPanel?.Refresh();
        }

        if (_isQuietMaterialGraphSave)
        {
            return;
        }

        if (!build.Succeeded)
        {
            string errors = string.Join("\n", build.Errors.Select(error => error.Message));
            Logs.WriteWarning($"Material graph '{panel.RelativePath}' was saved, but its effect was not generated:\n{errors}");
            _materialGraphQuestions++;
            _messageBoxes.ShowMessage("Material Graph", $"The graph was saved, but its effect was not generated:\n\n{errors}");
        }
        else if (result.EditedByHand.Count > 0)
        {
            _materialGraphQuestions++;
            Logs.WriteWarning($"Material graph '{panel.RelativePath}': files changed by hand were kept: {string.Join(", ", result.EditedByHand)}");
            // No is the default: Enter must not drop what was changed by hand.
            _messageBoxes.Show("Material Graph",
                $"These files were changed outside the graph:\n\n{string.Join("\n", result.EditedByHand)}\n\nReplace them?",
                ["Yes", "No"], 1, 1,
                index =>
                {
                    // A save asked on close is answered after its tab is gone.
                    if (index == 0)
                    {
                        panel.ReplaceEditedFiles();
                    }
                });
        }
        else if (result.Refusal != null)
        {
            Logs.WriteWarning(result.Refusal);
            _materialGraphQuestions++;
            // Files of its own are generated later, which only an open document does.
            if (!panel.CanGenerateOwnFiles || !_materialGraphPanels.ContainsValue(panel))
            {
                _messageBoxes.ShowMessage("Material Graph", result.Refusal);
                return;
            }

            _messageBoxes.Show("Material Graph", result.Refusal, ["Generate its own files", "Close"], 1, 1, index =>
            {
                if (index == 0 && _materialGraphPanels.ContainsValue(panel) && !panel.TrySaveWithOwnFiles(out string error))
                {
                    WarnSaveFailed(error);
                }
            });
        }
    }

    // The save itself was accepted, so without this only the log would tell that the effect was not written.
    private void OnMaterialGraphNotGenerated(MaterialGraphPanel panel, string reason)
    {
        if (_isQuietMaterialGraphSave || _automationOptions.HasAutomation)
        {
            return;
        }

        _materialGraphQuestions++;
        _messageBoxes.ShowMessage("Material Graph", $"The graph was saved, but its effect was not generated:\n\n{reason}");
    }

    private void CreateMaterialGraphInFolder(ContentItem folderItem)
        => CreateAssetInFolder(folderItem, "material graph", TryCreateMaterialGraphInFolder);

    /// <summary>
    /// Writes a new graph, holding the surface node only, and its entry in the asset catalog. Never overwrites a file;
    /// when the write fails, neither the entry nor the file is left.
    /// </summary>
    internal static void CreateMaterialGraphFile(string fullPath, string relativePath)
    {
        var graph = new MaterialGraph();
        graph.Nodes.Add(new MaterialGraphNode(MaterialGraphNodeTypes.Surface, MaterialGraphNodeTypes.Surface));
        var entry = new ObjectBase { Name = Path.GetFileNameWithoutExtension(fullPath), FileName = relativePath };
        WriteNewAssetFile(fullPath, relativePath, entry,
            () => SafeFileWrite.Write(fullPath, Encoding.UTF8.GetBytes(MaterialGraphJsonSerializer.Save(graph))));
    }

    internal static bool TryCreateMaterialGraphInFolder(string folderPath, out string fullPath, out string relativePath, out string errorMessage)
    {
        fullPath = string.Empty;
        relativePath = string.Empty;
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            errorMessage = $"Cannot create a material graph because folder '{folderPath}' does not exist.";
            return false;
        }

        try
        {
            fullPath = CreateUniqueAssetPath(folderPath, "NewMaterialGraph", Constants.FileNameExtensions.MaterialGraph);
            relativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
            CreateMaterialGraphFile(fullPath, relativePath);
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
