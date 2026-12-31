using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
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
    // The local pose of a scene component, the world values of anything else.
    private readonly record struct TransformSnapshot(ITransformableObject Transformable, Vector3 Position, Quaternion Orientation, Vector3 Scale);
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    // Open in the history from the press to the release (ADR-0441): whatever the history cancels, it gives the poses back.
    private sealed class ManipulationSession : IEditorPointerGesture
    {
        private readonly EditorViewportGizmoController _controller;

        public ManipulationSession(EditorViewportGizmoController controller, string description, List<TransformSnapshot> initialSnapshots)
        {
            _controller = controller;
            Description = description;
            InitialSnapshots = initialSnapshots;
        }

        public string Description { get; }

        public void Cancel() => _controller.RestoreManipulation(this);

        public void Suspend() => _controller.SuspendManipulation(this);

        public void Resume() => _controller.ResumeManipulation(this);

        /// <summary>The poses of the drag while it is suspended.</summary>
        public List<TransformSnapshot> SuspendedSnapshots { get; set; }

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

    // The handles of the components (ADR-0398). While one is selected it replaces the selected object in the gizmo, without
    // entering the picking pool; _selectedTransformable is the object to give back.
    private readonly ViewportHandleTransformable _handleTransformable = new();
    private IViewportHandleSource _handles;
    private ITransformableObject _selectedTransformable;
    private ViewportLeftButtonGate _leftButtonGate;
    private bool _isHandleInGizmo;
    private bool _isDraggingHandle;
    private bool _deleteKeyBelongsToHandles;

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
        ITransformableObject explicitSelection = _isHandleInGizmo
            ? _selectedTransformable
            : selection.Count > 0 ? selection[0] : null;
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
            ApplyModeToGizmo();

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

    /// <summary>
    /// The handles this view edits, or null (the default) for a view without handles. The source belongs to the caller.
    /// </summary>
    public IViewportHandleSource Handles
    {
        get => _handles;
        set
        {
            if (ReferenceEquals(_handles, value))
            {
                return;
            }

            CancelHandleDrag();
            if (_handles != null)
            {
                _handles.Selection.Changed -= SynchronizeHandle;
            }

            _handles = value;
            if (_handles != null)
            {
                _handles.Selection.Changed += SynchronizeHandle;
            }

            SynchronizeHandle();
        }
    }

    /// <summary>True while the mouse drags a handle, from the press on an axis to the release or the cancellation.</summary>
    public bool IsDraggingHandle => _isDraggingHandle;

    // A handle only moves: the mode of the user comes back when no handle is selected.
    private GizmoMode EffectiveMode => _isHandleInGizmo ? GizmoMode.Translate : _activeMode;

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
        _gizmo.Gizmo.ActiveMode = EffectiveMode;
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
        SynchronizeHandle();
        RefreshPresentation();
    }

    public void ResetWorld(World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        CancelManipulation();
        _handles?.Selection.Clear();
        _selectedTransformable = null;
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

    /// <summary>
    /// An entity entered the world. The selection, a selected handle and a move in progress stay as they are (docs/architecture/world-editing.md);
    /// only the picking pool follows.
    /// </summary>
    public void OnEntityEnteredWorld(World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        _gizmo.SelectionWorld = world;
        RefreshSelectionPool();
    }

    /// <summary>
    /// An entity that is not the primary one left the world: what it owns leaves the selection, the rest stays (docs/architecture/world-editing.md).
    /// A move in progress is cancelled when it was moving that entity, and goes on otherwise.
    /// </summary>
    public void OnEntityLeftWorld(World world, Entity entity)
    {
        if (_gizmo == null)
        {
            return;
        }

        _gizmo.SelectionWorld = world;

        bool deselected = false;
        var selection = _gizmo.CurrentSelection;
        for (int index = 0; index < selection.Count; index++)
        {
            if (selection[index] is not SceneComponent component || !ReferenceEquals(component.Owner, entity))
            {
                continue;
            }

            if (!deselected)
            {
                // Before the object leaves the selection: the poses of the press no longer hold.
                CancelManipulation();
                deselected = true;
            }

            ApplySelectionUpdate(() => _gizmo.RemoveFromSelection(component));
        }

        RefreshSelectionPool();
        if (deselected)
        {
            RefreshPresentation();
        }
    }

    /// <summary>Everything selected in the gizmo, which may be more than the editor selection names.</summary>
    public IReadOnlyList<ITransformableObject> Selection => _gizmo?.CurrentSelection ?? [];

    /// <summary>Selects <paramref name="items"/> in the gizmo again, without telling the editor selection.</summary>
    public void RestoreSelection(IReadOnlyList<ITransformableObject> items)
    {
        if (_gizmo == null)
        {
            return;
        }

        ApplySelectionUpdate(() =>
        {
            _gizmo.ClearSelection();
            for (int i = 0; i < items.Count; i++)
            {
                _gizmo.AddToSelection(items[i]);
            }
        });
        RefreshPresentation();
    }

    public void SetSelectedEntity(Entity entity)
    {
        SetSelectedTransformable(entity?.RootComponent, entity?.World ?? _gizmo?.SelectionWorld);
    }

    /// <summary>
    /// Selects <paramref name="transformable"/> alone, except when it already is the primary object, the first of the
    /// selection: the editor gives it back after each command, and the rest of the selection stays.
    /// </summary>
    public void SetSelectedTransformable(ITransformableObject transformable, World world)
    {
        if (_gizmo == null)
        {
            return;
        }

        _selectedTransformable = transformable;
        if (_isHandleInGizmo && IsOwnerOfSelectedHandle(transformable))
        {
            // A refresh of the same entity, as after an undo or when an entity joins the world: the handle stays in the gizmo and
            // its drag goes on. Only the pool follows.
            if (world != null)
            {
                _gizmo.SelectionWorld = world;
            }

            RefreshSelectionPool();
            RefreshPresentation();
            return;
        }

        if (IsAlreadyPrimary(transformable, world))
        {
            RefreshSelectionPool();
            SynchronizeHandle();
            RefreshPresentation();
            return;
        }

        _isHandleInGizmo = false;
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

        ApplyModeToGizmo();
        SynchronizeHandle();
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
        if (_isDraggingHandle && (!receivesInput || !_handles.Session.IsActive))
        {
            // The view lost the pointer, or something else cancelled the edit (undo, another command, a failing provider).
            CancelHandleDrag();
        }

        SynchronizeHandle();
        bool isHandleSelected = _isHandleInGizmo;
        ViewportEscapeStep escape = EditorViewportGizmoInput.ReadEscape(
            keyboardState, _previousKeyboardState, isKeyboardFocused, _isDraggingHandle || _activeManipulation != null, isHandleSelected,
            AllowSelectionPicking);
        if (escape == ViewportEscapeStep.CancelGesture)
        {
            CancelManipulation();
        }
        else if (escape == ViewportEscapeStep.DeselectHandle)
        {
            _handles.Selection.Clear();
        }

        // After a cancelled drag the button counts as released until it really is.
        var mouseState = _leftButtonGate.Filter(inputContext.MouseState, out bool isLeftButtonBlocked);

        _deleteKeyBelongsToHandles = EditorViewportGizmoInput.KeepsDeleteForHandles(
            keyboardState, _deleteKeyBelongsToHandles, isHandleSelected);
        string handleAction = EditorViewportGizmoInput.ReadHandleAction(
            keyboardState, _previousKeyboardState, isKeyboardFocused, _isHandleInGizmo, _isDraggingHandle);
        if (handleAction != null)
        {
            _handles.ExecuteAction(handleAction);
        }

        _gizmo.IsActiveViewport = receivesInput;

        // Gizmo modes on W, E, R and 4 (ADR-0089), rules in EditorViewportGizmoInput.
        GizmoMode? requestedMode = EditorViewportGizmoInput.ReadModeKey(
            keyboardState,
            _previousKeyboardState,
            isKeyboardFocused,
            mouseState.RightButton == ButtonState.Pressed);
        requestedMode = EditorViewportGizmoInput.KeepHandleMode(requestedMode, _isHandleInGizmo);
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

        if (escape == ViewportEscapeStep.ClearSelection)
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
            // A pointer that leaves a 2D view with the button down may come back, and the drag goes on. A release out there
            // is not committed, so the drag is given up then.
            if (mouseState.LeftButton == ButtonState.Released)
            {
                CancelManipulation();
            }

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
            AllowSelectionPicking && !isLeftButtonBlocked);

        if (leftJustPressed && !BeginHandleDragIfNeeded(ref mouseState))
        {
            BeginManipulationIfNeeded(new Vector2(mouseState.X, mouseState.Y));
            // A press the history refused closed the gate.
            mouseState = _leftButtonGate.Filter(mouseState, out _);
        }

        if (selection.Pick == ViewportSelectionPick.OnPress)
        {
            PickSelection(keyboardState, mouseState, selection, camera, surface);
        }

        if (leftJustReleased && (_isDraggingHandle || _activeManipulation != null))
        {
            // The gizmo only moves while the button is down: the move made in the frame of the release would be lost.
            _gizmo.Gizmo.Update(gameTime, keyboardState, WithLeftButtonDown(mouseState));
            MoveDraggedHandle();
        }

        _gizmo.Gizmo.Update(gameTime, keyboardState, mouseState);
        MoveDraggedHandle();

        if (selection.Pick == ViewportSelectionPick.OnClickRelease)
        {
            PickSelection(keyboardState, mouseState, selection, camera, surface);
        }

        if (leftJustReleased)
        {
            CommitHandleDragIfNeeded();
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
    /// The first of these under the pointer takes the click: an axis of the gizmo, a handle of the selected component, an icon,
    /// the bounds of an entity, which the gizmo tests by ray.
    /// </summary>
    private void PickSelection(
        in KeyboardState keyboardState,
        MouseState mouseState,
        ViewportSelectionRequest selection,
        CameraComponent camera,
        RenderTargetSurface surface)
    {
        var pointer = new Vector2(mouseState.X, mouseState.Y);

        if (_gizmo.Gizmo.ActiveAxis == GizmoAxis.None)
        {
            if (TrySelectHandle(keyboardState, pointer, camera, surface))
            {
                return;
            }

            // The click is for the entities: the selected object takes the place of the handle in the gizmo first, so that the
            // click changes the selection it always changed.
            _handles?.Selection.Clear();

            if (TrySelectIcon(pointer, selection, camera, surface))
            {
                return;
            }
        }

        _gizmo.Gizmo.SelectEntities(pointer, selection.AddToSelection, selection.RemoveFromSelection);
    }

    private bool TrySelectHandle(in KeyboardState keyboardState, Vector2 pointer, CameraComponent camera, RenderTargetSurface surface)
    {
        if (_handles == null || _handles.Items.Count == 0 || !ViewportHandleRules.CanClickPickHandle(keyboardState))
        {
            return false;
        }

        var viewport = new Viewport(0, 0, surface.ViewportRect.Width, surface.ViewportRect.Height);
        Matrix view = camera.ViewMatrix;
        Matrix projection = camera.ProjectionMatrix;
        int index = ViewportHandlePicker.Pick(pointer, viewport, in view, in projection, _handles.Items);
        if (index < 0)
        {
            return false;
        }

        ViewportHandleItem item = _handles.Items[index];
        _handles.Selection.Select(item.Target.Component, item.Handle.Id);
        return true;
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
            Handles = null;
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

        _selectedTransformable = selection.Count > 0 ? selection[0] : null;

        var selectedEntity = selection
            .OfType<EntityComponent>()
            .Select(component => component.Owner)
            .FirstOrDefault(owner => owner != null);

        SelectedEntityChanged?.Invoke(selectedEntity);
    }

    private void OnGizmoDeleteSelectionChanged(object sender, List<ITransformableObject> selection)
    {
        if (!AllowDeleteSelection || _deleteKeyBelongsToHandles)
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
        if (_isHandleInGizmo || _activeMode == mode)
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

    private void BeginManipulationIfNeeded(Vector2 pointer)
    {
        if (_gizmo == null
            || _gizmo.Gizmo.ActiveAxis == GizmoAxis.None
            || _gizmo.CurrentSelection.Count == 0)
        {
            return;
        }

        var session = new ManipulationSession(
            this,
            BuildManipulationDescription(_gizmo.Gizmo.ActiveMode, _gizmo.CurrentSelection.Count),
            CaptureSelectionSnapshots(_gizmo.CurrentSelection));
        if (!EditorHistoryService.Current.BeginInteractiveEdit(session))
        {
            // The history takes no entry, during a play session: nothing may move.
            _leftButtonGate.Close();
            return;
        }

        _gizmo.Gizmo.StartDrag(pointer);
        _activeManipulation = session;
    }

    private void CommitManipulationIfNeeded()
    {
        if (_gizmo == null || _activeManipulation == null)
        {
            return;
        }

        // Closed first: the command below must not cancel it.
        EditorHistoryService.Current.EndInteractiveEdit(_activeManipulation);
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
        CancelHandleDrag();
        if (_activeManipulation is { } session)
        {
            EditorHistoryService.Current.EndInteractiveEdit(session);
            session.Cancel();
        }
    }

    // Puts the poses of the press back. The button is ignored until its release: the pointer still moves.
    private void RestoreManipulation(ManipulationSession session)
    {
        if (!ReferenceEquals(_activeManipulation, session))
        {
            return;
        }

        _activeManipulation = null;
        _leftButtonGate.Close();
        ApplySnapshots(session.InitialSnapshots);
    }

    private bool IsAlreadyPrimary(ITransformableObject transformable, World world)
    {
        if (transformable == null || _gizmo == null || _isHandleInGizmo || !ReferenceEquals(_gizmo.SelectionWorld, world))
        {
            return false;
        }

        var selection = _gizmo.CurrentSelection;
        return selection.Count > 0 && ReferenceEquals(selection[0], transformable);
    }

    private bool IsOwnerOfSelectedHandle(ITransformableObject transformable)
        => transformable is EntityComponent { Owner: { } owner }
            && ReferenceEquals(_handles?.Selection.Component?.Owner, owner);

    private void ApplyModeToGizmo()
    {
        if (_gizmo?.Gizmo != null && _gizmo.Gizmo.ActiveMode != EffectiveMode)
        {
            _gizmo.Gizmo.ActiveMode = EffectiveMode;
        }
    }

    /// <summary>
    /// Puts the selected handle in the gizmo, or gives the gizmo back to the selected object when no handle is selected. The handle
    /// never enters the picking pool. Called every frame, it only reads the position of the handle when nothing changed.
    /// </summary>
    private void SynchronizeHandle()
    {
        if (_gizmo?.SelectionWorld == null)
        {
            return;
        }

        IViewportHandleTarget target = null;
        ViewportHandle handle = default;
        bool hasHandle = _handles != null && _handles.TryGetSelectedHandle(out target, out handle);
        if (_isDraggingHandle
            && (!hasHandle || !ReferenceEquals(_handles.Session.Target, target) || _handles.Session.Handle != handle.Id))
        {
            // Another handle, or none: the drag of the previous one cannot go on.
            CancelHandleDrag();
        }

        if (hasHandle && !_isDraggingHandle)
        {
            _handleTransformable.Follow(target, in handle);
        }

        if (hasHandle == _isHandleInGizmo)
        {
            return;
        }

        _isHandleInGizmo = hasHandle;
        ReplaceGizmoSelection(hasHandle ? _handleTransformable : _selectedTransformable);
        ApplyModeToGizmo();
        RefreshPresentation();
    }

    private void ReplaceGizmoSelection(ITransformableObject transformable)
    {
        ApplySelectionUpdate(() =>
        {
            _gizmo.ClearSelection();
            if (transformable != null)
            {
                _gizmo.AddToSelection(transformable);
            }
        });
    }

    /// <summary>
    /// A press on an axis while a handle is selected starts its drag. Returns true when a handle is selected: the press is then
    /// never a manipulation of the entity.
    /// </summary>
    private bool BeginHandleDragIfNeeded(ref MouseState mouseState)
    {
        if (!_isHandleInGizmo)
        {
            return false;
        }

        if (_gizmo.Gizmo.ActiveAxis == GizmoAxis.None)
        {
            return true;
        }

        _gizmo.Gizmo.StartDrag(new Vector2(mouseState.X, mouseState.Y));
        if (_handles.TryGetSelectedHandle(out IViewportHandleTarget target, out ViewportHandle handle)
            && _handles.Session.Arm(target, handle.Id))
        {
            _handleTransformable.Follow(target, in handle);
            _isDraggingHandle = true;
            return true;
        }

        // The handle cannot move: the gizmo must not drag its stand-in either.
        _leftButtonGate.Close();
        mouseState = _leftButtonGate.Filter(mouseState, out _);
        return true;
    }

    private static MouseState WithLeftButtonDown(in MouseState mouse) => new(
        mouse.X, mouse.Y, mouse.ScrollWheelValue, ButtonState.Pressed, mouse.MiddleButton, mouse.RightButton, mouse.XButton1, mouse.XButton2,
        mouse.HorizontalScrollWheelValue);

    private void MoveDraggedHandle()
    {
        if (!_isDraggingHandle)
        {
            return;
        }

        _handles.Session.Move(_handleTransformable.Position - _handles.Session.StartPosition);
        if (!_handles.Session.IsActive)
        {
            CancelHandleDrag();
        }
    }

    private void CommitHandleDragIfNeeded()
    {
        if (!_isDraggingHandle)
        {
            return;
        }

        // Cleared first: the entry recorded by the commit refreshes the views, which must not take this for a drag to cancel.
        _isDraggingHandle = false;
        _handles.Session.Commit();
        SynchronizeHandle();
    }

    /// <summary>
    /// Ends the drag of a handle without keeping it. The button is ignored until its release: the pointer still moves.
    /// </summary>
    private void CancelHandleDrag()
    {
        if (!_isDraggingHandle)
        {
            return;
        }

        _isDraggingHandle = false;
        _leftButtonGate.Close();
        _handles.Session.Cancel();
        SynchronizeHandle();
    }

    private void SuspendManipulation(ManipulationSession session)
    {
        if (ReferenceEquals(_activeManipulation, session))
        {
            session.SuspendedSnapshots = CaptureSnapshots(session.InitialSnapshots);
            ApplySnapshots(session.InitialSnapshots);
        }
    }

    private void ResumeManipulation(ManipulationSession session)
    {
        if (ReferenceEquals(_activeManipulation, session))
        {
            ApplySnapshots(session.SuspendedSnapshots);
        }
    }

    private void ApplySnapshots(IReadOnlyList<TransformSnapshot> snapshots)
    {
        for (int index = 0; index < snapshots.Count; index++)
        {
            var snapshot = snapshots[index];
            if (snapshot.Transformable is SceneComponent component)
            {
                // Local values do not read the parent, which may not be restored yet.
                component.LocalPosition = snapshot.Position;
                component.LocalOrientation = snapshot.Orientation;
                component.LocalScale = snapshot.Scale;
                continue;
            }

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
            snapshots.Add(CaptureSnapshot(selection[index]));
        }

        return snapshots;
    }

    private static List<TransformSnapshot> CaptureSnapshots(IReadOnlyList<TransformSnapshot> snapshots)
    {
        var result = new List<TransformSnapshot>(snapshots.Count);
        for (int index = 0; index < snapshots.Count; index++)
        {
            result.Add(CaptureSnapshot(snapshots[index].Transformable));
        }

        return result;
    }

    private static TransformSnapshot CaptureSnapshot(ITransformableObject transformable)
        => transformable is SceneComponent component
            ? new TransformSnapshot(transformable, component.LocalPosition, component.LocalOrientation, component.LocalScale)
            : new TransformSnapshot(transformable, transformable.Position, transformable.Orientation, transformable.Scale);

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