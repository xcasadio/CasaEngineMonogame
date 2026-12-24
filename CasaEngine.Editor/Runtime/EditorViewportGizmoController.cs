using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Runtime;

internal sealed class EditorViewportGizmoController : IDisposable
{
    private readonly record struct TransformSnapshot(ITransformableObject Transformable, Vector3 Position, Quaternion Orientation, Vector3 Scale);
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private sealed class ManipulationSession
    {
        public ManipulationSession(string description, List<TransformSnapshot> initialSnapshots)
        {
            Description = description;
            InitialSnapshots = initialSnapshots;
        }

        public string Description { get; }

        public List<TransformSnapshot> InitialSnapshots { get; }
    }

    private readonly HostedEditorGameAdapter _editorRuntime;
    private TransformGizmoComponent _gizmo;
    private MouseState _previousMouseState;
    private KeyboardState _previousKeyboardState;
    private bool _suppressSelectionChanged;
    private ManipulationSession _activeManipulation;
    private GizmoMode _activeMode = GizmoMode.Translate;
    private TransformSpace _activeSpace = TransformSpace.World;
    private IReadOnlyList<EditorCameraOverlayItem> _pickableCameraIcons;
    private IReadOnlyList<EditorLightOverlayItem> _pickableLightIcons;

    public EditorViewportGizmoController(HostedEditorGameAdapter editorRuntime)
    {
        _editorRuntime = editorRuntime;
    }

    private bool _constrainToXYPlane;

    /// <summary>
    /// Restricts the gizmo handles to the XY plane, used when the viewport runs in 2d mode.
    /// </summary>
    public bool ConstrainToXYPlane
    {
        get => _constrainToXYPlane;
        set
        {
            _constrainToXYPlane = value;

            if (_gizmo != null)
            {
                _gizmo.Gizmo.ConstrainToXYPlane = value;
            }
        }
    }

    public bool AllowSelectionPicking { get; set; } = true;

    private bool _picksHiddenEntities = true;

    /// <summary>
    /// True (the default) when a click can pick an entity whose <c>IsVisible</c> is false, or one under such an entity.
    /// False leaves them out of the picking pool; the hierarchy still selects them. Changing it rebuilds the pool.
    /// </summary>
    public bool PicksHiddenEntities
    {
        get => _picksHiddenEntities;
        set
        {
            if (_picksHiddenEntities == value)
            {
                return;
            }

            _picksHiddenEntities = value;
            RefreshSelectionPool();
        }
    }

    /// <summary>Rebuilds the picking pool, for when an entity was hidden or shown outside this controller.</summary>
    public void RefreshPickingPool() => RefreshSelectionPool();

    private void RefreshSelectionPool()
    {
        if (_gizmo?.SelectionWorld == null)
        {
            return;
        }

        // The pool is the only thing that changes: the selection stays as it is (an explicit selection joins the pool).
        var selection = _gizmo.CurrentSelection;
        ITransformableObject explicitSelection = selection.Count > 0 ? selection[0] : null;
        _gizmo.SetSelectionPool(GetViewportSelectableObjects(_gizmo.SelectionWorld, _picksHiddenEntities, explicitSelection));
    }

    /// <summary>
    /// The pointer hovers a handle of the visible gizmo, as of the last <see cref="Update"/> (the gizmo refreshes its
    /// hovered axis while the buttons are up). Read before the camera runs so a left press there belongs to the gizmo.
    /// </summary>
    public bool IsHoveringHandle => _gizmo != null
        && _gizmo.Gizmo.ActiveAxis != GizmoAxis.None
        && _gizmo.Gizmo.Selection.Count > 0; // Not CurrentSelection: it builds a list on each read (hot path).

    public bool AllowDeleteSelection { get; set; } = true;

    private bool _isSuspended;

    /// <summary>
    /// True while the view looks through a camera of the world (docs/tasks/editor-camera-gizmo-tasks.md, P6 h): the
    /// gizmo is not drawn and picks nothing, a manipulation in progress is dropped. The caller does not run
    /// <see cref="Update"/> meanwhile.
    /// </summary>
    public bool IsSuspended
    {
        get => _isSuspended;
        set
        {
            if (_isSuspended == value)
            {
                return;
            }

            _isSuspended = value;
            if (value)
            {
                CancelManipulation();
            }
        }
    }

    /// <summary>Asked at each draw: false hides the gizmo, whatever its selection. Null draws it.</summary>
    public Func<bool> CanDraw { get; set; }

    public EditorHistoryContext HistoryContext { get; set; } = DefaultHistoryContext;

    public GizmoMode ActiveMode
    {
        get => _activeMode;
        set
        {
            if (_activeMode == value)
            {
                return;
            }

            _activeMode = value;
            if (_gizmo?.Gizmo != null && _gizmo.Gizmo.ActiveMode != value)
            {
                _gizmo.Gizmo.ActiveMode = value;
            }

            ActiveModeChanged?.Invoke(value);
        }
    }

    public TransformSpace ActiveSpace
    {
        get => _activeSpace;
        set
        {
            if (_activeSpace == value)
            {
                return;
            }

            _activeSpace = value;
            if (_gizmo?.Gizmo != null && _gizmo.Gizmo.ActiveSpace != value)
            {
                _gizmo.Gizmo.ActiveSpace = value;
            }

            ActiveSpaceChanged?.Invoke(value);
        }
    }

    public event Action<Entity> SelectedEntityChanged;
    public event Action<IReadOnlyList<Entity>> DeleteEntitiesRequested;
    public event Action<GizmoMode> ActiveModeChanged;
    public event Action<TransformSpace> ActiveSpaceChanged;

    public void EnsureInitialized(RenderView renderView, CameraComponent camera, RenderTargetSurface surface, World world)
    {
        if (renderView == null || camera == null || surface == null)
        {
            return;
        }

        if (_gizmo == null)
        {
            _gizmo = new TransformGizmoComponent(_editorRuntime);
            _gizmo.Initialize();
            _gizmo.SelectionChanged += OnGizmoSelectionChanged;
            _gizmo.DeleteSelectionEvent += OnGizmoDeleteSelectionChanged;
            _gizmo.Gizmo.GizmoModeChangedEvent += OnGizmoModeChanged;
            _gizmo.Gizmo.TransformSpaceChangedEvent += OnGizmoTransformSpaceChanged;
        }

        _gizmo.ActiveCamera = camera;
        _gizmo.ActiveSurface = surface;
        _gizmo.SelectionWorld = world;
        _gizmo.IsActiveViewport = true;
        _gizmo.Gizmo.ActiveMode = _activeMode;
        _gizmo.Gizmo.ActiveSpace = _activeSpace;
        _gizmo.Gizmo.ConstrainToXYPlane = _constrainToXYPlane;
        _gizmo.SetSelectionPool(GetViewportSelectableObjects(world, _picksHiddenEntities));

        var overlayPipeline = renderView.Pipeline as OverlayViewPipeline ?? new OverlayViewPipeline();
        overlayPipeline.RenderGizmosAction = (_, _, frame) =>
        {
            if (!_isSuspended && (CanDraw == null || CanDraw()))
            {
                _gizmo.DrawForView(in frame);
            }
        };
        renderView.Pipeline = overlayPipeline;
    }

    public void Synchronize(CameraComponent camera, RenderTargetSurface surface, World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        _gizmo.ActiveCamera = camera;
        _gizmo.ActiveSurface = surface;
        _gizmo.SelectionWorld = world;
        RefreshPresentation();
    }

    public void ResetWorld(World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        CancelManipulation();
        _gizmo.SelectionWorld = world;
        ApplySelectionUpdate(() =>
        {
            _gizmo.ClearSelection();
            _gizmo.SetSelectionPool(GetViewportSelectableObjects(world, _picksHiddenEntities));
        });
        RefreshPresentation();
    }

    public void RefreshWorldSelection(World world, Entity selectedEntity)
    {
        SetSelectedTransformable(selectedEntity?.RootComponent, world);
    }

    public void SetSelectedEntity(Entity entity)
    {
        SetSelectedTransformable(entity?.RootComponent, entity?.World ?? _gizmo?.SelectionWorld);
    }

    public void SetSelectedTransformable(ITransformableObject transformable, World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        CancelManipulation();
        if (world != null)
        {
            _gizmo.SelectionWorld = world;
        }

        ApplySelectionUpdate(() =>
        {
            if (_gizmo.SelectionWorld != null)
            {
                _gizmo.SetSelectionPool(GetViewportSelectableObjects(_gizmo.SelectionWorld, _picksHiddenEntities, transformable));
            }

            _gizmo.ClearSelection();

            if (transformable != null)
            {
                _gizmo.AddToSelection(transformable);
            }
        });

        RefreshPresentation();
    }

    public void Deactivate()
    {
        if (_gizmo != null)
        {
            _gizmo.IsActiveViewport = false;
        }
    }

    /// <summary>
    /// For an input frame that skips <see cref="Update"/> (Play, camera pilot, preview without a gizmo): keeps the last
    /// keyboard state, so that a key held across those frames is not read as a new press afterwards.
    /// </summary>
    public void TrackKeyboard(in KeyboardState keyboardState)
    {
        _previousKeyboardState = keyboardState;
    }

    public void Update(
        GameTime gameTime,
        ViewInputContext inputContext,
        bool receivesInput,
        bool isKeyboardFocused,
        CameraComponent camera,
        RenderTargetSurface surface,
        World world,
        ViewportNavigationResult? navigationResult = null)
    {
        if (_gizmo == null || camera == null || surface == null)
        {
            CancelManipulation();
            _previousKeyboardState = inputContext.KeyboardState;
            _previousMouseState = inputContext.MouseState;
            return;
        }

        _gizmo.ActiveCamera = camera;
        _gizmo.ActiveSurface = surface;
        _gizmo.SelectionWorld = world;
        _gizmo.Gizmo.ActiveViewport = new Viewport(0, 0, surface.ViewportRect.Width, surface.ViewportRect.Height);
        _gizmo.Gizmo.UpdateCameraProperties(camera.ViewMatrix, camera.ProjectionMatrix, camera.WorldMatrixNoScale.Translation);

        if (!receivesInput && !isKeyboardFocused)
        {
            CancelManipulation();
            _gizmo.IsActiveViewport = false;
            _gizmo.Gizmo.RefreshPresentation();
            _previousKeyboardState = inputContext.KeyboardState;
            _previousMouseState = inputContext.MouseState;
            return;
        }

        var keyboardState = inputContext.KeyboardState;
        var mouseState = inputContext.MouseState;

        _gizmo.IsActiveViewport = receivesInput;

        // Gizmo modes on W, E, R and 4 (ADR-0089), rules in EditorViewportGizmoInput.
        GizmoMode? requestedMode = EditorViewportGizmoInput.ReadModeKey(
            keyboardState,
            _previousKeyboardState,
            isKeyboardFocused,
            mouseState.RightButton == ButtonState.Pressed);
        if (requestedMode.HasValue)
        {
            ActiveMode = requestedMode.Value;
        }

        _gizmo.Gizmo.PrecisionModeEnabled = isKeyboardFocused && (keyboardState.IsKeyDown(Keys.LeftShift) || keyboardState.IsKeyDown(Keys.RightShift));

        if (isKeyboardFocused && IsNewKeyPress(keyboardState, Keys.O))
        {
            ActiveSpace = ActiveSpace == TransformSpace.Local ? TransformSpace.World : TransformSpace.Local;
        }

        if (isKeyboardFocused && IsNewKeyPress(keyboardState, Keys.I))
        {
            _gizmo.Gizmo.SnapEnabled = !_gizmo.Gizmo.SnapEnabled;
        }

        if (isKeyboardFocused && IsNewKeyPress(keyboardState, Keys.P))
        {
            _gizmo.Gizmo.NextPivotType();
        }

        if (AllowSelectionPicking && isKeyboardFocused && IsNewKeyPress(keyboardState, Keys.Escape))
        {
            _gizmo.Gizmo.Clear();
        }

        if (EditorViewportGizmoInput.ReadDeleteKey(keyboardState, _previousKeyboardState, isKeyboardFocused, mouseState.LeftButton, IsHoveringHandle))
        {
            // On the release frame of a drag the move is not recorded yet, and the deletion drops the manipulation.
            if (mouseState.LeftButton == ButtonState.Released)
            {
                CommitManipulationIfNeeded();
            }

            _gizmo.Gizmo.RequestDeleteSelection();
        }

        if (!receivesInput)
        {
            _gizmo.Gizmo.RefreshPresentation();
            _previousKeyboardState = keyboardState;
            _previousMouseState = mouseState;
            return;
        }

        bool leftJustPressed = mouseState.LeftButton == ButtonState.Pressed
            && _previousMouseState.LeftButton == ButtonState.Released;
        bool leftJustReleased = mouseState.LeftButton == ButtonState.Released
            && _previousMouseState.LeftButton == ButtonState.Pressed;

        // 2D views pick on the press, the perspective view on a released click (D9, ADR-0089).
        ViewportSelectionRequest selection = EditorViewportGizmoInput.ReadSelection(
            keyboardState,
            leftJustPressed,
            navigationResult,
            AllowSelectionPicking);

        if (leftJustPressed)
        {
            BeginManipulationIfNeeded();
        }

        if (selection.Pick == ViewportSelectionPick.OnPress)
        {
            PickSelection(mouseState, selection, camera, surface);
        }

        _gizmo.Gizmo.Update(gameTime, keyboardState, mouseState);

        if (selection.Pick == ViewportSelectionPick.OnClickRelease)
        {
            PickSelection(mouseState, selection, camera, surface);
        }

        if (leftJustReleased)
        {
            CommitManipulationIfNeeded();
        }

        _previousKeyboardState = keyboardState;
        _previousMouseState = mouseState;
    }

    /// <summary>
    /// Gives the camera and light icons a click can touch (docs/tasks/editor-camera-gizmo-tasks.md, P2): the lists the
    /// overlay collectors filled for the last drawn frame, or null for a kind of icon the view does not draw. The lists
    /// are kept, not copied.
    /// </summary>
    public void SetPickableIcons(
        IReadOnlyList<EditorCameraOverlayItem> cameras,
        IReadOnlyList<EditorLightOverlayItem> lights)
    {
        _pickableCameraIcons = cameras;
        _pickableLightIcons = lights;
    }

    /// <summary>
    /// A click on an icon wins over the bounds test; otherwise the gizmo picks by ray against the bounds of the entities.
    /// A handle of the gizmo under the pointer keeps the click, as it does for the bounds test.
    /// </summary>
    private void PickSelection(MouseState mouseState, ViewportSelectionRequest selection, CameraComponent camera, RenderTargetSurface surface)
    {
        var pointer = new Vector2(mouseState.X, mouseState.Y);

        if (_gizmo.Gizmo.ActiveAxis == GizmoAxis.None && TrySelectIcon(pointer, selection, camera, surface))
        {
            return;
        }

        _gizmo.Gizmo.SelectEntities(pointer, selection.AddToSelection, selection.RemoveFromSelection);
    }

    private bool TrySelectIcon(Vector2 pointer, ViewportSelectionRequest selection, CameraComponent camera, RenderTargetSurface surface)
    {
        if (_pickableCameraIcons == null && _pickableLightIcons == null)
        {
            return false;
        }

        var viewport = new Viewport(0, 0, surface.ViewportRect.Width, surface.ViewportRect.Height);
        Matrix view = camera.ViewMatrix;
        Matrix projection = camera.ProjectionMatrix;
        Entity owner = EditorOverlayIconPicker.Pick(
            pointer,
            viewport,
            in view,
            in projection,
            camera.WorldMatrixNoScale.Translation,
            _pickableCameraIcons,
            _pickableLightIcons);

        // The icons are those of the last drawn frame: the entity may have gone since.
        SceneComponent root = owner != null && !owner.ToBeRemoved ? owner.RootComponent : null;
        if (root == null)
        {
            return false;
        }

        if (selection.RemoveFromSelection)
        {
            _gizmo.RemoveFromSelection(root);
            return true;
        }

        if (!selection.AddToSelection)
        {
            // Same as the bounds pick: the selection starts empty, and the change is reported once, with the new entity.
            _suppressSelectionChanged = true;
            try
            {
                _gizmo.ClearSelection();
            }
            finally
            {
                _suppressSelectionChanged = false;
            }
        }

        _gizmo.AddToSelection(root);
        return true;
    }

    public void Dispose()
    {
        if (_gizmo != null)
        {
            CancelManipulation();
            _gizmo.Gizmo.TransformSpaceChangedEvent -= OnGizmoTransformSpaceChanged;
            _gizmo.Gizmo.GizmoModeChangedEvent -= OnGizmoModeChanged;
            _gizmo.DeleteSelectionEvent -= OnGizmoDeleteSelectionChanged;
            _gizmo.SelectionChanged -= OnGizmoSelectionChanged;
            _gizmo.ClearSelection();
            _editorRuntime.Components.Remove(_gizmo);
            _gizmo.Dispose();
            _gizmo = null;
        }
    }

    private void OnGizmoSelectionChanged(object sender, List<ITransformableObject> selection)
    {
        if (_suppressSelectionChanged)
        {
            return;
        }

        var selectedEntity = selection
            .OfType<EntityComponent>()
            .Select(component => component.Owner)
            .FirstOrDefault(owner => owner != null);

        SelectedEntityChanged?.Invoke(selectedEntity);
    }

    private void OnGizmoDeleteSelectionChanged(object sender, List<ITransformableObject> selection)
    {
        if (!AllowDeleteSelection)
        {
            return;
        }

        var entities = GetSelectedEntities(selection);
        if (entities.Count == 0)
        {
            return;
        }

        CancelManipulation();
        DeleteEntitiesRequested?.Invoke(entities);
    }

    private void OnGizmoModeChanged(object sender, EventArgs e)
    {
        if (_gizmo?.Gizmo == null)
        {
            return;
        }

        GizmoMode mode = _gizmo.Gizmo.ActiveMode;
        if (_activeMode == mode)
        {
            return;
        }

        _activeMode = mode;
        ActiveModeChanged?.Invoke(mode);
    }

    private void OnGizmoTransformSpaceChanged(object sender, EventArgs e)
    {
        if (_gizmo?.Gizmo == null)
        {
            return;
        }

        TransformSpace space = _gizmo.Gizmo.ActiveSpace;
        if (_activeSpace == space)
        {
            return;
        }

        _activeSpace = space;
        ActiveSpaceChanged?.Invoke(space);
    }

    private void ApplySelectionUpdate(Action updateSelection)
    {
        _suppressSelectionChanged = true;
        try
        {
            updateSelection();
        }
        finally
        {
            _suppressSelectionChanged = false;
        }
    }

    private void RefreshPresentation()
    {
        if (_gizmo?.ActiveCamera != null)
        {
            _gizmo.Gizmo.UpdateCameraProperties(
                _gizmo.ActiveCamera.ViewMatrix,
                _gizmo.ActiveCamera.ProjectionMatrix,
                _gizmo.ActiveCamera.WorldMatrixNoScale.Translation);
        }

        if (_gizmo?.ActiveSurface != null)
        {
            var viewportRect = _gizmo.ActiveSurface.ViewportRect;
            _gizmo.Gizmo.ActiveViewport = new Viewport(0, 0, viewportRect.Width, viewportRect.Height);
        }

        _gizmo?.Gizmo.RefreshPresentation();
    }

    private void BeginManipulationIfNeeded()
    {
        if (_gizmo == null
            || _gizmo.Gizmo.ActiveAxis == GizmoAxis.None
            || _gizmo.CurrentSelection.Count == 0)
        {
            return;
        }

        _activeManipulation = new ManipulationSession(
            BuildManipulationDescription(_gizmo.Gizmo.ActiveMode, _gizmo.CurrentSelection.Count),
            CaptureSelectionSnapshots(_gizmo.CurrentSelection));
    }

    private void CommitManipulationIfNeeded()
    {
        if (_gizmo == null || _activeManipulation == null)
        {
            return;
        }

        var initialSnapshots = _activeManipulation.InitialSnapshots;
        string description = _activeManipulation.Description;
        var finalSnapshots = CaptureSnapshots(initialSnapshots);
        if (!HasTransformDifference(initialSnapshots, finalSnapshots))
        {
            _activeManipulation = null;
            return;
        }

        var command = new EditorDelegateCommand(
            description,
            () => ApplySnapshots(finalSnapshots),
            () => ApplySnapshots(initialSnapshots));

        _activeManipulation = null;
        EditorHistoryService.Current.Execute(
            HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext,
            command);
    }

    private void CancelManipulation()
    {
        _activeManipulation = null;
    }

    private void ApplySnapshots(IReadOnlyList<TransformSnapshot> snapshots)
    {
        for (int index = 0; index < snapshots.Count; index++)
        {
            var snapshot = snapshots[index];
            snapshot.Transformable.Position = snapshot.Position;
            snapshot.Transformable.Orientation = snapshot.Orientation;
            snapshot.Transformable.Scale = snapshot.Scale;
        }

        RefreshPresentation();
    }

    private static List<TransformSnapshot> CaptureSelectionSnapshots(IReadOnlyList<ITransformableObject> selection)
    {
        var snapshots = new List<TransformSnapshot>(selection.Count);
        for (int index = 0; index < selection.Count; index++)
        {
            var transformable = selection[index];
            snapshots.Add(new TransformSnapshot(transformable, transformable.Position, transformable.Orientation, transformable.Scale));
        }

        return snapshots;
    }

    private static List<TransformSnapshot> CaptureSnapshots(IReadOnlyList<TransformSnapshot> snapshots)
    {
        var result = new List<TransformSnapshot>(snapshots.Count);
        for (int index = 0; index < snapshots.Count; index++)
        {
            var transformable = snapshots[index].Transformable;
            result.Add(new TransformSnapshot(transformable, transformable.Position, transformable.Orientation, transformable.Scale));
        }

        return result;
    }

    private static bool HasTransformDifference(IReadOnlyList<TransformSnapshot> initialSnapshots, IReadOnlyList<TransformSnapshot> finalSnapshots)
    {
        if (initialSnapshots.Count != finalSnapshots.Count)
        {
            return true;
        }

        for (int index = 0; index < initialSnapshots.Count; index++)
        {
            var initial = initialSnapshots[index];
            var final = finalSnapshots[index];
            if (!Equals(initial.Transformable, final.Transformable)
                || initial.Position != final.Position
                || initial.Orientation != final.Orientation
                || initial.Scale != final.Scale)
            {
                return true;
            }
        }

        return false;
    }

    private static string BuildManipulationDescription(GizmoMode mode, int selectionCount)
    {
        string operation = mode switch
        {
            GizmoMode.Rotate => "Rotate",
            GizmoMode.NonUniformScale => "Scale",
            GizmoMode.UniformScale => "Scale",
            _ => "Move",
        };

        return selectionCount == 1
            ? $"{operation} Entity"
            : $"{operation} {selectionCount} Entities";
    }

    private bool IsNewKeyPress(KeyboardState keyboardState, Keys key)
    {
        return keyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);
    }

    private static List<Entity> GetSelectedEntities(IReadOnlyList<ITransformableObject> selection)
    {
        var entities = new List<Entity>(selection.Count);
        var selectedEntities = new HashSet<Entity>();

        for (int index = 0; index < selection.Count; index++)
        {
            if (selection[index] is not EntityComponent { Owner: { } owner })
            {
                continue;
            }

            if (selectedEntities.Add(owner))
            {
                entities.Add(owner);
            }
        }

        if (entities.Count <= 1)
        {
            return entities;
        }

        var filteredEntities = new List<Entity>(entities.Count);
        for (int index = 0; index < entities.Count; index++)
        {
            var entity = entities[index];
            if (!HasSelectedAncestor(entity, selectedEntities))
            {
                filteredEntities.Add(entity);
            }
        }

        return filteredEntities;
    }

    private static bool HasSelectedAncestor(Entity entity, HashSet<Entity> selectedEntities)
    {
        for (var parent = entity.Parent; parent != null; parent = parent.Parent)
        {
            if (selectedEntities.Contains(parent))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<ITransformableObject> GetViewportSelectableObjects(World world, bool includeHiddenEntities, ITransformableObject explicitSelection = null)
    {
        var selectables = new List<ITransformableObject>();

        foreach (var entity in world.Entities)
        {
            AddSelectableRoots(entity, selectables, includeHiddenEntities);
        }

        if (explicitSelection != null && !selectables.Contains(explicitSelection))
        {
            selectables.Add(explicitSelection);
        }

        return selectables;
    }

    /// <summary>
    /// Adds the root component of <paramref name="entity"/> and of its descendants. When
    /// <paramref name="includeHiddenEntities"/> is false, an entity whose <c>IsVisible</c> is false and everything under
    /// it are left out: the game does not draw them.
    /// </summary>
    internal static void AddSelectableRoots(Entity entity, List<ITransformableObject> selectables, bool includeHiddenEntities)
    {
        if (!includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        if (entity.RootComponent != null)
        {
            selectables.Add(entity.RootComponent);
        }

        foreach (var child in entity.Children)
        {
            AddSelectableRoots(child, selectables, includeHiddenEntities);
        }
    }
}