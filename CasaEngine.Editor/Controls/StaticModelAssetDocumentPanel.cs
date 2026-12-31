using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Models;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.staticModel</c> asset (plan P8): the model in the standard viewport (ADR-0307), and in the Inspector the
/// list of its meshes and sub-meshes with their material, the choice of a material among the catalogued <c>material</c>
/// assets, Save and Reload, saved through <see cref="EditorAssetWriterService"/>.
/// </summary>
/// <remarks>
/// <see cref="CreateContent"/> builds only the viewport, on the preview world of <see cref="ModelPreviewViewport"/>, which frames
/// the model when it opens; <see cref="CreateInspectorContent"/> builds the details shown by the editor's Inspector while the
/// tab is the active document. The edits go through <see cref="StaticModelAssetDocument"/>, which changes <c>material_asset_id</c> and nothing else: the
/// geometry is saved as it was read. The panel owns the GPU buffers of the previewed model and the viewport; both are released
/// by <see cref="Dispose"/>, which the editor calls when the tab closes.
/// </remarks>
internal sealed class StaticModelAssetDocumentPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "staticmodel";

    /// <summary>Editor key of a material property: an asset selector narrowed to the catalogued <c>material</c> assets.</summary>
    internal const string MaterialEditorKey = "static-model-material";

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;

    private MGElement _viewportContent;
    private MGElement _inspectorRoot;
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;
    private ModelPreviewViewport _viewport;
    private WorldViewportPanel _viewportPanel;
    private string _statusMessage = string.Empty;

    private StaticModelAssetDocument _document;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private bool _isDirty;
    private bool _disposed;
    private readonly DocumentInspectorHistory _history;

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    public StaticModelAssetDocumentPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, IWindowInputSource windowInputSource = null)
    {
        ArgumentNullException.ThrowIfNull(window);

        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.StaticModel, OnDocumentChanged);
    }

    public StaticModelAssetDocument Document => _document;

    public string LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    /// <summary>Text of the status line.</summary>
    public string StatusMessage => _statusMessage;

    public event Action<StaticModelAssetDocumentPanel> DirtyStateChanged;

    /// <summary>
    /// Gives the panel the id of its history context (the id of its tab). From then on a material edit is an entry of the editor
    /// history (ADR-0315, D2) and the modified state of the document is the history's, not the panel's own flag; without it an
    /// edit only marks the panel modified.
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    /// <summary>True when the document is modified: its history says so, or an edit that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    public static bool TryLoadAsset(string fullPath, out StaticModelAssetDocument document, out string error)
    {
        document = null;
        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.StaticModel, StringComparison.OrdinalIgnoreCase))
        {
            error = $"'{fullPath}' is not a {Constants.FileNameExtensions.StaticModel} file.";
            return false;
        }

        return StaticModelAssetDocument.TryLoad(fullPath, out document, out error);
    }

    /// <summary>Builds the viewport of the tab on first call; returns the same element afterwards.</summary>
    public MGElement CreateContent()
    {
        if (_viewportContent != null)
        {
            return _viewportContent;
        }

        if (_editorRuntime != null && _graphicsDevice != null && _windowInputSource != null)
        {
            // ADR-0307: the preview world of the model is shown in the standard viewport, which frames the model when it opens.
            _viewport = new ModelPreviewViewport(_editorRuntime);
            // A click selects the model, so F frames it again as in the entity document; the model cannot be moved.
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = true,
                EnablePreviewGizmo = false,
                PreviewSubject = () => _viewport.ModelEntity,
            };
            _viewportContent = _viewportPanel.CreateContent();
            _viewportPanel.SetWorldOverride(_viewport.GetOrCreatePreviewWorld());
            _viewportPanel.SetEnvironmentOverride(_viewport.EnvironmentOverride);
            RefreshPreview();
            FrameModel();
        }
        else
        {
            SetStatus("The 3D preview needs the editor runtime, which is not available.");
            _viewportContent = new MGTextBlock(_window, "The 3D preview needs the editor runtime, which is not available.")
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            };
        }

        return _viewportContent;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// The Inspector content of the tab: the model name and file, the status line, Save and Reload, and in an
    /// <see cref="MGInspector"/> the meshes and sub-meshes with their material pickers. Shown by the editor's Inspector while the tab is the active document; built on first call.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, "[b]Static model[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.8f,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_statusMessage))
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.7f,
            WrapText = true,
        };

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(8, 0, 8, 4),
        };
        toolbar.TryAddChild(CreateButton("Save", () => TrySaveLoadedAsset(out _)));
        toolbar.TryAddChild(CreateButton("Reload", RequestReload));

        // The meshes: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(MaterialEditorKey, CreateMaterialEditor);
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = registry,
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        root.TryAddChild(_headerText, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshInspectorRows();
        return _inspectorRoot;
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op while the viewport is not built.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        _viewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>Releases the input of the standard viewport when a press lands outside it; no-op while it is not built.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _viewportPanel?.ReleaseInputIfOutside(position);
    }

    /// <summary>Binds the standard viewport before the hosted runtime draws; no-op while it is not built.</summary>
    public void DrawViewport(GameTime gameTime)
    {
        _viewportPanel?.DrawViewport(gameTime);
    }

    /// <summary>Shows <paramref name="document"/>; the model of the previous one is released.</summary>
    public void LoadAsset(StaticModelAssetDocument document, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        StaticModel previousModel = _document?.Model;

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _document = document;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        SetDirty(false);
        _history.MarkSaved();
        RefreshInspector();
        FrameModel();

        // The viewport drops the entity of the previous model first; only then are its buffers released.
        if (previousModel != null && !ReferenceEquals(previousModel, document.Model))
        {
            ReleaseModel(previousModel);
        }
    }

    /// <summary>
    /// Takes the reloaded files into the document (ADR-0515). An unmodified document that depends on one of them is read
    /// again, which empties its history; any other one keeps its copy and only resolves its materials again.
    /// </summary>
    internal void ApplyModelReload(IReadOnlyCollection<Guid> assetIds, AssetContentManager assets)
    {
        if (_document?.Model is not { } model)
        {
            return;
        }

        if (!IsModified
            && StaticModelDependencies.Touches(model, _loadedCatalogId, assetIds, assets)
            && ReloadFromDisk())
        {
            return;
        }

        // A model no preview has shown has no resolved material to refresh.
        if (model.Meshes.Exists(mesh => mesh.Material != null))
        {
            model.RefreshResolvedMaterials(assets);
        }
    }

    /// <summary>Applies the text being typed in the inspector, which makes it an unsaved change.</summary>
    internal void CommitPendingEdit() => _inspector?.CommitPendingEdit();

    /// <summary>Says whether the document has unsaved changes; set by the editor, which also follows its history.</summary>
    internal Func<bool> IsModifiedSource { get; set; }

    /// <summary>Asks before the unsaved changes are dropped, and runs the action when the user accepts.</summary>
    internal Action<Action> AskDiscardChanges { get; set; }

    // The Reload button: unsaved changes are only dropped once the user said so.
    private void RequestReload()
    {
        _inspector?.CommitPendingEdit();
        if (!(IsModifiedSource?.Invoke() ?? IsDirty))
        {
            ReloadFromDisk();
            return;
        }

        AskDiscardChanges?.Invoke(() => ReloadFromDisk());
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out StaticModelAssetDocument document, out string error))
        {
            SetStatus(error);
            return false;
        }

        // The file replaces the document: what the history holds no longer applies to it.
        _history.Clear();
        LoadAsset(document, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    /// <summary>
    /// Sets the material of a mesh from automation text (a mesh index and a catalogued material id) and marks the document
    /// modified; nothing changes on failure.
    /// </summary>
    public bool TryApplyMaterialEdit(string meshIndexText, string materialIdText, out string error)
    {
        if (_document == null)
        {
            error = "No static model asset is loaded.";
            return false;
        }

        if (!_document.TryParseMeshIndex(meshIndexText, out int meshIndex, out error)
            || !StaticModelAssetDocument.TryParseMaterialId(materialIdText, null, out Guid materialId, out error))
        {
            SetStatus($"Cannot set the material: {error}");
            return false;
        }

        if (!TryApplyMaterial(meshIndex, StaticModelAssetDocument.WholeMesh, materialId, out error))
        {
            return false;
        }

        // The rows were built before the edit and no control made it: show the new material in them.
        string status = StatusMessage;
        RefreshInspector();
        SetStatus(status);
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;

        if (_document == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No static model asset is loaded.";
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _document.Model, EditorAssetSaveSource.StaticModelEditorPanel);
            SetDirty(false);
            _history.MarkSaved();
            SetStatus($"Saved {_loadedRelativePath}");
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            SetStatus($"Cannot save {_loadedRelativePath}: {exception.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // The viewport goes first: it stops showing the preview world before the world and the model are released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;
        _viewport?.Dispose();
        _viewport = null;

        if (_document != null)
        {
            ReleaseModel(_document.Model);
        }
    }

    /// <summary>Sets the material of a mesh or sub-mesh as an entry of the editor history (the panel is marked modified when no
    /// history holds it); nothing is recorded when it already has that material, and nothing changes on failure.</summary>
    internal bool TryApplyMaterial(int meshIndex, int subMeshIndex, Guid materialId, out string error)
    {
        StaticModelAssetDocument document = _document;
        Guid before = document.GetMaterialAssetId(meshIndex, subMeshIndex);

        // Writing the current material back checks the indices before anything is recorded.
        if (!document.TrySetMaterial(meshIndex, subMeshIndex, before, out error))
        {
            SetStatus($"Cannot set the material: {error}");
            return false;
        }

        var outcome = _history.Apply(
            $"Material of mesh {meshIndex}",
            before,
            materialId,
            id => document.TrySetMaterial(meshIndex, subMeshIndex, id, out _));
        if (outcome == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }

        if (outcome == DocumentChangeOutcome.Unchanged)
        {
            // The check above dropped the resolved material of the mesh: resolve it again.
            RefreshPreviewMaterials();
            SetStatus($"Mesh {meshIndex} material = {DescribeMaterial(materialId)}");
            return true;
        }

        SetStatus($"Mesh {meshIndex} material = {DescribeMaterial(materialId)} (not saved)");
        return true;
    }

    /// <summary>After a change, an undo or a redo: the preview shows the materials again, and after an undo or a redo the rows show them too.</summary>
    private void OnDocumentChanged(bool rebuildInspector)
    {
        RefreshPreviewMaterials();
        if (rebuildInspector)
        {
            RefreshInspectorRows();
            SetStatus(IsModified ? "Materials changed (not saved)" : "Materials are as saved");
        }
    }

    private void RefreshInspector()
    {
        RefreshInspectorRows();
        RefreshPreview();
    }

    private void RefreshInspectorRows()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_document == null)
        {
            _headerText.Text = "[b]Static model[/b]";
            _sourceText.Text = "No static model asset loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        StaticModel model = _document.Model;
        _headerText.Text = EditorMarkup.Bold(model.Name ?? string.Empty);
        _sourceText.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);

        var builder = new InspectorBuilder();
        var meshes = builder.Category("meshes", "Meshes");
        if (model.Meshes.Count == 0)
        {
            meshes.Header("none", "This model has no mesh.");
        }

        for (int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++)
        {
            StaticModelMesh mesh = model.Meshes[meshIndex];
            var meshGroup = meshes.Group($"mesh{meshIndex}", string.IsNullOrWhiteSpace(mesh.Name) ? $"Mesh {meshIndex}" : $"Mesh {meshIndex}  {mesh.Name}");
            int vertexCount = mesh.GetVertices().Count;
            int indexCount = mesh.GetIndices().Count;
            meshGroup.Property("vertices", new InspectorProperty<int>(() => vertexCount), "Vertices");
            meshGroup.Property("indices", new InspectorProperty<int>(() => indexCount), "Indices");
            if (mesh.MorphTargets.Count is > 0 and var shapeCount)
            {
                meshGroup.Property("shapes", new InspectorProperty<int>(() => shapeCount), "Morph shapes");
            }

            AddMaterialProperty(meshGroup, meshIndex, StaticModelAssetDocument.WholeMesh);

            for (int subMeshIndex = 0; subMeshIndex < mesh.SubMeshes.Count; subMeshIndex++)
            {
                SubMesh subMesh = mesh.SubMeshes[subMeshIndex];
                var subMeshGroup = meshGroup.Group(
                    $"submesh{subMeshIndex}",
                    string.IsNullOrWhiteSpace(subMesh.SlotName) ? $"Sub-mesh {subMeshIndex}" : $"Sub-mesh {subMeshIndex}  {subMesh.SlotName}");
                int primitiveCount = subMesh.PrimitiveCount;
                subMeshGroup.Property("primitives", new InspectorProperty<int>(() => primitiveCount), "Primitives");
                AddMaterialProperty(subMeshGroup, meshIndex, subMeshIndex);
            }
        }

        if (model.MorphClips.Count > 0)
        {
            BuildMorphClipRows(builder.Category("morph_clips", "Morph clips"), model);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    // ADR-0410: what a visual effect can play. Read-only: the clips are made in the glTF file the model was imported from.
    private static void BuildMorphClipRows(InspectorNodeBuilder clips, StaticModel model)
    {
        for (int clipIndex = 0; clipIndex < model.MorphClips.Count; clipIndex++)
        {
            StaticMorphClip clip = model.MorphClips[clipIndex];
            double duration = clip.DurationSeconds;
            int keyCount = 0;
            var shapes = new HashSet<int>();
            var nodes = new List<string>();
            foreach (StaticMorphChannel channel in clip.Channels)
            {
                keyCount += channel.Keys.Length;
                nodes.AddRange(channel.Nodes);
                foreach (StaticMorphKey key in channel.Keys)
                {
                    shapes.UnionWith(key.Weights.Targets);
                }
            }

            int shapeCount = shapes.Count;
            string nodeNames = string.Join(", ", nodes);
            var group = clips.Group($"clip{clipIndex}", clip.Name);
            group.Property("duration", new InspectorProperty<double>(() => duration), "Duration (s)");
            group.Property("shapes", new InspectorProperty<int>(() => shapeCount), "Shapes");
            group.Property("keys", new InspectorProperty<int>(() => keyCount), "Keys");
            group.Property("nodes", new InspectorProperty<string>(() => nodeNames), "Nodes");
        }
    }

    /// <summary>The material of a mesh or sub-mesh: an asset selector narrowed to the materials, written by
    /// <see cref="TryApplyMaterial"/> (an entry of the editor history); resetting it sets no material.</summary>
    private void AddMaterialProperty(InspectorNodeBuilder parent, int meshIndex, int subMeshIndex)
    {
        parent.Property(
            "material",
            new InspectorProperty<Guid>(
                    () => _document != null ? _document.GetMaterialAssetId(meshIndex, subMeshIndex) : Guid.Empty,
                    materialId => TryApplyMaterial(meshIndex, subMeshIndex, materialId, out _))
                .WithEditorKey(MaterialEditorKey)
                .WithDefaultValue(Guid.Empty),
            "Material");
    }

    private static IInspectorValueEditor CreateMaterialEditor(MGWindow window)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = static assetInfo => string.Equals(assetInfo.AssetType, StaticModelAssetDocument.MaterialAssetType, StringComparison.OrdinalIgnoreCase);
        return editor;
    }

    /// <summary>Shows the model of the document in the preview world, or empties the world when there is none to show.</summary>
    private void RefreshPreview()
    {
        if (_viewport == null)
        {
            return;
        }

        if (_document != null && _document.Model.Meshes.Count > 0)
        {
            RefreshPreviewMaterials();
        }
        else
        {
            _viewport.Clear();
            _viewportPanel?.SetSelectedEntity(null);
        }
    }

    /// <summary>Frames the model in the standard viewport, as the entity document frames its entity.</summary>
    private void FrameModel()
    {
        _viewportPanel?.FocusEntity(_viewport?.ModelEntity);
    }

    /// <summary>
    /// Puts the materials the document names on the previewed model: the model keeps the ones it resolved when it was
    /// first initialised, and a material that was just changed or removed has been dropped by the document.
    /// </summary>
    private void RefreshPreviewMaterials()
    {
        if (_viewport == null || _document == null || _editorRuntime?.AssetContentManager == null)
        {
            return;
        }

        // ShowModel gives the neutral preview material to a mesh that names none, then the rest is resolved from the ids.
        // It replaces the entity of the model, so a selection of the viewport on the previous one is dropped.
        _viewport.ShowModel(_document.Model);
        _viewportPanel?.SetSelectedEntity(null);
        _document.Model.RefreshResolvedMaterials(_editorRuntime.AssetContentManager);
    }

    private static string DescribeMaterial(Guid materialId)
    {
        if (materialId == Guid.Empty)
        {
            return "none";
        }

        AssetInfo info = AssetCatalog.Get(materialId);
        return info != null ? $"{info.Name} ({materialId:D})" : materialId.ToString("D");
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 84,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private static void ReleaseModel(StaticModel model)
    {
        foreach (StaticModelMesh mesh in model.Meshes)
        {
            mesh.VertexBuffer?.Dispose();
            mesh.IndexBuffer?.Dispose();
        }

        model.Dispose();
    }

    private void SetDirty(bool isDirty)
    {
        if (_isDirty == isDirty)
        {
            return;
        }

        _isDirty = isDirty;
        DirtyStateChanged?.Invoke(this);
    }

    private void SetStatus(string status)
    {
        _statusMessage = status ?? string.Empty;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(status);
        }
    }
}
