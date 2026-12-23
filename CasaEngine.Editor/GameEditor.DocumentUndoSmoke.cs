using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.EditorServices.Textures;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration;

namespace CasaEngine.Editor;

/// <summary>
/// <c>--document-undo-smoke</c> (ADR-0315, T0.4): the proof, at the level of the editor, that an edit made from the Inspector of a
/// sound, a texture, a static model, a sprite or a buttons mapping document is an entry of the editor history. It acts on the document opened by
/// <c>--open-asset</c>: one fixed edit, then undo, redo, (save, for the sound and the buttons mapping only), a second edit, a reload from disk and the
/// close of the document, with one diagnostics line per step. <c>RemoteTestHost</c> cannot do this: it has no document, no history
/// and no <see cref="GameEditor"/>.
/// </summary>
public partial class GameEditor
{
    private bool _automationDocumentUndoAttempted;
    private TimeSpan _automationDocumentUndoAt;

    /// <summary>What the smoke does on one kind of document; the delegates close over the open panel.</summary>
    private sealed class DocumentUndoTarget
    {
        public string Kind;
        public string PanelId;
        public EditorHistoryContext Context;

        /// <summary>The modified state of the document, as the title of its tab and the save questions read it.</summary>
        public Func<bool> IsModified;

        /// <summary>The fixed edit of the step (1 = the first, 2 = the second); false when the panel refused it.</summary>
        public Func<int, bool> Edit;

        /// <summary>The edited value, as a text to compare before and after an undo or a redo.</summary>
        public Func<string> State;

        /// <summary>Saves the document; null for a kind the smoke does not save.</summary>
        public Func<bool> Save;

        /// <summary>Reads the file again, discarding the changes.</summary>
        public Func<bool> Reload;
    }

    private void TryApplyAutomationDocumentUndoSmoke(TimeSpan totalGameTime)
    {
        if (_automationDocumentUndoAttempted || !_automationOptions.DocumentUndoSmoke)
        {
            return;
        }

        if (_automationAssetOpenAttempted && !_automationAssetOpened)
        {
            // The open failure is already reported ("Unable to open asset"); there is no document to edit.
            _automationDocumentUndoAttempted = true;
            _automationDocumentUndoAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
                "[Automation] Document undo smoke refused: the asset was not opened.");
            return;
        }

        if (!_automationAssetOpened || !TryFindDocumentUndoTarget(out DocumentUndoTarget target))
        {
            return;
        }

        _automationDocumentUndoAttempted = true;
        _automationDocumentUndoAt = totalGameTime;
        RunDocumentUndoSmoke(target);
    }

    private bool TryFindDocumentUndoTarget(out DocumentUndoTarget target)
    {
        target = null;
        string fullPath = ResolveAutomationAssetPath(_automationOptions.OpenAssetPath ?? string.Empty);

        foreach (var pair in _soundInspectorPanels)
        {
            if (!IsAutomationPanelOf(pair.Value.LoadedRelativePath, fullPath))
            {
                continue;
            }

            string panelId = pair.Key;
            SoundAssetInspectorPanel panel = pair.Value;
            target = new DocumentUndoTarget
            {
                Kind = "Sound",
                PanelId = panelId,
                Context = new EditorHistoryContext(EditorHistoryContextKind.Sound, panelId),
                IsModified = () => IsSoundDocumentModified(panelId, panel),
                Edit = editStep => panel.ApplyChange(
                    // +0.1, or -0.1 when that would pass the maximum of 1 (the volume of a sound is in [0, 1]: a file at 1 cannot go up).
                    asset => asset.Volume = MathF.Round(
                        asset.Volume + 0.1f > AudioVoiceParameters.MaxVolume ? asset.Volume - 0.1f : asset.Volume + 0.1f, 2),
                    "Volume"),
                State = () => panel.LoadedSoundAsset.Volume.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                Save = () => TrySaveSoundDocument(panelId, panel),
                Reload = panel.ReloadFromDisk,
            };
            return true;
        }

        foreach (var pair in _textureDocumentPanels)
        {
            if (!IsAutomationPanelOf(pair.Value.LoadedRelativePath, fullPath))
            {
                continue;
            }

            string panelId = pair.Key;
            TextureAssetDocumentPanel panel = pair.Value;
            target = new DocumentUndoTarget
            {
                Kind = "Texture",
                PanelId = panelId,
                Context = new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId),
                IsModified = () => IsTextureDocumentModified(panelId, panel),
                Edit = editStep =>
                {
                    // The filter is changed to another one than the file has.
                    string current = TextureAssetDocument.Format(panel.Document.Sampler, TextureAssetDocument.FilterKey);
                    string other = string.Equals(current, "Linear", StringComparison.Ordinal) ? "Point" : "Linear";
                    return panel.TryApplySamplerEdit(TextureAssetDocument.FilterKey, other, out _);
                },
                State = () => TextureAssetDocument.Format(panel.Document.Sampler, TextureAssetDocument.FilterKey),
                Reload = panel.ReloadFromDisk,
            };
            return true;
        }

        foreach (var pair in _staticModelDocumentPanels)
        {
            if (!IsAutomationPanelOf(pair.Value.LoadedRelativePath, fullPath))
            {
                continue;
            }

            string panelId = pair.Key;
            StaticModelAssetDocumentPanel panel = pair.Value;
            Guid originalMaterial = panel.Document.GetMaterialAssetId(0);
            target = new DocumentUndoTarget
            {
                Kind = "StaticModel",
                PanelId = panelId,
                Context = new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId),
                IsModified = () => IsStaticModelDocumentModified(panelId, panel),
                Edit = step =>
                {
                    // The material of the mesh 0 goes to none. A mesh that has none already (a file may hold none) takes the first
                    // material of the catalog instead, as there would be nothing to undo; the second edit gives back the original one.
                    Guid current = panel.Document.GetMaterialAssetId(0);
                    Guid next = step % 2 == 0
                        ? originalMaterial
                        : current == Guid.Empty ? FindFirstCatalogMaterial() : Guid.Empty;
                    return panel.TryApplyMaterial(0, StaticModelAssetDocument.WholeMesh, next, out _);
                },
                State = () => panel.Document.GetMaterialAssetId(0).ToString("D"),
                Reload = panel.ReloadFromDisk,
            };
            return true;
        }

        foreach (var pair in _spriteInspectorPanels)
        {
            if (!IsAutomationPanelOf(pair.Value.LoadedRelativePath, fullPath))
            {
                continue;
            }

            string panelId = pair.Key;
            SpriteAssetInspectorPanel panel = pair.Value;
            target = new DocumentUndoTarget
            {
                Kind = "Sprite",
                PanelId = panelId,
                Context = new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId),
                IsModified = () => IsSpriteDocumentModified(panelId, panel),
                Edit = editStep => panel.TryMoveOriginX(1),
                State = () => panel.OriginForAutomation?.X.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                Reload = () => panel.ReloadFromDisk(discardChanges: true),
            };
            return true;
        }

        foreach (var pair in _buttonsMappingPanels)
        {
            if (!IsAutomationPanelOf(pair.Value.LoadedRelativePath, fullPath))
            {
                continue;
            }

            string panelId = pair.Key;
            ButtonsMappingDocumentPanel panel = pair.Value;
            target = new DocumentUndoTarget
            {
                Kind = "ButtonsMapping",
                PanelId = panelId,
                Context = GetButtonsMappingHistoryContext(panelId),
                IsModified = () => IsButtonsMappingDocumentModified(panelId, panel),
                Edit = editStep =>
                {
                    panel.AddSequence();
                    return true;
                },
                State = () => panel.Document.Sequences.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Save = () => TrySaveButtonsMappingDocument(panelId, panel),
                Reload = panel.ReloadFromDisk,
            };
            return true;
        }

        return false;
    }

    private static bool IsAutomationPanelOf(string loadedRelativePath, string fullPath)
        => !string.IsNullOrWhiteSpace(loadedRelativePath)
           && string.Equals(Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, loadedRelativePath)), fullPath, StringComparison.OrdinalIgnoreCase);

    private static Guid FindFirstCatalogMaterial()
    {
        foreach (AssetInfo info in AssetCatalog.AssetInfos)
        {
            if (string.Equals(info.AssetType, StaticModelAssetDocument.MaterialAssetType, StringComparison.OrdinalIgnoreCase))
            {
                return info.Id;
            }
        }

        return Guid.Empty;
    }

    private void RunDocumentUndoSmoke(DocumentUndoTarget target)
    {
        _editorHistory.SetActiveContext(target.Context);
        string original = target.State();

        // edit: one entry, the document is modified.
        bool edited = target.Edit(1);
        string editedState = target.State();
        bool editChanged = edited && !string.Equals(original, editedState, StringComparison.Ordinal);
        AppendDocumentUndoLine(target, $"step=edit dirty={target.IsModified()}", editChanged && target.IsModified());

        // undo: the value is back and the document is unmodified again, with no flag of the panel left behind.
        bool undone = TryUndo();
        bool restored = undone && string.Equals(original, target.State(), StringComparison.Ordinal);
        AppendDocumentUndoLine(target, $"step=undo restored={restored} dirty={target.IsModified()}", restored && !target.IsModified());

        // redo: the edit is back and the document is modified.
        bool redone = TryRedo();
        bool reapplied = redone && string.Equals(editedState, target.State(), StringComparison.Ordinal);
        AppendDocumentUndoLine(target, $"step=redo dirty={target.IsModified()}", reapplied && target.IsModified());
        if (!reapplied)
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
                $"[Automation] Document undo smoke kind={target.Kind} redo did not give back the edited value (redone={redone}, '{target.State()}' instead of '{editedState}').");
        }

        // save (the sound only, as the plan asks): the document is unmodified.
        if (target.Save != null)
        {
            bool saved = target.Save();
            AppendDocumentUndoLine(target, $"step=save dirty={target.IsModified()}", saved && !target.IsModified());
        }

        // A second edit leaves something to discard, then the file is read again: no history, unmodified.
        bool editedAgain = target.Edit(2);
        if (!editedAgain || !target.IsModified())
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
                $"[Automation] Document undo smoke kind={target.Kind} the second edit did not modify the document (edited={editedAgain}).");
        }

        bool reloaded = target.Reload();
        bool canUndo = _editorHistory.TryGet(target.Context, out var stack) && stack.CanUndo;
        AppendDocumentUndoLine(target, $"step=reload undo={canUndo} dirty={target.IsModified()}", reloaded && !canUndo && !target.IsModified());

        // close: the tab goes, and the history context with it.
        bool closed = CloseDocumentUndoPanel(target.PanelId);
        bool contextKept = _editorHistory.TryGet(target.Context, out _);
        AppendDocumentUndoLine(target, $"step=close context={contextKept}", closed && !contextKept);
    }

    private bool CloseDocumentUndoPanel(string panelId)
    {
        var node = FindDocumentPanelNode(panelId);
        return node != null && _dockHost?.ClosePanel(node) == true;
    }

    /// <summary>One line per step. The text is the contract of the smoke; a step that did not do what the plan expects is reported as a warning.</summary>
    private static void AppendDocumentUndoLine(DocumentUndoTarget target, string text, bool expected)
    {
        EditorDiagnosticsBuffer.Append(
            expected ? LogVerbosity.Info : LogVerbosity.Warning,
            $"[Automation] Document undo smoke kind={target.Kind} {text}");
    }
}
