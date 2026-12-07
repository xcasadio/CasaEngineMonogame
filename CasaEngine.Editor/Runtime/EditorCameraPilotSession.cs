using System;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>Why a camera cannot be piloted, or <see cref="None"/> when it can.</summary>
internal enum EditorCameraPilotBlock
{
    None = 0,
    Not3dView,
    NoSelection,
    NoCamera,
    NotPerspective,
    NotInWorld,
    NotRoot,
    HasParent,
    HasOrbit,
    Disabled,
    NoViewport,
}

/// <summary>
/// What <see cref="EditorCameraPilotSession.Evaluate"/> found: the camera the selection designates (null when it
/// designates none) and the reason it cannot be piloted, if it cannot.
/// </summary>
internal readonly record struct EditorCameraPilotEligibility(PerspectiveCameraComponent Camera, EditorCameraPilotBlock Block)
{
    public bool IsEligible => Block == EditorCameraPilotBlock.None;

    /// <summary>The sentence the button shows when the camera cannot be piloted.</summary>
    public string Reason => EditorCameraPilotSession.Describe(Block);
}

/// <summary>
/// The "look through" session of the world viewport (docs/tasks/editor-camera-gizmo-tasks.md, P5 and P6): the view
/// renders through a perspective camera of the world, and the navigation of the view moves that camera. Free of any GPU
/// object: the panel only wires it to the view, the surface, the image and the toolbar.
/// <para/>
/// The camera of the editor keeps navigating, as always: its controller takes the pose of the piloted camera when the
/// session starts and whenever the camera was moved by something else, and the pose of the editor camera is copied to the
/// piloted camera, only during a mouse gesture of the navigation and only on the frames where it moved. A gesture is one
/// entry of the editor history. Nothing is written to the piloted camera when the session starts or ends, and its field of
/// view is never touched.
/// </summary>
internal sealed class EditorCameraPilotSession
{
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private readonly EditorViewportCameraController _controller;
    private readonly OrbitCameraComponent _editorOrbit;
    private readonly PerspectiveCameraComponent _editorCamera;

    private PerspectiveCameraComponent _camera;
    private EditorViewportCameraState _capturedState;

    // The local pose of the piloted camera the controller was last taken from, or the session last wrote: a different pose
    // means something else moved the camera.
    private Vector3 _lastPosition;
    private Quaternion _lastOrientation;

    private bool _isGestureOpen;
    private Vector3 _gestureStartPosition;
    private Quaternion _gestureStartOrientation;

    /// <param name="controller">The controller of the editor camera, which the navigation moves.</param>
    /// <param name="editorOrbit">The orbit that poses <paramref name="editorCamera"/> from the controller.</param>
    /// <param name="editorCamera">The camera of the editor, the source of the pose written to the piloted camera.</param>
    public EditorCameraPilotSession(
        EditorViewportCameraController controller,
        OrbitCameraComponent editorOrbit,
        PerspectiveCameraComponent editorCamera)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _editorOrbit = editorOrbit ?? throw new ArgumentNullException(nameof(editorOrbit));
        _editorCamera = editorCamera ?? throw new ArgumentNullException(nameof(editorCamera));
    }

    /// <summary>The history the gestures are recorded in (the world of the main viewport by default).</summary>
    public EditorHistoryContext HistoryContext { get; set; } = DefaultHistoryContext;

    /// <summary>True while a camera is piloted.</summary>
    public bool IsActive => _camera != null;

    /// <summary>The piloted camera, null when the session is not active.</summary>
    public PerspectiveCameraComponent Camera => _camera;

    /// <summary>Why the session ended the last time <see cref="PrepareFrame"/> ended it; <see cref="EditorCameraPilotBlock.None"/> if it did not.</summary>
    public EditorCameraPilotBlock LastEndBlock { get; private set; }

    // ---- The rules ----

    /// <summary>
    /// What the selection designates and whether it can be piloted (P5): in the 3D view, a perspective camera that is the
    /// root component of an entity without parent, enabled, without an <see cref="OrbitCameraComponent"/>, in
    /// <paramref name="world"/>. The selected component wins over the selected entity.
    /// </summary>
    public static EditorCameraPilotEligibility Evaluate(Entity selectedEntity, EntityComponent selectedComponent, World world, bool is3dView)
    {
        if (!is3dView)
        {
            return new EditorCameraPilotEligibility(null, EditorCameraPilotBlock.Not3dView);
        }

        PerspectiveCameraComponent camera;
        if (selectedComponent != null)
        {
            camera = selectedComponent as PerspectiveCameraComponent;
            if (camera == null)
            {
                return new EditorCameraPilotEligibility(
                    null,
                    selectedComponent is CameraComponent ? EditorCameraPilotBlock.NotPerspective : EditorCameraPilotBlock.NoCamera);
            }
        }
        else if (selectedEntity != null)
        {
            camera = selectedEntity.GetComponent<PerspectiveCameraComponent>();
            if (camera == null)
            {
                return new EditorCameraPilotEligibility(
                    null,
                    selectedEntity.GetComponent<CameraComponent>() != null ? EditorCameraPilotBlock.NotPerspective : EditorCameraPilotBlock.NoCamera);
            }
        }
        else
        {
            return new EditorCameraPilotEligibility(null, EditorCameraPilotBlock.NoSelection);
        }

        return new EditorCameraPilotEligibility(camera, CheckCamera(camera, world, is3dView));
    }

    /// <summary>
    /// The reason <paramref name="camera"/> cannot be piloted in <paramref name="world"/>, or <see cref="EditorCameraPilotBlock.None"/>.
    /// The session asks it at each frame: a camera that stops being eligible ends the session.
    /// </summary>
    public static EditorCameraPilotBlock CheckCamera(PerspectiveCameraComponent camera, World world, bool is3dView)
    {
        if (!is3dView)
        {
            return EditorCameraPilotBlock.Not3dView;
        }

        Entity owner = camera?.Owner;
        if (owner == null || world == null || owner.ToBeRemoved || !ReferenceEquals(owner.World, world))
        {
            return EditorCameraPilotBlock.NotInWorld;
        }

        if (!ReferenceEquals(owner.RootComponent, camera))
        {
            return EditorCameraPilotBlock.NotRoot;
        }

        if (owner.Parent != null)
        {
            return EditorCameraPilotBlock.HasParent;
        }

        if (owner.GetComponent<OrbitCameraComponent>() != null)
        {
            return EditorCameraPilotBlock.HasOrbit;
        }

        if (!owner.IsEnabledInHierarchy)
        {
            return EditorCameraPilotBlock.Disabled;
        }

        return EditorCameraPreviewRules.TryGetAspect(camera.Viewport, out _) && CameraComponent.IsValidDepthRange(camera.NearPlane, camera.FarPlane)
            ? EditorCameraPilotBlock.None
            : EditorCameraPilotBlock.NoViewport;
    }

    /// <summary>The sentence that tells why a camera cannot be piloted (the tooltip of the button). Constant: no allocation.</summary>
    public static string Describe(EditorCameraPilotBlock block)
    {
        return block switch
        {
            EditorCameraPilotBlock.None => "Look through the selected camera",
            EditorCameraPilotBlock.Not3dView => "Looking through a camera needs the 3D view",
            EditorCameraPilotBlock.NoSelection => "Select a perspective camera to look through it",
            EditorCameraPilotBlock.NoCamera => "Select a perspective camera to look through it",
            EditorCameraPilotBlock.NotPerspective => "Only a perspective camera can be piloted",
            EditorCameraPilotBlock.NotInWorld => "The camera is not in the world of the view",
            EditorCameraPilotBlock.NotRoot => "The camera must be the root component of its entity",
            EditorCameraPilotBlock.HasParent => "The entity of the camera has a parent",
            EditorCameraPilotBlock.HasOrbit => "An orbit camera component poses this camera",
            EditorCameraPilotBlock.Disabled => "The entity of the camera is disabled",
            EditorCameraPilotBlock.NoViewport => "The camera has no viewport size yet",
            _ => string.Empty,
        };
    }

    /// <summary>
    /// The largest rectangle of the aspect <paramref name="aspect"/> (width over height) that fits in a view of
    /// <paramref name="viewWidth"/> by <paramref name="viewHeight"/>, rounded to the pixel. The view itself when the aspect
    /// is not a finite number above zero.
    /// </summary>
    public static Point FitToAspect(int viewWidth, int viewHeight, float aspect)
    {
        int width = Math.Max(1, viewWidth);
        int height = Math.Max(1, viewHeight);
        if (!float.IsFinite(aspect) || aspect <= 0f)
        {
            return new Point(width, height);
        }

        if (width / (float)height > aspect)
        {
            return new Point(Math.Clamp((int)MathF.Round(height * aspect), 1, width), height);
        }

        return new Point(width, Math.Clamp((int)MathF.Round(width / aspect), 1, height));
    }

    // ---- The session ----

    /// <summary>
    /// Starts piloting the camera the selection designates. False, with the reason, when it cannot be piloted or when a
    /// camera is already piloted. The editor camera is captured and takes the pose of the camera; nothing is written to the camera.
    /// </summary>
    public bool TryBegin(Entity selectedEntity, EntityComponent selectedComponent, World world, bool is3dView, out EditorCameraPilotBlock block)
    {
        if (IsActive)
        {
            block = EditorCameraPilotBlock.None;
            return false;
        }

        EditorCameraPilotEligibility eligibility = Evaluate(selectedEntity, selectedComponent, world, is3dView);
        block = eligibility.Block;
        if (!eligibility.IsEligible)
        {
            return false;
        }

        _camera = eligibility.Camera;
        _capturedState = _controller.CaptureState();
        _controller.IsFramingLocked = true;
        _isGestureOpen = false;
        LastEndBlock = EditorCameraPilotBlock.None;
        TakePoseOfCamera();
        return true;
    }

    /// <summary>
    /// Runs at the start of each frame, before the navigation: ends the session when the camera stopped being eligible, and
    /// keeps the controller on the camera (taken from it when nothing moves it, and whenever the camera was moved by
    /// something else, such as an undo or the inspector). Returns false when the session is not active, or just ended.
    /// </summary>
    public bool PrepareFrame(World world, bool is3dView)
    {
        if (_camera == null)
        {
            return false;
        }

        EditorCameraPilotBlock block = CheckCamera(_camera, world, is3dView);
        if (block != EditorCameraPilotBlock.None)
        {
            End();
            LastEndBlock = block;
            return false;
        }

        if (!_controller.IsGestureActive || _camera.LocalPosition != _lastPosition || _camera.LocalOrientation != _lastOrientation)
        {
            TakePoseOfCamera();
        }

        return true;
    }

    /// <summary>
    /// Runs after the navigation of the frame: during a gesture, on the frames where the navigation moved the editor camera,
    /// the piloted camera takes its pose. When the gesture is over, its single history entry is recorded.
    /// </summary>
    public void CompleteFrame(ViewportNavigationResult? navigationResult)
    {
        if (_camera == null)
        {
            return;
        }

        if (!_controller.IsGestureActive)
        {
            CloseGesture();
            return;
        }

        if (navigationResult.HasValue && navigationResult.Value.CameraChanged)
        {
            WriteCamera();
        }
    }

    /// <summary>
    /// Ends the session: a gesture in progress is closed first, with its entry of the history, the controller gets back the
    /// state captured at the start and the navigation forgets the buttons held. Nothing is written to the camera.
    /// </summary>
    public void End()
    {
        if (_camera == null)
        {
            return;
        }

        CloseGesture();
        _controller.IsFramingLocked = false;
        _controller.RestoreState(_capturedState);
        _controller.ApplyTo(_editorOrbit);
        _controller.ResetInput();
        _camera = null;
    }

    /// <summary>
    /// The size the surface of the view must have for a panel of this size: the largest rectangle of the aspect of the piloted
    /// camera while it is piloted, the size of the panel otherwise (so the size to restore is the current size of the panel).
    /// </summary>
    public Point GetSurfaceSize(int panelWidth, int panelHeight)
    {
        if (_camera != null && EditorCameraPreviewRules.TryGetAspect(_camera.Viewport, out float aspect))
        {
            return FitToAspect(panelWidth, panelHeight, aspect);
        }

        return new Point(Math.Max(1, panelWidth), Math.Max(1, panelHeight));
    }

    // The controller takes the pose of the camera: the orbit deduces the distance, the yaw and the pitch from the eye and a
    // point ahead of it at the current distance, in the up axis of the world. Roll is not representable and is dropped from
    // the controller; it stays on the camera until the first gesture writes it.
    private void TakePoseOfCamera()
    {
        Vector3 position = _camera.LocalPosition;
        Quaternion orientation = _camera.LocalOrientation;
        _lastPosition = position;
        _lastOrientation = orientation;

        Vector3 forward = Vector3.Transform(Vector3.Forward, orientation);
        float length = forward.Length();
        if (!float.IsFinite(length) || length < 1e-6f)
        {
            return;
        }

        forward /= length;
        _editorOrbit.UpAxis = _controller.UpAxis;
        _editorOrbit.SetCamera(position, position + forward * _controller.Distance);
        _controller.SetState(_editorOrbit.Yaw, _editorOrbit.Pitch, _editorOrbit.Distance, _editorOrbit.Target);
        _controller.ApplyTo(_editorOrbit);
    }

    private void WriteCamera()
    {
        if (!_isGestureOpen)
        {
            _isGestureOpen = true;
            _gestureStartPosition = _camera.LocalPosition;
            _gestureStartOrientation = _camera.LocalOrientation;
        }

        _camera.LocalPosition = _editorCamera.LocalPosition;
        _camera.LocalOrientation = _editorCamera.LocalOrientation;
        _lastPosition = _camera.LocalPosition;
        _lastOrientation = _camera.LocalOrientation;
    }

    private void CloseGesture()
    {
        if (!_isGestureOpen)
        {
            return;
        }

        _isGestureOpen = false;
        RecordGesture();
    }

    // Apart from CloseGesture: the closures below allocate their frame where the method starts, and CloseGesture runs at each frame.
    private void RecordGesture()
    {
        PerspectiveCameraComponent camera = _camera;
        Vector3 startPosition = _gestureStartPosition;
        Quaternion startOrientation = _gestureStartOrientation;
        Vector3 endPosition = camera.LocalPosition;
        Quaternion endOrientation = camera.LocalOrientation;
        if (endPosition == startPosition && endOrientation == startOrientation)
        {
            return;
        }

        EditorHistoryService.Current.Execute(
            HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext,
            new EditorDelegateCommand(
                "Pilot Camera",
                () => ApplyPose(camera, endPosition, endOrientation),
                () => ApplyPose(camera, startPosition, startOrientation)));
    }

    private static void ApplyPose(PerspectiveCameraComponent camera, Vector3 position, Quaternion orientation)
    {
        camera.LocalPosition = position;
        camera.LocalOrientation = orientation;
    }
}
