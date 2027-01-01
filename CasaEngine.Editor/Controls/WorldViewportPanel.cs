using CasaEngine.Core.Math.Geometry;
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.Styling;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Particles;
using CasaEngine.EditorServices.Rendering;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Editor.Runtime.TransformGizmos;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Responsive;
using MGUI.Core.UI.DragDrop;
using MGUI.Core.UI.Text;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// A dockable world viewport panel backed by a hosted CasaEngine render view.
/// The editor displays the render target produced by the engine runtime instead of
/// trying to draw the world directly from the UI layer.
/// </summary>
public class WorldViewportPanel : IDisposable
{
    public event Action<Entity> SelectedEntityChanged;

    public event Action PlayRequested;
    public event Action StopRequested;
    public event Action PauseToggleRequested;

    /// <summary>The author asked for one frame of the played game.</summary>
    public event Action StepRequested;

    /// <summary>The author chose another play mode or other arguments in the toolbar.</summary>
    internal event Action<EditorPlayOptions> PlayOptionsChanged;

    public bool EnablePreviewSelection { get; set; }

    public bool EnablePreviewGizmo { get; set; }

    /// <summary>
    /// Optional bounds F frames for the selected entity, for a document whose entity bounds do not fit what is drawn (the joints
    /// of a skinned character); returns false to keep the bounds of the entity. Null by default.
    /// </summary>
    public TryGetFocusBoundsCallback FocusBoundsOverride { get; set; }

    public delegate bool TryGetFocusBoundsCallback(Entity entity, out BoundingBox bounds);

    public bool ShowEditorOverlays { get; set; } = true;

    /// <summary>
    /// Gives the entity a preview shows, read when it is needed since a preview may replace it. In a view of a preview world,
    /// only this entity has light, camera and particle helpers, and a click selects it: the rest of that world (the lights of
    /// the preview) is not marked. Null (the default): no helper at all, and a click selects the first entity of the world.
    /// Not read by a view of the edited world.
    /// </summary>
    public Func<Entity> PreviewSubject { get; set; }

    /// <summary>
    /// The particle force the document of a preview has selected, with the matrix of its emitter, or null; read at each draw, and
    /// drawn over the view (ADR-0439). Null by default.
    /// </summary>
    internal Func<(ParticleForce Force, Matrix World)?> PreviewParticleForce { get; set; }

    public bool UseFront2dCamera { get; set; }

    /// <summary>Plays or pauses the preview of a document when Space is pressed in the focused view; null for the world view.</summary>
    public Action PlayPauseKey { get; set; }

    public bool ShowGizmoToolbar { get; set; }

    /// <summary>
    /// True for the view that edits the world (set once, by the editor, on the main world viewport): it may draw, mark and
    /// pick the entities whose <c>is_visible</c> is false, while the toolbar button is on. False (the default) for the
    /// previews, which show the game as it is.
    /// </summary>
    public bool AllowsHiddenEntities { get; set; }

    /// <summary>
    /// True for a preview that shows what the game shows: its parallax layers always move with the view (ADR-0612). False by
    /// default, for a view that edits or presents an asset.
    /// </summary>
    public bool ShowsGameView { get; set; }

    /// <summary>
    /// True for the view that edits the world (set once, by the editor, on the main world viewport, before its content is
    /// created): it shows the handles of the selected components and edits them (ADR-0398). There is one selected handle for the
    /// editor, so no other view may ask for them.
    /// </summary>
    public bool ShowsComponentHandles
    {
        get => _handles != null;
        set
        {
            if (value == ShowsComponentHandles)
            {
                return;
            }

            if (value)
            {
                _handles = new ViewportHandleController(
                    ViewportHandleProviderRegistry.Current,
                    EditorHistoryService.Current,
                    GizmoHistoryContext,
                    PendingSharedAssetEdits.Current,
                    ViewportHandleSelection.Current,
                    TryProjectToView,
                    TimeProvider.System);
                _gizmoController.Handles = _handles;
                return;
            }

            _gizmoController.Handles = null;
            _handles.Dispose();
            _handles = null;
        }
    }

    /// <summary>
    /// The handles a preview declares for its own document (ADR-0638), null by default; set before the content is created, in a
    /// view without editor overlays. The owner keeps and disposes them. Not
    /// for the view that edits the world, which has <see cref="ShowsComponentHandles"/>.
    /// </summary>
    internal IViewportHandleSource PreviewHandles
    {
        get => _previewHandles;
        set
        {
            _previewHandles = value;
            _gizmoController.Handles = value;
        }
    }

    /// <summary>The handles of this view, or null when it does not show any.</summary>
    internal ViewportHandleController ComponentHandles => _handles;

    /// <summary>
    /// Switches the viewport between the perspective 3d camera and the orthographic 2d camera.
    /// Both modes keep their own camera controller, so toggling back restores the previous framing.
    /// </summary>
    public bool Is2dViewMode
    {
        get => _is2dViewMode;
        set => SetViewMode(value);
    }

    public EditorHistoryContext GizmoHistoryContext
    {
        get => _gizmoController.HistoryContext;
        set => _gizmoController.HistoryContext = value;
    }

    private sealed class ViewportHostPanel : MGDockPanel
    {
        public ViewportHostPanel(MGWindow window)
            : base(window)
        {
        }

        public override bool TryHandleNavigationAction(UINavigationAction action)
        {
            return action switch
            {
                UINavigationAction.MoveNext => true,
                UINavigationAction.MovePrevious => true,
                UINavigationAction.MoveUp => true,
                UINavigationAction.MoveDown => true,
                UINavigationAction.MoveLeft => true,
                UINavigationAction.MoveRight => true,
                _ => false,
            };
        }
    }

    /// <summary>
    /// The host of the main render view. Its size is the size the render pipeline gives the surface at each render
    /// (<c>RenderPipeline.ApplyResolutionScale</c>), so it is the size of the surface the panel asks for, not always the size
    /// of the panel: while the view looks through a camera, the part of the panel at the aspect of that camera.
    /// </summary>
    internal sealed class MguiViewportViewHost : IViewHost, IViewScreenBoundsHost
    {
        private readonly Func<Rectangle> _getScreenBounds;
        private readonly Func<int, int, Point> _getSurfaceSize;
        private bool _disposed;

        /// <param name="viewId">The view hosted.</param>
        /// <param name="getScreenBounds">The bounds of the panel on the screen; empty when it is not shown.</param>
        /// <param name="getSurfaceSize">The size the surface must have for a panel of the given width and height.</param>
        public MguiViewportViewHost(ViewId viewId, Func<Rectangle> getScreenBounds, Func<int, int, Point> getSurfaceSize)
        {
            ViewId = viewId;
            _getScreenBounds = getScreenBounds ?? throw new ArgumentNullException(nameof(getScreenBounds));
            _getSurfaceSize = getSurfaceSize ?? throw new ArgumentNullException(nameof(getSurfaceSize));
        }

        public ViewId ViewId { get; }

        public int Width => SurfaceSize.X;

        public int Height => SurfaceSize.Y;

        /// <summary>The size of the surface for the current bounds of the panel; zero when the panel is not shown.</summary>
        private Point SurfaceSize
        {
            get
            {
                Rectangle bounds = ScreenBounds;
                return bounds.Width > 0 && bounds.Height > 0
                    ? _getSurfaceSize(bounds.Width, bounds.Height)
                    : Point.Zero;
            }
        }

        public bool IsVisible => ScreenBounds.Width > 0 && ScreenBounds.Height > 0;

        public Rectangle ScreenBounds => _getScreenBounds();

        public event Action<IViewHost, int, int> Resized;

        public event Action<IViewHost> Closed;

        public void NotifyResized(int newWidth, int newHeight)
        {
            Resized?.Invoke(this, newWidth, newHeight);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Closed?.Invoke(this);
        }
    }

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly ViewportForeignPressFilter _foreignPressFilter = new();

    private MGDockPanel _root = null!;
    private MGDockPanel _viewportHost = null!;
    private MGImage _viewportImage = null!;
    private MGToggleButton _translateToggleButton;
    private GizmoSettingsToolbar _gizmoSettings;
    private MGToggleButton _rotateToggleButton;
    private MGToggleButton _scaleToggleButton;
    private MGToggleButton _worldSpaceToggleButton;
    private MGToggleButton _localSpaceToggleButton;
    private bool _suspendToolbarCallbacks;
    private MGToggleButton _hiddenEntitiesToggleButton;
    private bool _showHiddenEntities = true;
    private MGToggleButton _gridToggleButton;
    private bool _showGrid = true;
    private MGToggleButton _jointsToggleButton;
    private bool _showJoints;
    private MGToggleButton _parallaxToggleButton;
    private bool _showParallax;
    private MGToggleButton _cameraPreviewToggleButton;
    private bool _showCameraPreview = true;

    // "Look through" the selected camera (P5, P6): the session is created with the view, the rest only wires it.
    private EditorCameraPilotSession _cameraPilot;
    private CameraComponent _lookThroughCamera;
    private MGToggleButton _pilotToggleButton;
    private MGTextBlock _pilotToolTipText;
    private string _pilotToolTip = string.Empty;
    private bool _pilotEscapeWasDown;

    // The preview of the selected camera in the corner of the main view (P4): created at the first use, never otherwise.
    private MGOverlayPanel _viewportOverlay;
    private MGBorder _gizmoReadoutBox;
    private MGTextBlock _gizmoReadoutLabel;
    private RenderTargetSurface _cameraPreviewSurface;
    private EditorCameraPreviewView _cameraPreview;
    private MGBorder _cameraPreviewBox;
    private MGImage _cameraPreviewImage;
    private MGTextBlock _cameraPreviewLabel;
    private Texture2D _boundCameraPreviewTexture;
    private string _cameraPreviewName = string.Empty;

    private RenderTargetSurface _surface;
    private RenderView _renderView;
    private IPostUIOverlay _postUiOverlay;
    private Action<MGUI.Shared.Rendering.IUIDrawContext, Rectangle, float> _uiOverlayDraw;
    private bool _uiOverlaySubscribed;
    private MguiViewportViewHost _renderViewHost;
    private GridComponent _grid;
    private AxisComponent _axis;
    private readonly EditorLightOverlayCollector _lightOverlayCollector = new();
    private readonly EditorCameraOverlayCollector _cameraOverlayCollector = new();
    private readonly EditorParticleOverlayCollector _particleOverlayCollector = new();
    private readonly EditorHiddenEntityOverlayCollector _hiddenEntityOverlayCollector = new();
    private EditorHiddenEntityWireOverlayRenderer _hiddenEntityWireOverlayRenderer;

    // A material dragged over the view (improve-asset-picking, D6): the part aimed at, its box and the line of text.
    private static readonly Color DropTargetColor = new(80, 200, 255, 255);
    private readonly ViewportMaterialDrop _materialDrop = new();
    private Vector3 _dropPoint;
    // True when the point of the drop is on a surface or on the grid; the up axis across which it was found.
    private bool _dropRests;
    private Vector3 _dropUp;
    private EditorHiddenEntityWireOverlayRenderer _dropTargetWireOverlayRenderer;
    private MGTextBlock _dropTargetLabel;
    private IReadOnlyList<ContentItem> _draggedItems;
    private bool _dragHasPlaceable;
    private int _dragMaterialCount;
    private Guid _dragMaterialId;
    private AssetInfo _dragTexture;
    private string _shownDropText;
    private IReadOnlyList<ITransformableObject> _restoredSelection;
    private readonly EditorJointOverlayCollector _jointOverlayCollector = new();
    private readonly List<EditorJointHighlight> _highlightedJoints = [];
    private readonly List<EditorJointLine> _highlightedPath = [];
    private JointPostUiOverlay _jointPostUiOverlay;
    private EditorJointWireOverlayRenderer _jointWireOverlayRenderer;
    private EditorHandleOverlayRenderer _handleOverlayRenderer;
    private ViewportHandleController _handles;
    private IViewportHandleSource _previewHandles;
    private bool _wasLeftButtonDown;
    private EditorLightBillboardOverlayRenderer _lightBillboardOverlayRenderer;
    private EditorCameraBillboardOverlayRenderer _cameraBillboardOverlayRenderer;
    private EditorCameraFrustumOverlayRenderer _cameraFrustumOverlayRenderer;
    private EditorLightWireOverlayRenderer _lightWireOverlayRenderer;
    private EditorParticleWireOverlayRenderer _particleWireOverlayRenderer;
    private Action<GraphicsDevice, RenderView, RenderFrame> _externalVectorOverlayAction;
    private Action<GraphicsDevice, RenderView, RenderFrame> _externalUiOverlayAction;
    private int _lastActiveDirectionalLightCount;
    private int _lastActivePointLightCount;
    private int _lastActiveSpotLightCount;
    private Texture2D _boundTexture;
    private World _fallbackWorld;
    private World _observedWorld;
    private World _renderWorldOverride;
    private WorldEnvironmentSettings _environmentOverride;
    private Entity _cameraEntity;
    private Entity _selectedEntity;
    private EntityComponent _selectedComponent;
    private ITransformableObject _selectedTransformable;
    private PerspectiveCameraComponent _camera;
    private OrbitCameraComponent _cameraOrbit;
    private Camera2dComponent _camera2d;
    private Entity _camera2dEntity;
    private bool _is2dViewMode;
    private MGToggleButton _view2dToggleButton;
    private MGToggleButton _playToggleButton;
    private MGToggleButton _pauseToggleButton;
    private MGButton _stepButton;
    private MGComboBox<string> _playModeComboBox;
    private MGTextBox _playArgumentsBox;
    private EditorPlayOptions _playOptions = EditorPlayOptions.Default;
    private MGBorder _playModeBorder;
    private readonly EditorViewportCameraController _cameraController = new();

    // The up axis resolved for the world the view edits (ADR-0273), kept with what it was resolved from: the world and the
    // name of its space policy. It is resolved again only when one of them changes, never per frame.
    private World _upAxisWorld;
    private string _upAxisPolicyName;
    private ViewportUpAxis _upAxis = ViewportUpAxis.Y;
    private readonly EditorViewport2dCameraController _camera2dController = new();
    private readonly EditorViewportGizmoController _gizmoController;
    private readonly Action _releaseViewInputAction;
    private readonly EditorPreferencesStore _preferences;
    private readonly Action<EditorPreferences> _applyPreferencesAction;
    private EditorViewportCameraState? _savedPrimaryWorldCameraState;
    private EditorViewportCameraState? _savedPlayModeCameraState;
    private bool _isPlayModeActive;
    private BoundingBox? _front2dFocusedBounds;
    private readonly EditorFront2dViewNavigation _front2d = new();
    private int _rtWidth = 16;
    private int _rtHeight = 16;
    private static readonly MGSolidFillBrush DropHighlightBrush = new(EditorThemePalette.DropHighlight);
    private const float MinFront2dPixelsPerWorldUnit = 0.01f;
    private const float MaxFront2dPixelsPerWorldUnit = 1024.0f;

    internal WorldViewportPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, IWindowInputSource windowInputSource)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _gizmoController = new EditorViewportGizmoController(editorRuntime);
        _gizmoController.CanDraw = ShouldSynchronizeGizmo;
        _releaseViewInputAction = () => ReleaseInputOf(_editorRuntime.GameManager.ViewManager, _renderView);
        _gizmoController.SelectedEntityChanged += OnGizmoSelectedEntityChanged;
        _gizmoController.DeleteEntitiesRequested += OnGizmoDeleteEntitiesRequested;
        _gizmoController.ActiveModeChanged += OnGizmoActiveModeChanged;
        _gizmoController.SettingsChanged += OnGizmoSettingsChanged;
        _gizmoController.ActiveSpaceChanged += OnGizmoActiveSpaceChanged;

        // ADR-0091: every viewport follows the one preferences store, and leaves it in Dispose.
        _preferences = editorRuntime?.Preferences;
        if (_preferences != null)
        {
            _applyPreferencesAction = ApplyPreferences;
            _preferences.Changed += _applyPreferencesAction;
            ApplyPreferences(_preferences.Current);
        }
    }

    private void ApplyPreferences(EditorPreferences preferences)
    {
        _cameraController.ApplyPreferences(preferences.Camera3d);
        _gizmoController.ClickThresholdPixels = preferences.Camera3d.DragThresholdPixels;
        _gizmoController.ApplyPreferences(preferences.Gizmo);
        if (_camera != null)
        {
            EditorCameraFactory.ApplySettings(_camera, _cameraController.NearPlane);
        }

        _camera2dController.ApplyPreferences(preferences.Camera2d);
        _showHiddenEntities = preferences.Viewport.ShowHiddenEntities;
        _showGrid = preferences.Viewport.ShowGrid;
        _showCameraPreview = preferences.Viewport.ShowCameraPreview;
        _showJoints = preferences.Viewport.ShowJoints;
        _showParallax = preferences.Viewport.ShowParallax;
        SynchronizeGridToolbarState();
        SynchronizeJointsToolbarState();
        SynchronizeParallaxToolbarState();
        SynchronizeCameraPreviewToolbarState();
        SynchronizeHiddenEntitiesToolbarState();
        SynchronizeHiddenEntitiesState();
        SynchronizeParallaxState();
    }

    /// <summary>True when this view draws, marks and picks the entities the game would not draw.</summary>
    internal bool DrawsHiddenEntities => HiddenEntitiesViewRules.ShouldDrawHiddenEntities(
        AllowsHiddenEntities,
        HasWorldOverride,
        _isPlayModeActive,
        _showHiddenEntities);

    /// <summary>
    /// Gives the render view and the picking the current "hidden entities" setting. A view that does not allow hidden
    /// entities keeps its picking as it is.
    /// </summary>
    private void SynchronizeHiddenEntitiesState()
    {
        bool drawsHiddenEntities = DrawsHiddenEntities;
        if (_renderView?.Pipeline is OverlayViewPipeline pipeline)
        {
            pipeline.DrawsHiddenEntities = drawsHiddenEntities;
        }

        _gizmoController.PicksHiddenEntities = !AllowsHiddenEntities || drawsHiddenEntities;
    }

    private void SetShowHiddenEntities(bool value)
    {
        if (_preferences == null)
        {
            _showHiddenEntities = value;
            SynchronizeHiddenEntitiesToolbarState();
            SynchronizeHiddenEntitiesState();
            return;
        }

        EditorPreferences current = _preferences.Current;
        _preferences.Update(current with { Viewport = current.Viewport with { ShowHiddenEntities = value } });
        // The store did not raise Changed when the value was already the stored one: put the button back in line.
        SynchronizeHiddenEntitiesToolbarState();
    }

    /// <summary>
    /// True when this view draws the joints of the skinned models of its world (ADR-0381): the "Joints" button is on, and in Play
    /// only while the view shows the editor overlays.
    /// </summary>
    internal bool DrawsJoints => _showJoints && (ShowEditorOverlays || !_isPlayModeActive);

    /// <summary>The joints the selection cites, drawn highlighted even with the "Joints" button off (ADR-0381 O4).</summary>
    internal IReadOnlyList<EditorJointHighlight> HighlightedJoints => _highlightedJoints;

    /// <summary>
    /// Replaces the joints drawn highlighted by <paramref name="joints"/>, copied; null or empty clears them. A joint is drawn only
    /// while its mesh is in the world this view shows.
    /// </summary>
    public void SetHighlightedJoints(IReadOnlyList<EditorJointHighlight>? joints)
    {
        _highlightedJoints.Clear();
        if (joints == null)
        {
            return;
        }

        for (int index = 0; index < joints.Count; index++)
        {
            _highlightedJoints.Add(joints[index]);
        }
    }

    /// <summary>The lines of the path the selection has, drawn as the highlighted joints are (ADR-0411).</summary>
    internal IReadOnlyList<EditorJointLine> HighlightedPath => _highlightedPath;

    /// <summary>Replaces the path drawn highlighted by the line that goes through <paramref name="points"/>; less than two points clear it.</summary>
    public void SetHighlightedPath(IReadOnlyList<Vector3>? points)
    {
        _highlightedPath.Clear();
        for (int index = 1; index < (points?.Count ?? 0); index++)
        {
            _highlightedPath.Add(new EditorJointLine(points![index - 1], points[index], EditorJointLineKind.Highlight));
        }
    }

    private void SetShowJoints(bool value)
    {
        if (_preferences == null)
        {
            _showJoints = value;
            SynchronizeJointsToolbarState();
            return;
        }

        EditorPreferences current = _preferences.Current;
        _preferences.Update(current with { Viewport = current.Viewport with { ShowJoints = value } });
        // The store did not raise Changed when the value was already the stored one: put the button back in line.
        SynchronizeJointsToolbarState();
    }

    private void SynchronizeJointsToolbarState()
    {
        if (_jointsToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _jointsToggleButton.IsChecked = _showJoints;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    /// <summary>True when this view moves the parallax layers; false when it shows them at the place of their sprite (ADR-0612).</summary>
    internal bool MovesParallaxLayers => ParallaxLayersViewRules.ShouldMoveLayers(
        ShowsGameView, _isPlayModeActive, IsCameraPilotActive, _showParallax);

    private void SynchronizeParallaxState()
    {
        bool movesLayers = MovesParallaxLayers;
        _gizmoController.PicksMovingParallaxLayers = movesLayers;
        if (_renderView != null)
        {
            EditorParallaxLayerService.ShowLayersInPlace(_renderView, !movesLayers);
        }
    }

    private void SetShowParallax(bool value)
    {
        if (_preferences == null)
        {
            _showParallax = value;
            SynchronizeParallaxToolbarState();
            SynchronizeParallaxState();
            return;
        }

        EditorPreferences current = _preferences.Current;
        _preferences.Update(current with { Viewport = current.Viewport with { ShowParallax = value } });
        // The store did not raise Changed when the value was already the stored one: put the button back in line.
        SynchronizeParallaxToolbarState();
    }

    private void SynchronizeParallaxToolbarState()
    {
        if (_parallaxToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _parallaxToggleButton.IsChecked = _showParallax;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private void SetShowGrid(bool value)
    {
        if (_preferences == null)
        {
            _showGrid = value;
            SynchronizeGridToolbarState();
            return;
        }

        EditorPreferences current = _preferences.Current;
        _preferences.Update(current with { Viewport = current.Viewport with { ShowGrid = value } });
        // The store did not raise Changed when the value was already the stored one: put the button back in line.
        SynchronizeGridToolbarState();
    }

    private void SetShowCameraPreview(bool value)
    {
        if (_preferences == null)
        {
            _showCameraPreview = value;
            SynchronizeCameraPreviewToolbarState();
            return;
        }

        EditorPreferences current = _preferences.Current;
        _preferences.Update(current with { Viewport = current.Viewport with { ShowCameraPreview = value } });
        // The store did not raise Changed when the value was already the stored one: put the button back in line.
        SynchronizeCameraPreviewToolbarState();
    }

    private void SynchronizeCameraPreviewToolbarState()
    {
        if (_cameraPreviewToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _cameraPreviewToggleButton.IsChecked = _showCameraPreview;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private void SynchronizeGridToolbarState()
    {
        if (_gridToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _gridToggleButton.IsChecked = _showGrid;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private void SynchronizeHiddenEntitiesToolbarState()
    {
        if (_hiddenEntitiesToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _hiddenEntitiesToggleButton.IsChecked = _showHiddenEntities;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    /// <summary>Right button + wheel changed this viewport's fly speed: share it through the store (written later).</summary>
    private void SyncFlySpeedToPreferences()
    {
        if (_preferences == null)
        {
            return;
        }

        EditorPreferences current = _preferences.Current;
        if (_cameraController.FlySpeed != current.Camera3d.FlySpeed)
        {
            _preferences.Update(current with { Camera3d = current.Camera3d with { FlySpeed = _cameraController.FlySpeed } });
        }
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        EnsureRenderViewCreated();

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        if (ShowGizmoToolbar)
        {
            _root.TryAddChild(BuildGizmoToolbar(), Dock.Top);
        }

        _viewportHost = new ViewportHostPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsFocusable = true,
            AllowDrop = true,
        };

        _viewportHost.OnLayoutBoundsChanged += OnViewportBoundsChanged;
        _viewportHost.DragEnter += OnViewportDragEnter;
        _viewportHost.DragOver += OnViewportDragOver;
        _viewportHost.DragLeave += OnViewportDragLeave;
        _viewportHost.Drop += OnViewportDrop;
        _viewportHost.MouseHandler.PressedInside += (_, e) =>
        {
            ActivateThisView(captureInput: false);
        };
        _viewportHost.MouseHandler.LMBClickedInside += (_, e) =>
        {
            ActivateThisView(captureInput: false);

            if (EditorPreviewViewRules.ShouldClickSelectPreview(EnablePreviewSelection, EnablePreviewGizmo))
            {
                SelectPreviewEntityRoot();
            }
        };
        _viewportHost.MouseHandler.Scrolled += OnViewportScrolled;
        TimelineViewportKey.Attach(_viewportHost, () => _isPlayModeActive ? null : PlayPauseKey);
        UpdateUiOverlaySubscription();

        _viewportImage = new MGImage(_window, new MGTextureData(EditorIcons.AsImage(_surface!.Texture!)!), Stretch: Stretch.Fill)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
        };

        if (_renderView != null && _renderView.Host != null)
        {
            _editorRuntime.GameManager.ViewManager.HookViewHost(_renderView);
        }

        RegisterViewportInput();

        // The image is wrapped in an overlay panel: the label of a gizmo gesture and the camera preview (P4) are laid over it.
        _viewportOverlay = new MGOverlayPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
        };
        _viewportOverlay.TryAddChild(_viewportImage);
        _viewportHost.TryAddChild(_viewportOverlay, Dock.Top);

        _playModeBorder = new MGBorder(
            _window,
            new Thickness(2),
            new MGUniformBorderBrush(new MGSolidFillBrush(Color.Transparent)))
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _playModeBorder.SetContent(_viewportHost);

        _root.TryAddChild(_playModeBorder, Dock.Top);
        SynchronizeGizmoToolbarState();
        SynchronizeViewModeToolbarState();

        return _root;
    }

    public void DrawViewport(GameTime gameTime)
    {
        SynchronizeRenderViewWorld();

        if (_isPlayModeActive)
        {
            // The view keeps the camera of the play world, or the one the game chose since; the editor camera,
            // gizmo and camera controller stay out of the way until Stop.
            _gizmoController.ClearHover();
            RefreshTextureBinding();
            return;
        }

        // ADR-0313: a camera of the override world looked through keeps the view; the editor camera only runs behind it.
        if (_lookThroughCamera != null && _renderView != null && !ReferenceEquals(_renderView.Camera, _lookThroughCamera))
        {
            _renderView.Camera = _lookThroughCamera;
        }

        SynchronizeCamera();
        if (!ShouldSynchronizeGizmo())
        {
            _gizmoController.ClearHover();
        }
        else
        {
            SynchronizeGizmo();
        }

        RefreshTextureBinding();
    }

    /// <summary>
    /// Binds the view to the world it must render, before the hosted runtime draws.
    /// The runtime renders views during DrawHost, which runs before <see cref="DrawViewport"/>:
    /// without this the view would render the previous world for one frame after a swap —
    /// and that world may already be cleared (play session stop).
    /// </summary>
    public void PrepareForHostDraw()
    {
        SynchronizeRenderViewWorld();

        // A camera that stopped being eligible since the input ended the pilot before the view draws through it (P5).
        if (_cameraPilot is { IsActive: true }
            && EditorCameraPilotSession.CheckCamera(_cameraPilot.Camera, _renderView?.World, Is3dEditView) != EditorCameraPilotBlock.None)
        {
            StopCameraPilot();
        }

        RefreshComponentHandles();
        SynchronizeCameraPreview();
        SynchronizeGizmoReadout();
        SynchronizePilotToolbar();
    }

    // The label follows the pointer by a render transform: no layout for a move (D5).
    private void SynchronizeGizmoReadout()
    {
        if (_viewportOverlay == null)
        {
            return;
        }

        Vector2 size = _gizmoReadoutBox == null
            ? Vector2.Zero
            : new Vector2(_gizmoReadoutBox.LayoutBounds.Width, _gizmoReadoutBox.LayoutBounds.Height);
        if (!_gizmoController.TryPlaceReadout(size, new Vector2(_rtWidth, _rtHeight), out string text, out Vector2 position))
        {
            if (_gizmoReadoutBox != null && _gizmoReadoutBox.Visibility != Visibility.Collapsed)
            {
                _gizmoReadoutBox.Visibility = Visibility.Collapsed;
            }

            return;
        }

        if (_gizmoReadoutBox == null)
        {
            _gizmoReadoutLabel = CreateGizmoReadoutLabel(_window);
            _gizmoReadoutBox = new MGBorder(
                _window,
                new Thickness(1),
                new MGUniformBorderBrush(new MGSolidFillBrush(Color.FromNonPremultiplied(255, 255, 255, 110))))
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
            };
            _gizmoReadoutBox.SetContent(_gizmoReadoutLabel);
            _viewportOverlay.TryAddChild(_gizmoReadoutBox);
        }

        if (!ReferenceEquals(_gizmoReadoutLabel.Text, text))
        {
            _gizmoReadoutLabel.Text = text;
        }

        if (_gizmoReadoutBox.Visibility != Visibility.Visible)
        {
            _gizmoReadoutBox.Visibility = Visibility.Visible;
        }

        var translation = new Vector2(MathF.Round(position.X), MathF.Round(position.Y));
        if (_gizmoReadoutBox.RenderTransform.Translation != translation)
        {
            _gizmoReadoutBox.RenderTransform.Translation = translation;
        }
    }

    // Plain text, not markup.
    internal static MGTextBlock CreateGizmoReadoutLabel(MGWindow window)
        => new(window, string.Empty, Color.White, 13, false)
        {
            Padding = new Thickness(6, 2, 6, 2),
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(new Color(0, 0, 0, 170))),
            IsHitTestVisible = false,
        };

    /// <summary>True while a play-in-editor session drives this viewport.</summary>
    public bool IsPlayModeActive => _isPlayModeActive;

    /// <summary>The view that shows the world, or the game during a play session; null before the content is created.</summary>
    internal RenderView MainView => _renderView;

    /// <summary>The rectangle of the view in the window of the editor; empty while the panel is not shown.</summary>
    internal Rectangle MainViewScreenBounds => GetViewportScreenBounds();

    /// <summary>Makes the view, its gizmo and its selection follow <paramref name="world"/>, which is loaded.</summary>
    internal void ShowPlayWorld(World world)
    {
        if (_renderView != null)
        {
            ShowWorld(world);
        }
    }

    /// <summary>The render target the viewport draws into, for the remote viewport capture (ADR-0092); null before the first view.</summary>
    internal Microsoft.Xna.Framework.Graphics.RenderTarget2D ViewportRenderTarget => _surface?.RenderTarget;

    /// <summary>
    /// Enters play mode: the editor camera state is saved, the player is routed to this
    /// view and the gizmo is deactivated. The host of the game binds the view to each world
    /// of the session (<see cref="ShowPlayWorld"/>).
    /// </summary>
    public void EnterPlayMode()
    {
        if (_isPlayModeActive)
        {
            return;
        }

        // The editor stops the pilot before it suspends the history; this keeps the view right when it was not asked to.
        StopCameraPilot();

        _isPlayModeActive = true;
        _savedPlayModeCameraState = _cameraController.CaptureState();
        _gizmoController.ClearHover();
        SetPlayModeBorderVisible(true);

        if (_renderView != null)
        {
            var router = _editorRuntime.InputComponent.InputRouter;
            router?.AssignPlayer(PlayerIndex.One, _renderView.Id);
            router?.SetKeyboardFocus(_renderView.Id);
            _editorRuntime.GameManager.ViewManager.SetActive(_renderView);
        }
    }

    /// <summary>Leaves play mode and restores the editor camera exactly as saved.</summary>
    public void ExitPlayMode()
    {
        if (!_isPlayModeActive)
        {
            return;
        }

        _isPlayModeActive = false;
        SetPlayModeBorderVisible(false);

        // Now, and not at the next draw: the view must not keep the cleared world of the game.
        SynchronizeRenderViewWorld();

        // Notice A4: the camera controller did not run during play; a button still held must not jump the camera.
        _cameraController.ResetInput();

        if (_renderView != null)
        {
            _editorRuntime.InputComponent.InputRouter?.UnassignPlayer(PlayerIndex.One);

            var viewCamera = ActiveCamera;
            if (viewCamera != null)
            {
                _renderView.Camera = viewCamera;
                viewCamera.OnScreenResized(_rtWidth, _rtHeight);
            }
        }

        if (_savedPlayModeCameraState.HasValue)
        {
            _cameraController.RestoreState(_savedPlayModeCameraState.Value);
            _savedPlayModeCameraState = null;

            if (_camera != null)
            {
                _cameraController.ApplyTo(_cameraOrbit);
            }
        }

        _renderView?.Invalidate();
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        var result = new List<string>(6)
        {
            $"View world: {_renderView?.World.Name ?? "<none>"}",
            $"Play mode: {_isPlayModeActive}",
            $"View camera: {DescribeViewCameraForAutomation()}",
            $"World override: {_renderWorldOverride?.Name ?? "<none>"}",
            $"Environment override: {_renderView?.EnvironmentOverride?.BackgroundMode.ToString() ?? "<none>"}",
            $"Texture: {DescribeBoundTexture()}",
            $"Physics debug world: {DescribeLastPhysicsDebugWorld()}",
            $"Forward directional lights: {_lastActiveDirectionalLightCount}",
            $"Forward point lights: {_lastActivePointLightCount}",
            $"Forward spot lights: {_lastActiveSpotLightCount}",
            $"Gizmo mode: {_gizmoController.ActiveMode}",
            $"Gizmo space: {_gizmoController.ActiveSpace}",
            $"Light gizmos: {_lightOverlayCollector.Items.Count}",
            $"Light billboard gizmos: {_lightBillboardOverlayRenderer?.LastDrawnItemCount ?? 0}",
            $"Camera icons: {_cameraBillboardOverlayRenderer?.LastDrawnItemCount ?? 0}",
            $"Camera frustums: {_cameraFrustumOverlayRenderer?.LastDrawnItemCount ?? 0}",
            $"Camera frustum lines: {_cameraFrustumOverlayRenderer?.LastDrawnLineCount ?? 0}",
            $"Camera preview: {DescribeCameraPreviewForAutomation()}",
            $"Camera pilot: {DescribeCameraPilotForAutomation()}",
            $"Light wire gizmos: {_lightWireOverlayRenderer?.LastDrawnItemCount ?? 0}",
            $"Light gizmo lines: {_lightWireOverlayRenderer?.LastDrawnLineCount ?? 0}",
            $"Particle gizmos: {_particleWireOverlayRenderer?.LastDrawnItemCount ?? 0}",
            $"Particle gizmo lines: {_particleWireOverlayRenderer?.LastDrawnLineCount ?? 0}",
            $"Handles: {_handles?.Items.Count ?? 0}",
            $"Selected handle: {DescribeSelectedHandleForAutomation()}",
        };

        int debugBodyCount = DescribeLastPhysicsDebugObjectCount();
        if (debugBodyCount >= 0)
        {
            result.Add($"Physics debug bodies: {debugBodyCount}");
        }

        return result;
    }

    private string DescribeSelectedHandleForAutomation()
        => _handles != null && _handles.TryGetSelectedHandle(out _, out ViewportHandle handle)
            ? $"{handle.Id.Kind} {handle.Id.Index}"
            : "<none>";

    internal string DescribeViewCameraForAutomation()
    {
        var camera = _renderView?.Camera;
        if (camera == null)
        {
            return "<none>";
        }

        return $"{camera.GetType().Name} owner={camera.Owner?.Name ?? "<none>"}";
    }

    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        // First, also in a hidden view: the gizmo reads the handles, and an abandoned remote drag must end anywhere.
        RefreshComponentHandles();

        if (_viewportHost == null)
        {
            return;
        }

        var router = _editorRuntime.InputComponent.InputRouter;
        bool isBlockedByEditorModal = IsBlockedByEditorModal();

        if (isBlockedByEditorModal && _renderView != null)
        {
            ReleaseInputOf(_editorRuntime.GameManager.ViewManager, _renderView);
            router?.ClearKeyboardFocus(_renderView.Id);
        }

        bool isKeyboardFocused = !editorShellCapturesKeyboard
            && !isBlockedByEditorModal
            && _renderView != null
            && (router?.KeyboardFocusViewId ?? ViewId.Empty) == _renderView.Id;

        var inputContext = _editorRuntime.InputComponent.CurrentViewInputContext;
        bool pointerBelongsToView = !editorShellBlocksPointer
            && !isBlockedByEditorModal
            && !IsLeftPressHeldByAnotherElement()
            && _renderView != null
            && IsPointerInputRoutedToView(inputContext, _renderView.Id);

        // A button pressed while the pointer was elsewhere (right or middle button on another panel) stays out of the
        // view until it is released, as the left press held by another element does.
        if (_windowInputSource != null)
        {
            _foreignPressFilter.Update(_windowInputSource.GetSnapshot().MouseState, pointerBelongsToView);
        }

        bool receivesInput = pointerBelongsToView && !_foreignPressFilter.HasForeignPress;
        bool isLeftButtonDown = inputContext.MouseState.LeftButton == ButtonState.Pressed;
        if (receivesInput && isLeftButtonDown && !_wasLeftButtonDown)
        {
            _handles?.OnUserPress();
        }

        _wasLeftButtonDown = isLeftButtonDown;

        if (_isPlayModeActive)
        {
            // During play the game consumes the routed input; the editor only turns a
            // click in the viewport into view activation + keyboard focus for gameplay.
            if (receivesInput && inputContext.MouseState.LeftButton == ButtonState.Pressed)
            {
                ActivateThisView(false);
            }

            _gizmoController.TrackKeyboard(inputContext.KeyboardState);
            return;
        }

        // Per-frame order (ADR-0089, plan P8): the handle of the gizmo under the pointer of this frame is read first, the camera runs with it, then the camera result reaches the gizmo, which selects on a
        // click release. The 2D views pass no result and keep their press-time selection (D9).
        ViewportNavigationResult? navigationResult = null;
        bool gizmoReceivesInput = ShouldSynchronizeGizmo();
        bool isPiloting = UpdateCameraPilot(inputContext, isKeyboardFocused, out bool pilotEndedByEscape);

        if (UsesCamera2d)
        {
            if (_camera2d != null)
            {
                _camera2dController.Update(
                    gameTime,
                    _camera2d,
                    inputContext,
                    receivesInput,
                    isKeyboardFocused,
                    !UseFront2dCamera,
                    !editorShellCapturesKeyboard,
                    ActivateThisView,
                    _releaseViewInputAction);
            }
        }
        else if (_camera != null)
        {
            _gizmoController.ReadHover(inputContext.MouseState, receivesInput, _camera, _surface);
            navigationResult = _cameraController.Update(
                gameTime,
                _cameraOrbit,
                _camera,
                inputContext,
                receivesInput,
                isKeyboardFocused,
                !UseFront2dCamera,
                !editorShellCapturesKeyboard,
                ActivateThisView,
                _releaseViewInputAction,
                gizmoReceivesInput && !isPiloting && _gizmoController.IsHoveringHandle);

            SyncFlySpeedToPreferences();
            UpdateFront2dNavigation(inputContext, receivesInput, isKeyboardFocused && !editorShellCapturesKeyboard);

            if (isPiloting)
            {
                _cameraPilot.CompleteFrame(navigationResult);
            }

            // F frames the selection (ADR-0089); with the right button held F flies down instead, and the
            // navigation then reports no focus request.
            if (navigationResult.HasValue && navigationResult.Value.FocusRequested && _selectedEntity != null)
            {
                if (FocusBoundsOverride != null && FocusBoundsOverride(_selectedEntity, out BoundingBox focusBounds))
                {
                    FocusBounds(focusBounds);
                }
                else
                {
                    FocusEntity(_selectedEntity);
                }
            }
        }

        // The gizmo and the picking are off while the view looks through a camera (P6 h). The frame an Escape ends the pilot,
        // the gizmo does not read it as its own Escape.
        if (gizmoReceivesInput && !isPiloting)
        {
            UpdateGizmoInput(gameTime, inputContext, receivesInput, isKeyboardFocused && !pilotEndedByEscape, navigationResult);
        }
        else
        {
            _gizmoController.TrackKeyboard(inputContext.KeyboardState);
        }
    }

    /// <summary>
    /// The pilot at the start of an input frame, before the navigation: it ends when the camera stopped being eligible or on
    /// Escape (the view having the keyboard), and otherwise keeps the controller on the camera and the surface at the
    /// aspect of the camera. True while the view looks through the camera.
    /// </summary>
    private bool UpdateCameraPilot(in ViewInputContext inputContext, bool isKeyboardFocused, out bool endedByEscape)
    {
        endedByEscape = false;
        bool escapeDown = inputContext.KeyboardState.IsKeyDown(Keys.Escape);
        bool escapePressed = escapeDown && !_pilotEscapeWasDown;
        _pilotEscapeWasDown = escapeDown;

        if (_cameraPilot is not { IsActive: true })
        {
            return false;
        }

        if (!_cameraPilot.PrepareFrame(_renderView?.World, Is3dEditView))
        {
            OnCameraPilotEnded();
            return false;
        }

        if (isKeyboardFocused && escapePressed)
        {
            StopCameraPilot();
            endedByEscape = true;
            return false;
        }

        ApplySurfaceSize();
        return true;
    }

    /// <summary>True while the view looks through a camera of the world and the navigation moves that camera (P5).</summary>
    public bool IsCameraPilotActive => _cameraPilot is { IsActive: true };

    /// <summary>
    /// Ends the look-through, if it is on: a gesture in progress is recorded in the history first. The editor calls it before
    /// it suspends the history for a play session.
    /// </summary>
    public void StopCameraPilot()
    {
        if (_cameraPilot is not { IsActive: true })
        {
            return;
        }

        _cameraPilot.End();
        OnCameraPilotEnded();
    }

    // The 3D view of the edited world: the only one that can look through a camera.
    private bool Is3dEditView => !_is2dViewMode && !HasWorldOverride && !_isPlayModeActive;

    private bool BeginCameraPilot()
    {
        if (_cameraPilot == null || _renderView == null || _cameraPilot.IsActive || !ShowGizmoToolbar)
        {
            return false;
        }

        _cameraPilot.HistoryContext = _gizmoController.HistoryContext;
        if (!_cameraPilot.TryBegin(_selectedEntity, _selectedComponent, _renderView.World, Is3dEditView, out _))
        {
            return false;
        }

        _gizmoController.IsSuspended = true;
        _cameraOverlayCollector.ExcludedCamera = _cameraPilot.Camera;
        _renderView.Camera = _cameraPilot.Camera;
        if (_viewportImage != null)
        {
            _viewportImage.Stretch = Stretch.Uniform;
        }

        ApplySurfaceSize();
        _renderView.Invalidate();
        return true;
    }

    // What the panel gives back when the session is over: the camera of the mode for the view, the gizmo, the icon of the
    // camera, the size of the panel for the surface and the image that fills it.
    private void OnCameraPilotEnded()
    {
        _gizmoController.IsSuspended = false;
        _cameraOverlayCollector.ExcludedCamera = null;

        if (_renderView != null)
        {
            CameraComponent viewCamera = ActiveCamera;
            if (viewCamera != null)
            {
                _renderView.Camera = viewCamera;
            }

            _renderView.Invalidate();
        }

        if (_viewportImage != null)
        {
            _viewportImage.Stretch = Stretch.Fill;
        }

        ApplySurfaceSize();
        SynchronizePilotToolbarState();
    }

    /// <summary>Asks the surface of the view for its size: the panel's, or the part of it at the aspect of the piloted camera.</summary>
    private void ApplySurfaceSize()
    {
        if (_surface == null)
        {
            return;
        }

        // The same size the host gives the render pipeline, which resizes the surface to it at each render: two different
        // sizes would make the surface, and the image, change size at every frame.
        Point size = _renderViewHost is { Width: > 0, Height: > 0 }
            ? new Point(_renderViewHost.Width, _renderViewHost.Height)
            : GetSurfaceSize(_rtWidth, _rtHeight);
        _surface.RequestResize(size.X, size.Y);
    }

    /// <summary>The size the surface of the view must have for a panel of this size (see <see cref="EditorCameraPilotSession.GetSurfaceSize"/>).</summary>
    private Point GetSurfaceSize(int panelWidth, int panelHeight)
    {
        if (_lookThroughCamera != null && EditorCameraPreviewRules.TryGetAspect(_lookThroughCamera.Viewport, out float aspect))
        {
            return EditorCameraPilotSession.FitToAspect(panelWidth, panelHeight, aspect);
        }

        return _cameraPilot != null
            ? _cameraPilot.GetSurfaceSize(panelWidth, panelHeight)
            : new Point(Math.Max(1, panelWidth), Math.Max(1, panelHeight));
    }

    private void SetCameraPilotRequested(bool isChecked)
    {
        if (isChecked)
        {
            BeginCameraPilot();
        }
        else
        {
            StopCameraPilot();
        }

        SynchronizePilotToolbarState();
    }

    private void SynchronizePilotToolbarState()
    {
        if (_pilotToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _pilotToggleButton.IsChecked = IsCameraPilotActive;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    // The tooltip sizes itself to its text: a fixed size clipped long texts (the pilot reasons) and any text whose
    // line height exceeds the box once the theme font and the tooltip chrome are counted. MGUI re-applies the
    // size-to-content setting whenever the layout is invalidated, so a later change of the text resizes it too.
    private MGTextBlock AttachToolbarToolTip(MGElement button, string text)
    {
        var toolTip = new MGToolTip(_window, button, 0, 0)
        {
            ShowDelayOverride = TimeSpan.FromMilliseconds(300),
        };
        var textBlock = new MGTextBlock(_window, text, null, null, false)
        {
            Margin = new Thickness(6, 4, 6, 4),
        };
        toolTip.SetContent(textBlock);
        toolTip.ApplySizeToContent(SizeToContent.WidthAndHeight, 40, 24, 720, 360, false);
        button.ToolTip = toolTip;
        return textBlock;
    }

    private const string PilotStopToolTip = "Stop looking through the camera (Esc)";

    // The tooltip tells what the button does, or why it cannot: the text is a constant, nothing is built per frame.
    private void SynchronizePilotToolbar()
    {
        if (_pilotToolTipText == null)
        {
            return;
        }

        string text = IsCameraPilotActive
            ? PilotStopToolTip
            : EditorCameraPilotSession.Evaluate(_selectedEntity, _selectedComponent, _renderView?.World, Is3dEditView).Reason;
        if (!string.Equals(_pilotToolTip, text, StringComparison.Ordinal))
        {
            _pilotToolTip = text;
            _pilotToolTipText.Text = text;
        }
    }

    internal string DescribeCameraPilotForAutomation()
    {
        return _cameraPilot is { IsActive: true }
            ? $"{_cameraPilot.Camera.Owner?.Name} {_surface?.ViewportRect.Width}x{_surface?.ViewportRect.Height}"
            : "<none>";
    }

    private bool IsBlockedByEditorModal()
    {
        var ownerWindow = _viewportHost?.SelfOrParentWindow;
        return ownerWindow != null && ownerWindow.Desktop.ActiveModalWindows.Count > 0;
    }

    /// <summary>
    /// True while the left button, pressed on an element of the editor outside this viewport (a dock splitter, a resize
    /// grip, a slider), is still held. The input router routes the pointer by position only, so without this check the
    /// drag that crosses the view would read as a camera gesture.
    /// </summary>
    private bool IsLeftPressHeldByAnotherElement()
    {
        var desktop = _viewportHost.SelfOrParentWindow?.Desktop;
        if (desktop == null)
        {
            return false;
        }

        var windows = desktop.Windows;
        for (int i = 0; i < windows.Count; i++)
        {
            if (IsLeftPressHeldByAnotherElement(windows[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsLeftPressHeldByAnotherElement(MGWindow window)
    {
        var pressedElement = window.PressedElement;
        if (pressedElement != null && !IsSelfOrDescendantOfViewportHost(pressedElement))
        {
            return true;
        }

        var nestedWindows = window.NestedWindows;
        for (int i = 0; i < nestedWindows.Count; i++)
        {
            if (IsLeftPressHeldByAnotherElement(nestedWindows[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsSelfOrDescendantOfViewportHost(MGElement element)
    {
        for (var current = element; current != null; current = current.Parent)
        {
            if (ReferenceEquals(current, _viewportHost))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPointerInputRoutedToView(ViewInputContext inputContext, ViewId viewId)
    {
        if (viewId.IsEmpty || inputContext.ViewId != viewId)
        {
            return false;
        }

        return inputContext.RoutingState.Reason is InputRoutingReason.Pointer
            or InputRoutingReason.Capture
            or InputRoutingReason.UIPointerCapture
            or InputRoutingReason.Modal;
    }

    /// <summary>True when <paramref name="component"/> is the first object the view holds selected.</summary>
    internal bool IsFirstSelected(EntityComponent component)
    {
        var selection = _gizmoController.Selection;
        return selection.Count > 0 && ReferenceEquals(selection[0], component);
    }

    /// <summary>A copy of the objects the view holds selected, the edited one first.</summary>
    internal IReadOnlyList<ITransformableObject> ViewSelection => [.. _gizmoController.Selection];

    /// <summary>Selects <paramref name="items"/> in the view again, without telling the editor selection.</summary>
    internal void RestoreViewSelection(IReadOnlyList<ITransformableObject> items) => _gizmoController.RestoreSelection(items);

    /// <summary>Adds to <paramref name="target"/> the entities of the objects the view holds selected.</summary>
    internal void FillSelectedEntities(HashSet<Entity> target) => _gizmoController.FillSelectedEntities(target);

    public void SetSelectedEntity(Entity entity)
    {
        _selectedEntity = entity;
        _selectedComponent = null;
        _selectedTransformable = entity?.RootComponent;
        SynchronizeHandleSelection();
        _gizmoController.SetSelectedTransformable(_selectedTransformable, TryGetSelectionWorld());
    }

    /// <summary>Shows the selection of the editor: <paramref name="entity"/>, or its <paramref name="component"/> when one is chosen.</summary>
    internal void ShowSelection(Entity entity, EntityComponent component)
    {
        // The component alone is given when there is one: choosing its entity first would choose the root, and drop the rest
        // of a selection that starts at the component.
        if (component != null)
        {
            SetSelectedComponent(component);
        }
        else
        {
            SetSelectedEntity(entity);
        }
    }

    public void SetSelectedComponent(EntityComponent component)
    {
        _selectedComponent = component;

        if (component == null)
        {
            _selectedTransformable = _selectedEntity?.RootComponent;
            SynchronizeHandleSelection();
            _gizmoController.SetSelectedTransformable(_selectedTransformable, TryGetSelectionWorld());
            return;
        }

        _selectedEntity = component.Owner;
        _selectedTransformable = component is SceneComponent sceneComponent
            ? sceneComponent
            : component.Owner?.RootComponent;

        SynchronizeHandleSelection();
        _gizmoController.SetSelectedTransformable(_selectedTransformable, TryGetSelectionWorld());
    }

    public void SetSelectedTransformable(ITransformableObject transformable)
    {
        _selectedTransformable = transformable;

        if (transformable is EntityComponent { Owner: { } owner })
        {
            _selectedEntity = owner;
        }

        SynchronizeHandleSelection();
        _gizmoController.SetSelectedTransformable(transformable, TryGetSelectionWorld());
    }

    // Before the gizmo, which keeps a handle only when it is still the selected one.
    private void SynchronizeHandleSelection() => _handles?.SetSelection(_selectedEntity, _selectedComponent);

    private void RefreshComponentHandles()
    {
        _handles?.Refresh(ViewportHandleRules.AreHandlesAvailable(
            isRequestedByView: ShowEditorOverlays && _renderView != null, _isPlayModeActive, HasWorldOverride, IsCameraPilotActive));
        _previewHandles?.Refresh(ViewportHandleRules.AreHandlesAvailable(
            isRequestedByView: _renderView != null, _isPlayModeActive, HasWorldOverride,
            IsCameraPilotActive || IsLookingThroughCamera, hasOwnSource: true));
    }

    private bool TryProjectToView(Vector3 worldPosition, out Vector2 screenPosition)
    {
        screenPosition = default;
        if (ActiveCamera is not { } camera || _surface == null)
        {
            return false;
        }

        var viewport = new Viewport(0, 0, _surface.ViewportRect.Width, _surface.ViewportRect.Height);
        Matrix view = camera.ViewMatrix;
        Matrix projection = camera.ProjectionMatrix;
        bool isVisible = ViewportHandlePicker.TryProject(viewport, in view, in projection, worldPosition, out Vector3 projected);
        screenPosition = new Vector2(projected.X, projected.Y);
        return isVisible;
    }

    private void SelectPreviewEntityRoot()
    {
        if (_renderWorldOverride == null)
        {
            return;
        }

        var entity = EditorPreviewViewRules.ResolveClickTarget(_renderWorldOverride.Entities, PreviewSubject);
        if (entity == null || ReferenceEquals(_selectedEntity, entity))
        {
            return;
        }

        _selectedEntity = entity;
        _selectedComponent = null;
        _selectedTransformable = entity.RootComponent;
        _gizmoController.SetSelectedTransformable(_selectedTransformable, _renderWorldOverride);
        SelectedEntityChanged?.Invoke(entity);
    }

    public bool HasWorldOverride => _renderWorldOverride != null;

    public void SetEnvironmentOverride(WorldEnvironmentSettings environmentSettings)
    {
        if (ReferenceEquals(_environmentOverride, environmentSettings))
        {
            return;
        }

        _environmentOverride = environmentSettings;

        if (_renderView != null)
        {
            _renderView.EnvironmentOverride = _environmentOverride;
            _renderView.Invalidate();
        }
    }

    public void SetWorldOverride(World world)
    {
        if (ReferenceEquals(_renderWorldOverride, world))
        {
            return;
        }

        StopCameraPilot();

        // A camera looked through belongs to the world it was found in: a new world drops it (the owner sets it again).
        SetLookThroughCamera(null);
        bool enteringPreview = _renderWorldOverride == null && world != null;
        bool leavingPreview = _renderWorldOverride != null && world == null;

        if (enteringPreview)
        {
            _savedPrimaryWorldCameraState = _cameraController.CaptureState();
        }

        _renderWorldOverride = world;

        if (_renderWorldOverride != null)
        {
            if (_selectedEntity != null)
            {
                _selectedEntity = null;
                _selectedComponent = null;
                _selectedTransformable = null;
                SynchronizeHandleSelection();
                SelectedEntityChanged?.Invoke(null);
            }

            _gizmoController.SetSelectedTransformable(null, _renderWorldOverride);
            _cameraController.SetState(
                UseFront2dCamera ? 0f : MathHelper.PiOver4,
                0f - (UseFront2dCamera ? 0f : MathHelper.Pi / 6f),
                4.2f,
                Vector3.Zero);
        }
        else if (leavingPreview && _savedPrimaryWorldCameraState.HasValue)
        {
            _cameraController.RestoreState(_savedPrimaryWorldCameraState.Value);
            _savedPrimaryWorldCameraState = null;
        }

        if (_camera != null)
        {
            _cameraController.ApplyTo(_cameraOrbit);
        }

        if (UsesCamera2d)
        {
            Ensure2dCameraCreated();
        }

        _gizmoController.ConstrainToXYPlane = UsesCamera2d;

        if (_renderView != null)
        {
            // Entering an override binds the perspective camera, releasing it gives the view back
            // to the camera of the current panel mode.
            var viewCamera = ActiveCamera;
            if (viewCamera != null)
            {
                _renderView.Camera = viewCamera;
            }
        }

        SynchronizeRenderViewWorld();
        _renderView?.Invalidate();
    }

    /// <summary>
    /// Replaces the preview world by another one and keeps the camera as the user left it: a world that is rebuilt from its
    /// asset (a seek or a stop of the cutscene preview) must not reset the view. When no preview world was shown yet there
    /// is no camera to keep, and this behaves like <see cref="SetWorldOverride"/>.
    /// </summary>
    /// <summary>
    /// True while the view of the override world is drawn through a camera of that world (see <see cref="SetLookThroughCamera"/>).
    /// </summary>
    public bool IsLookingThroughCamera => _lookThroughCamera != null;

    /// <summary>
    /// Draws the view of the override world through <paramref name="camera"/>, a camera of that world, instead of the editor
    /// camera; null gives the view back to the editor camera (ADR-0313). The camera is only read: it is neither moved nor
    /// resized, and the image keeps its aspect inside the panel, as in the camera pilot. Ignored without an override world.
    /// </summary>
    public void SetLookThroughCamera(CameraComponent camera)
    {
        if (!HasWorldOverride)
        {
            camera = null;
        }

        if (ReferenceEquals(_lookThroughCamera, camera))
        {
            return;
        }

        _lookThroughCamera = camera;
        if (_renderView != null)
        {
            CameraComponent viewCamera = camera ?? ActiveCamera;
            if (viewCamera != null)
            {
                _renderView.Camera = viewCamera;
            }

            _renderView.Invalidate();
        }

        if (_viewportImage != null)
        {
            _viewportImage.Stretch = camera != null ? Stretch.Uniform : Stretch.Fill;
        }

        ApplySurfaceSize();
    }

    internal void SetWorldOverrideKeepingCamera(World world)
    {
        if (!HasWorldOverride || world == null || ReferenceEquals(_renderWorldOverride, world))
        {
            SetWorldOverride(world);
            return;
        }

        var cameraState = _cameraController.CaptureState();
        SetWorldOverride(world);
        _cameraController.RestoreState(cameraState);
        if (_camera != null)
        {
            _cameraController.ApplyTo(_cameraOrbit);
        }

        _renderView?.Invalidate();
    }

    public void FocusEntity(Entity entity)
    {
        if (entity?.RootComponent == null || _camera == null || IsCameraPilotActive)
        {
            return;
        }

        FocusBounds(entity.GetBoundingBox());
    }

    public void FocusBounds(BoundingBox bounds)
    {
        // The view looks through a camera: framing moves neither the controller nor the camera (P6 d).
        if (_camera == null || IsCameraPilotActive)
        {
            return;
        }

        var focusTarget = (bounds.Min + bounds.Max) * 0.5f;

        if (UsesCamera2d)
        {
            _camera2dController.Focus(focusTarget);
            _camera2dController.ApplyTo(_camera2d);
            _renderView?.Invalidate();
            return;
        }

        if (UseFront2dCamera)
        {
            _front2dFocusedBounds = bounds;
            _front2d.Frame();
            ApplyFront2dFocus();
        }
        else
        {
            var diagonal = Vector3.Distance(bounds.Min, bounds.Max);
            var distance = Math.Max(5f, diagonal <= 0f ? 10f : diagonal * 1.5f);
            _cameraController.Focus(focusTarget, distance);
            _cameraController.ApplyTo(_cameraOrbit);
        }
    }

    private void UpdateFront2dNavigation(ViewInputContext inputContext, bool receivesInput, bool readsKeyboard)
    {
        if (!UseFront2dCamera || !_front2dFocusedBounds.HasValue)
        {
            return;
        }

        var result = _front2d.Update(inputContext.MouseState, inputContext.KeyboardState, receivesInput, readsKeyboard);
        if (result.PanStarted)
        {
            ActivateThisView(true);
        }

        if (result.Moved)
        {
            ApplyFront2dFocus();
        }

        if (result.PanEnded && inputContext.MouseState.RightButton == ButtonState.Released)
        {
            _releaseViewInputAction();
        }
    }

    private float ComputeFront2dFitPixelsPerWorldUnit(BoundingBox bounds)
    {
        float width = Math.Max(1f, bounds.Max.X - bounds.Min.X);
        float height = Math.Max(1f, bounds.Max.Y - bounds.Min.Y);
        float availableWidth = Math.Max(1f, _rtWidth - 48f);
        float availableHeight = Math.Max(1f, _rtHeight - 48f);
        float fitPixelsPerWidth = availableWidth / width;
        float fitPixelsPerHeight = availableHeight / height;
        return Math.Clamp(Math.Min(fitPixelsPerWidth, fitPixelsPerHeight), MinFront2dPixelsPerWorldUnit, MaxFront2dPixelsPerWorldUnit);
    }

    private void ApplyFront2dFocus()
    {
        if (!UseFront2dCamera || _camera == null || !_front2dFocusedBounds.HasValue)
        {
            return;
        }

        if (_front2d.PixelsPerWorldUnit <= 0f)
        {
            if (_rtWidth <= 16 || _rtHeight <= 16)
            {
                return;
            }

            _front2d.PixelsPerWorldUnit = ComputeFront2dFitPixelsPerWorldUnit(_front2dFocusedBounds.Value);
        }

        BoundingBox bounds = _front2dFocusedBounds.Value;
        float verticalHalfFov = Math.Max(0.01f, _camera.FieldOfView * 0.5f);
        float halfDepth = Math.Max(0f, (bounds.Max.Z - bounds.Min.Z) * 0.5f);
        float distance = (_rtHeight * 0.5f) / (_front2d.PixelsPerWorldUnit * MathF.Tan(verticalHalfFov));
        distance = Math.Clamp(distance + halfDepth + 8f, 0.5f, 1000f);

        Vector3 focusTarget = (bounds.Min + bounds.Max) * 0.5f + new Vector3(_front2d.Offset, 0f);
        _cameraController.SetState(0f, 0f, distance, focusTarget);
        _cameraController.ApplyTo(_cameraOrbit);
        _renderView?.Invalidate();
    }

    private void OnViewportScrolled(object sender, BaseMouseScrolledEventArgs e)
    {
        if (!UseFront2dCamera || e.ScrollWheelDelta == 0 || !IsAttachedToWindow(_viewportHost) || !_front2dFocusedBounds.HasValue)
        {
            return;
        }

        Rectangle bounds = !_viewportHost.ActualLayoutBounds.IsEmpty ? _viewportHost.ActualLayoutBounds : _viewportHost.LayoutBounds;
        if (!bounds.Contains(e.Position))
        {
            return;
        }

        ActivateThisView(captureInput: false);
        if (_front2d.PixelsPerWorldUnit <= 0f)
        {
            _front2d.PixelsPerWorldUnit = ComputeFront2dFitPixelsPerWorldUnit(_front2dFocusedBounds.Value);
        }

        float wheelSteps = e.ScrollWheelDelta / 120.0f;
        _front2d.PixelsPerWorldUnit = MathHelper.Clamp(
            _front2d.PixelsPerWorldUnit * MathF.Pow(1.1f, wheelSteps),
            MinFront2dPixelsPerWorldUnit,
            MaxFront2dPixelsPerWorldUnit);

        ApplyFront2dFocus();
        e.SetHandledBy(_viewportHost ?? sender as IMouseHandlerHost);
    }

    /// <summary>True for a view that edits static models: a material dropped on a part is given to it (the world view and
    /// the view of an entity asset). Set before <see cref="CreateContent"/>.</summary>
    public bool AcceptsMaterialDrop { get; set; }

    private void OnViewportDragEnter(object sender, DragEnterEventArgs e)
    {
        _draggedItems = null;
        ViewportDropKind kind = UpdateDropHover(e.Data.GetData<List<ContentItem>>(), e.Position);
        if (IsDropAllowed(kind))
        {
            _viewportHost.OverlayBrush = DropHighlightBrush;
        }
    }

    private void OnViewportDragOver(object sender, DragOverEventArgs e)
    {
        ViewportDropKind kind = UpdateDropHover(e.Data.GetData<List<ContentItem>>(), e.Position);
        bool canDrop = IsDropAllowed(kind);
        e.Data.DropEffect = canDrop ? DragDropEffect.Copy : DragDropEffect.None;
        _viewportHost.OverlayBrush = canDrop ? DropHighlightBrush : null;
    }

    private void OnViewportDragLeave(object sender, DragLeaveEventArgs e)
    {
        _viewportHost.OverlayBrush = null;
        EndDropHover();
    }

    private void OnViewportDrop(object sender, DropEventArgs e)
    {
        _viewportHost.OverlayBrush = null;
        var draggedItems = e.Data.GetData<List<ContentItem>>();
        ViewportDropKind kind = UpdateDropHover(draggedItems, e.Position);
        if (kind == ViewportDropKind.Place)
        {
            DropAssets(draggedItems, e.Position);
        }
        else if (kind == ViewportDropKind.Material && _materialDrop.IsAccepted)
        {
            ApplySurfaceDrop();
        }

        EndDropHover();
    }

    private void ApplySurfaceDrop()
    {
        if (_dragTexture == null)
        {
            _materialDrop.Apply(GetDropHistoryContext(), _dragMaterialId, ApplySelection, CaptureSelection());
            return;
        }

        try
        {
            _materialDrop.ApplyTexture(GetDropHistoryContext(), _dragTexture, ApplySelection, CaptureSelection(),
                HasUnsavedChanges);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            DropFailed?.Invoke(exception.Message);
        }
    }

    // What is selected now, as an action that selects it again.
    internal Action CaptureSelection()
        => ViewportSelectionSnapshot.Capture(_selectedEntity, _selectedComponent, _gizmoController.Selection,
            ApplySelection, RestoreSelectedComponent, RestoreGizmoSelection);

    private void RestoreGizmoSelection(IReadOnlyList<ITransformableObject> items)
    {
        _gizmoController.RestoreSelection(items);
        _restoredSelection = items;
    }

    /// <summary>
    /// Selects again the several items the undo of a drop restored, once: the refresh of the views after a history command
    /// leaves one item in the gizmo.
    /// </summary>
    public void ApplyRestoredSelection()
    {
        if (_restoredSelection != null)
        {
            _gizmoController.RestoreSelection(_restoredSelection);
            _restoredSelection = null;
        }
    }

    private void RestoreSelectedComponent(EntityComponent component)
    {
        SetSelectedComponent(component);
        SelectedComponentRestored?.Invoke(component);
    }

    /// <summary>Raised when the undo of a drop selects a component again, for the views that hold the selection.</summary>
    public event Action<EntityComponent> SelectedComponentRestored;

    /// <summary>True for an asset the editor holds with changes not saved yet: a texture drop does not reuse it.</summary>
    public Func<Guid, bool> HasUnsavedChanges { get; set; }

    /// <summary>Raised with the reason when an accepted drop cannot write what it needs; nothing has changed then.</summary>
    public event Action<string> DropFailed;

    private bool IsDropAllowed(ViewportDropKind kind)
        => kind == ViewportDropKind.Place || (kind == ViewportDropKind.Material && _materialDrop.IsAccepted);

    private EditorHistoryContext GetDropHistoryContext()
        => HasWorldOverride ? GizmoHistoryContext : new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    // What a drop at this point would do; shows the target or the reason it is refused.
    private ViewportDropKind UpdateDropHover(IReadOnlyList<ContentItem> draggedItems, Point screenPosition)
    {
        if (!ReferenceEquals(draggedItems, _draggedItems))
        {
            ReadDraggedItems(draggedItems);
        }

        World world = HasWorldOverride ? _renderWorldOverride : _editorRuntime.GameManager.CurrentWorld;
        ViewportDropKind kind = world == null
            ? ViewportDropKind.None
            : ViewportMaterialDrop.ResolveKind(_dragHasPlaceable, _dragMaterialCount, HasWorldOverride, AcceptsMaterialDrop,
                _isPlayModeActive || EditorHistoryService.Current.IsSuspended);

        switch (kind)
        {
            case ViewportDropKind.RefusedPlaying:
                _materialDrop.Refuse(ViewportMaterialDrop.PlayingReason);
                break;
            case ViewportDropKind.Material when TryGetDropRay(screenPosition, out Ray ray):
                _materialDrop.Update(world, in ray, _showHiddenEntities, _dragMaterialCount);
                break;
            default:
                _materialDrop.Clear();
                break;
        }

        ShowDropTargetText(_materialDrop.Text);
        return kind;
    }

    // Read once per drag: the items do not change while they are dragged.
    private void ReadDraggedItems(IReadOnlyList<ContentItem> draggedItems)
    {
        _draggedItems = draggedItems;
        _dragHasPlaceable = false;
        _dragMaterialCount = 0;
        _dragMaterialId = Guid.Empty;
        _dragTexture = null;
        if (draggedItems == null || !AssetCatalog.IsLoaded)
        {
            return;
        }

        for (int index = 0; index < draggedItems.Count; index++)
        {
            ContentItem item = draggedItems[index];
            if (TryResolveDroppableAsset(item, out _))
            {
                _dragHasPlaceable = true;
            }
            else if (!item.IsDirectory
                && string.Equals(item.Extension, Constants.FileNameExtensions.Material, StringComparison.OrdinalIgnoreCase)
                && TryResolveCatalogAsset(item, out AssetInfo material))
            {
                _dragMaterialCount++;
                _dragMaterialId = material.Id;
            }
            else if (!item.IsDirectory
                && string.Equals(item.Extension, Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase)
                && TryResolveCatalogAsset(item, out AssetInfo texture))
            {
                // Counted with the materials: one surface is dropped at a time.
                _dragMaterialCount++;
                _dragTexture = texture;
            }
        }
    }

    private void EndDropHover()
    {
        _draggedItems = null;
        _materialDrop.Clear();
        ShowDropTargetText(string.Empty);
    }

    /// <summary>
    /// The point of a preview under a ray of its view, where <paramref name="standing"/> would stand (ADR-0638). A front 2D view
    /// has no ground: the point is in the plane of <paramref name="depth"/>. Else the surface under the ray, or the grid across
    /// the vertical axis of the world, and the entity on it by the bottom of its box; false when the ray meets neither in reach.
    /// </summary>
    internal bool TryPickGround(in Ray ray, float depth, Entity standing, out Vector3 point)
    {
        point = default;
        if (_renderWorldOverride is not { } world || ActiveCamera is not { } camera)
        {
            return false;
        }

        var axis = ViewportUpAxisResolver.Resolve(world.SpacePolicyName, GameSettings.PhysicsEngineSettings.SpacePolicy, out _);
        Vector3 up = axis == ViewportUpAxis.Z ? Vector3.UnitZ : Vector3.UnitY;
        float? surface = ViewportEntityPicker.NearestSurfaceDistance(
            world, in ray, false, Matrix.Invert(camera.ViewMatrix),
            MovesParallaxLayers ? RenderFrameFactory.From(camera, _surface.ViewportRect) : null, standing);
        Vector3 origin = Vector3.Zero;
        BoundingBox? bounds = null;
        if (standing?.RootComponent is { } root && EditorDrawnBounds.TryGetSolidBounds(standing, out BoundingBox drawn))
        {
            origin = root.WorldMatrixWithScale.Translation;
            bounds = drawn;
        }

        Vector3 target = _cameraOrbit?.Target ?? _cameraController.Target;
        return EditorDropPlacement.OnGround(
            in ray, UseFront2dCamera, depth, surface, up, Vector3.Distance(ray.Position, target), origin, bounds, out point);
    }

    private bool TryGetDropRay(Point screenPosition, out Ray ray)
    {
        ray = default;
        Rectangle bounds = GetViewportScreenBounds();
        if (ActiveCamera is not { } camera || _surface == null || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return false;
        }

        var viewport = new Viewport(0, 0, _surface.ViewportRect.Width, _surface.ViewportRect.Height);
        var position = new Vector2(
            (screenPosition.X - bounds.X) * (viewport.Width / (float)bounds.Width),
            (screenPosition.Y - bounds.Y) * (viewport.Height / (float)bounds.Height));
        ray = RayHelper.CalculateRayFromScreenCoordinate(position, camera.ProjectionMatrix, camera.ViewMatrix, viewport);
        return true;
    }

    private void ShowDropTargetText(string text)
    {
        // The same text at each move of the pointer: escaping it again would allocate.
        if (_viewportOverlay == null || ReferenceEquals(text, _shownDropText))
        {
            return;
        }

        _shownDropText = text;
        if (string.IsNullOrEmpty(text))
        {
            if (_dropTargetLabel != null)
            {
                _dropTargetLabel.Visibility = Visibility.Collapsed;
            }

            return;
        }

        if (_dropTargetLabel == null)
        {
            _dropTargetLabel = new MGTextBlock(_window, string.Empty, Color.White, 11, false)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
            };
            _viewportOverlay.TryAddChild(_dropTargetLabel, new Thickness(8));
        }

        // The text block reads markup and the text names an entity.
        string escaped = FTTokenizer.EscapeMarkdown(text);
        if (_dropTargetLabel.Text != escaped)
        {
            _dropTargetLabel.Text = escaped;
        }

        _dropTargetLabel.Visibility = Visibility.Visible;
    }

    private void OnViewportBoundsChanged(object sender, EventArgs<Rectangle> e)
    {
        var newBounds = e.NewValue;
        var width = Math.Max(16, newBounds.Width);
        var height = Math.Max(16, newBounds.Height);

        if (width == _rtWidth && height == _rtHeight)
        {
            return;
        }

        _rtWidth = width;
        _rtHeight = height;

        _renderViewHost?.NotifyResized(width, height);

        ApplySurfaceSize();
        _camera?.OnScreenResized(width, height);
        _camera2d?.OnScreenResized(width, height);
        if (_isPlayModeActive)
        {
            // The cameras of the game follow the size of the view, as they follow the window with the launcher.
            _renderView?.World?.OnScreenResized(width, height);
        }

        if (UseFront2dCamera)
        {
            ApplyFront2dFocus();
        }

        RefreshTextureBinding();
    }

    private void DropAssets(IReadOnlyList<ContentItem> draggedItems, Point screenPosition)
    {
        var world = _editorRuntime.GameManager.CurrentWorld;
        if (world == null || draggedItems == null || draggedItems.Count == 0)
        {
            return;
        }

        if (_selectedEntity != null && TryResolveSingleParticleAsset(draggedItems, out var selectedParticleAssetInfo))
        {
            DropParticleAssetOnEntity(_selectedEntity, selectedParticleAssetInfo);
            return;
        }

        var createdEntities = new List<Entity>();
        // Read before anything enters the world, so that several files do not stack on each other.
        _dropPoint = GetDropPoint(world, screenPosition);

        for (int index = 0; index < draggedItems.Count; index++)
        {
            if (!TryResolveDroppableAsset(draggedItems[index], out var assetInfo))
            {
                continue;
            }

            var entity = CreateEntityForDroppedAsset(draggedItems[index], assetInfo, createdEntities.Count);
            createdEntities.Add(entity);
        }

        if (createdEntities.Count == 0)
        {
            return;
        }

        var previousSelection = _selectedEntity;
        var lastCreatedEntity = createdEntities[^1];
        string description = createdEntities.Count == 1
            ? "Drop Asset Entity"
            : $"Drop {createdEntities.Count} Asset Entities";

        // The first entry keeps the flags of the asset (is_visible false stays hidden); redo gives back the ones the
        // entities had when undo removed them (ADR-0252).
        var placements = new EntityWorldPlacement[createdEntities.Count];
        for (int index = 0; index < placements.Length; index++)
        {
            placements[index] = new EntityWorldPlacement(createdEntities[index], null);
        }

        // Their size is known once they are in the world; redo finds them where the first entry left them.
        bool stands = _dropRests;
        Vector3 up = _dropUp;
        bool spreads = _is2dViewMode;

        ExecuteWorldCommand(
            description,
            () =>
            {
                for (int index = 0; index < placements.Length; index++)
                {
                    placements[index].Enter(world);
                    if (stands)
                    {
                        StandOnDropPoint(createdEntities[index], up);
                    }
                }

                stands = false;
                if (spreads)
                {
                    PlaceInRow(createdEntities);
                    spreads = false;
                }

                ApplySelection(lastCreatedEntity);
            },
            () =>
            {
                for (int index = placements.Length - 1; index >= 0; index--)
                {
                    placements[index].Leave(world);
                }

                ApplySelection(previousSelection);
            });
    }

    private bool TryResolveDroppableAsset(ContentItem item, out AssetInfo assetInfo)
    {
        assetInfo = null!;

        return !item.IsDirectory && IsSupportedDropExtension(item.Extension) && TryResolveCatalogAsset(item, out assetInfo);
    }

    private bool TryResolveCatalogAsset(ContentItem item, out AssetInfo assetInfo)
    {
        assetInfo = null!;

        if (!TryGetProjectRelativePath(item.FullPath, out var relativePath))
        {
            return false;
        }

        assetInfo = AssetCatalog.GetByFileName(relativePath)
            ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        if (assetInfo == null && relativePath.StartsWith("Content\\", StringComparison.OrdinalIgnoreCase))
        {
            string trimmedRelativePath = relativePath.Substring("Content\\".Length);
            assetInfo = AssetCatalog.GetByFileName(trimmedRelativePath)
                ?? AssetCatalog.GetByFileName(trimmedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        if (assetInfo == null)
        {
            string normalizedRelativePath = NormalizeAssetPath(relativePath);
            foreach (var candidate in AssetCatalog.AssetInfos)
            {
                if (string.Equals(NormalizeAssetPath(candidate.FileName), normalizedRelativePath, StringComparison.OrdinalIgnoreCase))
                {
                    assetInfo = candidate;
                    break;
                }
            }
        }

        return assetInfo != null;
    }

    private static bool IsSupportedDropExtension(string extension)
    {
        return string.Equals(extension, Constants.FileNameExtensions.StaticModel, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, Constants.FileNameExtensions.Entity, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeAssetPath(string path)
    {
        return path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
    }

    private bool TryGetProjectRelativePath(string fullPath, out string relativePath)
    {
        relativePath = string.Empty;

        string projectPath = EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            return false;
        }

        string normalizedProjectPath = Path.GetFullPath(projectPath);
        string normalizedFullPath = Path.GetFullPath(fullPath);
        string projectRootWithSeparator = normalizedProjectPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!normalizedFullPath.StartsWith(projectRootWithSeparator, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedFullPath, normalizedProjectPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        relativePath = Path.GetRelativePath(normalizedProjectPath, normalizedFullPath);
        return !string.IsNullOrWhiteSpace(relativePath);
    }

    private Entity CreateStaticModelEntity(AssetInfo assetInfo, int dropIndex)
    {
        Vector3 spawnPosition = GetDropSpawnPosition(dropIndex);
        var entity = new Entity
        {
            Name = Path.GetFileNameWithoutExtension(assetInfo.FileName),
        };

        var staticModelComponent = new StaticModelComponent
        {
            StaticModelAssetId = assetInfo.Id,
            Position = spawnPosition,
        };

        staticModelComponent.Name = EditorComponentNames.CreateUniqueName(entity, staticModelComponent);
        entity.RootComponent = staticModelComponent;
        return entity;
    }

    private Entity CreateEntityForDroppedAsset(ContentItem item, AssetInfo assetInfo, int dropIndex)
    {
        if (string.Equals(item.Extension, Constants.FileNameExtensions.Entity, StringComparison.OrdinalIgnoreCase))
        {
            return CreateEntityAssetEntity(assetInfo, dropIndex);
        }

        if (string.Equals(item.Extension, Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase))
        {
            return CreateParticleEntity(assetInfo, dropIndex);
        }

        return CreateStaticModelEntity(assetInfo, dropIndex);
    }

    private Entity CreateParticleEntity(AssetInfo assetInfo, int dropIndex)
    {
        Vector3 spawnPosition = GetDropSpawnPosition(dropIndex);
        var entity = new Entity
        {
            Name = Path.GetFileNameWithoutExtension(assetInfo.FileName),
        };

        entity.RootComponent = EditorParticleSystemComponentService.CreateParticleComponent(assetInfo.Id, spawnPosition);
        return entity;
    }

    private bool TryResolveSingleParticleAsset(IReadOnlyList<ContentItem> draggedItems, out AssetInfo assetInfo)
    {
        assetInfo = null!;
        if (draggedItems.Count != 1)
        {
            return false;
        }

        ContentItem item = draggedItems[0];
        return string.Equals(item.Extension, Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase)
               && TryResolveDroppableAsset(item, out assetInfo);
    }

    private void DropParticleAssetOnEntity(Entity entity, AssetInfo assetInfo)
    {
        var existingComponent = entity.GetComponent<ParticleSystemComponent>();
        var previousSelection = _selectedEntity;

        if (existingComponent != null)
        {
            Guid previousAssetId = existingComponent.ParticleEffectAssetId;
            ExecuteWorldCommand(
                "Update Particle System Component",
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existingComponent, assetInfo.Id);
                    ApplySelection(entity);
                },
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existingComponent, previousAssetId);
                    ApplySelection(previousSelection);
                });
            return;
        }

        var component = EditorParticleSystemComponentService.CreateParticleComponent(assetInfo.Id, Vector3.Zero);
        var attachment = EditorParticleSystemComponentService.CreateAttachment(entity);
        ExecuteWorldCommand(
            "Add Particle System Component",
            () =>
            {
                EditorParticleSystemComponentService.AttachComponent(entity, component, attachment);
                ApplySelection(entity);
            },
            () =>
            {
                EditorParticleSystemComponentService.DetachComponent(entity, component, attachment);
                ApplySelection(previousSelection);
            });
    }

    private Entity CreateEntityAssetEntity(AssetInfo assetInfo, int dropIndex)
    {
        var entityReference = EntityReference.CreateFromAssetInfo(assetInfo, _editorRuntime.AssetContentManager);
        var entity = entityReference.Entity;
        Vector3 spawnPosition = GetDropSpawnPosition(dropIndex);

        entity.Name = string.IsNullOrWhiteSpace(entity.Name)
            ? Path.GetFileNameWithoutExtension(assetInfo.FileName)
            : entity.Name;

        if (entity.RootComponent != null)
        {
            entity.RootComponent.Position = spawnPosition;
        }

        return entity;
    }

    private void ExecuteWorldCommand(string description, Action execute, Action undo)
    {
        EditorHistoryService.Current.Execute(
            new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport),
            new EditorDelegateCommand(description, execute, undo));
    }

    private void DeleteEntities(IReadOnlyList<Entity> entities)
    {
        var world = _renderView?.World ?? _editorRuntime.GameManager.CurrentWorld;
        if (world == null || entities.Count == 0)
        {
            return;
        }

        var context = new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);
        if (!DeleteEntities(context, world, entities, ApplySelection, CaptureSelection()))
        {
            new EditorMessageBoxes(_window.Desktop).ShowMessage("Entity hierarchy", "Cannot change a referenced hierarchy. Edit the source entity asset instead.");
        }
    }

    /// <param name="restoreSelection">Selects again what was selected before, for the undo of a deletion of several entities.</param>
    internal static bool DeleteEntities(EditorHistoryContext context, World world, IReadOnlyList<Entity> entities, Action<Entity> select = null,
        Action restoreSelection = null)
    {
        var deletions = new List<EntityWorldPlacement>(entities.Count);
        for (int index = 0; index < entities.Count; index++)
        {
            var entity = entities[index];
            deletions.Add(new EntityWorldPlacement(entity, entity.Parent));
        }

        if (!CanDeleteEntities(world, deletions))
        {
            return false;
        }

        Entity nextSelection = deletions.Count == 1 ? deletions[0].Parent : null;
        string description = deletions.Count == 1 ? "Delete Entity" : $"Delete {deletions.Count} Entities";

        EditorHistoryService.Current.Execute(context, new EditorDelegateCommand(
            description,
            () =>
            {
                if (!CanDeleteEntities(world, deletions)) return;
                for (int index = 0; index < deletions.Count; index++)
                {
                    deletions[index].Leave(world);
                }

                select?.Invoke(nextSelection);
            },
            () =>
            {
                if (!CanDeleteEntities(world, deletions)) return;
                // The reverse of the order they left, so that each one finds its place back.
                for (int index = deletions.Count - 1; index >= 0; index--)
                {
                    deletions[index].Enter(world);
                }

                if (deletions.Count > 1 && restoreSelection != null)
                {
                    restoreSelection();
                }
                else
                {
                    select?.Invoke(deletions.Count == 1 ? deletions[0].Entity : null);
                }
            }));
        return true;
    }

    private static bool CanDeleteEntities(World world, IReadOnlyList<EntityWorldPlacement> deletions)
    {
        foreach (var deletion in deletions)
        {
            if (EditorWorldEditingService.GetReferencedBranchAssetId(world, deletion.Parent) != null ||
                EditorWorldEditingService.GetReferencedBranchAssetId(world, deletion.Entity.Parent) != null)
            {
                Logs.WriteWarning("[Editor] Cannot change a referenced hierarchy. Edit the source entity asset instead.");
                return false;
            }
        }

        return true;
    }

    private void ApplySelection(Entity entity)
    {
        _selectedEntity = entity;
        _gizmoController.SetSelectedEntity(entity);
        SelectedEntityChanged?.Invoke(entity);
    }

    // The entity was created with its origin on the point: it is moved so that what it draws stands there (ADR-0614).
    private static void StandOnDropPoint(Entity entity, Vector3 up)
    {
        if (entity.RootComponent is { } root && EditorDrawnBounds.TryGetSolidBounds(entity, out BoundingBox bounds))
        {
            root.Position = EditorDropPlacement.Standing(root.Position, in bounds, up);
        }
    }

    private static void PlaceInRow(List<Entity> entities)
    {
        float? right = null;
        for (int index = 0; index < entities.Count; index++)
        {
            var entity = entities[index];
            if (entity.RootComponent is { } root)
            {
                BoundingBox? drawn = EditorDrawnBounds.TryGetSolidBounds(entity, out BoundingBox bounds) ? bounds : null;
                root.Position = EditorDropPlacement.InRow(root.Position, drawn, ref right);
            }
        }
    }

    // Under the pointer (ADR-0606); the target of the view when the view gives no ray.
    private Vector3 GetDropPoint(World world, Point screenPosition)
    {
        Vector3 target = _is2dViewMode
            ? _camera2dController.Target
            : _cameraOrbit?.Target ?? _cameraController.Target;
        _dropRests = false;
        if (!TryGetDropRay(screenPosition, out Ray ray))
        {
            return target;
        }

        if (_is2dViewMode)
        {
            return EditorDropPlacement.InPlane(in ray, target.Z);
        }

        float? surface = ViewportEntityPicker.NearestSurfaceDistance(
            world, in ray, _showHiddenEntities, Matrix.Invert(ActiveCamera.ViewMatrix),
            MovesParallaxLayers ? RenderFrameFactory.From(ActiveCamera, _surface.ViewportRect) : null);
        Vector3 up = _cameraController.UpAxis == ViewportUpAxis.Z ? Vector3.UnitZ : Vector3.UnitY;
        _dropUp = up;
        return EditorDropPlacement.InSpace(in ray, surface, up, Vector3.Distance(ray.Position, target), out _dropRests);
    }

    private Vector3 GetDropSpawnPosition(int dropIndex)
    {
        Vector3 basePosition = _dropPoint;
        if (_is2dViewMode)
        {
            // The row of a 2D view is made once the sizes are known.
            return basePosition;
        }

        Vector3 right = _cameraOrbit?.Right ?? Vector3.Right;

        if (right.LengthSquared() <= 0.0001f)
        {
            right = Vector3.Right;
        }
        else
        {
            right.Normalize();
        }

        return basePosition + right * (dropIndex * 2.5f);
    }

    /// <summary>
    /// Sets the overlay drawn after the UI of the render view of this viewport, or removes it with null. It is registered at
    /// once when the render view exists, otherwise when it is created, and removed when the panel is disposed. The panel
    /// does not own the overlay: the caller disposes it.
    /// </summary>
    internal void SetPostUiOverlay(IPostUIOverlay overlay)
    {
        if (ReferenceEquals(_postUiOverlay, overlay))
        {
            return;
        }

        if (_postUiOverlay != null)
        {
            _renderView?.UnregisterPostUIOverlay(_postUiOverlay);
        }

        _postUiOverlay = overlay;
        if (overlay != null)
        {
            _renderView?.RegisterPostUIOverlay(overlay);
        }
    }

    /// <summary>
    /// Sets the MGUI layer drawn over the image of the view, in screen coordinates, or removes it with null. The draw receives the
    /// draw context, the bounds of the view on screen and the opacity. A document uses it for what the world cannot draw (the
    /// collision shapes and the hotspot of a sprite). The view subscribes to the draw of its host only while a layer is set,
    /// so the other views pay nothing; the panel does not own the delegate.
    /// </summary>
    internal void SetUiOverlay(Action<MGUI.Shared.Rendering.IUIDrawContext, Rectangle, float> draw)
    {
        _uiOverlayDraw = draw;
        UpdateUiOverlaySubscription();
    }

    /// <summary>
    /// The state of the front 2D camera that maps the world to the view: the world point at the centre of the view and the number
    /// of pixels of the view per world unit in the plane of that point (the zoom). False, with default values, when the view does
    /// not use the front 2D camera or its camera does not exist yet. Read it each frame: the zoom and the pan change it.
    /// </summary>
    internal bool TryGetFront2dView(out Vector2 centerWorld, out float pixelsPerWorldUnit)
    {
        centerWorld = Vector2.Zero;
        pixelsPerWorldUnit = 0f;
        if (!UseFront2dCamera || UsesCamera2d || _camera == null)
        {
            return false;
        }

        float verticalHalfFov = Math.Max(0.01f, _camera.FieldOfView * 0.5f);
        float distance = _cameraController.Distance;
        if (distance <= 0f || _rtHeight <= 0)
        {
            return false;
        }

        Vector3 target = _cameraController.Target;
        centerWorld = new Vector2(target.X, target.Y);
        pixelsPerWorldUnit = (_rtHeight * 0.5f) / (distance * MathF.Tan(verticalHalfFov));
        return true;
    }

    private void UpdateUiOverlaySubscription()
    {
        if (_viewportHost == null)
        {
            return;
        }

        bool wanted = _uiOverlayDraw != null;
        if (wanted == _uiOverlaySubscribed)
        {
            return;
        }

        if (wanted)
        {
            _viewportHost.OnEndingDraw += OnViewportEndingDraw;
        }
        else
        {
            _viewportHost.OnEndingDraw -= OnViewportEndingDraw;
        }

        _uiOverlaySubscribed = wanted;
    }

    private void OnViewportEndingDraw(object sender, MGElement.MGElementDrawEventArgs e)
    {
        Rectangle bounds = !_viewportHost.ActualLayoutBounds.IsEmpty ? _viewportHost.ActualLayoutBounds : _viewportHost.LayoutBounds;
        if (_uiOverlayDraw == null || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        _uiOverlayDraw(e.DA.Context, bounds, e.DA.Opacity);
    }

    private void EnsureRenderViewCreated()
    {
        if (_renderView != null)
        {
            return;
        }

        var world = GetRenderWorld();
        SynchronizeUpAxis(world);

        _cameraEntity = _cameraController.CreateCameraEntity("EditorViewportCamera", world, out _camera, out _cameraOrbit);
        _camera.OnScreenResized(_rtWidth, _rtHeight);
        _cameraPilot = new EditorCameraPilotSession(_cameraController, _cameraOrbit, _camera);

        _surface = new RenderTargetSurface(
            _graphicsDevice,
            _rtWidth,
            _rtHeight,
            renderTargetPool: _editorRuntime.RenderTargetPool);

        var viewId = _editorRuntime.GameManager.ViewManager.CreateView(new ViewDefinition
        {
            Name = "World Viewport",
            World = world,
            Camera = _camera,
            Surface = _surface,
            ClearColor = Color.DimGray,
            EnvironmentOverride = _environmentOverride,
            UpdateMode = ViewUpdateMode.RealTime,
        });

        if (!_editorRuntime.GameManager.ViewManager.TryGetView(viewId, out var renderView))
        {
            throw new InvalidOperationException("The world viewport could not create its render view.");
        }

        _renderView = renderView;
        if (_postUiOverlay != null)
        {
            _renderView.RegisterPostUIOverlay(_postUiOverlay);
        }

        if (UsesCamera2d)
        {
            Ensure2dCameraCreated();
            _renderView.Camera = _camera2d;
        }

        // Only report real bounds when the element is in the visual tree (active dock tab).
        // When the viewport is a background tab, SetParent(null) detaches it but LayoutBounds
        // retains its last value → ScreenToView would incorrectly route input to this view.
        _renderViewHost = new MguiViewportViewHost(renderView.Id, GetViewportScreenBounds, GetSurfaceSize);
        _renderView.Host = _renderViewHost;
        AttachWorld(world);
        if (ShowEditorOverlays)
        {
            EnsureEditorOverlays(world);
        }
        else
        {
            // A view without the editor overlays keeps its pipeline: its joints are drawn after its interface (ADR-0381 D2).
            _jointWireOverlayRenderer ??= new EditorJointWireOverlayRenderer(_editorRuntime.Content);
            _jointPostUiOverlay ??= new JointPostUiOverlay(this);
            _renderView.RegisterPostUIOverlay(_jointPostUiOverlay);

            // The handles of a preview (ADR-0638) are drawn the same way, last, so that nothing hides them.
            if (_previewHandles != null)
            {
                _renderView.RegisterPostUIOverlay(new HandlePostUiOverlay(this));
            }
        }

        EnsureEditorGizmo(world);
        _gizmoController.SetSelectedTransformable(_selectedTransformable, world);
    }

    private void RegisterViewportInput()
    {
        if (_renderView == null)
        {
            return;
        }

        _editorRuntime.InputComponent.InputRouter?.RegisterViewInput(_renderView.Id, _windowInputSource);
    }

    private Rectangle GetViewportScreenBounds()
    {
        if (_viewportHost == null || !IsAttachedToWindow(_viewportHost))
        {
            return Rectangle.Empty;
        }

        return _viewportHost.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, _viewportHost.LayoutBounds);
    }

    private static bool IsAttachedToWindow(MGElement element)
    {
        MGElement current = element;
        while (current.Parent != null)
        {
            current = current.Parent;
        }

        return ReferenceEquals(current, current.SelfOrParentWindow);
    }

    private void ActivateThisView(bool captureInput)
    {
        if (_renderView == null)
        {
            return;
        }

        _editorRuntime.GameManager.ViewManager.SetActive(_renderView);
        _editorRuntime.InputComponent.InputRouter?.SetKeyboardFocus(_renderView.Id);
        _viewportHost?.Focus(KeyboardFocusSource.Pointer);

        if (captureInput)
        {
            _editorRuntime.GameManager.ViewManager.CaptureInput(_renderView);
        }
    }

    private MGElement BuildGizmoToolbar()
    {
        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(6, 4, 6, 4),
        };

        _translateToggleButton = CreateGizmoToggleButton(EditorIcons.Move, "Move", isChecked =>
        {
            if (isChecked)
            {
                _gizmoController.ActiveMode = GizmoMode.Translate;
            }
            else
            {
                SynchronizeGizmoToolbarState();
            }
        });
        _rotateToggleButton = CreateGizmoToggleButton(EditorIcons.Rotate, "Rotate", isChecked =>
        {
            if (isChecked)
            {
                _gizmoController.ActiveMode = GizmoMode.Rotate;
            }
            else
            {
                SynchronizeGizmoToolbarState();
            }
        });
        _scaleToggleButton = CreateGizmoToggleButton(EditorIcons.Scale, "Scale", isChecked =>
        {
            if (isChecked)
            {
                _gizmoController.ActiveMode = GizmoMode.NonUniformScale;
            }
            else
            {
                SynchronizeGizmoToolbarState();
            }
        });
        _playToggleButton = CreateGizmoToggleButton(EditorIcons.Play, "Play", isChecked =>
        {
            if (isChecked)
            {
                PlayRequested?.Invoke();
            }
            else
            {
                StopRequested?.Invoke();
            }
        });
        _pauseToggleButton = CreateGizmoToggleButton(EditorIcons.Pause, "Pause", _ =>
        {
            PauseToggleRequested?.Invoke();
        });
        _stepButton = CreateStepButton();

        _worldSpaceToggleButton = CreateGizmoToggleButton(EditorIcons.Globe, "World", isChecked =>
        {
            if (isChecked)
            {
                _gizmoController.ActiveSpace = TransformSpace.World;
            }
            else
            {
                SynchronizeGizmoToolbarState();
            }
        });
        _localSpaceToggleButton = CreateGizmoToggleButton(EditorIcons.Cuboid, "Local", isChecked =>
        {
            if (isChecked)
            {
                _gizmoController.ActiveSpace = TransformSpace.Local;
            }
            else
            {
                SynchronizeGizmoToolbarState();
            }
        });

        toolbar.TryAddChild(_translateToggleButton);
        toolbar.TryAddChild(_rotateToggleButton);
        toolbar.TryAddChild(_scaleToggleButton);
        toolbar.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 2, 4, 2),
        });
        _view2dToggleButton = CreateGizmoToggleButton(null, "2D", isChecked => SetViewMode(isChecked));

        toolbar.TryAddChild(_worldSpaceToggleButton);
        toolbar.TryAddChild(_localSpaceToggleButton);
        // The settings of the gizmo have a row of their own, so that the tools and the Play controls stay visible (ADR-0599).
        var gizmoRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(6, 0, 6, 4),
        };
        _gizmoSettings = new GizmoSettingsToolbar(_window, _gizmoController, CreateGizmoToggleButton, EditorIcons.Magnet, KeepGizmoStep);
        AttachToolbarToolTip(_gizmoSettings.SnapButton, "Snap the gizmo to the steps (I)");
        AttachToolbarToolTip(_gizmoSettings.GridButton, "Snap a move to the world grid (with Snap, Move mode, World space)");
        AttachToolbarToolTip(_gizmoSettings.MoveStep, "Move step, in units");
        AttachToolbarToolTip(_gizmoSettings.RotateStep, "Rotate step, in degrees");
        AttachToolbarToolTip(_gizmoSettings.ScaleStep, "Scale step, of the factor");
        AttachToolbarToolTip(_gizmoSettings.Pivot, "Pivot (P)");
        gizmoRow.TryAddChild(_gizmoSettings.SnapButton);
        gizmoRow.TryAddChild(_gizmoSettings.GridButton);
        gizmoRow.TryAddChild(_gizmoSettings.MoveStep);
        gizmoRow.TryAddChild(_gizmoSettings.RotateStep);
        gizmoRow.TryAddChild(_gizmoSettings.ScaleStep);
        gizmoRow.TryAddChild(_gizmoSettings.Pivot);
        _scriptBuildStatus = new MGTextBlock(_window, string.Empty)
        {
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11,
            Margin = new Thickness(8, 0, 0, 0),
            Visibility = Visibility.Collapsed,
        };
        gizmoRow.TryAddChild(_scriptBuildStatus);
        toolbar.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 2, 4, 2),
        });
        toolbar.TryAddChild(_view2dToggleButton);
        if (AllowsHiddenEntities)
        {
            _hiddenEntitiesToggleButton = CreateGizmoToggleButton(EditorIcons.EyeOff, "Hid.", SetShowHiddenEntities);
            AttachToolbarToolTip(_hiddenEntitiesToggleButton, "Hidden entities");
            toolbar.TryAddChild(_hiddenEntitiesToggleButton);
            SynchronizeHiddenEntitiesToolbarState();
        }

        _jointsToggleButton = CreateGizmoToggleButton(null, "Joints", SetShowJoints);
        _jointsToggleButton.PreferredWidth = 64;
        AttachToolbarToolTip(_jointsToggleButton, "Joints: the bones and the points of the skinned models");
        toolbar.TryAddChild(_jointsToggleButton);
        SynchronizeJointsToolbarState();

        _parallaxToggleButton = CreateGizmoToggleButton(null, "Parallax", SetShowParallax);
        _parallaxToggleButton.PreferredWidth = 84;
        AttachToolbarToolTip(_parallaxToggleButton, "Parallax: the layers move with this view, as in the game; off, each one is at its place");
        toolbar.TryAddChild(_parallaxToggleButton);
        SynchronizeParallaxToolbarState();

        _gridToggleButton = CreateGizmoToggleButton(EditorIcons.Grid3x3, "Grid", SetShowGrid);
        AttachToolbarToolTip(_gridToggleButton, "Grid");
        toolbar.TryAddChild(_gridToggleButton);
        SynchronizeGridToolbarState();

        _cameraPreviewToggleButton = CreateGizmoToggleButton(EditorIcons.Camera, "Cam.", SetShowCameraPreview);
        AttachToolbarToolTip(_cameraPreviewToggleButton, "Camera preview");
        toolbar.TryAddChild(_cameraPreviewToggleButton);
        SynchronizeCameraPreviewToolbarState();

        _pilotToggleButton = CreateGizmoToggleButton(EditorIcons.Eye, "Pilot", SetCameraPilotRequested);
        _pilotToolTip = EditorCameraPilotSession.Describe(EditorCameraPilotBlock.NoSelection);
        _pilotToolTipText = AttachToolbarToolTip(_pilotToggleButton, _pilotToolTip);
        toolbar.TryAddChild(_pilotToggleButton);
        SynchronizePilotToolbarState();

        toolbar.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 2, 4, 2),
        });
        toolbar.TryAddChild(_playToggleButton);
        toolbar.TryAddChild(_pauseToggleButton);
        toolbar.TryAddChild(_stepButton);

        _playModeComboBox = new MGComboBox<string>(_window)
        {
            MinWidth = 100,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _playModeComboBox.SetItemsSource(new[] { OpenWorldLabel, FullGameLabel });
        _playModeComboBox.SelectedItemChanged += OnPlayOptionsEdited;
        AttachToolbarToolTip(_playModeComboBox, "What Play starts: the open world, or the game from its first world");
        toolbar.TryAddChild(_playModeComboBox);

        _playArgumentsBox = new MGTextBox(_window, CharacterLimit: 1024)
        {
            PlaceholderText = "Arguments",
            MinWidth = 110,
            MaxWidth = 160,
            VerticalAlignment = VerticalAlignment.Center,
            // One line, scrolled to the caret: a long text must not make the toolbar taller.
            AcceptsReturn = false,
            WrapText = false,
            EnableScrolling = true,
        };
        _playArgumentsBox.TextChanged += OnPlayOptionsEdited;
        AttachToolbarToolTip(_playArgumentsBox, "The launch arguments the game receives; quotes keep spaces");
        // On the second row: the first one has no room left for the whole box, and loses it in a narrow view.
        gizmoRow.TryAddChild(new MGSeparator(_window, Orientation.Vertical)
        {
            Margin = new Thickness(4, 2, 4, 2),
        });
        gizmoRow.TryAddChild(_playArgumentsBox);
        SetPlayOptions(_playOptions);

        var surface = new MGBorder(
            _window,
            new Thickness(0, 0, 0, 1),
            new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PanelBorder)))
        {
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(EditorThemePalette.ToolbarBackground)),
        };
        var rows = new MGStackPanel(_window, Orientation.Vertical);
        rows.TryAddChild(toolbar);
        rows.TryAddChild(gizmoRow);
        surface.SetContent(rows);
        return surface;
    }

    /// <summary>The text box of the launch arguments, or null without the toolbar.</summary>
    internal MGElement PlayArgumentsBox => _playArgumentsBox;

    private const string OpenWorldLabel = "Open world";
    private const string FullGameLabel = "Full game";

    /// <summary>Shows the play options of the project, without telling the editor they changed.</summary>
    internal void SetPlayOptions(EditorPlayOptions options)
    {
        _playOptions = options;
        if (_playModeComboBox == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _playModeComboBox.SelectedItem = options.Mode == GameStartMode.FullGame ? FullGameLabel : OpenWorldLabel;
            _playArgumentsBox.Text = EditorPlayOptionsStore.JoinArguments(options.LaunchArguments);
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private void OnPlayOptionsEdited(object sender, EventArgs e)
    {
        if (_suspendToolbarCallbacks)
        {
            return;
        }

        _playOptions = new EditorPlayOptions
        {
            Mode = _playModeComboBox.SelectedItem == FullGameLabel ? GameStartMode.FullGame : GameStartMode.OpenWorld,
            LaunchArguments = EditorPlayOptionsStore.SplitArguments(_playArgumentsBox.Text),
        };
        PlayOptionsChanged?.Invoke(_playOptions);
    }

    private MGToggleButton CreateGizmoToggleButton(Texture2D icon, string fallbackLabel, Action<bool> onToggled)
    {
        var button = new MGToggleButton(_window)
        {
            Padding = new Thickness(4),
            MinWidth = 28,
            MinHeight = 28,
            PreferredWidth = 30,
            PreferredHeight = 30,
            BorderBrush = new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PanelBorder)),
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(new Color(34, 38, 46))),
            CheckedBackgroundBrush = new MGSolidFillBrush(new Color(58, 110, 182, 215)),
            CheckedTextForeground = Color.White,
        };

        if (icon != null)
        {
            button.SetContent(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 18,
                PreferredHeight = 18,
            });
        }
        else
        {
            button.SetContent(new MGTextBlock(_window, fallbackLabel)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 10,
            });
        }

        button.OnCheckStateChanged += (_, args) =>
        {
            if (_suspendToolbarCallbacks)
            {
                return;
            }

            onToggled(args.NewValue);
        };
        return button;
    }

    // Enabled during a play session only, see SynchronizePlayToolbarState.
    private MGButton CreateStepButton()
    {
        var button = new MGButton(_window, _ => StepRequested?.Invoke())
        {
            Padding = new Thickness(4),
            MinWidth = 28,
            MinHeight = 28,
            PreferredWidth = 40,
            PreferredHeight = 30,
            BorderBrush = new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PanelBorder)),
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(new Color(34, 38, 46))),
            IsEnabled = false,
        };
        button.SetContent(new MGTextBlock(_window, "Step")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 10,
        });
        AttachToolbarToolTip(button, "Pause and run one frame");
        return button;
    }

    private static readonly Color PlayModeBorderColor = new(230, 140, 0);

    private void SetPlayModeBorderVisible(bool visible)
    {
        if (_playModeBorder == null)
        {
            return;
        }

        _playModeBorder.BorderBrush = new MGUniformBorderBrush(
            visible ? new MGSolidFillBrush(PlayModeBorderColor) : new MGSolidFillBrush(Color.Transparent));
    }

    /// <summary>
    /// Reflects the play mode state on the toolbar toggles without re-triggering
    /// their callbacks.
    /// </summary>
    public void SynchronizePlayToolbarState(bool isSessionActive, bool isPaused, bool isPlayPending = false)
    {
        if (!ShowGizmoToolbar || _playToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            // Checked while Play waits for the scripts: unchecking it takes the request back.
            _playToggleButton.IsChecked = isSessionActive || isPlayPending;
            _pauseToggleButton.IsChecked = isPaused;
            _stepButton.IsEnabled = isSessionActive;
            _playModeComboBox.IsEnabled = !isSessionActive;
            _playArgumentsBox.IsEnabled = !isSessionActive;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private MGTextBlock _scriptBuildStatus;

    /// <summary>Says in the toolbar that the scripts are being built; null shows nothing.</summary>
    public void SetScriptBuildStatus(string status)
    {
        if (_scriptBuildStatus == null || _scriptBuildStatus.Text == (status ?? string.Empty))
        {
            return;
        }

        _scriptBuildStatus.Text = status ?? string.Empty;
        _scriptBuildStatus.Visibility = status == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SynchronizeViewModeToolbarState()
    {
        if (!ShowGizmoToolbar || _view2dToggleButton == null)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            _view2dToggleButton.IsChecked = _is2dViewMode;
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }
    }

    private void SynchronizeGizmoToolbarState()
    {
        if (!ShowGizmoToolbar)
        {
            return;
        }

        _suspendToolbarCallbacks = true;
        try
        {
            if (_translateToggleButton != null)
            {
                _translateToggleButton.IsChecked = _gizmoController.ActiveMode == GizmoMode.Translate;
            }

            if (_rotateToggleButton != null)
            {
                _rotateToggleButton.IsChecked = _gizmoController.ActiveMode == GizmoMode.Rotate;
            }

            if (_scaleToggleButton != null)
            {
                _scaleToggleButton.IsChecked = _gizmoController.ActiveMode == GizmoMode.NonUniformScale
                    || _gizmoController.ActiveMode == GizmoMode.UniformScale;
            }

            // A scale always follows the axes of the first object (ADR-0596): the space has no effect on it.
            bool hasSpace = _gizmoController.ActiveMode is not (GizmoMode.NonUniformScale or GizmoMode.UniformScale);
            if (_worldSpaceToggleButton != null)
            {
                _worldSpaceToggleButton.IsEnabled = hasSpace;
                _worldSpaceToggleButton.IsChecked = _gizmoController.ActiveSpace == TransformSpace.World;
            }

            if (_localSpaceToggleButton != null)
            {
                _localSpaceToggleButton.IsEnabled = hasSpace;
                _localSpaceToggleButton.IsChecked = _gizmoController.ActiveSpace == TransformSpace.Local;
            }
        }
        finally
        {
            _suspendToolbarCallbacks = false;
        }

        _gizmoSettings?.Synchronize();
    }

    public void ReleaseInputIfOutside(Point screenPosition)
    {
        if (_renderView == null || _viewportHost == null)
        {
            return;
        }

        if (_viewportHost.SelfOrParentWindow?.HasModalWindow == true)
        {
            ReleaseInputOf(_editorRuntime.GameManager.ViewManager, _renderView);
            _editorRuntime.InputComponent.InputRouter?.ClearKeyboardFocus(_renderView.Id);
            return;
        }

        // Guard: treat detached (background-tab) viewport as if it has no bounds,
        // so clicks in the document area correctly release input / clear keyboard focus.
        if (IsOnView(_viewportHost, GetViewportScreenBounds(), screenPosition))
        {
            return;
        }

        ReleaseInputOf(_editorRuntime.GameManager.ViewManager, _renderView);
        _editorRuntime.InputComponent.InputRouter?.ClearKeyboardFocus(_renderView.Id);
    }

    /// <summary>True when <paramref name="screenPosition"/> is on the visible surface of a view: inside
    /// <paramref name="screenBounds"/> (empty for a hidden tab) and not under a window drawn over it, such as a floating
    /// panel.</summary>
    internal static bool IsOnView(MGElement viewportHost, Rectangle screenBounds, Point screenPosition)
        => screenBounds.Contains(screenPosition) && ((IMouseViewport)viewportHost).IsInside(screenPosition.ToVector2());

    internal static void ReleaseInputOf(ViewManager views, RenderView view)
    {
        if (view != null && views.InputCaptureView == view)
        {
            views.ReleaseInput();
        }
    }

    private World GetRenderWorld()
    {
        if (_renderWorldOverride != null)
        {
            return _renderWorldOverride;
        }

        var currentWorld = _editorRuntime.GameManager.CurrentWorld;
        if (currentWorld != null)
        {
            return currentWorld;
        }

        _fallbackWorld ??= CreateFallbackWorld();
        return _fallbackWorld;
    }

    private World CreateFallbackWorld()
    {
        var world = new World
        {
            Name = "EditorPreviewWorld",
        };

        world.LoadContent(_editorRuntime);
        return world;
    }

    private void SynchronizeRenderViewWorld()
    {
        if (_renderView == null)
        {
            return;
        }

        SynchronizeHiddenEntitiesState();
        SynchronizeParallaxState();

        if (_isPlayModeActive)
        {
            // The game chooses its world; its host shows it (ShowPlayWorld).
            return;
        }

        var desiredWorld = _renderWorldOverride ?? _editorRuntime.GameManager.CurrentWorld ?? _fallbackWorld ?? CreateFallbackWorld();

        if (desiredWorld.Game == null)
        {
            // A pending world swap (a world opened in the editor) has not gone through
            // LoadContent yet: keep rendering the previous world for this frame,
            // initializing cameras against an unloaded world would crash.
            return;
        }

        ShowWorld(desiredWorld);
    }

    private void ShowWorld(World desiredWorld)
    {
        SynchronizeUpAxis(desiredWorld);
        AttachWorld(desiredWorld);
        if (ReferenceEquals(_renderView.World, desiredWorld))
        {
            return;
        }

        // The camera that is piloted belongs to the world that goes (P5).
        StopCameraPilot();
        _renderView.World = desiredWorld;
        if (_cameraEntity != null)
        {
            EditorCameraFactory.InitializeWithWorld(_cameraEntity, _camera, desiredWorld, _cameraController.NearPlane);
        }

        _camera?.OnScreenResized(_rtWidth, _rtHeight);
        _camera2dEntity?.InitializeWithWorld(desiredWorld);
        _camera2d?.OnScreenResized(_rtWidth, _rtHeight);

        _gizmoController.ResetWorld(desiredWorld);
        if (_selectedEntity?.World != desiredWorld)
        {
            _selectedEntity = null;
            _selectedComponent = null;
            _selectedTransformable = null;
            SynchronizeHandleSelection();
            SelectedEntityChanged?.Invoke(null);
        }

        _gizmoController.SetSelectedTransformable(_selectedTransformable, desiredWorld);
    }

    /// <summary>
    /// Gives the camera controller the up axis of the world the view shows (ADR-0273): the render-space axis of its space
    /// policy, resolved when the world or the name of its policy changes. A substituted preview world keeps Y.
    /// </summary>
    private void SynchronizeUpAxis(World world)
    {
        ViewportUpAxis axis = ViewportUpAxis.Y;
        if (_renderWorldOverride == null && world != null)
        {
            if (!ReferenceEquals(_upAxisWorld, world)
                || !string.Equals(_upAxisPolicyName, world.SpacePolicyName, StringComparison.Ordinal))
            {
                _upAxisWorld = world;
                _upAxisPolicyName = world.SpacePolicyName;
                _upAxis = ViewportUpAxisResolver.Resolve(
                    world.SpacePolicyName,
                    GameSettings.PhysicsEngineSettings.SpacePolicy,
                    out string warning);
                if (warning != null)
                {
                    Logs.WriteWarning(warning);
                }
            }

            axis = _upAxis;
        }

        if (_cameraController.UpAxis == axis)
        {
            return;
        }

        _cameraController.UpAxis = axis;
        if (_cameraOrbit != null)
        {
            _cameraController.ApplyTo(_cameraOrbit);
        }
    }

    private void AttachWorld(World world)
    {
        if (ReferenceEquals(_observedWorld, world))
        {
            return;
        }

        DetachWorld();
        _observedWorld = world;
        _observedWorld.EntityRemoved += OnWorldEntityRemoved;
        _observedWorld.EntitiesCleared += OnWorldEntitiesCleared;
    }

    private void DetachWorld()
    {
        if (_observedWorld == null)
        {
            return;
        }

        _observedWorld.EntityRemoved -= OnWorldEntityRemoved;
        _observedWorld.EntitiesCleared -= OnWorldEntitiesCleared;
        _observedWorld = null;
    }

    // The world raises this for each entity of a removed tree, parent first.
    private void OnWorldEntityRemoved(object sender, Entity entity)
    {
        bool isPrimary = ReferenceEquals(_selectedEntity, entity);
        if (isPrimary)
        {
            _selectedEntity = null;
            _selectedComponent = null;
            _selectedTransformable = null;
            SynchronizeHandleSelection();
            SelectedEntityChanged?.Invoke(null);
        }

        if (sender is not World world)
        {
            return;
        }

        if (isPrimary)
        {
            _gizmoController.RefreshWorldSelection(world, null);
        }
        else
        {
            _gizmoController.OnEntityLeftWorld(world, entity);
        }
    }

    private void OnWorldEntitiesCleared(object sender, EventArgs e)
    {
        _selectedEntity = null;
        _selectedComponent = null;
        _selectedTransformable = null;
        SynchronizeHandleSelection();
        SelectedEntityChanged?.Invoke(null);

        if (sender is World world)
        {
            _gizmoController.RefreshWorldSelection(world, null);
        }
    }

    private void OnGizmoSelectedEntityChanged(Entity entity)
    {
        _selectedEntity = entity;
        _selectedComponent = null;
        _selectedTransformable = entity?.RootComponent;
        SynchronizeHandleSelection();
        SelectedEntityChanged?.Invoke(entity);
    }

    private void OnGizmoDeleteEntitiesRequested(IReadOnlyList<Entity> entities)
    {
        if (HasWorldOverride)
        {
            return;
        }

        DeleteEntities(entities);
    }

    private void OnGizmoActiveModeChanged(GizmoMode mode)
    {
        SynchronizeGizmoToolbarState();
    }

    private void OnGizmoSettingsChanged()
    {
        _gizmoSettings?.Synchronize();
    }

    // Kept in the preferences, which give it back to every view; a view without preferences keeps it for itself.
    private void KeepGizmoStep(Func<GizmoPreferences, GizmoPreferences> change)
    {
        if (_preferences != null)
        {
            EditorPreferences current = _preferences.Current;
            _preferences.Update(current with { Gizmo = change(current.Gizmo) });
            return;
        }

        _gizmoController.ApplyPreferences(change(new GizmoPreferences
        {
            Size = _gizmoController.Gizmo.Size,
            TranslationStep = _gizmoController.TranslationStep,
            RotationStep = _gizmoController.RotationStep,
            ScaleStep = _gizmoController.ScaleStep,
        }));
    }

    private void OnGizmoActiveSpaceChanged(TransformSpace space)
    {
        SynchronizeGizmoToolbarState();
    }

    private void SynchronizeCamera()
    {
        if (UsesCamera2d)
        {
            if (_camera2d != null)
            {
                _camera2dController.ApplyTo(_camera2d);
            }

            return;
        }

        if (_camera == null)
        {
            return;
        }

        _cameraController.ApplyTo(_cameraOrbit);
    }

    /// <summary>
    /// True when the orthographic camera actually drives the view. A preview world override is a
    /// runtime-like view and always renders through the perspective camera, whatever the panel mode.
    /// </summary>
    private bool UsesCamera2d => _is2dViewMode && !HasWorldOverride;

    /// <summary>
    /// Camera currently driving the view: the orthographic 2d camera in 2d mode,
    /// the perspective camera posed by the orbit otherwise.
    /// </summary>
    private CameraComponent ActiveCamera => UsesCamera2d && _camera2d != null ? _camera2d : _camera;

    private void SetViewMode(bool use2d)
    {
        if (_is2dViewMode == use2d)
        {
            return;
        }

        if (use2d)
        {
            StopCameraPilot();
        }

        _is2dViewMode = use2d;

        if (use2d)
        {
            Ensure2dCameraCreated();
        }

        // During play the camera of the view belongs to the game; Stop binds the camera of the new mode.
        if (_renderView != null && !_isPlayModeActive)
        {
            // ActiveCamera keeps the perspective camera bound while a preview override owns the
            // view; the new mode takes effect when the override is released.
            var activeCamera = ActiveCamera;
            if (activeCamera != null)
            {
                _renderView.Camera = activeCamera;
            }

            _renderView.Invalidate();
        }

        SynchronizeCamera();
        SynchronizeViewModeToolbarState();
        _gizmoController.ConstrainToXYPlane = UsesCamera2d;

        if (ShouldSynchronizeGizmo())
        {
            SynchronizeGizmo();
        }
    }

    /// <summary>
    /// Captures the persistable view state of this viewport (projection mode + 2d framing).
    /// </summary>
    internal EditorViewportViewState CaptureViewState()
    {
        return new EditorViewportViewState(_is2dViewMode, _camera2dController.CaptureState());
    }

    /// <summary>
    /// Restores a view state previously captured by <see cref="CaptureViewState"/>.
    /// </summary>
    internal void RestoreViewState(in EditorViewportViewState state)
    {
        _camera2dController.RestoreState(state.Camera2dState);

        if (_camera2d != null)
        {
            _camera2dController.ApplyTo(_camera2d);
        }

        SetViewMode(state.Is2dViewMode);
    }

    private void Ensure2dCameraCreated()
    {
        if (_camera2d != null)
        {
            return;
        }

        var world = _renderView?.World ?? GetRenderWorld();

        _camera2dEntity = new Entity
        {
            Name = "EditorViewport2dCamera",
            IsVisible = false,
        };

        _camera2d = _camera2dController.CreateCameraComponent();
        _camera2dEntity.AddComponent(_camera2d);
        _camera2dEntity.Initialize();
        _camera2dEntity.InitializeWithWorld(world);
        _camera2d.OnScreenResized(_rtWidth, _rtHeight);
        _camera2dController.ApplyTo(_camera2d);
    }

    private void RefreshTextureBinding()
    {
        RefreshCameraPreviewTextureBinding();

        var texture = _surface?.Texture;
        if (texture == null || ReferenceEquals(texture, _boundTexture))
        {
            return;
        }

        _boundTexture = texture;

        if (_viewportImage != null)
        {
            _viewportImage.Source = new MGTextureData(EditorIcons.AsImage(texture)!);
        }
    }

    private string DescribeBoundTexture()
    {
        return _boundTexture == null
            ? "<none>"
            : $"{_boundTexture.Width}x{_boundTexture.Height}";
    }

    private string DescribeLastPhysicsDebugWorld()
    {
        if (_renderView == null)
        {
            return "<none>";
        }

        return _editorRuntime.PhysicsDebugViewRendererComponent.TryGetLastRenderedPhysicsWorldName(_renderView.Id, out string worldName)
            ? worldName
            : _renderView.World.Name;
    }

    private int DescribeLastPhysicsDebugObjectCount()
    {
        if (_renderView == null)
        {
            return -1;
        }

        return _editorRuntime.PhysicsDebugViewRendererComponent.GetLastRenderedPhysicsObjectCount(_renderView.Id);
    }

    internal string DescribeCameraPreviewForAutomation()
    {
        return _cameraPreview is { IsActive: true }
            ? $"{_cameraPreviewName} {_cameraPreview.Width}x{_cameraPreview.Height}"
            : "<none>";
    }

    /// <summary>
    /// Shows the preview of the selected camera in the corner of the main view, or hides it (P4). Runs once per frame,
    /// before the hosted runtime draws the views: it only compares and assigns, nothing is allocated while the selection
    /// and the sizes do not change.
    /// </summary>
    private void SynchronizeCameraPreview()
    {
        if (!ShowGizmoToolbar)
        {
            return;
        }

        World world = _renderView?.World;
        PerspectiveCameraComponent camera = _renderView == null || _isPlayModeActive
            ? null
            : EditorCameraPreviewRules.FindSelectedPerspectiveCamera(_selectedEntity, _selectedComponent, world);

        int width = 0;
        int height = 0;
        bool show = EditorCameraPreviewRules.ShouldShowPreview(ShowGizmoToolbar, _isPlayModeActive, camera != null, _showCameraPreview)
            && EditorCameraPreviewRules.TryGetAspect(camera.Viewport, out float aspect)
            && EditorCameraPreviewRules.TryComputeSize(_rtWidth, aspect, out width, out height);

        if (!show)
        {
            HideCameraPreview();
            return;
        }

        if (_cameraPreview == null)
        {
            if (_viewportOverlay == null)
            {
                return;
            }

            CreateCameraPreview(world, camera, width, height);
        }

        _cameraPreview.Show(world, camera);
        if (_cameraPreview.Resize(width, height))
        {
            _cameraPreviewBox.PreferredWidth = width + 2;
            _cameraPreviewBox.PreferredHeight = height + 2;
        }

        string name = camera.Owner.Name ?? string.Empty;
        if (!string.Equals(_cameraPreviewName, name, StringComparison.Ordinal))
        {
            _cameraPreviewName = name;
            SetCameraPreviewName(_cameraPreviewLabel, name);
        }

        if (_cameraPreviewBox.Visibility != Visibility.Visible)
        {
            _cameraPreviewBox.Visibility = Visibility.Visible;
        }
    }

    // Plain text, not markup: the label shows the name of the entity as the author typed it.
    internal static MGTextBlock CreateCameraPreviewLabel(MGWindow window)
        => new(window, string.Empty, Color.White, 11, false)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4),
            Padding = new Thickness(4, 1, 4, 1),
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(new Color(0, 0, 0, 150))),
            IsHitTestVisible = false,
        };

    internal static void SetCameraPreviewName(MGTextBlock label, string name)
        => label.Text = name;

    private void HideCameraPreview()
    {
        _cameraPreview?.Hide();
        if (_cameraPreviewBox != null && _cameraPreviewBox.Visibility != Visibility.Collapsed)
        {
            _cameraPreviewBox.Visibility = Visibility.Collapsed;
        }
    }

    private void CreateCameraPreview(World world, PerspectiveCameraComponent camera, int width, int height)
    {
        _cameraPreviewSurface = new RenderTargetSurface(
            _graphicsDevice,
            width,
            height,
            renderTargetPool: _editorRuntime.RenderTargetPool);

        RenderTargetSurface surface = _cameraPreviewSurface;
        _cameraPreview = new EditorCameraPreviewView(
            _editorRuntime.GameManager.ViewManager,
            surface,
            surface.RequestResize,
            world,
            camera,
            IsMainViewShown);
        _cameraPreview.Resize(width, height);

        _cameraPreviewImage = new MGImage(_window, new MGTextureData(EditorIcons.AsImage(surface.Texture)!), Stretch: Stretch.Fill)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
        };
        _boundCameraPreviewTexture = surface.Texture;

        _cameraPreviewLabel = CreateCameraPreviewLabel(_window);

        var content = new MGOverlayPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false,
        };
        content.TryAddChild(_cameraPreviewImage);
        content.TryAddChild(_cameraPreviewLabel);

        _cameraPreviewBox = new MGBorder(
            _window,
            new Thickness(1),
            new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PanelBorder)))
        {
            ResponsiveAnchor = ResponsiveAnchor.BottomRight,
            PreferredWidth = width + 2,
            PreferredHeight = height + 2,
            IsHitTestVisible = false,
        };
        _cameraPreviewBox.SetContent(content);
        _viewportOverlay.TryAddChild(_cameraPreviewBox, new Thickness(EditorCameraPreviewRules.Margin));
    }

    /// <summary>True while the main view is in the visual tree: the preview renders only then.</summary>
    private bool IsMainViewShown() => _renderViewHost is { IsVisible: true };

    private void RefreshCameraPreviewTextureBinding()
    {
        Texture2D texture = _cameraPreviewSurface?.Texture;
        if (texture == null || ReferenceEquals(texture, _boundCameraPreviewTexture))
        {
            return;
        }

        _boundCameraPreviewTexture = texture;
        if (_cameraPreviewImage != null)
        {
            _cameraPreviewImage.Source = new MGTextureData(EditorIcons.AsImage(texture)!);
        }
    }

    private void EnsureEditorGizmo(World world)
    {
        _gizmoController.EnsureInitialized(_renderView, ActiveCamera, _surface, world);
    }

    private void EnsureEditorOverlays(World world)
    {
        if (_renderView == null)
        {
            return;
        }

        _grid ??= CreateGridComponent();
        _axis ??= CreateAxisComponent();
        _lightBillboardOverlayRenderer ??= new EditorLightBillboardOverlayRenderer(_graphicsDevice);
        _cameraBillboardOverlayRenderer ??= new EditorCameraBillboardOverlayRenderer(_graphicsDevice);
        _cameraFrustumOverlayRenderer ??= new EditorCameraFrustumOverlayRenderer(_editorRuntime.Content);
        _lightWireOverlayRenderer ??= new EditorLightWireOverlayRenderer(_editorRuntime.Content);
        _particleWireOverlayRenderer ??= new EditorParticleWireOverlayRenderer(_editorRuntime.Content);
        _hiddenEntityWireOverlayRenderer ??= new EditorHiddenEntityWireOverlayRenderer(_editorRuntime.Content);
        _jointWireOverlayRenderer ??= new EditorJointWireOverlayRenderer(_editorRuntime.Content);
        if (_handles != null)
        {
            _handleOverlayRenderer ??= new EditorHandleOverlayRenderer(_editorRuntime.Content);
        }

        var overlayPipeline = _renderView.Pipeline as OverlayViewPipeline ?? new OverlayViewPipeline();
        overlayPipeline.RenderGridAction = RenderEditorGrid2d;
        overlayPipeline.RenderGroundGridAction = RenderEditorGroundGrid;
        overlayPipeline.RenderAxisAction = RenderEditorAxis;
        overlayPipeline.RenderIconsAction = RenderEditorIcons;
        overlayPipeline.RenderHandlesAction = RenderEditorHandles;
        if (overlayPipeline.RenderVectorOverlayAction != RenderEditorVectorOverlay)
        {
            _externalVectorOverlayAction = overlayPipeline.RenderVectorOverlayAction;
            overlayPipeline.RenderVectorOverlayAction = RenderEditorVectorOverlay;
        }

        if (overlayPipeline.RenderUIOverlayAction != RenderEditorUiOverlay)
        {
            _externalUiOverlayAction = overlayPipeline.RenderUIOverlayAction;
            overlayPipeline.RenderUIOverlayAction = RenderEditorUiOverlay;
        }
        
        _renderView.Pipeline = overlayPipeline;
    }

    private void RenderEditorGrid2d(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        if (UsesCamera2d && GridViewRules.ShouldDrawGrid(ShowGizmoToolbar, _showGrid, _isPlayModeActive))
        {
            _grid?.DrawForView2d(graphicsDevice, in frame);
        }
    }

    private void RenderEditorAxis(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        if (GridViewRules.ShouldDrawAxis(_isPlayModeActive))
        {
            _axis?.DrawForView(graphicsDevice, in frame);
        }
    }

    private void RenderEditorGroundGrid(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        if (_grid == null || UsesCamera2d || !GridViewRules.ShouldDrawGrid(ShowGizmoToolbar, _showGrid, _isPlayModeActive))
        {
            return;
        }

        GridPlacement placement = GridComponent.ComputeGridPlacement(
            _isPlayModeActive,
            UseFront2dCamera,
            usesCamera2d: false,
            _cameraController.Distance,
            _cameraController.Target,
            _cameraController.UpAxis);
        _grid.DrawForView(graphicsDevice, in frame, _cameraController.UpAxis, in placement);
    }

    private IReadOnlyList<EditorLightOverlayItem> CollectLightItems(World world)
        => HasWorldOverride
            ? _lightOverlayCollector.CollectFrom(PreviewSubject?.Invoke(), _selectedEntity, _selectedComponent)
            : _lightOverlayCollector.Collect(world, _selectedEntity, _selectedComponent);

    private IReadOnlyList<EditorCameraOverlayItem> CollectCameraItems(World world)
        => HasWorldOverride
            ? _cameraOverlayCollector.CollectFrom(PreviewSubject?.Invoke(), _selectedEntity, _selectedComponent)
            : _cameraOverlayCollector.Collect(world, _selectedEntity, _selectedComponent);

    private IReadOnlyList<EditorParticleOverlayItem> CollectParticleItems(World world)
        => HasWorldOverride
            ? _particleOverlayCollector.CollectFrom(PreviewSubject?.Invoke(), _selectedEntity, _selectedComponent)
            : _particleOverlayCollector.Collect(world, _selectedEntity, _selectedComponent);

    private void RenderEditorVectorOverlay(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        _externalVectorOverlayAction?.Invoke(graphicsDevice, view, frame);
        CaptureLightingDiagnostics(in frame);

        var lightItems = CollectLightItems(view.World);
        _lightWireOverlayRenderer?.Draw(graphicsDevice, in frame, lightItems);

        if (EditorCameraOverlayRules.ShouldDrawSelectedCameraFrustum(ShowEditorOverlays, _isPlayModeActive))
        {
            var cameraItems = CollectCameraItems(view.World);
            _cameraFrustumOverlayRenderer?.Draw(graphicsDevice, in frame, cameraItems);
        }
        else if (_cameraFrustumOverlayRenderer != null)
        {
            _cameraFrustumOverlayRenderer.LastDrawnItemCount = 0;
        }

        var particleItems = CollectParticleItems(view.World);
        _particleWireOverlayRenderer?.Draw(graphicsDevice, in frame, particleItems);
        if (PreviewParticleForce?.Invoke() is { } previewForce)
        {
            _particleWireOverlayRenderer?.DrawForce(graphicsDevice, in frame, previewForce.Force, previewForce.World);
        }

        if (DrawsHiddenEntities)
        {
            var hiddenBounds = _hiddenEntityOverlayCollector.Collect(view.World);
            _hiddenEntityWireOverlayRenderer?.Draw(graphicsDevice, in frame, hiddenBounds);
        }

        if (_materialDrop.Bounds.Count > 0)
        {
            _dropTargetWireOverlayRenderer ??= new EditorHiddenEntityWireOverlayRenderer(_editorRuntime.Content);
            _dropTargetWireOverlayRenderer.Draw(graphicsDevice, in frame, _materialDrop.Bounds, DropTargetColor);
        }

        DrawJointOverlay(graphicsDevice, view, in frame);
    }

    // After the gizmo and the other helpers, so that nothing hides a handle.
    private void RenderEditorHandles(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        if (_handles != null)
        {
            _handleOverlayRenderer?.Draw(
                graphicsDevice, in frame, _handles.Items, _handles.Lines, _handles.SelectedTarget, _handles.Selection.Handle);
        }
        else if (_previewHandles is { } preview && (preview.Items.Count > 0 || preview.Lines.Count > 0))
        {
            _handleOverlayRenderer ??= new EditorHandleOverlayRenderer(_editorRuntime.Content);
            preview.TryGetSelectedHandle(out IViewportHandleContent selected, out _);
            _handleOverlayRenderer.Draw(
                graphicsDevice, in frame, preview.Items, preview.Lines, selected, preview.Selection.Handle, preview.Marks);
        }
    }

    // The joints, when the "Joints" button is on, and the joints the selection cites, which are drawn even with it off (ADR-0381).
    private void DrawJointOverlay(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        bool drawsJoints = DrawsJoints;
        if (drawsJoints || (_highlightedJoints.Count > 0 && (ShowEditorOverlays || !_isPlayModeActive)))
        {
            var jointLines = _jointOverlayCollector.Collect(view.World, drawsJoints, _highlightedJoints);
            _jointWireOverlayRenderer?.Draw(graphicsDevice, in frame, jointLines, _jointOverlayCollector.HighlightLines);
        }

        if (_highlightedPath.Count > 0 && (ShowEditorOverlays || !_isPlayModeActive))
        {
            _jointWireOverlayRenderer?.Draw(graphicsDevice, in frame, _highlightedPath);
        }
    }

    /// <summary>Draws the joints of a view that has no editor overlay pass, after its interface.</summary>
    private sealed class JointPostUiOverlay(WorldViewportPanel owner) : IPostUIOverlay
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
            => owner.DrawJointOverlay(graphicsDevice, view, in frame);
    }

    private sealed class HandlePostUiOverlay(WorldViewportPanel owner) : IPostUIOverlay
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
            => owner.RenderEditorHandles(graphicsDevice, view, frame);
    }

    private void RenderEditorUiOverlay(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        _externalUiOverlayAction?.Invoke(graphicsDevice, view, frame);
        CaptureLightingDiagnostics(in frame);
    }

    // Before the gizmo: the icon of a light or of a camera must not hide a handle.
    private void RenderEditorIcons(GraphicsDevice graphicsDevice, RenderView view, RenderFrame frame)
    {
        var lightItems = CollectLightItems(view.World);
        _lightBillboardOverlayRenderer?.Draw(graphicsDevice, in frame, lightItems);

        if (EditorCameraOverlayRules.ShouldDrawCameraIcons(ShowEditorOverlays, _isPlayModeActive))
        {
            var cameraItems = CollectCameraItems(view.World);
            _cameraBillboardOverlayRenderer?.Draw(graphicsDevice, in frame, cameraItems);
        }
        else if (_cameraBillboardOverlayRenderer != null)
        {
            _cameraBillboardOverlayRenderer.LastDrawnItemCount = 0;
        }
    }

    private void CaptureLightingDiagnostics(in RenderFrame frame)
    {
        var lighting = frame.Lighting;
        if (lighting == null)
        {
            _lastActiveDirectionalLightCount = 0;
            _lastActivePointLightCount = 0;
            _lastActiveSpotLightCount = 0;
            return;
        }

        _lastActiveDirectionalLightCount = lighting.ActiveDirectionalLightCount;
        _lastActivePointLightCount = lighting.ActivePointLightCount;
        _lastActiveSpotLightCount = lighting.ActiveSpotLightCount;
    }

    private GridComponent CreateGridComponent()
    {
        var grid = new GridComponent(_editorRuntime);
        grid.Initialize();
        return grid;
    }

    private AxisComponent CreateAxisComponent()
    {
        var axis = new AxisComponent(_editorRuntime);
        axis.Initialize();
        return axis;
    }

    private void SynchronizeGizmo()
    {
        _gizmoController.AllowSelectionPicking = !HasWorldOverride;
        _gizmoController.AllowDeleteSelection = !HasWorldOverride;
        _gizmoController.Synchronize(ActiveCamera, _surface, _renderView?.World);
    }

    private void UpdateGizmoInput(GameTime gameTime, ViewInputContext inputContext, bool receivesInput, bool isKeyboardFocused, ViewportNavigationResult? navigationResult)
    {
        // A click touches the icons the view draws, no others (P2): the lists of the last drawn frame, or none.
        _gizmoController.SetPickableIcons(
            EditorCameraOverlayRules.ShouldDrawCameraIcons(ShowEditorOverlays, _isPlayModeActive) ? _cameraOverlayCollector.Items : null,
            ShowEditorOverlays ? _lightOverlayCollector.Items : null);

        _gizmoController.Update(gameTime, inputContext, receivesInput, isKeyboardFocused, ActiveCamera, _surface, _renderView?.World, navigationResult);
    }

    private bool ShouldSynchronizeGizmo()
    {
        return EditorPreviewViewRules.ShouldShowGizmo(HasWorldOverride, EnablePreviewGizmo)
            || (_previewHandles != null && !IsLookingThroughCamera);
    }

    private World TryGetSelectionWorld()
    {
        return _renderView?.World ?? _renderWorldOverride ?? _editorRuntime.GameManager.CurrentWorld ?? _fallbackWorld;
    }

    public void Dispose()
    {
        StopCameraPilot();
        DetachWorld();
        ShowsComponentHandles = false;
        _gizmoController.DeleteEntitiesRequested -= OnGizmoDeleteEntitiesRequested;
        _gizmoController.SelectedEntityChanged -= OnGizmoSelectedEntityChanged;
        _gizmoController.ActiveModeChanged -= OnGizmoActiveModeChanged;
        _gizmoController.SettingsChanged -= OnGizmoSettingsChanged;
        _gizmoController.ActiveSpaceChanged -= OnGizmoActiveSpaceChanged;

        if (_preferences != null)
        {
            _preferences.Changed -= _applyPreferencesAction;
        }

        if (_viewportHost != null)
        {
            _viewportHost.MouseHandler.Scrolled -= OnViewportScrolled;
            _uiOverlayDraw = null;
            UpdateUiOverlaySubscription();
        }

        // The preview view leaves the view manager before the main view, and its surface goes back to the pool.
        _cameraPreview?.Dispose();
        _cameraPreview = null;
        _cameraPreviewSurface?.Dispose();
        _cameraPreviewSurface = null;

        if (_renderView != null)
        {
            _editorRuntime.InputComponent.InputRouter?.UnregisterViewInput(_renderView.Id);
            if (_renderView.Host != null)
            {
                _editorRuntime.GameManager.ViewManager.UnhookViewHost(_renderView);
                _renderView.Host = null;
            }
        }

        _renderViewHost?.Dispose();
        _renderViewHost = null;

        _gizmoController.Dispose();
        DisposeOverlayComponent(_grid);
        DisposeOverlayComponent(_axis);
        _lightBillboardOverlayRenderer?.Dispose();
        _lightBillboardOverlayRenderer = null;
        _cameraBillboardOverlayRenderer?.Dispose();
        _cameraBillboardOverlayRenderer = null;
        _cameraFrustumOverlayRenderer?.Dispose();
        _cameraFrustumOverlayRenderer = null;
        _lightWireOverlayRenderer?.Dispose();
        _lightWireOverlayRenderer = null;
        _particleWireOverlayRenderer?.Dispose();
        _particleWireOverlayRenderer = null;
        _hiddenEntityWireOverlayRenderer?.Dispose();
        _hiddenEntityWireOverlayRenderer = null;
        _dropTargetWireOverlayRenderer?.Dispose();
        _dropTargetWireOverlayRenderer = null;
        _jointWireOverlayRenderer?.Dispose();
        _jointWireOverlayRenderer = null;
        _handleOverlayRenderer?.Dispose();
        _handleOverlayRenderer = null;
        _grid = null;
        _axis = null;

        if (_renderView != null)
        {
            if (_postUiOverlay != null)
            {
                _renderView.UnregisterPostUIOverlay(_postUiOverlay);
            }

            if (_jointPostUiOverlay != null)
            {
                _renderView.UnregisterPostUIOverlay(_jointPostUiOverlay);
            }

            _editorRuntime.GameManager.ViewManager.Remove(_renderView);
            _renderView = null;
        }

        _postUiOverlay = null;
        _surface?.Dispose();
    }

    private void DisposeOverlayComponent(DrawableGameComponent component)
    {
        if (component == null)
        {
            return;
        }

        _editorRuntime.Components.Remove(component);
        component.Dispose();
    }
}
