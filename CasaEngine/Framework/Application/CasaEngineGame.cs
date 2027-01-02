using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.Backend.MonoGame;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Input;

using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Shared.Rendering;
using System.Diagnostics;
using EventArgs = System.EventArgs;
using EventHandler = System.EventHandler;
using RenderingBackBufferSurface = CasaEngine.Framework.Rendering.BackBufferSurface;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame : Game, IObservableUpdate
{
    private readonly string _projectFileName;
    private readonly GraphicsDeviceManager _graphicsDeviceManager;
    private readonly DisplayRateController _displayRate;
    public GameManager GameManager { get; }

    /// <summary>
    /// The object of the running game that lives across worlds, or null: the project declares none, or no session runs (the
    /// editor outside its play mode).
    /// </summary>
    public GameInstance GameInstance => GameManager?.GameInstance;

    /// <summary>What owns the window when the game does not (the editor during a play session). Null with the launcher.</summary>
    public IGameHost Host => GameManager?.Host;

    /// <summary>The window the game is shown in: the one of its host, or its own.</summary>
    public GameWindow HostWindow => Host?.Window ?? Window;

    /// <summary>True while the player has the game in front: the host decides, or the focus of the window of the game.</summary>
    public bool IsGameActive => Host?.IsActive ?? IsActive;

    /// <summary>The rectangle of the game in <see cref="HostWindow"/>, in pixels: the whole window without a host.</summary>
    public Rectangle GameScreenBounds
    {
        get
        {
            if (Host is { } host)
            {
                return host.ScreenBounds;
            }

            var bounds = Window.ClientBounds;
            return new Rectangle(0, 0, bounds.Width, bounds.Height);
        }
    }

    /// <summary>
    /// Asks for the end of the game. Without a host the game closes, as <c>Exit</c> does; a host (the editor) ends the play
    /// session once the update is over. A game calls this and not <c>Exit</c>.
    /// </summary>
    public void RequestExit()
    {
        if (Host is { } host)
        {
            host.RequestExit();
        }
        else
        {
            Exit();
        }
    }

    // What this game asked for under a host, which keeps its own window; null until it is read or asked.
    private DisplaySettings? _hostedDisplaySettings;
    private GameSession _session;

    // ---- IObservableUpdate (required by MGUI's GameRenderHost/ViewRenderHost) ----

    /// <summary>Fired at the very start of Update. MGUI desktops subscribe to refresh input state.</summary>
    public event EventHandler<TimeSpan> PreviewUpdate;

    /// <summary>Fired at the very end of Update. MGUI desktops subscribe to finalize frame state.</summary>
    public new event EventHandler<EventArgs> EndUpdate;
    public AssetContentManager AssetContentManager { get; } = new();
    public FontSystem FontSystem { get; private set; }

    // ADR-0037: the default texture is made at run time and held by the game itself (P6), never by name.
    private AssetHandle<Texture> _defaultTextureHandle;

    /// <summary>The 128x128 orange placeholder texture, registered once in <see cref="LoadContent"/> and
    /// held by the game for its whole life. <see cref="ArrowComponent"/> is its only other user.</summary>
    public Texture DefaultTexture => _defaultTextureHandle.Asset;

    /// <summary>The bitmap fonts held for the UI, given to every UI text engine (ADR-0036).</summary>
    public UIFontRegistry UIFonts { get; private set; }

    /// <summary>
    /// The mapping a <see cref="UIRoot"/> reads its navigation from (ADR-0080), or null when the project names none
    /// or the editor owns the input. Read in <see cref="Initialize"/>, before any view exists, and again at the start of each
    /// session under a host (<see cref="BeginGameSession"/>), whose end forgets it.
    /// </summary>
    public ButtonsMapping UIInputMapping { get; private set; }
    /// <summary>What the end of a session silences; a test puts its own.</summary>
    internal IGameOutputDevices OutputDevices { get; set; } = new GameOutputDevices();

    internal byte[] DefaultFontSystemTtfData { get; private set; } = Array.Empty<byte>();
    public SpriteBatch SpriteBatch { get; set; }
    public InputComponent InputComponent { get; private set; }
    public Renderer2DComponent Renderer2DComponent { get; private set; }
    public SpriteRendererComponent SpriteRendererComponent { get; private set; }

    /// <summary>Draws a world video placed as the background of the view; the first renderer flushed.</summary>
    public ViewBackgroundRendererComponent ViewBackgroundRendererComponent { get; private set; }
    public ParticleRendererComponent ParticleRendererComponent { get; private set; }
    public LensFlareRendererComponent LensFlareRendererComponent { get; private set; }
    public Line3dRendererComponent Line3dRendererComponent { get; private set; }
    public StaticMeshRendererComponent MeshRendererComponent { get; private set; }
    public SkinnedMeshRendererComponent SkinnedMeshRendererComponent { get; private set; }
    public PhysicsSystemComponent PhysicsSystemComponent { get; private set; }
    public PhysicsDebugViewRendererComponent PhysicsDebugViewRendererComponent { get; private set; }
    public AudioSystemComponent AudioSystemComponent { get; private set; }
    public ScreenEffectComponent ScreenEffectComponent { get; private set; }
    public ScrollingLayerComponent ScrollingLayerComponent { get; private set; }
    public CellularLayerComponent CellularLayerComponent { get; private set; }
    public EffectQuadComponent EffectQuadComponent { get; private set; }
    public FrozenFrameComponent FrozenFrameComponent { get; private set; }
    public ScreenTransitionComponent ScreenTransitionComponent { get; private set; }
    public ScreenFeedbackComponent ScreenFeedbackComponent { get; private set; }
    public IUIViewRuntimeFactory UIViewRuntimeFactory { get; }
    public IUICompositionService DefaultUICompositionService { get; }
    public IRuntimeViewBootstrapper RuntimeViewBootstrapper { get; }
    public EngineRuntimeContext RuntimeContext { get; }
    public MaterialCache MaterialCache { get; }
    public RenderTargetPool RenderTargetPool { get; private set; }
    public GameplayExecutionPolicy ExecutionPolicy { get; set; } = GameplayExecutionPolicies.Runtime;

    /// <summary>Keeps the time a world takes to start off the game clock.</summary>
    internal LoadTimeDiscard LoadTimeDiscard { get; }

#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
    internal FirstWorldUpdateProbe StartupUpdateProbe { get; private set; }
#endif

    /// <summary>
    /// The virtual resolution in force (ADR-0048, ADR-0087) when this game manages its own window: the loaded world's
    /// own declaration when it has one, otherwise the project's. Null when neither declares one or an external host
    /// (the editor) manages the views.
    /// </summary>
    public VirtualResolutionSettings ActiveVirtualResolution
        => _worldVirtualResolution.Active(RuntimeContext.ProjectSettings.VirtualResolution, ExecutionPolicy.UseExternalViewManagement);

    private readonly WorldVirtualResolutionState _worldVirtualResolution = new();

    /// <summary>Takes the virtual resolution a newly loaded world declares, before its views are built (ADR-0087).</summary>
    internal void UseWorldVirtualResolution(Scene.World.World world)
        => _worldVirtualResolution.UseWorld(
            RuntimeContext.ProjectSettings.VirtualResolution, world?.VirtualResolution, world?.UsesWindowResolution ?? false);

    /// <summary>
    /// True when this game manages its own window and the loaded world uses the whole of it (ADR-0300): the view follows
    /// a user resize although no virtual resolution is active.
    /// </summary>
    internal bool WorldFollowsWindow
        => !ExecutionPolicy.UseExternalViewManagement && _worldVirtualResolution.UsesWindow;

    private readonly MaterialDependencyIndex _materialDependencyIndex = new();
    private readonly List<Scene.World.World> _renderScopeWorlds = [];
    private const int MaxLoggedDrawErrors = 32;
    // Reused from one frame to the next by Update and Draw.
    private readonly List<RenderView> _updatedViews = [];
    private readonly List<Scene.World.World> _updatedWorlds = [];
    private readonly List<GameComponent> _orderedUpdateables = [];
    private List<IDrawable> _orderedDrawables;
    private HashSet<(Type, string)> _loggedDrawErrors;

    // ---- Multi-view render pipeline ----
    private RenderPipeline _renderPipeline;

    /// <summary>
    /// The image-based-lighting cache of the render pipeline (ADR-0110), or null before the pipeline exists. Read by the demos and
    /// the harness for its generation counters.
    /// </summary>
    public IblCache IblCache => _renderPipeline?.IblCache;

    /// <summary>What takes the images of the visual effects (ADR-0568), or null before the render pipeline exists.</summary>
    internal SceneCaptureService SceneCaptures => _renderPipeline?.SceneCaptures;

    /// <summary>Takes the images that wait for the state <paramref name="world"/> is in now, before a caller moves it on without a render.</summary>
    internal void TakeDueSceneCaptures(Scene.World.World world) => _renderPipeline?.TakeDueSceneCaptures(GameManager.ViewManager.Views, world);

    // ---- Window-level UI (ADR-0070) ----
    private IUIViewRuntime _windowUI;
    private IRenderSurface _windowUISurface;
    private readonly UIScaler _windowUIScaler = new(new Point(1920, 1080));

    public string ContentPath = string.Empty;

    public string[] Arguments { get; set; }
    private string ProjectFile { get; set; } = string.Empty;

    // Per-instance screen dimensions, updated by OnScreenResized (editor) or Window.ClientBounds (runtime).
    // In editor mode we cannot rely on GraphicsDevice.PresentationParameters when the device is shared
    // across multiple tabs — each tab has its own size.
    private int _screenSizeWidth;
    private int _screenSizeHeight;

    public int ScreenSizeWidth
    {
        get
        {
            if (!ExecutionPolicy.UseExternalViewManagement)
            {
                return Window.ClientBounds.Width;
            }

            return _screenSizeWidth > 0
                ? _screenSizeWidth
                : GraphicsDevice.PresentationParameters.BackBufferWidth;
        }
    }

    public int ScreenSizeHeight
    {
        get
        {
            if (!ExecutionPolicy.UseExternalViewManagement)
            {
                return Window.ClientBounds.Height;
            }

            return _screenSizeHeight > 0
                ? _screenSizeHeight
                : GraphicsDevice.PresentationParameters.BackBufferHeight;
        }
    }

    public CasaEngineGame(
        string projectFileName = null,
        IGraphicsDeviceService graphicsDeviceService = null,
        EngineRuntimeContext runtimeContext = null)
    {
        AppDomain.CurrentDomain.UnhandledException += HandleUnhandledExceptions;

        _projectFileName = projectFileName;
        RuntimeContext = runtimeContext ?? GameSettings.CreateRuntimeContext();
        MaterialCache = RuntimeContext.MaterialCache ?? new MaterialCache();
        RuntimeContext.MaterialCache = MaterialCache;
        RuntimeContext.MaterialAuthoringCache ??= new MaterialAuthoringAssetCache();
        _displayRate = new DisplayRateController(new GameLoop(this), new FrameRateLimiter());
        LoadTimeDiscard = new LoadTimeDiscard(DropElapsedTime);
        GameManager = new GameManager(this);
        UIViewRuntimeFactory = RuntimeContext.UIViewRuntimeFactory;
        DefaultUICompositionService = RuntimeContext.UICompositionService;
        RuntimeViewBootstrapper = DefaultRuntimeViewBootstrapper.Instance;
        AssetContentManager.RuntimeContext = RuntimeContext;
        var projectSettings = RuntimeContext.ProjectSettings;

        if (graphicsDeviceService == null)
        {
            _graphicsDeviceManager = new GraphicsDeviceManager(this);
            var graphicsDeviceManager = _graphicsDeviceManager;
            graphicsDeviceManager.DeviceReset += OnDeviceReset;

            graphicsDeviceManager.PreferredBackBufferWidth = projectSettings.DebugWidth;
            graphicsDeviceManager.PreferredBackBufferHeight = projectSettings.DebugHeight;
            graphicsDeviceManager.IsFullScreen = projectSettings.DebugIsFullScreen;
            graphicsDeviceManager.SynchronizeWithVerticalRetrace = projectSettings.VSyncEnabled;
            graphicsDeviceManager.PreferMultiSampling = false;
            graphicsDeviceManager.PreferredBackBufferFormat = SurfaceFormat.Color;
            graphicsDeviceManager.PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8;
            graphicsDeviceManager.GraphicsProfile = GraphicsProfile.HiDef;
        }
        else
        {
            _graphicsDeviceManager = graphicsDeviceService as GraphicsDeviceManager;
            graphicsDeviceService.GraphicsDevice.DeviceReset += OnDeviceReset;
            if (Services.GetService<IGraphicsDeviceService>() != null)
            {
                Services.RemoveService(typeof(IGraphicsDeviceService));
            }
            Services.AddService(typeof(IGraphicsDeviceService), graphicsDeviceService);
            Services.AddService(typeof(IGraphicsDeviceManager), graphicsDeviceService as IGraphicsDeviceManager);
        }
    }

    /// <summary>
    /// The current display settings, with the update and draw rate (<see cref="DisplaySettings.Rate"/>). Under a
    /// <see cref="Host"/>, what the game last asked for, and first what the project declares; the real size stays in
    /// <see cref="ScreenSizeWidth"/> and <see cref="ScreenSizeHeight"/>.
    /// </summary>
    public DisplaySettings GetDisplaySettings()
    {
        if (Host != null)
        {
            return _hostedDisplaySettings ??= ProjectDisplaySettings();
        }

        bool isFullScreen = _graphicsDeviceManager?.IsFullScreen
            ?? RuntimeContext.ProjectSettings.DebugIsFullScreen;
        bool isVSyncEnabled = _graphicsDeviceManager?.SynchronizeWithVerticalRetrace
            ?? RuntimeContext.ProjectSettings.VSyncEnabled;
        return new DisplaySettings(ScreenSizeWidth, ScreenSizeHeight, isFullScreen, isVSyncEnabled, GetDisplayRate());
    }

    private DisplaySettings ProjectDisplaySettings()
    {
        var project = RuntimeContext.ProjectSettings;
        return new DisplaySettings(project.DebugWidth, project.DebugHeight, project.DebugIsFullScreen, project.VSyncEnabled, ProjectDisplayRate());
    }

    /// <summary>The window, the device and the project stay as they are: only the values the game reads back change.</summary>
    private bool KeepHostedDisplaySettings(DisplaySettings requested)
    {
        var current = GetDisplaySettings();
        if (requested.Rate == null)
        {
            requested = requested.WithRate(current.Rate.Value);
        }

        if (requested.Equals(current))
        {
            return false;
        }

        _hostedDisplaySettings = requested;
        Logs.WriteInfo($"Display settings kept for the game, not applied to the window of the host: {requested.Width}x{requested.Height}, "
            + $"full screen {requested.IsFullScreen}, vertical sync {requested.IsVSyncEnabled}.");
        return true;
    }

    private DisplayRateSettings GetDisplayRate() => _displayRate.HasRate ? _displayRate.Rate : ProjectDisplayRate();

    // The timing of this game, for the display rate controller.
    private sealed class GameLoop : DisplayRateController.ILoop
    {
        private readonly Game _game;

        public GameLoop(Game game) => _game = game;

        public bool IsFixedTimeStep
        {
            get => _game.IsFixedTimeStep;
            set => _game.IsFixedTimeStep = value;
        }

        public TimeSpan TargetElapsedTime
        {
            get => _game.TargetElapsedTime;
            set => _game.TargetElapsedTime = value;
        }

        public TimeSpan MaxElapsedTime => _game.MaxElapsedTime;
    }

    /// <summary>
    /// Applies the settings; with a <see cref="DisplaySettings.Rate"/>, also the fixed or variable step, the rate of the fixed
    /// step and the frame rate cap, at once and without a restart (ADR-0349). Returns true when something changed.
    /// Under a <see cref="Host"/> the values are only kept for <see cref="GetDisplaySettings"/> and
    /// <see cref="SaveDisplaySettings"/>, and <paramref name="persistToProjectSettings"/> is ignored.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The fixed step of the rate, or the frame of its cap, is longer than <c>MaxElapsedTime</c>; nothing changes.
    /// </exception>
    public bool ApplyDisplaySettings(DisplaySettings displaySettings, bool persistToProjectSettings = true)
    {
        if (displaySettings.Rate is { } checkedRate)
        {
            _displayRate.EnsureFits(checkedRate, nameof(displaySettings));
        }

        if (Host != null)
        {
            return KeepHostedDisplaySettings(displaySettings);
        }

        if (persistToProjectSettings)
        {
            StoreInProjectSettings(RuntimeContext.ProjectSettings, displaySettings);

            if (!ReferenceEquals(RuntimeContext.ProjectSettings, GameSettings.ProjectSettings))
            {
                StoreInProjectSettings(GameSettings.ProjectSettings, displaySettings);
            }
        }

        if (ExecutionPolicy.UseExternalViewManagement)
        {
            return false;
        }

        bool rateChanged = displaySettings.Rate is { } rate && _displayRate.Apply(rate);

        if (_graphicsDeviceManager == null)
        {
            return rateChanged;
        }

        bool settingsChanged = _graphicsDeviceManager.PreferredBackBufferWidth != displaySettings.Width
            || _graphicsDeviceManager.PreferredBackBufferHeight != displaySettings.Height
            || _graphicsDeviceManager.IsFullScreen != displaySettings.IsFullScreen
            || _graphicsDeviceManager.SynchronizeWithVerticalRetrace != displaySettings.IsVSyncEnabled;

        if (!settingsChanged)
        {
            return rateChanged;
        }

        _graphicsDeviceManager.PreferredBackBufferWidth = displaySettings.Width;
        _graphicsDeviceManager.PreferredBackBufferHeight = displaySettings.Height;
        _graphicsDeviceManager.IsFullScreen = displaySettings.IsFullScreen;
        _graphicsDeviceManager.SynchronizeWithVerticalRetrace = displaySettings.IsVSyncEnabled;
        _graphicsDeviceManager.ApplyChanges();

        OnScreenResized(displaySettings.Width, displaySettings.Height);
        foreach (var view in GameManager.ViewManager.Views)
        {
            SyncUIViewMetrics(view);
            view.Invalidate();
        }

        return true;
    }

    public DisplaySettings LoadDisplaySettings(string fileName, bool applyToGraphicsDevice = true)
    {
        DisplaySettings currentSettings = GetDisplaySettings();
        DisplaySettings persistedSettings = DisplaySettingsPersistence.Load(fileName, currentSettings);

        // A rate the loop cannot run is replaced by the current one, as an invalid file falls back to the current settings.
        if (persistedSettings.Rate is { } persistedRate && !_displayRate.Fits(persistedRate))
        {
            Logs.WriteWarning($"Display settings '{fileName}': the rate is slower than the longest step of the game; the current rate is kept.");
            persistedSettings = new DisplaySettings(persistedSettings.Width, persistedSettings.Height, persistedSettings.IsFullScreen,
                persistedSettings.IsVSyncEnabled, currentSettings.Rate);
        }

        if (applyToGraphicsDevice || Host != null)
        {
            ApplyDisplaySettings(persistedSettings);
        }
        else
        {
            StoreInProjectSettings(RuntimeContext.ProjectSettings, persistedSettings);
        }

        return persistedSettings;
    }

    private static void StoreInProjectSettings(ProjectSettings projectSettings, DisplaySettings displaySettings)
    {
        projectSettings.DebugWidth = displaySettings.Width;
        projectSettings.DebugHeight = displaySettings.Height;
        projectSettings.DebugIsFullScreen = displaySettings.IsFullScreen;
        projectSettings.VSyncEnabled = displaySettings.IsVSyncEnabled;
        if (displaySettings.Rate is { } rate)
        {
            projectSettings.IsFixedTimeStep = rate.IsFixedTimeStep;
            projectSettings.FixedStepsPerSecond = rate.FixedStepsPerSecond;
            projectSettings.MaxFramesPerSecond = rate.MaxFramesPerSecond;
        }
    }

    // The rate the project settings give; a value out of range, or one the loop cannot run, is reported and replaced by the
    // default rate.
    private DisplayRateSettings ProjectDisplayRate()
    {
        var projectSettings = RuntimeContext.ProjectSettings;
        DisplayRateSettings rate;
        try
        {
            rate = new DisplayRateSettings(projectSettings.IsFixedTimeStep, projectSettings.FixedStepsPerSecond, projectSettings.MaxFramesPerSecond);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Logs.WriteWarning($"Project display rate ignored, the default rate is used: {exception.Message}");
            return new DisplayRateSettings(projectSettings.IsFixedTimeStep, DisplayRateSettings.DefaultFixedStepsPerSecond);
        }

        return _displayRate.FittingOrDefault(rate, "Project display rate");
    }

    public void SaveDisplaySettings(string fileName)
    {
        DisplaySettingsPersistence.Save(fileName, GetDisplaySettings());
    }

    private void OnDeviceReset(object sender, EventArgs e)
    {
        GraphicsDevice graphicsDevice;

        if (sender is GraphicsDeviceManager graphicsDeviceManager)
        {
            graphicsDevice = graphicsDeviceManager.GraphicsDevice;
        }
        else
        {
            graphicsDevice = (GraphicsDevice)sender!;
        }

        OnScreenResized(graphicsDevice.PresentationParameters.BackBufferWidth, graphicsDevice.PresentationParameters.BackBufferHeight);
    }

    public void OnScreenResized(int width, int height)
    {
        // Keep per-instance dimensions so ScreenSizeWidth/Height return the correct value
        // even when the GraphicsDevice is shared across multiple editor tabs.
        _screenSizeWidth  = width;
        _screenSizeHeight = height;

        foreach (var component in Components)
        {
            if (component is IGameComponentResizable resizable)
            {
                resizable?.OnScreenResized(width, height);
            }
        }

        GameManager.CurrentWorld?.OnScreenResized(width, height);

        var views    = GameManager.ViewManager.Views;
        var bbViews  = new List<RenderView>();

        foreach (var v in views)
        {
            if (v.Surface is RenderingBackBufferSurface)
            {
                bbViews.Add(v);
            }
        }

        if (VirtualResolutionRuntime.TryResizeBufferedView(views, width, height))
        {
            // A buffered mode (ADR-0087): the target keeps its virtual size, the camera goes back to it, and only the
            // presentation follows the window. Runs after World.OnScreenResized, which sized every camera to the window.
        }
        else if (bbViews.Count == 1 && bbViews[0].Surface is RenderingBackBufferSurface single)
        {
            // Single backbuffer view: auto-resize both the surface and its camera to the layout area (the whole window
            // unless the view manager has layout insets, ADR-0070).
            // With a virtual resolution the view is the integer-fit image and its camera frames the virtual
            // resolution; this runs after World.OnScreenResized, which sized every camera to the window.
            VirtualResolutionRuntime.ResizeSingleBackBufferView(
                bbViews[0], single, width, height, GameManager.ViewManager.GetLayoutArea(width, height), ActiveVirtualResolution);
        }
        else if (GameManager.ViewManager.AutoLayoutMode != null)
        {
            // Multi-view with a declared AutoLayoutMode: ViewManager handles rect recomputation.
            // OnViewsResized() is still called below so demos can do extra work (e.g. update
            // RenderTarget surfaces), but they no longer need to recompute BackBuffer viewports.
            GameManager.ViewManager.ApplyBackBufferLayout(width, height);
        }
        else
        {
            // No auto-layout (editor or custom split): just resize the active camera.
            GameManager.ViewManager.ActiveView?.Camera?.OnScreenResized(width, height);
        }

        // Allow derived games (e.g. DemosGame) to propagate the resize to the current
        // demo so that multi-view layouts can be recomputed.
        OnViewsResized(width, height);

        // After all surfaces/cameras have been updated, automatically invalidate every
        // OnDemand view so it re-renders once with the new dimensions.
        // (Harmless on RealTime/Throttled views — IsDirty is only checked for OnDemand.)
        foreach (var v in GameManager.ViewManager.Views)
        {
            v.Invalidate();
        }
    }

    /// <summary>
    /// A user resize of the window only changes the back buffer and raises <c>ClientSizeChanged</c> (it never resets
    /// the device), so the virtual resolution (ADR-0048) follows the window from here, and so does a world that uses the
    /// whole window (ADR-0300). Otherwise, without a virtual resolution, nothing else happens, as before. The device
    /// scissor is refreshed first in every case (ADR-0054).
    /// </summary>
    private void OnWindowClientSizeChanged(object sender, EventArgs e)
    {
        // The device keeps the scissor of its last reset across a user resize; the first clip of the UI would intersect with it (ADR-0054).
        UiDeviceScissor.ResetToBackBuffer(GraphicsDevice);

        if (!VirtualResolutionRuntime.ShouldFollowUserResize(ActiveVirtualResolution != null, WorldFollowsWindow))
        {
            return;
        }

        var bounds = Window.ClientBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            // Minimized: keep the last layout.
            return;
        }

        OnScreenResized(bounds.Width, bounds.Height);
    }

    /// <summary>
    /// Called at the end of <see cref="OnScreenResized"/> after single-view surfaces
    /// and cameras have been updated. Override to recompute multi-view / split-screen
    /// layouts (e.g. forward the call to the active demo).
    /// </summary>
    protected virtual void OnViewsResized(int width, int height) { }

    /// <summary>
    /// The content folder: <paramref name="contentPath"/> when a host has set it (the launcher always does, ADR-0330),
    /// otherwise <paramref name="commandLineArgs"/>[2] (the second argument after the program, as given by
    /// <see cref="Environment.GetCommandLineArgs"/>), otherwise <c>AppContext.BaseDirectory/Content</c>.
    /// </summary>
    internal static string ResolveContentPath(string contentPath, string[] commandLineArgs)
    {
        if (!string.IsNullOrWhiteSpace(contentPath))
        {
            return contentPath;
        }

        return commandLineArgs.Length > 2
            ? commandLineArgs[2]
            : Path.Combine(AppContext.BaseDirectory, "Content");
    }

    private void HandleUnhandledExceptions(object sender, UnhandledExceptionEventArgs e)
    {
        Logs.WriteException((e.ExceptionObject as Exception)!);
    }

    protected override void Initialize()
    {
#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        StartupUpdateProbe = FirstWorldUpdateProbe.Create(ExecutionPolicy, Environment.GetEnvironmentVariable, Logs.WriteInfo);
#endif
        // The graphics device and its OpenGL context exist here: MonoGame creates the device before Initialize, and a hosted
        // game (the editor) receives the device of its host.
        OpenGlSeamlessCubeMaps.Enable();

        if (!string.IsNullOrWhiteSpace(_projectFileName))
        {
            ProjectSettingsHelper.Load(_projectFileName, RuntimeContext);
        }

        if (_graphicsDeviceManager != null && !ExecutionPolicy.UseExternalViewManagement)
        {
            _graphicsDeviceManager.PreferredBackBufferWidth = RuntimeContext.ProjectSettings.DebugWidth;
            _graphicsDeviceManager.PreferredBackBufferHeight = RuntimeContext.ProjectSettings.DebugHeight;
            _graphicsDeviceManager.IsFullScreen = RuntimeContext.ProjectSettings.DebugIsFullScreen;
            _graphicsDeviceManager.SynchronizeWithVerticalRetrace = RuntimeContext.ProjectSettings.VSyncEnabled;
            _graphicsDeviceManager.ApplyChanges();
        }

        Line3dRendererComponent = new Line3dRendererComponent(this);
        SpriteBatch = new SpriteBatch(GraphicsDevice);
        Renderer2DComponent = new Renderer2DComponent(this) { SpriteBatch = SpriteBatch };
        SpriteRendererComponent = new SpriteRendererComponent(this);
        ParticleRendererComponent = new ParticleRendererComponent(this);
        LensFlareRendererComponent = new LensFlareRendererComponent(this);
        InputComponent = new InputComponent(this);
        ViewBackgroundRendererComponent = new ViewBackgroundRendererComponent(this);
        MeshRendererComponent = new StaticMeshRendererComponent(this) { ViewBackgroundRenderer = ViewBackgroundRendererComponent };
        SkinnedMeshRendererComponent = new SkinnedMeshRendererComponent(this);
        PhysicsSystemComponent = new PhysicsSystemComponent(this);
        PhysicsDebugViewRendererComponent = new PhysicsDebugViewRendererComponent(this);
        AudioSystemComponent = new AudioSystemComponent(this);
        ScreenEffectComponent = new ScreenEffectComponent(this);
        ScrollingLayerComponent = new ScrollingLayerComponent(this);
        CellularLayerComponent = new CellularLayerComponent(this);
        EffectQuadComponent = new EffectQuadComponent(this);
        FrozenFrameComponent = new FrozenFrameComponent(this);
        ScreenTransitionComponent = new ScreenTransitionComponent(this);
        ScreenFeedbackComponent = new ScreenFeedbackComponent(this);
        FontSystem = new FontSystem();
        UIFonts = new UIFontRegistry(AssetContentManager);

        // Initialize the multi-view render pipeline.
        // SpriteBatch is passed so that viewport-scoped color clears work correctly on the
        // backbuffer (GraphicsDevice.Clear ignores the current viewport).
        _renderPipeline = new RenderPipeline(GraphicsDevice, new IViewFlushableRenderer[]
        {
            ViewBackgroundRendererComponent,
            MeshRendererComponent,
            SkinnedMeshRendererComponent,
            SpriteRendererComponent,
            ParticleRendererComponent,
            Line3dRendererComponent,
            // After the tone curve and before the interface (ADR-0261).
            LensFlareRendererComponent,
            // Renderer2DComponent is not a renderer of the view: it is a screen-space layer of every view, registered below and
            // drawn at its order by the composition of the view (ADR-0391).
        }, SpriteBatch!);
        _renderPipeline.BeforeViewRender = PrepareViewForRendering;
        _renderPipeline.HasViewLabels = HasDebugTexts;
        _renderPipeline.DrawViewLabels = DrawDebugTextsOf;
        _renderPipeline.Retention = FrozenFrameComponent.Retention;
        _renderPipeline.ScreenFeedback = ScreenFeedbackComponent.Pass;

        // Initialize the shared RT pool so RenderTargetSurface can return obsolete
        // targets to the pool instead of disposing them immediately.
        RenderTargetPool = new RenderTargetPool(GraphicsDevice);
        RuntimeContext.RenderTargetPool = RenderTargetPool;
        RenderTargetPool.Shared = RenderTargetPool;

        // Wire UI runtime auto-creation/disposal for each new render view.
        // The concrete runtime is provided by UIViewRuntimeFactory.
        // and disposed when the view is removed.
        GameManager.ViewManager.ViewAdded   += OnViewAddedCreateUIRuntime;
        GameManager.ViewManager.ViewRemoved += OnViewRemovedDisposeUIRuntime;

        // Create the per-view input router and make it available on InputComponent.
        InputComponent.InputRouter = new InputRouter(GameManager.ViewManager);

        RuntimeContext.WindowInputSource ??= new MonoGameWindowInputSource(
            () => IsActive,
            () => Window);
        if (RuntimeContext.WindowInputSource is not FrameCachedWindowInputSource)
        {
            RuntimeContext.WindowInputSource = new FrameCachedWindowInputSource(RuntimeContext.WindowInputSource);
        }

        if (RuntimeContext.WindowInputSource != null)
        {
            InputComponent.SetFallbackInputSource(RuntimeContext.WindowInputSource);
        }

        var args = Environment.GetCommandLineArgs();

        if (string.IsNullOrWhiteSpace(ProjectFile) && args.Length > 1)
        {
            ProjectFile = args[1];
        }

        ContentPath = ResolveContentPath(ContentPath, args);

        AssetContentManager.RootDirectory = ContentPath;
        AssetContentManager.Initialize(GraphicsDevice);

        Content.RootDirectory = ContentPath;
        _renderPipeline.SetTonemapEffect(Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
        _renderPipeline.SetBloomEffect(Content.Load<Effect>(BuiltInShaderCatalog.BloomContentName));
        _renderPipeline.SetFxaaEffect(Content.Load<Effect>(BuiltInShaderCatalog.FxaaContentName));
        _renderPipeline.SetSsaoEffect(Content.Load<Effect>(BuiltInShaderCatalog.SsaoContentName));
        _renderPipeline.SetIblConvolutionEffect(Content.Load<Effect>(BuiltInShaderCatalog.IblConvolutionContentName));
        _renderPipeline.SetCaptureCoverageEffect(Content.Load<Effect>(BuiltInShaderCatalog.CaptureCoverageContentName));
        if (!ExecutionPolicy.UseExternalViewManagement)
        {
            Window.Title = RuntimeContext.ProjectSettings.WindowTitle;
            Window.AllowUserResizing = RuntimeContext.ProjectSettings.AllowUserResizing;
            Window.ClientSizeChanged += OnWindowClientSizeChanged;
            _displayRate.Apply(ProjectDisplayRate());
            IsMouseVisible = RuntimeContext.ProjectSettings.IsMouseVisible;
        }

        AssetLoaderRegistry.RegisterLoaders(AssetContentManager);

        // Before the first asset is read. The plugins are initialized already, except those of a project the editor opens later.
        GameSettings.PluginAssets.Attach(AssetContentManager);

        // Order: settings and catalog (loaded above) -> audio component -> asset loaders -> mixer asset, which needs all three.
        AudioSystemComponent.ApplyProjectMixerAsset();

        // Needs the loaders, and comes before base.Initialize(): a UIRoot reads it when its view is added.
        UIInputMapping = LoadUIInputMapping();

        // Keep the raw TTF bytes so MGUI can share the same FontSystem instance and sizing calibration.
        DefaultFontSystemTtfData = File.ReadAllBytes(Path.Combine(Content.RootDirectory, "Fonts", "LiberationSans-Regular.ttf"));
        FontSystem.AddFont(DefaultFontSystemTtfData);

        // Wire optional debug overlay into the render pipeline.
        // Toggle per-view with RenderView.ShowDebugOverlay = true.
        if (_renderPipeline != null)
        {
            _renderPipeline.DebugOverlay = new DebugOverlay(SpriteBatch!, FontSystem);
        }

        base.Initialize();
    }

    /// <summary>
    /// A copy, so that the game alone owns it and no asset collection can take it away (ADR-0037).
    /// </summary>
    /// <exception cref="InvalidOperationException">The project names a mapping it does not have, or that cannot be read.</exception>
    private ButtonsMapping LoadUIInputMapping()
    {
        string mappingName = RuntimeContext.ProjectSettings.UIInputMapping;

        if ((ExecutionPolicy.UseExternalViewManagement && !ExecutionPolicy.HostsGameUI) || string.IsNullOrWhiteSpace(mappingName))
        {
            return null;
        }

        return AssetContentManager.LoadCopy<ButtonsMapping>(GameManager.FindButtonsMappingAsset(mappingName).Id);
    }

    protected override void LoadContent()
    {
        CreateDefaultTexture();
        base.LoadContent();
        LoadContentPrivate();
        StartGame();
    }

    /// <summary>
    /// The start of a game that owns its window: its game instance, which may choose the first world, then the first world of
    /// the project. Under external view management the editor starts and ends the sessions itself.
    /// </summary>
    internal void StartGame()
    {
        if (!ExecutionPolicy.UseExternalViewManagement)
        {
            StartGameInstance(GameStartMode.FullGame, RuntimeContext.LaunchArguments, isInEditor: false);
        }

        try
        {
            GameManager.EndLoadContent();
        }
        catch
        {
            EndGame();
            throw;
        }
    }

    /// <summary>The end of a game that owns its window: its world, then its game instance. It never throws.</summary>
    private void EndGame()
    {
        try
        {
            GameManager?.CurrentWorld?.Clear();
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }

        ShutdownGameInstance();
    }

    /// <summary>
    /// Begins a session in <paramref name="host"/>, once its policy is set and before the game instance starts: notes what the
    /// game may change, and reads the interface mapping of the project when the policy hosts the interface of the game.
    /// </summary>
    /// <exception cref="InvalidOperationException">A session already runs, or the interface mapping of the project cannot be read:
    /// the caller then ends the session.</exception>
    internal void BeginGameSession(IGameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (_session != null)
        {
            throw new InvalidOperationException("A game session already runs.");
        }

        _session = new GameSession(this);
        DebugTools.BeginSession();
        _hostedDisplaySettings = null;
        GameManager.Host = host;
        GameManager.ResetTime();
        UIInputMapping = LoadUIInputMapping();
    }

    /// <summary>
    /// Ends the session of <see cref="BeginGameSession"/>, once; without a session, nothing. It never throws: a step that fails is
    /// logged. The current world is cleared: a host that has to keep it installs another one, or none, before.
    /// </summary>
    internal void EndGameSession()
    {
        var session = _session;
        if (session == null)
        {
            return;
        }

        _session = null;
        session.End();
        _hostedDisplaySettings = null;
        UIInputMapping = null;
        GameManager.Host = null;
    }

    /// <summary>
    /// Creates the game instance of a session, if there is one, and starts it. When its start throws, the object is shut down
    /// and the exception goes up.
    /// </summary>
    internal void StartGameInstance(GameStartMode startMode, IReadOnlyList<string> launchArguments, bool isInEditor)
    {
        var instance = CreateGameInstance();
        if (instance == null)
        {
            return;
        }

        instance.Game = this;
        GameManager.GameInstance = instance;

        try
        {
            instance.OnStart(new GameInstanceContext(this, launchArguments, RuntimeContext.ProjectPath, startMode, isInEditor));
        }
        catch
        {
            ShutdownGameInstance();
            throw;
        }
    }

    /// <summary>Ends the game instance of the session, once. A failure is logged and does not stop the end of the session.</summary>
    internal void ShutdownGameInstance()
    {
        var instance = GameInstance;
        if (instance == null)
        {
            return;
        }

        try
        {
            instance.OnShutdown();
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
        finally
        {
            GameManager.GameInstance = null;
        }
    }

    /// <summary>The object of the host first, then the class the project names; null when there is neither.</summary>
    /// <exception cref="InvalidOperationException">The factory of the host gives no object.</exception>
    /// <exception cref="ScriptTypeResolutionException">No gameplay assembly has the class the project names.</exception>
    private GameInstance CreateGameInstance()
    {
        if (RuntimeContext.GameInstanceFactory != null)
        {
            return RuntimeContext.GameInstanceFactory()
                ?? throw new InvalidOperationException($"{nameof(EngineRuntimeContext.GameInstanceFactory)} gave no game instance.");
        }

        string className = RuntimeContext.ProjectSettings.GameInstanceClass;
        if (string.IsNullOrWhiteSpace(className))
        {
            return null;
        }

        try
        {
            return ElementFactory.CreateScriptObject<GameInstance>(className, nameof(ProjectSettings.GameInstanceClass));
        }
        catch (ScriptTypeResolutionException exception)
        {
            exception.CompleteFileName(_projectFileName);
            throw;
        }
    }

    private void CreateDefaultTexture()
    {
        var texture = new Texture(CreateDefaultImage(GraphicsDevice));
        _defaultTextureHandle = AssetContentManager.Register(texture.Id, texture);
    }

    // One level only: a level that is declared and not filled shows whatever it holds to an object seen from far away.
    internal static Texture2D CreateDefaultImage(GraphicsDevice graphicsDevice)
    {
        var texture2D = new Texture2D(graphicsDevice, 128, 128, false, SurfaceFormat.Color);
        texture2D.SetData(Enumerable.Repeat(Color.Orange, texture2D.Width * texture2D.Height).ToArray());
        return texture2D;
    }

    protected virtual void LoadContentPrivate()
    {
    }

    protected override void Update(GameTime gameTime)
    {
        long updateStartTimestamp = Stopwatch.GetTimestamp();

        // Before the frame is recorded and before the clock decides what it simulates: a step asked now runs in it.
        RunRemoteCommands();
        BeginRecordedUpdate();

        // Between two frames: nothing draws with a free target now (ADR-0630).
        RenderTargetPool?.ReleaseIdle(updateStartTimestamp);

        try
        {
            FrameProfiler.Begin("update");
#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
            var probe = StartupUpdateProbe;
            if (probe?.IsAwaitingFirstPresentation(ExecutionPolicy) == true)
            {
                long timestamp = Stopwatch.GetTimestamp();
                TimeSpan before = gameTime.ElapsedGameTime;
                LoadTimeDiscard.UpdateStarting();
                probe.UpdateStartingReset(timestamp, before, gameTime.ElapsedGameTime);
            }
            else
            {
                LoadTimeDiscard.UpdateStarting();
            }
#else
            LoadTimeDiscard.UpdateStarting();
#endif

            if (RuntimeContext.WindowInputSource is FrameCachedWindowInputSource { CaptureAutomatically: true } frameCachedWindowInputSource)
            {
                frameCachedWindowInputSource.CaptureFrameInput();
            }

            // From here the update runs at the simulated time: nothing while paused, one fixed step for a step (ADR-0486). The
            // views of the editor keep the real one.
            var realTime = gameTime;
            RealTotalTime = realTime.TotalGameTime;
            gameTime = SimulationClock.BeginFrame(gameTime, GameSettings.PhysicsEngineSettings.FixedTimeStep);
            bool isHalted = SimulationClock.IsFrameHalted;
            UpdateDebugInputCapture();

            // Fire MGUI PreviewUpdate so all ViewRenderHost instances refresh their input state.
            PreviewUpdate?.Invoke(this, gameTime.TotalGameTime);
            UpdateDebugMenu(realTime);
            FrameProfiler.Begin("interface");

            // Update all per-view UI runtimes BEFORE gameplay so the UI has first-chance input.
            // Snapshot Views so that a demo change (ViewManager.Clear inside a button callback)
            // does not throw "Collection was modified" during enumeration.
            _updatedViews.Clear();
            var liveViews = GameManager.ViewManager.Views;
            for (int i = 0; i < liveViews.Count; i++)
            {
                _updatedViews.Add(liveViews[i]);
            }

            for (int i = 0; i < _updatedViews.Count; i++)
            {
                var view = _updatedViews[i];
                SyncUIViewMetrics(view);
                if (!GameManager.GameViews.Contains(view))
                {
                    view.UIView?.Update(realTime);
                }
                else if (!isHalted)
                {
                    view.UIView?.Update(gameTime);
                }
            }

            // No view is held between two frames
            _updatedViews.Clear();

            if (_windowUI != null)
            {
                SyncWindowUIMetrics();
                if (!isHalted)
                {
                    _windowUI.Update(gameTime);
                }
            }

            _updatedWorlds.Clear();
            var views = GameManager.ViewManager.Views;
            for (int i = 0; i < views.Count; i++)
            {
                if (!_updatedWorlds.Contains(views[i].World))
                {
                    _updatedWorlds.Add(views[i].World);
                }
            }

            if (GameManager.CurrentWorld != null && !_updatedWorlds.Contains(GameManager.CurrentWorld))
            {
                _updatedWorlds.Add(GameManager.CurrentWorld);
            }

            for (int i = 0; i < _updatedWorlds.Count; i++)
            {
                var world = _updatedWorlds[i];
                if (!IsGameWorld(world))
                {
                    world.UpdateWorldUI(realTime);
                }
                else if (!isHalted)
                {
                    world.UpdateWorldUI(gameTime);
                }
            }

            _updatedWorlds.Clear();
            FrameProfiler.End();

            GameManager.UpdateWorld(gameTime);

            if (ExecutionPolicy.UseExternalViewManagement)
            {
                CollectUpdateables(Components, _orderedUpdateables);
                for (int i = 0; i < _orderedUpdateables.Count; i++)
                {
                    _orderedUpdateables[i].Update(gameTime);
                }
            }
            else
            {
                base.Update(gameTime);
            }

            // Fire MGUI EndUpdate to finalise frame state in all desktops.
            EndUpdate?.Invoke(this, EventArgs.Empty);

            FrameComputed?.Invoke(this, EventArgs.Empty);

            // Last: the views are no longer walked, so the game can add or remove one.
            if (!isHalted)
            {
                GameInstance?.OnUpdate(GameManager.LastFrameTime);
            }

            SimulationClock.EndFrame();
            FrameProfiler.End();
            EndRecordedUpdate();
        }
        catch when (GameInstance != null && Host == null)
        {
            // The exception leaves the loop and nothing closes the game after it. A host ends its session itself.
            EndGame();
            throw;
        }
        finally
        {
            var debugOverlay = _renderPipeline?.DebugOverlay;
            if (debugOverlay != null)
            {
                debugOverlay.RecordUpdate(Stopwatch.GetElapsedTime(updateStartTimestamp).TotalMilliseconds);
            }
        }
    }

    /*
    protected override bool DrawWorld()
    {
        return base.DrawWorld();
    }
    */

    // The same error comes back at every draw: each kind is written once. Bounded, for messages that vary from frame to frame.
    private void LogDrawErrorOnce(Exception exception)
    {
        _loggedDrawErrors ??= new HashSet<(Type, string)>();
        if (_loggedDrawErrors.Count >= MaxLoggedDrawErrors)
        {
            _loggedDrawErrors.Clear();
        }

        if (_loggedDrawErrors.Add((exception.GetType(), exception.Message)))
        {
            Logs.WriteException(exception);
        }
    }

    internal static void CollectUpdateables(GameComponentCollection components, List<GameComponent> target)
    {
        target.Clear();
        // Insertion sort, stable: equal orders keep the order of registration. Indexed, the enumerator would allocate.
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i] is not IUpdateable { Enabled: true })
            {
                continue;
            }

            var component = (GameComponent)components[i];
            int index = target.Count;
            while (index > 0 && target[index - 1].UpdateOrder > component.UpdateOrder)
            {
                index--;
            }

            target.Insert(index, component);
        }
    }

    internal static void CollectDrawables(GameComponentCollection components, List<IDrawable> target)
    {
        target.Clear();
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i] is not IDrawable { Visible: true } drawable)
            {
                continue;
            }

            int index = target.Count;
            while (index > 0 && target[index - 1].DrawOrder > drawable.DrawOrder)
            {
                index--;
            }

            target.Insert(index, drawable);
        }
    }

    private void OpenRenderScopes()
    {
        var views = GameManager?.ViewManager?.Views;
        if (views == null)
        {
            return;
        }

        for (int index = 0; index < views.Count; index++)
        {
            var world = views[index].World;
            if (world != null && !_renderScopeWorlds.Contains(world))
            {
                _renderScopeWorlds.Add(world);
                world.RuntimeSystems.OpenRenderScopes();
            }
        }
    }

    // ADR-0394: the camera occluders of each drawn world advance once per draw of the game, by its simulated frame time,
    // before any view is drawn.
    private void BeginCameraOcclusionFrame(float elapsedSeconds)
    {
        for (int index = 0; index < _renderScopeWorlds.Count; index++)
        {
            _renderScopeWorlds[index].RuntimeSystems.CameraOccluders.BeginFrame(elapsedSeconds);
        }
    }

    private void CloseRenderScopes()
    {
        for (int index = 0; index < _renderScopeWorlds.Count; index++)
        {
            _renderScopeWorlds[index].RuntimeSystems.CloseRenderScopes();
        }

        _renderScopeWorlds.Clear();
    }

    /// <summary>
    /// Runs for each view just before the render pipeline draws it (<see cref="RenderPipeline.BeforeViewRender"/>): the physics
    /// debug lines and the lens flares of the view, the screen-space 2D layer registered on the view at its order, and the
    /// screen effect overlay told that the view is drawn (ADR-0391).
    /// </summary>
    internal void PrepareViewForRendering(RenderView view)
    {
        PhysicsDebugViewRendererComponent.RenderForView(view);
        DrawEngineDebugFor(view);
        LensFlareRendererComponent.BeginView(view);
        Renderer2DComponent.RegisterOn(view);
        ScreenEffectComponent.BeginView(view);
    }

    protected override void Draw(GameTime gameTime)
    {
        long drawStartTimestamp = Stopwatch.GetTimestamp();
        BeginRecordedDraw();

        try
        {
            FrameProfiler.Begin("draw");
            // ADR-0350: the whole drawing, from the first component to the window UI, sees the drawn state of the entities
            // attached to the render interpolation clocks of the drawn worlds. The scopes are open before the render frames
            // are built, so the cameras follow too.
            OpenRenderScopes();
            // Before any view draws: the skies shown by the previous drawing are kept (ADR-0630).
            if (AssetContentManager != null)
            {
                GeneratedSkies.Trim(AssetContentManager);
            }

            BeginCameraOcclusionFrame(SimulationClock.TakeDrawElapsedSeconds((float)gameTime.ElapsedGameTime.TotalSeconds));
            if (_renderPipeline != null)
            {
                BeginMeasuredGameDraw();

                // ---- Multi-view pipeline path ----
                //
                // Draw order issue: some game components (e.g. UINeoForceManager at DrawOrder=GUIBegin=1)
                // run before the mesh renderer (DrawOrder=MeshComponent=2) and may clear the backbuffer.
                // In the legacy path the mesh renderer draws AFTER them (via base.Draw).
                // In the pipeline path we must do the same: let GUIBegin components run first, THEN
                // render the 3D pipeline, THEN let the remaining components run.
                //
                // We therefore iterate components manually and split at ComponentDrawOrder.MeshComponent.

                var sortedComponents = _orderedDrawables ??= new List<IDrawable>();
                CollectDrawables(Components, sortedComponents);

                // Phase 1 — components whose DrawOrder < MeshComponent (e.g. GUIBegin / UI setup).
                int meshDrawOrder = (int)ComponentDrawOrder.MeshComponent;
                foreach (var component in sortedComponents)
                {
                    if (component.DrawOrder < meshDrawOrder)
                    {
                        component.Draw(gameTime);
                    }
                }

                // Phase 2 — 3D pipeline rendering (fills backbuffer via viewports).
                // A runtime bootstrapper usually creates a presentation view after world load,
                // but zero views is still valid for loading screens or headless/editor flows.
                var views = GameManager.ViewManager.Views;
                if (views.Count == 0)
                {
                    // Safety net: no world loaded yet — just clear the screen.
                    GraphicsDevice.Clear(Color.Black);
                }
                else
                {
                    ClearVirtualResolutionBands(views);
                    _renderPipeline.Render(views, (float)gameTime.ElapsedGameTime.TotalSeconds);
                }

                // Hook for derived classes to draw overlays after the pipeline
                // (e.g. SpriteBatch.Draw for render-to-texture thumbnails)
                AfterRenderPipeline(gameTime);

                // Phase 3 — remaining components (renderer fallbacks see empty queues,
                // Line3d, PhysicsDebug, Axis, UI EndDraw, etc.).
                foreach (var component in sortedComponents)
                {
                    if (component.DrawOrder >= meshDrawOrder)
                    {
                        component.Draw(gameTime);
                    }
                }

                // Window-level UI (ADR-0070): drawn last, over everything, on its own surface. Every state the UI
                // changes is restored, as the pipeline does for each view, so the next frame starts from the state the
                // pipeline expects.
                if (_windowUI != null && !IsInterfaceHidden)
                {
                    using var guard = new GraphicsStateGuard(GraphicsDevice);
                    _windowUISurface.Apply(GraphicsDevice);
                    FrameProfiler.Begin("ui");
                    _windowUI.Draw();
                    FrameProfiler.End();
                }

                EndMeasuredGameDraw();
                ShowFrameToRemote(withTools: false);
                DrawDebugMenu();
                EndMeasuredToolDraw();
                ShowFrameToRemote(withTools: true);
            }

            FrameProfiler.End();
        }
        //  A play session of the editor lets the error out, once the finally below ran, and stops on it
        catch (Exception e) when (!ExecutionPolicy.PropagatesDrawExceptions)
        {
            LogDrawErrorOnce(e);
        }
        finally
        {
            CloseRenderScopes();
            EndRecordedFrame();
            var debugOverlay = _renderPipeline?.DebugOverlay;
            if (debugOverlay != null)
            {
                debugOverlay.RecordDraw(
                    Stopwatch.GetElapsedTime(drawStartTimestamp).TotalMilliseconds,
                    (float)gameTime.ElapsedGameTime.TotalSeconds);
            }
        }
    }

    /// <summary>Here and not at the end of <see cref="Draw"/>: the presentation is part of what the first frame costs.</summary>
    protected override void EndDraw()
    {
        base.EndDraw();
        LoadTimeDiscard.FramePresented();

#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        StartupUpdateProbe?.FramePresented();
#endif

        // After the presentation and its measure: the wait of the cap is not part of what the frame costs.
        _displayRate.EndFrame();
    }

    /// <summary>
    /// With a virtual resolution whose image does not cover the window, clears the WHOLE back buffer to black before
    /// the views draw, every frame (ADR-0048). The view then only paints its own rectangle.
    /// </summary>
    private void ClearVirtualResolutionBands(IReadOnlyList<RenderView> views)
    {
        var pp = GraphicsDevice.PresentationParameters;
        if (!VirtualResolutionRuntime.ShouldClearBands(views, ActiveVirtualResolution, pp.BackBufferWidth, pp.BackBufferHeight))
        {
            return;
        }

        // GraphicsDevice.Clear is not guaranteed to ignore the viewport the previous frame left behind.
        var previousViewport = GraphicsDevice.Viewport;
        GraphicsDevice.Viewport = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
        GraphicsDevice.Clear(Color.Black);
        GraphicsDevice.Viewport = previousViewport;
    }

    /// <summary>
    /// The UI installed with <see cref="SetWindowUI"/>, outside every view (ADR-0070), or null.
    /// </summary>
    public IUIViewRuntime WindowUI => _windowUI;

    /// <summary>
    /// Installs a UI that belongs to no view (ADR-0070), e.g. a panel beside the scene whose views are kept out of its
    /// rectangle by <see cref="ViewManager.LayoutInsets"/>. It is updated right after the per-view UIs, drawn on
    /// <paramref name="surface"/> after everything else, and <see cref="InputRouter"/> counts its pointer and keyboard
    /// state for every view. Replaces any previous window-level UI. The caller keeps ownership (the game never disposes
    /// it) and keeps its keyboard focus consistent: nothing in the engine takes focus away from it.
    /// </summary>
    public void SetWindowUI(IUIViewRuntime ui, IRenderSurface surface)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(surface);

        _windowUI = ui;
        _windowUISurface = surface;
        if (InputComponent?.InputRouter != null)
        {
            InputComponent.InputRouter.WindowUI = ui;
        }

        SyncWindowUIMetrics();
    }

    /// <summary>Removes the window-level UI installed with <see cref="SetWindowUI"/>, without disposing it.</summary>
    public void ClearWindowUI()
    {
        _windowUI = null;
        _windowUISurface = null;
        if (InputComponent?.InputRouter != null)
        {
            InputComponent.InputRouter.WindowUI = null;
        }
    }

    /// <summary>The window-level UI's metrics, computed from its surface as <see cref="SyncUIViewMetrics"/> does for a view.</summary>
    private void SyncWindowUIMetrics()
    {
        var area = _windowUISurface.ViewportRect;
        var metrics = _windowUIScaler.ComputeMetrics(new Point(Math.Max(1, area.Width), Math.Max(1, area.Height)));
        _windowUI.UpdateMetrics(metrics);
    }

    /// <summary>
    /// Called after the render pipeline has run (and before game components are drawn).
    /// Override in derived classes to add overlay rendering (SpriteBatch, etc.).
    /// </summary>
    protected virtual void AfterRenderPipeline(GameTime gameTime)
    {
    }

    /// <summary>
    /// Clears the current world when the game closes (ADR-0253), once and before anything it uses is released, then ends the
    /// game instance and stops the plugins of the project (ADR-0406).
    /// MonoGame 3.8.5.1 closes in this order: <c>OnExiting</c> (which a handler can cancel), <c>UnloadContent</c>, then, when
    /// the caller disposes the game, <see cref="Dispose(bool)"/> - game components (audio, physics, renderers), the content
    /// manager, the graphics device. This runs after the exit is confirmed and before any of that, so <c>OnEndPlay</c> and
    /// <c>Detach</c> still find their services. A hosted editor game never goes through here: the editor calls
    /// <c>Initialize</c>, <c>Update</c> and <c>Draw</c> on it and never closes it: the editor clears its worlds itself when it closes (<c>EditorWorldSleepService.CloseWorlds</c>, ADR-0259).
    /// A failure is logged and does not stop the close: the services are still released.
    /// </summary>
    protected override void UnloadContent()
    {
        EndGame();
        DisposeDebugMenu();
        StopPlugins();
        base.UnloadContent();
    }

    // After the world and the game instance, whose code may be of a plugin, and before the content: the reverse of the start.
    private static void StopPlugins()
    {
        try
        {
            GameSettings.PluginManager.StopForExit();
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }

    /// <summary>Releases what the render pipeline generated (image-based-lighting textures, BRDF table) before the device goes away.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderPipeline?.Dispose();
            // After the pipeline, which gives targets back; those still acquired stay their owners' (ADR-0244).
            RenderTargetPool?.DisposeAll();
            GameSettings.PluginAssets.Detach(AssetContentManager);
        }

        base.Dispose(disposing);
    }

    // ---- Per-view UI runtime lifecycle ----

    /// <summary>
    /// Automatically creates a UI runtime for every newly registered view.
    /// Subscribed to <see cref="ViewManager.ViewAdded"/> in <see cref="Initialize"/>.
    /// </summary>
    private void OnViewAddedCreateUIRuntime(RenderView view)
    {
        view.UIView = UIViewRuntimeFactory.Create(this, view.Surface, RuntimeContext);
        if (view.UIView is UIRoot root)
        {
            root.View = view;
        }

        view.UICompositionService ??= DefaultUICompositionService;
        SyncUIViewMetrics(view);
    }

    /// <summary>Gives a registered view a new interface, without the screens of the previous one.</summary>
    internal void RecreateViewUI(RenderView view)
    {
        var previous = view.UIView;
        view.UIView = null;
        try
        {
            previous?.Dispose();
        }
        finally
        {
            OnViewAddedCreateUIRuntime(view);
        }
    }

    /// <summary>
    /// Disposes the hosted UI runtime when its view is removed from the manager.
    /// </summary>
    private void OnViewRemovedDisposeUIRuntime(RenderView view)
    {
        view.UIView?.Dispose();
        view.UIView = null;

        // ADR-0087: the target a buffered default view owns goes with the view (world change, removal).
        VirtualResolutionRuntime.ReleaseOwnedPresentation(view);
    }

    private static void SyncUIViewMetrics(RenderView view)
    {
        if (view.UIView == null)
        {
            return;
        }

        Point viewportSize;
        if (view.Host != null)
        {
            viewportSize = new Point(Math.Max(1, view.Host.Width), Math.Max(1, view.Host.Height));
        }
        else
        {
            var viewport = view.Surface.ViewportRect;
            viewportSize = new Point(Math.Max(1, viewport.Width), Math.Max(1, viewport.Height));
        }

        var metrics = view.UIScaler.ComputeMetrics(viewportSize, view.UISafeAreaInset);
        view.UIView.UpdateMetrics(metrics);
    }

    public MaterialHotReloadMetrics ReloadMaterialAsset(Guid materialAssetId)
        => ReloadMaterialAsset(materialAssetId, null);

    /// <summary>
    /// Shows the files of models that changed on disk (ADR-0515): images, textures, materials, skeletons, geometry, clips and
    /// models whose id is in <paramref name="assetIds"/>, and the cached assets made of them, are read again and given to the
    /// components of the current world and of the worlds of the views. Call it between two frames. A running animation starts
    /// over. Old instances are freed once nobody holds them.
    /// Do not call it during Play: the edit world sleeps outside the current world and the views, so it is not reloaded and
    /// keeps materials whose old textures are freed at the next collection.
    /// </summary>
    /// <exception cref="Exception">A new file cannot be loaded; the old instances stay in use. A component that cannot take
    /// its new model is left without one and logged, without an exception.</exception>
    public void ReloadModelAssets(IReadOnlyCollection<Guid> assetIds)
    {
        ArgumentNullException.ThrowIfNull(assetIds);

        var worlds = GetShownWorlds();

        // A changed material also changes those that inherit from it.
        var changedIds = new HashSet<Guid>(assetIds);
        foreach (Guid id in assetIds)
        {
            if (ModelAssetReloader.IsMaterial(AssetContentManager, id))
            {
                _materialDependencyIndex.RefreshMaterialDependency(id);
                changedIds.UnionWith(_materialDependencyIndex.GetAffectedMaterialAssetIds(id));
            }
        }

        ModelAssetReloader.Reload(AssetContentManager, changedIds, worlds);
        InvalidateAllViews();
    }

    /// <summary>
    /// Replaces the cached instance of the <c>.textureFlipbooks</c> asset <paramref name="assetId"/> (ADR-0649). An editor
    /// operation, between two frames.
    /// </summary>
    /// <param name="refreshShownWorlds">
    /// False while a Play session runs: the components already in a world keep their list, later loads take the new one.
    /// </param>
    public void ReloadTextureFlipbooksAsset(Guid assetId, Animations.TextureFlipbooksAsset replacement, bool refreshShownWorlds = true)
    {
        var worlds = refreshShownWorlds ? GetShownWorlds() : new List<CasaEngine.Framework.Scene.World.World>();
        TextureFlipbooksReloader.Reload(AssetContentManager, assetId, replacement, worlds);
        InvalidateAllViews();
    }

    public ParticleHotReloadMetrics ReloadParticleAsset(Guid particleAssetId)
        => ReloadParticleAsset(particleAssetId, null);

    public SpriteHotReloadMetrics ReloadSpriteAsset(Guid spriteAssetId)
        => ReloadSpriteAsset(spriteAssetId, null);

    public ParticleHotReloadMetrics ReloadParticleAsset(Guid particleAssetId, ParticleEffectAsset authoringParticleAsset)
    {
        if (particleAssetId == Guid.Empty)
        {
            return default;
        }

        var stopwatch = Stopwatch.StartNew();
        ParticleEffectAsset particleAsset = ResolveParticleAssetForHotReload(particleAssetId, authoringParticleAsset);
        CacheParticleAssetForHotReload(particleAssetId, particleAsset);
        int refreshedComponentCount = RefreshLoadedParticleSystems(particleAssetId, particleAsset);
        int invalidatedViewCount = InvalidateAllViews();
        stopwatch.Stop();

        var hotReloadMetrics = new ParticleHotReloadMetrics(
            refreshedComponentCount,
            refreshedComponentCount,
            invalidatedViewCount,
            stopwatch.Elapsed.TotalMilliseconds);

        Logs.WriteInfo(
            $"[ParticleHotReload] particle='{particleAssetId}' refreshedParticleSystemComponents={hotReloadMetrics.RefreshedParticleSystemComponentCount} rebuiltRuntimeInstances={hotReloadMetrics.RebuiltRuntimeInstanceCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");

        return hotReloadMetrics;
    }

    public SpriteHotReloadMetrics ReloadSpriteAsset(Guid spriteAssetId, SpriteData authoringSpriteData)
    {
        if (spriteAssetId == Guid.Empty)
        {
            return default;
        }

        var stopwatch = Stopwatch.StartNew();
        SpriteData spriteData = ResolveSpriteAssetForHotReload(spriteAssetId, authoringSpriteData);
        CacheSpriteAssetForHotReload(spriteAssetId, spriteData);
        (int refreshedStaticSpriteComponentCount, int refreshedAnimatedSpriteComponentCount) = RefreshLoadedSprites(spriteAssetId, spriteData);
        int invalidatedViewCount = InvalidateAllViews();
        stopwatch.Stop();

        var hotReloadMetrics = new SpriteHotReloadMetrics(
            refreshedStaticSpriteComponentCount,
            refreshedAnimatedSpriteComponentCount,
            invalidatedViewCount,
            stopwatch.Elapsed.TotalMilliseconds);

        Logs.WriteInfo(
            $"[SpriteHotReload] sprite='{spriteAssetId}' refreshedStaticSprites={hotReloadMetrics.RefreshedStaticSpriteComponentCount} refreshedAnimatedSprites={hotReloadMetrics.RefreshedAnimatedSpriteComponentCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");

        return hotReloadMetrics;
    }

    public ShaderHotReloadMetrics ReloadBuiltInShader(string contentName, byte[] effectByteCode)
    {
        if (string.IsNullOrWhiteSpace(contentName)
            || effectByteCode == null
            || effectByteCode.Length == 0)
        {
            return default;
        }

        string normalizedContentName = BuiltInShaderCatalog.NormalizeContentName(contentName);
        if (!BuiltInShaderCatalog.TryGetByContentName(normalizedContentName, out _))
        {
            return default;
        }

        var stopwatch = Stopwatch.StartNew();
        int reloadedConsumerCount = 0;

        using var baseEffect = new Effect(GraphicsDevice, effectByteCode);

        switch (normalizedContentName)
        {
            case BuiltInShaderCatalog.LitForwardContentName:
            case BuiltInShaderCatalog.UnlitTextureContentName:
            case BuiltInShaderCatalog.LitPbrContentName:
            case BuiltInShaderCatalog.ShadowDepthContentName:
            case BuiltInShaderCatalog.SceneDepthContentName:
            case BuiltInShaderCatalog.SkyCubemapContentName:
                if (MeshRendererComponent is not null
                    && TryReloadBuiltInShaderClone(baseEffect, effect => MeshRendererComponent.TryReloadBuiltInShader(normalizedContentName, effect)))
                {
                    reloadedConsumerCount++;
                }
                break;

            case BuiltInShaderCatalog.SkinEffectContentName:
                if (SkinnedMeshRendererComponent is not null
                    && TryReloadBuiltInShaderClone(baseEffect, effect => SkinnedMeshRendererComponent.TryReloadBuiltInShader(normalizedContentName, effect)))
                {
                    reloadedConsumerCount++;
                }
                break;

            case BuiltInShaderCatalog.SpriteBatchContentName:
                if (SpriteRendererComponent is not null
                    && TryReloadBuiltInShaderClone(baseEffect, effect => SpriteRendererComponent.TryReloadBuiltInShader(normalizedContentName, effect)))
                {
                    reloadedConsumerCount++;
                }
                break;

            case BuiltInShaderCatalog.TonemapContentName:
            case BuiltInShaderCatalog.BloomContentName:
            case BuiltInShaderCatalog.FxaaContentName:
            case BuiltInShaderCatalog.SsaoContentName:
            case BuiltInShaderCatalog.IblConvolutionContentName:
            case BuiltInShaderCatalog.CaptureCoverageContentName:
                if (_renderPipeline is not null
                    && TryReloadBuiltInShaderClone(baseEffect, effect => _renderPipeline.TryReloadBuiltInShader(normalizedContentName, effect)))
                {
                    reloadedConsumerCount++;
                }
                break;

            case BuiltInShaderCatalog.DebugPrimitiveColorContentName:
                if (Line3dRendererComponent is not null
                    && TryReloadBuiltInShaderClone(baseEffect, effect => Line3dRendererComponent.TryReloadBuiltInShader(normalizedContentName, effect)))
                {
                    reloadedConsumerCount++;
                }
                break;
        }

        int invalidatedViewCount = reloadedConsumerCount > 0 ? InvalidateAllViews() : 0;
        stopwatch.Stop();

        var hotReloadMetrics = new ShaderHotReloadMetrics(
            normalizedContentName,
            reloadedConsumerCount,
            invalidatedViewCount,
            stopwatch.Elapsed.TotalMilliseconds);

        if (reloadedConsumerCount > 0)
        {
            Logs.WriteInfo(
                $"[ShaderHotReload] shader='{hotReloadMetrics.ShaderContentName}' reloadedConsumers={hotReloadMetrics.ReloadedConsumerCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");
        }

        return hotReloadMetrics;
    }

    public MaterialHotReloadMetrics ReloadMaterialAsset(Guid materialAssetId, MaterialAsset authoringMaterialAsset)
    {
        if (materialAssetId == Guid.Empty)
        {
            return default;
        }

        var stopwatch = Stopwatch.StartNew();
        _materialDependencyIndex.RefreshMaterialDependency(materialAssetId);
        var affectedMaterialAssetIds = _materialDependencyIndex.GetAffectedMaterialAssetIds(materialAssetId);
        var hotReloadMetrics = ReloadMaterials(affectedMaterialAssetIds, new[] { materialAssetId }, authoringMaterialAsset, stopwatch);

        Logs.WriteInfo(
            $"[MaterialHotReload] material='{materialAssetId}' affectedMaterials={hotReloadMetrics.AffectedMaterialCount} invalidatedRuntimeMaterials={hotReloadMetrics.InvalidatedRuntimeMaterialCount} invalidatedAuthoringMaterials={hotReloadMetrics.InvalidatedAuthoringMaterialCount} refreshedStaticModelComponents={hotReloadMetrics.RefreshedStaticModelComponentCount} recalculatedOverrideSlots={hotReloadMetrics.RecalculatedOverrideSlotCount} authoringCacheHits={hotReloadMetrics.AuthoringMaterialCacheHitCount} authoringCacheMisses={hotReloadMetrics.AuthoringMaterialCacheMissCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");

        return hotReloadMetrics;
    }

    /// <summary>
    /// Shows again the materials of the type of the <c>.matdef</c> file <paramref name="definitionAssetId"/>, and those that
    /// inherit from them, once the type was read again.
    /// </summary>
    public MaterialHotReloadMetrics ReloadMaterialDefinition(Guid definitionAssetId)
    {
        var stopwatch = Stopwatch.StartNew();
        var affectedMaterialAssetIds = _materialDependencyIndex.GetMaterialAssetIdsOfDefinition(definitionAssetId);

        // Their values were read against the previous type: all are read again.
        var hotReloadMetrics = ReloadMaterials(affectedMaterialAssetIds, affectedMaterialAssetIds, null, stopwatch);

        Logs.WriteInfo(
            $"[MaterialHotReload] definition='{definitionAssetId}' affectedMaterials={hotReloadMetrics.AffectedMaterialCount} refreshedStaticModelComponents={hotReloadMetrics.RefreshedStaticModelComponentCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");

        return hotReloadMetrics;
    }

    private MaterialHotReloadMetrics ReloadMaterials(
        HashSet<Guid> affectedMaterialAssetIds,
        IEnumerable<Guid> rereadAuthoringMaterialIds,
        MaterialAsset authoringMaterialAsset,
        Stopwatch stopwatch)
    {
        int invalidatedRuntimeMaterialCount = 0;
        foreach (Guid affectedMaterialId in affectedMaterialAssetIds)
        {
            if (MaterialCache.Invalidate(affectedMaterialId))
            {
                invalidatedRuntimeMaterialCount++;
            }
        }

        int invalidatedAuthoringMaterialCount = 0;
        if (RuntimeContext.MaterialAuthoringCache != null)
        {
            foreach (Guid materialId in rereadAuthoringMaterialIds)
            {
                if (authoringMaterialAsset != null && authoringMaterialAsset.Id == materialId)
                {
                    RuntimeContext.MaterialAuthoringCache.Set(authoringMaterialAsset);
                }
                else if (RuntimeContext.MaterialAuthoringCache.Invalidate(materialId))
                {
                    invalidatedAuthoringMaterialCount++;
                }
            }
        }

        var staticModelHotReloadMetrics = RefreshLoadedStaticModelMaterials(affectedMaterialAssetIds);
        int invalidatedViewCount = InvalidateAllViews();
        stopwatch.Stop();

        var hotReloadMetrics = new MaterialHotReloadMetrics(
            affectedMaterialAssetIds.Count,
            invalidatedRuntimeMaterialCount,
            invalidatedAuthoringMaterialCount,
            staticModelHotReloadMetrics.RefreshedStaticModelComponentCount,
            staticModelHotReloadMetrics.RecalculatedOverrideSlotCount,
            staticModelHotReloadMetrics.AuthoringMaterialCacheHitCount,
            staticModelHotReloadMetrics.AuthoringMaterialCacheMissCount,
            invalidatedViewCount,
            stopwatch.Elapsed.TotalMilliseconds);

        return hotReloadMetrics;
    }

    // The current world, then those of the views, each once: what a reload reaches.
    private List<CasaEngine.Framework.Scene.World.World> GetShownWorlds()
    {
        var worlds = new List<CasaEngine.Framework.Scene.World.World>();
        if (GameManager.CurrentWorld is { } currentWorld)
        {
            worlds.Add(currentWorld);
        }

        foreach (var view in GameManager.ViewManager.Views)
        {
            if (view.World is { } world && !worlds.Contains(world))
            {
                worlds.Add(world);
            }
        }

        return worlds;
    }

    // A world that sleeps is reached by no reload: it takes, when it comes back, the materials reloaded since it went to sleep.
    internal long MaterialReloadStamp { get; private set; }

    private Dictionary<Guid, long> _materialReloadStamps;

    private void NoteReloadedMaterials(ISet<Guid> materialAssetIds)
    {
        _materialReloadStamps ??= new Dictionary<Guid, long>();
        MaterialReloadStamp++;
        foreach (Guid id in materialAssetIds)
        {
            _materialReloadStamps[id] = MaterialReloadStamp;
        }
    }

    /// <summary>Gives a world that comes back the materials reloaded while it slept, before it is drawn.</summary>
    internal void RefreshMaterialsReloadedWhileAsleep(CasaEngine.Framework.Scene.World.World world)
    {
        if (world.MaterialReloadStampAtSleep is not { } stampAtSleep)
        {
            return;
        }

        world.MaterialReloadStampAtSleep = null;
        if (stampAtSleep == MaterialReloadStamp)
        {
            return;
        }

        var materialAssetIds = new HashSet<Guid>();
        foreach (var (id, stamp) in _materialReloadStamps)
        {
            if (stamp > stampAtSleep)
            {
                materialAssetIds.Add(id);
            }
        }

        foreach (var staticModelComponent in EnumerateStaticModels(world))
        {
            staticModelComponent.RefreshResolvedMaterialsDetailed(AssetContentManager, materialAssetIds);
        }
    }

    private StaticModelHotReloadMetrics RefreshLoadedStaticModelMaterials(ISet<Guid> affectedMaterialAssetIds)
    {
        NoteReloadedMaterials(affectedMaterialAssetIds);

        // The cached models first: one that no world shows yet would keep the old material when it is placed.
        foreach (var asset in AssetContentManager.CachedAssets.Values.ToArray())
        {
            if (asset is StaticModel { IsInitialized: true } model)
            {
                model.RefreshResolvedMaterials(AssetContentManager, affectedMaterialAssetIds);
            }
        }

        int refreshedStaticModelComponentCount = 0;
        int recalculatedOverrideSlotCount = 0;
        int authoringMaterialCacheHitCount = 0;
        int authoringMaterialCacheMissCount = 0;

        foreach (var staticModelComponent in GetShownWorlds().SelectMany(EnumerateStaticModels))
        {
            var refreshMetrics = staticModelComponent.RefreshResolvedMaterialsDetailed(AssetContentManager, affectedMaterialAssetIds);
            if (!refreshMetrics.RefreshedAny)
            {
                continue;
            }

            refreshedStaticModelComponentCount++;
            recalculatedOverrideSlotCount += refreshMetrics.RecalculatedOverrideSlotCount;
            authoringMaterialCacheHitCount += refreshMetrics.AuthoringMaterialCacheHitCount;
            authoringMaterialCacheMissCount += refreshMetrics.AuthoringMaterialCacheMissCount;
        }

        return new StaticModelHotReloadMetrics(
            refreshedStaticModelComponentCount,
            recalculatedOverrideSlotCount,
            authoringMaterialCacheHitCount,
            authoringMaterialCacheMissCount);
    }

    // Every static model of the world, each once: an entity holds several, under one another or beside its root.
    private static IEnumerable<StaticModelComponent> EnumerateStaticModels(CasaEngine.Framework.Scene.World.World world)
    {
        foreach (var entity in EnumerateEntities(world.Entities))
        {
            if (entity.RootComponent != null)
            {
                foreach (var model in EnumerateStaticModels(entity.RootComponent))
                {
                    yield return model;
                }
            }

            for (int componentIndex = 0; componentIndex < entity.ComponentList.Count; componentIndex++)
            {
                if (entity.ComponentList[componentIndex] is not SceneComponent component)
                {
                    continue;
                }

                foreach (var model in EnumerateStaticModels(component))
                {
                    yield return model;
                }
            }
        }
    }

    private static IEnumerable<StaticModelComponent> EnumerateStaticModels(SceneComponent sceneComponent)
    {
        if (sceneComponent is StaticModelComponent staticModelComponent)
        {
            yield return staticModelComponent;
        }

        for (int childIndex = 0; childIndex < sceneComponent.Children.Count; childIndex++)
        {
            foreach (var model in EnumerateStaticModels(sceneComponent.Children[childIndex]))
            {
                yield return model;
            }
        }
    }

    private ParticleEffectAsset ResolveParticleAssetForHotReload(Guid particleAssetId, ParticleEffectAsset authoringParticleAsset)
    {
        if (authoringParticleAsset != null
            && (authoringParticleAsset.AssetId == particleAssetId || authoringParticleAsset.Id == particleAssetId))
        {
            return authoringParticleAsset;
        }

        return AssetContentManager.LoadCopy<ParticleEffectAsset>(particleAssetId);
    }

    private SpriteData ResolveSpriteAssetForHotReload(Guid spriteAssetId, SpriteData authoringSpriteData)
    {
        if (authoringSpriteData != null
            && (authoringSpriteData.AssetId == spriteAssetId || authoringSpriteData.Id == spriteAssetId))
        {
            return authoringSpriteData;
        }

        return AssetContentManager.LoadCopy<SpriteData>(spriteAssetId);
    }

    private void CacheParticleAssetForHotReload(Guid particleAssetId, ParticleEffectAsset particleAsset)
    {
        AssetInfo assetInfo = RuntimeContext?.ResolveAssetInfo(particleAssetId) ?? AssetCatalog.Get(particleAssetId);
        if (assetInfo != null)
        {
            particleAsset.AssetId = assetInfo.Id;
            particleAsset.Name = assetInfo.Name;
            particleAsset.FileName = assetInfo.FileName;
        }
        else
        {
            particleAsset.AssetId = particleAssetId;
        }

        // ADR-0037: swap the shared instance in place instead of AddAsset, which used to re-pin a fresh
        // entry every reload. Replace keeps whoever already holds the previous instance untouched.
        AssetContentManager.Replace(particleAssetId, particleAsset);
    }

    private void CacheSpriteAssetForHotReload(Guid spriteAssetId, SpriteData spriteData)
    {
        AssetInfo assetInfo = RuntimeContext?.ResolveAssetInfo(spriteAssetId) ?? AssetCatalog.Get(spriteAssetId);
        if (assetInfo != null)
        {
            spriteData.AssetId = assetInfo.Id;
            spriteData.Name = assetInfo.Name;
            spriteData.FileName = assetInfo.FileName;
        }
        else
        {
            spriteData.AssetId = spriteAssetId;
        }

        AssetContentManager.Replace(spriteAssetId, spriteData);
    }

    private int RefreshLoadedParticleSystems(Guid particleAssetId, ParticleEffectAsset particleAsset)
    {
        int refreshedComponentCount = 0;
        var visitedWorlds = new HashSet<CasaEngine.Framework.Scene.World.World>();

        var currentWorld = GameManager.CurrentWorld;
        if (currentWorld != null && visitedWorlds.Add(currentWorld))
        {
            refreshedComponentCount += RefreshLoadedParticleSystems(currentWorld, particleAssetId, particleAsset);
        }

        foreach (var view in GameManager.ViewManager.Views)
        {
            var world = view.World;
            if (world == null || !visitedWorlds.Add(world))
            {
                continue;
            }

            refreshedComponentCount += RefreshLoadedParticleSystems(world, particleAssetId, particleAsset);
        }

        return refreshedComponentCount;
    }

    private (int RefreshedStaticSpriteComponentCount, int RefreshedAnimatedSpriteComponentCount) RefreshLoadedSprites(Guid spriteAssetId, SpriteData spriteData)
    {
        int refreshedStaticSpriteComponentCount = 0;
        int refreshedAnimatedSpriteComponentCount = 0;
        var visitedWorlds = new HashSet<CasaEngine.Framework.Scene.World.World>();

        var currentWorld = GameManager.CurrentWorld;
        if (currentWorld != null && visitedWorlds.Add(currentWorld))
        {
            (int refreshedStaticCount, int refreshedAnimatedCount) = RefreshLoadedSprites(currentWorld, spriteAssetId, spriteData);
            refreshedStaticSpriteComponentCount += refreshedStaticCount;
            refreshedAnimatedSpriteComponentCount += refreshedAnimatedCount;
        }

        foreach (var view in GameManager.ViewManager.Views)
        {
            var world = view.World;
            if (world == null || !visitedWorlds.Add(world))
            {
                continue;
            }

            (int refreshedStaticCount, int refreshedAnimatedCount) = RefreshLoadedSprites(world, spriteAssetId, spriteData);
            refreshedStaticSpriteComponentCount += refreshedStaticCount;
            refreshedAnimatedSpriteComponentCount += refreshedAnimatedCount;
        }

        return (refreshedStaticSpriteComponentCount, refreshedAnimatedSpriteComponentCount);
    }

    private static (int RefreshedStaticSpriteComponentCount, int RefreshedAnimatedSpriteComponentCount) RefreshLoadedSprites(
        CasaEngine.Framework.Scene.World.World world,
        Guid spriteAssetId,
        SpriteData spriteData)
    {
        int refreshedStaticSpriteComponentCount = 0;
        int refreshedAnimatedSpriteComponentCount = 0;

        foreach (var entity in EnumerateEntities(world.Entities))
        {
            if (entity.RootComponent != null)
            {
                (int refreshedStaticCount, int refreshedAnimatedCount) = RefreshSpriteComponentTree(entity.RootComponent, spriteAssetId, spriteData);
                refreshedStaticSpriteComponentCount += refreshedStaticCount;
                refreshedAnimatedSpriteComponentCount += refreshedAnimatedCount;
            }

            for (int componentIndex = 0; componentIndex < entity.ComponentList.Count; componentIndex++)
            {
                switch (entity.ComponentList[componentIndex])
                {
                    case StaticSpriteComponent staticSpriteComponent when staticSpriteComponent.ReloadSpriteAsset(spriteAssetId, spriteData):
                        refreshedStaticSpriteComponentCount++;
                        break;

                    case AnimatedSpriteComponent animatedSpriteComponent when animatedSpriteComponent.ReloadSpriteAsset(spriteAssetId, spriteData):
                        refreshedAnimatedSpriteComponentCount++;
                        break;
                }
            }
        }

        return (refreshedStaticSpriteComponentCount, refreshedAnimatedSpriteComponentCount);
    }

    private static (int RefreshedStaticSpriteComponentCount, int RefreshedAnimatedSpriteComponentCount) RefreshSpriteComponentTree(
        SceneComponent sceneComponent,
        Guid spriteAssetId,
        SpriteData spriteData)
    {
        int refreshedStaticSpriteComponentCount = 0;
        int refreshedAnimatedSpriteComponentCount = 0;

        switch (sceneComponent)
        {
            case StaticSpriteComponent staticSpriteComponent when staticSpriteComponent.ReloadSpriteAsset(spriteAssetId, spriteData):
                refreshedStaticSpriteComponentCount++;
                break;

            case AnimatedSpriteComponent animatedSpriteComponent when animatedSpriteComponent.ReloadSpriteAsset(spriteAssetId, spriteData):
                refreshedAnimatedSpriteComponentCount++;
                break;
        }

        for (int childIndex = 0; childIndex < sceneComponent.Children.Count; childIndex++)
        {
            (int refreshedStaticCount, int refreshedAnimatedCount) = RefreshSpriteComponentTree(sceneComponent.Children[childIndex], spriteAssetId, spriteData);
            refreshedStaticSpriteComponentCount += refreshedStaticCount;
            refreshedAnimatedSpriteComponentCount += refreshedAnimatedCount;
        }

        return (refreshedStaticSpriteComponentCount, refreshedAnimatedSpriteComponentCount);
    }

    private static int RefreshLoadedParticleSystems(
        CasaEngine.Framework.Scene.World.World world,
        Guid particleAssetId,
        ParticleEffectAsset particleAsset)
    {
        int refreshedComponentCount = 0;
        foreach (var entity in EnumerateEntities(world.Entities))
        {
            if (entity.RootComponent != null)
            {
                refreshedComponentCount += RefreshParticleSystemComponentTree(entity.RootComponent, particleAssetId, particleAsset);
            }

            for (int componentIndex = 0; componentIndex < entity.ComponentList.Count; componentIndex++)
            {
                if (entity.ComponentList[componentIndex] is not ParticleSystemComponent particleSystemComponent)
                {
                    continue;
                }

                if (RefreshParticleSystemComponent(particleSystemComponent, particleAssetId, particleAsset))
                {
                    refreshedComponentCount++;
                }
            }
        }

        return refreshedComponentCount;
    }

    private static int RefreshParticleSystemComponentTree(
        SceneComponent sceneComponent,
        Guid particleAssetId,
        ParticleEffectAsset particleAsset)
    {
        int refreshedComponentCount = 0;
        if (sceneComponent is ParticleSystemComponent particleSystemComponent
            && RefreshParticleSystemComponent(particleSystemComponent, particleAssetId, particleAsset))
        {
            refreshedComponentCount++;
        }

        for (int childIndex = 0; childIndex < sceneComponent.Children.Count; childIndex++)
        {
            refreshedComponentCount += RefreshParticleSystemComponentTree(sceneComponent.Children[childIndex], particleAssetId, particleAsset);
        }

        return refreshedComponentCount;
    }

    private static bool RefreshParticleSystemComponent(
        ParticleSystemComponent particleSystemComponent,
        Guid particleAssetId,
        ParticleEffectAsset particleAsset)
    {
        if (particleSystemComponent.ParticleEffectAssetId != particleAssetId)
        {
            return false;
        }

        particleSystemComponent.SetParticleEffectAsset(particleAsset);
        return true;
    }

    private int InvalidateAllViews()
    {
        int invalidatedViewCount = 0;
        foreach (var view in GameManager.ViewManager.Views)
        {
            view.Invalidate();
            invalidatedViewCount++;
        }

        return invalidatedViewCount;
    }

    private static bool TryReloadBuiltInShaderClone(Effect sourceEffect, Func<Effect, bool> reloadAction)
    {
        Effect effectClone = sourceEffect.Clone();
        bool reloaded = false;

        try
        {
            reloaded = reloadAction(effectClone);
            return reloaded;
        }
        finally
        {
            if (!reloaded)
            {
                effectClone.Dispose();
            }
        }
    }

    private static IEnumerable<Entity> EnumerateEntities(IEnumerable<Entity> entities)
    {
        foreach (var entity in entities)
        {
            yield return entity;

            foreach (var child in EnumerateEntities(entity.Children))
            {
                yield return child;
            }
        }
    }

    public event EventHandler FrameComputed;
}