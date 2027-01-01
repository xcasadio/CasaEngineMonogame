using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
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
    private readonly TransformGizmo _gizmo = new();
    private GizmoRenderer _renderer;
    private SelectionBracketRenderer _brackets;
    private readonly GizmoLayout _drawnLayout = new();
    private readonly GizmoReadout _readout = new();
    private Vector2 _readoutPointer;
    private readonly List<BoundingBox> _bracketBoxes = [];
    private World _selectionWorld;
    private CameraComponent _camera;
    private RenderTargetSurface _surface;
    // True from a press that took a handle to the next press: its release chooses nothing.
    private bool _pressTookHandle;
    private MouseState _previousMouseState;
    private KeyboardState _previousKeyboardState;
    private ManipulationSession _activeManipulation;
    private IReadOnlyList<EditorCameraOverlayItem> _pickableCameraIcons;
    private IReadOnlyList<EditorLightOverlayItem> _pickableLightIcons;

    // The handles of the components (ADR-0398). While one is selected it replaces the selected object in the gizmo, without
    // the selected objects being changed; _selectedTransformable is the object to give back.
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

    /// <summary>
    /// Restricts the gizmo handles to the XY plane, used when the viewport runs in 2d mode.
    /// </summary>
    public bool ConstrainToXYPlane
    {
        get => _gizmo.Is2d;
        set => _gizmo.Is2d = value;
    }

    public bool AllowSelectionPicking { get; set; } = true;

    // The lists of what is under the pointer, one per click: the tests count the walks.
    private int _candidateListsBuilt;
    private ViewportClickCycle _clickCycle;

    /// <summary>
    /// True (the default) when a click can pick an entity whose <c>IsVisible</c> is false, or one under such an entity.
    /// False leaves them out of what a click can take; the hierarchy still selects them.
    /// </summary>
    public bool PicksHiddenEntities { get; set; } = true;

    /// <summary>
    /// True when the view shows the movement of the parallax layers: a click then meets them where they are seen, not at their
    /// place (ADR-0612). False by default.
    /// </summary>
    public bool PicksMovingParallaxLayers { get; set; }

    /// <summary>
    /// The pointer is on a handle of the gizmo, or holds one, as of the last <see cref="ReadHover"/> or <see cref="Update"/>.
    /// Read before the camera runs so a left press there belongs to the gizmo.
    /// </summary>
    public bool IsHoveringHandle => !_isSuspended
        && _gizmo.Selection.Count > 0
        && (_gizmo.Gesture != null || _gizmo.Hovered != GizmoHandle.None);

    /// <summary>The state of the gizmo of this view.</summary>
    internal TransformGizmo Gizmo => _gizmo;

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
        get => _gizmo.Mode;
        set
        {
            if (_gizmo.Mode == value)
            {
                return;
            }

            _gizmo.Mode = value;
            ActiveModeChanged?.Invoke(value);
        }
    }

    public TransformSpace ActiveSpace
    {
        get => _gizmo.Space;
        set
        {
            if (_gizmo.Space == value)
            {
                return;
            }

            _gizmo.Space = value;
            ActiveSpaceChanged?.Invoke(value);
        }
    }

    public bool SnapEnabled
    {
        get => _gizmo.SnapEnabled;
        set
        {
            if (_gizmo.SnapEnabled != value)
            {
                _gizmo.SnapEnabled = value;
                SettingsChanged?.Invoke();
            }
        }
    }

    public bool SnapToGrid
    {
        get => _gizmo.SnapToGrid;
        set
        {
            if (_gizmo.SnapToGrid != value)
            {
                _gizmo.SnapToGrid = value;
                SettingsChanged?.Invoke();
            }
        }
    }

    public PivotType Pivot
    {
        get => _gizmo.Pivot;
        set
        {
            if (_gizmo.Pivot != value)
            {
                _gizmo.Pivot = value;
                SettingsChanged?.Invoke();
            }
        }
    }

    public float TranslationStep => _gizmo.TranslationStep;

    /// <summary>In degrees.</summary>
    public float RotationStep => _gizmo.RotationStep;

    public float ScaleStep => _gizmo.ScaleStep;

    /// <summary>Applies the size and the steps of the preferences; a gesture in progress keeps the steps of its press.</summary>
    public void ApplyPreferences(GizmoPreferences preferences)
    {
        _gizmo.Size = preferences.Size;
        _gizmo.TranslationStep = preferences.TranslationStep;
        _gizmo.RotationStep = preferences.RotationStep;
        _gizmo.ScaleStep = preferences.ScaleStep;
        SettingsChanged?.Invoke();
    }

    /// <summary>Raised when snapping, the grid, the pivot, a step or the size changes, by the toolbar, a key or a preference.</summary>
    public event Action SettingsChanged;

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

        _camera = camera;
        _surface = surface;
        _selectionWorld = world;
        if (_renderer == null)
        {
            _renderer = new GizmoRenderer(_editorRuntime.Content);
            _brackets = new SelectionBracketRenderer(_editorRuntime.Content);
        }

        var overlayPipeline = renderView.Pipeline as OverlayViewPipeline ?? new OverlayViewPipeline();
        overlayPipeline.RenderGizmosAction = (device, _, frame) =>
        {
            if (!_isSuspended && (CanDraw == null || CanDraw()))
            {
                Draw(device, in frame);
            }
        };
        renderView.Pipeline = overlayPipeline;
    }

    // The brackets of the selected objects, then the handles over them. No allocation.
    private void Draw(GraphicsDevice device, in RenderFrame frame)
    {
        var selection = _gizmo.Selection;
        if (_renderer == null || selection.Count == 0)
        {
            return;
        }

        _bracketBoxes.Clear();
        for (int index = 0; index < selection.Count; index++)
        {
            _bracketBoxes.Add(selection[index].BoundingBox);
        }

        _brackets.Draw(device, in frame, _bracketBoxes);
        var camera = new GizmoCamera(frame.View, frame.Projection, new Viewport(frame.ViewportRect));
        _gizmo.Build(_drawnLayout, in camera);
        _readout.BuildMarks(_gizmo, in camera);
        _renderer.Draw(
            device, in frame, _drawnLayout, _gizmo.Hovered, _gizmo.Gesture?.Handle ?? GizmoHandle.None,
            _gizmo.Gesture != null ? _readout : null);
    }

    // The camera of the view as it is now, in the pixels the pointer is given in.
    private bool TryGetCamera(out GizmoCamera camera)
    {
        if (_camera == null || _surface == null)
        {
            camera = default;
            return false;
        }

        var area = _surface.ViewportRect;
        camera = new GizmoCamera(_camera.ViewMatrix, _camera.ProjectionMatrix, new Viewport(0, 0, area.Width, area.Height));
        return true;
    }

    /// <summary>
    /// Reads the handle under the pointer of this frame, before the camera runs (ADR-0089): none when the view does not have the
    /// pointer, the one of the gesture in progress otherwise.
    /// </summary>
    public void ReadHover(in MouseState mouseState, bool receivesInput, CameraComponent camera, RenderTargetSurface surface)
    {
        _camera = camera;
        _surface = surface;
        // A button held from an earlier frame keeps what was read at its press; the frame of the press is read, so that the
        // handle taken is the one under the pointer of that frame.
        if (!receivesInput)
        {
            ClearHover();
        }
        else if (mouseState.LeftButton == ButtonState.Released || _previousMouseState.LeftButton == ButtonState.Released)
        {
            SetHover(new Vector2(mouseState.X, mouseState.Y));
        }
    }

    /// <summary>
    /// The label of the gesture in progress in this view: its text and where it goes, for a label of the given size. False
    /// without a gesture.
    /// </summary>
    public bool TryPlaceReadout(Vector2 size, Vector2 view, out string text, out Vector2 position)
    {
        GizmoGesture gesture = _gizmo.Gesture;
        if (gesture == null || _readout.Text.Length == 0)
        {
            text = string.Empty;
            position = Vector2.Zero;
            return false;
        }

        text = _readout.Text;
        position = _readout.Place(_readoutPointer, size, view, _drawnLayout, gesture.Handle);
        return true;
    }

    /// <summary>For a frame the gizmo takes no input: no handle stays under the pointer.</summary>
    public void ClearHover() => _gizmo.Hovered = GizmoHandle.None;

    private void SetHover(Vector2 pointer)
    {
        if (_gizmo.Gesture == null)
        {
            _gizmo.Hovered = TryGetCamera(out var camera) ? _gizmo.Pick(in camera, pointer) : GizmoHandle.None;
        }
    }

    public void Synchronize(CameraComponent camera, RenderTargetSurface surface, World world)
    {
        _camera = camera;
        _surface = surface;
        _selectionWorld = world;
        SynchronizeHandle();
    }

    /// <summary>The pointer movement from which a click is at another place: the drag threshold of the preferences.</summary>
    public float ClickThresholdPixels { get; set; } = new Camera3dPreferences().DragThresholdPixels;

    public void ResetWorld(World world)
    {
        _clickCycle.Reset();
        CancelManipulation();
        _handles?.WorldReplaced();
        _selectedTransformable = null;
        _selectionWorld = world;
        _gizmo.Clear();
    }

    public void RefreshWorldSelection(World world, Entity selectedEntity)
    {
        SetSelectedTransformable(selectedEntity?.RootComponent, world);
    }

    /// <summary>
    /// An entity that is not the primary one left the world: what it owns leaves the selection, the rest stays (docs/architecture/world-editing.md).
    /// A move in progress is cancelled when it was moving that entity, and goes on otherwise.
    /// </summary>
    public void OnEntityLeftWorld(World world, Entity entity)
    {
        _clickCycle.Reset();
        _selectionWorld = world;

        bool deselected = false;
        for (int index = _gizmo.Selection.Count - 1; index >= 0; index--)
        {
            if (_gizmo.Selection[index] is not SceneComponent component || !ReferenceEquals(component.Owner, entity))
            {
                continue;
            }

            if (!deselected)
            {
                // Before the object leaves the selection: the poses of the press no longer hold.
                CancelManipulation();
                deselected = true;
            }

            _gizmo.Remove(component);
        }
    }

    /// <summary>Everything selected in the gizmo, which may be more than the editor selection names.</summary>
    public IReadOnlyList<ITransformableObject> Selection => _gizmo.Selection.ToArray();

    /// <summary>Adds to <paramref name="target"/> the entities of the selected objects; it allocates nothing of its own.</summary>
    internal void FillSelectedEntities(HashSet<Entity> target)
    {
        var selection = _gizmo.Selection;
        for (int index = 0; index < selection.Count; index++)
        {
            if (selection[index] is EntityComponent { Owner: { } owner })
            {
                target.Add(owner);
            }
        }
    }

    /// <summary>Selects <paramref name="items"/> in the gizmo again, without telling the editor selection.</summary>
    public void RestoreSelection(IReadOnlyList<ITransformableObject> items)
    {
        _clickCycle.Reset();
        // A gesture moves the objects it was started on: it cannot go on with others.
        CancelManipulation();
        _gizmo.Clear();
        for (int i = 0; i < items.Count; i++)
        {
            _gizmo.Add(items[i]);
        }
    }

    public void SetSelectedEntity(Entity entity)
    {
        SetSelectedTransformable(entity?.RootComponent, entity?.World ?? _selectionWorld);
    }

    /// <summary>
    /// Selects <paramref name="transformable"/> alone, except when it already is the primary object, the first of the
    /// selection: the editor gives it back after each command, and the rest of the selection stays.
    /// </summary>
    public void SetSelectedTransformable(ITransformableObject transformable, World world)
    {
        _selectedTransformable = transformable;
        if (_isHandleInGizmo && IsOwnerOfSelectedHandle(transformable))
        {
            // A refresh of the same entity, as after an undo or when an entity joins the world: the handle stays in the gizmo and
            // its drag goes on.
            if (world != null)
            {
                _selectionWorld = world;
            }

            return;
        }

        if (IsAlreadyPrimary(transformable, world))
        {
            SynchronizeHandle();
            return;
        }

        // A choice made elsewhere, as in the hierarchy.
        _clickCycle.Reset();
        _isHandleInGizmo = false;
        _gizmo.IsMoveOnly = false;
        CancelManipulation();
        if (world != null)
        {
            _selectionWorld = world;
        }

        ReplaceGizmoSelection(transformable);
        SynchronizeHandle();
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
        if (camera == null || surface == null)
        {
            CancelManipulation();
            ClearHover();
            _previousKeyboardState = inputContext.KeyboardState;
            _previousMouseState = inputContext.MouseState;
            return;
        }

        _camera = camera;
        _surface = surface;
        _selectionWorld = world;

        if (!receivesInput && !isKeyboardFocused)
        {
            CancelManipulation();
            ClearHover();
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
        if (escape != ViewportEscapeStep.None)
        {
            _clickCycle.Reset();
        }

        if (isKeyboardFocused && !_isDraggingHandle && _activeManipulation == null
            && EditorViewportGizmoInput.IsNewKeyPress(keyboardState, _previousKeyboardState, Keys.Escape)
            && _handles?.CancelMode() == true)
        {
            escape = ViewportEscapeStep.None;
        }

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
            keyboardState, _previousKeyboardState, isKeyboardFocused,
            _isHandleInGizmo || (_handles is { HidesGizmo: true } && _handles.TryGetSelectedHandle(out _, out _)), _isDraggingHandle);
        if (handleAction != null)
        {
            _handles.ExecuteAction(handleAction);
        }

        // Gizmo modes on W, E, R and 4 (ADR-0089), rules in EditorViewportGizmoInput. A gesture ignores them all.
        bool keysEnabled = isKeyboardFocused && _gizmo.Gesture == null;
        GizmoMode? requestedMode = EditorViewportGizmoInput.ReadModeKey(
            keyboardState,
            _previousKeyboardState,
            keysEnabled,
            mouseState.RightButton == ButtonState.Pressed);
        requestedMode = EditorViewportGizmoInput.KeepHandleMode(requestedMode, _isHandleInGizmo);
        if (requestedMode.HasValue)
        {
            ActiveMode = requestedMode.Value;
        }

        bool precise = isKeyboardFocused && (keyboardState.IsKeyDown(Keys.LeftShift) || keyboardState.IsKeyDown(Keys.RightShift));

        if (EditorViewportGizmoInput.ReadToggleKey(keyboardState, _previousKeyboardState, keysEnabled, Keys.O))
        {
            ActiveSpace = ActiveSpace == TransformSpace.Local ? TransformSpace.World : TransformSpace.Local;
        }

        if (EditorViewportGizmoInput.ReadToggleKey(keyboardState, _previousKeyboardState, keysEnabled, Keys.I))
        {
            SnapEnabled = !SnapEnabled;
        }

        if (EditorViewportGizmoInput.ReadToggleKey(keyboardState, _previousKeyboardState, keysEnabled, Keys.P))
        {
            Pivot = (PivotType)(((int)Pivot + 1) % Enum.GetValues<PivotType>().Length);
        }

        if (escape == ViewportEscapeStep.ClearSelection)
        {
            _gizmo.Clear();
            AnnounceSelection([]);
        }

        if (EditorViewportGizmoInput.ReadDeleteKey(
                keyboardState, _previousKeyboardState, isKeyboardFocused, mouseState.LeftButton,
                _gizmo.Gesture != null || IsHoveringHandle))
        {
            // On the release frame of a drag the move is not recorded yet, and the deletion drops the manipulation.
            if (mouseState.LeftButton == ButtonState.Released)
            {
                CommitManipulationIfNeeded();
            }

            _clickCycle.Reset();
            RequestDeleteSelection();
        }

        if (!receivesInput)
        {
            // A pointer that leaves a 2D view with the button down may come back, and the drag goes on. A release out there
            // is not committed, so the drag is given up then.
            if (mouseState.LeftButton == ButtonState.Released)
            {
                CancelManipulation();
            }

            ClearHover();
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
            (AllowSelectionPicking || _handles != null) && !isLeftButtonBlocked);

        var pointer = new Vector2(mouseState.X, mouseState.Y);
        if (leftJustPressed)
        {
            _pressTookHandle = false;
            if (!BeginHandleDragIfNeeded(ref mouseState))
            {
                BeginManipulationIfNeeded(pointer);
                // A press the history refused closed the gate.
                mouseState = _leftButtonGate.Filter(mouseState, out _);
            }
        }

        if (selection.Pick == ViewportSelectionPick.OnPress)
        {
            PickSelection(keyboardState, mouseState, selection, ViewportPickView.Of(camera, surface));
        }

        // The frame of the release counts too: the move made in it would be lost.
        if (_gizmo.Gesture != null
            && (mouseState.LeftButton == ButtonState.Pressed || leftJustReleased)
            && TryGetCamera(out var view))
        {
            _gizmo.UpdateGesture(in view, pointer, precise);
            _readout.Update(_gizmo, in view, precise);
            _readoutPointer = pointer;
        }

        MoveDraggedHandle();

        if (selection.Pick == ViewportSelectionPick.OnClickRelease)
        {
            PickSelection(keyboardState, mouseState, selection, ViewportPickView.Of(camera, surface));
        }

        if (leftJustReleased)
        {
            CommitHandleDragIfNeeded();
            CommitManipulationIfNeeded();
        }

        if (mouseState.LeftButton == ButtonState.Released)
        {
            SetHover(pointer);
        }
        else if (!leftJustPressed)
        {
            // A button held beside the gizmo takes no handle it passes over.
            _gizmo.Hovered = GizmoHandle.None;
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
    /// The first of these under the pointer takes the click: an axis of the gizmo, a handle of the selected component, then
    /// the icons and the entities drawn there (ADR-0592).
    /// </summary>
    private void PickSelection(
        in KeyboardState keyboardState,
        MouseState mouseState,
        ViewportSelectionRequest selection,
        in ViewportPickView pickView)
    {
        // A press on a handle chooses nothing, released in place or beside it.
        if (_pressTookHandle && selection.Pick == ViewportSelectionPick.OnClickRelease)
        {
            return;
        }

        // The camera of the pick view: the gizmo, the ray and the second click read the same view.
        var camera = new GizmoCamera(pickView.View, pickView.Projection, pickView.Viewport);
        if (_gizmo.Gesture != null || _gizmo.Pick(in camera, new Vector2(mouseState.X, mouseState.Y)) != GizmoHandle.None)
        {
            return;
        }

        var pointer = new Vector2(mouseState.X, mouseState.Y);
        if (TrySelectHandle(keyboardState, pointer, in pickView))
        {
            return;
        }

        // A view with handles of its own and no entity selection, such as the preview of a cutscene, stops here.
        if (!AllowSelectionPicking)
        {
            _handles?.PickedBeside(RayHelper.CalculateRayFromScreenCoordinate(
                pointer, pickView.Projection, pickView.View, pickView.Viewport));
            return;
        }

        var under = ReadObjectsUnderPointer(pointer, in pickView, out int iconCount);
        int clicked = 0;
        if (selection.AddToSelection || selection.RemoveFromSelection)
        {
            _clickCycle.Reset();
        }
        else
        {
            clicked = _clickCycle.Next(under, pointer, in pickView, ClickThresholdPixels, SelectedAlone(), out bool again);
            if (again)
            {
                // A single object under the pointer: nothing moves, and its selected handle stays.
                return;
            }
        }

        // The click is for the entities: the selected object takes the place of the handle in the gizmo first, so that the
        // click changes the selection it always changed.
        _handles?.Selection.Clear();

        // Once for a click, whatever it changed.
        if (ApplyClick(under, iconCount, selection, clicked))
        {
            AnnounceSelection(Selection);
        }
    }

    // What is under the pointer, the objects of the icons first. True when the selection changed, and after a plain click.
    private bool ApplyClick(List<ITransformableObject> under, int iconCount, ViewportSelectionRequest selection, int clicked)
    {
        // Alt wins over Ctrl: the nearest selected object leaves, and nothing enters.
        if (selection.RemoveFromSelection)
        {
            for (int index = 0; index < under.Count; index++)
            {
                if (_gizmo.Contains(under[index]))
                {
                    _gizmo.Remove(under[index]);
                    return true;
                }
            }

            return false;
        }

        if (!selection.AddToSelection)
        {
            _gizmo.Clear();
            if (under.Count > 0)
            {
                _gizmo.Add(under[clicked]);
            }

            return true;
        }

        // Ctrl only adds. An icon takes the click, even when its entity is already selected.
        int count = iconCount > 0 ? 1 : under.Count;
        for (int index = 0; index < count; index++)
        {
            if (!_gizmo.Contains(under[index]))
            {
                _gizmo.Add(under[index]);
                return true;
            }
        }

        return false;
    }

    // The object selected alone, or null. A selected handle stands in the gizmo for the object that owns it.
    private ITransformableObject SelectedAlone()
    {
        if (_isHandleInGizmo)
        {
            return _selectedTransformable;
        }

        var selected = _gizmo.Selection;
        return selected.Count == 1 ? selected[0] : null;
    }

    private bool TrySelectHandle(in KeyboardState keyboardState, Vector2 pointer, in ViewportPickView pickView)
    {
        if (_handles == null || _handles.Items.Count == 0 || !ViewportHandleRules.CanClickPickHandle(keyboardState))
        {
            return false;
        }

        Matrix view = pickView.View;
        Matrix projection = pickView.Projection;
        int index = ViewportHandlePicker.Pick(pointer, pickView.Viewport, in view, in projection, _handles.Items);
        if (index < 0)
        {
            return false;
        }

        ViewportHandleItem item = _handles.Items[index];
        _handles.Selection.Select(item.Target, item.Handle.Id);
        return true;
    }

    public void Dispose()
    {
        CancelManipulation();
        Handles = null;
        _gizmo.Clear();
        _renderer?.Dispose();
        _brackets?.Dispose();
        _renderer = null;
        _brackets = null;
    }

    private void AnnounceSelection(IReadOnlyList<ITransformableObject> selection)
    {
        _selectedTransformable = selection.Count > 0 ? selection[0] : null;

        var selectedEntity = selection
            .OfType<EntityComponent>()
            .Select(component => component.Owner)
            .FirstOrDefault(owner => owner != null);

        SelectedEntityChanged?.Invoke(selectedEntity);
    }

    private void RequestDeleteSelection()
    {
        if (!AllowDeleteSelection || _deleteKeyBelongsToHandles)
        {
            return;
        }

        var entities = GetSelectedEntities(_gizmo.Selection);
        if (entities.Count == 0)
        {
            return;
        }

        CancelManipulation();
        DeleteEntitiesRequested?.Invoke(entities);
    }

    private void BeginManipulationIfNeeded(Vector2 pointer)
    {
        if (_isSuspended || !TryGetCamera(out var camera) || !_gizmo.TryBeginGesture(in camera, pointer))
        {
            return;
        }

        _pressTookHandle = true;
        var session = new ManipulationSession(
            this,
            BuildManipulationDescription(_gizmo.EffectiveMode, _gizmo.Selection.Count),
            CaptureSelectionSnapshots(_gizmo.Selection));
        if (!EditorHistoryService.Current.BeginInteractiveEdit(session))
        {
            // The history takes no entry, during a play session: nothing may move.
            _gizmo.EndGesture();
            _leftButtonGate.Close();
            return;
        }

        _clickCycle.Reset();
        _activeManipulation = session;
    }

    private void CommitManipulationIfNeeded()
    {
        if (_activeManipulation == null)
        {
            return;
        }

        _gizmo.EndGesture();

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
        _gizmo.EndGesture();
        _leftButtonGate.Close();
        ApplySnapshots(session.InitialSnapshots);
    }

    private bool IsAlreadyPrimary(ITransformableObject transformable, World world)
    {
        if (transformable == null || _isHandleInGizmo || !ReferenceEquals(_selectionWorld, world))
        {
            return false;
        }

        var selection = _gizmo.Selection;
        return selection.Count > 0 && ReferenceEquals(selection[0], transformable);
    }

    private bool IsOwnerOfSelectedHandle(ITransformableObject transformable)
        => transformable is EntityComponent { Owner: { } owner }
            && ReferenceEquals(_handles?.Selection.Component?.Owner, owner);

    /// <summary>
    /// Puts the selected handle in the gizmo, or gives the gizmo back to the selected object when no handle is selected. The handle
    /// is not an object a click can take. Called every frame, it only reads the position of the handle when nothing changed.
    /// </summary>
    private void SynchronizeHandle()
    {
        if (_selectionWorld == null)
        {
            return;
        }

        IViewportHandleContent target = null;
        ViewportHandle handle = default;
        bool hasHandle = _handles is { HidesGizmo: false } && _handles.TryGetSelectedHandle(out target, out handle);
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
        _gizmo.IsMoveOnly = hasHandle;
        ReplaceGizmoSelection(hasHandle ? _handleTransformable : _selectedTransformable);
    }

    private void ReplaceGizmoSelection(ITransformableObject transformable)
    {
        _gizmo.Clear();
        if (transformable != null)
        {
            _gizmo.Add(transformable);
        }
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

        if (!TryGetCamera(out var camera) || !_gizmo.TryBeginGesture(in camera, new Vector2(mouseState.X, mouseState.Y)))
        {
            return true;
        }

        _pressTookHandle = true;
        _clickCycle.Reset();
        if (_handles.TryGetSelectedHandle(out IViewportHandleContent target, out ViewportHandle handle)
            && _handles.Session.Arm(target, handle.Id))
        {
            _handleTransformable.Follow(target, in handle);
            _isDraggingHandle = true;
            return true;
        }

        // The handle cannot move: the gizmo must not drag its stand-in either.
        _gizmo.EndGesture();
        _leftButtonGate.Close();
        mouseState = _leftButtonGate.Filter(mouseState, out _);
        return true;
    }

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
        _gizmo.EndGesture();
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
        _gizmo.EndGesture();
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

    internal static bool HasSelectedAncestor(Entity entity, HashSet<Entity> selectedEntities)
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

    // What a click can take, read in the world at the click and kept no longer (ADR-0591): the roots of the entities of the
    // touched icons, the nearest first, then those of the entities drawn under the pointer (ADR-0592). An entity is listed once.
    private List<ITransformableObject> ReadObjectsUnderPointer(Vector2 pointer, in ViewportPickView pickView, out int iconCount)
    {
        _candidateListsBuilt++;
        var under = new List<ITransformableObject>();
        var entities = new List<Entity>();
        var listed = new HashSet<ITransformableObject>(ReferenceEqualityComparer.Instance);

        if (_pickableCameraIcons != null || _pickableLightIcons != null)
        {
            Matrix view = pickView.View;
            Matrix projection = pickView.Projection;
            EditorOverlayIconPicker.PickAll(
                pointer, pickView.Viewport, in view, in projection, pickView.Eye, _pickableCameraIcons, _pickableLightIcons, entities);
            AddRoots(entities, under, listed);
        }

        iconCount = under.Count;
        if (_selectionWorld is { } world)
        {
            var ray = RayHelper.CalculateRayFromScreenCoordinate(pointer, pickView.Projection, pickView.View, pickView.Viewport);
            // Nothing beyond the far plane is drawn.
            var far = pickView.Viewport.Unproject(new Vector3(pointer, 1f), pickView.Projection, pickView.View, Matrix.Identity);
            ViewportEntityPicker.Pick(
                world, in ray, PicksHiddenEntities, entities, Vector3.Distance(ray.Position, far),
                Matrix.Invert(pickView.View) with { Translation = Vector3.Zero },
                PicksMovingParallaxLayers
                    ? new RenderFrame(pickView.View, pickView.Projection, pickView.Eye, pickView.Viewport.Bounds)
                    : null);
            AddRoots(entities, under, listed);
        }

        return under;
    }

    private static void AddRoots(
        List<Entity> entities, List<ITransformableObject> roots, HashSet<ITransformableObject> listed)
    {
        for (int index = 0; index < entities.Count; index++)
        {
            // The icons are those of the last drawn frame: the entity may have gone or been disabled since.
            if (entities[index] is { ToBeRemoved: false, IsEnabledInHierarchy: true, RootComponent: { } root } && listed.Add(root))
            {
                roots.Add(root);
            }
        }
    }
}