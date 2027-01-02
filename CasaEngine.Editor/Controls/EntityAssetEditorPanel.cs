using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

public sealed class EntityAssetEditorPanel : IDisposable
{
    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly FrameCachedWindowInputSource _windowInputSource;
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;

    private WorldViewportPanel _viewportPanel;
    private MGElement _viewportContent;
    private Entity _selectedEntity;
    private EntityComponent _selectedComponent;
    private ComponentSelectionMemo _selectionMemo;
    private Entity _entity;
    private string _loadedRelativePath;
    private byte[] _announcedContent;
    private Guid _loadedCatalogId;
    private string _historyContextId;
    private readonly ExternalFileWatch _fileWatch = new();

    internal EntityAssetEditorPanel(
        MGWindow window,
        GraphicsDevice graphicsDevice,
        HostedEditorGameAdapter editorRuntime,
        FrameCachedWindowInputSource windowInputSource)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "EntityAssetPreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Continuous,
        });
    }

    public Entity LoadedEntity => _entity;

    public Entity SelectedEntity => _selectedEntity ?? _entity;

    public EntityComponent SelectedComponent => _selectedComponent;

    public string LoadedRelativePath => _loadedRelativePath;

    public EditorHistoryContext HistoryContext => string.IsNullOrWhiteSpace(_historyContextId)
        ? EditorHistoryContext.Empty
        : new EditorHistoryContext(EditorHistoryContextKind.Entity, _historyContextId);

    public bool IsDirty => TryGetHistoryContext(out var historyContext) && EditorDirtyStateService.Current.IsDirty(historyContext);

    public event Action<Entity> SelectedEntityChanged;

    public event Action<EntityComponent> SelectedComponentChanged;

    /// <summary>The <see cref="WorldViewportPanel.DropFailed"/> of the view of this asset.</summary>
    public event Action<string> DropFailed;

    /// <summary>Another program changed the file and the asset was read again: its history no longer applies.</summary>
    public event Action ExternalChangeRead;

    /// <summary>Another program changed the file of a modified asset: the edits are kept, and saving asks first.</summary>
    public event Action<string> ExternalChangeKept;

    /// <summary>The <see cref="WorldViewportPanel.HasUnsavedChanges"/> of the view. Set before <see cref="CreateContent"/>.</summary>
    public Func<Guid, bool> HasUnsavedChanges { get; set; }

    public MGElement CreateContent()
    {
        if (_viewportContent != null)
        {
            return _viewportContent;
        }

        _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource);
        _viewportPanel.EnablePreviewSelection = true;
        _viewportPanel.AcceptsMaterialDrop = true;
        _viewportPanel.DropFailed += reason => DropFailed?.Invoke(reason);
        _viewportPanel.HasUnsavedChanges = HasUnsavedChanges;
        _viewportPanel.SelectedComponentRestored += SetSelectedComponent;
        _viewportPanel.PreviewSubject = () => _entity;
        _viewportPanel.SelectedEntityChanged += OnViewportSelectedEntityChanged;
        _viewportContent = _viewportPanel.CreateContent();
        BindViewport(focusEntity: true);
        return _viewportContent;
    }

    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);

        _historyContextId = historyContextId;
        if (_viewportPanel != null)
        {
            _viewportPanel.GizmoHistoryContext = HistoryContext;
        }
    }

    public void LoadAsset(Entity entity, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        _entity = entity;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        _fileWatch.Follow(fullPath);
        SetSelection(entity, null);
        RebuildPreviewWorld();

        if (TryGetHistoryContext(out var historyContext))
        {
            EditorDirtyStateService.Current.MarkSaved(historyContext);
        }
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        if (IsDirty)
        {
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out string followError))
        {
            Logs.WriteWarning(followError);
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var entity, out string error))
        {
            Logs.WriteWarning(error);
            return false;
        }

        LoadAsset(entity, fullPath);
        return true;
    }

    /// <summary>Reads again an unmodified asset whose file another program changed; true when it did. A modified one
    /// keeps its edits and says so once.</summary>
    public bool FollowExternalChange()
    {
        FollowRename();
        byte[] content = _fileWatch.ReadChange();
        if (content == null)
        {
            return false;
        }

        if (IsDirty)
        {
            if (!ReferenceEquals(_announcedContent, null) && content.AsSpan().SequenceEqual(_announcedContent))
            {
                return false;
            }

            _announcedContent = content;
            ExternalChangeKept?.Invoke($"{Path.GetFileName(_loadedRelativePath)} changed on disk. "
                                       + "The unsaved edits are kept: saving will ask first.");
            return false;
        }

        // A file still being written cannot be parsed: the shown asset stays, and the next report tries again.
        if (!ReloadFromDisk())
        {
            return false;
        }

        ExternalChangeRead?.Invoke();
        return true;
    }

    /// <summary>Whether the asset is modified and another program changed its file.</summary>
    public bool HasExternalConflict()
    {
        FollowRename();
        return IsDirty && _fileWatch.ReadChange() != null;
    }

    /// <summary>The content another program wrote, to be passed to <see cref="AcceptExternalVersion"/>.</summary>
    internal byte[] ReadExternalVersion() => _fileWatch.ReadChange();

    /// <summary>The author accepted to overwrite <paramref name="version"/>: the next save writes over it, and no other.</summary>
    internal void AcceptExternalVersion(byte[] version)
    {
        if (version != null)
        {
            _fileWatch.Accept(version);
        }
    }

    // The asset can be renamed in the editor while its document is open: the watch goes with it.
    private void FollowRename()
    {
        if (!string.IsNullOrWhiteSpace(_loadedRelativePath)
            && OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out _))
        {
            _fileWatch.MoveTo(Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath));
        }
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;

        if (_entity == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No entity is loaded.";
            return false;
        }

        if (!IsDirty)
        {
            return true;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        _fileWatch.MoveTo(fullPath);
        if (_fileWatch.ReadChange() != null)
        {
            errorMessage = $"'{_loadedRelativePath}' changed on disk since it was loaded. Use File > Save and answer Yes to overwrite it.";
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _entity, EditorAssetSaveSource.EntityAssetEditorPanel);
            _fileWatch.Follow(fullPath);

            if (TryGetHistoryContext(out var historyContext))
            {
                EditorDirtyStateService.Current.MarkSaved(historyContext);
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

    public void SetSelectedComponent(EntityComponent component)
    {
        if (component != null && !ContainsEntity(component.Owner))
        {
            component = null;
        }

        SetSelection(component?.Owner ?? SelectedEntity, component);
    }

    /// <summary>Selects again what was selected when a model read again rebuilt its sub meshes (ADR-0515).</summary>
    public void RestoreSelectionAfterModelReload()
    {
        var resolved = _selectionMemo.Resolve(_selectedComponent);
        if (!ReferenceEquals(resolved, _selectedComponent))
        {
            SetSelectedComponent(resolved);
        }
    }

    public void SetSelectedEntity(Entity entity)
    {
        SetSelection(entity, _selectedComponent);
    }

    public void FocusEntity(Entity entity)
    {
        _viewportPanel?.FocusEntity(entity);
    }

    public void Update(GameTime gameTime)
    {
        _previewWorldDriver.Tick(gameTime);
        if (_fileWatch.TakeSignal())
        {
            FollowExternalChange();
        }
    }

    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        _viewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    public void ReleaseInputIfOutside(Point position)
    {
        _viewportPanel?.ReleaseInputIfOutside(position);
    }

    public void DrawViewport(GameTime gameTime)
    {
        _viewportPanel?.DrawViewport(gameTime);
    }

    public void Dispose()
    {
        if (_viewportPanel != null)
        {
            _viewportPanel.SelectedEntityChanged -= OnViewportSelectedEntityChanged;
        }

        _viewportPanel?.Dispose();
        _previewWorldDriver.Dispose();
        _fileWatch.Dispose();
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        var result = new List<string>(8)
        {
            $"Loaded entity: {DescribeEntity(_entity)}",
            $"Selected entity: {DescribeEntity(SelectedEntity)}",
            $"Selected component: {DescribeComponent(_selectedComponent)}",
            $"Loaded path: {_loadedRelativePath ?? "<none>"}",
            $"History context: {(HistoryContext.IsEmpty ? "<empty>" : $"{HistoryContext.Kind}:{HistoryContext.Id}")}",
        };

        var viewportStates = _viewportPanel?.GetAutomationStateSnapshot();
        if (viewportStates != null)
        {
            for (int index = 0; index < viewportStates.Count; index++)
            {
                result.Add($"Viewport {viewportStates[index]}");
            }
        }

        return result;
    }

    internal static bool TryLoadAsset(string fullPath, out Entity entity, out string error)
    {
        entity = new Entity();
        error = string.Empty;

        if (!File.Exists(fullPath))
        {
            error = $"'{fullPath}' does not exist.";
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["root_component"] == null && document["components"] == null)
            {
                error = $"'{fullPath}' is not an entity: it has no 'root_component' nor 'components'.";
                return false;
            }

            entity.Load(document);
            entity.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(entity.FileName)
                            ?? AssetCatalog.GetByFileName(entity.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                entity.Name = assetInfo.Name;
                entity.AssetId = assetInfo.Id;
                entity.FileName = assetInfo.FileName;
            }
            else
            {
                entity.AssetId = entity.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            error = $"'{fullPath}' could not be loaded: {exception.Message}";
            return false;
        }
    }

    private void RebuildPreviewWorld()
    {
        _previewWorldDriver.Clear();

        if (_entity == null)
        {
            _viewportPanel?.SetWorldOverride(null);
            return;
        }

        EnsurePreviewWorldCreated();
        BindViewport(focusEntity: true);
    }

    private void EnsurePreviewWorldCreated()
    {
        if (_previewWorldDriver.World != null || _entity == null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            PreviewWorldLightRig.AddDefaultLights(world);
            world.AddEntity(_entity);
        });
    }

    private void BindViewport(bool focusEntity)
    {
        if (_viewportPanel == null)
        {
            return;
        }

        _viewportPanel.SetWorldOverride(_entity == null ? null : _previewWorldDriver.World);
        _viewportPanel.SetEnvironmentOverride(_environmentOverride);
        _viewportPanel.GizmoHistoryContext = HistoryContext;
        SyncViewportSelection();
        if (focusEntity)
        {
            _viewportPanel.FocusEntity(_entity);
        }
    }

    private void SyncViewportSelection()
    {
        if (_viewportPanel == null)
        {
            return;
        }

        var transformable = GetSelectedTransformable();
        _viewportPanel.EnablePreviewGizmo = transformable != null;
        _viewportPanel.SetSelectedEntity(SelectedEntity);
        _viewportPanel.SetSelectedTransformable(transformable);
    }

    private ITransformableObject GetSelectedTransformable()
    {
        if (_selectedComponent is SceneComponent sceneComponent)
        {
            return sceneComponent;
        }

        return _selectedComponent == null ? SelectedEntity?.RootComponent : null;
    }

    private void OnViewportSelectedEntityChanged(Entity entity)
    {
        if (_entity == null)
        {
            return;
        }

        if (entity == null)
        {
            SetSelection(_entity, null);
            return;
        }

        if (ContainsEntity(entity))
        {
            SetSelection(entity, null);
        }
    }

    private void SetSelection(Entity entity, EntityComponent component)
    {
        Entity normalizedEntity = NormalizeSelectedEntity(entity);
        if (component != null && !ReferenceEquals(component.Owner, normalizedEntity))
        {
            component = null;
        }

        bool entityChanged = !ReferenceEquals(_selectedEntity, normalizedEntity);
        bool componentChanged = !ReferenceEquals(_selectedComponent, component);
        if (!entityChanged && !componentChanged)
        {
            return;
        }

        _selectedEntity = normalizedEntity;
        _selectedComponent = component;
        _selectionMemo = ComponentSelectionMemo.Capture(component);
        SyncViewportSelection();

        if (entityChanged)
        {
            SelectedEntityChanged?.Invoke(_selectedEntity);
        }

        if (componentChanged)
        {
            SelectedComponentChanged?.Invoke(_selectedComponent);
        }
    }

    private Entity NormalizeSelectedEntity(Entity entity)
    {
        if (_entity == null)
        {
            return null;
        }

        if (entity == null || !ContainsEntity(entity))
        {
            return _entity;
        }

        return entity;
    }

    private bool ContainsEntity(Entity entity)
    {
        if (_entity == null || entity == null)
        {
            return false;
        }

        return ContainsEntity(_entity, entity);
    }

    private static bool ContainsEntity(Entity current, Entity candidate)
    {
        if (ReferenceEquals(current, candidate))
        {
            return true;
        }

        foreach (var child in current.Children)
        {
            if (ContainsEntity(child, candidate))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Entity, _historyContextId);
        return true;
    }

    private static string DescribeEntity(Entity entity)
    {
        return entity == null
            ? "<null>"
            : $"'{entity.Name}'";
    }

    private static string DescribeComponent(EntityComponent component)
    {
        if (component == null)
        {
            return "<null>";
        }

        return $"'{component.GetType().Name}' owner={DescribeEntity(component.Owner)}";
    }
}