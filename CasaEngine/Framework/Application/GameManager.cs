
using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI.MGUI;
using Microsoft.Xna.Framework;
using EventArgs = System.EventArgs;
using EventHandler = System.EventHandler;

namespace CasaEngine.Framework.Application;

public class GameManager
{
    private const string ScreenAssetType = "uiscreen";
    private const string WorldAssetType = "world";
    private const string SoundAssetType = "sound";
    private const string FontAssetType = "fnt";
    private const string ButtonsMappingAssetType = "buttonsmapping";
    private const string CutsceneAssetType = "cutscene";
    private const string TextureAssetType = "texture";

    private readonly CasaEngineGame _game;
    private readonly AssetContentManager _assetContentManager;
    private Scene.World.World _currentWorld;
    private string _worldToLoad;
    private bool _isNewWorld;

    // ADR-0293: the world a game gave back with ResumeWorld, waiting for the next UpdateWorld. At most one of this field, a
    // world name and a new world is pending: the last request wins.
    private Scene.World.World _worldToResume;
    private bool _firstScreenOpened;
    private float _scaledTotalTime;
    private float _timeScale = 1f;
    private long _frameIndex;

    // ADR-0260: the views whose camera stopped being active, waiting for the end of the update to look for another one.
    // A list that keeps its capacity: a camera going inactive allocates nothing once it has grown, and a frame without
    // one reads a count.
    private readonly List<RenderView> _viewsToRebind = new(4);

    // Kept up to date when a view is added or removed, never rebuilt per frame.
    private readonly List<RenderView> _gameViews = new(2);
    private readonly List<RenderView> _createdGameViews = new(1);
    private bool _isCreatingGameView;
    private IGameHost _host;

    // The worlds that were current during the session of a host and are not cleared: the game may resume one until the end.
    private readonly List<Scene.World.World> _hostedWorlds = new(2);

    public Scene.World.World CurrentWorld
    {
        get => _currentWorld;
    }

    /// <summary>Manages active render views for the multi-view render pipeline.</summary>
    public ViewManager ViewManager { get; } = new();

    /// <summary>
    /// The views that show the game, in the order they were added: every view when the game owns its window; under a host (the
    /// editor during a play session), the view of the host and those of <see cref="CreateGameView"/>, never a view of the
    /// editor. A game sets their pipeline, their clear color or their debug overlay when a world is ready
    /// (<see cref="GameInstance.OnWorldLoaded"/>): each world starts again from the default look.
    /// </summary>
    public IReadOnlyList<RenderView> GameViews => _gameViews;

    public GameScreenManager ScreenManager { get; }

    /// <summary>The game instance of the running session, or null.</summary>
    internal GameInstance GameInstance { get; set; }

    /// <summary>The time of the last update, as the current world received it.</summary>
    internal FrameTime LastFrameTime { get; private set; }

    /// <summary>What owns the window when the game does not, or null.</summary>
    internal IGameHost Host
    {
        get => _host;
        set
        {
            _host = value;
            _gameViews.Clear();
            foreach (var view in ViewManager.Views)
            {
                if (IsGameView(view))
                {
                    _gameViews.Add(view);
                }
            }
        }
    }

    /// <summary>
    /// Gives the world the current load by name must use instead of the file, or null for the file. The editor gives the
    /// copy of the world it was editing, with its unsaved changes.
    /// </summary>
    internal Func<AssetInfo, Scene.World.World> WorldSourceOverride { get; set; }

    public float TimeScale
    {
        get => _timeScale;
        set
        {
            if (value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "TimeScale cannot be negative.");
            }

            _timeScale = value;
        }
    }

    private void SetCurrentWorld(Scene.World.World world)
    {
        if (ReferenceEquals(_currentWorld, world))
        {
            return;
        }

#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        _game?.StartupUpdateProbe?.StopObserving();
#endif

        if (_currentWorld != null)
        {
            _currentWorld.CameraDeactivated -= OnCameraDeactivated;
        }

        // A change of world drops what was waiting for the old one.
        _viewsToRebind.Clear();
        _currentWorld = world;

        if (world != null)
        {
            world.CameraDeactivated += OnCameraDeactivated;
            if (_host != null)
            {
                KeepHostedWorld(world);
            }
        }
    }

    private void KeepHostedWorld(Scene.World.World world)
    {
        for (int i = _hostedWorlds.Count - 1; i >= 0; i--)
        {
            if (_hostedWorlds[i].IsCleared || ReferenceEquals(_hostedWorlds[i], world))
            {
                _hostedWorlds.RemoveAt(i);
            }
        }

        _hostedWorlds.Add(world);
    }

    /// <summary>Gives the worlds of the session that ends, and forgets them; some may be cleared since.</summary>
    internal Scene.World.World[] TakeHostedWorlds()
    {
        var worlds = _hostedWorlds.ToArray();
        _hostedWorlds.Clear();
        return worlds;
    }

    public GameManager(CasaEngineGame game)
        : this(game, game?.AssetContentManager)
    {
    }

    /// <param name="game">The game, or null in tests.</param>
    /// <param name="assetContentManager">The manager whose unreferenced assets are freed when a world change
    /// starts (ADR-0036); the game's own for the public constructor.</param>
    internal GameManager(CasaEngineGame game, AssetContentManager assetContentManager)
    {
        _game = game;
        _assetContentManager = assetContentManager;
        ScreenManager = new GameScreenManager(ViewManager);
        ScreenManager.DefaultViews = () => _gameViews;
        ViewManager.ViewAdded += OnViewAdded;
        ViewManager.ViewRemoved += OnViewRemoved;
    }

    /// <summary>
    /// Creates a view of the game besides its main view: a second scene, a part of the screen. The engine removes it at the next
    /// world, loaded or resumed, and at the end of the session.
    /// </summary>
    public RenderView CreateGameView(ViewDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        _isCreatingGameView = true;
        try
        {
            ViewManager.TryGetView(ViewManager.CreateView(definition), out var view);
            return view;
        }
        finally
        {
            _isCreatingGameView = false;
        }
    }

    private void OnViewAdded(RenderView view)
    {
        if (_isCreatingGameView)
        {
            _isCreatingGameView = false;
            _createdGameViews.Add(view);
        }

        if (IsGameView(view))
        {
            _gameViews.Add(view);
        }

        SyncPlayerViewAssignments();
    }

    private void OnViewRemoved(RenderView view)
    {
        _createdGameViews.Remove(view);
        _gameViews.Remove(view);
        SyncPlayerViewAssignments();
    }

    private bool IsGameView(RenderView view)
        => _host == null || ReferenceEquals(view, _host.MainView) || _createdGameViews.Contains(view);

    /// <summary>Removes the views made by <see cref="CreateGameView"/>.</summary>
    internal void RemoveCreatedGameViews()
    {
        for (int i = _createdGameViews.Count - 1; i >= 0; i--)
        {
            ViewManager.Remove(_createdGameViews[i]);
        }
    }

    /// <summary>The views of the replaced world go. A host keeps its view: it binds it to the new world.</summary>
    private void RemoveViewsOfReplacedWorld(GameplayExecutionPolicy policy)
    {
        if (_host != null)
        {
            RemoveCreatedGameViews();
        }
        else if (!policy.UseExternalViewManagement)
        {
            ViewManager.Clear();
        }
        else
        {
            return;
        }

        ScreenManager.ForgetState();
    }

    private void BindViewsToWorld(Scene.World.World world, GameplayExecutionPolicy policy, Action<Scene.World.World, ViewManager> bootstrapViews)
    {
        if (_host != null)
        {
            _host.BindWorld(world);
        }
        else if (!policy.UseExternalViewManagement)
        {
            bootstrapViews(world, ViewManager);
        }
    }

    public void EndLoadContent()
    {
        if (_game.ExecutionPolicy.UseExternalViewManagement)
        {
            return;
        }

        // A world the game asked for at its start replaces the first world of the project.
        if (CurrentWorld == null && !HasPendingWorldLoad)
        {
            if (string.IsNullOrWhiteSpace(GameSettings.ProjectSettings.FirstWorldLoaded))
            {
                throw new InvalidOperationException("FirstWorldLoaded is undefined");
            }

            RequestWorld(GameSettings.ProjectSettings.FirstWorldLoaded);
        }
    }

    public void UpdateWorld(GameTime gameTime)
    {
        bool isWorldAskedFor = HasPendingWorldLoad;
        bool isReplacedByTheGame = ChangeWorld(gameTime);

        // Paused: the world asked for is loaded and shown, and its time does not move (ADR-0486).
        if (_game?.SimulationClock.IsFrameHalted == true)
        {
            // What the load made appear enters the world now: its first instant is shown complete.
            if (isWorldAskedFor)
            {
                CurrentWorld?.EnterPendingEntities();
            }

            return;
        }

        AdvanceTime(gameTime, isReplacedByTheGame);
    }

    /// <summary>
    /// What a world change frees: first the sounds the world being left did not use are given back (their files are then
    /// unheld), then every asset nobody holds (ADR-0036).
    /// </summary>
    internal int FreeUnusedAssets()
    {
        _game?.AudioSystemComponent?.Service?.ReleaseUnrequestedClips();
        return _assetContentManager?.CollectUnreferenced() ?? 0;
    }

    /// <summary>Loads or resumes the world asked for. True when the game asked for another one as that one came.</summary>
    private bool ChangeWorld(GameTime gameTime)
    {
        if (HasPendingWorldLoad)
        {
            // ADR-0036: a world change starts. Free what nobody holds any more, before the old world is
            // cleared: its holders still hold what they use, so nothing that crosses the change is freed,
            // and whatever they give back while clearing stays pending until the next world change.
            int freedAssetCount = FreeUnusedAssets();

            // ADR-0037 (P7): visible proof, at Info level, that unreferenced assets are actually freed
            // across a world change.
            Logs.WriteInfo($"World change: {freedAssetCount} unreferenced asset(s) freed.");
        }

        if (_worldToResume != null)
        {
            var worldToResume = _worldToResume;
            _worldToResume = null;
            ResumePendingWorld(worldToResume);
        }

        if (!string.IsNullOrEmpty(_worldToLoad))
        {
            var assetInfo = AssetCatalog.FindByFileName(_worldToLoad);

            // ADR-0313: read before the current world is cleared, so a refused demo world leaves it as it is.
            if (assetInfo != null && RefusesDemoWorlds && IsDemoWorldFile(assetInfo))
            {
                string refusedWorld = _worldToLoad;
                _worldToLoad = null;
                RefuseDemoWorld(refusedWorld);
            }
            else
            {
                // GetByFileName returns null for an unknown file name (AssetCatalog.GetByFileName), so a
                // world path that is not in the catalog used to surface as a NullReferenceException on
                // assetInfo.Id, one frame after whoever asked for the load - with nothing naming the path.
                // Gameplay code can request a world by name (SetWorldToLoad(string)), so the caller needs
                // to be told which path failed. Same exception shape EndLoadContent already uses for an
                // undefined FirstWorldLoaded. Looked up before the current world is cleared, which stays as it is,
                // and the name is forgotten so that the next update does not fail on it again.
                if (assetInfo == null)
                {
                    string unknownWorld = _worldToLoad;
                    _worldToLoad = null;
                    throw new InvalidOperationException($"World not found in the asset catalog: '{unknownWorld}'");
                }

                _currentWorld?.Clear();

                SetCurrentWorld(WorldSourceOverride?.Invoke(assetInfo)
                    ?? _game.AssetContentManager.LoadCopy<Scene.World.World>(assetInfo.Id));
                _worldToLoad = null;
                _isNewWorld = true;
            }
        }

        bool isReplacedByTheGame = false;
        if (_isNewWorld)
        {
#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
            var loadingWorld = CurrentWorld;
#endif
            // ADR-0087: the world's own virtual resolution is in force before its views and screens are built.
            _game.UseWorldVirtualResolution(CurrentWorld);

            // Clear views so the incoming world can register a fresh camera view.
            RemoveViewsOfReplacedWorld(_game.ExecutionPolicy);
            CurrentWorld.LoadContent(_game);
            BindViewsToWorld(CurrentWorld, _game.ExecutionPolicy, BootstrapViewsOfTheGame);

            SyncPlayerViewAssignments();
            CurrentWorld.BeginPlay();

            _isNewWorld = false;
            OnWorldChange();
            GameInstance?.OnWorldLoaded(CurrentWorld);

            // The game asked for another world: this one is already left, and the other is not loaded yet.
            isReplacedByTheGame = HasPendingWorldLoad;
            if (!isReplacedByTheGame)
            {
                WorldLoaded?.Invoke(this, EventArgs.Empty);
                OpenFirstScreen(_game.ExecutionPolicy, GameSettings.ProjectSettings.FirstScreenName, CreateDataDrivenScreen);
            }

#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
            var probe = _game.StartupUpdateProbe;
            if (!_isNewWorld && ReferenceEquals(CurrentWorld, loadingWorld)
                && probe?.BeforeWorldReady(loadingWorld, _game.ExecutionPolicy) == true)
            {
                TimeSpan before = gameTime.ElapsedGameTime;
                DiscardLoadTime(_game.ExecutionPolicy, _game.LoadTimeDiscard);
                probe.WorldReadyReset(before, gameTime.ElapsedGameTime);
            }
            else
            {
                DiscardLoadTime(_game.ExecutionPolicy, _game.LoadTimeDiscard);
            }
#else
            DiscardLoadTime(_game.ExecutionPolicy, _game.LoadTimeDiscard);
#endif
        }

        return isReplacedByTheGame;
    }

    private void AdvanceTime(GameTime gameTime, bool isReplacedByTheGame)
    {
        float unscaledElapsedTime = GameTimeHelper.ConvertElapsedTimeToSeconds(gameTime);
        _scaledTotalTime += unscaledElapsedTime * TimeScale;
        _frameIndex++;

        FrameTime frameTime = GameTimeHelper.CreateFrameTime(gameTime, TimeScale, _scaledTotalTime, _frameIndex);
#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        frameTime = _game?.StartupUpdateProbe?.ObserveUpdate(CurrentWorld, _game.ExecutionPolicy, frameTime) ?? frameTime;
#endif
        LastFrameTime = frameTime;
        if (isReplacedByTheGame)
        {
            return;
        }

        FrameProfiler.Begin("world");
        CurrentWorld?.Update(frameTime);
        FrameProfiler.End();

        // ADR-0260: after the whole update, so that a cascade of disables (a parent entity, a script that switches several
        // cameras) is over and the views only see the final state, and before the draw of the same frame.
        RebindViewsOfInactiveCameras();
    }

    /// <summary>
    /// ADR-0260: a camera of the current world stopped being active. It marks the views that look through it (their world is
    /// the current world), unless the world is being cleared, closed or asleep, or the editor manages the views outside a
    /// session. Reads the views of the game when a camera goes inactive, never per frame.
    /// </summary>
    private void OnCameraDeactivated(CameraComponent camera)
    {
        var world = _currentWorld;
        if (world == null
            || world.SuspendsViewRebinding
            || !RebindsCameras)
        {
            return;
        }

        foreach (var view in _gameViews)
        {
            if (ReferenceEquals(view.Camera, camera) && ReferenceEquals(view.World, world) && !_viewsToRebind.Contains(view))
            {
                _viewsToRebind.Add(view);
            }
        }
    }

    /// <summary>The game finds a camera for its views: when it owns them, and when a host shows them.</summary>
    private bool RebindsCameras => _host != null || !(_game?.ExecutionPolicy?.UseExternalViewManagement ?? false);

    /// <summary>
    /// Moves the views marked by <see cref="OnCameraDeactivated"/> whose camera is still inactive to the first active
    /// camera of the current world (<see cref="ActiveCameraSearch"/>), once. A view that finds none keeps its camera and
    /// logs one warning: a view is marked once per loss of its camera, and its camera has to be active again to be lost
    /// again. A world that is being cleared, asleep (ADR-0259) or managed by the editor changes nothing, and no camera is
    /// ever created here.
    /// </summary>
    internal void RebindViewsOfInactiveCameras()
    {
        if (_viewsToRebind.Count == 0)
        {
            return;
        }

        var world = _currentWorld;
        var canRebind = world != null
            && !world.SuspendsViewRebinding
            && RebindsCameras;

        for (int i = 0; i < _viewsToRebind.Count; i++)
        {
            var view = _viewsToRebind[i];
            if (!canRebind
                || !ReferenceEquals(view.World, world)
                || !ViewManager.TryGetView(view.Id, out var registered)
                || !ReferenceEquals(registered, view)
                || view.Camera == null
                || view.Camera.IsActiveInWorld)
            {
                continue;
            }

            var replacement = ActiveCameraSearch.FindFirstActiveCamera(world);
            if (replacement == null)
            {
                Logs.WriteWarning(
                    $"View '{view.Name}': its camera '{view.Camera.Name}' is not active and world '{world.Name}' has no active camera. The view keeps its camera.");
                continue;
            }

            view.Camera = replacement;
            VirtualResolutionRuntime.FitCameraToView(
                view, replacement, _game?.ScreenSizeWidth ?? 0, _game?.ScreenSizeHeight ?? 0, ViewManager.Views.Count, _game?.ActiveVirtualResolution);
            view.Invalidate();
            Logs.WriteInfo($"View '{view.Name}': moved to the active camera '{replacement.Name}' of world '{world.Name}'.");
        }

        _viewsToRebind.Clear();
    }

    /// <summary>
    /// Opens the project's first screen on the active view, the first time it is called with a name (ADR-0078). The
    /// policy and the factory are parameters because <c>_game</c> is null in tests.
    /// </summary>
    /// <param name="policy">The running policy: under external view management the editor owns the views, so nothing opens unless the policy hosts the UI of the game.</param>
    /// <param name="firstScreenName">The screen asset's id or name; empty opens nothing.</param>
    /// <param name="createScreen">Builds the screen for a view.</param>
    /// <exception cref="InvalidOperationException">A screen is named but no active view hosts a UI.</exception>
    internal void OpenFirstScreen(GameplayExecutionPolicy policy, string firstScreenName, Func<string, IUIViewRuntime, IUIScreen> createScreen)
    {
        if (_firstScreenOpened || string.IsNullOrWhiteSpace(firstScreenName) || !OpensGameUI(policy))
        {
            return;
        }

        var view = GetActiveGameUIView()
            ?? throw new InvalidOperationException($"First screen '{firstScreenName}' needs an active view that hosts a UI, and there is none.");

        _firstScreenOpened = true;
        PushNewScreen(view, createScreen(firstScreenName, view));
    }

    /// <summary>Counts the time and the frames of the worlds from zero, for a new session.</summary>
    internal void ResetTime()
    {
        _scaledTotalTime = 0f;
        _frameIndex = 0;
        LastFrameTime = default;
    }

    /// <summary>Lets the first screen of the project open again, for the next session.</summary>
    internal void RearmFirstScreen() => _firstScreenOpened = false;

    private static bool OpensGameUI(GameplayExecutionPolicy policy) => !policy.UseExternalViewManagement || policy.HostsGameUI;

    /// <summary>Under a host, the view of the host: the active view may be one of the editor.</summary>
    private IUIViewRuntime GetActiveGameUIView() => _host != null ? _host.MainView?.UIView : ViewManager.GetActiveUIView();

    /// <summary>The active view of the game, when it shows <paramref name="world"/>; otherwise null, and null when the editor manages the
    /// views without the interface of the game.</summary>
    internal RenderView GetActiveGameView(Scene.World.World world)
    {
        if (_game == null || !OpensGameUI(_game.ExecutionPolicy))
        {
            return null;
        }

        // Read first: it makes a view that is presented the active one.
        IUIViewRuntime uiView = GetActiveGameUIView();
        RenderView view = _host != null ? _host.MainView : ViewManager.ActiveView;
        return uiView != null && ReferenceEquals(view.World, world) ? view : null;
    }

    /// <summary>
    /// Opens a screen for the <c>OpenScreen</c> cutscene action. Unlike <see cref="OpenFirstScreen"/> it opens on every
    /// call and leaves the one-time opening of <c>FirstScreenName</c> alone. The policy and the factory are parameters
    /// because <c>_game</c> is null in tests.
    /// </summary>
    /// <returns>Null when the screen is open, or when nothing has to open under external view management; otherwise why it cannot open.</returns>
    internal string OpenScreenFromCutscene(GameplayExecutionPolicy policy, string screenName, Func<string, IUIViewRuntime, IUIScreen> createScreen)
        => OpenScreenFromCutscene("OpenScreen", policy, screenName, createScreen, out _, out _);

    /// <summary>
    /// Opens a screen for the <c>PlayVideo</c> cutscene action, and gives back the screen and the view it went on so
    /// that the action can wait on it and remove it. Same failures and same rule under external view management as
    /// <see cref="OpenScreenFromCutscene(GameplayExecutionPolicy, string, Func{string, IUIViewRuntime, IUIScreen})"/>.
    /// </summary>
    /// <param name="screen">The screen that was opened, or null when nothing opened.</param>
    /// <param name="view">The view the screen is on, or null when nothing opened.</param>
    /// <returns>Null when the screen is open, or when nothing has to open under external view management; otherwise why it cannot open.</returns>
    internal string OpenVideoScreenFromCutscene(GameplayExecutionPolicy policy, string screenName, Func<string, IUIViewRuntime, IUIScreen> createScreen, out IUIScreen screen, out IUIViewRuntime view)
        => OpenScreenFromCutscene("PlayVideo", policy, screenName, createScreen, out screen, out view);

    /// <summary>Opens a screen for the <c>PlayVideo</c> cutscene action on the running game.</summary>
    internal string OpenVideoScreenFromCutscene(string screenName, out IUIScreen screen, out IUIViewRuntime view)
    {
        if (_game == null)
        {
            screen = null;
            view = null;
            return "PlayVideo needs a running game, and this manager has none.";
        }

        return OpenVideoScreenFromCutscene(_game.ExecutionPolicy, screenName, CreateDataDrivenScreen, out screen, out view);
    }

    private string OpenScreenFromCutscene(string actionName, GameplayExecutionPolicy policy, string screenName, Func<string, IUIViewRuntime, IUIScreen> createScreen, out IUIScreen screen, out IUIViewRuntime view)
    {
        screen = null;
        view = null;

        if (!OpensGameUI(policy))
        {
            Logs.WriteInfo($"{actionName} '{screenName}' skipped: the editor manages the views.");
            return null;
        }

        if (!IsScreenAsset(screenName))
        {
            return $"{actionName}: no screen asset '{screenName}' is registered in this project.";
        }

        IUIViewRuntime activeView = GetActiveGameUIView();
        if (activeView == null)
        {
            return $"{actionName}: screen '{screenName}' needs an active view that hosts a UI, and there is none.";
        }

        IUIScreen opened = createScreen(screenName, activeView);
        PushNewScreen(activeView, opened);
        screen = opened;
        view = activeView;
        return null;
    }

    /// <summary>Opens a screen for the <c>OpenScreen</c> cutscene action on the running game.</summary>
    internal string OpenScreenFromCutscene(string screenName)
        => _game == null
            ? "OpenScreen needs a running game, and this manager has none."
            : OpenScreenFromCutscene(_game.ExecutionPolicy, screenName, CreateDataDrivenScreen);

    /// <summary>Asks for a world for the <c>ChangeWorld</c> cutscene action; the world loads at the next update.</summary>
    /// <returns>Null when the world is requested; otherwise why it cannot be.</returns>
    internal string RequestWorldFromCutscene(string worldFileName)
    {
        if (!IsWorldAsset(worldFileName))
        {
            return $"ChangeWorld: no world asset '{worldFileName}' is registered in this project.";
        }

        RequestWorld(worldFileName);
        return null;
    }

    /// <summary>The world name waiting for the next <see cref="UpdateWorld"/>, or null.</summary>
    internal string PendingWorldToLoad => _worldToLoad;

    /// <summary>The world waiting to be resumed by the next <see cref="UpdateWorld"/> (ADR-0293), or null.</summary>
    internal Scene.World.World PendingWorldToResume => _worldToResume;

    /// <summary>
    /// Starts the discard of what the new world took to start. Under external view management the editor runs the loop:
    /// this game is never run, so it has no catch-up to stop and no frame that would end the discard.
    /// </summary>
    internal static void DiscardLoadTime(GameplayExecutionPolicy policy, LoadTimeDiscard loadTimeDiscard)
    {
        if (!policy.UseExternalViewManagement)
        {
            loadTimeDiscard.WorldReady();
        }
    }

    /// <summary>A screen that never reached the stack has no one to dispose it.</summary>
    private static void PushNewScreen(IUIViewRuntime view, IUIScreen screen)
    {
        try
        {
            view.PushScreen(screen);
        }
        catch
        {
            (screen as IDisposable)?.Dispose();
            throw;
        }
    }

    private DataDrivenScreen CreateDataDrivenScreen(string assetIdOrName, IUIViewRuntime view)
        => new(_game.AssetContentManager, assetIdOrName, CreateScreenActionContext(view, ReadScreenGameServices()), readFromProjectFile: true);

    private ScreenGameServices ReadScreenGameServices()
        => new(
            () => _game.ScreenEffectComponent.Service,
            _game.ActiveVirtualResolution,
            fontId => _game.UIFonts.Acquire(fontId),
            _game.UIInputMapping != null,
            _game.RequestExit);

    /// <summary>What a data-driven screen asks of the game. <paramref name="game"/> is a parameter because <c>_game</c> is null in tests.</summary>
    internal UIScreenActionContext CreateScreenActionContext(IUIViewRuntime view, ScreenGameServices game)
    {
        // Only a view that reads its UI through a mapping has entries to ask about.
        var root = game.HasUIInputMapping ? view as UIRoot : null;

        return new()
        {
            ScreenExists = IsScreenAsset,
            WorldExists = IsWorldAsset,
            AcquireSound = AcquireSound,
            IsTopScreen = screen => view is UIRoot root && ReferenceEquals(root.ScreenStack.InputScreen, screen),
            OpenScreen = assetIdOrName => PushNewScreen(view, CreateDataDrivenScreen(assetIdOrName, view)),
            CloseScreen = view.RemoveScreen,
            ChangeWorld = RequestWorld,
            PlaySound = PlaySound,
            Quit = game.Quit,
            StartFade = action => StartScreenFade(game.ScreenEffects(), action),
            IsFadeRunning = () => game.ScreenEffects().IsFading,
            DesignResolution = DesignResolutionOf(game.VirtualResolution),
            AcquireFont = assetIdOrName => game.HoldFont(FindFontAsset(assetIdOrName).Id),
            HasUIInputMapping = game.HasUIInputMapping,
            InputExists = root != null ? root.InputExists : null,
            WasInputPressed = root != null ? root.WasInputPressed : null,
        };
    }

    /// <summary>
    /// Starts the fade a checked <c>fade_screen</c> action describes (ADR-0081). The order and the layer go first: they
    /// stay on the service, and the fade must not draw a frame on the previous ones. The order is always set, null when the
    /// action has no <c>sort_order</c>, so the order of an earlier fade never applies silently (ADR-0391).
    /// </summary>
    internal static void StartScreenFade(ScreenEffectService effects, UIScreenActionData action)
    {
        var from = action.From.Value;
        var to = action.To.Value;

        effects.SortOrder = action.SortOrder;
        effects.Layer = action.Layer.Value;
        effects.StartFade(from.R, from.G, from.B, from.A, to.R, to.G, to.B, to.A, action.DurationSeconds.Value, action.BlendMode.Value);
    }

    /// <summary>
    /// The resolution screens are written at (ADR-0079). Only a project that sets <c>ScaleUI</c> has one, and the
    /// editor never does: it manages its own views, so it has no active virtual resolution.
    /// </summary>
    internal static Point? DesignResolutionOf(VirtualResolutionSettings virtualResolution)
        => virtualResolution is { ScaleUI: true } ? new Point(virtualResolution.Width, virtualResolution.Height) : null;

    internal static bool IsScreenAsset(string assetIdOrName) => IsCataloguedAs(FindAsset(assetIdOrName), ScreenAssetType);

    internal static bool IsWorldAsset(string fileName) => IsCataloguedAs(AssetCatalog.FindByFileName(fileName), WorldAssetType);

    /// <summary>
    /// The sound the name or id designates. The type is checked here because <c>SoundAssetLoader</c> would read any
    /// catalogued JSON as a silent sound, and leave that instance in the cache under the id of another asset.
    /// </summary>
    /// <exception cref="InvalidOperationException">The project has no such sound.</exception>
    internal static AssetInfo FindSoundAsset(string assetIdOrName)
    {
        var assetInfo = FindAsset(assetIdOrName);

        return IsCataloguedAs(assetInfo, SoundAssetType)
            ? assetInfo
            : throw new InvalidOperationException($"No sound asset '{assetIdOrName}' is registered in this project.");
    }

    /// <summary>
    /// The bitmap font the name or id designates. The type is checked here because <c>BitmapFontLoader</c> would read
    /// any catalogued text file, and fail on a message that does not name what the screen asked for. A name that lands
    /// on something else is told apart: the catalogue keeps the last asset of a name, so a page PNG named like its
    /// <c>.fnt</c> hides a font that is registered.
    /// </summary>
    /// <exception cref="InvalidOperationException">The project has no such font.</exception>
    internal static AssetInfo FindFontAsset(string assetIdOrName)
    {
        var assetInfo = FindAsset(assetIdOrName);

        if (IsCataloguedAs(assetInfo, FontAssetType))
        {
            return assetInfo;
        }

        throw new InvalidOperationException(assetInfo == null
            ? $"No bitmap font asset '{assetIdOrName}' is registered in this project."
            : $"'{assetIdOrName}' designates '{assetInfo.FileName}', of type '{assetInfo.AssetType}', and not a bitmap font. The catalogue keeps one asset per name, the last it reads: if a font has this name too, a page PNG for instance has to be renamed.");
    }

    /// <summary>The buttons mapping the name or id designates (ADR-0080).</summary>
    /// <exception cref="InvalidOperationException">The project has no such mapping.</exception>
    internal static AssetInfo FindButtonsMappingAsset(string assetIdOrName)
    {
        var assetInfo = FindAsset(assetIdOrName);

        return IsCataloguedAs(assetInfo, ButtonsMappingAssetType)
            ? assetInfo
            : throw new InvalidOperationException($"No buttons mapping asset '{assetIdOrName}' is registered in this project.");
    }

    /// <summary>The cutscene the name or id designates.</summary>
    /// <exception cref="InvalidOperationException">The project has no such cutscene.</exception>
    internal static AssetInfo FindCutsceneAsset(string assetIdOrName)
    {
        var assetInfo = FindAsset(assetIdOrName);

        return IsCataloguedAs(assetInfo, CutsceneAssetType)
            ? assetInfo
            : throw new InvalidOperationException($"No cutscene asset '{assetIdOrName}' is registered in this project.");
    }

    /// <summary>The texture asset (<c>.texture</c>) the name or id designates, for the mask of a screen transition (ADR-0343).</summary>
    /// <exception cref="InvalidOperationException">The project has no such texture.</exception>
    internal static AssetInfo FindTextureAsset(string assetIdOrName)
    {
        var assetInfo = FindAsset(assetIdOrName);

        return IsCataloguedAs(assetInfo, TextureAssetType)
            ? assetInfo
            : throw new InvalidOperationException($"No texture asset '{assetIdOrName}' is registered in this project.");
    }

    private static AssetInfo FindAsset(string assetIdOrName)
        => Guid.TryParse(assetIdOrName, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Find(assetIdOrName);

    private static bool IsCataloguedAs(AssetInfo assetInfo, string assetType)
        => assetInfo != null && string.Equals(assetInfo.AssetType, assetType, StringComparison.OrdinalIgnoreCase);

    private AssetHandle<SoundAsset> AcquireSound(string assetIdOrName)
        => _game.AssetContentManager.Acquire<SoundAsset>(FindSoundAsset(assetIdOrName).Id);

    private void PlaySound(SoundAsset sound)
    {
        _game.AudioSystemComponent?.Service?.PlaySound(sound);
    }

    /// <summary>
    /// Asks for the world loaded from the file <paramref name="worldNameToLoad"/>; it loads in the next
    /// <see cref="UpdateWorld"/>, and the current world is cleared first. A request made after
    /// <see cref="ResumeWorld"/> cancels the resume (the last request wins; the world to resume stays its caller's).
    /// Under a policy that refuses demo worlds (<see cref="GameplayExecutionPolicy.RefusesDemoWorlds"/>, the game), the
    /// <c>demo_world</c> key of the file is read before the current world is cleared: a demo world (ADR-0313) is not loaded,
    /// an error names it and the current world stays; with no current world, <see cref="UpdateWorld"/> throws.
    /// </summary>
    /// <exception cref="InvalidOperationException">The current world is asleep (<see cref="Scene.World.World.Sleep"/>):
    /// the manager would clear it and it could no longer be resumed (ADR-0293). Install the other world with
    /// <see cref="SetWorldToLoad(Scene.World.World)"/> instead.</exception>
    public void SetWorldToLoad(string worldNameToLoad)
    {
        AssetCatalog.ReportNameLookup(worldNameToLoad);
        RequestWorld(worldNameToLoad);
    }

    /// <summary><see cref="SetWorldToLoad(string)"/> for a name read from a file of the project: never reported.</summary>
    internal void RequestWorld(string worldNameToLoad)
    {
        if (_currentWorld is { IsAsleep: true })
        {
            throw new InvalidOperationException(
                $"The current world '{_currentWorld.Name}' is asleep and would be cleared by a world loaded by name. "
                + "Load the other world yourself and install it with SetWorldToLoad(World), then give the sleeping world back with ResumeWorld.");
        }

        _worldToResume = null;
        _worldToLoad = worldNameToLoad;
    }

    /// <summary>
    /// Makes <paramref name="world"/> the current world; it loads in the next <see cref="UpdateWorld"/>. The world it replaces
    /// is not cleared: the caller keeps ownership of it and clears it (<see cref="Scene.World.World.Clear"/>) when it no longer
    /// needs it (ADR-0253). A world loaded by name (<see cref="SetWorldToLoad(string)"/>) is different: when it comes in, the
    /// manager clears the current world, however that world was installed. The engine clears the current world once, when the game closes; under a host, the end of the session also
    /// clears the replaced worlds nobody cleared. A request made after
    /// <see cref="ResumeWorld"/> cancels the resume (the last request wins).
    /// <para/>
    /// Under a policy that refuses demo worlds (<see cref="GameplayExecutionPolicy.RefusesDemoWorlds"/>, the game), a demo
    /// world (ADR-0313) is not installed: an error names it, nothing else changes and the caller keeps the world.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="InvalidOperationException">A refused demo world while there is no current world.</exception>
    public void SetWorldToLoad(Scene.World.World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (world is { IsDemoWorld: true } && RefusesDemoWorlds)
        {
            RefuseDemoWorld(string.IsNullOrEmpty(world.FileName) ? world.Name : world.FileName);
            return;
        }

        _worldToResume = null;
        _worldToLoad = null;
        SetCurrentWorld(world);
        _isNewWorld = true;
    }

    /// <summary>
    /// True when the game refuses demo worlds (ADR-0313): the policy of the game says so. A manager without a game (tests) is
    /// the game.
    /// </summary>
    private bool RefusesDemoWorlds => _game?.ExecutionPolicy?.RefusesDemoWorlds ?? true;

    /// <summary>
    /// Reads only the <c>demo_world</c> key of a catalogued world file, without loading it. A file that cannot be read gives
    /// false: the load that follows reports it.
    /// </summary>
    private bool IsDemoWorldFile(AssetInfo assetInfo)
    {
        var assets = _assetContentManager ?? _game?.AssetContentManager;
        if (assets == null)
        {
            return false;
        }

        try
        {
            using var reader = File.OpenText(assets.ResolveAssetFullPath(assetInfo.FileName));
            return Scene.World.DemoWorldFlag.ReadFromFile(reader);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// ADR-0313: refuses a demo world under the game's policy. With a current world, an error names the refused world and the
    /// current world stays as it is. With none (the project's first world is a demo world), there is nothing to keep.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no current world.</exception>
    private void RefuseDemoWorld(string worldName)
    {
        if (_currentWorld == null)
        {
            throw new InvalidOperationException(
                $"The world '{worldName}' is a demo world (demo_world): the game does not load it, and there is no other world to keep.");
        }

        Logs.WriteError($"The world '{worldName}' is a demo world (demo_world): the game does not load it; the world '{_currentWorld.Name}' stays.");
    }

    /// <summary>
    /// Gives back a world that was loaded, played and put to sleep (<see cref="Scene.World.World.Sleep"/>) while another
    /// world played, and makes it the current world again (ADR-0293). Unlike <see cref="SetWorldToLoad(Scene.World.World)"/>,
    /// which makes its world current during the call, this one is deferred: it only notes the world, so the current world does
    /// not change during the call and it can be made from the update of the current world or from a screen action. It cancels a pending load (a world given to
    /// <see cref="SetWorldToLoad(Scene.World.World)"/> and not yet loaded is neither loaded nor cleared: its caller keeps it),
    /// and a later <see cref="SetWorldToLoad(string)"/>, <see cref="SetWorldToLoad(Scene.World.World)"/> or
    /// <see cref="RestoreWorld"/> cancels the resume: the last request wins.
    /// <para/>
    /// In the next <see cref="UpdateWorld"/>, as for any world change, the assets nobody holds are freed first (ADR-0036; the
    /// assets a sleeping world holds are held). Then the world becomes the current world, its virtual resolution is put back,
    /// it wakes if it sleeps, it is told the current window size, the views of the replaced world are removed and the
    /// views of the runtime view bootstrapper are built for it (unless the editor manages the views), the view assignments of
    /// the players are synchronised, <see cref="WorldChanged"/> then <see cref="WorldResumed"/> are raised. There is no
    /// <c>LoadContent</c>, no <c>BeginPlay</c>, no <see cref="WorldLoaded"/> and no first screen: the world is as it was
    /// left. The view is the one the bootstrapper builds for the world, not the camera the view had before the sleep.
    /// <para/>
    /// Ownership: the supported sequence is <c>A.Sleep()</c>, <c>SetWorldToLoad(B)</c> with a world B loaded by the caller
    /// (not by name), then <c>ResumeWorld(A)</c>; the caller clears B (<see cref="Scene.World.World.Clear"/>) after
    /// <see cref="WorldResumed"/>. The manager never clears the world it replaces (ADR-0253), including a world loaded by
    /// name: read it from <see cref="CurrentWorld"/> before the resume and clear it afterwards. The caller keeps A while B
    /// plays, and clears A itself if it abandons it or if the game closes while B plays (the engine clears only the current
    /// world).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public void ResumeWorld(Scene.World.World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _worldToLoad = null;
        _isNewWorld = false;
        _worldToResume = world;
    }

    private void ResumePendingWorld(Scene.World.World world)
    {
        if (_game == null)
        {
            throw new InvalidOperationException($"Resuming world '{world.Name}' needs a running game, and this manager has none.");
        }

        ApplyWorldResume(
            world,
            _game.ExecutionPolicy,
            _game.UseWorldVirtualResolution,
            _game.ScreenSizeWidth,
            _game.ScreenSizeHeight,
            BootstrapViewsOfTheGame,
            SyncPlayerViewAssignments);
    }

    private void BootstrapViewsOfTheGame(Scene.World.World world, ViewManager viewManager)
        => _game.RuntimeViewBootstrapper?.BootstrapViews(_game, world, viewManager);

    /// <summary>
    /// The steps of <see cref="ResumeWorld"/> that run in <see cref="UpdateWorld"/> once the assets are collected (ADR-0293).
    /// What a test cannot build, because <c>_game</c> is null there, is a parameter, as for <see cref="OpenFirstScreen"/>.
    /// </summary>
    /// <param name="world">The world to resume.</param>
    /// <param name="policy">The running policy: under external view management the editor owns the views, so they are
    /// neither cleared nor rebuilt.</param>
    /// <param name="useWorldVirtualResolution">Puts the virtual resolution of the world in force (ADR-0087).</param>
    /// <param name="screenWidth">The window width now: it may have changed while the world slept.</param>
    /// <param name="screenHeight">The window height now.</param>
    /// <param name="bootstrapViews">Builds the views of the world once the manager has none.</param>
    /// <param name="syncPlayerViewAssignments">Assigns the views to the players of the world.</param>
    internal void ApplyWorldResume(
        Scene.World.World world,
        GameplayExecutionPolicy policy,
        Action<Scene.World.World> useWorldVirtualResolution,
        int screenWidth,
        int screenHeight,
        Action<Scene.World.World, ViewManager> bootstrapViews,
        Action syncPlayerViewAssignments)
    {
#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        _game?.StartupUpdateProbe?.StopObserving();
#endif
        SetCurrentWorld(world);
        useWorldVirtualResolution(world);
        _game?.RefreshMaterialsReloadedWhileAsleep(world);

        // Before the views: a bootstrapper that looks for an active camera must find the cameras of the world active.
        world.Wake();

        // Before the views too: a camera takes the window size on a resize, and the framing of a virtual resolution, done by
        // the bootstrapper, must come last (CasaEngineGame.OnScreenResized does the same).
        world.OnScreenResized(screenWidth, screenHeight);

        RemoveViewsOfReplacedWorld(policy);
        BindViewsToWorld(world, policy, bootstrapViews);

        syncPlayerViewAssignments();
        OnWorldChange();
        GameInstance?.OnWorldResumed(world);
        if (HasPendingWorldLoad)
        {
            return;
        }

        WorldResumed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Reinstalls an already-loaded world as the current world without running
    /// LoadContent/BeginPlay again. Used by the editor to bring the edit world back
    /// after a play-in-editor session: that world was set aside fully loaded, so the
    /// normal load path would duplicate its entities. The world it replaces is not cleared: the caller keeps
    /// ownership of it (ADR-0253).
    /// </summary>
    public void RestoreWorld(Scene.World.World world)
    {
        ArgumentNullException.ThrowIfNull(world);

#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
        _game?.StartupUpdateProbe?.StopObserving();
#endif
        _worldToLoad = null;
        _isNewWorld = false;
        _worldToResume = null;
        SetCurrentWorld(world);
        _game?.RefreshMaterialsReloadedWhileAsleep(world);
        OnWorldChange();
    }

    /// <summary>
    /// Sets the current world aside without clearing it, and forgets every pending request: the game then starts without a
    /// world, as with the launcher. The caller owns the returned world and installs it again with <see cref="RestoreWorld"/>.
    /// </summary>
    internal Scene.World.World DetachCurrentWorld()
    {
        var world = _currentWorld;
        _worldToLoad = null;
        _isNewWorld = false;
        _worldToResume = null;
        SetCurrentWorld(null);
        return world;
    }

    internal bool HasPendingWorldLoad => _isNewWorld || !string.IsNullOrEmpty(_worldToLoad) || _worldToResume != null;

    /// <summary>
    /// Fired (on all configurations) when a world finishes loading and its views are ready.
    /// Subscribe to push UI screens that depend on a live hosted UI runtime.
    /// </summary>
    public event EventHandler WorldLoaded;

    /// <summary>
    /// Fired at the end of a <see cref="ResumeWorld"/>, once the resumed world is the current world, awake, with the views
    /// the bootstrapper built for it. The views of the replaced world are gone: a game that had opened UI screens on them
    /// opens them again here, and clears the world that was replaced (ADR-0293).
    /// </summary>
    public event EventHandler WorldResumed;

    public void SyncPlayerViewAssignments()
    {
        if (CurrentWorld == null)
        {
            return;
        }

        // No game, or a game without input yet (tests, a resume with no running game): there is nothing to assign.
        var inputRouter = _game?.InputComponent?.InputRouter;
        if (inputRouter == null)
        {
            return;
        }

        foreach (var playerController in CurrentWorld.PlayerControllers)
        {
            var playerIndex = ResolvePlayerIndex(playerController);
            var view = ResolveAssignedView(playerController, playerIndex, inputRouter);

            if (view == null)
            {
                inputRouter.UnassignPlayer(playerIndex);
                playerController.AssignedViewId = ViewId.Empty;
                playerController.UIView = null;
                continue;
            }

            inputRouter.AssignPlayer(playerIndex, view.Id);
            playerController.AssignedViewId = view.Id;
            playerController.UIView = view.UIView;
        }
    }

    public IUIViewRuntime GetPlayerUIView(PlayerController playerController)
    {
        ArgumentNullException.ThrowIfNull(playerController);

        if (!playerController.AssignedViewId.IsEmpty
            && ViewManager.TryGetView(playerController.AssignedViewId, out var assignedView))
        {
            return assignedView.UIView;
        }

        return playerController.UIView;
    }

    private static PlayerIndex ResolvePlayerIndex(PlayerController playerController)
    {
        return playerController.PlayerIndex;
    }

    private RenderView ResolveAssignedView(
        PlayerController playerController,
        PlayerIndex playerIndex,
        InputRouter inputRouter)
    {
        if (!playerController.AssignedViewId.IsEmpty
            && ViewManager.TryGetView(playerController.AssignedViewId, out var existingAssignedView)
            && _gameViews.Contains(existingAssignedView)
            && existingAssignedView.Enabled
            && existingAssignedView.IsVisible)
        {
            return existingAssignedView;
        }

        var routerViewId = inputRouter.GetViewForPlayer(playerIndex);
        if (!routerViewId.IsEmpty
            && ViewManager.TryGetView(routerViewId, out var routerAssignedView)
            && _gameViews.Contains(routerAssignedView)
            && routerAssignedView.Enabled
            && routerAssignedView.IsVisible)
        {
            return routerAssignedView;
        }

        if (_gameViews.Count == 0)
        {
            return null;
        }

        var preferredIndex = Math.Clamp((int)playerIndex, 0, _gameViews.Count - 1);
        return _gameViews[preferredIndex];
    }

    private void OnWorldChange()
    {
        WorldChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler WorldChanged;
}