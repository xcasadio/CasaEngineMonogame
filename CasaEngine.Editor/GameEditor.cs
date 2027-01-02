using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Remote;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Common;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ContextualPanels;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Docking;
using CasaEngine.Editor.Diagnostics;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Materials;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Dependencies;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.EditorServices.Particles;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.EditorServices.Textures;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Editor.ProjectLauncher;
using CasaEngine.Editor.Workspaces;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UI.Backend.MonoGame;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using CasaEngine.Framework.Input;

using FontStashSharp;
using MGUI.Backend.MonoGame;
using CasaEngine.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Core.Tooling;
using MGUI.FontStashSharp;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Text;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.ViewportHandles;
using MGUI.Core.UI.Text;
using Newtonsoft.Json.Linq;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor;

public partial class GameEditor : Game, IObservableUpdate
{
    private readonly record struct AssetDocumentRoute(string Extension, Func<string, bool> TryOpenDocument);

    private sealed class DockResizeAutomationState
    {
        public DockResizeAutomationState(MGDockSplitContainer splitContainer, float[] ratios)
        {
            SplitContainer = splitContainer;
            Ratios = ratios;
        }

        public MGDockSplitContainer SplitContainer { get; }
        public float[] Ratios { get; }
        public int NextRatioIndex { get; set; }
    }

    /// <summary>A screen panel's dirty state and document instance captured right before
    /// <c>--save-project</c> automation calls <see cref="SaveCurrentProject"/>, so the delayed log line can
    /// report whether the save reached it and whether the panel kept its own document instance.</summary>
    private sealed class AutomationSaveProjectRecord
    {
        public AutomationSaveProjectRecord(string panelId, string title, UIScreenDocument documentBeforeSave, bool wasDirtyBeforeSave)
        {
            PanelId = panelId;
            Title = title;
            DocumentBeforeSave = documentBeforeSave;
            WasDirtyBeforeSave = wasDirtyBeforeSave;
        }

        public string PanelId { get; }
        public string Title { get; }
        public UIScreenDocument DocumentBeforeSave { get; }
        public bool WasDirtyBeforeSave { get; }
    }

    private sealed class DockInputDragAutomationState
    {
        public DockInputDragAutomationState(string targetKey, MGDockSplitContainer splitContainer, MouseState[] mouseStates)
        {
            TargetKey = targetKey;
            SplitContainer = splitContainer;
            MouseStates = mouseStates;
        }

        public string TargetKey { get; }
        public MGDockSplitContainer SplitContainer { get; }
        public MouseState[] MouseStates { get; }
        public bool IsStarted { get; set; }

        public int NextFrameIndex { get; set; }
        public int LastLoggedFrameIndex { get; set; }
    }

    private const string EditorLayoutDirectoryName = ".casaeditor";
    private const string EditorLayoutFileName = "layout.editor.json";
    private const string EditorViewportStateFileName = "viewport.editor.json";

    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;

    // ── MGUI core ──────────────────────────────────────────────────────
    private MGDesktop _desktop;
    private FontStashSharpTextEngine _fontStashSharpEngine;
    private bool _isTextEngineAttachedToUIFonts;

    /// <summary>Every question and message of the editor, as MGUI message boxes shown one at a time (ADR-0041).</summary>
    private EditorMessageBoxes _messageBoxes;

    /// <summary>The asynchronous "save before closing?" question of every modifiable document (ADR-0041, ADR-0143).</summary>
    private ModifiedScreenCloseCoordinator _modifiedScreenCloseCoordinator;

    /// <summary>The asynchronous "save before quitting?" question of every modified document and the world (ADR-0041, ADR-0143).</summary>
    private ModifiedScreensExitCoordinator _modifiedScreensExitCoordinator;

    /// <summary>The asynchronous "save before opening another project?" question of every modified document and the world (ADR-0143).</summary>
    private ModifiedDocumentsGate _projectSwitchGate;

    /// <summary>True while the "save before opening another world?" question waits for its answer (ADR-0041).</summary>
    private bool _worldOpenQuestionPending;

    // ── Main editor window ─────────────────────────────────────────────
    private MGWindow _mainWindow;
    private MGDockPanel _rootPanel;
    private MGDockHost _dockHost;
    private MGMenuBar _menuBar;
    private EditorPanelRegistry _panelRegistry;
    private ContextualToolPanelRegistry _contextualToolPanelRegistry;
    private bool _isSyncingContextualToolPanels;
    private readonly ContextualPanelTabs _contextualPanelTabs = new();

    // ── Editor panels ──────────────────────────────────────────────────
    private LoggerEditor _loggerEditor;
    private EngineRuntimeContext _editorRuntimeContext;
    private readonly EditorContextService _editorContext = EditorContextService.Current;
    private readonly EditorHistoryService _editorHistory = EditorHistoryService.Current;
    private readonly EditorDirtyStateService _editorDirtyState = EditorDirtyStateService.Current;
    private HostedEditorGameAdapter _editorRuntime;
    private EditorPlayModeService _playModeService;
    private readonly PlaySelectionKeeper _playSelection = new();

    // The choice of the author for the open project. F5 and the toolbar follow it, a script or a remote client does not.
    private EditorPlayOptions _playOptions = EditorPlayOptions.Default;
    private EditorRemoteControl _remoteControl;
    private EditorPlaySessionController _playSessionController;
    private EditorShaderSourceHotReloadService _shaderSourceHotReloadService;
    private EditorProjectEffectService _projectEffectService;
    private EditorProjectAudioMuteSync _projectAudioMuteSync;
    private EditorProjectAudioMixerSync _projectAudioMixerSync;
    private WorldViewportPanel _worldViewportPanel;
    private EditorViewportViewState? _pendingWorldViewportViewState;
    private MGElement _worldViewportContent;
    private ContextualDockPanelHost _hierarchyPanelHost;
    private MGElement _hierarchyContent;
    private EntitiesPanel _entitiesPanel;
    private MGElement _entitiesContent;
    private EntityAssetHierarchyPanel _entityAssetHierarchyPanel;
    private MGElement _entityAssetHierarchyContent;
    private MaterialHierarchyPanel _materialHierarchyPanel;
    private MGElement _materialHierarchyContent;
    private EffectHierarchyPanel _particleHierarchyPanel;
    private EffectHierarchyPanel _visualEffectHierarchyPanel;
    private ContextualDockPanelHost _inspectorPanelHost;
    private MGElement _inspectorContent;
    private EntityDetailsPanel _entityDetailsPanel;
    private MGElement _entityDetailsContent;
    private EntityDetailsPanel _entityAssetInspectorPanel;
    // Game modes whose default pawn was edited from the world inspector since the last save (ADR-0077).
    private readonly PendingGameModeEdits _pendingGameModeEdits = new();
    private readonly HandleEditingLifecycle _handleEditing = new(EditorHistoryService.Current, PendingSharedAssetEdits.Current);
    private MGElement _entityAssetInspectorContent;
    private MaterialInspectorView _materialInspectorView;
    private MGElement _materialInspectorContent;
    private Animation2dInspectorView _animation2dInspectorView;
    private MGElement _animation2dInspectorContent;
    private Animation2dTimelinePanel _animation2dTimelinePanel;
    private MGElement _animation2dTimelineContent;
    private MGStackPanel _spriteInspectorView;
    private MGStackPanel _assetPreviewInspectorView;
    private AssetPreviewPanel _activeAssetPreviewPanel;
    private MGStackPanel _staticModelInspectorView;
    private StaticModelAssetDocumentPanel _activeStaticModelPanel;
    private MGStackPanel _visualEffectInspectorView;
    private VisualEffectAssetInspectorPanel _activeVisualEffectPanel;
    private MGStackPanel _animationClipInspectorView;
    private AnimationClipPreviewPanel _activeAnimationClipPanel;
    private MGStackPanel _textureInspectorView;
    private TextureAssetDocumentPanel _activeTexturePanel;
    private MGStackPanel _soundInspectorView;
    private SoundAssetInspectorPanel _activeSoundPanel;
    private MGStackPanel _particleInspectorView;
    private ContextualDockPanelHost _toolboxPanelHost;
    private MGElement _toolboxContent;
    private MGElement _spriteHierarchyContent;
    private MGElement _spriteToolboxContent;
    private MGElement _particleToolboxContent;
    private TileMapHierarchyPanel _tileMapHierarchyPanel;
    private CutsceneOutlinerPanel _cutsceneOutlinerPanel;
    private MGElement _cutsceneOutlinerContent;
    private CutsceneDetailsPanel _cutsceneDetailsPanel;
    private MGElement _cutsceneDetailsContent;
    private CutsceneTimelinePanel _cutsceneTimelinePanel;
    private MGElement _cutsceneTimelineContent;
    private VisualEffectTimelinePanel _visualEffectTimelinePanel;
    private ParticleTimelinePanel _particleTimelinePanel;
    private AnimationClipTimelinePanel _animationClipTimelinePanel;
    private MGElement _tileMapHierarchyContent;
    private TileMapInspectorPanel _tileMapInspectorPanel;
    private MGElement _tileMapInspectorContent;
    private MGElement _tileMapToolboxContent;
    private ContentBrowserPanel _contentBrowserPanel;
    private MGElement _contentBrowserContent;
    private bool _wasPointerPressed;
    private readonly Dictionary<string, UIScreenPreviewPanel> _screenPreviewPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _screenPreviewPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MaterialAssetInspectorPanel> _materialInspectorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SpriteAssetInspectorPanel> _spriteInspectorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ParticleAssetInspectorPanel> _particleInspectorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SoundAssetInspectorPanel> _soundInspectorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AssetPreviewPanel> _assetPreviewPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextureAssetDocumentPanel> _textureDocumentPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _textureDocumentPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StaticModelAssetDocumentPanel> _staticModelDocumentPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _staticModelDocumentPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VisualEffectAssetInspectorPanel> _visualEffectDocumentPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _visualEffectDocumentPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _soundInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AudioMixerPanel> _audioMixerPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _audioMixerPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CutsceneAssetInspectorPanel> _cutsceneInspectorPanels = new(StringComparer.Ordinal);
    private readonly CutsceneClipboard _cutsceneClipboard = new();
    private readonly Dictionary<string, Animation2dAssetInspectorPanel> _animation2dInspectorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, EntityAssetEditorPanel> _entityAssetEditorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AnimationClipPreviewPanel> _animationClipPreviewPanels = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _clipsToReloadAfterPlay = new();
    private readonly Dictionary<string, TileMapEditorPanel> _tileMapEditorPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, WorldViewportPanel> _materialViewportPanels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _materialInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _spriteInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _particleInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _cutsceneInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _animation2dInspectorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _entityAssetEditorPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _animationClipPreviewPanelTitles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tileMapEditorPanelTitles = new(StringComparer.Ordinal);
    private MaterialAssetInspectorPanel _activeMaterialInspectorPanel;
    private SpriteAssetInspectorPanel _activeSpriteInspectorPanel;
    private ParticleAssetInspectorPanel _activeParticleInspectorPanel;
    private CutsceneAssetInspectorPanel _activeCutsceneInspectorPanel;
    private Animation2dAssetInspectorPanel _activeAnimation2dInspectorPanel;
    private EntityAssetEditorPanel _activeEntityAssetEditorPanel;
    private TileMapEditorPanel _activeTileMapEditorPanel;
    private IReadOnlyList<AssetDocumentRoute> _assetDocumentRoutes;
    private readonly EditorServices.ScreenEditor.Selection.UIScreenSelectionService _screenSelection = new();
    private readonly Dictionary<string, UICommandStack> _screenCommandStacks = new(StringComparer.Ordinal);
    private UIScreenHierarchyPanel _screenHierarchyPanel;
    private MGElement _screenHierarchyContent;
    private UIScreenInspectorPanel _screenInspectorPanel;
    private MGElement _screenInspectorContent;
    private UIScreenToolboxPanel _screenToolboxPanel;
    private MGElement _screenToolboxContent;
    // tracks the most-recently-opened screen for hierarchy-level edits
    private UIScreenPreviewPanel _activeScreenPreviewPanel;
    private string _nodeClipboard; // JSON-serialized node subtree for copy/paste
    // The attachments to the world that the last cut removed: its pastes give them back.
    private IReadOnlyList<CasaEngine.Framework.UI.MGUI.UIScreenWorldAttachmentData> _nodeClipboardAttachments = [];
    private LogsPanel _logsPanel;
    private MGElement _logsContent;
    private AudioProfilerPanel _audioProfilerPanel;
    private MGElement _audioProfilerContent;
    // True while the "Audio" tool panel is in the dock (docked, floating or hidden in a tab): only then are the meters read.
    private bool _isAudioProfilerPresent;
    private DebugToolsDockPanel _debugToolsPanel;
    private bool _isDebugToolsPresent;
    private EditorPreferencesPanel _editorPreferencesPanel;
    private Action _pendingProjectLauncherAction;
    private FrameCachedWindowInputSource _windowInputSource;

    // Between the devices and the frame cache: what the automation and the remote control replay (ADR-0604).
    private EditorInputReplay _inputReplay;
    private string _editorInputProbePath;
    private int _editorInputProbeFrameIndex;
    private string _lastEditorInputProbeSignature;
    private readonly EditorSelection _editorSelection = EditorSelection.Current;
    private bool _isSynchronizingSelection;
    private readonly EditorAutomationOptions _automationOptions;
    private KeyboardState _previousShortcutKeyboardState;
    private bool _isSavePending;
    private bool _startupAssetOpenAttempted;
    private bool _automationWorldLoaded;
    private bool _automationSelectionApplied;
    private bool _automationSelectionReappliedAfterAssetOpen;
    private bool _automationDiagnosticsCaptured;
    private TimeSpan _automationSelectionAppliedAt;
    private bool _automationPanelActivationApplied;
    private TimeSpan _automationPanelActivatedAt;
    private TimeSpan? _automationStartedAt;
    private bool _automationTimedOut;
    private bool _automationLogsFilterApplied;
    private TimeSpan _automationLogsFilterAppliedAt;
    private bool _automationContentFolderSelectionAttempted;
    private bool _automationContentFolderSelectionApplied;
    private TimeSpan _automationContentFolderSelectionAppliedAt;
    private bool _automationContentScrollAttempted;
    private bool _automationContentScrollApplied;
    private TimeSpan _automationContentScrollAppliedAt;
    private bool _automationAssetOpenAttempted;
    private bool _automationAssetOpened;
    private bool _automationCutscenePlayStarted;
    private TimeSpan _automationCutscenePlayStartedAt;
    private int _automationCutsceneReactivateStep;
    private string _automationCutscenePanelId;
    private bool _automationCutsceneSelectDone;
    private bool _automationCutsceneAddDone;
    private int _automationCutsceneOpIndex;
    private int _automationCutsceneOpWaitFrames;
    private readonly List<string> _automationCutsceneOpResults = new();
    private TimeSpan _automationCutsceneEditedAt;
    private string _automationCutsceneEditResult;
    private int _automationCutsceneSeekIndex;
    private bool _automationCutsceneSeekActive;
    private int _automationCutsceneStepState;
    private bool _automationCutsceneStopDone;
    private int _automationCutsceneBackSteps;
    private bool _automationCutsceneEditSettled;
    private bool _automationCutsceneResumeDone;
    private bool _automationCutsceneSoundDone;
    private bool _automationAnimationClipBlendDone;
    private string _automationAnimationClipBlendResult;
    private string _automationCutsceneSoundResult;
    private bool _automationCutsceneInputDone;
    private int _automationCutsceneInputWaitFrames;
    private string _automationCutsceneInputResult;
    private TimeSpan _automationCutsceneTransportAt;
    private string _automationCutsceneTransportResult;
    private TimeSpan _automationAssetOpenedAt;
    private bool _automationDockResizeCompleted;
    private TimeSpan _automationDockResizeCompletedAt;
    private DockResizeAutomationState _automationDockResizeState;
    private bool _automationDockInputDragCompleted;
    private TimeSpan _automationDockInputDragCompletedAt;
    private DockInputDragAutomationState _automationDockInputDragState;
    private bool _automationParticleCreateAttempted;
    private bool _automationParticleAssetCreated;
    private string _automationCreatedParticleAssetFullPath;
    private string _automationCreatedParticleAssetRelativePath;
    private bool _automationParticleEditAttempted;
    private bool _automationParticleEdited;
    private TimeSpan _automationParticleEditedAt;
    private bool _automationParticleUndoRedoAttempted;
    private bool _automationParticleUndoSucceeded;
    private bool _automationParticleRedoSucceeded;
    private TimeSpan _automationParticleUndoRedoAt;
    private bool _automationParticleDropAttempted;
    private bool _automationParticleDropped;
    private TimeSpan _automationParticleDroppedAt;
    private bool _automationMaterialEditAttempted;
    private bool _automationMaterialEdited;
    private TimeSpan _automationMaterialEditedAt;
    private bool _automationTextureEditAttempted;
    private bool _automationTextureEdited;
    private TimeSpan _automationTextureEditedAt;
    private string _automationTextureEditResult;
    private bool _automationStaticModelEditAttempted;
    private bool _automationStaticModelEdited;
    private TimeSpan _automationStaticModelEditedAt;
    private string _automationStaticModelEditResult;
    private bool _automationScreenEditAttempted;
    private bool _automationScreenEdited;
    private TimeSpan _automationScreenEditedAt;
    // --save-project (T4.4, D13): unlike the material/particle automation options, this one snapshots and
    // restores no file -- proving the save reaches disk is exactly its point, so undoing it here would
    // defeat that. Any real editor launch that uses it is wrapped in its own manifest-based restore by the
    // caller (B6, main session).
    private bool _automationSaveProjectAttempted;
    private int _automationSaveProjectFramesRemaining;
    private bool _automationSaveProjectLogged;
    private TimeSpan _automationSaveProjectLoggedAt;
    private List<AutomationSaveProjectRecord> _automationSaveProjectRecords;
    private readonly Dictionary<string, string> _automationEditedFileSnapshots = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _automationEditedFileByteSnapshots = new(StringComparer.OrdinalIgnoreCase);
    private bool _automationEditedFilesRestored;

    public event EventHandler<TimeSpan> PreviewUpdate;
    public event EventHandler<EventArgs> EndUpdate;

    public GameEditor(EditorAutomationOptions automationOptions = null)
    {
        _automationOptions = automationOptions ?? new EditorAutomationOptions();

        // The editor must never lock the gameplay dll on disk: load it through a
        // shadow copy in a collectible context so it can be rebuilt and reloaded.
        GameSettings.AssemblyManager.AssemblyLoader = EditorScriptAssemblyService.LoadShadowCopy;
        // A project whose scripts were never built has no dll yet: Play builds it, so opening it reports no error.
        GameSettings.AssemblyManager.IsAwaitingFirstBuild = EditorScriptReloadCoordinator.IsAwaitingFirstBuild;
        InitializePluginSupport();
        // Before any project: a game played here never writes the saves of the real one (ADR-0454).
        EditorGameSessionService.SeparateSaveGames(GameSettings.SaveGames);
        BuiltInViewportHandleProviders.RegisterAll(ViewportHandleProviderRegistry.Current);

        _editorHistory.HistoryChanged += OnEditorHistoryChanged;
        _graphics = new GraphicsDeviceManager(this);
        _graphics.GraphicsProfile = GraphicsAdapter.DefaultAdapter.IsProfileSupported(GraphicsProfile.HiDef)
            ? GraphicsProfile.HiDef
            : GraphicsProfile.Reach;
        //  The rounded clips of the UI need a stencil buffer.
        _graphics.PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "CasaEngine Editor";
    }

    protected override void Initialize()
    {
        _graphics.PreferredBackBufferWidth = 1600;
        _graphics.PreferredBackBufferHeight = 900;
        _graphics.ApplyChanges();

        // Load icons early so panel ContentFactory lambdas have textures available
        EditorIcons.Load(Content);

        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _inputReplay = new EditorInputReplay(new MonoGameWindowInputSource(
            () => IsActive,
            () => Window,
            suppressKeyboardWhenInactive: false));
        _windowInputSource = new FrameCachedWindowInputSource(_inputReplay, captureAutomatically: false);
        InitializeEditorInputProbe();
        const string familyName = "JetBrainsMono";
        string ttfDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"Content\fonts\JetBrainsMono"));
        var backend = CasaMonoGameBackendBootstrap.Create(new CasaGameRenderHost<GameEditor>(this), _windowInputSource);
        if (backend.Runtime is not IMonoGameDesktopBackend monoGameBackend)
        {
            throw new InvalidOperationException("Editor desktop requires a MonoGame-backed MGUI runtime.");
        }

        _fontStashSharpEngine = new FontStashSharpTextEngine();

        byte[] arialBytes = File.ReadAllBytes(Path.Combine(ttfDir, "JetBrainsMono-Regular.ttf"));
        FontSystem arialNormal = new FontSystem();
        arialNormal.AddFont(arialBytes);
        _fontStashSharpEngine.AddFontSystem(familyName, CustomFontStyles.Normal, arialNormal, arialBytes);

        FontSystem arialBold = new FontSystem();
        arialBold.AddFont(File.ReadAllBytes(Path.Combine(ttfDir, "JetBrainsMono-Bold.ttf")));
        _fontStashSharpEngine.AddFontSystem(familyName, CustomFontStyles.Bold, arialBold);

        FontSystem arialItalic = new FontSystem();
        arialItalic.AddFont(File.ReadAllBytes(Path.Combine(ttfDir, "JetBrainsMono-BoldItalic.ttf")));
        _fontStashSharpEngine.AddFontSystem(familyName, CustomFontStyles.Italic, arialItalic);

        // Calibrate per-size advance widths to match SpriteFontTextEngine exactly.
        // Must be called after FontSizeScale is set (via AddFontSystem overload above).
        monoGameBackend.FontManager.DefaultFontFamily = familyName;
        _fontStashSharpEngine.MatchSpriteFontSizing(monoGameBackend.FontManager);
        backend.Runtime.TextEngine = _fontStashSharpEngine;

        _desktop = new MGDesktop(backend.Runtime);
        _desktop.FocusedKeyboardHandlerChanged += OnDesktopFocusedKeyboardHandlerChanged;
        _desktop.LoadDefaultResources();
        _messageBoxes = new EditorMessageBoxes(_desktop);
        _modifiedScreenCloseCoordinator = new ModifiedScreenCloseCoordinator(
            isModified: IsDocumentModifiedBeforeClose,
            isAutomationActive: () => _automationOptions.HasAutomation,
            ask: AskSaveBeforeClosingDocument,
            isScreenOpen: IsDocumentAskedBeforeClose,
            trySave: TrySaveDocumentBeforeClose);
        _modifiedScreensExitCoordinator = new ModifiedScreensExitCoordinator(
            modifiedScreenTitles: GetModifiedDocumentTitles,
            isAutomationActive: () => _automationOptions.HasAutomation,
            logAbandonedUnderAutomation: LogDocumentsAbandonedByAutomatedExit,
            ask: AskSaveBeforeQuitting,
            trySaveAll: () => TrySaveAllModifiedDocuments("Exit cancelled: one or more modified documents could not be saved.", "The editor stays open."),
            requestExit: Exit);
        _projectSwitchGate = new ModifiedDocumentsGate(
            modifiedTitles: GetModifiedDocumentTitles,
            isAutomationActive: () => _automationOptions.HasAutomation,
            ask: AskSaveBeforeOpeningProject,
            trySaveAll: () => TrySaveAllModifiedDocuments("Project switch cancelled: one or more modified documents could not be saved.", "The other project was not opened."));

        // Register editor logger
        _loggerEditor = new LoggerEditor();
        Logs.AddLogger(_loggerEditor);
        Logs.AddLogger(new DebugLogger());
        Logs.Verbosity = LogVerbosity.Trace;
        ReportStartOptionErrors();

        ApplyEditorTheme();

        if (_automationOptions.HasAutomation)
        {
            EnsureEditorRuntimeInitialized();
        }

        // Main window (borderless, fills the screen)
        _mainWindow = new MGWindow(_desktop, 0, 0, _graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight)
        {
            WindowStyle = WindowStyle.None,
            BackgroundBrush = _desktop.Theme.GetBackgroundBrush(MGElementType.Window),
            TitleText = string.Empty,
            IsTitleBarVisible = false,
            IsCloseButtonVisible = false,
            IsDraggable = false,
            IsUserResizable = false
        };

        // Resize main window with the game window
        Window.ClientSizeChanged += (s, e) =>
        {
            _mainWindow.Left = 0;
            _mainWindow.Top = 0;
            _mainWindow.WindowWidth = Window.ClientBounds.Width;
            _mainWindow.WindowHeight = Window.ClientBounds.Height;
        };

        // Layout shell: editor chrome is added only once a project has actually been opened.
        _rootPanel = new MGDockPanel(_mainWindow);
        _rootPanel.Name = "EditorRootPanel";
        _mainWindow.SetContent(_rootPanel);

        _desktop.Windows.Add(_mainWindow);

        HookViewportInputCoordination();

        _editorSelection.SelectionChanged += OnEditorSelectionChanged;
        _editorSelection.WorldSelectionChanged += OnEditorWorldSelectionChanged;
        _editorSelection.ComponentSelectionChanged += OnEditorComponentSelectionChanged;
        _screenSelection.SelectionChanged += OnScreenSelectionChanged;
        _screenSelection.MultiSelectionChanged += _ => OnScreenSelectionChanged(_screenSelection.SelectedNodeId);
        _editorDirtyState.DirtyStateChanged += OnDirtyStateChanged;

        EditorProjectAuthoringService.ProjectLoaded += OnProjectLoaded;
        EditorProjectAuthoringService.ProjectClosed += OnProjectClosedDetachAudioMixers;
        EditorProjectAuthoringService.ProjectClosed += OnProjectClosedShutdownProjectEffects;
        EditorProjectAuthoringService.ProjectClosed += OnProjectClosedStopPlugins;
        EditorProjectAuthoringService.ProjectClosed += OnProjectClosedAbandonScriptBuild;
        EditorAssetWriterService.AssetSaved += OnEditorAssetSaved;
        Controls.ComponentEditors.SkinnedMeshComponentEditor.OpenRequested = OpenTextureFlipbooksWithPreview;

        if (_automationOptions.HasProjectPath)
        {
            QueueProjectOpen(_automationOptions.ProjectPath!);
        }
        else
        {
            ShowProjectLauncher();
        }

        base.Initialize();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Companion viewport state only: the docking layout keeps its explicit save command.
            SavePersistedViewportViewState();
            _remoteControl?.Dispose();
            _playSessionController?.ReleaseDebugTools();
            RestoreAutomationEditedFilesIfNeeded();
            EditorAssetWriterService.AssetSaved -= OnEditorAssetSaved;
            Controls.ComponentEditors.SkinnedMeshComponentEditor.OpenRequested = null;
            EditorProjectAuthoringService.ProjectClosed -= OnProjectClosedDetachAudioMixers;
            EditorProjectAuthoringService.ProjectClosed -= OnProjectClosedShutdownProjectEffects;
            EditorProjectAuthoringService.ProjectClosed -= OnProjectClosedStopPlugins;
            EditorProjectAuthoringService.ProjectClosed -= OnProjectClosedAbandonScriptBuild;
            CloseEditorWorlds();
            StopPluginsForExit();
            _shaderSourceHotReloadService?.Dispose();
            _projectEffectService?.Dispose();
            _projectAudioMuteSync?.Dispose();
            if (_projectAudioMixerSync != null)
            {
                _projectAudioMixerSync.ProjectMixerApplied -= OnProjectMixerApplied;
                _projectAudioMixerSync.Dispose();
            }
            if (_desktop?.Runtime is IMonoGameDesktopBackend monoGameBackend
                && monoGameBackend.AssetProvider is CasaUIAssetProvider uiAssetProvider)
            {
                uiAssetProvider.Dispose();
            }
            _editorDirtyState.DirtyStateChanged -= OnDirtyStateChanged;
            if (_dockHost != null)
            {
                _dockHost.ActivePanelChanged -= OnDockHostActivePanelChanged;
                _dockHost.PanelRemoved -= OnDockHostPanelRemoved;
                _dockHost.PanelClosing -= OnDockHostPanelClosing;
                _dockHost.DockLayoutChanged -= OnDockHostLayoutChangedRefreshAudioProfilerPresence;
                _editorContext.ActiveDocumentChanged -= OnActiveDocumentChangedSyncToolPanels;
                _particleHierarchyPanel?.SetSelection(null);
                _visualEffectHierarchyPanel?.SetSelection(null);
                _visualEffectTimelinePanel?.SetDocument(null);
                _animationClipTimelinePanel?.SetDocument(null);
                _particleTimelinePanel?.SetDocument(null);
            }

            foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
            {
                materialInspectorPanel.Dispose();
            }

            foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
            {
                entityAssetEditorPanel.Dispose();
            }

            foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
            {
                animationClipPreviewPanel.Dispose();
            }

            foreach (var tileMapEditorPanel in _tileMapEditorPanels.Values)
            {
                tileMapEditorPanel.Dispose();
            }

            // The hosted runtime is never disposed, so its pool is released here, after the panels (ADR-0244).
            _editorRuntime?.RenderTargetPool?.DisposeAll();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Clears the worlds of the editor before it releases anything they use (ADR-0259): the game ends first if a session runs, then
    /// the edit world, which gives <c>OnEndPlay</c> to their proxies and <c>Detach</c> to their components. Nothing to do when the
    /// editor never created its runtime or has no world. The controller forgets its worlds, so no later stop restores them.
    /// </summary>
    private void CloseEditorWorlds() => EditorPlaySessionController.CloseWorlds(_playSessionController, _editorRuntime);

    private void BuildMenuBar()
    {
        // File menu
        _menuBar.AddItem("File", item =>
        {
            item.Submenu = new MGContextMenu(_mainWindow, null);
            item.Submenu.AddButton("New Project", _ => OpenProjectLauncher(newProject: true));
            item.Submenu.AddButton("Open Project", _ => OpenProjectLauncher());
            item.Submenu.AddSeparator();
            item.Submenu.AddButton("Save", _ => RequestSaveProject());
            item.Submenu.AddSeparator();
            item.Submenu.AddButton("Build Scripts", _ => RebuildScriptsNow());
            item.Submenu.AddButton("Publish Game…", _ => RequestPublishGame());
            item.Submenu.AddSeparator();
            item.Submenu.AddButton("Exit", _ => Exit());
        });

        // Edit menu
        _menuBar.AddItem("Edit", item =>
        {
            item.Submenu = new MGContextMenu(_mainWindow, null)
            {
                ItemsFactory = BuildEditMenu,
            };
        });

        // Windows menu
        _menuBar.AddItem("Windows", item =>
        {
            item.Submenu = new MGContextMenu(_mainWindow, null)
            {
                ItemsFactory = BuildWindowsMenu,
            };
        });

        // Tools menu: remote control for the casa-editor CLI and the MCP server (ADR-0092), off by default.
        _menuBar.AddItem("Tools", item =>
        {
            item.Submenu = new MGContextMenu(_mainWindow, null)
            {
                ItemsFactory = BuildToolsMenu,
            };
        });

        // Help menu
        _menuBar.AddItem("Help", item =>
        {
            item.Submenu = new MGContextMenu(_mainWindow, null);
            item.Submenu.AddButton("About CasaEngine", _ => ShowAbout());
        });
    }

    private void BuildEditMenu(MGContextMenu menu)
    {
        var undoButton = menu.AddButton(BuildHistoryMenuLabel("Undo", _editorHistory.UndoDescription), _ => ExecuteUndo());
        undoButton.IsEnabled = _editorHistory.CanUndo;

        var redoButton = menu.AddButton(BuildHistoryMenuLabel("Redo", _editorHistory.RedoDescription), _ => ExecuteRedo());
        redoButton.IsEnabled = _editorHistory.CanRedo;

        menu.AddSeparator();
        menu.AddButton("Duplicate", _ => ExecuteDuplicate());
        menu.AddSeparator();
        menu.AddButton("Cut", _ => ExecuteCut());
        menu.AddButton("Copy", _ => ExecuteCopy());
        menu.AddButton("Paste", _ => ExecutePaste());
    }

    private void BuildWindowsMenu(MGContextMenu menu)
    {
        menu.AddButton("Audio", _ => OpenAudioProfilerPanel());
        menu.AddButton("Debug Tools", _ => OpenDebugToolsPanel());
        menu.AddButton("Editor Preferences", _ => OpenEditorPreferencesPanel());
        if (GetActiveTimelinePanelId() != null)
        {
            menu.AddButton("Timeline", _ => ShowActiveDocumentTimeline());
        }

        AddPluginPanelItems(menu);
        menu.AddSeparator();
        menu.AddButton("Save Layout", _ => SaveDockLayout());
        menu.AddButton("Load Layout", _ => LoadDockLayout());
        menu.AddSeparator();
        menu.AddButton("Reset Layout", _ => ResetDockLayout());
    }

    private void BuildToolsMenu(MGContextMenu menu)
    {
        var regenerate = menu.AddButton("Regenerate material graphs", _ => RegenerateMaterialGraphs());
        regenerate.IsEnabled = CanRegenerateMaterialGraphs;
        menu.AddSeparator();
        MGContextMenuToggle remoteToggle = menu.AddCheckBox("Remote Control", _remoteControl?.IsRunning == true);
        remoteToggle.OnToggled += (_, isChecked) =>
        {
            if (_remoteControl == null)
            {
                return;
            }

            if (isChecked)
            {
                _remoteControl.Start();
            }
            else
            {
                _remoteControl.Stop();
            }
        };

        AddPluginCommandItems(menu);
    }

    private static string BuildHistoryMenuLabel(string prefix, string description)
        => string.IsNullOrWhiteSpace(description) ? prefix : $"{prefix} {FTTokenizer.EscapeMarkdown(description)}";

    private void SetupInitialDockLayout()
    {
        if (_dockHost == null)
        {
            return;
        }

        _panelRegistry ??= CreatePanelRegistry();
        ResetDockLayoutToDefault();
    }

    private void OnProjectLoaded(object sender, EventArgs e)
    {
        _editorHistory.ClearAll();
        // With the history gone, nothing can read the copies the reimports kept.
        FileReplacement.DeleteKeptCopies();
        _contentBrowserPanel?.ForgetHistoryState();
        _editorDirtyState.ClearAll();
        SynchronizeEditorRuntimeContext();
        LoadPlayOptions();
        _editorSelection.Clear();
        _screenSelection.ClearSelection();
        _activeScreenPreviewPanel = null;
        SetActiveMaterialInspectorPanel(null);
        _editorContext.SetActiveDocument(EditorDocumentContext.Empty);
        _editorContext.ClearSelection();
        _editorHistory.Deactivate();
        _automationWorldLoaded = false;
        _automationSelectionApplied = false;
        _automationSelectionReappliedAfterAssetOpen = false;
        _automationAssetOpenAttempted = false;
        _automationAssetOpened = false;
        _automationCutscenePlayStarted = false;
        _automationCutsceneReactivateStep = 0;
        _automationCutscenePanelId = null;
        _automationCutsceneSelectDone = false;
        _automationCutsceneAddDone = false;
        _automationCutsceneOpIndex = 0;
        _automationCutsceneOpWaitFrames = 0;
        _automationCutsceneOpResults.Clear();
        _automationCutsceneEditResult = null;
        _automationCutsceneSeekIndex = 0;
        _automationCutsceneSeekActive = false;
        _automationCutsceneStepState = 0;
        _automationCutsceneStopDone = false;
        _automationCutsceneBackSteps = 0;
        _automationCutsceneEditSettled = false;
        _automationCutsceneResumeDone = false;
        _automationCutsceneSoundDone = false;
        _automationCutsceneSoundResult = null;
        _automationAnimationClipBlendDone = false;
        _automationAnimationClipBlendResult = null;
        _automationCutsceneInputDone = false;
        _automationCutsceneInputWaitFrames = 0;
        _automationCutsceneInputResult = null;
        _automationCutsceneTransportAt = TimeSpan.Zero;
        _automationCutsceneTransportResult = null;
        _automationParticleCreateAttempted = false;
        _automationParticleAssetCreated = false;
        _automationCreatedParticleAssetFullPath = null;
        _automationCreatedParticleAssetRelativePath = null;
        _automationParticleEditAttempted = false;
        _automationParticleEdited = false;
        _automationParticleUndoRedoAttempted = false;
        _automationDocumentUndoAttempted = false;
        _automationDocumentUndoAt = TimeSpan.Zero;
        _automationParticleUndoSucceeded = false;
        _automationParticleRedoSucceeded = false;
        _automationParticleDropAttempted = false;
        _automationParticleDropped = false;
        _automationMaterialEditAttempted = false;
        _automationMaterialEdited = false;
        _automationTextureEditAttempted = false;
        _automationTextureEdited = false;
        _automationTextureEditResult = null;
        _automationStaticModelEditAttempted = false;
        _automationStaticModelEdited = false;
        _automationStaticModelEditResult = null;
        _automationScreenEditAttempted = false;
        _automationScreenEdited = false;
        _automationSaveProjectAttempted = false;
        _automationSaveProjectFramesRemaining = 0;
        _automationSaveProjectLogged = false;
        _automationSaveProjectRecords = null;
        _automationDiagnosticsCaptured = false;
        PresentLoadedProject();
        ReportOutdatedMaterialGraphs();
        TryOpenStartupAssetIfRequested();
    }

    /// <summary>
    /// ADR-0297: a project is closing, so its source effects are no longer watched and the holds on their last good instances
    /// are given back.
    /// </summary>
    private void OnProjectClosedShutdownProjectEffects(object sender, EventArgs e)
    {
        _projectEffectService?.Shutdown();
    }

    /// <summary>
    /// P49: a project is closing, so no mixing document drives the live mixer any more: the mutes it set are given back, its
    /// applier is dropped and nothing is applied again to the next project.
    /// </summary>
    private void OnProjectClosedDetachAudioMixers(object sender, EventArgs e)
    {
        foreach (var mixerPanel in _audioMixerPanels.Values)
        {
            mixerPanel.DetachLive();
        }
    }

    /// <summary>
    /// P49: the asset of the project (or none) was applied to the live mixer. A document is attached only when it is that asset.
    /// </summary>
    private void OnProjectMixerApplied(object sender, Guid appliedAssetId)
    {
        var applier = _editorRuntime?.AudioSystemComponent?.ProjectMixer?.Applier;
        foreach (var mixerPanel in _audioMixerPanels.Values)
        {
            mixerPanel.UpdateLiveBinding(appliedAssetId, applier);
        }
    }

    private void OnEditorAssetSaved(object sender, EditorAssetSavedEventArgs e)
    {
        if (e.RelativePath.EndsWith(Constants.FileNameExtensions.Sprite, StringComparison.OrdinalIgnoreCase))
        {
            HandleSavedSpriteAsset(e);
            return;
        }

        if (e.RelativePath.EndsWith(Constants.FileNameExtensions.TextureFlipbooks, StringComparison.OrdinalIgnoreCase))
        {
            HandleSavedTextureFlipbooksAsset(e);
            return;
        }

        if (e.RelativePath.EndsWith(Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase))
        {
            HandleSavedParticleAsset(e);
            return;
        }

        if (e.RelativePath.EndsWith(Constants.FileNameExtensions.AudioMixer, StringComparison.OrdinalIgnoreCase))
        {
            // The sound inspectors list the buses of the project's mixer asset: they read it again.
            foreach (var soundInspectorPanel in _soundInspectorPanels.Values)
            {
                soundInspectorPanel.RefreshBusChoices();
            }

            return;
        }

        if (!e.RelativePath.EndsWith(".material", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        MaterialAsset savedMaterialAsset = TryGetSavedMaterialAssetForHotReload(e);
        RefreshSavedMaterialInspectorPanels(e);

        if (_editorRuntime == null)
        {
            return;
        }

        Guid materialAssetId = e.AssetId != Guid.Empty
            ? e.AssetId
            : ResolveCatalogMaterialAssetId(e.RelativePath);
        if (materialAssetId == Guid.Empty)
        {
            return;
        }

        var hotReloadMetrics = savedMaterialAsset != null
            ? _editorRuntime.ReloadMaterialAsset(materialAssetId, savedMaterialAsset)
            : _editorRuntime.ReloadMaterialAsset(materialAssetId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Reloaded material asset='{e.RelativePath}' id='{materialAssetId}' affectedMaterials={hotReloadMetrics.AffectedMaterialCount} invalidatedRuntimeMaterials={hotReloadMetrics.InvalidatedRuntimeMaterialCount} invalidatedAuthoringMaterials={hotReloadMetrics.InvalidatedAuthoringMaterialCount} refreshedStaticModelComponents={hotReloadMetrics.RefreshedStaticModelComponentCount} recalculatedOverrideSlots={hotReloadMetrics.RecalculatedOverrideSlotCount} authoringCacheHits={hotReloadMetrics.AuthoringMaterialCacheHitCount} authoringCacheMisses={hotReloadMetrics.AuthoringMaterialCacheMissCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");
    }

    // A .matdef file changed, or was added to the catalog. A file that cannot be read keeps the last valid type (the
    // registry says why), and nothing is drawn again.
    private void ReloadProjectMaterialDefinition(Guid definitionAssetId)
    {
        if (!MaterialDefinitionRegistry.ReloadProjectDefinition(definitionAssetId, out string failure))
        {
            if (failure != null)
            {
                EditorDiagnosticsBuffer.Append(LogVerbosity.Error, $"[Editor] {failure}");
            }

            return;
        }

        string definitionId = definitionAssetId.ToString();
        MaterialDefinitionEditorRegistry.Default.Forget(definitionId);
        _editorRuntime?.ReloadMaterialDefinition(definitionAssetId);

        foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
        {
            if (!string.Equals(materialInspectorPanel.LoadedMaterialAsset?.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            materialInspectorPanel.CommitPendingEdit();
            if (!materialInspectorPanel.IsDirty)
            {
                ReadMaterialInspectorPanelAgain(materialInspectorPanel);
            }
            else if (materialInspectorPanel.ApplyDefinitionChange()
                     && TryGetMaterialInspectorPanelId(materialInspectorPanel, out var panelId))
            {
                // Its entries may write a value the new type does not take.
                _editorHistory.Clear(new EditorHistoryContext(EditorHistoryContextKind.Material, panelId));
            }
        }

        EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"[Editor] Material definition '{definitionId}' read again.");
    }

    private void HandleSavedSpriteAsset(EditorAssetSavedEventArgs e)
    {
        SpriteData savedSpriteAsset = TryGetSavedSpriteAssetForHotReload(e);
        RefreshSavedSpriteInspectorPanels(e);
        RefreshAnimation2dPreviewPanelsForSavedSprite(e, savedSpriteAsset);
        InvalidateSavedSpriteThumbnail(e);

        if (_editorRuntime == null)
        {
            return;
        }

        Guid spriteAssetId = ResolveCatalogSpriteAssetId(e.RelativePath);
        if (spriteAssetId == Guid.Empty)
        {
            spriteAssetId = e.AssetId;
        }

        if (spriteAssetId == Guid.Empty)
        {
            return;
        }

        var hotReloadMetrics = savedSpriteAsset != null
            ? _editorRuntime.ReloadSpriteAsset(spriteAssetId, savedSpriteAsset)
            : _editorRuntime.ReloadSpriteAsset(spriteAssetId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Reloaded sprite asset='{e.RelativePath}' id='{spriteAssetId}' refreshedStaticSprites={hotReloadMetrics.RefreshedStaticSpriteComponentCount} refreshedAnimatedSprites={hotReloadMetrics.RefreshedAnimatedSpriteComponentCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");
    }

    private void RefreshAnimation2dPreviewPanelsForSavedSprite(EditorAssetSavedEventArgs e, SpriteData savedSpriteAsset)
    {
        Guid spriteAssetId = ResolveCatalogSpriteAssetId(e.RelativePath);
        if (spriteAssetId == Guid.Empty)
        {
            spriteAssetId = e.AssetId;
        }

        if (spriteAssetId == Guid.Empty)
        {
            return;
        }

        foreach (var animation2dInspectorPanel in _animation2dInspectorPanels.Values)
        {
            animation2dInspectorPanel.TryRefreshReferencedSpriteAsset(spriteAssetId, savedSpriteAsset);
        }
    }

    private void HandleSavedParticleAsset(EditorAssetSavedEventArgs e)
    {
        ParticleEffectAsset savedParticleAsset = TryGetSavedParticleAssetForHotReload(e);
        RefreshSavedParticleInspectorPanels(e);

        if (_editorRuntime == null)
        {
            return;
        }

        Guid particleAssetId = ResolveCatalogParticleAssetId(e.RelativePath);
        if (particleAssetId == Guid.Empty)
        {
            particleAssetId = e.AssetId;
        }

        if (particleAssetId == Guid.Empty)
        {
            return;
        }

        var hotReloadMetrics = savedParticleAsset != null
            ? _editorRuntime.ReloadParticleAsset(particleAssetId, savedParticleAsset)
            : _editorRuntime.ReloadParticleAsset(particleAssetId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Reloaded particle asset='{e.RelativePath}' id='{particleAssetId}' refreshedParticleSystemComponents={hotReloadMetrics.RefreshedParticleSystemComponentCount} rebuiltRuntimeInstances={hotReloadMetrics.RebuiltRuntimeInstanceCount} invalidatedViews={hotReloadMetrics.InvalidatedViewCount} elapsedMs={hotReloadMetrics.ElapsedMilliseconds:F2}");
    }

    private void RefreshSavedMaterialInspectorPanels(EditorAssetSavedEventArgs e)
    {
        if (e.SaveSource == EditorAssetSaveSource.MaterialInspectorPanel)
        {
            return;
        }

        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
        {
            if (!IsMatchingMaterialInspectorPanel(materialInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            ReadMaterialInspectorPanelAgain(materialInspectorPanel);
        }
    }

    // A panel with unsaved changes keeps its copy; the history of one read again no longer applies to it.
    private void ReadMaterialInspectorPanelAgain(MaterialAssetInspectorPanel materialInspectorPanel)
    {
        if (materialInspectorPanel.ReloadFromDisk()
            && TryGetMaterialInspectorPanelId(materialInspectorPanel, out var panelId))
        {
            var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Material, panelId);
            _editorHistory.Clear(historyContext);
            _editorDirtyState.MarkSaved(historyContext);
        }

        UpdateDockPanelTitleForMaterialInspector(materialInspectorPanel);
    }

    private void RefreshSavedSpriteInspectorPanels(EditorAssetSavedEventArgs e)
    {
        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
        {
            if (!IsMatchingSpriteInspectorPanel(spriteInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            if (e.SaveSource != EditorAssetSaveSource.SpriteEditorPanel
                && spriteInspectorPanel.ReloadFromDisk()
                && TryGetSpriteInspectorPanelId(spriteInspectorPanel, out var panelId))
            {
                var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId);
                _editorHistory.Clear(historyContext);
                _editorDirtyState.MarkSaved(historyContext);
            }

            UpdateDockPanelTitleForSpriteInspector(spriteInspectorPanel);
        }
    }

    private MaterialAsset TryGetSavedMaterialAssetForHotReload(EditorAssetSavedEventArgs e)
    {
        if (e.SaveSource != EditorAssetSaveSource.MaterialInspectorPanel)
        {
            return null;
        }

        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
        {
            if (!IsMatchingMaterialInspectorPanel(materialInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            if (materialInspectorPanel.LoadedMaterialAsset != null)
            {
                return materialInspectorPanel.LoadedMaterialAsset;
            }
        }

        return null;
    }

    private SpriteData TryGetSavedSpriteAssetForHotReload(EditorAssetSavedEventArgs e)
    {
        if (e.SaveSource != EditorAssetSaveSource.SpriteEditorPanel)
        {
            return null;
        }

        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
        {
            if (!IsMatchingSpriteInspectorPanel(spriteInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            if (spriteInspectorPanel.LoadedSpriteData != null)
            {
                return spriteInspectorPanel.LoadedSpriteData;
            }
        }

        return null;
    }

    private void RefreshSavedParticleInspectorPanels(EditorAssetSavedEventArgs e)
    {
        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
        {
            if (!IsMatchingParticleInspectorPanel(particleInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            if (particleInspectorPanel.ReloadFromDisk()
                && TryGetParticleInspectorPanelId(particleInspectorPanel, out var panelId))
            {
                var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId);
                _editorHistory.Clear(historyContext);
                _editorDirtyState.MarkSaved(historyContext);
            }

            UpdateDockPanelTitleForParticleInspector(particleInspectorPanel);
        }
    }

    private ParticleEffectAsset TryGetSavedParticleAssetForHotReload(EditorAssetSavedEventArgs e)
    {
        if (e.SaveSource != EditorAssetSaveSource.ParticleEffectEditorPanel)
        {
            return null;
        }

        string normalizedRelativePath = NormalizeRelativePath(e.RelativePath);
        foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
        {
            if (!IsMatchingParticleInspectorPanel(particleInspectorPanel, e.AssetId, normalizedRelativePath))
            {
                continue;
            }

            if (particleInspectorPanel.LoadedParticleAsset != null)
            {
                return particleInspectorPanel.LoadedParticleAsset;
            }
        }

        return null;
    }

    private static bool IsMatchingMaterialInspectorPanel(MaterialAssetInspectorPanel materialInspectorPanel, Guid assetId, string normalizedRelativePath)
    {
        var loadedMaterialAsset = materialInspectorPanel.LoadedMaterialAsset;
        if (assetId != Guid.Empty
            && loadedMaterialAsset != null
            && (loadedMaterialAsset.AssetId == assetId || loadedMaterialAsset.Id == assetId))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(materialInspectorPanel.LoadedRelativePath))
        {
            return false;
        }

        return string.Equals(
            NormalizeRelativePath(materialInspectorPanel.LoadedRelativePath),
            normalizedRelativePath,
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMatchingSpriteInspectorPanel(SpriteAssetInspectorPanel spriteInspectorPanel, Guid assetId, string normalizedRelativePath)
    {
        var loadedSpriteData = spriteInspectorPanel.LoadedSpriteData;
        if (assetId != Guid.Empty
            && loadedSpriteData != null
            && (loadedSpriteData.AssetId == assetId || loadedSpriteData.Id == assetId))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(spriteInspectorPanel.LoadedRelativePath))
        {
            return false;
        }

        return string.Equals(
            NormalizeRelativePath(spriteInspectorPanel.LoadedRelativePath),
            normalizedRelativePath,
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMatchingParticleInspectorPanel(ParticleAssetInspectorPanel particleInspectorPanel, Guid assetId, string normalizedRelativePath)
    {
        var loadedParticleAsset = particleInspectorPanel.LoadedParticleAsset;
        if (assetId != Guid.Empty
            && loadedParticleAsset != null
            && (loadedParticleAsset.AssetId == assetId || loadedParticleAsset.Id == assetId))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(particleInspectorPanel.LoadedRelativePath))
        {
            return false;
        }

        return string.Equals(
            NormalizeRelativePath(particleInspectorPanel.LoadedRelativePath),
            normalizedRelativePath,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeRelativePath(string relativePath)
        => relativePath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

    private static Guid ResolveCatalogMaterialAssetId(string relativePath)
    {
        string normalizedRelativePath = NormalizeRelativePath(relativePath);
        var assetInfo = AssetCatalog.GetByFileName(normalizedRelativePath)
                        ?? AssetCatalog.GetByFileName(normalizedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return assetInfo?.Id ?? Guid.Empty;
    }

    private static Guid ResolveCatalogSpriteAssetId(string relativePath)
    {
        string normalizedRelativePath = NormalizeRelativePath(relativePath);
        var assetInfo = AssetCatalog.GetByFileName(normalizedRelativePath)
                        ?? AssetCatalog.GetByFileName(normalizedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return assetInfo?.Id ?? Guid.Empty;
    }

    private static Guid ResolveCatalogParticleAssetId(string relativePath)
    {
        string normalizedRelativePath = NormalizeRelativePath(relativePath);
        var assetInfo = AssetCatalog.GetByFileName(normalizedRelativePath)
                        ?? AssetCatalog.GetByFileName(normalizedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return assetInfo?.Id ?? Guid.Empty;
    }

    private void PresentLoadedProject()
    {
        ApplyAutomationProjectDirectory();
        EnsureEditorRuntimeInitialized();
        RefreshUIAssetProviderForProjectChange();
        _shaderSourceHotReloadService ??= new EditorShaderSourceHotReloadService(_editorRuntime);
        _shaderSourceHotReloadService.Reconfigure();

        // ADR-0297: the project's source effects are compiled before the first world can acquire them.
        _projectEffectService ??= new EditorProjectEffectService(
            () => _editorRuntime?.AssetContentManager, ReloadProjectMaterialDefinition);
        _projectEffectService.Reconfigure();
        EnsureShellChromeInitialized();
        EnsureDockHostInitialized();
        StartEditorPlugins();

        if (!TryLoadPersistedDockLayout(logOutcome: false))
        {
            ResetDockLayoutToDefault();
            // The view is kept at each close, the layout only by its menu command: a project without one keeps its view.
            LoadPersistedViewportViewState();
        }

        SyncContextualToolPanels();

        _ = GetOrCreateWorldViewportContent();
        _ = GetOrCreateHierarchyContent();
        _ = GetOrCreateInspectorContent();
        _ = GetOrCreateToolboxContent();
        _ = GetOrCreateContentBrowserContent();
        _ = GetOrCreateAnimation2dTimelineContent();
        _ = GetOrCreateCutsceneTimelineContent();

        _contentBrowserPanel?.Refresh();
        ActivateWorldDocument();
        ActivateDockPanel(EditorPanelIds.ContentBrowser);
        ShowPluginPanels();
        LoadInitialWorldIntoEditorRuntime();
        if (_editorRuntime == null || string.IsNullOrWhiteSpace(GameSettings.ProjectSettings.FirstWorldLoaded))
        {
            // No world will load, so the plugin panels do not wait for one.
            PluginPanelViews.Resume();
        }

        UpdateWindowTitle();
        _remoteControl?.RefreshDiscovery();
    }

    private void EnsureShellChromeInitialized()
    {
        if (_menuBar == null)
        {
            _menuBar = new MGMenuBar(_mainWindow);
            BuildMenuBar();
            _rootPanel.TryAddChild(_menuBar, Dock.Top);
        }
    }

    private void UpdateWindowTitle()
    {
        string title = string.IsNullOrWhiteSpace(GameSettings.ProjectSettings.ProjectName)
            ? "CasaEngine Editor"
            : $"CasaEngine Editor - {GameSettings.ProjectSettings.ProjectName}";
        Window.Title = _remoteControl?.IsRunning == true ? title + " [Remote Control]" : title;
    }

    private void ApplyEditorTheme()
    {
        try
        {
            var theme = new MGTheme(MGTheme.BuiltInTheme.Dark, _desktop.DefaultFontFamily);
            theme.FontSettings.AdjustAllFontSizes(-1);
            _desktop.Resources.DefaultTheme = theme;
        }
        catch (Exception ex)
        {
            Logs.WriteWarning($"Failed to apply built-in MGUI dark theme: {ex.Message}");
        }
    }

    private void EnsureEditorRuntimeInitialized()
    {
        if (_editorRuntime != null)
        {
            return;
        }

        var graphicsDeviceService = Services.GetService(typeof(IGraphicsDeviceService)) as IGraphicsDeviceService;
        if (graphicsDeviceService == null)
        {
            throw new InvalidOperationException("The editor runtime could not resolve the shared graphics device service.");
        }

        _editorRuntimeContext ??= GameSettings.CreateRuntimeContext();
        if (_automationOptions.HasAutomation)
        {
            ApplyAutomationProjectDirectory();
        }

        _editorRuntimeContext.WindowInputSource = _windowInputSource;

        _editorRuntime = new HostedEditorGameAdapter(_automationOptions.HasAutomation ? _automationOptions.ProjectPath : null, graphicsDeviceService, _editorRuntimeContext)
        {
            ExecutionPolicy = GameplayExecutionPolicies.EditorPreview,
        };

        // ADR-0091: one per-user preferences store, created before any viewport panel. Automation runs keep the
        // user's file untouched and use a temporary one.
        _editorRuntime.Preferences = new EditorPreferencesStore(EditorPreferencesStore.FilePathFor(_automationOptions.HasAutomation));
        _editorRuntime.Preferences.Load();

        // ADR-0092: remote control for the casa-editor CLI and the MCP server, off unless --remote or the Tools menu.
        _remoteControl = new EditorRemoteControl(new GameEditorRemoteHost(this), handles: new GameEditorRemoteHandleHost(this), inputReplay: _inputReplay);
        _remoteControl.RunningChanged += UpdateWindowTitle;
        if (_automationOptions.StartRemoteControl)
        {
            _remoteControl.Start();
        }

        _editorRuntime.ContentPath = Path.Combine(AppContext.BaseDirectory, "Content");

        _editorRuntime.GameManager.WorldLoaded += OnAutomationWorldLoaded;

        _editorRuntime.InitializeHost();
        // The editor shows the physics volumes of the edited world; a game starts without them.
        _editorRuntime.PhysicsDebugViewRendererComponent.DisplayPhysics = true;
        if (_editorRuntime.AudioSystemComponent is { } editorAudio)
        {
            // ADR-0040: the editor runtime starts without a project; its mute follows every project opened later.
            _projectAudioMuteSync = new EditorProjectAudioMuteSync(editorAudio.Service);

            // The first project of a session goes through CasaEngineGame.Initialize (this runtime is created during that
            // ProjectLoaded); the later ones go through this sync. Applying is idempotent (automation loads twice).
            if (editorAudio.ProjectMixer != null)
            {
                _projectAudioMixerSync = new EditorProjectAudioMixerSync(editorAudio.ProjectMixer);

                // No mixing document can be open yet: the sync of the first project is created before any document is.
                _projectAudioMixerSync.ProjectMixerApplied += OnProjectMixerApplied;
            }
        }
        _editorRuntime.LoadContentHost();
    }

    /// <summary>
    /// Gives the editor's UI asset provider the editor runtime's <see cref="AssetContentManager"/> so the
    /// screen preview resolves real images exactly as the game does (ADR-0038, "Design-time data"): the
    /// backend that owns this provider is built in <see cref="Initialize"/>, well before <see cref="_editorRuntime"/>
    /// exists (<see cref="EnsureEditorRuntimeInitialized"/>), so the provider starts with none.
    /// <para/>
    /// Called every time a project is presented, including switching to a different project within the same
    /// editor session: <see cref="_editorRuntime"/> and its <see cref="AssetContentManager"/> are created once
    /// for the editor's lifetime (<see cref="EnsureEditorRuntimeInitialized"/> is a no-op after the first
    /// call), so without this, an image name resolved -- or failed to resolve -- against one project's catalog
    /// would stay held or negatively cached for every project opened afterwards. Releasing the provider's holds
    /// and forgetting MGUI's host-resolved textures and negative cache (<see cref="MGResources.ForgetHostResolvedTextures"/>)
    /// before re-attaching makes every name ask the (now current) catalog again.
    /// </summary>
    private void RefreshUIAssetProviderForProjectChange()
    {
        if (_editorRuntime == null || _desktop?.Runtime is not IMonoGameDesktopBackend monoGameBackend
            || monoGameBackend.AssetProvider is not CasaUIAssetProvider uiAssetProvider)
        {
            return;
        }

        uiAssetProvider.ReleaseHeldAssets();
        uiAssetProvider.AttachAssetContentManager(_editorRuntime.AssetContentManager);
        _desktop.Resources.ForgetHostResolvedTextures();
    }

    internal EditorPlayModeService PlayModeService
    {
        get
        {
            if (_playModeService == null)
            {
                _playSessionController = new EditorPlaySessionController(() => _editorRuntime, CreateGameHost)
                {
                    OutsideEditorMutes = RunOutsideMixerMutes,
                };
                _playSessionController.SessionStarted += OnPlaySessionStarted;
                _playSessionController.SessionStopped += OnPlaySessionStopped;
                _playModeService = new EditorPlayModeService(_playSessionController);
                _playModeService.StateChanged += (_, _) => SynchronizePlayToolbar();
            }

            return _playModeService;
        }
    }

    /// <summary>The mutes and solos of the open mixer documents are the author's, not the ones of a play session.</summary>
    private void RunOutsideMixerMutes(Action step)
    {
        var documents = new List<EditorServices.Audio.AudioMixerDocument>(_audioMixerPanels.Count);
        foreach (var panel in _audioMixerPanels.Values)
        {
            if (panel.Document is { } document)
            {
                documents.Add(document);
            }
        }

        EditorServices.Audio.AudioMixerDocument.RunWithoutLiveMutes(documents, step);
    }

    private EditorGameHost CreateGameHost(GameStartMode mode)
        => new(
            _editorRuntime,
            _worldViewportPanel?.MainView,
            mode,
            Window,
            () => IsActive,
            () => _worldViewportPanel?.MainViewScreenBounds ?? Rectangle.Empty,
            world => _worldViewportPanel?.ShowPlayWorld(world));

    private void OnPlaySessionStarted()
    {
        // First: a look-through in progress records its gesture, which the suspended history would refuse.
        _worldViewportPanel?.StopCameraPilot();
        _editorHistory.IsSuspended = true;
        // Before the view leaves the edited world, which empties the selection.
        _playSelection.Capture(_editorSelection, _worldViewportPanel?.ViewSelection ?? []);
        _worldViewportPanel?.EnterPlayMode();
    }

    private void OnPlaySessionStopped()
    {
        _editorHistory.IsSuspended = false;
        _worldViewportPanel?.ExitPlayMode();
        _playSelection.Restore(_editorSelection, _editorRuntime?.GameManager.CurrentWorld,
            items => _worldViewportPanel?.RestoreViewSelection(items));
        if (_clipsToReloadAfterPlay.Count > 0)
        {
            ReloadModelAssets(_clipsToReloadAfterPlay.ToArray());
            _clipsToReloadAfterPlay.Clear();
        }
    }

    private bool CanPlayWorld() => CanPlay(IsWorldWaiting ? [WorldWaitingProblem] : []);

    /// <summary>
    /// Build Scripts. The scripts, or the plugins, are compiled in the background and loaded when done; a world to open again
    /// without anything to build is treated before this returns.
    /// </summary>
    private bool RebuildScriptsNow()
    {
        if (_playModeService?.IsPlaySessionActive == true)
        {
            Logs.WriteWarning("Stop the play session before rebuilding the gameplay scripts.");
            return false;
        }

        // The world is about to be copied: it must not hold the provisional content of a gesture.
        _editorHistory.CancelInteractiveEdit();
        if (HasEnabledPlugin)
        {
            RequestScriptBuild();
            return true;
        }

        var shownWorld = _editorRuntime?.GameManager.CurrentWorld;
        if (!EditorScriptReloadCoordinator.IsRebuildConfigured
            && _reloadedWorld.TryRetry(shownWorld, OpenWorldNow, () => ShowWorldAgain(shownWorld), out string retryError))
        {
            // Nothing to build: the file of the world may have been repaired.
            if (retryError != null)
            {
                ShowReloadedWorldError(retryError);
            }
            else
            {
                CloseReplacedWorld(shownWorld);
            }

            return retryError == null;
        }

        if (EditorScriptReloadCoordinator.IsRebuildConfigured)
        {
            RequestScriptBuild();
            return true;
        }

        // Warns that the project has nothing to build.
        return LoadRebuiltScripts(() => EditorScriptReloadCoordinator.TryRebuildAndReload(PrepareWorldsForScriptReload));
    }

    /// <summary>Replaces the scripts with what <paramref name="reload"/> loads, and shows the world again with them.</summary>
    private bool LoadRebuiltScripts(Func<bool> reload)
    {
        bool reloaded = TryPersistWorld(reload, error => ShowWorldPersistenceError("Reload Scripts", error));
        if (reloaded)
        {
            // Materialize the reloaded edit world right away so a play session that
            // starts in the same action snapshots a fully loaded world.
            if (_reloadedWorld.TryRestore(OpenWorldNow, ShowEmptyWorld) is { } worldError)
            {
                ShowReloadedWorldError(worldError);
            }

            // The Script list and its warning depend on the registered script assemblies.
            _entityDetailsPanel?.RefreshScriptRow();
            _entityAssetInspectorPanel?.RefreshScriptRow();
        }
        else if (!IsWorldWaiting)
        {
            // The world was not replaced, or is about to load by itself.
            _reloadedWorld.Forget();
        }

        return reloaded;
    }

    private void PrepareWorldsForScriptReload()
    {
        var gameManager = _editorRuntime?.GameManager;
        if (gameManager == null)
        {
            return;
        }

        // The empty world shown for one that did not open has nothing to keep.
        _reloadedWorld.Capture(gameManager.CurrentWorld);
        _debugToolsPanel?.ReleaseSelection();
        if (IsWorldWaiting)
        {
            // It stays the one that stands for the waiting world, but may hold objects of the old code.
            CloseReplacedWorld(gameManager.CurrentWorld);
        }
        else
        {
            PrepareWorldsForScriptReload(gameManager, () => _editorHistory.Clear(
                new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport)));
        }
    }

    internal static void PrepareWorldsForScriptReload(GameManager gameManager, Action clearWorldHistory)
    {
        var world = gameManager.CurrentWorld;
        if (world == null)
        {
            return;
        }

        var snapshot = EditorWorldPlaySnapshot.Capture(world);
        var reloadedWorld = EditorWorldPlaySnapshot.CreatePlayWorld(snapshot, world.FileName);

        // Undo entries reference entities of the old world (and their script proxies):
        // they must not survive the assembly swap.
        clearWorldHistory();
        world.Clear();
        gameManager.SetWorldToLoad(reloadedWorld);
    }

    private void StartPlayMode() => StartPlayMode(_playOptions);

    private void LoadPlayOptions()
    {
        _playOptions = EditorPlayOptionsStore.Load(GetCurrentProjectDirectory());
        _worldViewportPanel?.SetPlayOptions(_playOptions);
    }

    private void OnPlayOptionsChanged(EditorPlayOptions options)
    {
        _playOptions = options;
        if (string.IsNullOrWhiteSpace(EditorProjectSession.CurrentProjectFilePath))
        {
            return;
        }

        try
        {
            EditorPlayOptionsStore.Save(GetCurrentProjectDirectory(), options);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"Play options: the choice is kept until the editor closes, its file could not be written: {exception.Message}");
        }
    }

    /// <summary>
    /// Starts a play session: the gesture in progress is given up, the scripts or the plugins that changed are built and loaded
    /// again, then the edited world is copied and the game starts. Nothing happens while a session runs.
    /// </summary>
    private void StartPlayMode(EditorPlayOptions options)
    {
        if (_playModeService?.IsPlaySessionActive == true)
        {
            return;
        }

        // Play asked again while it waits for the compiler: the request is taken back.
        if (ScriptBuilds.IsPlayPending)
        {
            WithdrawPendingPlay();
            return;
        }

        if (MustBuildScriptsBeforePlay())
        {
            RequestScriptBuild(options);
            return;
        }

        StartPlaySession(options, IsReadyToPlay);
    }

    private void StartPlaySession(EditorPlayOptions options, Func<bool> updateScripts)
    {
        // Before the history is suspended: the pick is an entry of the edited world.
        EditorColorPicks.CommitOpen();
        try
        {
            if (_firstWorldToOpen != null && _editorRuntime != null)
            {
                // The project was opened in this frame. The session would load its world outside OpenFirstWorld, which would then
                // take an exception of the game for a world that does not open.
                OpenFirstWorld(() => _editorRuntime.GameManager.UpdateWorld(new GameTime()));
            }

            if (!_handleEditing.TryStartPlay(
                    updateScripts,
                    () => TryPersistWorld(() => PlayModeService.TryStartPlay(options), error => ShowWorldPersistenceError("Play Mode", error))))
            {
                Logs.WriteError("Play mode canceled: the gameplay code or the world is not ready.");
            }
        }
        catch (Exception ex)
        {
            Logs.WriteError($"Play mode failed to start: {ex}");
        }
        finally
        {
            SynchronizePlayToolbar();
        }
    }

    private void StopPlayMode()
    {
        if (ScriptBuilds.IsPlayPending)
        {
            WithdrawPendingPlay();
        }

        try
        {
            PlayModeService.TryStopPlay();
        }
        catch (Exception ex)
        {
            Logs.WriteError($"Play mode stop reported an error: {ex}");
        }
        finally
        {
            SynchronizePlayToolbar();
        }
    }

    private void TogglePlayModePause()
    {
        try
        {
            PlayModeService.TogglePause();
        }
        catch (Exception ex)
        {
            Logs.WriteError($"Play mode pause reported an error: {ex}");
        }
        finally
        {
            SynchronizePlayToolbar();
        }
    }

    private void StepPlayMode()
    {
        try
        {
            PlayModeService.TryStep();
        }
        catch (Exception ex)
        {
            Logs.WriteError($"Play mode step reported an error: {ex}");
        }
        finally
        {
            SynchronizePlayToolbar();
        }
    }

    private void SynchronizePlayToolbar()
    {
        _worldViewportPanel?.SynchronizePlayToolbarState(
            _playModeService?.IsPlaySessionActive == true,
            _playModeService?.State == EditorPlayModeState.Paused,
            IsPlayPending);
    }

    private void ApplyAutomationProjectDirectory()
    {
        if (!_automationOptions.HasAutomation || string.IsNullOrWhiteSpace(_automationOptions.ProjectPath))
        {
            return;
        }

        string projectFilePath = Path.GetFullPath(_automationOptions.ProjectPath);
        string projectDirectory = Path.GetDirectoryName(projectFilePath) ?? Environment.CurrentDirectory;
        _editorRuntimeContext.ProjectPath = projectDirectory;
        EngineEnvironment.ProjectPath = projectDirectory;
    }

    private void SynchronizeEditorRuntimeContext()
    {
        if (_editorRuntimeContext == null)
        {
            return;
        }

        _editorRuntimeContext.ProjectPath = EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);
    }

    private void LoadInitialWorldIntoEditorRuntime()
    {
        if (_editorRuntime == null)
        {
            return;
        }

        var firstWorld = GameSettings.ProjectSettings.FirstWorldLoaded;
        if (string.IsNullOrWhiteSpace(firstWorld))
        {
            Logs.WriteWarning("No startup world is configured for the current project.");
            return;
        }

        // Leaving the current world drops the unsaved edits of game modes and shared assets.
        _pendingGameModeEdits.DiscardAll();
        _handleEditing.DiscardAssets();
        _editorRuntime.GameManager.SetWorldToLoad(firstWorld);
        _firstWorldToOpen = firstWorld;
    }

    /// <summary>The frame that loads the first world of the project: code that cannot open it must not close the editor.</summary>
    private void UpdateHostWithFirstWorld(GameTime gameTime) => OpenFirstWorld(() => _editorRuntime.UpdateHost(gameTime));

    private void OpenFirstWorld(Action open)
    {
        var fileName = _firstWorldToOpen;
        _firstWorldToOpen = null;
        var worldError = _reloadedWorld.TryOpen(
            fileName, _editorRuntime.GameManager.CurrentWorld, open, ShowEmptyWorld);
        if (worldError != null)
        {
            ShowOpenedWorldError(fileName, worldError);
        }
    }

    private void EnsureDockHostInitialized()
    {
        if (_dockHost != null)
        {
            return;
        }

        _panelRegistry ??= CreatePanelRegistry();
        _dockHost = new MGDockHost(_mainWindow);
        _dockHost.Name = "EditorDockHost";
        _dockHost.ActivePanelChanged += OnDockHostActivePanelChanged;
        _dockHost.PanelRemoved += OnDockHostPanelRemoved;
        _dockHost.PanelClosing += OnDockHostPanelClosing;
        _dockHost.DockLayoutChanged += OnDockHostLayoutChangedRefreshAudioProfilerPresence;
        _editorContext.ActiveDocumentChanged += OnActiveDocumentChangedSyncToolPanels;
        _rootPanel.TryAddChild(_dockHost, Dock.Top);
        SetupInitialDockLayout();
    }

    private MGElement GetOrCreateContentBrowserContent()
    {
        if (_contentBrowserPanel == null)
        {
            _contentBrowserPanel = new ContentBrowserPanel(_mainWindow, _editorRuntime, _messageBoxes);
            _contentBrowserPanel.FileOpened += OnContentBrowserFileOpened;
            _contentBrowserPanel.ReimportHost = CreateModelReimportHost();
            _contentBrowserPanel.AssetSearch = new AssetDependencySearch(() => EditorProjectSession.CurrentProjectFilePath);
            _contentBrowserPanel.UnsavedDocuments = GetModifiedDocumentTitles;
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.MaterialDefinition, "Create Material", CreateMaterialFromDefinition);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Particle Effect", CreateParticleAssetInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Sound", CreateSoundAssetInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Texture Flipbooks", CreateTextureFlipbooksAssetInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Audio Mixer", CreateAudioMixerAssetInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Material Graph", CreateMaterialGraphInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Gameplay Mode", CreateGameplayModeAssetInFolder);
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Particle Preset - Fire Loop", item => CreateParticleAssetInFolder(item, ParticleEffectPresetKind.FireLoop));
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Particle Preset - Smoke Puff", item => CreateParticleAssetInFolder(item, ParticleEffectPresetKind.SmokePuff));
            _contentBrowserPanel.RegisterContextMenuExtension(ContentItemType.Folder, "Create Particle Preset - Spark Burst", item => CreateParticleAssetInFolder(item, ParticleEffectPresetKind.SparkBurst));
        }

        _contentBrowserContent ??= _contentBrowserPanel.CreateContent();
        return _contentBrowserContent;
    }

    private MGElement GetOrCreateWorldViewportContent()
    {
        if (_worldViewportPanel == null)
        {
            _worldViewportPanel = new WorldViewportPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            _worldViewportPanel.ShowGizmoToolbar = true;
            _worldViewportPanel.AllowsHiddenEntities = true;
            _worldViewportPanel.ShowsComponentHandles = true;
            _worldViewportPanel.AcceptsMaterialDrop = true;
            _worldViewportPanel.DropFailed += error => ShowWorldPersistenceError("Drop Texture", error);
            _worldViewportPanel.HasUnsavedChanges = HasUnsavedMaterial;
            _worldViewportPanel.SelectedComponentRestored += component => _editorSelection.SetSelectedComponent(component);
            _worldViewportPanel.SelectedEntityChanged += OnViewportSelectedEntityChanged;
            _worldViewportPanel.PlayRequested += StartPlayMode;
            _worldViewportPanel.StopRequested += StopPlayMode;
            _worldViewportPanel.PauseToggleRequested += TogglePlayModePause;
            _worldViewportPanel.StepRequested += StepPlayMode;
            _worldViewportPanel.PlayOptionsChanged += OnPlayOptionsChanged;
            _worldViewportPanel.SetPlayOptions(_playOptions);
        }

        _worldViewportContent ??= _worldViewportPanel.CreateContent();

        if (_pendingWorldViewportViewState.HasValue)
        {
            _worldViewportPanel.RestoreViewState(_pendingWorldViewportViewState.Value);
            _pendingWorldViewportViewState = null;
        }

        RefreshWorldSelectionViews();
        return _worldViewportContent;
    }

    private MGElement GetOrCreateHierarchyContent()
    {
        if (_hierarchyPanelHost == null)
        {
            _hierarchyPanelHost = new ContextualDockPanelHost(
                _mainWindow,
                _editorContext,
                EditorPanelRole.Hierarchy,
                "Hierarchy",
                "No hierarchy is available for the active editor.");

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.World,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateEntitiesContent,
                Refresh = _ => RefreshWorldHierarchyView(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.UIScreen,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateScreenHierarchyContent,
                Refresh = _ => RefreshScreenViews(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.Material,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateMaterialHierarchyContent,
                Refresh = _ => RefreshMaterialViews(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.Entity,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateEntityAssetHierarchyContent,
                Refresh = _ => RefreshEntityAssetViews(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.Sprite,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateSpriteHierarchyContent,
                Refresh = _ => RefreshSpriteViews(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.Particle,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateParticleHierarchyContent,
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.VisualEffect,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateVisualEffectHierarchyContent,
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.TileMap,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateTileMapHierarchyContent,
                Refresh = _ => RefreshTileMapViews(),
            });

            _hierarchyPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Hierarchy,
                DocumentKind = EditorDocumentKind.Cutscene,
                Title = "Hierarchy",
                ContentFactory = GetOrCreateCutsceneOutlinerContent,
                Refresh = _ => RefreshCutsceneViews(),
            });
        }

        _hierarchyContent ??= _hierarchyPanelHost.CreateContent();
        _hierarchyPanelHost.Refresh();
        return _hierarchyContent;
    }

    private MGElement GetOrCreateEntitiesContent()
    {
        if (_entitiesPanel == null)
        {
            _entitiesPanel = new EntitiesPanel(_mainWindow, () => _editorRuntime?.GameManager.CurrentWorld,
                target => _worldViewportPanel?.FillSelectedEntities(target),
                () => _worldViewportPanel?.CaptureSelection());
            _entitiesPanel.SelectedEntityChanged += OnEntitiesPanelSelectionChanged;
            _entitiesPanel.SelectedWorldChanged += OnEntitiesPanelWorldSelectionChanged;
            _entitiesPanel.EntityDoubleClicked += OnEntitiesPanelEntityDoubleClicked;
        }

        _entitiesContent ??= _entitiesPanel.CreateContent();
        RefreshWorldHierarchyView();
        return _entitiesContent;
    }

    private MGElement GetOrCreateMaterialHierarchyContent()
    {
        _materialHierarchyPanel ??= new MaterialHierarchyPanel(_mainWindow);
        _materialHierarchyContent ??= _materialHierarchyPanel.CreateContent();
        _materialHierarchyPanel.SetInspectorPanel(_activeMaterialInspectorPanel);
        return _materialHierarchyContent;
    }

    private MGElement GetOrCreateEntityAssetHierarchyContent()
    {
        _entityAssetHierarchyPanel ??= new EntityAssetHierarchyPanel(_mainWindow);
        _entityAssetHierarchyContent ??= _entityAssetHierarchyPanel.CreateContent();
        _entityAssetHierarchyPanel.SetEditorPanel(_activeEntityAssetEditorPanel);
        return _entityAssetHierarchyContent;
    }

    private MGElement GetOrCreateParticleHierarchyContent()
    {
        _particleHierarchyPanel ??= new EffectHierarchyPanel(_mainWindow, "No emitters in this particle system.");
        _particleHierarchyPanel.SetSelection((_editorContext.ActiveDocument?.Payload as ParticleAssetInspectorPanel)?.Selection);
        return _particleHierarchyPanel.Content;
    }

    private MGElement GetOrCreateVisualEffectHierarchyContent()
    {
        _visualEffectHierarchyPanel ??= new EffectHierarchyPanel(_mainWindow, "No elements in this visual effect.");
        _visualEffectHierarchyPanel.SetSelection((_editorContext.ActiveDocument?.Payload as VisualEffectAssetInspectorPanel)?.Selection);
        return _visualEffectHierarchyPanel.Content;
    }

    private MGElement GetOrCreateSpriteHierarchyContent()
    {
        _spriteHierarchyContent ??= new MGTextBlock(_mainWindow, "Sprite assets do not expose a hierarchy tree. Use Inspector to edit the active sprite asset.")
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = 0.75f,
            WrapText = true,
        };
        return _spriteHierarchyContent;
    }

    private MGElement GetOrCreateTileMapHierarchyContent()
    {
        _tileMapHierarchyPanel ??= new TileMapHierarchyPanel(_mainWindow);
        _tileMapHierarchyContent ??= _tileMapHierarchyPanel.CreateContent();
        _tileMapHierarchyPanel.SetEditorPanel(_activeTileMapEditorPanel);
        return _tileMapHierarchyContent;
    }

    private MGElement GetOrCreateCutsceneOutlinerContent()
    {
        _cutsceneOutlinerPanel ??= new CutsceneOutlinerPanel(_mainWindow);
        _cutsceneOutlinerContent ??= _cutsceneOutlinerPanel.CreateContent();
        _cutsceneOutlinerPanel.SetEditorPanel(_activeCutsceneInspectorPanel);
        return _cutsceneOutlinerContent;
    }

    private MGElement GetOrCreateCutsceneTimelineContent()
    {
        _cutsceneTimelinePanel ??= new CutsceneTimelinePanel(_mainWindow);
        _cutsceneTimelineContent ??= _cutsceneTimelinePanel.CreateContent();
        _cutsceneTimelinePanel.SetEditorPanel(_activeCutsceneInspectorPanel);
        return _cutsceneTimelineContent;
    }

    private MGElement GetOrCreateVisualEffectTimelineContent()
    {
        _visualEffectTimelinePanel ??= new VisualEffectTimelinePanel(_mainWindow);
        _visualEffectTimelinePanel.SetDocument(_editorContext.ActiveDocument?.Payload as VisualEffectAssetInspectorPanel);
        return _visualEffectTimelinePanel.CreateContent();
    }

    private MGElement GetOrCreateAnimationClipTimelineContent()
    {
        _animationClipTimelinePanel ??= new AnimationClipTimelinePanel(_mainWindow);
        _animationClipTimelinePanel.SetDocument(_editorContext.ActiveDocument?.Payload as AnimationClipPreviewPanel);
        return _animationClipTimelinePanel.CreateContent();
    }

    private MGElement GetOrCreateParticleTimelineContent()
    {
        _particleTimelinePanel ??= new ParticleTimelinePanel(_mainWindow);
        _particleTimelinePanel.SetDocument(_editorContext.ActiveDocument?.Payload as ParticleAssetInspectorPanel);
        return _particleTimelinePanel.CreateContent();
    }

    private MGElement GetOrCreateCutsceneDetailsContent()
    {
        _cutsceneDetailsPanel ??= new CutsceneDetailsPanel(_mainWindow);
        _cutsceneDetailsContent ??= _cutsceneDetailsPanel.CreateContent();
        _cutsceneDetailsPanel.SetEditorPanel(_activeCutsceneInspectorPanel);
        return _cutsceneDetailsContent;
    }

    private MGElement GetOrCreateInspectorContent()
    {
        if (_inspectorPanelHost == null)
        {
            _inspectorPanelHost = new ContextualDockPanelHost(
                _mainWindow,
                _editorContext,
                EditorPanelRole.Inspector,
                "Inspector",
                "No inspector is available for the active editor.");

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.World,
                Title = "Inspector",
                ContentFactory = GetOrCreateEntityDetailsContent,
                Refresh = _ => RefreshWorldInspectorView(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.UIScreen,
                Title = "Inspector",
                ContentFactory = GetOrCreateScreenInspectorContent,
                Refresh = _ => RefreshScreenViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Material,
                Title = "Inspector",
                ContentFactory = GetOrCreateMaterialInspectorContent,
                Refresh = _ => RefreshMaterialViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Entity,
                Title = "Inspector",
                ContentFactory = GetOrCreateEntityAssetInspectorContent,
                Refresh = _ => RefreshEntityAssetViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Sprite,
                Title = "Inspector",
                ContentFactory = GetOrCreateSpriteInspectorContent,
                Refresh = _ => RefreshSpriteViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Particle,
                Title = "Inspector",
                ContentFactory = GetOrCreateParticleInspectorContent,
                Refresh = _ => RefreshParticleViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.TileMap,
                Title = "Inspector",
                ContentFactory = GetOrCreateTileMapInspectorContent,
                Refresh = _ => RefreshTileMapViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Animation2d,
                Title = "Inspector",
                ContentFactory = GetOrCreateAnimation2dInspectorContent,
                Refresh = _ => RefreshAnimation2dViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Cutscene,
                Title = "Inspector",
                ContentFactory = GetOrCreateCutsceneDetailsContent,
                Refresh = _ => RefreshCutsceneViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.AssetPreview,
                Title = "Inspector",
                ContentFactory = GetOrCreateAssetPreviewInspectorContent,
                Refresh = _ => RefreshAssetPreviewViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.StaticModel,
                Title = "Inspector",
                ContentFactory = GetOrCreateStaticModelInspectorContent,
                Refresh = _ => RefreshStaticModelViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.MaterialGraph,
                Title = "Inspector",
                ContentFactory = GetOrCreateMaterialGraphInspectorContent,
                Refresh = _ => RefreshMaterialGraphInspector(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.VisualEffect,
                Title = "Inspector",
                ContentFactory = GetOrCreateVisualEffectInspectorContent,
                Refresh = _ => RefreshVisualEffectViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.AnimationClip,
                Title = "Inspector",
                ContentFactory = GetOrCreateAnimationClipInspectorContent,
                Refresh = _ => RefreshAnimationClipViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Texture,
                Title = "Inspector",
                ContentFactory = GetOrCreateTextureInspectorContent,
                Refresh = _ => RefreshTextureViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.Sound,
                Title = "Inspector",
                ContentFactory = GetOrCreateSoundInspectorContent,
                Refresh = _ => RefreshSoundViews(),
            });

            _inspectorPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Inspector,
                DocumentKind = EditorDocumentKind.TextureFlipbooks,
                Title = "Inspector",
                ContentFactory = GetOrCreateTextureFlipbooksInspectorContent,
                Refresh = _ => RefreshTextureFlipbooksViews(),
            });

            RegisterPluginInspector(_inspectorPanelHost);
        }

        _inspectorContent ??= _inspectorPanelHost.CreateContent();
        _inspectorPanelHost.Refresh();
        return _inspectorContent;
    }

    private MGElement GetOrCreateScreenHierarchyContent()
    {
        if (_screenHierarchyPanel == null)
        {
            _screenHierarchyPanel = new UIScreenHierarchyPanel(_mainWindow, _screenSelection);
            _screenHierarchyPanel.NodeDeleted += doc =>
            {
                _activeScreenPreviewPanel?.LoadDocumentDirectly(doc);
                RefreshScreenViews();
                SyncGlobalSelectionFromActiveDocument();
            };
            _screenHierarchyPanel.RootDeleteRefused += () =>
                RefuseScreenEdit("Delete", "The root node of a screen cannot be deleted.");
            _screenHierarchyPanel.NodeDuplicateRequested += (doc, nodeId) =>
            {
                // Checked before the command is built, so a refused duplicate leaves no empty step in the history.
                if (!DuplicateNodeCommand.CanDuplicate(doc, nodeId) || !TryGetActiveScreenCommandStack(out var commandStack))
                {
                    return;
                }

                var dupCmd = new DuplicateNodeCommand(doc, nodeId);
                commandStack.Execute(dupCmd);
                RefreshScreenPanelsAfterCommand();
                if (dupCmd.CreatedNode != null)
                {
                    _screenSelection.Select(dupCmd.CreatedNode.Id);
                }
            };
        }

        _screenHierarchyContent ??= _screenHierarchyPanel.CreateContent();
        AttachActiveScreenCommandStack();
        RefreshScreenViews();
        return _screenHierarchyContent;
    }

    private MGElement GetOrCreateScreenInspectorContent()
    {
        if (_screenInspectorPanel == null)
        {
            _screenInspectorPanel = new UIScreenInspectorPanel(_mainWindow, _screenSelection);
            _screenInspectorPanel.DocumentModified += doc =>
            {
                // Only called for structural changes (e.g. Name field edits visible in tree)
                _activeScreenPreviewPanel?.LoadDocumentDirectly(doc);
                RefreshScreenViews();
                SyncGlobalSelectionFromActiveDocument();
            };
            _screenInspectorPanel.PropertyModified += (doc, nodeId, propName, value) =>
            {
                // Fast path: patch the live MGElement directly
                if (_activeScreenPreviewPanel?.TryApplyPropertyUpdate(nodeId, propName, value) != true)
                    _activeScreenPreviewPanel?.RefreshPreviewOnly();
            };
            // The preview reads the attachments when it is built.
            _screenInspectorPanel.WorldAttachmentModified += () => _activeScreenPreviewPanel?.RefreshPreviewOnly();
        }

        _screenInspectorContent ??= _screenInspectorPanel.CreateContent();
        AttachActiveScreenCommandStack();
        RefreshScreenViews();
        return _screenInspectorContent;
    }

    private MGElement GetOrCreateMaterialInspectorContent()
    {
        _materialInspectorView ??= new MaterialInspectorView(_mainWindow);
        _materialInspectorContent ??= _materialInspectorView.CreateContent();
        _materialInspectorView.SetInspectorPanel(_activeMaterialInspectorPanel);
        return _materialInspectorContent;
    }

    private MGElement GetOrCreateAnimation2dInspectorContent()
    {
        _animation2dInspectorView ??= new Animation2dInspectorView(_mainWindow);
        _animation2dInspectorContent ??= _animation2dInspectorView.CreateContent();
        _animation2dInspectorView.SetInspectorPanel(_activeAnimation2dInspectorPanel);
        return _animation2dInspectorContent;
    }

    private MGElement GetOrCreateAnimation2dTimelineContent()
    {
        _animation2dTimelinePanel ??= new Animation2dTimelinePanel(_mainWindow);
        _animation2dTimelineContent ??= _animation2dTimelinePanel.CreateContent();
        _animation2dTimelinePanel.SetInspectorPanel(_activeAnimation2dInspectorPanel);
        return _animation2dTimelineContent;
    }

    private MGElement GetOrCreateEntityAssetInspectorContent()
    {
        if (_entityAssetInspectorPanel == null)
        {
            _entityAssetInspectorPanel = new EntityDetailsPanel(_mainWindow) { MessageBoxes = _messageBoxes };
            _entityAssetInspectorPanel.SelectedComponentChanged += OnEntityAssetInspectorSelectedComponentChanged;
        }

        _entityAssetInspectorContent ??= _entityAssetInspectorPanel.CreateContent();
        RefreshEntityAssetViews();
        return _entityAssetInspectorContent;
    }

    private MGElement GetOrCreateParticleInspectorContent()
    {
        _particleInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshParticleViews();
        return _particleInspectorView;
    }

    private MGElement GetOrCreateSpriteInspectorContent()
    {
        _spriteInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshSpriteViews();
        return _spriteInspectorView;
    }

    private MGElement GetOrCreateAssetPreviewInspectorContent()
    {
        _assetPreviewInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshAssetPreviewViews();
        return _assetPreviewInspectorView;
    }

    private void RefreshAssetPreviewViews()
    {
        if (_assetPreviewInspectorView == null)
        {
            return;
        }

        _assetPreviewInspectorView.TryRemoveAll();
        if (_activeAssetPreviewPanel == null)
        {
            return;
        }

        _assetPreviewInspectorView.TryAddChild(_activeAssetPreviewPanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateStaticModelInspectorContent()
    {
        _staticModelInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshStaticModelViews();
        return _staticModelInspectorView;
    }

    private void RefreshStaticModelViews()
    {
        if (_staticModelInspectorView == null)
        {
            return;
        }

        _staticModelInspectorView.TryRemoveAll();
        if (_activeStaticModelPanel == null)
        {
            return;
        }

        _staticModelInspectorView.TryAddChild(_activeStaticModelPanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateVisualEffectInspectorContent()
    {
        _visualEffectInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshVisualEffectViews();
        return _visualEffectInspectorView;
    }

    private void RefreshVisualEffectViews()
    {
        if (_visualEffectInspectorView == null)
        {
            return;
        }

        _visualEffectInspectorView.TryRemoveAll();
        if (_activeVisualEffectPanel == null)
        {
            return;
        }

        _visualEffectInspectorView.TryAddChild(_activeVisualEffectPanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateAnimationClipInspectorContent()
    {
        _animationClipInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshAnimationClipViews();
        return _animationClipInspectorView;
    }

    private void RefreshAnimationClipViews()
    {
        if (_animationClipInspectorView == null)
        {
            return;
        }

        _animationClipInspectorView.TryRemoveAll();
        if (_activeAnimationClipPanel == null)
        {
            return;
        }

        _animationClipInspectorView.TryAddChild(_activeAnimationClipPanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateTextureInspectorContent()
    {
        _textureInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshTextureViews();
        return _textureInspectorView;
    }

    private void RefreshTextureViews()
    {
        if (_textureInspectorView == null)
        {
            return;
        }

        _textureInspectorView.TryRemoveAll();
        if (_activeTexturePanel == null)
        {
            return;
        }

        _textureInspectorView.TryAddChild(_activeTexturePanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateSoundInspectorContent()
    {
        _soundInspectorView ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshSoundViews();
        return _soundInspectorView;
    }

    private void RefreshSoundViews()
    {
        if (_soundInspectorView == null)
        {
            return;
        }

        _soundInspectorView.TryRemoveAll();
        if (_activeSoundPanel == null)
        {
            return;
        }

        _soundInspectorView.TryAddChild(_activeSoundPanel.CreateInspectorContent());
    }

    private MGElement GetOrCreateTileMapInspectorContent()
    {
        _tileMapInspectorPanel ??= new TileMapInspectorPanel(_mainWindow);
        _tileMapInspectorContent ??= _tileMapInspectorPanel.CreateContent();
        _tileMapInspectorPanel.SetEditorPanel(_activeTileMapEditorPanel);
        return _tileMapInspectorContent;
    }

    private MGElement GetOrCreateToolboxContent()
    {
        if (_toolboxPanelHost == null)
        {
            _toolboxPanelHost = new ContextualDockPanelHost(
                _mainWindow,
                _editorContext,
                EditorPanelRole.Toolbox,
                "Toolbox",
                "No contextual tools are available for the active editor.");

            _toolboxPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Toolbox,
                DocumentKind = EditorDocumentKind.UIScreen,
                Title = "Toolbox",
                ContentFactory = GetOrCreateScreenToolboxContent,
                Refresh = _ => RefreshScreenViews(),
            });

            _toolboxPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Toolbox,
                DocumentKind = EditorDocumentKind.Sprite,
                Title = "Toolbox",
                ContentFactory = GetOrCreateSpriteToolboxContent,
                Refresh = _ => RefreshSpriteViews(),
            });

            _toolboxPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Toolbox,
                DocumentKind = EditorDocumentKind.Particle,
                Title = "Toolbox",
                ContentFactory = GetOrCreateParticleToolboxContent,
                Refresh = _ => RefreshParticleViews(),
            });

            _toolboxPanelHost.Register(new ContextualPanelDefinition
            {
                Role = EditorPanelRole.Toolbox,
                DocumentKind = EditorDocumentKind.TileMap,
                Title = "Toolbox",
                ContentFactory = GetOrCreateTileMapToolboxContent,
                Refresh = _ => RefreshTileMapViews(),
            });
        }

        _toolboxContent ??= _toolboxPanelHost.CreateContent();
        _toolboxPanelHost.Refresh();
        return _toolboxContent;
    }

    private MGElement GetOrCreateScreenToolboxContent()
    {
        if (_screenToolboxPanel == null)
        {
            _screenToolboxPanel = new UIScreenToolboxPanel(_mainWindow);
            // Phase 7.3 will wire ControlRequested to node insertion
            _screenToolboxPanel.ControlRequested += OnToolboxControlRequested;
        }

        _screenToolboxContent ??= _screenToolboxPanel.CreateContent();
        RefreshScreenViews();
        return _screenToolboxContent;
    }

    private MGElement GetOrCreateParticleToolboxContent()
    {
        _particleToolboxContent ??= new MGTextBlock(_mainWindow, "Particle assets do not use toolbox controls. Use the preview mouse wheel to zoom and the particle timeline to play.")
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = 0.75f,
            WrapText = true,
        };
        return _particleToolboxContent;
    }

    private MGElement GetOrCreateSpriteToolboxContent()
    {
        _spriteToolboxContent ??= new MGTextBlock(_mainWindow, "Sprite assets do not use toolbox controls. Use the preview to inspect the rendered sprite and Inspector to edit authoring data.")
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = 0.75f,
            WrapText = true,
        };
        return _spriteToolboxContent;
    }

    private MGElement GetOrCreateTileMapToolboxContent()
    {
        _tileMapToolboxContent ??= new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        return _tileMapToolboxContent;
    }

    private UICommandStack GetOrCreateScreenCommandStack(string panelId)
    {
        if (!_screenCommandStacks.TryGetValue(panelId, out var commandStack))
        {
            commandStack = new UICommandStack(_editorHistory.GetOrCreate(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId)));
            _screenCommandStacks.Add(panelId, commandStack);
        }

        return commandStack;
    }

    private bool TryGetActiveScreenCommandStack(out UICommandStack commandStack)
    {
        commandStack = null;

        if (_editorContext.ActiveDocument?.Kind != EditorDocumentKind.UIScreen
            || string.IsNullOrWhiteSpace(_editorContext.ActiveDocument.Id))
        {
            return false;
        }

        commandStack = GetOrCreateScreenCommandStack(_editorContext.ActiveDocument.Id);
        return true;
    }

    private void AttachActiveScreenCommandStack()
    {
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        _screenHierarchyPanel?.SetCommandStack(commandStack!);
        _screenInspectorPanel?.SetCommandStack(commandStack!);
    }

    private void OnToolboxControlRequested(EditorServices.ScreenEditor.Toolbox.UIControlRegistryEntry entry)
    {
        if (_activeScreenPreviewPanel == null)
        {
            return;
        }

        var document = _activeScreenPreviewPanel.CurrentDocument;
        if (document == null)
        {
            return;
        }

        // Insert after (or inside) the selected node
        UIScreenNode parentNode = null;
        if (_screenSelection.SelectedNodeId.HasValue)
        {
            parentNode = document.FindNode(_screenSelection.SelectedNodeId.Value);
        }

        // Checked before the command is built, so a refused add leaves no step in the history.
        if (!AddNodeCommand.CanAdd(document, parentNode))
        {
            RefuseScreenEdit("Add",
                $"The root of this screen ({document.Root.ControlType}) cannot hold a child. Select it to wrap it in a container.");
            return;
        }

        var cmd = new AddNodeCommand(document, entry, parentNode);
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(cmd);
        var newNode = cmd.CreatedNode;

        // Rebuild preview and sync tree / inspector
        _activeScreenPreviewPanel.LoadDocumentDirectly(document);

        // Select the new node
        if (newNode != null)
        {
            _screenSelection.Select(newNode.Id);
        }
    }

    private void ExecuteUndo()
    {
        TryUndo();
    }

    private void ExecuteRedo()
    {
        TryRedo();
    }

    private bool TryUndo()
    {
        var historyContext = _editorHistory.ActiveContext;
        if (!_editorHistory.Undo())
        {
            OfferToForgetRefusedStep(historyContext, undo: true);
            return false;
        }

        RefreshViewsAfterHistoryCommand(historyContext);
        return true;
    }

    private bool TryRedo()
    {
        var historyContext = _editorHistory.ActiveContext;
        if (!_editorHistory.Redo())
        {
            OfferToForgetRefusedStep(historyContext, undo: false);
            return false;
        }

        RefreshViewsAfterHistoryCommand(historyContext);
        return true;
    }

    // Only the file steps of the Content Browser can be refused. A suspended history ran none.
    private void OfferToForgetRefusedStep(EditorHistoryContext context, bool undo)
    {
        if (context.Equals(EditorHistoryContext.ContentBrowser) && !_editorHistory.IsSuspended)
        {
            _contentBrowserPanel?.OfferToForgetRefusedStep(undo);
        }
    }

    // ADR-0140, P10: with a cutscene document active, the clipboard shortcuts act on that document and on nothing else.
    private bool IsCutsceneDocumentActive()
    {
        return _editorContext.ActiveDocument?.Kind == EditorDocumentKind.Cutscene;
    }

    // The screen commands act on the document in front: a screen opened earlier keeps its selection behind the others.
    private bool IsScreenDocumentActive()
    {
        return _editorContext.ActiveDocument?.Kind == EditorDocumentKind.UIScreen;
    }

    private void ReportCutsceneRefusal(string refusal)
    {
        _cutsceneOutlinerPanel?.ShowRefusal(refusal);
    }

    private void ExecuteDuplicate()
    {
        if (IsCutsceneDocumentActive())
        {
            ReportCutsceneRefusal(_activeCutsceneInspectorPanel?.DuplicateSelectedAction());
            return;
        }

        if (!IsScreenDocumentActive())
        {
            return;
        }

        if (_activeScreenPreviewPanel == null || !_screenSelection.SelectedNodeId.HasValue) return;
        var document = _activeScreenPreviewPanel.CurrentDocument;
        if (document == null) return;
        // Checked before the command is built, so a refused duplicate leaves no empty step in the history.
        if (!DuplicateNodeCommand.CanDuplicate(document, _screenSelection.SelectedNodeId.Value)) return;

        var cmd = new DuplicateNodeCommand(document, _screenSelection.SelectedNodeId.Value);
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(cmd);
        RefreshScreenPanelsAfterCommand();

        if (cmd.CreatedNode != null)
        {
            _screenSelection.Select(cmd.CreatedNode.Id);
        }
    }

    private void ExecuteCopy()
    {
        if (IsCutsceneDocumentActive())
        {
            ReportCutsceneRefusal(_activeCutsceneInspectorPanel?.CopySelectedAction());
            return;
        }

        if (!IsScreenDocumentActive())
        {
            return;
        }

        if (_activeScreenPreviewPanel == null || !_screenSelection.SelectedNodeId.HasValue) return;
        var document = _activeScreenPreviewPanel.CurrentDocument;
        if (document == null) return;
        var node = document.FindNode(_screenSelection.SelectedNodeId.Value);
        if (node == null) return;

        var clone = node.DeepClone();
        var tempDoc = new UIScreenDocument();
        tempDoc.SetRoot(clone);
        _nodeClipboard = new UIScreenXamlSerializer().Serialize(tempDoc);
        _nodeClipboardAttachments = [];
    }

    private void ExecuteCut()
    {
        if (IsCutsceneDocumentActive())
        {
            ReportCutsceneRefusal(_activeCutsceneInspectorPanel?.CutSelectedAction());
            return;
        }

        if (!IsScreenDocumentActive())
        {
            return;
        }

        // Refused before the copy, so the clipboard keeps what it held.
        var selectedDocument = _activeScreenPreviewPanel?.CurrentDocument;
        var selectedNode = _screenSelection.SelectedNodeId.HasValue
            ? selectedDocument?.FindNode(_screenSelection.SelectedNodeId.Value)
            : null;
        if (selectedNode != null && !RemoveNodeCommand.CanRemove(selectedDocument, selectedNode))
        {
            RefuseScreenEdit("Cut", "The root node of a screen cannot be cut.");
            return;
        }

        ExecuteCopy();
        if (_nodeClipboard == null || !_screenSelection.SelectedNodeId.HasValue) return;
        var document = _activeScreenPreviewPanel?.CurrentDocument;
        if (document == null) return;
        var node = document.FindNode(_screenSelection.SelectedNodeId.Value);
        if (node == null) return;
        var cmd = new RemoveNodeCommand(document, node);
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(cmd);
        _nodeClipboardAttachments = cmd.RemovedAttachments;
        _screenSelection.ClearSelection();
        RefreshScreenPanelsAfterCommand();
    }

    private void RefuseScreenEdit(string title, string message)
    {
        Logs.WriteWarning(message);
        _messageBoxes.ShowMessage(title, message);
    }

    private void ExecutePaste()
    {
        if (IsCutsceneDocumentActive())
        {
            ReportCutsceneRefusal(_activeCutsceneInspectorPanel?.PasteAction());
            return;
        }

        if (!IsScreenDocumentActive())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_nodeClipboard) || _activeScreenPreviewPanel == null) return;
        var document = _activeScreenPreviewPanel.CurrentDocument;
        if (document == null) return;

        if (!EditorClipboard.TryReadScreenNode(_nodeClipboard, out var parsedDoc)) return;
        var pasteNode = parsedDoc.Root.DeepClone();
        var cmd = new PasteNodeCommand(document, pasteNode, _screenSelection.SelectedNodeId, _nodeClipboardAttachments);
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(cmd);
        RefreshScreenPanelsAfterCommand();
        _screenSelection.Select(cmd.InsertedNode.Id);
    }

    /// <summary>
    /// Rebuilds the active screen preview and syncs all panels after an undo/redo.
    /// </summary>
    private void RefreshScreenPanelsAfterCommand()
    {
        if (_activeScreenPreviewPanel?.CurrentDocument == null)
        {
            return;
        }

        var doc = _activeScreenPreviewPanel.CurrentDocument;
        _activeScreenPreviewPanel.LoadDocumentDirectly(doc);
    }

    private void RefreshViewsAfterHistoryCommand(EditorHistoryContext context)
    {
        switch (context.Kind)
        {
            case EditorHistoryContextKind.World:
                RefreshWorldSelectionViews();
                _worldViewportPanel?.ApplyRestoredSelection();
                break;

            case EditorHistoryContextKind.UIScreen:
                RefreshScreenPanelsAfterCommand();
                break;

            case EditorHistoryContextKind.Material:
                RefreshMaterialViews();
                break;

            case EditorHistoryContextKind.Entity:
                RefreshEntityAssetViews();
                RefreshHistoryContextTitle(context);
                break;

            case EditorHistoryContextKind.AnimationClip:
                if (_animationClipPreviewPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetAnimationClipDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.ContentBrowser:
                break;
        }
    }

    private void OnEditorHistoryChanged(object sender, EditorHistoryChangedEventArgs e)
    {
        if (e.ChangeKind == EditorHistoryStackChangeKind.Executed
            && e.Context.Kind == EditorHistoryContextKind.World)
        {
            RefreshWorldSelectionViews();
            return;
        }

        if (e.ChangeKind == EditorHistoryStackChangeKind.Executed
            && e.Context.Kind == EditorHistoryContextKind.Entity)
        {
            RefreshEntityAssetViews();
            RefreshHistoryContextTitle(e.Context);
        }
    }

    private MGElement GetOrCreateEntityDetailsContent()
    {
        if (_entityDetailsPanel == null)
        {
            _entityDetailsPanel = new EntityDetailsPanel(_mainWindow)
            {
                GameModeEdits = _pendingGameModeEdits,
                MessageBoxes = _messageBoxes,
            };
            _entityDetailsPanel.SelectedComponentChanged += OnEntityDetailsSelectedComponentChanged;
            _entityDetailsPanel.EntityVisibilityChanged += _ => _entitiesPanel?.RefreshRowOpacities();
        }

        _entityDetailsContent ??= _entityDetailsPanel.CreateContent();
        RefreshWorldInspectorView();
        return _entityDetailsContent;
    }

    private MGElement GetOrCreateLogsContent()
    {
        _logsPanel ??= new LogsPanel(_mainWindow, _loggerEditor);
        _logsContent ??= _logsPanel.CreateContent();
        return _logsContent;
    }

    private MGElement GetOrCreateEditorPreferencesContent()
    {
        // ADR-0091: the store is created with the editor runtime, before the dock layout is built.
        _editorPreferencesPanel ??= new EditorPreferencesPanel(_mainWindow, _editorRuntime.Preferences);
        return _editorPreferencesPanel.CreateContent();
    }

    /// <summary>Windows &gt; Editor Preferences: docks the tool panel like Windows &gt; Audio, or makes it the active tab.</summary>
    private void OpenEditorPreferencesPanel()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return;
        }

        if (!IsDockPanelPresent(EditorPanelIds.EditorPreferences))
        {
            EnsureContextualToolPanelPresent(EditorPanelIds.EditorPreferences);
        }

        ActivateDockPanel(EditorPanelIds.EditorPreferences);
    }

    private MGElement GetOrCreateDebugToolsContent()
    {
        _debugToolsPanel ??= new DebugToolsDockPanel(_mainWindow, () => _editorRuntime?.DebugTools, () => _editorRuntime?.GameManager?.CurrentWorld);
        return _debugToolsPanel.CreateContent();
    }

    /// <summary>Windows &gt; Debug Tools: docks the tool panel like Windows &gt; Audio, or makes it the active tab.</summary>
    private void OpenDebugToolsPanel()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return;
        }

        if (!IsDockPanelPresent(EditorPanelIds.DebugTools))
        {
            EnsureContextualToolPanelPresent(EditorPanelIds.DebugTools);
        }

        ActivateDockPanel(EditorPanelIds.DebugTools);
        RefreshAudioProfilerPresence();
    }

    private MGElement GetOrCreateAudioProfilerContent()
    {
        // The single audio service of the editor, which the play-in-editor session shares.
        _audioProfilerPanel ??= new AudioProfilerPanel(_mainWindow, () => _editorRuntime?.AudioSystemComponent?.Service);
        _audioProfilerContent ??= _audioProfilerPanel.CreateContent();
        return _audioProfilerContent;
    }

    /// <summary>
    /// Windows &gt; Audio: docks the registered "Audio" tool panel by the path of <see cref="EnsureContextualToolPanelPresent"/>
    /// (a tab of the Content Browser / Logs group, without changing the default layout), or only makes it the active tab when it
    /// is already in the dock.
    /// </summary>
    private void OpenAudioProfilerPanel()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return;
        }

        if (!IsDockPanelPresent(EditorPanelIds.AudioProfiler))
        {
            EnsureContextualToolPanelPresent(EditorPanelIds.AudioProfiler);
        }

        ActivateDockPanel(EditorPanelIds.AudioProfiler);
        RefreshAudioProfilerPresence();
    }

    /// <summary>
    /// The dock host raises its events (and <see cref="EnsureContextualToolPanelPresent"/> raises none) at points where the
    /// model is not always settled, so the presence of the "Audio" panel is recomputed from the model after the fact and kept
    /// in a flag: <see cref="Update"/> must not walk the layout tree on every frame.
    /// </summary>
    private void RefreshAudioProfilerPresence()
    {
        bool isPresent = IsDockPanelPresent(EditorPanelIds.AudioProfiler);
        if (isPresent && !_isAudioProfilerPresent)
        {
            // Docked (again): start from what the backend publishes now, not from where the last reading stopped.
            _audioProfilerPanel?.Reset();
        }

        _isAudioProfilerPresent = isPresent;

        // The "Debug Tools" panel reads its values each frame too, and its presence is found at the same points.
        _isDebugToolsPresent = IsDockPanelPresent(EditorPanelIds.DebugTools);
    }

    private void OnDockHostLayoutChangedRefreshAudioProfilerPresence(object sender, EventArgs e)
    {
        RefreshAudioProfilerPresence();
    }

    private bool IsDockPanelPresent(string panelId)
    {
        var layoutModel = _dockHost?.LayoutModel;
        return layoutModel != null
            && (layoutModel.FindPanelById(panelId) != null || layoutModel.FindFloatingGroupOf(panelId) != null);
    }

    private EditorPanelRegistry CreatePanelRegistry()
    {
        return new EditorPanelRegistry(new[]
        {
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.WorldViewport,
                Title = "World Viewport",
                Kind = EditorPanelKind.Document,
                CanClose = false,
                CanFloat = false,
                ContentFactory = GetOrCreateWorldViewportContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.Hierarchy,
                Title = "Hierarchy",
                Kind = EditorPanelKind.Tool,
                CanClose = false,
                ContentFactory = GetOrCreateHierarchyContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.Inspector,
                Title = "Inspector",
                Kind = EditorPanelKind.Tool,
                CanClose = false,
                ContentFactory = GetOrCreateInspectorContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.Toolbox,
                Title = "Toolbox",
                Kind = EditorPanelKind.Tool,
                CanClose = false,
                ContentFactory = GetOrCreateToolboxContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.ContentBrowser,
                Title = "Content Browser",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateContentBrowserContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.Output,
                Title = "Logs",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateLogsContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.AudioProfiler,
                Title = "Audio",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateAudioProfilerContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.DebugTools,
                Title = "Debug Tools",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateDebugToolsContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.EditorPreferences,
                Title = "Editor Preferences",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateEditorPreferencesContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.Animation2dTimeline,
                Title = "Animation2D Timeline",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateAnimation2dTimelineContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.CutsceneTimeline,
                Title = "Cutscene Timeline",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateCutsceneTimelineContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.VisualEffectTimeline,
                Title = "Effect Timeline",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateVisualEffectTimelineContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.ParticleTimeline,
                Title = "Particle Timeline",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateParticleTimelineContent,
            },
            new EditorPanelDescriptor
            {
                Id = EditorPanelIds.AnimationClipTimeline,
                Title = "Clip Timeline",
                Kind = EditorPanelKind.Tool,
                ContentFactory = GetOrCreateAnimationClipTimelineContent,
            },
        }, FindPluginPanelDescriptor);
    }

    private void OnDockHostActivePanelChanged(object sender, DockPanelNode panel)
    {
        if (panel.Id == EditorPanelIds.Output)
        {
            _logsPanel?.Refresh();
        }

        if (panel.Id == EditorPanelIds.WorldViewport)
        {
            ActivateWorldDocument();
        }
        else if (TryGetUIScreenPreviewPanel(panel.Id, out var previewPanel))
        {
            ActivateScreenDocument(panel.Id, previewPanel);
        }
        else if (TryGetAnimationClipPreviewPanel(panel.Id, out var animationClipPreviewPanel))
        {
            ActivateAnimationClipDocument(panel.Id, animationClipPreviewPanel);
        }
        else if (TryGetEntityAssetEditorPanel(panel.Id, out var entityAssetEditorPanel))
        {
            ActivateEntityDocument(panel.Id, entityAssetEditorPanel);
        }
        else if (TryGetSpriteAssetInspectorPanel(panel.Id, out var spriteInspectorPanel))
        {
            ActivateSpriteDocument(panel.Id, spriteInspectorPanel);
        }
        else if (TryGetParticleAssetInspectorPanel(panel.Id, out var particleInspectorPanel))
        {
            ActivateParticleDocument(panel.Id, particleInspectorPanel);
        }
        else if (TryGetAudioMixerPanel(panel.Id, out var audioMixerPanel))
        {
            ActivateAudioMixerDocument(panel.Id, audioMixerPanel);
        }
        else if (TryGetAnimation2dAssetInspectorPanel(panel.Id, out var animation2dInspectorPanel))
        {
            ActivateAnimation2dDocument(panel.Id, animation2dInspectorPanel);
        }
        else if (TryGetMaterialAssetInspectorPanel(panel.Id, out var materialInspectorPanel))
        {
            ActivateMaterialDocument(panel.Id, materialInspectorPanel);
        }
        else if (TryGetTileMapEditorPanel(panel.Id, out var tileMapEditorPanel))
        {
            ActivateTileMapDocument(panel.Id, tileMapEditorPanel);
        }
        else if (TryGetCutsceneAssetInspectorPanel(panel.Id, out var cutsceneInspectorPanel))
        {
            ActivateCutsceneDocument(panel.Id, cutsceneInspectorPanel);
        }
        else if (_assetPreviewPanels.TryGetValue(panel.Id, out var assetPreviewPanel))
        {
            ActivateAssetPreviewDocument(panel.Id, assetPreviewPanel);
        }
        else if (TryGetStaticModelDocumentPanel(panel.Id, out var staticModelDocumentPanel))
        {
            ActivateStaticModelDocument(panel.Id, staticModelDocumentPanel);
        }
        else if (TryGetVisualEffectDocumentPanel(panel.Id, out var visualEffectDocumentPanel))
        {
            ActivateVisualEffectDocument(panel.Id, visualEffectDocumentPanel);
        }
        else if (TryGetTextureDocumentPanel(panel.Id, out var textureDocumentPanel))
        {
            ActivateTextureDocument(panel.Id, textureDocumentPanel);
        }
        else if (TryGetSoundAssetInspectorPanel(panel.Id, out var soundDocumentPanel))
        {
            ActivateSoundDocument(panel.Id, soundDocumentPanel);
        }
        else if (TryGetMaterialGraphPanel(panel.Id, out var materialGraphPanel))
        {
            ActivateMaterialGraphDocument(panel.Id, materialGraphPanel);
        }
        else if (TryGetTextureFlipbooksPanel(panel.Id, out var textureFlipbooksPanel))
        {
            ActivateTextureFlipbooksDocument(panel.Id, textureFlipbooksPanel);
        }
        else
        {
            TryActivatePluginDocument(panel.Id);
        }

        RefreshActiveHistoryContext(panel.Id);
    }

    private void ActivateDockPanel(string panelId)
    {
        var targetGroup = _dockHost?.LayoutModel?
            .GetAllTabGroups()
            .FirstOrDefault(group => group.Panels.Any(panel => panel.Id == panelId));
        if (targetGroup == null)
        {
            BringFloatingPanelToFront(panelId);
            return;
        }

        if (targetGroup.ActivePanelId != panelId)
        {
            targetGroup.SetActivePanel(panelId);
        }
    }

    private void BringFloatingPanelToFront(string panelId)
    {
        if (_dockHost == null)
        {
            return;
        }

        foreach (var floatingWindow in _dockHost.FloatingWindows)
        {
            if (floatingWindow.GroupNode.Panels.Any(panel => panel.Id == panelId))
            {
                floatingWindow.GroupNode.SetActivePanel(panelId);
                floatingWindow.BringToFront();
                return;
            }
        }
    }

    private void ShowAbout()
        => _messageBoxes.ShowMessage("About CasaEngine",
            $"CasaEngine Editor\nVersion {typeof(GameEditor).Assembly.GetName().Version}");

    private void OpenProjectLauncher() => OpenProjectLauncher(newProject: false);

    private void OpenProjectLauncher(bool newProject)
    {
        if (_playModeService?.IsPlaySessionActive == true)
        {
            Logs.WriteWarning("Play mode is active: stop the play session before switching project.");
            return;
        }

        ShowProjectLauncher(newProject);
    }

    private void ShowProjectLauncher(bool newProject = false)
    {
        var launcher = new ProjectLauncherWindow(_mainWindow, QueueProjectOpen, QueueProjectCreate, _messageBoxes,
            RecentProjectsFolder, ExitWithoutProject);
        launcher.Show(newProject);
    }

    private string RecentProjectsFolder
        => RecentProjectsStore.DirectoryFor(_editorRuntime?.Preferences, _automationOptions.HasAutomation);

    // The menus come with the first project: without one the window has nothing left to offer.
    private void ExitWithoutProject()
    {
        if (_menuBar == null)
        {
            Exit();
        }
    }

    private void HookViewportInputCoordination()
    {
        _desktop.HighPriorityMouseHandler.LMBPressedInside += (_, e) =>
        {
            _worldViewportPanel?.ReleaseInputIfOutside(e.Position);
            foreach (var materialViewportPanel in _materialViewportPanels.Values)
            {
                materialViewportPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var materialGraphPanel in _materialGraphPanels.Values)
            {
                materialGraphPanel.Preview?.ReleaseInputIfOutside(e.Position);
            }

            foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
            {
                entityAssetEditorPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var assetPreviewPanel in _assetPreviewPanels.Values)
            {
                assetPreviewPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var staticModelDocumentPanel in _staticModelDocumentPanels.Values)
            {
                staticModelDocumentPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var visualEffectDocumentPanel in _visualEffectDocumentPanels.Values)
            {
                visualEffectDocumentPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
            {
                animationClipPreviewPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var textureDocumentPanel in _textureDocumentPanels.Values)
            {
                textureDocumentPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
            {
                spriteInspectorPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
            {
                particleInspectorPanel.ReleaseInputIfOutside(e.Position);
            }

            foreach (var cutsceneInspectorPanel in _cutsceneInspectorPanels.Values)
            {
                cutsceneInspectorPanel.ReleaseInputIfOutside(e.Position);
            }
        };
    }

    private void QueueProjectOpen(string fileName)
    {
        // The question comes first (P8): Cancel queues nothing and keeps the current project, without the launcher.
        _projectSwitchGate.Request(() => _pendingProjectLauncherAction = () =>
        {
            CloseAllDocumentsOfCurrentProject();
            try
            {
                EditorProjectAuthoringService.LoadProject(fileName, _editorRuntimeContext ??= GameSettings.CreateRuntimeContext());
            }
            catch (Exception ex)
            {
                // The launcher comes back once the message is dismissed, as it did after the native box.
                _messageBoxes.ShowMessage("Error", $"Failed to open project:\n{ex.Message}", OpenProjectLauncher);
            }
        });
    }

    private void QueueProjectCreate(string projectName, string path)
    {
        _projectSwitchGate.Request(() => _pendingProjectLauncherAction = () =>
        {
            // Checked again before the documents of the current project are closed: the folder may have changed.
            if (EditorProjectAuthoringService.FindExistingProjectFile(projectName, path) is { } existingFile)
            {
                _messageBoxes.ShowMessage("New Project",
                    EditorProjectAuthoringService.DescribeOccupiedProjectFolder(existingFile), OpenProjectLauncher);
                return;
            }

            CloseAllDocumentsOfCurrentProject();
            try
            {
                EditorProjectAuthoringService.CreateProject(projectName, path, _editorRuntimeContext ??= GameSettings.CreateRuntimeContext());
                new RecentProjectsStore(Path.Combine(RecentProjectsFolder, RecentProjectsStore.FileName))
                    .Remember(Path.Combine(path, projectName + Constants.FileNameExtensions.Project));
            }
            catch (Exception ex)
            {
                // The launcher comes back once the message is dismissed, as it did after the native box.
                _messageBoxes.ShowMessage("Error", $"Failed to create project:\n{ex.Message}", OpenProjectLauncher);
            }
        });
    }

    /// <summary>
    /// Runs what opens or creates a project, once the play session is over: loaded inside it, the project would get back the edited
    /// world of the previous one at Stop. A session that does not stop refuses the action.
    /// </summary>
    internal static void RunProjectAction(Action action, Func<bool> isPlaying, Action stopPlaying)
    {
        if (isPlaying())
        {
            Logs.WriteInfo("Play mode stops: another project is opened.");
            stopPlaying();
            if (isPlaying())
            {
                Logs.WriteError("The play session could not be stopped: the project is not changed.");
                return;
            }
        }

        action();
    }

    private void ProcessPendingProjectLauncherAction()
    {
        var action = _pendingProjectLauncherAction;
        if (action == null)
        {
            return;
        }

        _pendingProjectLauncherAction = null;
        RunProjectAction(action, () => _playModeService?.IsPlaySessionActive == true || _playSessionController?.Host != null, StopPlayMode);
    }

    /// <summary>File &gt; Save and Ctrl+S: asks before overwriting the screens and entity assets another program changed,
    /// then saves. Under automation nothing is asked, and those documents are refused by their save.</summary>
    private void RequestSaveProject()
    {
        EditorColorPicks.CommitOpen();
        bool canSave = _playModeService?.IsPlaySessionActive != true
                       && !string.IsNullOrWhiteSpace(EditorProjectSession.CurrentProjectFilePath);
        if (_automationOptions.HasAutomation || !canSave)
        {
            SaveCurrentProject();
            return;
        }

        AskBeforeOverwriting(OverwritableDocumentIds(), () => SaveCurrentProject());
    }

    /// <summary>The documents whose save asks before overwriting what another program wrote.</summary>
    private IEnumerable<string> OverwritableDocumentIds()
        => _screenPreviewPanels.Keys.Concat(_entityAssetEditorPanels.Keys).Concat(_materialGraphPanels.Keys);

    /// <summary>Whether this screen, entity asset or material graph is modified and another program changed its files.</summary>
    private bool IsDocumentInConflict(string panelId)
        => TryGetMaterialGraphPanel(panelId, out var graphPanel)
            ? IsMaterialGraphInConflict(panelId, graphPanel)
            : _entityAssetEditorPanels.TryGetValue(panelId, out var entityPanel)
            ? IsEntityDocumentModified(panelId, entityPanel) && entityPanel.HasExternalConflict()
            : TryGetUIScreenPreviewPanel(panelId, out var previewPanel)
              && IsScreenDocumentModified(panelId)
              && previewPanel.HasExternalConflict();

    /// <summary>One question per document in conflict, then <paramref name="proceed"/>. A "No" leaves the conflict: the
    /// save that follows refuses that document, which cancels a close that needed it.</summary>
    private void AskBeforeOverwriting(IEnumerable<string> panelIds, Action proceed)
        => ScreenOverwriteQuestions.Run(panelIds, IsDocumentInConflict, AskToOverwrite, proceed);

    private void AskToOverwrite(string panelId, Action<bool> answered)
    {
        if (TryGetMaterialGraphPanel(panelId, out var graphPanel))
        {
            AskToOverwriteMaterialGraph(graphPanel, answered);
            return;
        }

        if (_entityAssetEditorPanels.TryGetValue(panelId, out var entityPanel))
        {
            AskToOverwriteEntityAsset(entityPanel, answered);
            return;
        }

        if (!TryGetUIScreenPreviewPanel(panelId, out var previewPanel))
        {
            answered(false);
            return;
        }

        // Taken when the question is asked: the answer covers this content, not what is on disk when it is given.
        var version = previewPanel.ReadExternalVersion();
        // "No" is the default and the Escape answer: a reflex Enter must not destroy the other program's version.
        _messageBoxes.Show("Screen changed on disk",
            $"{previewPanel.DescribeChangedFiles(version)} changed on disk since it was loaded. Save the screen anyway?",
            new[] { "Yes", "No" }, defaultButtonIndex: 1, cancelButtonIndex: 1,
            answeredButton =>
            {
                bool overwrite = answeredButton == 0;
                if (overwrite)
                {
                    previewPanel.AcceptExternalVersion(version);
                }

                answered(overwrite);
            });
    }

    private void AskToOverwriteEntityAsset(EntityAssetEditorPanel entityPanel, Action<bool> answered)
    {
        // Taken when the question is asked, as for a screen.
        var version = entityPanel.ReadExternalVersion();
        _messageBoxes.Show("Asset changed on disk",
            $"{Path.GetFileName(entityPanel.LoadedRelativePath)} changed on disk since it was loaded. Save the asset anyway?",
            new[] { "Yes", "No" }, defaultButtonIndex: 1, cancelButtonIndex: 1,
            answeredButton =>
            {
                bool overwrite = answeredButton == 0;
                if (overwrite)
                {
                    entityPanel.AcceptExternalVersion(version);
                }

                answered(overwrite);
            });
    }

    /// <summary>Passes the answer of a save question on, asking about the documents to overwrite first when it saves.</summary>
    private void AnswerAfterOverwriteQuestions(EditorSaveAnswer answer, IEnumerable<string> panelIds,
        Action<EditorSaveAnswer> answered)
    {
        if (answer != EditorSaveAnswer.Save)
        {
            answered(answer);
            return;
        }

        AskBeforeOverwriting(panelIds, () => answered(answer));
    }

    private bool SaveCurrentProject() =>
        TryPersistWorld(SaveCurrentProjectCore, error => ShowWorldPersistenceError("Save Project", error));

    internal static bool TryPersistWorld(Func<bool> operation, Action<string> reportRefusal)
    {
        try
        {
            return operation();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        {
            // No save error may close the editor: the message names it and the world stays modified.
            if (exception is not (InvalidOperationException or IOException or UnauthorizedAccessException))
            {
                Logs.WriteError(exception.ToString());
            }

            reportRefusal(exception.Message);
            return false;
        }
    }

    private void ShowWorldPersistenceError(string title, string error)
    {
        Logs.WriteError($"{title}: {error}");
        _messageBoxes.ShowMessage(title, error);
    }

    private bool SaveCurrentProjectCore()
    {
        if (_playModeService?.IsPlaySessionActive == true)
        {
            Logs.WriteWarning("Play mode is active: stop the play session before saving the project.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(EditorProjectSession.CurrentProjectFilePath))
        {
            Logs.WriteWarning("No project is currently loaded.");
            return false;
        }

        if (IsProjectWorldNotLoaded)
        {
            ShowWorldPersistenceError("Save Project", "Nothing is saved: the world of the project is not loaded yet. Open a world, or open the project again.");
            return false;
        }

        // Before any document is written: none may hold the provisional content of a gesture (ADR-0441).
        _editorHistory.CancelInteractiveEdit();
        // A save asked from outside takes no focus from the field: the name is applied before anything is written.
        CommitPendingNames();

        SaveSelectedAnimation2dInspector();
        SaveSelectedCutsceneInspector();
        SaveDirtyScreenDocuments();
        SaveDirtyMaterialInspectors();
        SaveDirtyTextureDocuments();
        SaveDirtyStaticModelDocuments();
        SaveDirtyVisualEffectDocuments();
        SaveDirtySpriteInspectors();
        SaveDirtySoundInspectors();
        SaveDirtyTextureFlipbooksDocuments();
        SaveDirtyMaterialGraphDocuments();
        SaveDirtyAnimationClips();
        SaveDirtyParticleInspectors();
        SaveDirtyAudioMixers();
        SaveDirtyAnimation2dInspectors();
        SaveDirtyCutsceneInspectors();
        SaveDirtyEntityAssetEditors();
        SaveDirtyPluginDocuments();

        // The game modes edited from the world inspector are written first: a failed write keeps the world modified.
        bool gameModesSaved = _pendingGameModeEdits.TrySaveAll(out _);

        // So are the shared assets edited through viewport handles.
        bool sharedAssetsSaved = _handleEditing.TrySaveAssets();

        var currentWorld = _editorRuntime?.GameManager.CurrentWorld;
        if (IsWorldWaiting)
        {
            // The world shown is an empty one: the content of the real one, if it was ever opened, is what must reach its file.
            _reloadedWorld.Save(GameSettings.ProjectSettings.FirstWorldLoaded);
            currentWorld = null;
        }
        else if (ShowsWorldLeftByProject && currentWorld.Entities.Count == 0)
        {
            // A project without first world: there is nothing of it to write but its settings.
            currentWorld = null;
        }

        EditorProjectAuthoringService.SaveProject(currentWorld);
        EditorAssetCatalogService.Save();
        if (gameModesSaved && sharedAssetsSaved)
        {
            _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport));
        }
        else
        {
            Logs.WriteWarning(gameModesSaved
                ? "An asset edited in the viewport could not be saved: the world stays modified."
                : "A game mode could not be saved: the world stays modified.");
        }
        var report = ModifiedDocuments.DescribeProjectSave(EditorProjectSession.CurrentProjectFilePath, GetModifiedDocumentTitles());
        if (report.Complete)
        {
            Logs.WriteInfo(report.Message);
        }
        else
        {
            Logs.WriteWarning(report.Message);
        }

        return gameModesSaved && sharedAssetsSaved;
    }

    private void SaveSelectedAnimation2dInspector()
    {
        string activeDocumentPanelId = GetActiveDocumentPanelId();
        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetAnimation2dAssetInspectorPanel(activeDocumentPanelId, out var animation2dInspectorPanel))
        {
            TrySaveAnimation2dDocument(activeDocumentPanelId, animation2dInspectorPanel);
        }
    }

    private void SaveSelectedCutsceneInspector()
    {
        string activeDocumentPanelId = GetActiveDocumentPanelId();
        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetCutsceneAssetInspectorPanel(activeDocumentPanelId, out var cutsceneInspectorPanel))
        {
            TrySaveCutsceneDocument(activeDocumentPanelId, cutsceneInspectorPanel);
        }
    }

    private void SaveDockLayout()
    {
        try
        {
            SavePersistedDockLayout();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowWorldPersistenceError("Save Layout", exception.Message);
        }
    }

    private void LoadDockLayout()
    {
        if (!TryLoadPersistedDockLayout(logOutcome: true))
        {
            ResetDockLayoutToDefault();
        }

        SyncActiveEditorDocumentFromDockState();
        SyncContextualToolPanels();
    }

    private void ResetDockLayout()
    {
        ResetDockLayoutToDefault();
        SyncActiveEditorDocumentFromDockState();
        SyncContextualToolPanels();
    }

    private Func<MGElement> GetPanelContentFactory(string panelId)
    {
        if (PluginPanels.IsPluginPanelId(panelId))
        {
            // Also without its plugin: the panel then says it is unavailable, and keeps its place for when the plugin is back.
            return () => PluginPanelViews.GetOrCreate(panelId);
        }

        if (_panelRegistry != null && _panelRegistry.TryGetDescriptor(panelId, out var descriptor))
        {
            return descriptor.ContentFactory;
        }

        if (_screenPreviewPanels.TryGetValue(panelId, out var previewPanel))
        {
            return previewPanel.CreateContent;
        }

        if (_animationClipPreviewPanels.TryGetValue(panelId, out var animationClipPreviewPanel))
        {
            return animationClipPreviewPanel.CreateContent;
        }

        if (_materialInspectorPanels.TryGetValue(panelId, out _))
        {
            return () => GetOrCreateMaterialViewportContent(panelId);
        }

        if (_cutsceneInspectorPanels.TryGetValue(panelId, out var cutsceneInspectorPanel))
        {
            return cutsceneInspectorPanel.CreateContent;
        }

        if (_entityAssetEditorPanels.TryGetValue(panelId, out var entityAssetEditorPanel))
        {
            return entityAssetEditorPanel.CreateContent;
        }

        if (_tileMapEditorPanels.TryGetValue(panelId, out var tileMapEditorPanel))
        {
            return tileMapEditorPanel.CreateContent;
        }

        if (TryGetAudioMixerPanel(panelId, out var audioMixerPanel))
        {
            return audioMixerPanel.CreateContent;
        }

        if (TryGetSpriteAssetInspectorPanel(panelId, out var spriteInspectorPanel))
        {
            return spriteInspectorPanel.CreateDocumentContent;
        }

        if (TryGetParticleAssetInspectorPanel(panelId, out var particleInspectorPanel))
        {
            return particleInspectorPanel.CreateWorkspaceContent;
        }

        if (TryGetAnimation2dAssetInspectorPanel(panelId, out var animation2dInspectorPanel))
        {
            return animation2dInspectorPanel.CreateContent;
        }

        if (TryGetSoundAssetInspectorPanel(panelId, out var soundInspectorPanel))
        {
            return soundInspectorPanel.CreateContent;
        }

        if (TryGetMaterialGraphPanel(panelId, out var materialGraphPanel))
        {
            return materialGraphPanel.CreateContent;
        }

        if (TryGetTextureFlipbooksPanel(panelId, out var textureFlipbooksPanel))
        {
            return textureFlipbooksPanel.CreateContent;
        }

        if (TryGetTextureDocumentPanel(panelId, out var textureDocumentPanel))
        {
            return textureDocumentPanel.CreateContent;
        }

        if (TryGetStaticModelDocumentPanel(panelId, out var staticModelDocumentPanel))
        {
            return staticModelDocumentPanel.CreateContent;
        }

        if (TryGetVisualEffectDocumentPanel(panelId, out var visualEffectDocumentPanel))
        {
            return visualEffectDocumentPanel.CreateWorkspaceContent;
        }

        if (_assetPreviewPanels.TryGetValue(panelId, out var assetPreviewPanel))
        {
            return assetPreviewPanel.CreateContent;
        }

        return () => CreateUnavailablePanelContent(panelId);
    }

    private MGElement CreateUnavailablePanelContent(string panelId, string reason = "The saved layout references a panel that is not registered in this editor build.")
    {
        var panel = new MGStackPanel(_mainWindow, Orientation.Vertical)
        {
            Spacing = 6,
            Padding = new MonoGame.Extended.Thickness(8),
        };

        panel.TryAddChild(new MGTextBlock(_mainWindow, $"Panel unavailable: {panelId}")
        {
            WrapText = true,
        });

        panel.TryAddChild(new MGTextBlock(_mainWindow, reason)
        {
            WrapText = true,
        });

        return panel;
    }

    private string GetPersistedLayoutPath()
    {
        var projectDirectory = GetCurrentProjectDirectory();
        if (string.IsNullOrWhiteSpace(projectDirectory) || !Directory.Exists(projectDirectory))
        {
            return null;
        }

        return Path.Combine(projectDirectory, EditorLayoutDirectoryName, EditorLayoutFileName);
    }

    private void SavePersistedDockLayout()
    {
        if (_dockHost == null)
        {
            return;
        }

        var layoutPath = GetPersistedLayoutPath();
        if (string.IsNullOrWhiteSpace(layoutPath))
        {
            Logs.WriteWarning("Cannot save editor layout because no project directory is available.");
            return;
        }

        var layoutDirectory = Path.GetDirectoryName(layoutPath);
        if (!string.IsNullOrWhiteSpace(layoutDirectory))
        {
            Directory.CreateDirectory(layoutDirectory);
        }

        SafeFileWrite.Write(layoutPath, Encoding.UTF8.GetBytes(_dockHost.SaveLayoutToJson(indented: true)));
        SavePersistedViewportViewState();
        Logs.WriteInfo($"Editor layout saved: {layoutPath}");
    }

    private string GetPersistedViewportStatePath()
    {
        var projectDirectory = GetCurrentProjectDirectory();
        if (string.IsNullOrWhiteSpace(projectDirectory) || !Directory.Exists(projectDirectory))
        {
            return null;
        }

        return Path.Combine(projectDirectory, EditorLayoutDirectoryName, EditorViewportStateFileName);
    }

    private void SavePersistedViewportViewState()
    {
        var statePath = GetPersistedViewportStatePath();
        if (string.IsNullOrWhiteSpace(statePath))
        {
            return;
        }

        var viewState = _worldViewportPanel?.CaptureViewState() ?? _pendingWorldViewportViewState;
        if (!viewState.HasValue)
        {
            return;
        }

        try
        {
            var stateDirectory = Path.GetDirectoryName(statePath);
            if (!string.IsNullOrWhiteSpace(stateDirectory))
            {
                Directory.CreateDirectory(stateDirectory);
            }

            SafeFileWrite.Write(statePath, Encoding.UTF8.GetBytes(EditorViewportViewStateSerializer.Save(viewState.Value).ToString()));
        }
        catch (Exception ex)
        {
            Logs.WriteWarning($"Failed to save the viewport view state '{statePath}': {ex.Message}");
        }
    }

    private void LoadPersistedViewportViewState()
    {
        var statePath = GetPersistedViewportStatePath();
        if (string.IsNullOrWhiteSpace(statePath) || !File.Exists(statePath))
        {
            return;
        }

        EditorViewportViewState viewState;
        try
        {
            var json = JsonHelper.ParseObject(File.ReadAllText(statePath));
            if (!EditorViewportViewStateSerializer.TryLoad(json, out viewState))
            {
                WarnUnreadableEditorFile("viewport view state", statePath, "it holds no view state");
                return;
            }
        }
        catch (Exception ex)
        {
            WarnUnreadableEditorFile("viewport view state", statePath, ex.Message);
            return;
        }

        try
        {
            if (_worldViewportPanel != null)
            {
                _worldViewportPanel.RestoreViewState(viewState);
            }
            else
            {
                _pendingWorldViewportViewState = viewState;
            }
        }
        catch (Exception ex)
        {
            // The file is sound: nothing to copy aside.
            Logs.WriteWarning($"Failed to restore the viewport view state '{statePath}': {ex.Message}");
        }
    }

    /// <summary>An editor file that cannot be read is copied aside, so that the next save does not lose it.</summary>
    private static void WarnUnreadableEditorFile(string kind, string path, string reason)
    {
        string copy = EditorPreferencesStore.KeepInvalidCopy(path);
        string kept = copy == null ? string.Empty : $" A copy was kept in '{copy}'.";
        Logs.WriteWarning($"Failed to load the {kind} '{path}': {reason}.{kept}");
    }

    private bool TryLoadPersistedDockLayout(bool logOutcome)
    {
        if (_dockHost == null)
        {
            return false;
        }

        var layoutPath = GetPersistedLayoutPath();
        if (string.IsNullOrWhiteSpace(layoutPath) || !File.Exists(layoutPath))
        {
            if (logOutcome)
            {
                Logs.WriteWarning("No persisted editor layout was found.");
            }

            return false;
        }

        string json;
        try
        {
            json = File.ReadAllText(layoutPath);
            DockLayoutSerializer.FromJson(json, null);
        }
        catch (Exception ex)
        {
            WarnUnreadableEditorFile("persisted editor layout", layoutPath, ex.Message);
            return false;
        }

        try
        {
            ApplyPersistedDockLayout(json);
            RefreshAudioProfilerPresence();
            ReleaseAbsentPluginPanels();
            _ = GetOrCreateLogsContent();
            LoadPersistedViewportViewState();

            if (logOutcome)
            {
                Logs.WriteInfo($"Editor layout loaded: {layoutPath}");
            }

            return true;
        }
        catch (Exception ex)
        {
            // The file is sound: nothing to copy aside.
            Logs.WriteWarning($"Failed to apply the persisted editor layout '{layoutPath}': {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Loads the saved layout without losing a document (ADR-0576). The documents it names are opened from their files first;
    /// a document panel that cannot be opened is removed with a warning; a document that is open but not in the layout keeps a
    /// tab in the document area.
    /// </summary>
    private void ApplyPersistedDockLayout(string json)
    {
        // Read first: a layout that cannot be read changes nothing.
        var savedLayout = DockLayoutSerializer.FromJson(json, null);
        var savedDocuments = savedLayout.GetAllPanels()
            .Concat(savedLayout.GetAllAutoHidePanels())
            .Concat(savedLayout.FloatingGroups.SelectMany(floating => floating.Group.Panels))
            .Where(panel => IsAssetDocumentPanelId(panel.Id))
            .ToList();

        var openIds = new List<string>();
        CollectOpenDocumentPanelIds(openIds);

        var lostDocuments = new List<DockPanelNode>();
        Dictionary<string, string> filesByDocumentKey = null;
        foreach (var saved in savedDocuments)
        {
            if (openIds.Contains(saved.Id))
            {
                continue;
            }

            string fullPath = FindDocumentFile(saved.Id, ref filesByDocumentKey);
            if (fullPath == null || !File.Exists(fullPath))
            {
                Logs.WriteWarning($"The saved layout names the document '{saved.Title}', but its file '{fullPath ?? saved.Id}' does not exist: its panel is removed.");
                lostDocuments.Add(saved);
            }
            else if (!TryOpenSavedDocument(fullPath) || FindDocumentPanelNode(saved.Id) == null)
            {
                Logs.WriteWarning($"The saved layout names the document '{saved.Title}', but '{fullPath}' could not be opened: its panel is removed.");
                lostDocuments.Add(saved);
            }
        }

        var openPanels = CollectOpenDocumentPanels();
        _dockHost.LoadLayoutFromJson(json, GetPanelContentFactory);
        KeepOpenDocumentPanels(openPanels);

        foreach (var lost in lostDocuments)
        {
            var panel = FindDocumentPanelNode(lost.Id);
            if (panel != null)
            {
                _dockHost.ClosePanel(panel);
            }
        }
    }

    /// <summary>One document that cannot be opened must not cost the rest of the layout.</summary>
    private bool TryOpenSavedDocument(string fullPath)
    {
        try
        {
            return TryOpenEditorAsset(fullPath);
        }
        catch (Exception ex)
        {
            Logs.WriteException(new Exception($"Cannot open the document '{fullPath}'", ex));
            return false;
        }
    }

    /// <summary>The tabs of the open documents, wherever they are.</summary>
    private List<DockPanelNode> CollectOpenDocumentPanels()
    {
        var openIds = new List<string>();
        CollectOpenDocumentPanelIds(openIds);
        var openPanels = new List<DockPanelNode>();
        foreach (string panelId in openIds)
        {
            var panel = FindDocumentPanelNode(panelId);
            if (panel != null)
            {
                openPanels.Add(panel);
            }
        }

        return openPanels;
    }

    /// <summary>Takes the panels out of the floating windows and the auto-hide strips, without closing them: replacing the
    /// docked tree leaves those where they are.</summary>
    private void TakeOutOfFloatingAndAutoHidden(List<DockPanelNode> panels)
    {
        var model = _dockHost.LayoutModel;
        foreach (var panel in panels)
        {
            model.RemoveFromAutoHide(panel);
            var floatingGroup = model.FindFloatingGroupOf(panel.Id);
            if (floatingGroup == null)
            {
                continue;
            }

            floatingGroup.Group.RemovePanel(panel);
            if (floatingGroup.Group.IsEmpty)
            {
                model.RemoveFloatingGroup(floatingGroup);
            }
        }
    }

    /// <summary>After the layout was replaced: each open document keeps its title, and one that has no place in the new layout
    /// is docked in the document area with its content.</summary>
    private void KeepOpenDocumentPanels(List<DockPanelNode> openPanels)
    {
        foreach (var open in openPanels)
        {
            var loaded = FindDocumentPanelNode(open.Id);
            if (loaded != null)
            {
                loaded.Title = open.Title;
                continue;
            }

            var documentGroup = GetDocumentDockGroup();
            if (documentGroup == null)
            {
                Logs.WriteWarning($"The layout has no document area: the document '{open.Title}' has no tab.");
                continue;
            }

            open.IsPinned = true;
            DockOperation.DockAsTab(_dockHost.LayoutModel, open, documentGroup);
        }
    }

    private static readonly string[] DocumentPrefixesKeyedByAssetId =
    [
        EditorPanelIds.UIScreenDocumentPrefix,
        EditorPanelIds.MaterialAssetDocumentPrefix,
        EditorPanelIds.EntityAssetDocumentPrefix,
        EditorPanelIds.Animation2dAssetDocumentPrefix,
        EditorPanelIds.SpriteAssetDocumentPrefix,
        EditorPanelIds.AnimationClipAssetDocumentPrefix,
        EditorPanelIds.ParticleAssetDocumentPrefix,
        EditorPanelIds.SoundAssetDocumentPrefix,
        EditorPanelIds.TextureFlipbooksAssetDocumentPrefix,
        EditorPanelIds.AudioMixerAssetDocumentPrefix,
        EditorPanelIds.CutsceneAssetDocumentPrefix,
        EditorPanelIds.TileMapAssetDocumentPrefix,
    ];

    private static readonly string[] DocumentPrefixesKeyedByFilePath =
    [
        EditorPanelIds.TextureAssetDocumentPrefix,
        EditorPanelIds.StaticModelAssetDocumentPrefix,
        EditorPanelIds.VisualEffectAssetDocumentPrefix,
        EditorPanelIds.AssetPreviewDocumentPrefix,
        EditorPanelIds.MaterialGraphDocumentPrefix,
    ];

    private static bool IsAssetDocumentPanelId(string panelId)
        => DocumentPrefixesKeyedByAssetId.Any(prefix => panelId.StartsWith(prefix, StringComparison.Ordinal))
           || DocumentPrefixesKeyedByFilePath.Any(prefix => panelId.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>The file of a document panel id: the catalog file of the asset id it ends with, or the project file whose path
    /// gives its key (<see cref="CreateAssetPreviewDocumentKey"/>). Null when none is found.</summary>
    private static string FindDocumentFile(string panelId, ref Dictionary<string, string> filesByDocumentKey)
    {
        string projectPath = EngineEnvironment.ProjectPath;
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            return null;
        }

        foreach (string prefix in DocumentPrefixesKeyedByAssetId)
        {
            if (panelId.StartsWith(prefix, StringComparison.Ordinal))
            {
                return Guid.TryParseExact(panelId.AsSpan(prefix.Length), "N", out var assetId)
                       && AssetCatalog.Get(assetId) is { } assetInfo
                    ? Path.Combine(projectPath, assetInfo.FileName)
                    : null;
            }
        }

        if (filesByDocumentKey == null)
        {
            filesByDocumentKey = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string file in EnumerateProjectFiles(projectPath))
            {
                filesByDocumentKey[CreateAssetPreviewDocumentKey(file)] = file;
            }
        }

        foreach (string prefix in DocumentPrefixesKeyedByFilePath)
        {
            if (panelId.StartsWith(prefix, StringComparison.Ordinal))
            {
                return filesByDocumentKey.GetValueOrDefault(panelId[prefix.Length..]);
            }
        }

        return null;
    }

    /// <summary>The files of a project, without the folders of Git and of the editor, and without those that cannot be
    /// listed.</summary>
    private static IEnumerable<string> EnumerateProjectFiles(string projectPath)
        => new FileSystemEnumerable<string>(projectPath, (ref FileSystemEntry entry) => entry.ToFullPath(),
            new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true })
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry)
                => !entry.FileName.SequenceEqual(".git") && !entry.FileName.SequenceEqual(".casaeditor"),
        };

    private void ResetDockLayoutToDefault()
    {
        if (_dockHost == null)
        {
            return;
        }

        // ADR-0576: the open documents come back as tabs of the document area of the default layout.
        var openPanels = CollectOpenDocumentPanels();
        TakeOutOfFloatingAndAutoHidden(openPanels);
        _dockHost.LayoutModel.RootNode = CreateDefaultDockLayout();
        KeepOpenDocumentPanels(openPanels);
        RefreshAudioProfilerPresence();
        ReleaseAbsentPluginPanels();
    }

    private DockNode CreateDefaultDockLayout()
    {
        _panelRegistry ??= CreatePanelRegistry();
        return new EditorShellLayoutBuilder(_panelRegistry).CreateDefaultLayout();
    }

    private string GetCurrentProjectDirectory()
    {
        var projectFile = EditorProjectSession.CurrentProjectFilePath;
        if (!string.IsNullOrWhiteSpace(projectFile))
        {
            var directory = Path.GetDirectoryName(projectFile);
            if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
            {
                return directory;
            }
        }

        return Environment.CurrentDirectory;
    }

    /// <summary>
    /// T4.5 (D17), made asynchronous by ADR-0041 and generalised to every modifiable document by ADR-0143: asks whether to save a modified document before a USER close
    /// removes its panel (<see cref="MGDockHost.PanelClosing"/> - raised before the removal, for a tab's close button,
    /// "Close Others"/"Close All", a floating window's tab close, the auto-hide drawer's close, and closing a whole
    /// floating window; never for <c>RemovePanel</c>, <c>ClosePanel</c> or <c>CloseFloatingWindow</c> called by
    /// application code). The MGUI question answers later, so <see cref="_modifiedScreenCloseCoordinator"/> refuses the
    /// close now and redoes it by code once the answer lets it go. Every open document of a modifiable kind is
    /// considered (see <see cref="TryGetSavableDocument"/>); every other panel closes unconditionally.
    /// </summary>
    private void OnDockHostPanelClosing(object sender, CancelEventArgs<DockPanelNode> e)
    {
        if (e?.Data == null || !IsDocumentAskedBeforeClose(e.Data.Id))
        {
            return;
        }

        DockPanelNode panel = e.Data;
        MGFloatingDockWindow closingWindow = (e as DockPanelClosingEventArgs)?.ClosingFloatingWindow;
        Action retryWindowClose = closingWindow == null ? null : () => RetryFloatingWindowClose(closingWindow);

        if (_modifiedScreenCloseCoordinator.OnClosing(panel.Id, () => CloseDocumentPanelAfterAnswer(panel), retryWindowClose))
        {
            e.Cancel = true;
        }
    }

    /// <summary>The documents whose user close asks "save before closing?" when they are modified: every open document of a
    /// modifiable kind (the tile map and the read-only asset preview have nothing to modify).</summary>
    private bool IsDocumentAskedBeforeClose(string panelId)
        => TryGetSavableDocument(panelId, out _);

    private bool IsDocumentModifiedBeforeClose(string panelId)
        => TryGetSavableDocument(panelId, out var document) && document.IsModified();

    private void AskSaveBeforeClosingDocument(string panelId, Action<ModifiedScreenCloseDecision.Answer> answered)
    {
        if (!TryGetSavableDocument(panelId, out var document))
        {
            return;
        }

        _messageBoxes.AskSave($"Close {document.Kind}", $"Save changes to '{document.Title}' before closing?",
            answer => AnswerAfterOverwriteQuestions(answer, new[] { panelId },
                confirmed => answered(ToModifiedScreenCloseAnswer(confirmed))));
    }

    private bool TrySaveDocumentBeforeClose(string panelId)
        => TryGetSavableDocument(panelId, out var document) && document.TrySave();

    /// <summary>Closes a document panel whose close question was answered with Save (saved) or Don't Save. <see cref="MGDockHost.ClosePanel"/>
    /// finds the panel wherever it is, floating windows included; its <see cref="MGDockHost.PanelRemoved"/> runs
    /// <see cref="OnDockHostPanelRemoved"/>, as the user's close did.</summary>
    private bool CloseDocumentPanelAfterAnswer(DockPanelNode panel)
    {
        if (_dockHost?.ClosePanel(panel) == true)
        {
            return true;
        }

        Logs.WriteWarning($"Cannot close document '{panel.Title}': the dock host no longer holds its panel.");
        return false;
    }

    /// <summary>D5: retries the close of a whole floating window refused for a modified screen, once that screen is closed:
    /// the retry asks about the window's next modified screen. Closing the window's last panel closes the window itself
    /// (MGUI ADR-0018), in which case there is nothing to retry.</summary>
    private void RetryFloatingWindowClose(MGFloatingDockWindow window)
    {
        if (_dockHost != null && _dockHost.FloatingWindows.Contains(window))
        {
            window.TryCloseWindow();
        }
    }

    private static ModifiedScreenCloseDecision.Answer ToModifiedScreenCloseAnswer(EditorSaveAnswer answer)
        => answer switch
        {
            EditorSaveAnswer.Save => ModifiedScreenCloseDecision.Answer.Yes,
            EditorSaveAnswer.DontSave => ModifiedScreenCloseDecision.Answer.No,
            _ => ModifiedScreenCloseDecision.Answer.Cancel,
        };


    /// <summary>
    /// T4.5 (D17), made asynchronous by ADR-0041 and widened by ADR-0143: asks whether to save every still-modified
    /// document, and the world, before the game exits. The MGUI question answers later, so <see cref="_modifiedScreensExitCoordinator"/> cancels this exit,
    /// asks, and requests the exit again (<see cref="Game.Exit"/>) once the answer lets it go. Under automation, nothing is
    /// asked - the abandoned documents are logged instead, exactly as the author decided for every other unattended path.
    /// MonoGame 3.8.5.1's <see cref="ExitingEventArgs.Cancel"/> is documented "Set to true to cancel closing the game".
    /// </summary>
    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        if (_modifiedScreensExitCoordinator?.OnExiting() == true)
        {
            args.Cancel = true;
            return;
        }

        // A number field read when it is left still holds the typed text: leave it before the preferences are written.
        CommitFocusedTextBox(_desktop);
        // The question of the exit has already kept it when something asked; an exit under automation asks nothing.
        EditorColorPicks.CommitOpen();

        // A question raised by the last save stays on screen: quitting again leaves.
        if (CompleteMaterialGraphGenerations() && !_automationOptions.HasAutomation)
        {
            args.Cancel = true;
            return;
        }

        _editorRuntime?.Preferences?.Flush();
        EntityDetailsPanel.SaveSharedInspectorSettings();
        _remoteControl?.Stop();
        // Only here, past the question that may cancel the exit: the history ends with the editor.
        FileReplacement.DeleteKeptCopies();
        base.OnExiting(sender, args);
    }

    /// <summary>The "<c>Kind: title</c>" line of every open document that is modified right now, the world included.</summary>
    private IReadOnlyList<string> GetModifiedDocumentTitles()
    {
        // A name typed in an Inspector that still has the focus is a change too: the window can be closed over it.
        CommitPendingNames();

        var documents = new List<EditorSavableDocument>();
        CollectSavableDocuments(documents, includeWorld: true);
        return ModifiedDocuments.GetModifiedTitles(documents);
    }

    private void CommitPendingNames()
    {
        // A colour still being picked is a change too: its entry is made before the documents are read or written.
        EditorColorPicks.CommitOpen();
        _entityDetailsPanel?.CommitPendingName();
        _entityAssetInspectorPanel?.CommitPendingName();
        CommitMaterialGraphEdits();
    }

    private static void LogDocumentsAbandonedByAutomatedExit(IReadOnlyList<string> titles)
    {
        string abandonedTitles = string.Join(", ", titles);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Exiting with {titles.Count} modified document(s) abandoned: {abandonedTitles}");
        Logs.WriteInfo($"[Automation] Exiting with {titles.Count} modified document(s) abandoned: {abandonedTitles}");
    }

    private void AskSaveBeforeQuitting(IReadOnlyList<string> titles, Action<ModifiedScreenCloseDecision.Answer> answered)
    {
        string list = string.Join("\n", titles.Select(title => $"- {title}"));
        _messageBoxes.AskSave("Quit", $"Save changes to the modified documents before quitting?\n\n{list}",
            answer => AnswerAfterOverwriteQuestions(answer, OverwritableDocumentIds(),
                confirmed => answered(ToModifiedScreenCloseAnswer(confirmed))));
    }

    /// <summary>Saves every modified document and the world; false, with <paramref name="failureWarning"/> logged, when one is
    /// still modified afterwards. A running game session is stopped first: saving the project is refused during a session (P6).</summary>
    private bool TrySaveAllModifiedDocuments(string failureWarning, string outcome)
    {
        if (_playModeService?.IsPlaySessionActive == true)
        {
            StopPlayMode();
        }

        var documents = new List<EditorSavableDocument>();
        CollectSavableDocuments(documents, includeWorld: true);
        return ModifiedDocuments.TrySaveAllOrReport(documents, failureWarning, outcome,
            canShowMessage: !_automationOptions.HasAutomation,
            Logs.WriteWarning, (title, message) => _messageBoxes.ShowMessage(title, message));
    }

    private void AskSaveBeforeOpeningProject(IReadOnlyList<string> titles, Action<ModifiedScreenCloseDecision.Answer> answered)
    {
        string list = string.Join("\n", titles.Select(title => $"- {title}"));
        _messageBoxes.AskSave("Open Project", $"Save changes to the modified documents before opening another project?\n\n{list}",
            answer => AnswerAfterOverwriteQuestions(answer, OverwritableDocumentIds(),
                confirmed => answered(ToModifiedScreenCloseAnswer(confirmed))));
    }

    /// <summary>Closes every document of the project being left, with a tab or without one (a layout reset leaves documents
    /// in the tables without a tab, P11), so none keeps paths relative to the old project (P8). Each tab is closed through
    /// <see cref="MGDockHost.ClosePanel"/>, which raises <see cref="MGDockHost.PanelRemoved"/> and so
    /// <see cref="ReleaseDocumentPanel"/>; a document with no tab is released directly. Tool panels and the world stay.</summary>
    private void CloseAllDocumentsOfCurrentProject()
    {
        var panelIds = new List<string>();
        CollectOpenDocumentPanelIds(panelIds);
        foreach (string panelId in panelIds)
        {
            DockPanelNode node = FindDocumentPanelNode(panelId);
            if (node == null || _dockHost?.ClosePanel(node) != true)
            {
                ReleaseDocumentPanel(panelId);
            }
        }

        panelIds.Clear();
        CollectOpenDocumentPanelIds(panelIds);
        if (panelIds.Count > 0)
        {
            Logs.WriteWarning($"Documents of the previous project are still open: {string.Join(", ", panelIds)}");
        }
    }

    /// <summary>The ids held by the document tables: the eleven modifiable kinds, the tile map, the animation clip and the read-only asset preview.</summary>
    private void CollectOpenDocumentPanelIds(List<string> panelIds)
    {
        panelIds.AddRange(_screenPreviewPanels.Keys);
        panelIds.AddRange(_materialInspectorPanels.Keys);
        panelIds.AddRange(_spriteInspectorPanels.Keys);
        panelIds.AddRange(_particleInspectorPanels.Keys);
        panelIds.AddRange(_soundInspectorPanels.Keys);
        panelIds.AddRange(_textureFlipbooksPanels.Keys);
        panelIds.AddRange(_materialGraphPanels.Keys);
        panelIds.AddRange(_audioMixerPanels.Keys);
        panelIds.AddRange(_cutsceneInspectorPanels.Keys);
        panelIds.AddRange(_animation2dInspectorPanels.Keys);
        panelIds.AddRange(_entityAssetEditorPanels.Keys);
        panelIds.AddRange(_textureDocumentPanels.Keys);
        panelIds.AddRange(_staticModelDocumentPanels.Keys);
        panelIds.AddRange(_visualEffectDocumentPanels.Keys);
        panelIds.AddRange(_animationClipPreviewPanels.Keys);
        panelIds.AddRange(_tileMapEditorPanels.Keys);
        panelIds.AddRange(_assetPreviewPanels.Keys);
        CollectPluginDocumentPanelIds(panelIds);
    }

    /// <summary>The node of the panel <paramref name="panelId"/> wherever <see cref="MGDockHost.ClosePanel"/> looks for it, in
    /// its order: floating windows, auto-hidden panels, then the layout tree. Null when the host holds no such panel.</summary>
    private DockPanelNode FindDocumentPanelNode(string panelId)
    {
        if (_dockHost == null)
        {
            return null;
        }

        foreach (var floatingWindow in _dockHost.FloatingWindows)
        {
            foreach (DockPanelNode floatingPanel in floatingWindow.GroupNode.Panels)
            {
                if (string.Equals(floatingPanel.Id, panelId, StringComparison.Ordinal))
                {
                    return floatingPanel;
                }
            }
        }

        var layoutModel = _dockHost.LayoutModel;
        if (layoutModel == null)
        {
            return null;
        }

        foreach (DockPanelNode autoHidden in layoutModel.GetAllAutoHidePanels())
        {
            if (string.Equals(autoHidden.Id, panelId, StringComparison.Ordinal))
            {
                return autoHidden;
            }
        }

        return layoutModel.FindPanelById(panelId);
    }

    private void OnDockHostPanelRemoved(object sender, DockPanelNode panel)
        => ReleaseDocumentPanel(panel.Id);

    /// <summary>Frees what the editor holds for the panel <paramref name="panelId"/>: its table entries, history and modified
    /// state. Run by <see cref="OnDockHostPanelRemoved"/> when the dock host closes the panel, and directly for a document
    /// that has no tab left (<see cref="CloseAllDocumentsOfCurrentProject"/>).</summary>
    private void ReleaseDocumentPanel(string panelId)
    {
        if (TryReleasePluginPanel(panelId))
        {
            return;
        }

        if (string.Equals(panelId, EditorPanelIds.ParticleTimeline, StringComparison.Ordinal))
        {
            _particleTimelinePanel?.SetDocument(null);
            return;
        }

        if (string.Equals(panelId, EditorPanelIds.VisualEffectTimeline, StringComparison.Ordinal))
        {
            _visualEffectTimelinePanel?.SetDocument(null);
            return;
        }

        if (string.Equals(panelId, EditorPanelIds.AudioProfiler, StringComparison.Ordinal))
        {
            // Closed: the meters are no longer read. The model may not be settled yet, so the flag is not recomputed from it.
            _isAudioProfilerPresent = false;
        }

        if (string.Equals(panelId, EditorPanelIds.DebugTools, StringComparison.Ordinal))
        {
            _isDebugToolsPresent = false;
        }

        if (TryGetUIScreenPreviewPanel(panelId, out var previewPanel))
        {
            previewPanel.ReleaseFonts();
            _screenPreviewPanels.Remove(panelId);
            _screenPreviewPanelTitles.Remove(panelId);
            _screenCommandStacks.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId));
            if (ReferenceEquals(_activeScreenPreviewPanel, previewPanel))
            {
                _activeScreenPreviewPanel = null;
            }
        }

        if (TryGetMaterialAssetInspectorPanel(panelId, out var materialInspectorPanel))
        {
            materialInspectorPanel.DirtyStateChanged -= OnMaterialInspectorDirtyStateChanged;
            materialInspectorPanel.Dispose();
            _materialInspectorPanels.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Material, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Material, panelId));
            if (_materialViewportPanels.Remove(panelId, out var materialViewportPanel))
            {
                materialViewportPanel.Dispose();
            }

            _materialInspectorPanelTitles.Remove(panelId);
            if (ReferenceEquals(_activeMaterialInspectorPanel, materialInspectorPanel))
            {
                SetActiveMaterialInspectorPanel(null);
            }
        }

        if (TryGetEntityAssetEditorPanel(panelId, out var entityAssetEditorPanel))
        {
            entityAssetEditorPanel.Dispose();
            _entityAssetEditorPanels.Remove(panelId);
            _entityAssetEditorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Entity, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Entity, panelId));
            if (ReferenceEquals(_activeEntityAssetEditorPanel, entityAssetEditorPanel))
            {
                SetActiveEntityAssetEditorPanel(null);
            }
        }

        if (TryGetSpriteAssetInspectorPanel(panelId, out var spriteInspectorPanel))
        {
            spriteInspectorPanel.DirtyStateChanged -= OnSpriteInspectorDirtyStateChanged;
            spriteInspectorPanel.Dispose();
            _spriteInspectorPanels.Remove(panelId);
            _spriteInspectorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId));
            if (ReferenceEquals(_activeSpriteInspectorPanel, spriteInspectorPanel))
            {
                _activeSpriteInspectorPanel = null;
                RefreshSpriteViews();
            }
        }

        if (TryGetParticleAssetInspectorPanel(panelId, out var particleInspectorPanel))
        {
            if (ReferenceEquals(_particleTimelinePanel?.Document, particleInspectorPanel))
            {
                _particleTimelinePanel.SetDocument(null);
            }
            particleInspectorPanel.DirtyStateChanged -= OnParticleInspectorDirtyStateChanged;
            particleInspectorPanel.Dispose();
            _particleInspectorPanels.Remove(panelId);
            _particleInspectorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId));
            if (ReferenceEquals(_activeParticleInspectorPanel, particleInspectorPanel))
            {
                _activeParticleInspectorPanel = null;
                _particleHierarchyPanel?.SetSelection(null);
            }
        }

        CloseTextureFlipbooksDocument(panelId);
        CloseMaterialGraphDocument(panelId);

        if (_soundInspectorPanels.TryGetValue(panelId, out var soundInspectorPanel))
        {
            if (ReferenceEquals(_activeSoundPanel, soundInspectorPanel))
            {
                _activeSoundPanel = null;
                RefreshSoundViews();
            }

            // Disposing stops the preview: a closed tab must not keep playing.
            soundInspectorPanel.DirtyStateChanged -= OnSoundInspectorDirtyStateChanged;
            soundInspectorPanel.Dispose();
            _soundInspectorPanels.Remove(panelId);
            _soundInspectorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Sound, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Sound, panelId));
        }

        if (_textureDocumentPanels.TryGetValue(panelId, out var textureDocumentPanel))
        {
            if (ReferenceEquals(_activeTexturePanel, textureDocumentPanel))
            {
                _activeTexturePanel = null;
                RefreshTextureViews();
            }

            // Disposing releases the viewport, the preview world and the texture of the image.
            CloseTextureDocumentPanel(panelId, textureDocumentPanel);
        }

        if (_staticModelDocumentPanels.TryGetValue(panelId, out var staticModelDocumentPanel))
        {
            if (ReferenceEquals(_activeStaticModelPanel, staticModelDocumentPanel))
            {
                _activeStaticModelPanel = null;
                RefreshStaticModelViews();
            }

            // Disposing releases the viewport, the preview world and the buffers of the model.
            CloseStaticModelDocumentPanel(panelId, staticModelDocumentPanel);
        }

        if (_visualEffectDocumentPanels.TryGetValue(panelId, out var visualEffectDocumentPanel))
        {
            if (ReferenceEquals(_activeVisualEffectPanel, visualEffectDocumentPanel))
            {
                _activeVisualEffectPanel = null;
                _visualEffectHierarchyPanel?.SetSelection(null);
                RefreshVisualEffectViews();
            }

            // Disposing stops the effect and releases the viewport and the preview world.
            CloseVisualEffectDocumentPanel(panelId, visualEffectDocumentPanel);
        }

        if (_assetPreviewPanels.TryGetValue(panelId, out var assetPreviewPanel))
        {
            if (ReferenceEquals(_activeAssetPreviewPanel, assetPreviewPanel))
            {
                _activeAssetPreviewPanel = null;
                RefreshAssetPreviewViews();
            }

            // Disposing stops the audio and releases the viewport, the textures and the model of the preview.
            assetPreviewPanel.Dispose();
            _assetPreviewPanels.Remove(panelId);
        }

        if (TryGetAudioMixerPanel(panelId, out var audioMixerPanel))
        {
            CloseAudioMixerPanel(panelId, audioMixerPanel);
        }

        if (TryGetCutsceneAssetInspectorPanel(panelId, out var cutsceneInspectorPanel))
        {
            cutsceneInspectorPanel.DirtyStateChanged -= OnCutsceneInspectorDirtyStateChanged;
            if (ReferenceEquals(_cutsceneDetailsPanel?.Document, cutsceneInspectorPanel))
            {
                // Text typed and not yet validated is written before the document is disposed, never after.
                _cutsceneDetailsPanel.FlushPendingText();
            }

            cutsceneInspectorPanel.Dispose();
            _cutsceneInspectorPanels.Remove(panelId);
            _cutsceneInspectorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Cutscene, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Cutscene, panelId));
            if (ReferenceEquals(_activeCutsceneInspectorPanel, cutsceneInspectorPanel))
            {
                _activeCutsceneInspectorPanel = null;
            }

            if (ReferenceEquals(_cutsceneOutlinerPanel?.Document, cutsceneInspectorPanel))
            {
                _cutsceneOutlinerPanel.SetEditorPanel(null);
            }

            if (ReferenceEquals(_cutsceneDetailsPanel?.Document, cutsceneInspectorPanel))
            {
                _cutsceneDetailsPanel.SetEditorPanel(null);
            }

            if (ReferenceEquals(_cutsceneTimelinePanel?.Document, cutsceneInspectorPanel))
            {
                _cutsceneTimelinePanel.SetEditorPanel(null);
            }
        }

        if (TryGetAnimation2dAssetInspectorPanel(panelId, out var animation2dInspectorPanel))
        {
            animation2dInspectorPanel.DirtyStateChanged -= OnAnimation2dInspectorDirtyStateChanged;
            animation2dInspectorPanel.Dispose();
            _animation2dInspectorPanels.Remove(panelId);
            _animation2dInspectorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Animation2d, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Animation2d, panelId));
            if (ReferenceEquals(_activeAnimation2dInspectorPanel, animation2dInspectorPanel))
            {
                _activeAnimation2dInspectorPanel = null;
                RefreshAnimation2dViews();
            }
        }

        if (TryGetAnimationClipPreviewPanel(panelId, out var animationClipPreviewPanel))
        {
            if (ReferenceEquals(_animationClipTimelinePanel?.Document, animationClipPreviewPanel))
            {
                _animationClipTimelinePanel.SetDocument(null);
            }

            if (ReferenceEquals(_activeAnimationClipPanel, animationClipPreviewPanel))
            {
                _activeAnimationClipPanel = null;
                RefreshAnimationClipViews();
            }

            animationClipPreviewPanel.Dispose();
            _animationClipPreviewPanels.Remove(panelId);
            _animationClipPreviewPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, panelId));
        }

        if (TryGetTileMapEditorPanel(panelId, out var tileMapEditorPanel))
        {
            tileMapEditorPanel.Dispose();
            _tileMapEditorPanels.Remove(panelId);
            _tileMapEditorPanelTitles.Remove(panelId);
            _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.TileMap, panelId));
            _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.TileMap, panelId));
            if (ReferenceEquals(_activeTileMapEditorPanel, tileMapEditorPanel))
            {
                _activeTileMapEditorPanel = null;
                RefreshTileMapViews();
            }
        }

        SyncActiveEditorDocumentFromDockState();
        RefreshActiveHistoryContext();
    }

    // The history follows the panel the author presses in: a tab shown since the start is never activated.
    private void FollowPointerPress()
    {
        var mouse = _windowInputSource.GetMouseState();
        bool pressed = mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed;
        bool newPress = pressed && !_wasPointerPressed;
        _wasPointerPressed = pressed;
        if (!newPress)
        {
            return;
        }

        // A press in a menu is not a press in the panel under it.
        for (var menu = _desktop.ActiveContextMenu; menu != null; menu = menu.ActiveContextMenu)
        {
            if (menu.HoveredElement != null)
            {
                return;
            }
        }

        foreach (var window in _desktop.Windows)
        {
            FollowPressedWindow(window);
        }
    }

    // A window covered by another one at the pointer has no hovered element.
    private void FollowPressedWindow(MGWindow window)
    {
        FollowPressedElement(window.HoveredElement);
        foreach (var nested in window.NestedWindows)
        {
            FollowPressedWindow(nested);
        }
    }

    private void FollowPressedElement(MGElement pressed)
    {
        if (pressed == null || _dockHost?.LayoutModel == null)
        {
            return;
        }

        // Asked first: floating or hidden at a side, the Content Browser is in none of the tab groups.
        if (_contentBrowserContent?.IsSelfOrAncestorOf(pressed) == true)
        {
            RefreshActiveHistoryContext(EditorPanelIds.ContentBrowser);
            return;
        }

        var layout = _dockHost.LayoutModel;
        foreach (var group in layout.GetAllTabGroups())
        {
            if (FollowPressedPanel(group.Panels, pressed))
            {
                return;
            }
        }

        // Floating or hidden at a side, a panel is in none of the tab groups above.
        foreach (var floating in layout.FloatingGroups)
        {
            if (FollowPressedPanel(floating.Group.Panels, pressed))
            {
                return;
            }
        }

        FollowPressedPanel(layout.GetAllAutoHidePanels(), pressed);
    }

    private bool FollowPressedPanel(IEnumerable<DockPanelNode> panels, MGElement pressed)
    {
        foreach (var panel in panels)
        {
            // The logs have no history: a press there leaves it where it is.
            if (panel.Id != EditorPanelIds.Output && panel.GetCachedContent()?.IsSelfOrAncestorOf(pressed) == true)
            {
                RefreshActiveHistoryContext(panel.Id);
                return true;
            }
        }

        return false;
    }

    private void RefreshActiveHistoryContext(string activePanelId = null)
    {
        if (string.Equals(activePanelId, EditorPanelIds.ContentBrowser, StringComparison.Ordinal))
        {
            _editorHistory.SetActiveContext(EditorHistoryContext.ContentBrowser);
            return;
        }

        var context = EditorHistoryContext.FromDocument(_editorContext.ActiveDocument);
        if (context.IsEmpty)
        {
            _editorHistory.Deactivate();
            return;
        }

        _editorHistory.SetActiveContext(context);
    }

    private string GetActiveDocumentPanelId()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return null;
        }

        foreach (var group in _dockHost.LayoutModel.GetAllTabGroups())
        {
            if (group.IsDocumentArea && !string.IsNullOrWhiteSpace(group.ActivePanelId))
            {
                return group.ActivePanelId;
            }
        }

        return null;
    }

    private List<string> GetOpenDocumentPanelIds()
    {
        var result = new List<string>();
        if (_dockHost?.LayoutModel == null)
        {
            return result;
        }

        foreach (var group in _dockHost.LayoutModel.GetAllTabGroups())
        {
            if (!group.IsDocumentArea)
            {
                continue;
            }

            foreach (var panel in group.Panels)
            {
                if (!result.Contains(panel.Id))
                {
                    result.Add(panel.Id);
                }
            }
        }

        return result;
    }

    private DockPanelNode CreateDocumentPanelNode(string panelId)
    {
        if (_panelRegistry != null
            && _panelRegistry.TryGetDescriptor(panelId, out var descriptor)
            && descriptor.Kind == EditorPanelKind.Document)
        {
            return new DockPanelNode(descriptor.Id)
            {
                Title = descriptor.Id == EditorPanelIds.WorldViewport ? GetWorldDocumentTitle() : descriptor.Title,
                DockableType = DockableType.Document,
                CanClose = descriptor.CanClose,
                CanFloat = descriptor.CanFloat,
                CanAutoHide = descriptor.CanAutoHide,
                ContentFactory = descriptor.ContentFactory,
            };
        }

        if (TryGetUIScreenPreviewPanel(panelId, out var previewPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetScreenDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = previewPanel.CreateContent,
            };
        }

        if (TryGetAnimationClipPreviewPanel(panelId, out var animationClipPreviewPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetAnimationClipDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = animationClipPreviewPanel.CreateContent,
            };
        }

        if (TryGetTileMapEditorPanel(panelId, out var tileMapEditorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetTileMapDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = tileMapEditorPanel.CreateContent,
            };
        }

        if (TryGetEntityAssetEditorPanel(panelId, out var entityAssetEditorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetEntityDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = entityAssetEditorPanel.CreateContent,
            };
        }

        if (TryGetSpriteAssetInspectorPanel(panelId, out var spriteInspectorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetSpriteDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = spriteInspectorPanel.CreateDocumentContent,
            };
        }

        if (TryGetParticleAssetInspectorPanel(panelId, out var particleInspectorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetParticleDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = particleInspectorPanel.CreateWorkspaceContent,
            };
        }

        if (TryGetCutsceneAssetInspectorPanel(panelId, out var cutsceneInspectorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetCutsceneDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = cutsceneInspectorPanel.CreateContent,
            };
        }

        if (TryGetAnimation2dAssetInspectorPanel(panelId, out var animation2dInspectorPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetAnimation2dDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = animation2dInspectorPanel.CreateContent,
            };
        }

        if (TryGetMaterialAssetInspectorPanel(panelId, out _))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetMaterialDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = () => GetOrCreateMaterialViewportContent(panelId),
            };
        }

        if (TryGetAudioMixerPanel(panelId, out var audioMixerPanel))
        {
            return new DockPanelNode(panelId)
            {
                Title = GetAudioMixerDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = audioMixerPanel.CreateContent,
            };
        }

        return null;
    }

    private DockPanelNode CreateRegisteredToolPanelNode(string panelId)
    {
        if (_panelRegistry == null
            || !_panelRegistry.TryGetDescriptor(panelId, out var descriptor)
            || descriptor.Kind != EditorPanelKind.Tool)
        {
            return null;
        }

        return new DockPanelNode(descriptor.Id)
        {
            Title = descriptor.Title,
            DockableType = DockableType.Tool,
            CanClose = descriptor.CanClose,
            CanFloat = descriptor.CanFloat,
            CanAutoHide = descriptor.CanAutoHide,
            ContentFactory = descriptor.ContentFactory,
        };
    }

    private ContextualToolPanelRegistry GetContextualToolPanelRegistry()
    {
        if (_contextualToolPanelRegistry == null)
        {
            _contextualToolPanelRegistry = new ContextualToolPanelRegistry();
            _contextualToolPanelRegistry.Register(EditorDocumentKind.Animation2d, EditorPanelIds.Animation2dTimeline);
            _contextualToolPanelRegistry.Register(EditorDocumentKind.Cutscene, EditorPanelIds.CutsceneTimeline);
            _contextualToolPanelRegistry.Register(EditorDocumentKind.VisualEffect, EditorPanelIds.VisualEffectTimeline);
            _contextualToolPanelRegistry.Register(EditorDocumentKind.Particle, EditorPanelIds.ParticleTimeline);
            _contextualToolPanelRegistry.Register(EditorDocumentKind.AnimationClip, EditorPanelIds.AnimationClipTimeline);
        }

        return _contextualToolPanelRegistry;
    }

    private void OnActiveDocumentChangedSyncToolPanels(EditorDocumentContext document)
    {
        _particleHierarchyPanel?.SetSelection((document?.Payload as ParticleAssetInspectorPanel)?.Selection);
        _visualEffectHierarchyPanel?.SetSelection((document?.Payload as VisualEffectAssetInspectorPanel)?.Selection);
        _visualEffectTimelinePanel?.SetDocument(document?.Payload as VisualEffectAssetInspectorPanel);
        _particleTimelinePanel?.SetDocument(document?.Payload as ParticleAssetInspectorPanel);
        _animationClipTimelinePanel?.SetDocument(document?.Payload as AnimationClipPreviewPanel);
        // A detached timeline stays on screen: it must not keep driving a document that is no longer in front.
        _cutsceneTimelinePanel?.SetEditorPanel(document?.Payload as CutsceneAssetInspectorPanel);
        _animation2dTimelinePanel?.SetInspectorPanel(document?.Payload as Animation2dAssetInspectorPanel);
        SyncContextualToolPanels();
        SilenceInactiveCutscenePreviews(document);
    }

    /// <summary>
    /// A cutscene preview that is no longer the tab in front stops its sound and its sound button goes back to off
    /// (ADR-0142). The documents are still updated while they are in the background, so only this call silences them.
    /// </summary>
    private void SilenceInactiveCutscenePreviews(EditorDocumentContext document)
    {
        foreach (var cutsceneInspectorPanel in _cutsceneInspectorPanels.Values)
        {
            if (!ReferenceEquals(document?.Payload, cutsceneInspectorPanel))
            {
                cutsceneInspectorPanel.SetPreviewSound(false);
            }
        }
    }

    /// <summary>
    /// Adds or removes the specialized tool panels declared in
    /// <see cref="ContextualToolPanelRegistry"/> so that only the panels relevant to the
    /// active document kind remain in the dock. Panels become visible without stealing focus.
    /// </summary>
    private void SyncContextualToolPanels()
    {
        if (_dockHost?.LayoutModel == null || _isSyncingContextualToolPanels)
        {
            return;
        }

        _isSyncingContextualToolPanels = true;
        try
        {
            var registry = GetContextualToolPanelRegistry();
            var documentKind = _editorContext.ActiveDocument?.Kind ?? EditorDocumentKind.None;

            // Before anything moves: which of the panels that leave were in front.
            foreach (var panelId in registry.ManagedPanelIds)
            {
                if (!registry.IsPanelRelevant(documentKind, panelId))
                {
                    _contextualPanelTabs.Remember(_dockHost.LayoutModel, panelId);
                }
            }

            string addedPanelId = null;
            foreach (var panelId in registry.ManagedPanelIds)
            {
                if (registry.IsPanelRelevant(documentKind, panelId))
                {
                    if (EnsureContextualToolPanelPresent(panelId))
                    {
                        addedPanelId = panelId;
                    }
                }
                else
                {
                    EnsureContextualToolPanelAbsent(panelId);
                }
            }

            if (addedPanelId != null)
            {
                _contextualPanelTabs.Restore(_dockHost.LayoutModel, addedPanelId);
                _dockHost.RebuildVisualTree();
            }
        }
        finally
        {
            _isSyncingContextualToolPanels = false;
        }
    }

    private string GetActiveTimelinePanelId()
        => GetContextualToolPanelRegistry().GetPanelId(_editorContext.ActiveDocument?.Kind ?? EditorDocumentKind.None);

    /// <summary>Brings the timeline of the active document to the front, adding it again if it was closed (ADR-0551).</summary>
    private void ShowActiveDocumentTimeline()
    {
        string panelId = GetActiveTimelinePanelId();
        if (panelId == null || _dockHost?.LayoutModel == null)
        {
            return;
        }

        EnsureContextualToolPanelPresent(panelId);
        ContextualPanelTabs.ShowInFront(_dockHost.LayoutModel, panelId);
        BindActiveDocumentTimeline();
    }

    private void BindActiveDocumentTimeline()
    {
        var payload = _editorContext.ActiveDocument?.Payload;
        _visualEffectTimelinePanel?.SetDocument(payload as VisualEffectAssetInspectorPanel);
        _particleTimelinePanel?.SetDocument(payload as ParticleAssetInspectorPanel);
        _animationClipTimelinePanel?.SetDocument(payload as AnimationClipPreviewPanel);
        if (payload is CutsceneAssetInspectorPanel)
        {
            _cutsceneTimelinePanel?.SetEditorPanel((CutsceneAssetInspectorPanel)payload);
        }

        if (payload is Animation2dAssetInspectorPanel)
        {
            _animation2dTimelinePanel?.SetInspectorPanel((Animation2dAssetInspectorPanel)payload);
        }
    }

    /// <summary>True when the panel was added; a panel already docked or floating is left where it is.</summary>
    private bool EnsureContextualToolPanelPresent(string panelId)
    {
        if (_dockHost?.LayoutModel == null
            || ContextualPanelTabs.IsPresent(_dockHost.LayoutModel, panelId))
        {
            return false;
        }

        _panelRegistry ??= CreatePanelRegistry();
        var panelNode = CreateRegisteredToolPanelNode(panelId);
        if (panelNode == null)
        {
            return false;
        }

        var targetGroup = _dockHost.LayoutModel.GetAllTabGroups()
            .FirstOrDefault(group => group.Panels.Any(panel => panel.Id == EditorPanelIds.ContentBrowser || panel.Id == EditorPanelIds.Output))
            ?? _dockHost.LayoutModel.GetAllTabGroups().FirstOrDefault(group => !group.IsDocumentArea)
            ?? GetDocumentDockGroup();

        if (targetGroup == null)
        {
            return false;
        }

        // Add the panel without stealing focus: keep whichever tab was active in the target group.
        var previousActivePanelId = targetGroup.ActivePanelId;
        targetGroup.AddPanel(panelNode, -1);
        if (!string.IsNullOrEmpty(previousActivePanelId)
            && targetGroup.Panels.Any(panel => panel.Id == previousActivePanelId))
        {
            targetGroup.SetActivePanel(previousActivePanelId);
        }

        _dockHost.RebuildVisualTree();
        return true;
    }

    private void EnsureContextualToolPanelAbsent(string panelId)
    {
        var panelNode = _dockHost?.LayoutModel?.FindPanelById(panelId);
        if (panelNode == null)
        {
            return;
        }

        DockOperation.RemovePanel(_dockHost.LayoutModel, panelNode);
        OnContextualToolPanelRemoved(panelId);
        _dockHost.RebuildVisualTree();
    }

    /// <summary>
    /// Detaches the data backing a specialized tool panel when it is removed from the dock,
    /// so it cannot keep displaying or mutating obsolete data for an asset that is no longer active.
    /// </summary>
    private void OnContextualToolPanelRemoved(string panelId)
    {
        if (string.Equals(panelId, EditorPanelIds.Animation2dTimeline, StringComparison.Ordinal))
        {
            _animation2dTimelinePanel?.SetInspectorPanel(null);
        }
        else if (string.Equals(panelId, EditorPanelIds.CutsceneTimeline, StringComparison.Ordinal))
        {
            _cutsceneTimelinePanel?.SetEditorPanel(null);
        }
        else if (string.Equals(panelId, EditorPanelIds.VisualEffectTimeline, StringComparison.Ordinal))
        {
            _visualEffectTimelinePanel?.SetDocument(null);
        }
        else if (string.Equals(panelId, EditorPanelIds.ParticleTimeline, StringComparison.Ordinal))
        {
            _particleTimelinePanel?.SetDocument(null);
        }
        else if (string.Equals(panelId, EditorPanelIds.AnimationClipTimeline, StringComparison.Ordinal))
        {
            _animationClipTimelinePanel?.SetDocument(null);
        }
    }

    /// <summary>
    /// The fonts of a screen preview are held on the editor runtime's registry, like a running game's (ADR-0279); the editor
    /// desktop's text engine, which draws the preview, is attached to that registry once, so the held families resolve there.
    /// Null without a runtime: the preview then keeps the editor's font.
    /// </summary>
    private UIScreenPreviewFonts CreateScreenPreviewFonts()
    {
        if (_editorRuntime?.UIFonts is not { } registry)
        {
            return null;
        }

        if (!_isTextEngineAttachedToUIFonts && _fontStashSharpEngine != null)
        {
            registry.Attach(_fontStashSharpEngine);
            _isTextEngineAttachedToUIFonts = true;
        }

        return new UIScreenPreviewFonts(registry);
    }

    private bool TryGetUIScreenPreviewPanel(string panelId, out UIScreenPreviewPanel previewPanel)
    {
        previewPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.UIScreenDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _screenPreviewPanels.TryGetValue(panelId, out previewPanel);
    }

    private bool TryGetEntityAssetEditorPanel(string panelId, out EntityAssetEditorPanel entityAssetEditorPanel)
    {
        entityAssetEditorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.EntityAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _entityAssetEditorPanels.TryGetValue(panelId, out entityAssetEditorPanel);
    }

    private bool TryGetSoundAssetInspectorPanel(string panelId, out SoundAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.SoundAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _soundInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetTextureDocumentPanel(string panelId, out TextureAssetDocumentPanel texturePanel)
    {
        texturePanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.TextureAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _textureDocumentPanels.TryGetValue(panelId, out texturePanel);
    }

    private ModelReimportHost CreateModelReimportHost() => new()
    {
        IsPlaySessionActive = () => _playModeService?.IsPlaySessionActive == true || _playSessionController?.Host != null,
        ModifiedDocuments = ModifiedModelDocuments,
        ReloadAssets = ReloadModelAssets,
    };

    // The open documents with unsaved changes that save a file a model can be made of.
    private IEnumerable<(string Title, string FullPath)> ModifiedModelDocuments()
    {
        // Text typed but not committed yet is an unsaved change too: a panel read again after the files changed would commit
        // it over them.
        foreach (var panel in _materialInspectorPanels.Values)
        {
            panel.CommitPendingEdit();
        }

        foreach (var panel in _textureDocumentPanels.Values)
        {
            panel.CommitPendingEdit();
        }

        foreach (var panel in _staticModelDocumentPanels.Values)
        {
            panel.CommitPendingEdit();
        }

        foreach (var panel in _animationClipPreviewPanels.Values)
        {
            panel.CommitPendingEdit();
        }

        string projectDirectory = EngineEnvironment.ProjectPath ?? string.Empty;
        foreach (var pair in _animationClipPreviewPanels)
        {
            if (IsAnimationClipDocumentModified(pair.Key, pair.Value) && !string.IsNullOrEmpty(pair.Value.LoadedRelativePath))
            {
                yield return (CreateAnimationClipSavableDocument(pair.Key, pair.Value).Title, Path.Combine(projectDirectory, pair.Value.LoadedRelativePath));
            }
        }

        foreach (var pair in _materialInspectorPanels)
        {
            if (IsMaterialDocumentModified(pair.Key, pair.Value) && !string.IsNullOrEmpty(pair.Value.LoadedRelativePath))
            {
                yield return (CreateMaterialSavableDocument(pair.Key, pair.Value).Title, Path.Combine(projectDirectory, pair.Value.LoadedRelativePath));
            }
        }

        foreach (var pair in _textureDocumentPanels)
        {
            if (IsTextureDocumentModified(pair.Key, pair.Value) && !string.IsNullOrEmpty(pair.Value.LoadedRelativePath))
            {
                yield return (CreateTextureSavableDocument(pair.Key, pair.Value).Title, Path.Combine(projectDirectory, pair.Value.LoadedRelativePath));
            }
        }

        foreach (var pair in _staticModelDocumentPanels)
        {
            if (IsStaticModelDocumentModified(pair.Key, pair.Value) && !string.IsNullOrEmpty(pair.Value.LoadedRelativePath))
            {
                yield return (CreateStaticModelSavableDocument(pair.Key, pair.Value).Title, Path.Combine(projectDirectory, pair.Value.LoadedRelativePath));
            }
        }

        foreach (var document in PluginDocumentFiles())
        {
            yield return document;
        }
    }

    /// <summary>
    /// Shows the changed model files in the worlds and in the open documents (ADR-0515). Only the documents that depend on
    /// one of them are read again, and a static model document with unsaved changes keeps its own copy. Not during Play.
    /// </summary>
    internal void ReloadModelAssets(IReadOnlyCollection<Guid> assetIds)
    {
        _editorRuntime.ReloadModelAssets(assetIds);

        // The Inspectors first: what they select again is passed on to the selection and to the active entity document.
        _entityDetailsPanel?.RefreshAfterModelReload();
        _entityAssetInspectorPanel?.RefreshAfterModelReload();
        foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
        {
            entityAssetEditorPanel.RestoreSelectionAfterModelReload();
        }

        foreach (var pair in _materialInspectorPanels)
        {
            if (assetIds.Contains(pair.Value.LoadedCatalogId) && !IsMaterialDocumentModified(pair.Key, pair.Value))
            {
                ReadMaterialInspectorPanelAgain(pair.Value);
            }
        }

        foreach (var texturePanel in _textureDocumentPanels.Values)
        {
            texturePanel.ReloadImage(assetIds);
        }

        foreach (var staticModelPanel in _staticModelDocumentPanels.Values)
        {
            staticModelPanel.ApplyModelReload(assetIds, _editorRuntime.AssetContentManager);
        }

        foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
        {
            animationClipPreviewPanel.ReloadModel(assetIds);
        }

        foreach (var assetPreviewPanel in _assetPreviewPanels.Values)
        {
            assetPreviewPanel.ReloadModel(assetIds);
            assetPreviewPanel.ReloadImage(assetIds);
        }
    }

    private bool TryGetStaticModelDocumentPanel(string panelId, out StaticModelAssetDocumentPanel staticModelPanel)
    {
        staticModelPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.StaticModelAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _staticModelDocumentPanels.TryGetValue(panelId, out staticModelPanel);
    }

    private bool TryGetVisualEffectDocumentPanel(string panelId, out VisualEffectAssetInspectorPanel visualEffectPanel)
    {
        visualEffectPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.VisualEffectAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _visualEffectDocumentPanels.TryGetValue(panelId, out visualEffectPanel);
    }

    private bool TryGetMaterialAssetInspectorPanel(string panelId, out MaterialAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.MaterialAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _materialInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetSpriteAssetInspectorPanel(string panelId, out SpriteAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.SpriteAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _spriteInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetParticleAssetInspectorPanel(string panelId, out ParticleAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.ParticleAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _particleInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetAudioMixerPanel(string panelId, out AudioMixerPanel mixerPanel)
    {
        mixerPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.AudioMixerAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _audioMixerPanels.TryGetValue(panelId, out mixerPanel);
    }

    private bool TryGetCutsceneAssetInspectorPanel(string panelId, out CutsceneAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.CutsceneAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _cutsceneInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetAnimation2dAssetInspectorPanel(string panelId, out Animation2dAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.Animation2dAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _animation2dInspectorPanels.TryGetValue(panelId, out inspectorPanel);
    }

    private bool TryGetAnimationClipPreviewPanel(string panelId, out AnimationClipPreviewPanel previewPanel)
    {
        previewPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.AnimationClipAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _animationClipPreviewPanels.TryGetValue(panelId, out previewPanel);
    }

    private bool TryGetTileMapEditorPanel(string panelId, out TileMapEditorPanel tileMapEditorPanel)
    {
        tileMapEditorPanel = null!;

        if (!panelId.StartsWith(EditorPanelIds.TileMapAssetDocumentPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return _tileMapEditorPanels.TryGetValue(panelId, out tileMapEditorPanel);
    }

    private bool TryGetActiveMaterialInspectorPanel(out MaterialAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = _activeMaterialInspectorPanel!;
        return inspectorPanel != null;
    }

    private bool TryGetActiveParticleInspectorPanel(out ParticleAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = _activeParticleInspectorPanel!;
        return inspectorPanel != null;
    }

    private bool TryGetActiveSpriteInspectorPanel(out SpriteAssetInspectorPanel inspectorPanel)
    {
        inspectorPanel = _activeSpriteInspectorPanel!;
        return inspectorPanel != null;
    }

    private void SetActiveMaterialInspectorPanel(MaterialAssetInspectorPanel inspectorPanel)
    {
        _activeMaterialInspectorPanel = inspectorPanel;
        RefreshMaterialViews();
    }

    private void SetActiveEntityAssetEditorPanel(EntityAssetEditorPanel entityAssetEditorPanel)
    {
        if (ReferenceEquals(_activeEntityAssetEditorPanel, entityAssetEditorPanel))
        {
            RefreshEntityAssetViews();
            return;
        }

        if (_activeEntityAssetEditorPanel != null)
        {
            _activeEntityAssetEditorPanel.SelectedEntityChanged -= OnActiveEntityAssetSelectedEntityChanged;
            _activeEntityAssetEditorPanel.SelectedComponentChanged -= OnActiveEntityAssetSelectedComponentChanged;
        }

        _activeEntityAssetEditorPanel = entityAssetEditorPanel;

        if (_activeEntityAssetEditorPanel != null)
        {
            _activeEntityAssetEditorPanel.SelectedEntityChanged += OnActiveEntityAssetSelectedEntityChanged;
            _activeEntityAssetEditorPanel.SelectedComponentChanged += OnActiveEntityAssetSelectedComponentChanged;
        }

        RefreshEntityAssetViews();
    }

    private MGElement GetOrCreateMaterialViewportContent(string panelId)
    {
        if (!TryGetMaterialAssetInspectorPanel(panelId, out var inspectorPanel))
        {
            return CreateUnavailablePanelContent(panelId);
        }

        return GetOrCreateMaterialViewportPanel(panelId, inspectorPanel).CreateContent();
    }

    private WorldViewportPanel GetOrCreateMaterialViewportPanel(string panelId, MaterialAssetInspectorPanel inspectorPanel)
    {
        if (!_materialViewportPanels.TryGetValue(panelId, out var viewportPanel))
        {
            viewportPanel = new WorldViewportPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            _materialViewportPanels.Add(panelId, viewportPanel);
        }

        viewportPanel.SetWorldOverride(inspectorPanel.GetOrCreatePreviewWorld());
        viewportPanel.SetEnvironmentOverride(PreviewEnvironmentFactory.CreateNeutralPreview(Color.DimGray));
        return viewportPanel;
    }

    private void ActivateWorldDocument()
    {
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.World,
            EditorPanelIds.WorldViewport,
            "World",
            _editorRuntime?.GameManager.CurrentWorld));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateScreenDocument(string panelId, UIScreenPreviewPanel previewPanel)
    {
        _activeScreenPreviewPanel = previewPanel;
        RefreshScreenViews();
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.UIScreen,
            panelId,
            _screenPreviewPanelTitles.TryGetValue(panelId, out var title) ? title : "UIScreen",
            previewPanel));
        AttachActiveScreenCommandStack();
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateMaterialDocument(string panelId, MaterialAssetInspectorPanel inspectorPanel)
    {
        SetActiveMaterialInspectorPanel(inspectorPanel);
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Material,
            panelId,
            _materialInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Material",
            inspectorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateEntityDocument(string panelId, EntityAssetEditorPanel entityAssetEditorPanel)
    {
        SetActiveEntityAssetEditorPanel(entityAssetEditorPanel);
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Entity,
            panelId,
            _entityAssetEditorPanelTitles.TryGetValue(panelId, out var title) ? title : "Entity",
            entityAssetEditorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateSpriteDocument(string panelId, SpriteAssetInspectorPanel inspectorPanel)
    {
        _activeSpriteInspectorPanel = inspectorPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Sprite,
            panelId,
            _spriteInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Sprite",
            inspectorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshSpriteViews();
    }

    private void ActivateParticleDocument(string panelId, ParticleAssetInspectorPanel inspectorPanel)
    {
        _activeParticleInspectorPanel = inspectorPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Particle,
            panelId,
            _particleInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Particle",
            inspectorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshParticleViews();
    }

    private void ActivateAudioMixerDocument(string panelId, AudioMixerPanel mixerPanel)
    {
        // The levels the panel drew belong to an earlier visit: start from what the mixer publishes now.
        // Activating the panel that is already active again (another panel was closed) keeps them.
        var activeDocument = _editorContext.ActiveDocument;
        bool wasActive = activeDocument != null
                         && activeDocument.Kind == EditorDocumentKind.AudioMixer
                         && string.Equals(activeDocument.Id, panelId, StringComparison.Ordinal);
        if (!wasActive)
        {
            mixerPanel.ResetMeters();
        }

        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.AudioMixer,
            panelId,
            _audioMixerPanelTitles.TryGetValue(panelId, out var title) ? title : "Audio Mixer",
            mixerPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateCutsceneDocument(string panelId, CutsceneAssetInspectorPanel inspectorPanel)
    {
        _activeCutsceneInspectorPanel = inspectorPanel;
        RefreshCutsceneRuntimeSnapshot(inspectorPanel);
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Cutscene,
            panelId,
            _cutsceneInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Cutscene",
            inspectorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void ActivateAnimation2dDocument(string panelId, Animation2dAssetInspectorPanel inspectorPanel)
    {
        _activeAnimation2dInspectorPanel = inspectorPanel;
        RefreshAnimation2dViews();
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Animation2d,
            panelId,
            _animation2dInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Animation2D",
            inspectorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
    }

    private void RefreshCutsceneRuntimeSnapshot(CutsceneAssetInspectorPanel inspectorPanel)
    {
        var world = _editorRuntime?.GameManager.CurrentWorld;
        inspectorPanel.RefreshRuntimeSnapshot(world?.RuntimeSystems.CutsceneDirector.GetDebugSnapshot());
    }

    private void ActivateAnimationClipDocument(string panelId, AnimationClipPreviewPanel previewPanel)
    {
        _activeAnimationClipPanel = previewPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.AnimationClip,
            panelId,
            _animationClipPreviewPanelTitles.TryGetValue(panelId, out var title) ? title : "Animation Clip",
            previewPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshAnimationClipViews();
    }

    private void ActivateAssetPreviewDocument(string panelId, AssetPreviewPanel previewPanel)
    {
        _activeAssetPreviewPanel = previewPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.AssetPreview,
            panelId,
            previewPanel.Info.FileName,
            previewPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshAssetPreviewViews();
    }

    private void ActivateStaticModelDocument(string panelId, StaticModelAssetDocumentPanel staticModelPanel)
    {
        _activeStaticModelPanel = staticModelPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.StaticModel,
            panelId,
            _staticModelDocumentPanelTitles.TryGetValue(panelId, out var title) ? title : "Static model",
            staticModelPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshStaticModelViews();
    }

    private void ActivateVisualEffectDocument(string panelId, VisualEffectAssetInspectorPanel visualEffectPanel)
    {
        _activeVisualEffectPanel = visualEffectPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.VisualEffect,
            panelId,
            _visualEffectDocumentPanelTitles.TryGetValue(panelId, out var title) ? title : "Visual effect",
            visualEffectPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshVisualEffectViews();
    }

    private void ActivateSoundDocument(string panelId, SoundAssetInspectorPanel soundPanel)
    {
        _activeSoundPanel = soundPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Sound,
            panelId,
            _soundInspectorPanelTitles.TryGetValue(panelId, out var title) ? title : "Sound",
            soundPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshSoundViews();
    }

    private void ActivateTextureDocument(string panelId, TextureAssetDocumentPanel texturePanel)
    {
        _activeTexturePanel = texturePanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.Texture,
            panelId,
            _textureDocumentPanelTitles.TryGetValue(panelId, out var title) ? title : "Texture",
            texturePanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshTextureViews();
    }

    private void ActivateTileMapDocument(string panelId, TileMapEditorPanel tileMapEditorPanel)
    {
        _activeTileMapEditorPanel = tileMapEditorPanel;
        _editorContext.SetActiveDocument(new EditorDocumentContext(
            EditorDocumentKind.TileMap,
            panelId,
            _tileMapEditorPanelTitles.GetValueOrDefault(panelId, "TileMap"),
            tileMapEditorPanel));
        SyncGlobalSelectionFromActiveDocument();
        RefreshActiveHistoryContext();
        RefreshTileMapViews();
    }

    private void SyncActiveEditorDocumentFromDockState()
    {
        var activeDocumentPanelId = GetActiveDocumentPanelId();
        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetUIScreenPreviewPanel(activeDocumentPanelId, out var previewPanel))
        {
            ActivateScreenDocument(activeDocumentPanelId, previewPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetMaterialAssetInspectorPanel(activeDocumentPanelId, out var materialInspectorPanel))
        {
            ActivateMaterialDocument(activeDocumentPanelId, materialInspectorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetSpriteAssetInspectorPanel(activeDocumentPanelId, out var spriteInspectorPanel))
        {
            ActivateSpriteDocument(activeDocumentPanelId, spriteInspectorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetEntityAssetEditorPanel(activeDocumentPanelId, out var entityAssetEditorPanel))
        {
            ActivateEntityDocument(activeDocumentPanelId, entityAssetEditorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetParticleAssetInspectorPanel(activeDocumentPanelId, out var particleInspectorPanel))
        {
            ActivateParticleDocument(activeDocumentPanelId, particleInspectorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetCutsceneAssetInspectorPanel(activeDocumentPanelId, out var cutsceneInspectorPanel))
        {
            ActivateCutsceneDocument(activeDocumentPanelId, cutsceneInspectorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetAnimation2dAssetInspectorPanel(activeDocumentPanelId, out var animation2dInspectorPanel))
        {
            ActivateAnimation2dDocument(activeDocumentPanelId, animation2dInspectorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetAnimationClipPreviewPanel(activeDocumentPanelId, out var animationClipPreviewPanel))
        {
            ActivateAnimationClipDocument(activeDocumentPanelId, animationClipPreviewPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetTileMapEditorPanel(activeDocumentPanelId, out var tileMapEditorPanel))
        {
            ActivateTileMapDocument(activeDocumentPanelId, tileMapEditorPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetAudioMixerPanel(activeDocumentPanelId, out var audioMixerPanel))
        {
            ActivateAudioMixerDocument(activeDocumentPanelId, audioMixerPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && _assetPreviewPanels.TryGetValue(activeDocumentPanelId, out var assetPreviewPanel))
        {
            ActivateAssetPreviewDocument(activeDocumentPanelId, assetPreviewPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetStaticModelDocumentPanel(activeDocumentPanelId, out var staticModelDocumentPanel))
        {
            ActivateStaticModelDocument(activeDocumentPanelId, staticModelDocumentPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetVisualEffectDocumentPanel(activeDocumentPanelId, out var visualEffectDocumentPanel))
        {
            ActivateVisualEffectDocument(activeDocumentPanelId, visualEffectDocumentPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetTextureDocumentPanel(activeDocumentPanelId, out var textureDocumentPanel))
        {
            ActivateTextureDocument(activeDocumentPanelId, textureDocumentPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetSoundAssetInspectorPanel(activeDocumentPanelId, out var soundDocumentPanel))
        {
            ActivateSoundDocument(activeDocumentPanelId, soundDocumentPanel);
            return;
        }

        if (TryGetMaterialGraphPanel(activeDocumentPanelId, out var materialGraphDocumentPanel))
        {
            ActivateMaterialGraphDocument(activeDocumentPanelId, materialGraphDocumentPanel);
            return;
        }

        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && TryGetTextureFlipbooksPanel(activeDocumentPanelId, out var textureFlipbooksDocumentPanel))
        {
            ActivateTextureFlipbooksDocument(activeDocumentPanelId, textureFlipbooksDocumentPanel);
            return;
        }

        if (TryActivatePluginDocument(activeDocumentPanelId))
        {
            return;
        }

        ActivateWorldDocument();
    }

    private void RefreshScreenViews()
    {
        var activeDocument = _activeScreenPreviewPanel?.CurrentDocument;
        _screenHierarchyPanel?.SetDocument(activeDocument);
        _screenInspectorPanel?.SetDocument(activeDocument);
        _screenToolboxPanel?.SetDocument(activeDocument);
    }

    private void RefreshMaterialViews()
    {
        _materialHierarchyPanel?.SetInspectorPanel(_activeMaterialInspectorPanel);
        _materialInspectorView?.SetInspectorPanel(_activeMaterialInspectorPanel);
    }

    private void RefreshAnimation2dViews()
    {
        _animation2dInspectorView?.SetInspectorPanel(_activeAnimation2dInspectorPanel);
        _animation2dTimelinePanel?.SetInspectorPanel(_activeAnimation2dInspectorPanel);
    }

    private void RefreshEntityAssetViews()
    {
        _entityAssetHierarchyPanel?.SetEditorPanel(_activeEntityAssetEditorPanel);

        if (_entityAssetInspectorPanel != null)
        {
            _entityAssetInspectorPanel.HistoryContext = _activeEntityAssetEditorPanel?.HistoryContext ?? EditorHistoryContext.Empty;
            _entityAssetInspectorPanel.SyncSelection(_activeEntityAssetEditorPanel?.SelectedEntity, _activeEntityAssetEditorPanel?.SelectedComponent);
        }
    }

    private void RefreshSpriteViews()
    {
        if (_spriteInspectorView == null)
        {
            return;
        }

        _spriteInspectorView.TryRemoveAll();
        if (_activeSpriteInspectorPanel == null)
        {
            _spriteInspectorView.TryAddChild(new MGTextBlock(_mainWindow, "No sprite asset selected.")
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            });
            return;
        }

        _spriteInspectorView.TryAddChild(_activeSpriteInspectorPanel.CreateContent());
    }

    private void RefreshParticleViews()
    {
        if (_particleInspectorView == null)
        {
            return;
        }

        _particleInspectorView.TryRemoveAll();
        if (_activeParticleInspectorPanel == null)
        {
            _particleInspectorView.TryAddChild(new MGTextBlock(_mainWindow, "No particle system selected.")
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            });
            return;
        }

        _particleInspectorView.TryAddChild(_activeParticleInspectorPanel.CreateContent());
    }

    private void RefreshCutsceneViews()
    {
        _cutsceneOutlinerPanel?.SetEditorPanel(_activeCutsceneInspectorPanel);
        _cutsceneDetailsPanel?.SetEditorPanel(_activeCutsceneInspectorPanel);
        _cutsceneTimelinePanel?.SetEditorPanel(_activeCutsceneInspectorPanel);
    }

    private void RefreshTileMapViews()
    {
        _tileMapHierarchyPanel?.SetEditorPanel(_activeTileMapEditorPanel);
        _tileMapInspectorPanel?.SetEditorPanel(_activeTileMapEditorPanel);
    }

    private DockTabGroupNode GetDocumentDockGroup()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return null;
        }

        return _dockHost.LayoutModel.GetAllTabGroups().FirstOrDefault(group => group.IsDocumentArea)
               ?? _dockHost.LayoutModel.GetAllTabGroups().FirstOrDefault(group => group.Panels.Any(panel => panel.Id == EditorPanelIds.WorldViewport))
               ?? _dockHost.LayoutModel.GetAllTabGroups().FirstOrDefault();
    }

    private void OnEntitiesPanelSelectionChanged(Entity entity)
    {
        _editorSelection.SetSelectedEntity(entity);
    }

    private void OnEntitiesPanelWorldSelectionChanged(Framework.Scene.World.World world)
    {
        _editorSelection.SetSelectedWorld(world);
    }

    private void OnEntitiesPanelEntityDoubleClicked(Entity entity)
    {
        _worldViewportPanel?.FocusEntity(entity);
    }

    private void OnContentBrowserFileOpened(ContentBrowser.Models.ContentItem item)
    {
        TryOpenEditorAsset(item.FullPath);
    }

    private delegate bool AssetFileCreation(string folderPath, out string fullPath, out string relativePath, out string errorMessage);

    // What the Content Browser does after it asked for a new asset file: it shows the file and opens it, or says why not.
    private void CreateAssetInFolder(ContentItem folderItem, string kind, AssetFileCreation create)
    {
        if (folderItem == null || !folderItem.IsDirectory)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            Logs.WriteWarning($"Cannot create {kind} because no project path is configured.");
            return;
        }

        if (create(folderItem.FullPath, out var fullPath, out var relativePath, out var errorMessage))
        {
            _contentBrowserPanel?.Refresh();
            TryOpenEditorAsset(fullPath);
            Logs.WriteInfo($"{char.ToUpperInvariant(kind[0])}{kind.Substring(1)} created: {relativePath}");
            return;
        }

        // The panel rebuilt itself on the entry that the failed creation took back without an event.
        _contentBrowserPanel?.Refresh();

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            Logs.WriteWarning(errorMessage);
        }
    }

    private void CreateSoundAssetInFolder(ContentItem folderItem)
        => CreateAssetInFolder(folderItem, "sound asset", TryCreateSoundAssetInFolder);

    internal static bool TryCreateSoundAssetInFolder(
        string folderPath,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
        => TryCreateAssetFile(
            folderPath,
            "sound asset",
            static folder => CreateUniqueAssetPath(folder, "NewSound", Constants.FileNameExtensions.Sound),
            static (assetName, relativeName) => new SoundAsset { Name = assetName, FileName = relativeName },
            EditorAssetSaveSource.SoundEditorPanel,
            out fullPath,
            out relativePath,
            out errorMessage);

    // The common part of every creation: the folder must be there, the file gets a free name, then it is written.
    private static bool TryCreateAssetFile(
        string folderPath,
        string what,
        Func<string, string> freePath,
        Func<string, string, ObjectBase> createAsset,
        EditorAssetSaveSource saveSource,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
    {
        fullPath = string.Empty;
        relativePath = string.Empty;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            errorMessage = $"Cannot create {what} because folder '{folderPath}' does not exist.";
            return false;
        }

        try
        {
            fullPath = freePath(folderPath);
            relativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
            var asset = createAsset(Path.GetFileNameWithoutExtension(fullPath), relativePath);

            SaveNewAssetFile(fullPath, relativePath, asset, saveSource);

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            return false;
        }
    }

    private static string CreateUniqueAssetPath(string folderPath, string baseName, string extension)
    {
        string candidate = Path.Combine(folderPath, baseName + extension);
        for (int suffix = 2; File.Exists(candidate); suffix++)
        {
            candidate = Path.Combine(folderPath, $"{baseName}_{suffix}{extension}");
        }

        return candidate;
    }

    /// <summary>
    /// Writes the file of an asset that the Content Browser creates. The file is reserved first, so that the writer
    /// (which overwrites) only fills a file this creation owns. When the write fails, the entry and the file are taken
    /// back; the entry goes first, so that a file that cannot be deleted leaves nothing in AssetInfos.json.
    /// </summary>
    private static void SaveNewAssetFile(string fullPath, string relativePath, ObjectBase asset, EditorAssetSaveSource saveSource)
        => WriteNewAssetFile(fullPath, relativePath, asset, () => EditorAssetWriterService.SaveAsset(relativePath, asset, saveSource));

    internal static void WriteNewAssetFile(string fullPath, string relativePath, ObjectBase asset, Action write)
    {
        EditorRemoteAssetCreation.Reserve(fullPath);
        bool addedToCatalog = false;
        try
        {
            if (AssetCatalog.GetByFileName(relativePath) == null
                && AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) == null)
            {
                EditorAssetCatalogService.AddAndSave(asset);
                addedToCatalog = true;
            }

            write();
        }
        catch
        {
            if (addedToCatalog && EditorAssetCatalogService.TryRemoveEntry(asset.Id, out _))
            {
                EditorAssetCatalogService.Save();
            }

            try
            {
                File.Delete(fullPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"'{relativePath}' could not be removed after the failed creation: {exception.Message}");
            }

            throw;
        }
    }

    private void CreateAudioMixerAssetInFolder(ContentItem folderItem)
        => CreateAssetInFolder(folderItem, "audio mixer asset", TryCreateAudioMixerAssetInFolder);

    internal static bool TryCreateAudioMixerAssetInFolder(
        string folderPath,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
        => TryCreateAssetFile(
            folderPath,
            "audio mixer asset",
            static folder => CreateUniqueAssetPath(folder, "NewAudioMixer", Constants.FileNameExtensions.AudioMixer),
            static (assetName, relativeName) =>
            {
                var mixerAsset = AudioMixerAsset.CreateDefault(assetName);
                mixerAsset.FileName = relativeName;
                return mixerAsset;
            },
            EditorAssetSaveSource.AudioMixerEditorPanel,
            out fullPath,
            out relativePath,
            out errorMessage);

    private void CreateGameplayModeAssetInFolder(ContentItem folderItem)
    {
        if (folderItem == null || !folderItem.IsDirectory || EditorHistoryService.Current.RefuseWhileSuspended("Create Gameplay Mode"))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            Logs.WriteWarning("Cannot create gameplay mode because no project path is configured.");
            return;
        }

        if (TryCreateGameplayModeAssetInFolder(folderItem.FullPath, out var fullPath, out var relativePath, out var errorMessage))
        {
            _contentBrowserPanel?.RecordCreatedAsset("Create Gameplay Mode", fullPath, AssetCatalog.GetByFileName(relativePath).Id);
            Logs.WriteInfo($"Gameplay mode created: {relativePath}");
            return;
        }

        // The panel rebuilt itself on the entry that the failed creation took back without an event.
        _contentBrowserPanel?.Refresh();

        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            Logs.WriteWarning(errorMessage);
        }
    }

    // A material of the type of a .matdef file, next to it.
    private void CreateMaterialFromDefinition(ContentItem definitionItem)
    {
        if (definitionItem == null || definitionItem.IsDirectory || EditorHistoryService.Current.RefuseWhileSuspended("Create Material"))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            Logs.WriteWarning("Cannot create material because no project path is configured.");
            return;
        }

        if (TryCreateMaterialFromDefinition(definitionItem.FullPath, out var fullPath, out var relativePath, out var errorMessage))
        {
            _contentBrowserPanel?.RecordCreatedAsset("Create Material", fullPath, AssetCatalog.GetByFileName(relativePath).Id);
            _contentBrowserPanel?.Refresh();
            TryOpenEditorAsset(fullPath);
            Logs.WriteInfo($"Material created: {relativePath}");
            return;
        }

        _contentBrowserPanel?.Refresh();
        Logs.WriteWarning(errorMessage);
    }

    internal static bool TryCreateMaterialFromDefinition(
        string definitionFullPath,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
    {
        string definitionRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, definitionFullPath);
        var definition = AssetCatalog.GetByFileName(definitionRelativePath)
                         ?? AssetCatalog.GetByFileName(definitionRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (definition == null)
        {
            fullPath = string.Empty;
            relativePath = string.Empty;
            errorMessage = $"Cannot create material: '{definitionRelativePath}' is not in the asset catalog. Import it into the project first.";
            return false;
        }

        string baseName = Path.GetFileNameWithoutExtension(definitionFullPath);
        return TryCreateAssetFile(
            Path.GetDirectoryName(definitionFullPath),
            "material",
            folder => CreateUniqueAssetPath(folder, baseName, Constants.FileNameExtensions.Material),
            (assetName, relativeName) => ProjectMaterialCreation.Create(definition.Id.ToString(), assetName, relativeName),
            EditorAssetSaveSource.MaterialInspectorPanel,
            out fullPath,
            out relativePath,
            out errorMessage);
    }

    internal static bool TryCreateGameplayModeAssetInFolder(
        string folderPath,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
        => TryCreateAssetFile(
            folderPath,
            "gameplay mode",
            CreateUniqueGameplayModeAssetPath,
            static (assetName, relativeName) => new GameplayModeAsset { Name = assetName, FileName = relativeName },
            EditorAssetSaveSource.WorldInspector,
            out fullPath,
            out relativePath,
            out errorMessage);

    // A name is taken by a file, or by a catalog entry of any folder and type: a world refers to a mode by what the pickers show.
    private static string CreateUniqueGameplayModeAssetPath(string folderPath)
    {
        const string baseName = "NewGameplayMode";

        string name = baseName;
        string candidate = Path.Combine(folderPath, name + Constants.FileNameExtensions.GameplayMode);
        for (int suffix = 2;
             File.Exists(candidate) || AssetCatalog.AssetInfos.Any(info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase));
             suffix++)
        {
            name = $"{baseName}_{suffix}";
            candidate = Path.Combine(folderPath, name + Constants.FileNameExtensions.GameplayMode);
        }

        return candidate;
    }

    private void CreateParticleAssetInFolder(ContentItem folderItem)
        => CreateParticleAssetInFolder(folderItem, ParticleEffectPresetKind.Default);

    private void CreateParticleAssetInFolder(ContentItem folderItem, ParticleEffectPresetKind presetKind)
        => CreateAssetInFolder(
            folderItem,
            "particle asset",
            (string folder, out string fullPath, out string relativePath, out string errorMessage)
                => TryCreateParticleAssetInFolder(folder, presetKind, out fullPath, out relativePath, out errorMessage));

    internal static bool TryCreateParticleAssetInFolder(string folderPath, out string fullPath, out string relativePath, out string errorMessage)
        => TryCreateParticleAssetInFolder(folderPath, ParticleEffectPresetKind.Default, out fullPath, out relativePath, out errorMessage);

    internal static bool TryCreateParticleAssetInFolder(
        string folderPath,
        ParticleEffectPresetKind presetKind,
        out string fullPath,
        out string relativePath,
        out string errorMessage)
        => TryCreateAssetFile(
            folderPath,
            "particle asset",
            folder => CreateUniqueParticleAssetPath(folder, presetKind),
            (assetName, relativeName) => CreateParticleEffectAsset(assetName, relativeName, presetKind),
            EditorAssetSaveSource.ParticleEffectEditorPanel,
            out fullPath,
            out relativePath,
            out errorMessage);

    private static string CreateUniqueParticleAssetPath(string folderPath)
        => CreateUniqueParticleAssetPath(folderPath, ParticleEffectPresetKind.Default);

    private static string CreateUniqueParticleAssetPath(string folderPath, ParticleEffectPresetKind presetKind)
        => CreateUniqueAssetPath(folderPath, GetParticlePresetBaseName(presetKind), Constants.FileNameExtensions.Particle);

    private static ParticleEffectAsset CreateParticleEffectAsset(string assetName, string relativePath, ParticleEffectPresetKind presetKind)
    {
        var particleAsset = new ParticleEffectAsset
        {
            Name = assetName,
            FileName = relativePath,
        };

        particleAsset.Emitters.Add(ParticleEmitterPresets.Create(presetKind));
        return particleAsset;
    }

    private static string GetParticlePresetBaseName(ParticleEffectPresetKind presetKind)
    {
        return presetKind switch
        {
            ParticleEffectPresetKind.FireLoop => "FireLoop",
            ParticleEffectPresetKind.SmokePuff => "SmokePuff",
            ParticleEffectPresetKind.SparkBurst => "SparkBurst",
            _ => "NewParticleEffect",
        };
    }

    private static bool TryParseParticlePreset(string rawPreset, out ParticleEffectPresetKind presetKind)
    {
        presetKind = ParticleEffectPresetKind.Default;
        if (string.IsNullOrWhiteSpace(rawPreset))
        {
            return true;
        }

        string normalizedPreset = NormalizeAutomationToken(rawPreset);
        switch (normalizedPreset)
        {
            case "default":
            case "newparticleeffect":
                presetKind = ParticleEffectPresetKind.Default;
                return true;
            case "fire":
            case "fireloop":
                presetKind = ParticleEffectPresetKind.FireLoop;
                return true;
            case "smoke":
            case "smokepuff":
                presetKind = ParticleEffectPresetKind.SmokePuff;
                return true;
            case "spark":
            case "sparkburst":
                presetKind = ParticleEffectPresetKind.SparkBurst;
                return true;
            default:
                return false;
        }
    }

    private IReadOnlyList<AssetDocumentRoute> GetAssetDocumentRoutes()
    {
        _assetDocumentRoutes ??=
        [
            new AssetDocumentRoute(Constants.FileNameExtensions.UIScreen, TryOpenUIScreenAsset),
            // The legacy extension stays routed: TryLoadUIScreenAsset requires source_xaml_file, so a real
            // legacy file is still refused, and an envelope saved under the old name still opens.
            new AssetDocumentRoute(Constants.FileNameExtensions.Screen, TryOpenUIScreenAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.SkeletonAnimation, TryOpenAnimationClipAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Entity, TryOpenEntityAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Animation2d, TryOpenAnimation2dAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Sprite, TryOpenSpriteAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Particle, TryOpenParticleAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Sound, TryOpenSoundAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.TextureFlipbooks, TryOpenTextureFlipbooksAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.AudioMixer, TryOpenAudioMixerAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Cutscene, TryOpenCutsceneAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.TileMap, TryOpenTileMapAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Material, TryOpenMaterialAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.Texture, TryOpenTextureAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.StaticModel, TryOpenStaticModelAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.VisualEffect, TryOpenVisualEffectAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.MaterialGraph, TryOpenMaterialGraphAsset),
            new AssetDocumentRoute(Constants.FileNameExtensions.World, TryOpenWorldAsset),
        ];

        return _assetDocumentRoutes;
    }

    private void InvalidateSavedSpriteThumbnail(EditorAssetSavedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.FullPath))
        {
            return;
        }

        _contentBrowserPanel?.InvalidateThumbnail(e.FullPath);
    }

    private bool TryOpenEditorAsset(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        string extension = Path.GetExtension(fullPath);
        foreach (var route in GetAssetDocumentRoutes())
        {
            if (string.Equals(route.Extension, extension, StringComparison.OrdinalIgnoreCase))
            {
                return route.TryOpenDocument(fullPath);
            }
        }

        if (TryOpenPluginAsset(fullPath))
        {
            return true;
        }

        // Fallback for a file without an editing document (plan P6). The classifier refuses every engine asset format, so a
        // format that is still waiting for its own document stays unopened.
        return TryOpenAssetPreview(fullPath);
    }

    private bool TryOpenWorldAsset(string fullPath) => OpenWorldAsset(fullPath, unsavedChangesHandled: false);

    /// <summary>Opens a world asset in the World document. When the current world is modified and
    /// <paramref name="unsavedChangesHandled"/> is false, asks whether to save it first and returns false: the MGUI
    /// question answers later (ADR-0041), and the answer calls this again with <paramref name="unsavedChangesHandled"/>
    /// true (saved, or Don't Save), which redoes every other check.</summary>
    private bool OpenWorldAsset(string fullPath, bool unsavedChangesHandled)
    {
        var gameManager = _editorRuntime?.GameManager;
        if (gameManager == null || string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return false;
        }

        string relativePath = NormalizeRelativePath(Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath));
        var assetInfo = AssetCatalog.GetByFileName(relativePath)
                        ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (assetInfo == null)
        {
            Logs.WriteWarning($"Cannot open world '{relativePath}': it is not declared in the asset catalog.");
            return false;
        }

        EnsureDockHostInitialized();

        if (_playModeService?.IsPlaySessionActive == true)
        {
            // Stopping brings the edit world back, so its unsaved changes still go through the prompt below.
            StopPlayMode();
        }

        var currentWorld = gameManager.CurrentWorld;
        if (!string.IsNullOrWhiteSpace(currentWorld?.FileName)
            && string.Equals(NormalizeRelativePath(currentWorld.FileName), NormalizeRelativePath(assetInfo.FileName), StringComparison.OrdinalIgnoreCase))
        {
            ActivateDockPanel(EditorPanelIds.WorldViewport);
            return true;
        }

        var worldHistoryContext = new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);
        if (!unsavedChangesHandled && IsWorldModified(worldHistoryContext))
        {
            AskSaveBeforeOpeningWorld(fullPath, worldHistoryContext, Path.GetFileNameWithoutExtension(assetInfo.FileName));
            return false;
        }

        Framework.Scene.World.World world;
        try
        {
            // Loaded before the current world is cleared: a world that fails to load leaves the editor untouched.
            world = _editorRuntime.AssetContentManager.LoadCopy<Framework.Scene.World.World>(assetInfo.Id);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            Logs.WriteWarning($"Cannot open world '{relativePath}': {exception.Message}");
            return false;
        }

        // Undo entries and the selection reference entities of the outgoing world.
        bool wasDirty = _editorDirtyState.IsDirty(worldHistoryContext);
        _editorHistory.Clear(worldHistoryContext);
        _editorDirtyState.MarkSaved(worldHistoryContext);
        // Unsaved game mode edits are dropped with the world (a script reload keeps them: it does not come here).
        _pendingGameModeEdits.DiscardAll();
        _handleEditing.DiscardAssets();
        _editorSelection.Clear();

        // Materialize the world right away so the World document binds to it rather than to the cleared one.
        string worldError = _reloadedWorld.TryOpen(
            assetInfo.FileName,
            currentWorld,
            () =>
            {
                currentWorld?.Clear();
                OpenWorldNow(world);
            },
            ShowEmptyWorld);

        ActivateDockPanel(EditorPanelIds.WorldViewport);
        ActivateWorldDocument();
        RefreshWorldSelectionViews();
        if (worldError != null)
        {
            if (wasDirty && _reloadedWorld.KeepsContent(gameManager.CurrentWorld))
            {
                _editorDirtyState.MarkUnsaved(worldHistoryContext);
            }

            ShowOpenedWorldError(assetInfo.FileName, worldError);
            return false;
        }

        Logs.WriteInfo($"World opened: {assetInfo.FileName}");
        return true;
    }

    /// <summary>Asks whether to save the project before opening another world (ADR-0041). Save opens it only once the
    /// world is saved; Don't Save opens it and drops the changes; Cancel keeps the current world. One question at a time:
    /// a request made while it waits is ignored.</summary>
    private void AskSaveBeforeOpeningWorld(string fullPath, EditorHistoryContext worldHistoryContext, string worldName)
    {
        if (_worldOpenQuestionPending)
        {
            return;
        }

        _worldOpenQuestionPending = true;
        _messageBoxes.AskSave(
            "Open World",
            $"The current world has unsaved changes.\n\nSave the project before opening '{worldName}'?",
            answer => AnswerAfterOverwriteQuestions(answer, OverwritableDocumentIds(), confirmed =>
            {
                _worldOpenQuestionPending = false;
                var result = ModifiedScreenCloseDecision.ApplyAnswer(
                    ToModifiedScreenCloseAnswer(confirmed),
                    () => TrySaveProjectAndWorld(worldHistoryContext));
                if (result.ShouldProceed)
                {
                    OpenWorldAsset(fullPath, unsavedChangesHandled: true);
                }
            }));
    }

    // The history alone misses one case: a save made while an edited asset was out of the project leaves the world clean, and
    // the asset can come back, with its change still to write.
    private bool IsWorldModified(EditorHistoryContext worldHistoryContext)
        => _editorDirtyState.IsDirty(worldHistoryContext)
           || _pendingGameModeEdits.HasUnsavedChanges
           || PendingSharedAssetEdits.Current.HasUnsavedChanges;

    /// <summary>Saves the project and the world, for the Save answer of the questions that would otherwise lose the world's
    /// changes. False, with a diagnostic already reported, when the world is still modified afterwards.</summary>
    private bool TrySaveProjectAndWorld(EditorHistoryContext worldHistoryContext)
    {
        try
        {
            return SaveCurrentProject() && !_editorDirtyState.IsDirty(worldHistoryContext);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return false;
        }
    }

    private bool TryOpenUIScreenAsset(string fullPath)
    {
        if (!TryLoadUIScreenAsset(fullPath, out var screenAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        var panelId = $"{EditorPanelIds.UIScreenDocumentPrefix}{screenAsset.Id:N}";
        bool createdPanel = false;
        if (!_screenPreviewPanels.TryGetValue(panelId, out var previewPanel))
        {
            previewPanel = new UIScreenPreviewPanel(_mainWindow);
            previewPanel.PreviewFonts = CreateScreenPreviewFonts();
            previewPanel.SetSelectionService(_screenSelection);
            previewPanel.DocumentLoaded += _ =>
            {
                if (ReferenceEquals(_activeScreenPreviewPanel, previewPanel))
                {
                    RefreshScreenViews();
                    SyncGlobalSelectionFromActiveDocument();
                }
            };
            previewPanel.NodePicked += id =>
            {
                if (id.HasValue)
                {
                    _screenSelection.Select(id.Value);
                }
                else
                {
                    _screenSelection.ClearSelection();
                }
            };
            previewPanel.NodeMoveRequested += OnScreenNodeMoveRequested;
            previewPanel.NodeResizeRequested += OnScreenNodeResizeRequested;
            previewPanel.ExportPngRequested += () => ExportPreviewAsPng(previewPanel);
            previewPanel.IsModifiedSource = () => IsScreenDocumentModified(panelId)
                || (_screenCommandStacks.TryGetValue(panelId, out var stack) && stack.IsTransactionOpen);
            previewPanel.ExternalChangeKept += message =>
            {
                // Under automation nobody can close a box; the panel already logged the warning.
                if (!_automationOptions.HasAutomation)
                {
                    _messageBoxes.ShowMessage("Screen changed on disk", message);
                }
            };
            previewPanel.ReloadedFromDisk += () => ForgetScreenHistory(panelId);
            _screenPreviewPanels.Add(panelId, previewPanel);
            createdPanel = true;
        }

        if (!createdPanel && IsScreenDocumentModified(panelId))
        {
            // Reopening a modified screen keeps its unsaved changes, like the other asset documents: reloading would
            // replace the edited document with the file.
            Logs.WriteInfo($"Unsaved changes kept for {previewPanel.LoadedSourceXamlPath}");
        }
        else
        {
            previewPanel.LoadAsset(screenAsset, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(screenAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : screenAsset.Name;
        _screenPreviewPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetScreenDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = previewPanel.CreateContent,
            };

            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                return false;
            }

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetScreenDocumentTitle(panelId);
        }

        ActivateScreenDocument(panelId, previewPanel);
        ActivateDockPanel(panelId);
        return true;
    }

    // The reloaded screen has new nodes: the history held the previous ones, and the document is the file again.
    private void ForgetScreenHistory(string panelId)
    {
        var historyContext = new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId);
        _editorHistory.Clear(historyContext);
        _editorDirtyState.MarkSaved(historyContext);
        UpdateDockPanelTitle(panelId, GetScreenDocumentTitle(panelId));
    }

    private bool TryOpenMaterialAsset(string fullPath)
    {
        if (!MaterialAssetInspectorPanel.TryLoadMaterialAsset(fullPath, out var materialAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = materialAsset.AssetId != Guid.Empty ? materialAsset.AssetId : materialAsset.Id;
        var panelId = $"{EditorPanelIds.MaterialAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_materialInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new MaterialAssetInspectorPanel(_mainWindow, _editorRuntime, GraphicsDevice);
            inspectorPanel.DirtyStateChanged += OnMaterialInspectorDirtyStateChanged;
            _materialInspectorPanels.Add(panelId, inspectorPanel);
            createdPanel = true;
        }

        inspectorPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            inspectorPanel.LoadAsset(materialAsset, fullPath);
        }

        _ = GetOrCreateMaterialViewportPanel(panelId, inspectorPanel);

        var panelTitle = string.IsNullOrWhiteSpace(materialAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : materialAsset.Name;
        _materialInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetMaterialDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetMaterialDocumentTitle(panelId);
        }

        ActivateMaterialDocument(panelId, inspectorPanel);
        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened material asset='{materialAsset.Name}', viewport='{panelId}'");
        return true;
    }

    private bool TryOpenSoundAsset(string fullPath)
    {
        if (!SoundAssetInspectorPanel.TryLoadAsset(fullPath, out var soundAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = soundAsset.AssetId != Guid.Empty ? soundAsset.AssetId : soundAsset.Id;
        var panelId = $"{EditorPanelIds.SoundAssetDocumentPrefix}{documentId:N}";
        if (!_soundInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new SoundAssetInspectorPanel(_mainWindow, _editorRuntime);
            inspectorPanel.DirtyStateChanged += OnSoundInspectorDirtyStateChanged;
            inspectorPanel.SetHistoryContextId(panelId);
            var reloadable = inspectorPanel;
            inspectorPanel.IsModifiedSource = () => IsSoundDocumentModified(panelId, reloadable);
            inspectorPanel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            _soundInspectorPanels.Add(panelId, inspectorPanel);
        }

        if (IsSoundDocumentModified(panelId, inspectorPanel))
        {
            // Reopening a modified sound keeps its unsaved changes, like the other asset documents. Its tab is still
            // docked again below when the layout no longer holds it.
            Logs.WriteInfo($"Unsaved changes kept for {inspectorPanel.LoadedRelativePath}");
        }
        else
        {
            inspectorPanel.LoadAsset(soundAsset, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(soundAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : soundAsset.Name;
        _soundInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetSoundDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = inspectorPanel.CreateContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetSoundDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened sound asset='{soundAsset.Name}', panel='{panelId}'");
        return true;
    }

    /// <summary>Opens the document of a <c>.texture</c> asset (plan P7): one panel per file, disposed with its tab.</summary>
    private bool TryOpenTextureAsset(string fullPath)
    {
        if (!TextureAssetDocumentPanel.TryLoadAsset(fullPath, out var textureDocument, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        var panelId = EditorPanelIds.TextureAssetDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        bool createdPanel = false;
        if (!_textureDocumentPanels.TryGetValue(panelId, out var texturePanel))
        {
            texturePanel = new TextureAssetDocumentPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            texturePanel.DirtyStateChanged += OnTextureDocumentDirtyStateChanged;
            texturePanel.SetHistoryContextId(panelId);
            var reloadable = texturePanel;
            texturePanel.IsModifiedSource = () => IsTextureDocumentModified(panelId, reloadable);
            texturePanel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            _textureDocumentPanels.Add(panelId, texturePanel);
            createdPanel = true;
        }

        if (createdPanel)
        {
            texturePanel.LoadAsset(textureDocument, fullPath);
        }

        _textureDocumentPanelTitles[panelId] = Path.GetFileNameWithoutExtension(fullPath);

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                if (createdPanel)
                {
                    CloseTextureDocumentPanel(panelId, texturePanel);
                }

                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetTextureDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = texturePanel.CreateContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetTextureDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened texture asset='{Path.GetFileName(fullPath)}', panel='{panelId}'");
        return true;
    }

    private void CloseTextureDocumentPanel(string panelId, TextureAssetDocumentPanel texturePanel)
    {
        texturePanel.DirtyStateChanged -= OnTextureDocumentDirtyStateChanged;
        texturePanel.Dispose();
        _textureDocumentPanels.Remove(panelId);
        _textureDocumentPanelTitles.Remove(panelId);
        _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId));
        _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId));
    }

    private void OnTextureDocumentDirtyStateChanged(TextureAssetDocumentPanel texturePanel)
    {
        if (TryGetTextureDocumentPanelId(texturePanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetTextureDocumentTitle(panelId));
        }
    }

    private bool TryGetTextureDocumentPanelId(TextureAssetDocumentPanel texturePanel, out string panelId)
    {
        foreach (var pair in _textureDocumentPanels)
        {
            if (ReferenceEquals(pair.Value, texturePanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private string GetTextureDocumentTitle(string panelId)
    {
        var title = _textureDocumentPanelTitles.TryGetValue(panelId, out var value) ? value : "Texture";
        TryGetTextureDocumentPanel(panelId, out var texturePanel);
        return IsTextureDocumentModified(panelId, texturePanel) ? $"{title} *" : title;
    }

    private void SaveDirtyTextureDocuments()
    {
        foreach (var pair in _textureDocumentPanels)
        {
            TrySaveTextureDocument(pair.Key, pair.Value);
        }
    }

    /// <summary>Opens the document of a <c>.staticModel</c> asset (plan P8): one panel per file, disposed with its tab.</summary>
    private bool TryOpenStaticModelAsset(string fullPath)
    {
        if (!StaticModelAssetDocumentPanel.TryLoadAsset(fullPath, out var staticModelDocument, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        var panelId = EditorPanelIds.StaticModelAssetDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        bool createdPanel = false;
        if (!_staticModelDocumentPanels.TryGetValue(panelId, out var staticModelPanel))
        {
            staticModelPanel = new StaticModelAssetDocumentPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            staticModelPanel.DirtyStateChanged += OnStaticModelDocumentDirtyStateChanged;
            staticModelPanel.SetHistoryContextId(panelId);
            var reloadable = staticModelPanel;
            staticModelPanel.IsModifiedSource = () => IsStaticModelDocumentModified(panelId, reloadable);
            staticModelPanel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            _staticModelDocumentPanels.Add(panelId, staticModelPanel);
            createdPanel = true;
        }

        if (createdPanel)
        {
            staticModelPanel.LoadAsset(staticModelDocument, fullPath);
        }

        _staticModelDocumentPanelTitles[panelId] = Path.GetFileNameWithoutExtension(fullPath);

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                if (createdPanel)
                {
                    CloseStaticModelDocumentPanel(panelId, staticModelPanel);
                }

                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetStaticModelDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = staticModelPanel.CreateContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetStaticModelDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened static model asset='{Path.GetFileName(fullPath)}', panel='{panelId}'");
        return true;
    }

    private void CloseStaticModelDocumentPanel(string panelId, StaticModelAssetDocumentPanel staticModelPanel)
    {
        staticModelPanel.DirtyStateChanged -= OnStaticModelDocumentDirtyStateChanged;
        staticModelPanel.Dispose();
        _staticModelDocumentPanels.Remove(panelId);
        _staticModelDocumentPanelTitles.Remove(panelId);
        _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId));
        _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId));
    }

    private void OnStaticModelDocumentDirtyStateChanged(StaticModelAssetDocumentPanel staticModelPanel)
    {
        foreach (var pair in _staticModelDocumentPanels)
        {
            if (ReferenceEquals(pair.Value, staticModelPanel))
            {
                UpdateDockPanelTitle(pair.Key, GetStaticModelDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private string GetStaticModelDocumentTitle(string panelId)
    {
        var title = _staticModelDocumentPanelTitles.TryGetValue(panelId, out var value) ? value : "Static model";
        TryGetStaticModelDocumentPanel(panelId, out var staticModelPanel);
        return IsStaticModelDocumentModified(panelId, staticModelPanel) ? $"{title} *" : title;
    }

    private void SaveDirtyStaticModelDocuments()
    {
        foreach (var pair in _staticModelDocumentPanels)
        {
            TrySaveStaticModelDocument(pair.Key, pair.Value);
        }
    }

    /// <summary>Opens the document of a <c>.vfx</c> visual effect asset (ADR-0351): one panel per file, disposed with its tab.</summary>
    private bool TryOpenVisualEffectAsset(string fullPath)
    {
        if (!VisualEffectAssetInspectorPanel.TryLoadAsset(fullPath, out var visualEffectAsset, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        var panelId = EditorPanelIds.VisualEffectAssetDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        bool createdPanel = false;
        if (!_visualEffectDocumentPanels.TryGetValue(panelId, out var visualEffectPanel))
        {
            visualEffectPanel = new VisualEffectAssetInspectorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            visualEffectPanel.DirtyStateChanged += OnVisualEffectDocumentDirtyStateChanged;
            visualEffectPanel.SetHistoryContextId(panelId);
            var reloadable = visualEffectPanel;
            visualEffectPanel.IsModifiedSource = () => IsVisualEffectDocumentModified(panelId, reloadable);
            visualEffectPanel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            _visualEffectDocumentPanels.Add(panelId, visualEffectPanel);
            createdPanel = true;
        }

        if (createdPanel)
        {
            visualEffectPanel.LoadAsset(visualEffectAsset!, fullPath);
        }

        _visualEffectDocumentPanelTitles[panelId] = Path.GetFileNameWithoutExtension(fullPath);

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                if (createdPanel)
                {
                    CloseVisualEffectDocumentPanel(panelId, visualEffectPanel);
                }

                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = GetVisualEffectDocumentTitle(panelId),
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = visualEffectPanel.CreateWorkspaceContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetVisualEffectDocumentTitle(panelId);
        }

        ActivateDockPanel(panelId);
        ShowActiveDocumentTimeline();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened visual effect asset='{Path.GetFileName(fullPath)}', panel='{panelId}'");
        return true;
    }

    private void CloseVisualEffectDocumentPanel(string panelId, VisualEffectAssetInspectorPanel visualEffectPanel)
    {
        if (ReferenceEquals(_visualEffectTimelinePanel?.Document, visualEffectPanel))
        {
            _visualEffectTimelinePanel.SetDocument(null);
        }

        visualEffectPanel.DirtyStateChanged -= OnVisualEffectDocumentDirtyStateChanged;
        visualEffectPanel.Dispose();
        _visualEffectDocumentPanels.Remove(panelId);
        _visualEffectDocumentPanelTitles.Remove(panelId);
        _editorHistory.Remove(new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, panelId));
        _editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, panelId));
    }

    private void OnVisualEffectDocumentDirtyStateChanged(VisualEffectAssetInspectorPanel visualEffectPanel)
    {
        foreach (var pair in _visualEffectDocumentPanels)
        {
            if (ReferenceEquals(pair.Value, visualEffectPanel))
            {
                UpdateDockPanelTitle(pair.Key, GetVisualEffectDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private string GetVisualEffectDocumentTitle(string panelId)
    {
        var title = _visualEffectDocumentPanelTitles.TryGetValue(panelId, out var value) ? value : "Visual effect";
        TryGetVisualEffectDocumentPanel(panelId, out var visualEffectPanel);
        return IsVisualEffectDocumentModified(panelId, visualEffectPanel) ? $"{title} *" : title;
    }

    private void SaveDirtyVisualEffectDocuments()
    {
        foreach (var pair in _visualEffectDocumentPanels)
        {
            TrySaveVisualEffectDocument(pair.Key, pair.Value);
        }
    }

    /// <summary>Opens the read-only preview of a file that has no editing document: one panel per file, closed with its tab.</summary>
    private bool TryOpenAssetPreview(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || GraphicsDevice == null)
        {
            return false;
        }

        var info = AssetPreviewReader.Read(fullPath);
        if (info.Kind == AssetPreviewKind.None)
        {
            return false;
        }

        EnsureDockHostInitialized();

        var panelId = EditorPanelIds.AssetPreviewDocumentPrefix + CreateAssetPreviewDocumentKey(fullPath);
        bool createdPanel = false;
        if (!_assetPreviewPanels.TryGetValue(panelId, out var previewPanel))
        {
            previewPanel = new AssetPreviewPanel(_mainWindow, GraphicsDevice, _editorRuntime, info, _fontStashSharpEngine, _windowInputSource);
            _assetPreviewPanels.Add(panelId, previewPanel);
            createdPanel = true;
        }

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var targetGroup = GetDocumentDockGroup();
            if (targetGroup == null)
            {
                if (createdPanel)
                {
                    previewPanel.Dispose();
                    _assetPreviewPanels.Remove(panelId);
                }

                return false;
            }

            var panelNode = new DockPanelNode(panelId)
            {
                Title = info.FileName,
                DockableType = DockableType.Document,
                CanClose = true,
                CanFloat = true,
                CanAutoHide = false,
                ContentFactory = previewPanel.CreateContent,
            };

            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = info.FileName;
        }

        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened asset preview file='{info.FileName}', kind={info.Kind}, panel='{panelId}'");
        return true;
    }

    private static string CreateAssetPreviewDocumentKey(string fullPath)
    {
        string normalizedPath = Path.GetFullPath(fullPath).ToLowerInvariant();
        return Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(normalizedPath)))[..16].ToLowerInvariant();
    }

    private bool TryOpenAudioMixerAsset(string fullPath)
    {
        if (!AudioMixerPanel.TryLoadAsset(fullPath, out var mixerAsset, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = mixerAsset.AssetId != Guid.Empty ? mixerAsset.AssetId : mixerAsset.Id;
        var panelId = $"{EditorPanelIds.AudioMixerAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_audioMixerPanels.TryGetValue(panelId, out var mixerPanel))
        {
            mixerPanel = new AudioMixerPanel(_mainWindow, () => _editorRuntime?.AudioSystemComponent?.Service);
            mixerPanel.DirtyStateChanged += OnAudioMixerDirtyStateChanged;
            _audioMixerPanels.Add(panelId, mixerPanel);
            createdPanel = true;
        }

        mixerPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            mixerPanel.LoadAsset(mixerAsset, fullPath, GetLiveApplierForAudioMixer(mixerAsset));
        }

        var panelTitle = string.IsNullOrWhiteSpace(mixerAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : mixerAsset.Name;
        _audioMixerPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                if (createdPanel)
                {
                    // No tab will ever close this document: release it now, or it would keep the live mixer.
                    CloseAudioMixerPanel(panelId, mixerPanel);
                }

                return false;
            }

            panelNode.Title = GetAudioMixerDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetAudioMixerDocumentTitle(panelId);
        }

        ActivateAudioMixerDocument(panelId, mixerPanel);
        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened audio mixer asset='{mixerAsset.Name}', panel='{panelId}', live={mixerPanel.Document?.IsLive}");
        return true;
    }

    /// <summary>
    /// Only the asset the project mixer applies drives the live mixer (P49): its applier for that asset, null for any other.
    /// </summary>
    private AudioMixerAssetApplier GetLiveApplierForAudioMixer(AudioMixerAsset mixerAsset)
    {
        var projectMixer = _editorRuntime?.AudioSystemComponent?.ProjectMixer;
        if (projectMixer == null || mixerAsset.AssetId == Guid.Empty || projectMixer.AppliedAssetId != mixerAsset.AssetId)
        {
            return null;
        }

        return projectMixer.Applier;
    }

    /// <summary>
    /// Closes a mixing document: the panel gives the live mixer back to the saved asset (an unsaved edit must not stay heard once its
    /// tab is gone), then its history and dirty state go.
    /// </summary>
    private void CloseAudioMixerPanel(string panelId, AudioMixerPanel mixerPanel)
    {
        mixerPanel.DirtyStateChanged -= OnAudioMixerDirtyStateChanged;
        mixerPanel.Dispose();
        _audioMixerPanels.Remove(panelId);
        _audioMixerPanelTitles.Remove(panelId);

        var historyContext = new EditorHistoryContext(EditorHistoryContextKind.AudioMixer, panelId);
        _editorHistory.Remove(historyContext);
        _editorDirtyState.Remove(historyContext);
    }

    private bool TryOpenParticleAsset(string fullPath)
    {
        if (!ParticleAssetInspectorPanel.TryLoadAsset(fullPath, out var particleAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = particleAsset.AssetId != Guid.Empty ? particleAsset.AssetId : particleAsset.Id;
        var panelId = $"{EditorPanelIds.ParticleAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_particleInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new ParticleAssetInspectorPanel(_mainWindow, _editorRuntime, GraphicsDevice, _windowInputSource);
            inspectorPanel.DirtyStateChanged += OnParticleInspectorDirtyStateChanged;
            _particleInspectorPanels.Add(panelId, inspectorPanel);
            createdPanel = true;
        }

        inspectorPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            inspectorPanel.LoadAsset(particleAsset, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(particleAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : particleAsset.Name;
        _particleInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetParticleDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetParticleDocumentTitle(panelId);
        }

        ActivateParticleDocument(panelId, inspectorPanel);
        ActivateDockPanel(panelId);
        ShowActiveDocumentTimeline();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened particle asset='{particleAsset.Name}', panel='{panelId}'");
        return true;
    }

    /// <summary>Whether opening a sprite reads its file into the panel: a modified sprite that is already open keeps
    /// its unsaved changes, those the history holds included.</summary>
    internal static bool ShouldLoadSpriteOnOpen(bool createdPanel, SpriteAssetInspectorPanel inspectorPanel)
        => createdPanel || !inspectorPanel.IsModified;

    private bool TryOpenSpriteAsset(string fullPath)
    {
        if (!SpriteAssetInspectorPanel.TryLoadAsset(fullPath, out var spriteAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = spriteAsset.AssetId != Guid.Empty ? spriteAsset.AssetId : spriteAsset.Id;
        var panelId = $"{EditorPanelIds.SpriteAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_spriteInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new SpriteAssetInspectorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            inspectorPanel.DirtyStateChanged += OnSpriteInspectorDirtyStateChanged;
            _spriteInspectorPanels.Add(panelId, inspectorPanel);
            createdPanel = true;
        }

        inspectorPanel.SetHistoryContextId(panelId);
        if (ShouldLoadSpriteOnOpen(createdPanel, inspectorPanel))
        {
            inspectorPanel.LoadAsset(spriteAsset, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(spriteAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : spriteAsset.Name;
        _spriteInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetSpriteDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetSpriteDocumentTitle(panelId);
        }

        ActivateSpriteDocument(panelId, inspectorPanel);
        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened sprite asset='{spriteAsset.Name}', panel='{panelId}'");
        return true;
    }

    private bool TryOpenCutsceneAsset(string fullPath)
    {
        if (!CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var cutsceneSession) || cutsceneSession == null)
        {
            return false;
        }

        EnsureDockHostInitialized();

        var cutsceneAsset = cutsceneSession.Asset;
        Guid documentId = cutsceneAsset.AssetId != Guid.Empty ? cutsceneAsset.AssetId : cutsceneAsset.Id;
        string panelId = $"{EditorPanelIds.CutsceneAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_cutsceneInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new CutsceneAssetInspectorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource)
            {
                Clipboard = _cutsceneClipboard,
            };
            inspectorPanel.DirtyStateChanged += OnCutsceneInspectorDirtyStateChanged;
            _cutsceneInspectorPanels.Add(panelId, inspectorPanel);
            createdPanel = true;
        }

        inspectorPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            inspectorPanel.LoadAsset(cutsceneSession, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(cutsceneAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : cutsceneAsset.Name;
        _cutsceneInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetCutsceneDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetCutsceneDocumentTitle(panelId);
        }

        ActivateCutsceneDocument(panelId, inspectorPanel);
        ActivateDockPanel(panelId);
        // The timeline tab, added by the document change above, comes to the front of the bottom group (ADR-0551).
        ShowActiveDocumentTimeline();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened cutscene asset='{cutsceneAsset.Name}', panel='{panelId}'");
        return true;
    }

    private bool TryOpenAnimation2dAsset(string fullPath)
    {
        if (!Animation2dAssetInspectorPanel.TryLoadAsset(fullPath, out var animationData))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = animationData.AssetId != Guid.Empty ? animationData.AssetId : animationData.Id;
        string panelId = $"{EditorPanelIds.Animation2dAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_animation2dInspectorPanels.TryGetValue(panelId, out var inspectorPanel))
        {
            inspectorPanel = new Animation2dAssetInspectorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            inspectorPanel.DirtyStateChanged += OnAnimation2dInspectorDirtyStateChanged;
            _animation2dInspectorPanels.Add(panelId, inspectorPanel);
            createdPanel = true;
        }

        inspectorPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            inspectorPanel.LoadAsset(animationData, fullPath);
        }

        var panelTitle = string.IsNullOrWhiteSpace(animationData.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : animationData.Name;
        _animation2dInspectorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetAnimation2dDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetAnimation2dDocumentTitle(panelId);
        }

        ActivateAnimation2dDocument(panelId, inspectorPanel);
        ActivateDockPanel(panelId);
        ShowActiveDocumentTimeline();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened animation2d asset='{animationData.Name}', panel='{panelId}'");
        return true;
    }

    // The entity of the history commands is gone with the former content.
    private void OnEntityAssetReadAgain(string panelId, EntityAssetEditorPanel entityPanel)
    {
        var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Entity, panelId);
        _editorHistory.Clear(historyContext);
        _editorDirtyState.MarkSaved(historyContext);

        if (!string.IsNullOrWhiteSpace(entityPanel.LoadedEntity?.Name))
        {
            _entityAssetEditorPanelTitles[panelId] = entityPanel.LoadedEntity.Name;
        }

        UpdateDockPanelTitle(panelId, GetEntityDocumentTitle(panelId));
        if (ReferenceEquals(_activeEntityAssetEditorPanel, entityPanel))
        {
            RefreshEntityAssetViews();
        }

        Logs.WriteInfo($"Entity asset read again, changed on disk: {entityPanel.LoadedRelativePath}");
    }

    private bool TryOpenEntityAsset(string fullPath)
    {
        if (!EntityAssetEditorPanel.TryLoadAsset(fullPath, out var entityAsset, out string loadError))
        {
            Logs.WriteWarning(loadError);
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = entityAsset.AssetId != Guid.Empty ? entityAsset.AssetId : entityAsset.Id;
        string panelId = $"{EditorPanelIds.EntityAssetDocumentPrefix}{documentId:N}";
        bool createdPanel = false;
        if (!_entityAssetEditorPanels.TryGetValue(panelId, out var entityAssetEditorPanel))
        {
            entityAssetEditorPanel = new EntityAssetEditorPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            entityAssetEditorPanel.DropFailed += error => ShowWorldPersistenceError("Drop Texture", error);
            entityAssetEditorPanel.HasUnsavedChanges = HasUnsavedMaterial;
            var reloadable = entityAssetEditorPanel;
            entityAssetEditorPanel.ExternalChangeRead += () => OnEntityAssetReadAgain(panelId, reloadable);
            entityAssetEditorPanel.ExternalChangeKept += Logs.WriteWarning;
            _entityAssetEditorPanels.Add(panelId, entityAssetEditorPanel);
            createdPanel = true;
        }

        entityAssetEditorPanel.SetHistoryContextId(panelId);
        if (createdPanel)
        {
            entityAssetEditorPanel.LoadAsset(entityAsset, fullPath);
        }

        string panelTitle = string.IsNullOrWhiteSpace(entityAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : entityAsset.Name;
        _entityAssetEditorPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetEntityDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetEntityDocumentTitle(panelId);
        }

        ActivateEntityDocument(panelId, entityAssetEditorPanel);
        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened entity asset='{entityAsset.Name}', panel='{panelId}'");
        return true;
    }

    private bool TryOpenTileMapAsset(string fullPath)
    {
        if (!TileMapEditorPanel.TryLoadAsset(fullPath, out var tileMapAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = tileMapAsset.AssetId != Guid.Empty ? tileMapAsset.AssetId : tileMapAsset.Id;
        string panelId = $"{EditorPanelIds.TileMapAssetDocumentPrefix}{documentId:N}";
        // An open document keeps its layer, its zoom and its position: only its tab is shown.
        if (!_tileMapEditorPanels.TryGetValue(panelId, out var tileMapEditorPanel))
        {
            tileMapEditorPanel = new TileMapEditorPanel(_mainWindow, GraphicsDevice, _editorRuntime);
            try
            {
                tileMapEditorPanel.LoadAsset(tileMapAsset, fullPath);
            }
            catch (Exception exception)
            {
                Logs.WriteWarning($"Failed to open TileMap asset '{fullPath}': {exception.Message}");
                tileMapEditorPanel.Dispose();
                return false;
            }

            _tileMapEditorPanels.Add(panelId, tileMapEditorPanel);
            _tileMapEditorPanelTitles[panelId] = string.IsNullOrWhiteSpace(tileMapAsset.Name)
                ? Path.GetFileNameWithoutExtension(fullPath)
                : tileMapAsset.Name;
        }

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetTileMapDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetTileMapDocumentTitle(panelId);
        }

        ActivateTileMapDocument(panelId, tileMapEditorPanel);
        ActivateDockPanel(panelId);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened TileMap asset='{tileMapAsset.Name}', panel='{panelId}'");
        return true;
    }

    private bool TryOpenAnimationClipAsset(string fullPath)
    {
        if (!TryLoadAnimationClipAsset(fullPath, out var animationClipAsset))
        {
            return false;
        }

        EnsureDockHostInitialized();

        Guid documentId = animationClipAsset.AssetId != Guid.Empty ? animationClipAsset.AssetId : animationClipAsset.Id;
        string panelId = $"{EditorPanelIds.AnimationClipAssetDocumentPrefix}{documentId:N}";
        if (!_animationClipPreviewPanels.TryGetValue(panelId, out var previewPanel))
        {
            previewPanel = new AnimationClipPreviewPanel(_mainWindow, GraphicsDevice, _editorRuntime, _windowInputSource);
            previewPanel.SetHistoryContextId(panelId);
            var reloadable = previewPanel;
            previewPanel.IsModifiedSource = () => IsAnimationClipDocumentModified(panelId, reloadable);
            previewPanel.AskDiscardChanges = discard => AskDiscardUnsavedChanges(reloadable.LoadedRelativePath, discard);
            previewPanel.DirtyStateChanged += OnAnimationClipDirtyStateChanged;
            previewPanel.SaveRequested += OnAnimationClipSaveRequested;
            _animationClipPreviewPanels.Add(panelId, previewPanel);
        }

        LoadAnimationClipDocument(panelId, previewPanel, animationClipAsset, fullPath);

        string panelTitle = string.IsNullOrWhiteSpace(animationClipAsset.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : animationClipAsset.Name;
        _animationClipPreviewPanelTitles[panelId] = panelTitle;

        var existingPanel = FindDocumentPanelNode(panelId);
        if (existingPanel == null)
        {
            var panelNode = CreateDocumentPanelNode(panelId);
            var targetGroup = GetDocumentDockGroup();
            if (panelNode == null || targetGroup == null)
            {
                return false;
            }

            panelNode.Title = GetAnimationClipDocumentTitle(panelId);
            DockOperation.DockAsTab(_dockHost!.LayoutModel, panelNode, targetGroup);
        }
        else
        {
            existingPanel.Title = GetAnimationClipDocumentTitle(panelId);
        }

        ActivateAnimationClipDocument(panelId, previewPanel);
        ActivateDockPanel(panelId);
        ShowActiveDocumentTimeline();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Opened animation clip asset='{animationClipAsset.Name}', viewport='{panelId}'");
        return true;
    }

    // A modified clip opened again keeps its changes: its tab only comes back to the front.
    private void LoadAnimationClipDocument(string panelId, AnimationClipPreviewPanel previewPanel, AnimationClipAsset animationClipAsset,
        string fullPath)
    {
        if (!IsAnimationClipDocumentModified(panelId, previewPanel))
        {
            previewPanel.LoadAsset(animationClipAsset, fullPath);
        }
    }

    private void OnDirtyStateChanged(object sender, EditorDirtyStateChangedEventArgs e)
    {
        RefreshHistoryContextTitle(e.Context);
    }

    private void OnMaterialInspectorDirtyStateChanged(MaterialAssetInspectorPanel inspectorPanel)
    {
        UpdateDockPanelTitleForMaterialInspector(inspectorPanel);
    }

    private void OnParticleInspectorDirtyStateChanged(ParticleAssetInspectorPanel inspectorPanel)
    {
        UpdateDockPanelTitleForParticleInspector(inspectorPanel);
    }

    private void OnAudioMixerDirtyStateChanged(AudioMixerPanel mixerPanel)
    {
        if (TryGetAudioMixerPanelId(mixerPanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetAudioMixerDocumentTitle(panelId));
        }
    }

    private void OnSoundInspectorDirtyStateChanged(SoundAssetInspectorPanel inspectorPanel)
    {
        foreach (var pair in _soundInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                UpdateDockPanelTitle(pair.Key, GetSoundDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private void OnSpriteInspectorDirtyStateChanged(SpriteAssetInspectorPanel inspectorPanel)
    {
        UpdateDockPanelTitleForSpriteInspector(inspectorPanel);
    }

    private void OnAnimation2dInspectorDirtyStateChanged(Animation2dAssetInspectorPanel inspectorPanel)
    {
        UpdateDockPanelTitleForAnimation2dInspector(inspectorPanel);
    }

    private void OnCutsceneInspectorDirtyStateChanged(CutsceneAssetInspectorPanel inspectorPanel)
    {
        foreach (var pair in _cutsceneInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                UpdateDockPanelTitle(pair.Key, GetCutsceneDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private bool TryGetMaterialInspectorPanelId(MaterialAssetInspectorPanel inspectorPanel, out string panelId)
    {
        foreach (var pair in _materialInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private bool TryGetParticleInspectorPanelId(ParticleAssetInspectorPanel inspectorPanel, out string panelId)
    {
        foreach (var pair in _particleInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private bool TryGetAudioMixerPanelId(AudioMixerPanel mixerPanel, out string panelId)
    {
        foreach (var pair in _audioMixerPanels)
        {
            if (ReferenceEquals(pair.Value, mixerPanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private bool TryGetSpriteInspectorPanelId(SpriteAssetInspectorPanel inspectorPanel, out string panelId)
    {
        foreach (var pair in _spriteInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private bool TryGetAnimation2dInspectorPanelId(Animation2dAssetInspectorPanel inspectorPanel, out string panelId)
    {
        foreach (var pair in _animation2dInspectorPanels)
        {
            if (ReferenceEquals(pair.Value, inspectorPanel))
            {
                panelId = pair.Key;
                return true;
            }
        }

        panelId = string.Empty;
        return false;
    }

    private void SaveDirtyScreenDocuments()
    {
        foreach (var pair in _screenPreviewPanels)
        {
            TrySaveScreenDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyMaterialInspectors()
    {
        foreach (var pair in _materialInspectorPanels)
        {
            TrySaveMaterialDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtySoundInspectors()
    {
        foreach (var pair in _soundInspectorPanels)
        {
            TrySaveSoundDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtySpriteInspectors()
    {
        foreach (var pair in _spriteInspectorPanels)
        {
            TrySaveSpriteDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyParticleInspectors()
    {
        foreach (var pair in _particleInspectorPanels)
        {
            TrySaveParticleDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyAudioMixers()
    {
        foreach (var pair in _audioMixerPanels)
        {
            TrySaveAudioMixerDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyAnimation2dInspectors()
    {
        foreach (var pair in _animation2dInspectorPanels)
        {
            TrySaveAnimation2dDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyCutsceneInspectors()
    {
        foreach (var pair in _cutsceneInspectorPanels)
        {
            TrySaveCutsceneDocument(pair.Key, pair.Value);
        }
    }

    private void SaveDirtyEntityAssetEditors()
    {
        foreach (var pair in _entityAssetEditorPanels)
        {
            TrySaveEntityDocument(pair.Key, pair.Value);
        }
    }

    // One save method per kind of document. The contract is the same for all of them: a document that is not modified
    // (Is<Kind>DocumentModified, the condition that puts " *" in its tab) is left alone and reported saved; otherwise the
    // file is written, the history context is marked saved when the kind has one, the tab title is refreshed, and the
    // result is true only when the document no longer reads as modified. A document is never marked saved without a write.

    private static void WarnSaveFailed(string errorMessage)
    {
        if (!string.IsNullOrWhiteSpace(errorMessage))
        {
            Logs.WriteWarning(errorMessage);
        }
    }

    private bool TrySaveScreenDocument(string panelId, UIScreenPreviewPanel previewPanel)
    {
        if (!IsScreenDocumentModified(panelId))
        {
            return true;
        }

        if (!previewPanel.TrySaveDocument(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId));
        UpdateDockPanelTitle(panelId, GetScreenDocumentTitle(panelId));
        Logs.WriteInfo($"UI screen saved: {previewPanel.LoadedSourceXamlPath}");
        return !IsScreenDocumentModified(panelId);
    }

    private bool TrySaveMaterialDocument(string panelId, MaterialAssetInspectorPanel inspectorPanel)
    {
        if (!IsMaterialDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        // The panel's own flag can be clean while the history says modified: the file is written anyway.
        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage, force: true))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Material, panelId));
        UpdateDockPanelTitle(panelId, GetMaterialDocumentTitle(panelId));
        Logs.WriteInfo($"Material saved: {inspectorPanel.LoadedRelativePath}");
        return !IsMaterialDocumentModified(panelId, inspectorPanel);
    }

    private bool TrySaveSoundDocument(string panelId, SoundAssetInspectorPanel inspectorPanel)
    {
        // The sound panel writes the file at every call: the modified test must come first.
        if (!IsSoundDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Sound, panelId));
        UpdateDockPanelTitle(panelId, GetSoundDocumentTitle(panelId));
        Logs.WriteInfo($"Sound asset saved: {inspectorPanel.LoadedRelativePath}");
        return !IsSoundDocumentModified(panelId, inspectorPanel);
    }

    private bool TrySaveSpriteDocument(string panelId, SpriteAssetInspectorPanel inspectorPanel)
    {
        if (!IsSpriteDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage, force: true))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId));
        UpdateDockPanelTitle(panelId, GetSpriteDocumentTitle(panelId));
        Logs.WriteInfo($"Sprite asset saved: {inspectorPanel.LoadedRelativePath}");
        return !IsSpriteDocumentModified(panelId, inspectorPanel);
    }

    private bool TrySaveParticleDocument(string panelId, ParticleAssetInspectorPanel inspectorPanel)
    {
        if (!IsParticleDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage, force: true))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId));
        UpdateDockPanelTitle(panelId, GetParticleDocumentTitle(panelId));
        Logs.WriteInfo($"Particle asset saved: {inspectorPanel.LoadedRelativePath}");
        return !IsParticleDocumentModified(panelId, inspectorPanel);
    }

    private bool TrySaveAudioMixerDocument(string panelId, AudioMixerPanel mixerPanel)
    {
        // The mixer panel writes the file at every call: the modified test must come first.
        if (!IsAudioMixerDocumentModified(panelId, mixerPanel))
        {
            return true;
        }

        // The panel marks its history context saved.
        if (!mixerPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        UpdateDockPanelTitle(panelId, GetAudioMixerDocumentTitle(panelId));
        Logs.WriteInfo($"Audio mixer asset saved: {mixerPanel.LoadedRelativePath}");
        return !IsAudioMixerDocumentModified(panelId, mixerPanel);
    }

    private bool TrySaveAnimation2dDocument(string panelId, Animation2dAssetInspectorPanel inspectorPanel)
    {
        if (!IsAnimation2dDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        // The panel's flag can be clean while the history says modified (an undo restores the flag of an older state): the
        // file is written anyway, with the state that is displayed.
        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage, force: true))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Animation2d, panelId));
        UpdateDockPanelTitle(panelId, GetAnimation2dDocumentTitle(panelId));
        Logs.WriteInfo($"Animation2D asset saved: {inspectorPanel.LoadedRelativePath}");
        return !IsAnimation2dDocumentModified(panelId, inspectorPanel);
    }

    /// <summary>A refused or failed save, such as one blocked by the cutscene save guard, is logged and shown by the panel.</summary>
    private bool TrySaveCutsceneDocument(string panelId, CutsceneAssetInspectorPanel inspectorPanel)
    {
        if (!IsCutsceneDocumentModified(panelId, inspectorPanel))
        {
            return true;
        }

        // The panel reads its state from the history context (the same one as the tab), so it writes whenever the tab
        // shows " *", and it marks that context saved itself.
        if (!inspectorPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        UpdateDockPanelTitle(panelId, GetCutsceneDocumentTitle(panelId));
        Logs.WriteInfo($"Cutscene asset saved: {inspectorPanel.LoadedRelativePath}");
        return !IsCutsceneDocumentModified(panelId, inspectorPanel);
    }

    private bool TrySaveEntityDocument(string panelId, EntityAssetEditorPanel entityAssetEditorPanel)
    {
        if (!IsEntityDocumentModified(panelId, entityAssetEditorPanel))
        {
            return true;
        }

        // The panel reads its state from the history context (the same one as the tab): it writes whenever the tab shows " *".
        if (!entityAssetEditorPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Entity, panelId));
        UpdateDockPanelTitle(panelId, GetEntityDocumentTitle(panelId));
        Logs.WriteInfo($"Entity asset saved: {entityAssetEditorPanel.LoadedRelativePath}");
        return !IsEntityDocumentModified(panelId, entityAssetEditorPanel);
    }

    private bool TrySaveTextureDocument(string panelId, TextureAssetDocumentPanel texturePanel)
    {
        // The texture panel writes the file at every call: the modified test must come first.
        if (!IsTextureDocumentModified(panelId, texturePanel))
        {
            return true;
        }

        if (!texturePanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId));
        UpdateDockPanelTitle(panelId, GetTextureDocumentTitle(panelId));
        Logs.WriteInfo($"Texture asset saved: {texturePanel.LoadedRelativePath}");
        return !IsTextureDocumentModified(panelId, texturePanel);
    }

    private bool TrySaveVisualEffectDocument(string panelId, VisualEffectAssetInspectorPanel visualEffectPanel)
    {
        // The visual effect panel writes the file at every call: the modified test must come first.
        if (!IsVisualEffectDocumentModified(panelId, visualEffectPanel))
        {
            return true;
        }

        if (!visualEffectPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, panelId));
        UpdateDockPanelTitle(panelId, GetVisualEffectDocumentTitle(panelId));
        Logs.WriteInfo($"Visual effect asset saved: {visualEffectPanel.LoadedRelativePath}");
        return !IsVisualEffectDocumentModified(panelId, visualEffectPanel);
    }

    private bool TrySaveStaticModelDocument(string panelId, StaticModelAssetDocumentPanel staticModelPanel)
    {
        // The static model panel writes the file at every call: the modified test must come first.
        if (!IsStaticModelDocumentModified(panelId, staticModelPanel))
        {
            return true;
        }

        if (!staticModelPanel.TrySaveLoadedAsset(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId));
        UpdateDockPanelTitle(panelId, GetStaticModelDocumentTitle(panelId));
        Logs.WriteInfo($"Static model asset saved: {staticModelPanel.LoadedRelativePath}");
        return !IsStaticModelDocumentModified(panelId, staticModelPanel);
    }

    /// <summary>The open document of a panel, seen the way the save questions see it. False when the panel is not an
    /// open document of a modifiable kind (the tile map and the read-only asset preview have nothing to modify or save).</summary>
    private bool TryGetSavableDocument(string panelId, out EditorSavableDocument document)
    {
        document = null!;

        if (TryGetUIScreenPreviewPanel(panelId, out var previewPanel))
        {
            document = CreateScreenSavableDocument(panelId, previewPanel);
        }
        else if (TryGetCutsceneAssetInspectorPanel(panelId, out var cutsceneInspectorPanel))
        {
            document = CreateCutsceneSavableDocument(panelId, cutsceneInspectorPanel);
        }
        else if (TryGetMaterialAssetInspectorPanel(panelId, out var materialInspectorPanel))
        {
            document = CreateMaterialSavableDocument(panelId, materialInspectorPanel);
        }
        else if (TryGetSpriteAssetInspectorPanel(panelId, out var spriteInspectorPanel))
        {
            document = CreateSpriteSavableDocument(panelId, spriteInspectorPanel);
        }
        else if (TryGetParticleAssetInspectorPanel(panelId, out var particleInspectorPanel))
        {
            document = CreateParticleSavableDocument(panelId, particleInspectorPanel);
        }
        else if (TryGetAnimation2dAssetInspectorPanel(panelId, out var animation2dInspectorPanel))
        {
            document = CreateAnimation2dSavableDocument(panelId, animation2dInspectorPanel);
        }
        else if (TryGetEntityAssetEditorPanel(panelId, out var entityAssetEditorPanel))
        {
            document = CreateEntitySavableDocument(panelId, entityAssetEditorPanel);
        }
        else if (TryGetAudioMixerPanel(panelId, out var audioMixerPanel))
        {
            document = CreateAudioMixerSavableDocument(panelId, audioMixerPanel);
        }
        else if (TryGetSoundAssetInspectorPanel(panelId, out var soundInspectorPanel))
        {
            document = CreateSoundSavableDocument(panelId, soundInspectorPanel);
        }
        else if (TryGetMaterialGraphPanel(panelId, out var materialGraphPanel))
        {
            document = CreateMaterialGraphSavableDocument(panelId, materialGraphPanel);
        }
        else if (TryGetTextureFlipbooksPanel(panelId, out var textureFlipbooksPanel))
        {
            document = CreateTextureFlipbooksSavableDocument(panelId, textureFlipbooksPanel);
        }
        else if (TryGetTextureDocumentPanel(panelId, out var texturePanel))
        {
            document = CreateTextureSavableDocument(panelId, texturePanel);
        }
        else if (TryGetStaticModelDocumentPanel(panelId, out var staticModelPanel))
        {
            document = CreateStaticModelSavableDocument(panelId, staticModelPanel);
        }
        else if (TryGetVisualEffectDocumentPanel(panelId, out var visualEffectPanel))
        {
            document = CreateVisualEffectSavableDocument(panelId, visualEffectPanel);
        }
        else if (TryGetAnimationClipPreviewPanel(panelId, out var animationClipPreviewPanel))
        {
            document = CreateAnimationClipSavableDocument(panelId, animationClipPreviewPanel);
        }
        else
        {
            document = FindPluginSavableDocument(panelId);
        }

        return document != null;
    }

    /// <summary>Fills <paramref name="documents"/> with every open document of a modifiable kind, in a fixed order (screens,
    /// cutscenes, materials, sprites, particles, Animation2D, entities, audio mixers, sounds, textures, static models), then the world when
    /// <paramref name="includeWorld"/> is true. Modified or not: the callers filter.</summary>
    private void CollectSavableDocuments(List<EditorSavableDocument> documents, bool includeWorld)
    {
        documents.Clear();

        foreach (var pair in _screenPreviewPanels)
        {
            documents.Add(CreateScreenSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _cutsceneInspectorPanels)
        {
            documents.Add(CreateCutsceneSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _materialInspectorPanels)
        {
            documents.Add(CreateMaterialSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _spriteInspectorPanels)
        {
            documents.Add(CreateSpriteSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _particleInspectorPanels)
        {
            documents.Add(CreateParticleSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _animation2dInspectorPanels)
        {
            documents.Add(CreateAnimation2dSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _entityAssetEditorPanels)
        {
            documents.Add(CreateEntitySavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _audioMixerPanels)
        {
            documents.Add(CreateAudioMixerSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _soundInspectorPanels)
        {
            documents.Add(CreateSoundSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _materialGraphPanels)
        {
            documents.Add(CreateMaterialGraphSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _textureFlipbooksPanels)
        {
            documents.Add(CreateTextureFlipbooksSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _textureDocumentPanels)
        {
            documents.Add(CreateTextureSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _staticModelDocumentPanels)
        {
            documents.Add(CreateStaticModelSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _visualEffectDocumentPanels)
        {
            documents.Add(CreateVisualEffectSavableDocument(pair.Key, pair.Value));
        }

        foreach (var pair in _animationClipPreviewPanels)
        {
            documents.Add(CreateAnimationClipSavableDocument(pair.Key, pair.Value));
        }

        CollectPluginSavableDocuments(documents);

        if (includeWorld)
        {
            documents.Add(CreateWorldSavableDocument());
        }
    }

    private static string GetTableTitle(Dictionary<string, string> titles, string panelId, string defaultTitle)
        => titles.TryGetValue(panelId, out var title) ? title : defaultTitle;

    private EditorSavableDocument CreateScreenSavableDocument(string panelId, UIScreenPreviewPanel previewPanel)
        => new(panelId, "Screen", GetTableTitle(_screenPreviewPanelTitles, panelId, "UIScreen"),
            () => IsScreenDocumentModified(panelId),
            () => TrySaveScreenDocument(panelId, previewPanel));

    private EditorSavableDocument CreateCutsceneSavableDocument(string panelId, CutsceneAssetInspectorPanel inspectorPanel)
        => new(panelId, "Cutscene", GetTableTitle(_cutsceneInspectorPanelTitles, panelId, "Cutscene"),
            () =>
            {
                if (ReferenceEquals(_cutsceneDetailsPanel?.Document, inspectorPanel))
                {
                    // Text typed and not yet validated counts as a change: it is written before the document is asked.
                    _cutsceneDetailsPanel.CommitPendingText();
                }

                return IsCutsceneDocumentModified(panelId, inspectorPanel);
            },
            () => TrySaveCutsceneDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateMaterialSavableDocument(string panelId, MaterialAssetInspectorPanel inspectorPanel)
        => new(panelId, "Material", GetTableTitle(_materialInspectorPanelTitles, panelId, "Material"),
            () => IsMaterialDocumentModified(panelId, inspectorPanel),
            () => TrySaveMaterialDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateSpriteSavableDocument(string panelId, SpriteAssetInspectorPanel inspectorPanel)
        => new(panelId, "Sprite", GetTableTitle(_spriteInspectorPanelTitles, panelId, "Sprite"),
            () => IsSpriteDocumentModified(panelId, inspectorPanel),
            () => TrySaveSpriteDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateParticleSavableDocument(string panelId, ParticleAssetInspectorPanel inspectorPanel)
        => new(panelId, "Particle", GetTableTitle(_particleInspectorPanelTitles, panelId, "Particle"),
            () => IsParticleDocumentModified(panelId, inspectorPanel),
            () => TrySaveParticleDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateAnimation2dSavableDocument(string panelId, Animation2dAssetInspectorPanel inspectorPanel)
        => new(panelId, "Animation2D", GetTableTitle(_animation2dInspectorPanelTitles, panelId, "Animation2D"),
            () => IsAnimation2dDocumentModified(panelId, inspectorPanel),
            () => TrySaveAnimation2dDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateEntitySavableDocument(string panelId, EntityAssetEditorPanel entityAssetEditorPanel)
        => new(panelId, "Entity", GetEntityDocumentName(panelId),
            () => IsEntityDocumentModified(panelId, entityAssetEditorPanel),
            () => TrySaveEntityDocument(panelId, entityAssetEditorPanel));

    private EditorSavableDocument CreateAudioMixerSavableDocument(string panelId, AudioMixerPanel mixerPanel)
        => new(panelId, "Audio Mixer", GetTableTitle(_audioMixerPanelTitles, panelId, "Audio Mixer"),
            () => IsAudioMixerDocumentModified(panelId, mixerPanel),
            () => TrySaveAudioMixerDocument(panelId, mixerPanel));

    private EditorSavableDocument CreateSoundSavableDocument(string panelId, SoundAssetInspectorPanel inspectorPanel)
        => new(panelId, "Sound", GetTableTitle(_soundInspectorPanelTitles, panelId, "Sound"),
            () => IsSoundDocumentModified(panelId, inspectorPanel),
            () => TrySaveSoundDocument(panelId, inspectorPanel));

    private EditorSavableDocument CreateTextureSavableDocument(string panelId, TextureAssetDocumentPanel texturePanel)
        => new(panelId, "Texture", GetTableTitle(_textureDocumentPanelTitles, panelId, "Texture"),
            () => IsTextureDocumentModified(panelId, texturePanel),
            () => TrySaveTextureDocument(panelId, texturePanel));

    private EditorSavableDocument CreateVisualEffectSavableDocument(string panelId, VisualEffectAssetInspectorPanel visualEffectPanel)
        => new(panelId, "Visual Effect", GetTableTitle(_visualEffectDocumentPanelTitles, panelId, "Visual effect"),
            () => IsVisualEffectDocumentModified(panelId, visualEffectPanel),
            () => TrySaveVisualEffectDocument(panelId, visualEffectPanel));

    private EditorSavableDocument CreateAnimationClipSavableDocument(string panelId, AnimationClipPreviewPanel previewPanel)
        => new(panelId, "Animation Clip", GetTableTitle(_animationClipPreviewPanelTitles, panelId, "Animation clip"),
            () => IsAnimationClipDocumentModified(panelId, previewPanel),
            () => TrySaveAnimationClipDocument(panelId, previewPanel));

    private bool IsAnimationClipDocumentModified(string panelId, AnimationClipPreviewPanel previewPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, panelId))
           || (previewPanel != null && previewPanel.HasUnrecordedChanges);

    private bool TrySaveAnimationClipDocument(string panelId, AnimationClipPreviewPanel previewPanel)
    {
        if (!IsAnimationClipDocumentModified(panelId, previewPanel))
        {
            return true;
        }

        if (!previewPanel.TrySaveDocument(out string errorMessage))
        {
            WarnSaveFailed(errorMessage);
            return false;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, panelId));
        UpdateDockPanelTitle(panelId, GetAnimationClipDocumentTitle(panelId));
        Logs.WriteInfo($"Animation clip saved: {previewPanel.LoadedRelativePath}");
        ReloadSavedAnimationClip(previewPanel.LoadedAnimationClipAsset);
        return !IsAnimationClipDocumentModified(panelId, previewPanel);
    }

    // The open models take the new events of a saved clip (ADR-0515). Not during Play: the reload waits for its end.
    private void ReloadSavedAnimationClip(AnimationClipAsset clip)
    {
        Guid clipAssetId = clip.AssetId != Guid.Empty ? clip.AssetId : clip.Id;
        if (_playModeService?.IsPlaySessionActive == true || _playSessionController?.Host != null)
        {
            _clipsToReloadAfterPlay.Add(clipAssetId);
            return;
        }

        ReloadModelAssets(new[] { clipAssetId });
    }

    private void OnAnimationClipDirtyStateChanged(AnimationClipPreviewPanel previewPanel)
    {
        foreach (var pair in _animationClipPreviewPanels)
        {
            if (ReferenceEquals(pair.Value, previewPanel))
            {
                UpdateDockPanelTitle(pair.Key, GetAnimationClipDocumentTitle(pair.Key));
                return;
            }
        }
    }

    private void OnAnimationClipSaveRequested(AnimationClipPreviewPanel previewPanel)
    {
        foreach (var pair in _animationClipPreviewPanels)
        {
            if (ReferenceEquals(pair.Value, previewPanel))
            {
                TrySaveAnimationClipDocument(pair.Key, pair.Value);
                return;
            }
        }
    }

    private void SaveDirtyAnimationClips()
    {
        foreach (var pair in _animationClipPreviewPanels)
        {
            TrySaveAnimationClipDocument(pair.Key, pair.Value);
        }
    }

    private EditorSavableDocument CreateStaticModelSavableDocument(string panelId, StaticModelAssetDocumentPanel staticModelPanel)
        => new(panelId, "Static Model", GetTableTitle(_staticModelDocumentPanelTitles, panelId, "Static model"),
            () => IsStaticModelDocumentModified(panelId, staticModelPanel),
            () => TrySaveStaticModelDocument(panelId, staticModelPanel));

    /// <summary>The world, listed after the documents: its Save is the save of the project, which writes the documents
    /// that are still modified (none, when they were saved first) and the world.</summary>
    private EditorSavableDocument CreateWorldSavableDocument()
    {
        var worldHistoryContext = new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);
        string worldName = _editorRuntime?.GameManager?.CurrentWorld?.Name;
        return new EditorSavableDocument(
            EditorPanelIds.WorldViewport,
            "World",
            string.IsNullOrWhiteSpace(worldName) ? "World" : worldName,
            () => IsWorldModified(worldHistoryContext),
            () => TrySaveProjectAndWorld(worldHistoryContext));
    }

    private void UpdateDockPanelTitleForMaterialInspector(MaterialAssetInspectorPanel inspectorPanel)
    {
        if (TryGetMaterialInspectorPanelId(inspectorPanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetMaterialDocumentTitle(panelId));
        }
    }

    private void UpdateDockPanelTitleForSpriteInspector(SpriteAssetInspectorPanel inspectorPanel)
    {
        if (TryGetSpriteInspectorPanelId(inspectorPanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetSpriteDocumentTitle(panelId));
        }
    }

    private void UpdateDockPanelTitleForParticleInspector(ParticleAssetInspectorPanel inspectorPanel)
    {
        if (TryGetParticleInspectorPanelId(inspectorPanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetParticleDocumentTitle(panelId));
        }
    }

    private void UpdateDockPanelTitleForAnimation2dInspector(Animation2dAssetInspectorPanel inspectorPanel)
    {
        if (TryGetAnimation2dInspectorPanelId(inspectorPanel, out var panelId))
        {
            UpdateDockPanelTitle(panelId, GetAnimation2dDocumentTitle(panelId));
        }
    }

    private void RefreshHistoryContextTitle(EditorHistoryContext context)
    {
        RefreshPluginDocumentTitle(context);
        switch (context.Kind)
        {
            case EditorHistoryContextKind.World:
                UpdateDockPanelTitle(EditorPanelIds.WorldViewport, GetWorldDocumentTitle());
                break;

            case EditorHistoryContextKind.UIScreen:
                if (_screenPreviewPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetScreenDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Material:
                if (_materialInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetMaterialDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Sprite:
                if (_spriteInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetSpriteDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Entity:
                if (_entityAssetEditorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetEntityDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.AnimationClip:
                if (_animationClipPreviewPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetAnimationClipDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Particle:
                if (_particleInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetParticleDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Animation2d:
                if (_animation2dInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetAnimation2dDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Cutscene:
                if (_cutsceneInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetCutsceneDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.TileMap:
                if (_tileMapEditorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetTileMapDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.AudioMixer:
                if (_audioMixerPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetAudioMixerDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.MaterialGraph:
                if (_materialGraphPanels.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetMaterialGraphDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.TextureFlipbooks:
                if (_textureFlipbooksPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetTextureFlipbooksDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Sound:
                if (_soundInspectorPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetSoundDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.Texture:
                if (_textureDocumentPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetTextureDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.StaticModel:
                if (_staticModelDocumentPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetStaticModelDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.VisualEffect:
                if (_visualEffectDocumentPanelTitles.ContainsKey(context.Id))
                {
                    UpdateDockPanelTitle(context.Id, GetVisualEffectDocumentTitle(context.Id));
                }

                break;

            case EditorHistoryContextKind.ContentBrowser:
                UpdateDockPanelTitle(EditorPanelIds.ContentBrowser, GetContentBrowserTitle());
                break;
        }
    }

    private void UpdateDockPanelTitle(string panelId, string title)
    {
        var panelNode = FindDocumentPanelNode(panelId);
        if (panelNode != null && !string.Equals(panelNode.Title, title, StringComparison.Ordinal))
        {
            panelNode.Title = title;
        }
    }

    private string GetWorldDocumentTitle()
        => DecorateDirtyTitle(new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport), "World Viewport");

    private string GetScreenDocumentTitle(string panelId)
    {
        var title = _screenPreviewPanelTitles.TryGetValue(panelId, out var value) ? value : "UIScreen";
        return IsScreenDocumentModified(panelId) ? $"{title} *" : title;
    }

    // Is<Kind>DocumentModified is the one condition of a modified document: it puts " *" in the tab, and the save
    // questions, the list of modified documents and the save of the document read it too. Where a document has both a
    // history context and a panel flag, either one makes it modified.

    private bool IsScreenDocumentModified(string panelId)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, panelId));

    private bool IsMaterialDocumentModified(string panelId, MaterialAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Material, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    // A material open with changes its file does not have yet.
    private bool HasUnsavedMaterial(Guid materialAssetId)
    {
        foreach (var pair in _materialInspectorPanels)
        {
            if (pair.Value.LoadedCatalogId == materialAssetId && IsMaterialDocumentModified(pair.Key, pair.Value))
            {
                return true;
            }
        }

        return false;
    }

    private void AskDiscardUnsavedChanges(string relativePath, Action discard)
    {
        _messageBoxes.Show(
            "Reload",
            $"'{Path.GetFileName(relativePath)}' has unsaved changes. Reloading discards them.",
            new[] { "Discard changes", "Cancel" },
            defaultButtonIndex: 1,
            cancelButtonIndex: 1,
            answered: index =>
            {
                if (index == 0)
                {
                    discard();
                }
            });
    }

    private bool IsSoundDocumentModified(string panelId, SoundAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Sound, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    private bool IsSpriteDocumentModified(string panelId, SpriteAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Sprite, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    private bool IsParticleDocumentModified(string panelId, ParticleAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    private bool IsAudioMixerDocumentModified(string panelId, AudioMixerPanel mixerPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.AudioMixer, panelId))
           || (mixerPanel != null && mixerPanel.IsDirty);

    private bool IsCutsceneDocumentModified(string panelId, CutsceneAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Cutscene, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    private bool IsAnimation2dDocumentModified(string panelId, Animation2dAssetInspectorPanel inspectorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Animation2d, panelId))
           || (inspectorPanel != null && inspectorPanel.IsDirty);

    private bool IsEntityDocumentModified(string panelId, EntityAssetEditorPanel entityAssetEditorPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Entity, panelId))
           || (entityAssetEditorPanel != null && entityAssetEditorPanel.IsDirty);

    private bool IsTextureDocumentModified(string panelId, TextureAssetDocumentPanel texturePanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId))
           || (texturePanel != null && texturePanel.IsDirty);

    private bool IsVisualEffectDocumentModified(string panelId, VisualEffectAssetInspectorPanel visualEffectPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, panelId))
           || (visualEffectPanel != null && visualEffectPanel.IsDirty);

    private bool IsStaticModelDocumentModified(string panelId, StaticModelAssetDocumentPanel staticModelPanel)
        => _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId))
           || (staticModelPanel != null && staticModelPanel.IsDirty);

    private string GetMaterialDocumentTitle(string panelId)
    {
        var title = _materialInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Material";
        TryGetMaterialAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsMaterialDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetSoundDocumentTitle(string panelId)
    {
        var title = _soundInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Sound";
        TryGetSoundAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsSoundDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetSpriteDocumentTitle(string panelId)
    {
        var title = _spriteInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Sprite";
        TryGetSpriteAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsSpriteDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetParticleDocumentTitle(string panelId)
    {
        var title = _particleInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Particle";
        TryGetParticleAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsParticleDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetAudioMixerDocumentTitle(string panelId)
    {
        var title = _audioMixerPanelTitles.TryGetValue(panelId, out var value) ? value : "Audio Mixer";
        TryGetAudioMixerPanel(panelId, out var mixerPanel);
        return IsAudioMixerDocumentModified(panelId, mixerPanel) ? $"{title} *" : title;
    }

    private string GetCutsceneDocumentTitle(string panelId)
    {
        var title = _cutsceneInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Cutscene";
        TryGetCutsceneAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsCutsceneDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetAnimation2dDocumentTitle(string panelId)
    {
        var title = _animation2dInspectorPanelTitles.TryGetValue(panelId, out var value) ? value : "Animation2D";
        TryGetAnimation2dAssetInspectorPanel(panelId, out var inspectorPanel);
        return IsAnimation2dDocumentModified(panelId, inspectorPanel) ? $"{title} *" : title;
    }

    private string GetEntityDocumentTitle(string panelId)
    {
        string title = GetEntityDocumentName(panelId);
        TryGetEntityAssetEditorPanel(panelId, out var entityAssetEditorPanel);
        return IsEntityDocumentModified(panelId, entityAssetEditorPanel) ? $"{title} *" : title;
    }

    /// <summary>The title of an entity document without the modified marker: the name of the loaded entity, else the
    /// title it was opened with.</summary>
    private string GetEntityDocumentName(string panelId)
    {
        string title = _entityAssetEditorPanelTitles.TryGetValue(panelId, out var value) ? value : "Entity";
        if (TryGetEntityAssetEditorPanel(panelId, out var entityAssetEditorPanel)
            && !string.IsNullOrWhiteSpace(entityAssetEditorPanel.LoadedEntity?.Name))
        {
            title = entityAssetEditorPanel.LoadedEntity.Name;
        }

        return title;
    }

    private string GetAnimationClipDocumentTitle(string panelId)
    {
        var title = _animationClipPreviewPanelTitles.TryGetValue(panelId, out var value) ? value : "Animation Clip";
        TryGetAnimationClipPreviewPanel(panelId, out var previewPanel);
        return IsAnimationClipDocumentModified(panelId, previewPanel) ? $"{title} *" : title;
    }

    private string GetTileMapDocumentTitle(string panelId)
    {
        return _tileMapEditorPanelTitles.TryGetValue(panelId, out var value) ? value : "TileMap";
    }

    private string GetContentBrowserTitle()
        => DecorateDirtyTitle(EditorHistoryContext.ContentBrowser, "Content Browser");

    private string DecorateDirtyTitle(EditorHistoryContext context, string title)
        => _editorDirtyState.IsDirty(context) ? $"{title} *" : title;

    internal static bool TryLoadUIScreenAsset(string fullPath, out UIScreenAsset screenAsset)
    {
        screenAsset = new UIScreenAsset();

        if (!File.Exists(fullPath))
        {
            Logs.WriteWarning($"'{fullPath}' does not exist.");
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["source_xaml_file"] == null)
            {
                Logs.WriteWarning($"'{fullPath}' is not a UI screen: it has no 'source_xaml_file'.");
                return false;
            }

            screenAsset.Load(document);
            screenAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(screenAsset.FileName)
                            ?? AssetCatalog.GetByFileName(screenAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                screenAsset.Name = assetInfo.Name;
                screenAsset.AssetId = assetInfo.Id;
                screenAsset.FileName = assetInfo.FileName;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"'{fullPath}' could not be loaded: {exception.Message}");
            return false;
        }
    }

    internal static bool TryLoadAnimationClipAsset(string fullPath, out AnimationClipAsset animationClipAsset)
    {
        animationClipAsset = new AnimationClipAsset();

        if (!File.Exists(fullPath))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            string missingKey = document["skeleton_asset_id"] == null ? "skeleton_asset_id"
                : document["joint_tracks"] == null ? "joint_tracks"
                : null;
            if (missingKey != null)
            {
                Logs.WriteWarning($"Animation clip '{fullPath}' cannot be opened: the key '{missingKey}' is missing.");
                return false;
            }

            animationClipAsset.Load(document);
            animationClipAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(animationClipAsset.FileName)
                            ?? AssetCatalog.GetByFileName(animationClipAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                animationClipAsset.Name = assetInfo.Name;
                animationClipAsset.AssetId = assetInfo.Id;
                animationClipAsset.FileName = assetInfo.FileName;
            }
            else
            {
                animationClipAsset.AssetId = animationClipAsset.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"Animation clip '{fullPath}' cannot be opened: {exception.Message}");
            return false;
        }
    }

    private void OnViewportSelectedEntityChanged(Entity entity)
    {
        if (_automationOptions.HasAutomation)
        {
            return;
        }

        // A choice made in the view drops the part of the entity chosen in the Inspector, unless the view still holds it first.
        if (_editorSelection.SelectedComponent is { } part && !_worldViewportPanel.IsFirstSelected(part))
        {
            _editorSelection.SetSelectedEntityAlone(entity);
            return;
        }

        _editorSelection.SetSelectedEntity(entity);
    }

    private void OnScreenSelectionChanged(DocumentNodeId? nodeId)
    {
        if (_activeScreenPreviewPanel != null)
        {
            _activeScreenPreviewPanel.SelectedNodeId = nodeId;
        }

        if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.UIScreen)
        {
            SyncGlobalSelectionFromActiveDocument();
        }
    }

    private void OnEditorSelectionChanged(Entity entity)
    {
        EditorColorPicks.CommitOpen();
        if (_isSynchronizingSelection)
        {
            return;
        }

        _isSynchronizingSelection = true;
        try
        {
            RefreshWorldSelectionViews();
            if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.World)
            {
                SyncGlobalSelectionFromActiveDocument();
            }
        }
        finally
        {
            _isSynchronizingSelection = false;
        }
    }

    private void OnEditorWorldSelectionChanged(Framework.Scene.World.World world)
    {
        EditorColorPicks.CommitOpen();
        if (_isSynchronizingSelection)
        {
            return;
        }

        _isSynchronizingSelection = true;
        try
        {
            RefreshWorldSelectionViews();
            if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.World)
            {
                SyncGlobalSelectionFromActiveDocument();
            }
        }
        finally
        {
            _isSynchronizingSelection = false;
        }
    }

    private void OnEditorComponentSelectionChanged(EntityComponent component)
    {
        EditorColorPicks.CommitOpen();
        Logs.WriteTrace($"[WorldSelection] ComponentSelectionChanged entity={DescribeEntity(component?.Owner)} component={DescribeComponent(component)}");
        RefreshWorldSelectionViews();
        if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.World)
        {
            SyncGlobalSelectionFromActiveDocument();
        }
    }

    private void OnEntityDetailsSelectedComponentChanged(EntityComponent component)
    {
        Logs.WriteTrace($"[WorldSelection] Inspector selected component={DescribeComponent(component)}");
        _editorSelection.SetSelectedComponent(component);
    }

    private void RefreshWorldHierarchyView()
    {
        // Not Update: the panel builds a changed tree once per frame, whatever the number of history commands in it.
        _entitiesPanel?.AttachCurrentWorld();
        _entitiesPanel?.SetSelectionState(_editorSelection.SelectedWorld, GetSelectedWorldEntity(), GetWorldSelectionCount());
    }

    private void RefreshWorldInspectorView()
    {
        _entityDetailsPanel?.SyncSelection(_editorSelection.SelectedWorld, GetSelectedWorldEntity(), _editorSelection.SelectedComponent);
    }

    private void RefreshWorldSelectionViews()
    {
        RefreshWorldHierarchyView();
        RefreshWorldInspectorView();

        if (!_automationOptions.HasAutomation)
        {
            _worldViewportPanel?.ShowSelection(GetSelectedWorldEntity(), _editorSelection.SelectedComponent);
        }
    }

    private Entity GetSelectedWorldEntity()
    {
        return _editorSelection.SelectedComponent?.Owner ?? _editorSelection.SelectedEntity;
    }

    private int GetWorldSelectionCount()
    {
        return _editorSelection.SelectedWorld != null || GetSelectedWorldEntity() != null ? 1 : 0;
    }

    private void SyncGlobalSelectionFromActiveDocument()
    {
        switch (_editorContext.ActiveDocument?.Kind ?? EditorDocumentKind.None)
        {
            case EditorDocumentKind.World:
                _editorContext.SetSelection(CreateWorldSelectionState());
                break;
            case EditorDocumentKind.UIScreen:
                _editorContext.SetSelection(CreateUIScreenSelectionState());
                break;
            case EditorDocumentKind.Material:
                _editorContext.SetSelection(CreateMaterialSelectionState());
                break;

            case EditorDocumentKind.Sprite:
                _editorContext.SetSelection(CreateSpriteSelectionState());
                break;

            case EditorDocumentKind.Entity:
                _editorContext.SetSelection(CreateEntitySelectionState());
                break;

            default:
                _editorContext.ClearSelection();
                break;
        }
    }

    private EditorSelectionState CreateWorldSelectionState()
    {
        if (_editorSelection.SelectedComponent != null)
        {
            return new EditorSelectionState(
                EditorSelectionKind.WorldComponent,
                _editorSelection.SelectedComponent,
                1,
                _editorSelection.SelectedComponent.GetType().Name);
        }

        if (_editorSelection.SelectedEntity != null)
        {
            int count = GetWorldSelectionCount();
            return new EditorSelectionState(
                EditorSelectionKind.WorldEntity,
                _editorSelection.SelectedEntity,
                count,
                $"{count} entit{(count == 1 ? "y" : "ies")} selected");
        }

        if (_editorSelection.SelectedWorld != null)
        {
            return new EditorSelectionState(
                EditorSelectionKind.WorldRoot,
                _editorSelection.SelectedWorld,
                1,
                string.IsNullOrWhiteSpace(_editorSelection.SelectedWorld.Name) ? "World selected" : _editorSelection.SelectedWorld.Name);
        }

        return EditorSelectionState.Empty;
    }

    private EditorSelectionState CreateUIScreenSelectionState()
    {
        int selectionCount = _screenSelection.MultiSelection.Count;
        if (selectionCount == 0 && _screenSelection.SelectedNodeId.HasValue)
        {
            selectionCount = 1;
        }

        if (selectionCount == 0)
        {
            return EditorSelectionState.Empty;
        }

        return new EditorSelectionState(
            EditorSelectionKind.UIScreenNode,
            _screenSelection.SelectedNodeId,
            selectionCount,
            $"{selectionCount} control{(selectionCount == 1 ? string.Empty : "s")} selected");
    }

    private EditorSelectionState CreateMaterialSelectionState()
    {
        var materialAsset = _activeMaterialInspectorPanel?.LoadedMaterialAsset;
        if (materialAsset == null)
        {
            return EditorSelectionState.Empty;
        }

        return new EditorSelectionState(
            EditorSelectionKind.MaterialAsset,
            materialAsset,
            1,
            $"Material {materialAsset.Name} selected");
    }

    private EditorSelectionState CreateSpriteSelectionState()
    {
        var spriteAsset = _activeSpriteInspectorPanel?.LoadedSpriteData;
        if (spriteAsset == null)
        {
            return EditorSelectionState.Empty;
        }

        return new EditorSelectionState(
            EditorSelectionKind.SpriteAsset,
            spriteAsset,
            1,
            $"Sprite {spriteAsset.Name} selected");
    }

    private EditorSelectionState CreateEntitySelectionState()
    {
        var entityAsset = _activeEntityAssetEditorPanel?.SelectedEntity ?? _activeEntityAssetEditorPanel?.LoadedEntity;
        if (entityAsset == null)
        {
            return EditorSelectionState.Empty;
        }

        if (_activeEntityAssetEditorPanel?.SelectedComponent != null)
        {
            return new EditorSelectionState(
                EditorSelectionKind.EntityAssetComponent,
                _activeEntityAssetEditorPanel.SelectedComponent,
                1,
                _activeEntityAssetEditorPanel.SelectedComponent.GetType().Name);
        }

        return new EditorSelectionState(
            EditorSelectionKind.EntityAsset,
            entityAsset,
            1,
            $"Entity {entityAsset.Name} selected");
    }

    private void OnEntityAssetInspectorSelectedComponentChanged(EntityComponent component)
    {
        _activeEntityAssetEditorPanel?.SetSelectedComponent(component);
    }

    private void OnActiveEntityAssetSelectedEntityChanged(Entity entity)
    {
        RefreshEntityAssetViews();

        if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.Entity)
        {
            SyncGlobalSelectionFromActiveDocument();
        }
    }

    private void OnActiveEntityAssetSelectedComponentChanged(EntityComponent component)
    {
        RefreshEntityAssetViews();

        if (_editorContext.ActiveDocument?.Kind == EditorDocumentKind.Entity)
        {
            SyncGlobalSelectionFromActiveDocument();
        }
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
    }

    protected override void Update(GameTime gameTime)
    {
        using var performanceFrame = EditorPerformanceProbe.BeginFrame(nameof(Update));
        if (EditorPerformanceProbe.IsEnabled)
        {
            EditorPerformanceProbe.SetContext(CreateEditorPerformanceContext());
        }

        // ADR-0091: writes the preferences once, a second after the last change; a bool test when idle.
        _editorRuntime?.Preferences?.FlushIfDue();
        // ADR-0318: the same for the inspector settings, whether an entity panel is open or not.
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(System.Environment.TickCount64);
        // ADR-0406: old plugin code can be collected only some frames after a reload; a count test when idle.
        _pluginReload?.UpdateReleaseCheck();
        _loggerEditor?.AppendPending();
        UpdatePublication();
        UpdateScriptBuild();
        UpdateMaterialGraphs(gameTime);

        using (EditorPerformanceProbe.BeginPhase("Input.CaptureAndPreview"))
        {
            PrepareAutomationWindowInputOverride(gameTime.TotalGameTime);
            _windowInputSource.CaptureFrameInput();
            PreviewUpdate?.Invoke(this, gameTime.TotalGameTime);
        }

        // ── Keyboard shortcuts ────────────────────────────────────────
        var kb = _windowInputSource.GetKeyboardState();
        bool editorShellCapturesKeyboard;
        bool editorShellBlocksViewportPointer;
        if (_isSavePending)
        {
            _isSavePending = false;
            RequestSaveProject();
        }

        switch (ReadEditorShortcut(_desktop, _worldViewportPanel?.PlayArgumentsBox, kb, _previousShortcutKeyboardState))
        {
            case EditorShortcut.Play:
                StartPlayMode();
                break;
            case EditorShortcut.StopPlay:
                StopPlayMode();
                break;
            case EditorShortcut.Undo:
                ExecuteUndo();
                break;
            case EditorShortcut.Redo:
                ExecuteRedo();
                break;
            case EditorShortcut.Duplicate:
                ExecuteDuplicate();
                break;
            case EditorShortcut.Copy:
                ExecuteCopy();
                break;
            case EditorShortcut.Cut:
                ExecuteCut();
                break;
            case EditorShortcut.Paste:
                ExecutePaste();
                break;
            case EditorShortcut.Save:
                // D18: the same save as File > Save, guards included (play mode, no project). From a text box, one update
                // later: what the field applies when it loses the focus has then reached its document.
                if (CommitFocusedTextBox(_desktop))
                {
                    _isSavePending = true;
                }
                else
                {
                    RequestSaveProject();
                }
                break;
        }

        _previousShortcutKeyboardState = kb;

        // Play smoke actions run here, at the same point in the frame as a real
        // toolbar click or F5 shortcut (before the hosted runtime update).
        if (_pendingPlaySmokeAction != null)
        {
            var pendingPlaySmokeAction = _pendingPlaySmokeAction;
            _pendingPlaySmokeAction = null;
            pendingPlaySmokeAction();
        }

        foreach (var previewPanel in _screenPreviewPanels.Values)
        {
            previewPanel.Update();
        }

        foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
        {
            animationClipPreviewPanel.IsActiveDocument = ReferenceEquals(_editorContext.ActiveDocument?.Payload, animationClipPreviewPanel);
            animationClipPreviewPanel.Update(gameTime);
        }

        _animationClipTimelinePanel?.Update();

        foreach (var visualEffectDocumentPanel in _visualEffectDocumentPanels.Values)
        {
            visualEffectDocumentPanel.Update(gameTime);
        }

        foreach (var animation2dInspectorPanel in _animation2dInspectorPanels.Values)
        {
            animation2dInspectorPanel.Update(gameTime);
        }

        foreach (var cutsceneInspectorPanel in _cutsceneInspectorPanels.Values)
        {
            cutsceneInspectorPanel.Update(gameTime);
        }

        _cutsceneTimelinePanel?.Update();

        foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
        {
            materialInspectorPanel.Update(gameTime);
        }

        foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
        {
            spriteInspectorPanel.Update(gameTime);
        }

        foreach (var tileMapEditorPanel in _tileMapEditorPanels.Values)
        {
            tileMapEditorPanel.Update(gameTime);
        }

        foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
        {
            entityAssetEditorPanel.Update(gameTime);
        }

        using (EditorPerformanceProbe.BeginPhase("ContentBrowserPanel.Update"))
        {
            _contentBrowserPanel?.Update();
        }

        using (EditorPerformanceProbe.BeginPhase("MGUI.Desktop.Update"))
        {
            LeaveNavigationToGame(
                _desktop,
                _playModeService?.IsPlaySessionActive == true,
                _worldViewportPanel?.MainView is { } mainView && _editorRuntime?.InputComponent.InputRouter?.KeyboardFocusViewId == mainView.Id);
            bool wasPickingColor = EditorColorPicks.IsOpen;
            _desktop.Update();
            // Read before Update, which may close the picker of a field gone from the screen without any click.
            bool colorPickTakesPointer = EditorColorPicks.TakesViewportPointer(wasPickingColor, _windowInputSource.GetSnapshot().MouseState);
            EditorColorPicks.Update();
            FollowPointerPress();
            editorShellCapturesKeyboard = IsEditorShellCapturingKeyboard();
            editorShellBlocksViewportPointer = colorPickTakesPointer || IsEditorShellBlockingViewportPointer(_desktop);
            if (editorShellCapturesKeyboard)
            {
                _editorRuntime?.InputComponent.InputRouter?.ClearKeyboardFocus();
            }
        }

        using (EditorPerformanceProbe.BeginPhase("ProjectLauncher.PendingAction"))
        {
            ProcessPendingProjectLauncherAction();
        }

        // ADR-0092: remote commands run here, before the runtime and the panels update, so they see the change this frame.
        _remoteControl?.Pump();

        using (EditorPerformanceProbe.BeginPhase("ShaderHotReload.Process"))
        {
            _shaderSourceHotReloadService?.ProcessPendingChanges();
        }

        using (EditorPerformanceProbe.BeginPhase("ProjectEffects.Process"))
        {
            _projectEffectService?.ProcessPendingChanges();
        }

        using (EditorPerformanceProbe.BeginPhase("EditorRuntime.UpdateHost"))
        {
            try
            {
                if (_firstWorldToOpen != null && _editorRuntime != null)
                {
                    UpdateHostWithFirstWorld(gameTime);
                }
                else
                {
                    _editorRuntime?.UpdateHost(gameTime);
                }
            }
            catch (Exception ex) when (_playModeService?.IsPlaySessionActive == true)
            {
                // Fail-stop: an unhandled gameplay exception ends the play session
                // instead of killing the editor.
                Logs.WriteError($"Play mode stopped by an unhandled gameplay exception: {ex}");
                StopPlayMode();
            }

            // The game asked for its end during this update, or while it was drawn.
            if (_playSessionController?.Host?.IsExitRequested == true)
            {
                Logs.WriteInfo("Play mode: the game asked to exit.");
                StopPlayMode();
            }
        }

        // Read on every frame while the "Audio" panel is in the dock: the backend keeps its blocks for 80 ms only, and the
        // meters integrate every block published since the previous frame. After the host update, which runs the audio service.
        if (_isAudioProfilerPresent && _audioProfilerPanel != null)
        {
            using (EditorPerformanceProbe.BeginPhase("AudioProfilerPanel.Update"))
            {
                _audioProfilerPanel.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            }
        }

        if (_isDebugToolsPresent)
        {
            _debugToolsPanel?.Update();
        }
        else
        {
            _debugToolsPanel?.Follow();
        }

        // Only the mixing document in front reads its meters: the others stay as they were.
        if (_editorContext.ActiveDocument is { Kind: EditorDocumentKind.AudioMixer, Payload: AudioMixerPanel activeAudioMixerPanel })
        {
            using (EditorPerformanceProbe.BeginPhase("AudioMixerPanel.Update"))
            {
                activeAudioMixerPanel.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("EntitiesPanel.Update"))
        {
            _entitiesPanel?.Update();
        }

        using (EditorPerformanceProbe.BeginPhase("EntityDetailsPanel.Update"))
        {
            _entityDetailsPanel?.Update();
            _entityAssetInspectorPanel?.Update();
        }

        using (EditorPerformanceProbe.BeginPhase("WorldViewportPanel.UpdateInput"))
        {
            _worldViewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
        }

        using (EditorPerformanceProbe.BeginPhase("MaterialViewportPanels.UpdateInput"))
        {
            foreach (var materialViewportPanel in _materialViewportPanels.Values)
            {
                materialViewportPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }

            foreach (var materialGraphPanel in _materialGraphPanels.Values)
            {
                materialGraphPanel.Preview?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("ParticleInspectorPanels.Update"))
        {
            foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
            {
                particleInspectorPanel.Update(gameTime);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("EntityAssetEditorPanels.UpdateInput"))
        {
            foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
            {
                entityAssetEditorPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("AssetPreviewPanels.UpdateInput"))
        {
            foreach (var assetPreviewPanel in _assetPreviewPanels.Values)
            {
                assetPreviewPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("StaticModelPanels.UpdateInput"))
        {
            foreach (var staticModelDocumentPanel in _staticModelDocumentPanels.Values)
            {
                staticModelDocumentPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("VisualEffectPanels.UpdateInput"))
        {
            foreach (var visualEffectDocumentPanel in _visualEffectDocumentPanels.Values)
            {
                visualEffectDocumentPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("AnimationClipPanels.UpdateInput"))
        {
            foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
            {
                animationClipPreviewPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("ParticlePanels.UpdateInput"))
        {
            foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
            {
                particleInspectorPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("CutscenePanels.UpdateInput"))
        {
            foreach (var cutsceneInspectorPanel in _cutsceneInspectorPanels.Values)
            {
                cutsceneInspectorPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("SpritePanels.UpdateInput"))
        {
            foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
            {
                spriteInspectorPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("TexturePanels.UpdateInput"))
        {
            foreach (var textureDocumentPanel in _textureDocumentPanels.Values)
            {
                textureDocumentPanel.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksViewportPointer);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("EditorInputProbe.Capture"))
        {
            CaptureEditorInputProbe(gameTime, kb, editorShellCapturesKeyboard);
        }

        using (EditorPerformanceProbe.BeginPhase("Automation.Run"))
        {
            RunAutomation(gameTime.TotalGameTime);
        }

        using (EditorPerformanceProbe.BeginPhase("Game.UpdateBase"))
        {
            base.Update(gameTime);
        }

        using (EditorPerformanceProbe.BeginPhase("EndUpdate"))
        {
            EndUpdate?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool IsEditorShellCapturingKeyboard()
        => _desktop?.ShouldCaptureGameplayInput() == true;

    /// <summary>
    /// While the view that shows the game has the keyboard, Tab, the arrows, Enter and the pad buttons belong to the game: they must
    /// neither move the focus of the editor, whose text boxes take the keyboard, nor press its focused button, which may be Play.
    /// </summary>
    internal static void LeaveNavigationToGame(MGDesktop desktop, bool isPlaying, bool isGameViewFocused)
    {
        bool isSuspended = isPlaying && isGameViewFocused && !desktop.ShouldCaptureGameplayInput();
        if (desktop.IsNavigationInputSuspended != isSuspended)
        {
            desktop.IsNavigationInputSuspended = isSuspended;
        }
    }

    private static bool IsEditorShellBlockingViewportPointer(MGDesktop? desktop)
        => desktop?.ActiveContextMenu != null
            || (desktop?.OverlayHost?.IsModal == true && desktop.OverlayHost.ActiveOverlay != null);

    /// <summary>
    /// Takes the focus from the text box that has it, so that the field applies the value being typed. True when one had it.
    /// </summary>
    internal static bool CommitFocusedTextBox(MGDesktop? desktop)
    {
        if (desktop?.FocusedKeyboardHandler is not MGTextBox)
        {
            return false;
        }

        desktop.ClearKeyboardFocus();
        return true;
    }

    // A text box keeps every chord but Save. With Alt the chord can be AltGr, which types.
    private static bool IsSaveTakenFromTextBox(MGDesktop desktop, KeyboardState current)
        => desktop.FocusedKeyboardHandler is MGTextBox
           && !IsEditorShellBlockingViewportPointer(desktop)
           && current.IsKeyUp(Keys.LeftAlt)
           && current.IsKeyUp(Keys.RightAlt);

    /// <summary>
    /// The one place where the editor reads its own keys. A text box, a menu or a message box keeps the keys as each
    /// shortcut states; a modal window keeps them all, whatever has the focus in it.
    /// </summary>
    internal static EditorShortcut ReadEditorShortcut(MGDesktop? desktop, MGElement? argumentsBox, KeyboardState current, KeyboardState previous)
    {
        var shortcut = EditorShortcut.None;
        if (TryGetPlayShortcut(desktop, argumentsBox, current, previous, out bool stopsPlaying))
        {
            shortcut = stopsPlaying ? EditorShortcut.StopPlay : EditorShortcut.Play;
        }
        else if (TryGetHistoryShortcut(desktop, current, previous, out bool redo))
        {
            shortcut = redo ? EditorShortcut.Redo : EditorShortcut.Undo;
        }
        else if ((current.IsKeyDown(Keys.LeftControl) || current.IsKeyDown(Keys.RightControl))
                 && desktop?.ShouldCaptureGameplayInput() != true)
        {
            shortcut = IsShortcutJustPressed(current, previous, Keys.D) ? EditorShortcut.Duplicate
                : IsShortcutJustPressed(current, previous, Keys.C) ? EditorShortcut.Copy
                : IsShortcutJustPressed(current, previous, Keys.X) ? EditorShortcut.Cut
                : IsShortcutJustPressed(current, previous, Keys.V) ? EditorShortcut.Paste
                : IsShortcutJustPressed(current, previous, Keys.S) ? EditorShortcut.Save
                : EditorShortcut.None;
        }
        else if ((current.IsKeyDown(Keys.LeftControl) || current.IsKeyDown(Keys.RightControl))
                 && IsShortcutJustPressed(current, previous, Keys.S)
                 && IsSaveTakenFromTextBox(desktop!, current))
        {
            shortcut = EditorShortcut.Save;
        }

        // Read only once a shortcut is asked: the list of the modal windows is built at each read.
        return shortcut != EditorShortcut.None && desktop?.ActiveModalWindows.Count > 0 ? EditorShortcut.None : shortcut;
    }

    /// <summary>
    /// F5, or Shift+F5 for <paramref name="stop"/>. A text box keeps the key, except the one of the launch arguments
    /// (<paramref name="argumentsBox"/>), whose text is already in the play options.
    /// </summary>
    internal static bool TryGetPlayShortcut(MGDesktop? desktop, MGElement? argumentsBox, KeyboardState current, KeyboardState previous, out bool stop)
    {
        stop = current.IsKeyDown(Keys.LeftShift) || current.IsKeyDown(Keys.RightShift);
        if (!IsShortcutJustPressed(current, previous, Keys.F5))
        {
            return false;
        }

        return desktop?.ShouldCaptureGameplayInput() != true
            || (argumentsBox != null
                && ReferenceEquals(desktop.FocusedKeyboardHandler, argumentsBox)
                && !IsEditorShellBlockingViewportPointer(desktop));
    }

    internal static bool TryGetHistoryShortcut(MGDesktop? desktop, KeyboardState current, KeyboardState previous, out bool redo)
    {
        redo = false;
        if (!current.IsKeyDown(Keys.LeftControl) && !current.IsKeyDown(Keys.RightControl))
        {
            return false;
        }

        bool pressedZ = IsShortcutJustPressed(current, previous, Keys.Z);
        if (!pressedZ && !IsShortcutJustPressed(current, previous, Keys.Y))
        {
            return false;
        }

        if (desktop?.ShouldCaptureGameplayInput() == true
            && (!desktop.IsFocusedInspectorPropertyFieldIdle || IsEditorShellBlockingViewportPointer(desktop)))
        {
            return false;
        }

        redo = !pressedZ || current.IsKeyDown(Keys.LeftShift) || current.IsKeyDown(Keys.RightShift);
        return true;
    }

    private void InitializeEditorInputProbe()
    {
        string configuredPath = Environment.GetEnvironmentVariable("CASA_EDITOR_INPUT_PROBE");
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return;
        }

        _editorInputProbePath = string.Equals(configuredPath, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(configuredPath, "true", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFullPath("editor-input-probe.txt")
                : Path.GetFullPath(configuredPath);

        string directory = Path.GetDirectoryName(_editorInputProbePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_editorInputProbePath,
            "CasaEngine Editor input probe" + Environment.NewLine +
            $"Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}" + Environment.NewLine + Environment.NewLine);
    }

    private void OnDesktopFocusedKeyboardHandlerChanged(object sender, MGUI.Shared.Helpers.EventArgs<MGElement> e)
    {
        if (string.IsNullOrWhiteSpace(_editorInputProbePath))
        {
            return;
        }

        var builder = new StringBuilder(512);
        builder.AppendLine($"[InputFocus] frame={_editorInputProbeFrameIndex} previous={DescribeMguiKeyboardFocus(e.PreviousValue)}");
        builder.AppendLine($"[InputFocus] frame={_editorInputProbeFrameIndex} current={DescribeMguiKeyboardFocus(e.NewValue)}");
        builder.AppendLine();
        File.AppendAllText(_editorInputProbePath, builder.ToString());
    }

    private void CaptureEditorInputProbe(GameTime gameTime, KeyboardState editorKeyboardState, bool editorShellCapturesKeyboard)
    {
        if (string.IsNullOrWhiteSpace(_editorInputProbePath))
        {
            return;
        }

        _editorInputProbeFrameIndex++;

        KeyboardState rawKeyboardState = _windowInputSource.GetKeyboardState();
        KeyboardState desktopKeyboardState = _desktop?.InputTracker.Keyboard.CurrentState ?? new KeyboardState();
        MouseState rawMouseState = _windowInputSource.GetMouseState();
        MouseState desktopMouseState = _desktop?.InputTracker.Mouse.CurrentState ?? new MouseState();
        var inputComponent = _editorRuntime?.InputComponent;
        var inputRouter = inputComponent?.InputRouter;
        ViewInputContext viewContext = inputComponent?.CurrentViewInputContext ?? ViewInputContext.Empty;
        string focusedKeyboardHandler = DescribeMguiKeyboardFocus(_desktop?.FocusedKeyboardHandler);

        string signature = string.Create(CultureInfo.InvariantCulture,
            $"raw={FormatPressedKeys(rawKeyboardState)};desktop={FormatPressedKeys(desktopKeyboardState)};focus={focusedKeyboardHandler};shell={editorShellCapturesKeyboard};router={inputRouter?.KeyboardFocusViewId};target={inputRouter?.CurrentTargetViewId};reason={inputRouter?.CurrentRoutingState.Reason};view={viewContext.ViewId};viewkeys={FormatPressedKeys(viewContext.KeyboardState)}");
        if (string.Equals(signature, _lastEditorInputProbeSignature, StringComparison.Ordinal)
            && _editorInputProbeFrameIndex % 30 != 0)
        {
            return;
        }

        _lastEditorInputProbeSignature = signature;

        var builder = new StringBuilder();
        builder.AppendLine($"[Input] frame={_editorInputProbeFrameIndex} gameTime={gameTime.TotalGameTime:c} active={IsActive} shellCapturesKeyboard={editorShellCapturesKeyboard} desktopCapturesGameplay={_desktop?.ShouldCaptureGameplayInput()}");
        builder.AppendLine($"  raw: keys={FormatPressedKeys(rawKeyboardState)} mouse=({rawMouseState.X},{rawMouseState.Y}) left={rawMouseState.LeftButton} wheel={rawMouseState.ScrollWheelValue}");
        builder.AppendLine($"  editorShortcutSnapshot: keys={FormatPressedKeys(editorKeyboardState)}");
        builder.AppendLine($"  mgui: keys={FormatPressedKeys(desktopKeyboardState)} mouse=({desktopMouseState.X},{desktopMouseState.Y}) left={desktopMouseState.LeftButton} wheel={desktopMouseState.ScrollWheelValue} focus={focusedKeyboardHandler}");
        if (inputRouter == null)
        {
            builder.AppendLine("  router: <null>");
        }
        else
        {
            builder.AppendLine($"  router: target={inputRouter.CurrentTargetViewId} pointer={inputRouter.CurrentPointerViewId} keyboardFocus={inputRouter.KeyboardFocusViewId} modal={inputRouter.ModalViewId} uiCapture={inputRouter.UIPointerCaptureViewId} capture={inputRouter.GetCapturedViewId()} reason={inputRouter.CurrentRoutingState.Reason}");
        }

        builder.AppendLine($"  viewContext: view={viewContext.ViewId} frame={viewContext.FrameId} fallback={viewContext.IsFallback} reason={viewContext.RoutingState.Reason} keys={FormatPressedKeys(viewContext.KeyboardState)} mouse=({viewContext.MouseState.X},{viewContext.MouseState.Y}) local={viewContext.LocalPosition} screen={viewContext.ScreenPosition} bounds={viewContext.ScreenBounds}");
        builder.AppendLine($"  selection: entity={DescribeEntity(_editorSelection.SelectedEntity)} component={DescribeComponent(_editorSelection.SelectedComponent)}");
        builder.AppendLine();

        File.AppendAllText(_editorInputProbePath, builder.ToString());
    }

    private static string FormatPressedKeys(KeyboardState state)
    {
        Keys[] keys = state.GetPressedKeys();
        if (keys.Length == 0)
        {
            return "<none>";
        }

        var builder = new StringBuilder();
        for (int i = 0; i < keys.Length; i++)
        {
            if (i > 0)
            {
                builder.Append('+');
            }

            builder.Append(keys[i]);
        }

        return builder.ToString();
    }

    private static string DescribeMguiKeyboardFocus(MGElement focusedElement)
    {
        if (focusedElement == null)
        {
            return "<none>";
        }

        bool canReceiveKeyboardInput = focusedElement is IKeyboardHandlerHost keyboardHandlerHost
            && keyboardHandlerHost.CanReceiveKeyboardInput();
        string stableId;
        try
        {
            stableId = UIToolingService.GetStableDiagnosticId(focusedElement);
        }
        catch
        {
            stableId = "<detached>";
        }

        return $"{focusedElement.GetType().Name}#{focusedElement.UniqueId} type={focusedElement.ElementType} name={focusedElement.Name ?? "<none>"} canHandle={focusedElement.CanHandleKeyboardInput} canReceive={canReceiveKeyboardInput} enabled={focusedElement.DerivedIsEnabled} visible={focusedElement.Visibility} path={stableId}";
    }

    private string CreateEditorPerformanceContext()
    {
        var router = _editorRuntime?.InputComponent.InputRouter;
        var routingState = router?.CurrentRoutingState ?? InputRoutingState.Empty;
        var contentBrowserContext = _contentBrowserPanel?.GetPerformanceDiagnosticContext() ?? "cbView=None cbItems=0 cbTreeFolders=0 cbSearchLength=0 cbThumbs=0";
        return $"selection={DescribeEntity(_editorSelection.SelectedEntity)}/{DescribeComponent(_editorSelection.SelectedComponent)} focus={DescribeMguiKeyboardFocus(_desktop?.FocusedKeyboardHandler)} route={routingState.Reason} target={routingState.TargetViewId} keyboardFocus={router?.KeyboardFocusViewId ?? ViewId.Empty} bottomPanel={GetActiveBottomToolPanelId()} {contentBrowserContext}";
    }

    private void OnAutomationWorldLoaded(object sender, EventArgs e)
    {
        _automationWorldLoaded = true;
    }

    // ── Play mode smoke automation (--play-smoke) ─────────────────────
    // Drives a full play session on the loaded world and records PASS/FAIL
    // checks in the diagnostics dump: start, world swap, pause, resume,
    // stop, and exact restoration of the edit world.

    private bool _automationPlaySmokeCompleted;
    private TimeSpan _automationPlaySmokeCompletedAt;
    private int _automationPlaySmokePhase;
    private TimeSpan _automationPlaySmokePhaseAt;
    private Action _pendingPlaySmokeAction;
    private CasaEngine.Framework.Scene.World.World _automationPlaySmokeEditWorld;
    private int _automationPlaySmokeEditEntityCount;
    private readonly List<string> _automationPlaySmokeResults = new();

    // A requested automation step was not done. Never reset: a project opened during the run does not undo the failure.
    private bool _automationStepFailed;
    private GameInstance _automationPlaySmokeInstance;
    private CasaEngine.Framework.Scene.World.World _automationPlaySmokePlayedWorld;

    private void ProcessAutomationPlaySmoke(TimeSpan totalGameTime)
    {
        var gameManager = _editorRuntime?.GameManager;
        if (gameManager?.CurrentWorld == null)
        {
            return;
        }

        if (_automationPlaySmokePhaseAt == TimeSpan.Zero)
        {
            // First tick: start the clock so phase 0 waits for a fully drawn editor.
            _automationPlaySmokePhaseAt = totalGameTime;
            return;
        }

        TimeSpan phaseElapsed = totalGameTime - _automationPlaySmokePhaseAt;

        switch (_automationPlaySmokePhase)
        {
            case 0:
            {
                if (phaseElapsed < TimeSpan.FromSeconds(2))
                {
                    return;
                }

                if (!TryApplyAutomationStepsBeforePlaySmoke(totalGameTime))
                {
                    return;
                }

                if (_automationOptions.UnknownPlaySmokeMode != null)
                {
                    RecordPlaySmokeCheck($"--play-smoke-mode takes open-world or full-game, not '{_automationOptions.UnknownPlaySmokeMode}'", false);
                    CompletePlaySmoke(totalGameTime);
                    return;
                }

                _automationPlaySmokeEditWorld = gameManager.CurrentWorld;
                _automationPlaySmokeEditEntityCount = gameManager.CurrentWorld.Entities.Count;
                RecordPlaySmoke($"baseline: world='{_automationPlaySmokeEditWorld.Name}' entities={_automationPlaySmokeEditEntityCount} camera={_worldViewportPanel?.DescribeViewCameraForAutomation()}");
                RecordPlaySmoke($"baseline scripts: {EditorScriptAssemblyService.LoadedSourcePath ?? "<none>"}");
                CaptureAutomationScreenshot("1-edit");
                _pendingPlaySmokeAction = () => StartPlayMode(new EditorPlayOptions { Mode = _automationOptions.PlaySmokeMode });
                AdvancePlaySmokePhase(1, totalGameTime);
                return;
            }

            case 1:
            {
                var currentWorld = gameManager.CurrentWorld;
                bool playing = _playModeService?.State == EditorPlayModeState.Playing;
                bool worldSwapped = !ReferenceEquals(currentWorld, _automationPlaySmokeEditWorld);

                // An empty edit world stays empty in play; only require materialization
                // when the source world actually had entities.
                bool materialized = currentWorld != null
                    && (_automationPlaySmokeEditEntityCount == 0 || currentWorld.Entities.Count > 0);

                if (playing && worldSwapped && materialized && phaseElapsed > TimeSpan.FromSeconds(1.5))
                {
                    // A script rebuild reloads the edit world before the session starts:
                    // the restore expectation is the world the session actually set aside.
                    var heldEditWorld = _playSessionController?.HeldEditWorld;
                    if (heldEditWorld != null && !ReferenceEquals(heldEditWorld, _automationPlaySmokeEditWorld))
                    {
                        RecordPlaySmoke("note: edit world reloaded by the script rebuild; restore expectations rebased");
                        _automationPlaySmokeEditWorld = heldEditWorld;
                        _automationPlaySmokeEditEntityCount = heldEditWorld.Entities.Count;
                    }

                    RecordPlaySmokeCheck("play session started", playing);
                    RecordPlaySmokeCheck("world swapped to play copy", worldSwapped);
                    RecordPlaySmokeCheck("play world materialized", materialized);
                    if (_automationOptions.PlaySmokeMode == GameStartMode.FullGame)
                    {
                        RecordFullGameSmokeStart(currentWorld);
                    }
                    else
                    {
                        RecordPlaySmokeCheck("policy is EditorSimulation", ReferenceEquals(_editorRuntime.ExecutionPolicy, GameplayExecutionPolicies.EditorSimulation));
                    }

                    RecordPlaySmokeCheck("viewport in play mode", _worldViewportPanel?.IsPlayModeActive == true);
                    RecordPlaySmoke($"play: entities={currentWorld.Entities.Count} camera={_worldViewportPanel?.DescribeViewCameraForAutomation()}");
                    RecordPlaySmoke($"play scripts: {EditorScriptAssemblyService.LoadedSourcePath ?? "<none>"}");
                    RecordPlaySmoke($"play world proxy: {currentWorld.GameplayProxy?.GetType().Name ?? "<none>"}");
                    CaptureAutomationScreenshot("2-play");
                    _pendingPlaySmokeAction = TogglePlayModePause;
                    AdvancePlaySmokePhase(2, totalGameTime);
                }
                else if (phaseElapsed > TimeSpan.FromSeconds(15) && !ScriptBuilds.IsPlayPending)
                {
                    RecordPlaySmoke($"FAIL - play never reached running state (state={_playModeService?.State} swapped={worldSwapped} entities={currentWorld?.Entities.Count ?? -1})");
                    StopPlayMode();
                    CompletePlaySmoke(totalGameTime);
                }

                return;
            }

            case 2:
            {
                if (phaseElapsed < TimeSpan.FromSeconds(0.5))
                {
                    return;
                }

                RecordPlaySmokeCheck("paused state reached", _playModeService?.State == EditorPlayModeState.Paused);
                RecordPlaySmokeCheck("simulation clock paused", _editorRuntime.SimulationClock.IsPaused);
                _pendingPlaySmokeAction = TogglePlayModePause;
                AdvancePlaySmokePhase(3, totalGameTime);
                return;
            }

            case 3:
            {
                if (phaseElapsed < TimeSpan.FromSeconds(0.5))
                {
                    return;
                }

                RecordPlaySmokeCheck("resumed state reached", _playModeService?.State == EditorPlayModeState.Playing);
                RecordPlaySmokeCheck("simulation clock running on resume", !_editorRuntime.SimulationClock.IsPaused);
                _pendingPlaySmokeAction = StopPlayMode;
                AdvancePlaySmokePhase(4, totalGameTime);
                return;
            }

            case 4:
            {
                if (phaseElapsed < TimeSpan.FromSeconds(0.5))
                {
                    return;
                }

                var currentWorld = gameManager.CurrentWorld;
                RecordPlaySmokeCheck("editing state after stop", _playModeService?.State == EditorPlayModeState.Editing);
                RecordPlaySmokeCheck("edit world restored (same instance)", ReferenceEquals(currentWorld, _automationPlaySmokeEditWorld));
                RecordPlaySmokeCheck("edit entities intact", currentWorld != null && currentWorld.Entities.Count == _automationPlaySmokeEditEntityCount);
                RecordPlaySmokeCheck("policy back to EditorPreview", ReferenceEquals(_editorRuntime.ExecutionPolicy, GameplayExecutionPolicies.EditorPreview));
                RecordPlaySmokeCheck("timescale restored after stop", gameManager.TimeScale == 1f);
                RecordPlaySmokeCheck("viewport left play mode", _worldViewportPanel?.IsPlayModeActive != true);
                if (_automationOptions.PlaySmokeMode == GameStartMode.FullGame)
                {
                    RecordFullGameSmokeStop(currentWorld);
                }

                RecordPlaySmoke($"restored: camera={_worldViewportPanel?.DescribeViewCameraForAutomation()}");
                CaptureAutomationScreenshot("3-restored");
                CompletePlaySmoke(totalGameTime);
                return;
            }
        }
    }

    private void RecordFullGameSmokeStart(CasaEngine.Framework.Scene.World.World playedWorld)
    {
        _automationPlaySmokePlayedWorld = playedWorld;
        _automationPlaySmokeInstance = _editorRuntime.GameInstance;

        string expectedInstance = GameSettings.ProjectSettings.GameInstanceClass;
        RecordPlaySmokeCheck("policy is EditorFullGame", ReferenceEquals(_editorRuntime.ExecutionPolicy, GameplayExecutionPolicies.EditorFullGame));
        RecordPlaySmokeCheck(
            string.IsNullOrWhiteSpace(expectedInstance) ? "no game instance, as the project asks" : $"game instance '{expectedInstance}' started",
            string.IsNullOrWhiteSpace(expectedInstance)
                ? _automationPlaySmokeInstance == null
                : _automationPlaySmokeInstance?.GetType().FullName == expectedInstance);
        RecordPlaySmoke($"full game: world='{playedWorld.Name}' file='{playedWorld.FileName}' first='{GameSettings.ProjectSettings.FirstWorldLoaded}'");
        if (_automationPlaySmokeInstance == null)
        {
            RecordPlaySmokeCheck("first world is the one of the project",
                string.Equals(playedWorld.FileName, GameSettings.ProjectSettings.FirstWorldLoaded, StringComparison.OrdinalIgnoreCase));
        }

        RecordPlaySmokeCheck("view shows the world of the game", ReferenceEquals(_worldViewportPanel?.MainView?.World, playedWorld));
    }

    private void RecordFullGameSmokeStop(CasaEngine.Framework.Scene.World.World restoredWorld)
    {
        RecordPlaySmokeCheck("world of the game cleared", _automationPlaySmokePlayedWorld is { Entities.Count: 0 });
        RecordPlaySmokeCheck("game instance ended", _editorRuntime.GameInstance == null && _editorRuntime.Host == null);
        RecordPlaySmokeCheck("edit world awake", restoredWorld is { IsAsleep: false });
        RecordPlaySmokeCheck("view shows the edit world", ReferenceEquals(_worldViewportPanel?.MainView?.World, restoredWorld));
        _automationPlaySmokePlayedWorld = null;
        _automationPlaySmokeInstance = null;
    }

    private void AdvancePlaySmokePhase(int phase, TimeSpan totalGameTime)
    {
        _automationPlaySmokePhase = phase;
        _automationPlaySmokePhaseAt = totalGameTime;
    }

    private void CompletePlaySmoke(TimeSpan totalGameTime)
    {
        _automationPlaySmokeCompleted = true;
        _automationPlaySmokeCompletedAt = totalGameTime;
    }

    private void RecordPlaySmoke(string message)
    {
        _automationPlaySmokeResults.Add(message);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"[PlaySmoke] {message}");
    }

    private void RecordPlaySmokeCheck(string description, bool passed)
    {
        RecordPlaySmoke($"{(passed ? "PASS" : "FAIL")} - {description}");
    }

    private void CaptureAutomationScreenshot(string suffix)
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.ScreenshotOutputPath))
        {
            return;
        }

        try
        {
            string basePath = Path.GetFullPath(_automationOptions.ScreenshotOutputPath);
            string directory = Path.GetDirectoryName(basePath) ?? ".";
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(basePath)}-{suffix}.png");

            // FileMode.Create truncates: File.OpenWrite left the end of a larger previous image in the file.
            SaveDesktopAsPng(path, FileMode.Create, out _, out _);
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"[Automation] Screenshot saved to '{path}'");
        }
        catch (Exception ex)
        {
            ReportAutomationFailure($"[Automation] Screenshot capture failed: {ex.Message}");
        }
    }

    private void RunAutomation(TimeSpan totalGameTime)
    {
        if (!_automationOptions.HasAutomation || _automationDiagnosticsCaptured)
        {
            return;
        }

        //  A world that never loads, or a step that never completes, would otherwise keep the editor waiting forever.
        _automationStartedAt ??= totalGameTime;
        if (totalGameTime - _automationStartedAt.Value > TimeSpan.FromSeconds(_automationOptions.AutomationTimeoutSeconds))
        {
            StopTimedOutAutomation();
            return;
        }

        if (!_automationWorldLoaded)
        {
            return;
        }

        if (_automationOptions.PublishGameFolder != null)
        {
            // Self-contained too: the publication of File > Publish Game, without the folder question.
            ProcessAutomationPublication(totalGameTime);
            return;
        }

        if (_automationOptions.PlaySmoke)
        {
            // Self-contained scenario: it never depends on the selection/panel stages
            // of the generic pipeline, which assume a stable editable world.
            if (!_automationPlaySmokeCompleted)
            {
                ProcessAutomationPlaySmoke(totalGameTime);
                return;
            }

            if (totalGameTime - _automationPlaySmokeCompletedAt < TimeSpan.FromSeconds(_automationOptions.CaptureDelaySeconds))
            {
                return;
            }

            CaptureAutomationDiagnostics();
            _automationDiagnosticsCaptured = true;

            if (_automationOptions.ExitAfterCapture)
            {
                ExitAutomation();
            }

            return;
        }

        TryApplyAutomationParticleAssetCreate(totalGameTime);
        TryApplyAutomationAssetOpen(totalGameTime);
        TryApplyAutomationCutscenePreviewSound(totalGameTime);
        TryApplyAutomationAnimationClipBlend();
        TryApplyAutomationCutscenePreviewPlay(totalGameTime);
        TryApplyAutomationCutsceneEdits(totalGameTime);
        TryApplyAutomationCutscenePreviewTransport(totalGameTime);

        if (!_automationSelectionApplied || !IsAutomationSelectionActive())
        {
            if (_automationAssetOpened && _automationSelectionApplied)
            {
                _automationSelectionReappliedAfterAssetOpen = true;
            }

            if (TryApplyAutomationSelection())
            {
                _automationSelectionApplied = true;
                _automationSelectionAppliedAt = totalGameTime;
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ActivatePanelId)
            && !_automationPanelActivationApplied)
        {
            if (TryApplyAutomationDockPanelActivation(totalGameTime))
            {
                _automationPanelActivationApplied = true;
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.LogsFilter)
            && !_automationLogsFilterApplied)
        {
            ApplyAutomationLogsFilter(totalGameTime);
            _automationLogsFilterApplied = true;
            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ContentBrowserFolderPath)
            && !_automationContentFolderSelectionAttempted)
        {
            if (TryApplyAutomationContentFolderSelection(totalGameTime))
            {
                _automationContentFolderSelectionAttempted = true;
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ContentBrowserScrollTarget)
            && !_automationContentScrollAttempted)
        {
            if (TryApplyAutomationContentBrowserScroll(totalGameTime))
            {
                _automationContentScrollAttempted = true;
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.DockResizeTarget)
            && !_automationDockResizeCompleted)
        {
            if (TryApplyAutomationDockResize(totalGameTime))
            {
                _automationDockResizeCompleted = true;
                _automationDockResizeCompletedAt = totalGameTime;
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.DockInputDragTarget)
            && !_automationDockInputDragCompleted)
        {
            if (TryFinalizeAutomationDockInputDrag(totalGameTime))
            {
                _automationDockInputDragCompleted = true;
                _automationDockInputDragCompletedAt = totalGameTime;
            }

            return;
        }

        TryApplyAutomationParticleDrop(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.DropParticleAssetPath)
            && !_automationParticleDropAttempted)
        {
            return;
        }

        TryApplyAutomationParticleEdit(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyKey)
            && !_automationParticleEditAttempted)
        {
            return;
        }

        TryApplyAutomationParticleUndoRedo(totalGameTime);
        if (_automationOptions.ParticleUndoRedoSmoke && !_automationParticleUndoRedoAttempted)
        {
            return;
        }

        TryApplyAutomationDocumentUndoSmoke(totalGameTime);
        if (_automationOptions.DocumentUndoSmoke && !_automationDocumentUndoAttempted)
        {
            return;
        }

        TryApplyAutomationMaterialEdit(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.SetMaterialPropertyKey)
            && !_automationMaterialEditAttempted)
        {
            return;
        }

        TryApplyAutomationTextureEdit(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.SetTextureSamplerKey)
            && !_automationTextureEditAttempted)
        {
            return;
        }

        TryApplyAutomationStaticModelEdit(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.SetStaticModelMaterialMeshIndex)
            && !_automationStaticModelEditAttempted)
        {
            return;
        }

        TryApplyAutomationScreenEdit(totalGameTime);
        if (!string.IsNullOrWhiteSpace(_automationOptions.SetScreenPropertyNodeName)
            && !_automationScreenEditAttempted)
        {
            return;
        }

        TryApplyAutomationSaveProject(totalGameTime);
        if (_automationOptions.SaveProject && !_automationSaveProjectLogged)
        {
            return;
        }

        TimeSpan readyAt = _automationSelectionAppliedAt;
        if (_automationAssetOpened && _automationAssetOpenedAt > readyAt)
        {
            readyAt = _automationAssetOpenedAt;
        }

        if (_automationPanelActivationApplied && _automationPanelActivatedAt > readyAt)
        {
            readyAt = _automationPanelActivatedAt;
        }

        if (_automationLogsFilterApplied && _automationLogsFilterAppliedAt > readyAt)
        {
            readyAt = _automationLogsFilterAppliedAt;
        }

        if (_automationContentFolderSelectionApplied && _automationContentFolderSelectionAppliedAt > readyAt)
        {
            readyAt = _automationContentFolderSelectionAppliedAt;
        }

        if (_automationContentScrollApplied && _automationContentScrollAppliedAt > readyAt)
        {
            readyAt = _automationContentScrollAppliedAt;
        }

        if (_automationDockResizeCompleted && _automationDockResizeCompletedAt > readyAt)
        {
            readyAt = _automationDockResizeCompletedAt;
        }

        if (_automationDockInputDragCompleted && _automationDockInputDragCompletedAt > readyAt)
        {
            readyAt = _automationDockInputDragCompletedAt;
        }

        if (_automationMaterialEdited && _automationMaterialEditedAt > readyAt)
        {
            readyAt = _automationMaterialEditedAt;
        }

        if (_automationTextureEdited && _automationTextureEditedAt > readyAt)
        {
            readyAt = _automationTextureEditedAt;
        }

        if (_automationStaticModelEdited && _automationStaticModelEditedAt > readyAt)
        {
            readyAt = _automationStaticModelEditedAt;
        }

        if (_automationScreenEdited && _automationScreenEditedAt > readyAt)
        {
            readyAt = _automationScreenEditedAt;
        }

        if (_automationSaveProjectLogged && _automationSaveProjectLoggedAt > readyAt)
        {
            readyAt = _automationSaveProjectLoggedAt;
        }

        if (_automationParticleEdited && _automationParticleEditedAt > readyAt)
        {
            readyAt = _automationParticleEditedAt;
        }

        if (_automationParticleUndoRedoAttempted && _automationParticleUndoRedoAt > readyAt)
        {
            readyAt = _automationParticleUndoRedoAt;
        }

        if (_automationDocumentUndoAttempted && _automationDocumentUndoAt > readyAt)
        {
            readyAt = _automationDocumentUndoAt;
        }

        if (_automationParticleDropped && _automationParticleDroppedAt > readyAt)
        {
            readyAt = _automationParticleDroppedAt;
        }

        if (_automationPlaySmokeCompleted && _automationPlaySmokeCompletedAt > readyAt)
        {
            readyAt = _automationPlaySmokeCompletedAt;
        }

        if (IsAutomationCutsceneSoundPending())
        {
            return;
        }

        if (_automationOptions.CutscenePreviewPlay)
        {
            if (!_automationCutscenePlayStarted)
            {
                return;
            }

            if (_automationCutscenePlayStartedAt > readyAt)
            {
                readyAt = _automationCutscenePlayStartedAt;
            }
        }

        if (IsAutomationCutsceneEditRequested())
        {
            if (!IsAutomationCutsceneEditCompleted() || !IsAutomationCutsceneEditSettled())
            {
                return;
            }

            if (_automationCutsceneEditedAt > readyAt)
            {
                readyAt = _automationCutsceneEditedAt;
            }
        }

        if (IsAutomationCutscenePreviewTransportRequested())
        {
            if (!IsAutomationCutscenePreviewTransportCompleted())
            {
                return;
            }

            if (_automationCutsceneTransportAt > readyAt)
            {
                readyAt = _automationCutsceneTransportAt;
            }
        }

        if (totalGameTime - readyAt < TimeSpan.FromSeconds(_automationOptions.CaptureDelaySeconds))
        {
            return;
        }

        // The play smoke takes its own screenshots at each of its steps; any other run gets one of the editor as
        // the automation left it (an opened asset's panel, for example).
        if (!_automationOptions.PlaySmoke)
        {
            CaptureAutomationScreenshot("final");
        }

        CaptureAutomationDiagnostics();
        RestoreAutomationEditedFilesIfNeeded();
        DeleteAutomationCreatedParticleAssetIfNeeded();
        _automationDiagnosticsCaptured = true;

        if (_automationOptions.ExitAfterCapture)
        {
            ExitAutomation();
        }
    }

    private int ComputeAutomationExitCode()
        => EditorAutomationOutcome.ComputeExitCode(_automationStepFailed, _automationPlaySmokeResults, _automationTimedOut);

    /// <summary>
    /// Writes the line of an automation step. A step that was asked and not done is remembered for the exit code, whatever the
    /// diagnostics buffer still holds at the end of the run.
    /// </summary>
    private void ReportAutomationStep(bool succeeded, string message)
    {
        _automationStepFailed |= !succeeded;
        EditorDiagnosticsBuffer.Append(succeeded ? LogVerbosity.Info : LogVerbosity.Warning, message);
    }

    private void ReportAutomationFailure(string message) => ReportAutomationStep(false, message);

    // An automation run that was asked something the editor cannot read has not done it, hence the exit code 1.
    private void ReportStartOptionErrors()
    {
        bool fails = EditorAutomationOutcome.StartFailed(_automationOptions);
        foreach (var error in _automationOptions.Errors)
        {
            Logs.WriteWarning(error);
            if (fails)
            {
                ReportAutomationFailure($"[Automation] {error}");
            }
        }
    }

    /// <summary>
    /// The steps the options of the run ask for. A step is done once it was applied, or refused and then already reported.
    /// </summary>
    private IEnumerable<(string Option, bool Done)> EnumerateAutomationSteps()
    {
        var options = _automationOptions;
        if (!string.IsNullOrWhiteSpace(options.EntityName)) yield return ("--entity", _automationSelectionApplied);
        if (options.HasEntityIndex) yield return ("--entity-index", _automationSelectionApplied);
        if (!string.IsNullOrWhiteSpace(options.ComponentName)) yield return ("--component", _automationSelectionApplied);
        if (!string.IsNullOrWhiteSpace(options.OpenAssetPath)) yield return ("--open-asset", _automationAssetOpened);
        if (!string.IsNullOrWhiteSpace(options.ActivatePanelId)) yield return ("--activate-panel", _automationPanelActivationApplied);
        if (!string.IsNullOrWhiteSpace(options.LogsFilter)) yield return ("--logs-filter", _automationLogsFilterApplied);
        if (!string.IsNullOrWhiteSpace(options.ContentBrowserFolderPath)) yield return ("--content-folder", _automationContentFolderSelectionAttempted);
        if (!string.IsNullOrWhiteSpace(options.ContentBrowserScrollTarget)) yield return ("--content-scroll", _automationContentScrollAttempted);
        if (!string.IsNullOrWhiteSpace(options.DockResizeTarget)) yield return ("--dock-resize", _automationDockResizeCompleted);
        if (!string.IsNullOrWhiteSpace(options.DockInputDragTarget)) yield return ("--dock-input-drag", _automationDockInputDragCompleted);
        if (!string.IsNullOrWhiteSpace(options.CreateParticleAssetFolder)) yield return ("--create-particle-asset", _automationParticleCreateAttempted);
        if (!string.IsNullOrWhiteSpace(options.DropParticleAssetPath)) yield return ("--drop-particle-asset", _automationParticleDropAttempted);
        if (!string.IsNullOrWhiteSpace(options.SetParticlePropertyKey)) yield return ("--set-particle-property", _automationParticleEditAttempted);
        if (options.ParticleUndoRedoSmoke) yield return ("--particle-undo-redo-smoke", _automationParticleUndoRedoAttempted);
        if (options.DocumentUndoSmoke) yield return ("--document-undo-smoke", _automationDocumentUndoAttempted);
        if (!string.IsNullOrWhiteSpace(options.SetMaterialPropertyKey)) yield return ("--set-material-property", _automationMaterialEditAttempted);
        if (!string.IsNullOrWhiteSpace(options.SetTextureSamplerKey)) yield return ("--set-texture-sampler", _automationTextureEditAttempted);
        if (!string.IsNullOrWhiteSpace(options.SetStaticModelMaterialMeshIndex)) yield return ("--set-static-model-material", _automationStaticModelEditAttempted);
        if (!string.IsNullOrWhiteSpace(options.SetScreenPropertyNodeName)) yield return ("--set-screen-property", _automationScreenEditAttempted);
        if (options.SaveProject) yield return ("--save-project", _automationSaveProjectLogged);
        if (options.CutscenePreviewSound) yield return ("--cutscene-preview-sound", _automationCutsceneSoundDone);
        if (options.AnimationClipBlend) yield return ("--animation-clip-blend", _automationAnimationClipBlendDone);
        if (options.CutscenePreviewPlay) yield return ("--cutscene-preview-play", _automationCutscenePlayStarted);
        if (IsAutomationCutsceneEditRequested()) yield return ("cutscene edit options", IsAutomationCutsceneEditCompleted() && IsAutomationCutsceneEditSettled());
        if (IsAutomationCutscenePreviewTransportRequested()) yield return ("cutscene preview transport options", IsAutomationCutscenePreviewTransportCompleted());
        if (options.PlaySmoke) yield return ("--play-smoke", _automationPlaySmokeCompleted);
    }

    /// <summary>
    /// Names each step still not done when the run times out. Before the world is loaded no step was tried, so none is known
    /// to be missing.
    /// </summary>
    private void ReportAutomationStepsNotDone()
    {
        if (!_automationWorldLoaded)
        {
            return;
        }

        foreach (var (option, done) in EnumerateAutomationSteps())
        {
            if (!done)
            {
                ReportAutomationFailure($"[Automation] Not done: {option} (timed out).");
            }
        }
    }

    /// <summary>
    /// The play smoke runs alone: the selection, the panel and the logs filter are applied before Play, every other step is
    /// refused by name. False when a step needs another frame.
    /// </summary>
    private bool TryApplyAutomationStepsBeforePlaySmoke(TimeSpan totalGameTime)
    {
        bool selectionRequested = !string.IsNullOrWhiteSpace(_automationOptions.EntityName)
            || _automationOptions.HasEntityIndex
            || !string.IsNullOrWhiteSpace(_automationOptions.ComponentName);
        if (selectionRequested && !_automationSelectionApplied)
        {
            if (TryApplyAutomationSelection())
            {
                _automationSelectionApplied = true;
            }
            else
            {
                ReportAutomationFailure($"[Automation] Not done: the selection asked before the play smoke (entity='{_automationOptions.EntityName ?? "<first>"}' index={_automationOptions.EntityIndex}).");
            }
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ActivatePanelId) && !_automationPanelActivationApplied)
        {
            if (!TryApplyAutomationDockPanelActivation(totalGameTime))
            {
                return false;
            }

            _automationPanelActivationApplied = true;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.LogsFilter) && !_automationLogsFilterApplied)
        {
            ApplyAutomationLogsFilter(totalGameTime);
            _automationLogsFilterApplied = true;
        }

        foreach (var (option, _) in EnumerateAutomationSteps())
        {
            if (option is not ("--entity" or "--entity-index" or "--component" or "--activate-panel" or "--logs-filter" or "--play-smoke"))
            {
                ReportAutomationFailure($"[Automation] '{option}' cannot be used with --play-smoke: the step is not done.");
            }
        }

        return true;
    }

    /// <summary>Ends an automation run with the exit code of its outcome (<see cref="EditorAutomationOutcome"/>).</summary>
    private void ExitAutomation()
    {
        Environment.ExitCode = ComputeAutomationExitCode();
        Exit();
    }

    private void StopTimedOutAutomation()
    {
        _automationTimedOut = true;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Error,
            $"[Automation] Timed out after {_automationOptions.AutomationTimeoutSeconds:0.#} s (world loaded: {_automationWorldLoaded}, asset opened: {_automationAssetOpened}).");
        ReportAutomationStepsNotDone();
        CaptureAutomationDiagnostics();
        RestoreAutomationEditedFilesIfNeeded();
        DeleteAutomationCreatedParticleAssetIfNeeded();
        _automationDiagnosticsCaptured = true;

        if (_automationOptions.ExitAfterCapture)
        {
            ExitAutomation();
        }
    }

    private bool IsAutomationSelectionActive()
    {
        var world = _editorRuntime?.GameManager.CurrentWorld;
        if (world == null)
        {
            return false;
        }

        var desiredEntity = FindAutomationEntity(world);
        if (!ReferenceEquals(_editorSelection.SelectedEntity, desiredEntity))
        {
            return false;
        }

        var desiredComponent = desiredEntity == null ? null : FindAutomationComponent(desiredEntity);
        return ReferenceEquals(_editorSelection.SelectedComponent, desiredComponent);
    }

    private void ApplyAutomationLogsFilter(TimeSpan totalGameTime)
    {
        GetOrCreateLogsContent();
        if (!_logsPanel.TrySetFilter(_automationOptions.LogsFilter))
        {
            ReportAutomationFailure($"[Automation] Unknown logs filter '{_automationOptions.LogsFilter}'.");
            return;
        }

        _automationLogsFilterAppliedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Logs filter '{_automationOptions.LogsFilter}' applied.");
    }

    private bool TryApplyAutomationDockPanelActivation(TimeSpan totalGameTime)
    {
        string panelId = ResolveAutomationPanelId(_automationOptions.ActivatePanelId);
        if (string.IsNullOrWhiteSpace(panelId))
        {
            ReportAutomationFailure($"[Automation] Unknown dock panel alias '{_automationOptions.ActivatePanelId}'.");
            return true;
        }

        if (_dockHost?.LayoutModel == null)
        {
            return false;
        }

        if (GetContextualToolPanelRegistry().ManagedPanelIds.Contains(panelId))
        {
            EnsureContextualToolPanelPresent(panelId);
        }

        if (!TryFindTabGroupByPanelId(panelId, out _))
        {
            ReportAutomationFailure($"[Automation] Dock panel '{panelId}' was not found in the current layout.");
            return true;
        }

        if (!TryRunAutomationCommand("panel.activate", new { panel_id = panelId }, out _, out string activateError))
        {
            ReportAutomationFailure($"[Automation] Dock panel '{panelId}' was not activated: {activateError}");
            return true;
        }

        _automationPanelActivatedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Activated dock panel '{panelId}'.");
        return true;
    }

    private bool TryApplyAutomationDockResize(TimeSpan totalGameTime)
    {
        if (_dockHost?.Content == null)
        {
            return false;
        }

        if (_automationDockResizeState == null)
        {
            if (!TryResolveDockResizeTarget(_automationOptions.DockResizeTarget, out string targetKey))
            {
                ReportAutomationFailure($"[Automation] Unknown dock resize target '{_automationOptions.DockResizeTarget}'. Expected 'bottom' or 'left'.");
                _automationDockResizeCompletedAt = totalGameTime;
                return true;
            }

            if (!TryFindDockResizeSplitContainer(targetKey, out var splitContainer))
            {
                return false;
            }

            float[] ratios = BuildDockResizeRatios(splitContainer.SplitRatio);
            _automationDockResizeState = new DockResizeAutomationState(splitContainer, ratios);
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Starting dock resize target='{targetKey}' ratios={ratios.Length} initial={splitContainer.SplitRatio:0.###}");
        }

        if (_automationDockResizeState.NextRatioIndex < _automationDockResizeState.Ratios.Length)
        {
            float ratio = _automationDockResizeState.Ratios[_automationDockResizeState.NextRatioIndex];
            _automationDockResizeState.SplitContainer.SetSplitRatioWithoutSync(ratio);
            _automationDockResizeState.NextRatioIndex++;
            return false;
        }

        _automationDockResizeState.SplitContainer.CommitRatioToModel();
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Completed dock resize target='{_automationOptions.DockResizeTarget}'.");
        _automationDockResizeState = null;
        _automationDockResizeCompletedAt = totalGameTime;
        return true;
    }

    private void PrepareAutomationWindowInputOverride(TimeSpan totalGameTime)
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.DockInputDragTarget)
            || _automationDockInputDragCompleted)
        {
            return;
        }

        if (!CanStartAutomationDockInputDrag())
        {
            return;
        }

        if (_automationDockInputDragState == null)
        {
            if (!TryResolveDockResizeTarget(_automationOptions.DockInputDragTarget, out string targetKey))
            {
                ReportAutomationFailure($"[Automation] Unknown dock input drag target '{_automationOptions.DockInputDragTarget}'. Expected 'bottom' or 'left'.");
                _automationDockInputDragCompleted = true;
                _automationDockInputDragCompletedAt = totalGameTime;
                return;
            }

            if (!TryFindDockResizeSplitContainer(targetKey, out var splitContainer)
                || splitContainer.SplitterBarLayoutBounds == Rectangle.Empty)
            {
                return;
            }

            MouseState[] mouseStates = BuildDockInputDragMouseStates(splitContainer);
            _automationDockInputDragState = new DockInputDragAutomationState(targetKey, splitContainer, mouseStates);
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Starting dock input drag target='{targetKey}' frames={mouseStates.Length} initialRatio={splitContainer.SplitRatio:0.###} splitter={splitContainer.SplitterBarLayoutBounds}");
        }

        if (_automationDockInputDragState.NextFrameIndex >= _automationDockInputDragState.MouseStates.Length)
        {
            return;
        }

        // The whole drag is one replay; it waits for a replay of a remote client to end.
        MouseState[] dragStates = _automationDockInputDragState.MouseStates;
        if (!_automationDockInputDragState.IsStarted)
        {
            _automationDockInputDragState.IsStarted = _inputReplay.TryStart(
                Array.ConvertAll(dragStates, state => new EditorInputFrame(new KeyboardState(), state)));
        }

        if (_automationDockInputDragState.IsStarted)
        {
            // The frames read once this one is: the replay also holds the release that ends it.
            _automationDockInputDragState.NextFrameIndex = Math.Min(dragStates.Length, dragStates.Length + 2 - _inputReplay.Remaining);
        }
    }

    private bool CanStartAutomationDockInputDrag()
    {
        if (_automationOptions.PlaySmoke
            || !_automationWorldLoaded || _dockHost?.Content == null || !_automationSelectionApplied)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.OpenAssetPath) && !_automationAssetOpened)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ActivatePanelId) && !_automationPanelActivationApplied)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ContentBrowserFolderPath) && !_automationContentFolderSelectionApplied)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.ContentBrowserScrollTarget) && !_automationContentScrollApplied)
        {
            return false;
        }

        return true;
    }

    private bool TryFinalizeAutomationDockInputDrag(TimeSpan totalGameTime)
    {
        if (_automationDockInputDragState == null)
        {
            return false;
        }

        LogAutomationDockInputDragProgress();

        if (_automationDockInputDragState.NextFrameIndex < _automationDockInputDragState.MouseStates.Length)
        {
            return false;
        }

        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Completed dock input drag target='{_automationDockInputDragState.TargetKey}' finalRatio={_automationDockInputDragState.SplitContainer.SplitRatio:0.###} first={_automationDockInputDragState.SplitContainer.FirstChild?.LayoutBounds} second={_automationDockInputDragState.SplitContainer.SecondChild?.LayoutBounds}");
        _automationDockInputDragState = null;
        _automationDockInputDragCompletedAt = totalGameTime;
        return true;
    }

    private void LogAutomationDockInputDragProgress()
    {
        if (_automationDockInputDragState == null)
        {
            return;
        }

        int frameIndex = _automationDockInputDragState.NextFrameIndex;
        if (frameIndex == _automationDockInputDragState.LastLoggedFrameIndex)
        {
            return;
        }

        bool shouldLog = frameIndex == 1
            || frameIndex == _automationDockInputDragState.MouseStates.Length
            || frameIndex % 12 == 0;
        if (!shouldLog)
        {
            return;
        }

        _automationDockInputDragState.LastLoggedFrameIndex = frameIndex;
        MouseState mouseState = _automationDockInputDragState.MouseStates[Math.Min(frameIndex - 1, _automationDockInputDragState.MouseStates.Length - 1)];
        MGDockSplitterBar splitterBar = FindDockSplitterBar(_automationDockInputDragState.SplitContainer);
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Dock input drag step={frameIndex}/{_automationDockInputDragState.MouseStates.Length} mouse=({mouseState.X},{mouseState.Y}) left={mouseState.LeftButton} ratio={_automationDockInputDragState.SplitContainer.SplitRatio:0.###} splitter={_automationDockInputDragState.SplitContainer.SplitterBarLayoutBounds} splitterHover={splitterBar?.IsHovered} splitterDragging={splitterBar?.IsDragging} hovered={DescribeAutomationElement(_mainWindow?.HoveredElement)} pressed={DescribeAutomationElement(_mainWindow?.PressedElement)} first={_automationDockInputDragState.SplitContainer.FirstChild?.LayoutBounds} second={_automationDockInputDragState.SplitContainer.SecondChild?.LayoutBounds}");
    }

    private bool TryApplyAutomationContentFolderSelection(TimeSpan totalGameTime)
    {
        ApplyAutomationProjectDirectory();
        if (!TryResolveAutomationProjectPath(_automationOptions.ContentBrowserFolderPath!, out string folderPath, out _, out string pathError))
        {
            ReportAutomationFailure($"[Automation] Content folder '{_automationOptions.ContentBrowserFolderPath}' refused: {pathError}");
            return true;
        }

        if (!Directory.Exists(folderPath))
        {
            ReportAutomationFailure($"[Automation] Content folder '{_automationOptions.ContentBrowserFolderPath}' does not exist (resolved='{folderPath}').");
            return true;
        }

        _ = GetOrCreateContentBrowserContent();
        if (_contentBrowserPanel == null)
        {
            return false;
        }

        if (_contentBrowserPanel.TryNavigateToFolderPath(folderPath))
        {
            _automationContentFolderSelectionApplied = true;
            _automationContentFolderSelectionAppliedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Selected content folder '{_automationOptions.ContentBrowserFolderPath}'.");
            return true;
        }

        ReportAutomationFailure($"[Automation] Unable to select content folder '{_automationOptions.ContentBrowserFolderPath}' (resolved='{folderPath}').");
        return true;
    }

    private bool TryApplyAutomationContentBrowserScroll(TimeSpan totalGameTime)
    {
        _ = GetOrCreateContentBrowserContent();
        if (_contentBrowserPanel == null)
        {
            return false;
        }

        string target = NormalizeAutomationToken(_automationOptions.ContentBrowserScrollTarget!);
        if (!string.Equals(target, "bottom", StringComparison.Ordinal))
        {
            ReportAutomationFailure($"[Automation] Unknown content scroll target '{_automationOptions.ContentBrowserScrollTarget}'. Expected 'bottom'.");
            return true;
        }

        if (!_contentBrowserPanel.TryApplyAutomationScrollTarget(target))
        {
            return false;
        }

        _automationContentScrollApplied = true;
        _automationContentScrollAppliedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Applied content scroll target='{_automationOptions.ContentBrowserScrollTarget}'.");
        return true;
    }

    internal static string ResolveAutomationPanelId(string rawPanelId)
    {
        string normalizedPanelId = NormalizeAutomationToken(rawPanelId);
        return normalizedPanelId switch
        {
            "worldviewport" => EditorPanelIds.WorldViewport,
            "hierarchy" => EditorPanelIds.Hierarchy,
            "inspector" => EditorPanelIds.Inspector,
            "toolbox" => EditorPanelIds.Toolbox,
            "contentbrowser" => EditorPanelIds.ContentBrowser,
            "output" => EditorPanelIds.Output,
            "animation2dtimeline" => EditorPanelIds.Animation2dTimeline,
            "timeline" => EditorPanelIds.Animation2dTimeline,
            "cutscenetimeline" => EditorPanelIds.CutsceneTimeline,
            "effecttimeline" => EditorPanelIds.VisualEffectTimeline,
            "particletimeline" => EditorPanelIds.ParticleTimeline,
            "animationcliptimeline" => EditorPanelIds.AnimationClipTimeline,
            _ => rawPanelId,
        };
    }

    private static bool TryResolveDockResizeTarget(string rawTarget, out string targetKey)
    {
        targetKey = NormalizeAutomationToken(rawTarget);
        return targetKey == "bottom" || targetKey == "left";
    }

    private bool TryFindDockResizeSplitContainer(string targetKey, out MGDockSplitContainer splitContainer)
    {
        splitContainer = null;
        if (_dockHost == null)
        {
            return false;
        }

        foreach (MGElement element in _dockHost.TraverseVisualTree(true, false, false, false))
        {
            if (element is not MGDockSplitContainer candidate || candidate.ModelNode == null)
            {
                continue;
            }

            if (targetKey == "bottom" && IsBottomDockSplit(candidate.ModelNode))
            {
                splitContainer = candidate;
                return true;
            }

            if (targetKey == "left" && IsLeftDockSplit(candidate.ModelNode))
            {
                splitContainer = candidate;
                return true;
            }
        }

        return false;
    }

    private static float[] BuildDockResizeRatios(float initialRatio)
    {
        const int stepsPerSegment = 18;
        float lowerRatio = Math.Clamp(initialRatio - 0.16f, 0.10f, 0.90f);
        float upperRatio = Math.Clamp(initialRatio + 0.10f, 0.10f, 0.90f);
        var ratios = new List<float>(stepsPerSegment * 3);
        AppendInterpolatedRatios(ratios, initialRatio, lowerRatio, stepsPerSegment);
        AppendInterpolatedRatios(ratios, lowerRatio, upperRatio, stepsPerSegment);
        AppendInterpolatedRatios(ratios, upperRatio, initialRatio, stepsPerSegment);
        return ratios.ToArray();
    }

    private static void AppendInterpolatedRatios(List<float> ratios, float start, float end, int stepsPerSegment)
    {
        for (int stepIndex = 1; stepIndex <= stepsPerSegment; stepIndex++)
        {
            float amount = stepsPerSegment <= 1 ? 1.0f : (float)stepIndex / stepsPerSegment;
            ratios.Add(MathHelper.Lerp(start, end, amount));
        }
    }

    private static MouseState[] BuildDockInputDragMouseStates(MGDockSplitContainer splitContainer)
    {
        float[] ratios = BuildDockResizeRatios(splitContainer.SplitRatio);
        var mouseStates = new MouseState[ratios.Length + 3];
        Point startPoint = GetDockInputDragPoint(splitContainer, splitContainer.SplitRatio);
        mouseStates[0] = CreateMouseState(startPoint, ButtonState.Released);
        mouseStates[1] = CreateMouseState(startPoint, ButtonState.Pressed);

        for (int index = 0; index < ratios.Length; index++)
        {
            Point point = GetDockInputDragPoint(splitContainer, ratios[index]);
            mouseStates[index + 2] = CreateMouseState(point, ButtonState.Pressed);
        }

        Point endPoint = GetDockInputDragPoint(splitContainer, ratios[ratios.Length - 1]);
        mouseStates[mouseStates.Length - 1] = CreateMouseState(endPoint, ButtonState.Released);
        return mouseStates;
    }

    private static Point GetDockInputDragPoint(MGDockSplitContainer splitContainer, float ratio)
    {
        Rectangle layoutBounds = splitContainer.LayoutBounds;
        Rectangle splitterBounds = splitContainer.SplitterBarLayoutBounds;
        int splitterThickness = Math.Max(1, splitContainer.SplitterThickness);

        if (splitContainer.Orientation == Orientation.Horizontal)
        {
            int availableWidth = Math.Max(1, layoutBounds.Width - splitterThickness);
            int firstWidth = (int)Math.Round(Math.Clamp(ratio, 0.0f, 1.0f) * availableWidth, MidpointRounding.AwayFromZero);
            int x = layoutBounds.Left + firstWidth + splitterThickness / 2;
            int y = splitterBounds != Rectangle.Empty ? splitterBounds.Center.Y : layoutBounds.Center.Y;
            return new Point(x, y);
        }

        int availableHeight = Math.Max(1, layoutBounds.Height - splitterThickness);
        int firstHeight = (int)Math.Round(Math.Clamp(ratio, 0.0f, 1.0f) * availableHeight, MidpointRounding.AwayFromZero);
        int dragY = layoutBounds.Top + firstHeight + splitterThickness / 2;
        int dragX = splitterBounds != Rectangle.Empty ? splitterBounds.Center.X : layoutBounds.Center.X;
        return new Point(dragX, dragY);
    }

    private static MouseState CreateMouseState(Point point, ButtonState leftButton)
        => new(point.X, point.Y, 0, leftButton, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private static MGDockSplitterBar FindDockSplitterBar(MGDockSplitContainer splitContainer)
    {
        if (splitContainer == null)
        {
            return null;
        }

        foreach (MGElement child in splitContainer.GetChildren())
        {
            if (child is MGDockSplitterBar splitterBar)
            {
                return splitterBar;
            }
        }

        return null;
    }

    private static string DescribeAutomationElement(MGElement element)
    {
        if (element == null)
        {
            return "<none>";
        }

        string stableId;
        try
        {
            stableId = UIToolingService.GetStableDiagnosticId(element);
        }
        catch
        {
            stableId = "<detached>";
        }

        return $"{element.GetType().Name}:{stableId}";
    }

    private bool TryFindTabGroupByPanelId(string panelId, out DockTabGroupNode targetGroup)
    {
        targetGroup = null;
        if (_dockHost?.LayoutModel == null)
        {
            return false;
        }

        foreach (DockTabGroupNode group in _dockHost.LayoutModel.GetAllTabGroups())
        {
            if (TabGroupContainsPanel(group, panelId))
            {
                targetGroup = group;
                return true;
            }
        }

        return false;
    }

    private string GetActiveBottomToolPanelId()
    {
        if (_dockHost?.LayoutModel == null)
        {
            return "<none>";
        }

        foreach (DockTabGroupNode group in _dockHost.LayoutModel.GetAllTabGroups())
        {
            if (TabGroupContainsPanel(group, EditorPanelIds.ContentBrowser))
            {
                return string.IsNullOrWhiteSpace(group.ActivePanelId) ? "<none>" : group.ActivePanelId;
            }
        }

        return "<none>";
    }

    private static bool IsBottomDockSplit(DockSplitNode splitNode)
    {
        return splitNode.Orientation == Orientation.Vertical
            && splitNode.SecondChild is DockTabGroupNode bottomGroup
            && TabGroupContainsPanel(bottomGroup, EditorPanelIds.ContentBrowser);
    }

    private static bool IsLeftDockSplit(DockSplitNode splitNode)
    {
        return splitNode.Orientation == Orientation.Horizontal
            && splitNode.FirstChild is DockTabGroupNode leftGroup
            && TabGroupContainsPanel(leftGroup, EditorPanelIds.Hierarchy);
    }

    private static bool TabGroupContainsPanel(DockTabGroupNode group, string panelId)
    {
        if (group == null)
        {
            return false;
        }

        foreach (DockPanelNode panel in group.Panels)
        {
            if (string.Equals(panel.Id, panelId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void TryApplyAutomationAssetOpen(TimeSpan totalGameTime)
    {
        if (_automationAssetOpenAttempted || string.IsNullOrWhiteSpace(_automationOptions.OpenAssetPath))
        {
            return;
        }

        _automationAssetOpenAttempted = true;

        ApplyAutomationProjectDirectory();
        if (!TryResolveAutomationProjectPath(_automationOptions.OpenAssetPath, out string fullPath, out string relativePath, out string pathError))
        {
            ReportAutomationFailure($"[Automation] Unable to open asset='{_automationOptions.OpenAssetPath}': {pathError}");
            return;
        }

        if (TryOpenAutomationAsset(fullPath, relativePath))
        {
            _automationAssetOpened = true;
            _automationAssetOpenedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Opened asset='{_automationOptions.OpenAssetPath}'");
            return;
        }

        ReportAutomationFailure($"[Automation] Unable to open asset='{_automationOptions.OpenAssetPath}' (resolved='{fullPath}')");
    }

    /// <summary>Switches the opened animation clip document to its blend preview, once (<c>--animation-clip-blend</c>).</summary>
    private void TryApplyAutomationAnimationClipBlend()
    {
        if (!_automationOptions.AnimationClipBlend || _automationAnimationClipBlendDone || !_automationAssetOpened)
        {
            return;
        }

        string activeDocumentPanelId = GetActiveDocumentPanelId();
        if (string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetAnimationClipPreviewPanel(activeDocumentPanelId, out var animationClipPanel))
        {
            return;
        }

        bool done = animationClipPanel.SetBlendMode(true);
        _automationAnimationClipBlendDone = true;
        _automationAnimationClipBlendResult = done ? "blend: done" : "blend: refused";
        ReportAutomationStep(done,
            $"[Automation] Animation clip {_automationAnimationClipBlendResult}");
    }

    private bool IsAutomationCutsceneSoundPending()
        => _automationOptions.CutscenePreviewSound && !_automationCutsceneSoundDone;

    /// <summary>
    /// Turns the sound of the cutscene preview on, once, before any play, seek, step or edit: those steps wait for it.
    /// </summary>
    private void TryApplyAutomationCutscenePreviewSound(TimeSpan totalGameTime)
    {
        if (!IsAutomationCutsceneSoundPending() || !_automationAssetOpened)
        {
            return;
        }

        string documentPanelId = _automationCutscenePanelId ?? GetActiveDocumentPanelId();
        if (string.IsNullOrWhiteSpace(documentPanelId)
            || !TryGetCutsceneAssetInspectorPanel(documentPanelId, out var cutscenePanel)
            || !cutscenePanel.HasPreview)
        {
            return;
        }

        bool done = cutscenePanel.SetPreviewSound(true);
        _automationCutsceneSoundDone = true;
        _automationCutsceneSoundResult = done ? "sound on: done" : "sound on: refused";
        ReportAutomationStep(done,
            $"[Automation] Cutscene preview {_automationCutsceneSoundResult}");
    }

    private void TryApplyAutomationCutscenePreviewPlay(TimeSpan totalGameTime)
    {
        if (!_automationOptions.CutscenePreviewPlay
            || _automationCutscenePlayStarted
            || !_automationAssetOpened
            || IsAutomationCutsceneSoundPending())
        {
            return;
        }

        string activeDocumentPanelId = GetActiveDocumentPanelId();
        if (string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetCutsceneAssetInspectorPanel(activeDocumentPanelId, out var cutscenePanel)
            || !cutscenePanel.TryStartPreviewPlay())
        {
            return;
        }

        _automationCutscenePlayStarted = true;
        _automationCutscenePlayStartedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info, "[Automation] Started the cutscene preview play");
    }

    private bool IsAutomationCutsceneEditRequested()
        => _automationOptions.CutsceneReactivate
           || !string.IsNullOrWhiteSpace(_automationOptions.CutsceneSelectActionPath)
           || !string.IsNullOrWhiteSpace(_automationOptions.CutsceneAddActionType)
           || _automationOptions.CutsceneEditOperations.Length > 0;

    private bool IsAutomationCutsceneEditCompleted()
        => (!_automationOptions.CutsceneReactivate || _automationCutsceneReactivateStep >= 2)
           && (string.IsNullOrWhiteSpace(_automationOptions.CutsceneSelectActionPath) || _automationCutsceneSelectDone)
           && (string.IsNullOrWhiteSpace(_automationOptions.CutsceneAddActionType) || _automationCutsceneAddDone)
           && _automationCutsceneOpIndex >= _automationOptions.CutsceneEditOperations.Length;

    /// <summary>
    /// True when the edits are over and, for edits applied after the transport, the replay that an edit asks for is finished.
    /// Edits applied before the transport need no wait: the transport comes after them.
    /// </summary>
    private bool IsAutomationCutsceneEditSettled()
        => !_automationOptions.CutsceneEditAfterTransport || _automationCutsceneEditSettled;

    /// <summary>True when the seeks, the steps and the stop are done; the resume comes after them and is not part of it.</summary>
    private bool IsAutomationCutsceneMainTransportCompleted()
        => _automationCutsceneSeekIndex >= _automationOptions.CutscenePreviewSeekSeconds.Length
           && (_automationOptions.CutscenePreviewStepFrames == 0 || _automationCutsceneStepState >= 2)
           && (!_automationOptions.CutscenePreviewStop || _automationCutsceneStopDone);

    /// <summary>
    /// Reactivates the cutscene tab, selects an action, adds one and applies the structure operations of
    /// <c>--cutscene-edit-ops</c>, in this order, one step per frame. Nothing is saved.
    /// With <c>--cutscene-edit-after-transport</c> it waits for the seeks, the steps and the stop, then waits for the replay
    /// that the edit asked for to be over.
    /// </summary>
    private void TryApplyAutomationCutsceneEdits(TimeSpan totalGameTime)
    {
        if (!_automationAssetOpened
            || !IsAutomationCutsceneEditRequested()
            || IsAutomationCutsceneSoundPending()
            || (_automationOptions.CutscenePreviewPlay && !_automationCutscenePlayStarted)
            || (_automationOptions.CutsceneEditAfterTransport && !IsAutomationCutsceneMainTransportCompleted()))
        {
            return;
        }

        if (IsAutomationCutsceneEditCompleted())
        {
            if (_automationOptions.CutsceneEditAfterTransport && !_automationCutsceneEditSettled)
            {
                string settledPanelId = _automationCutscenePanelId ?? GetActiveDocumentPanelId();
                if (!string.IsNullOrWhiteSpace(settledPanelId)
                    && TryGetCutsceneAssetInspectorPanel(settledPanelId, out var settledPanel)
                    && settledPanel.PreviewStatus == CutscenePreviewStatus.Seeking)
                {
                    return;
                }

                _automationCutsceneEditSettled = true;
                _automationCutsceneEditedAt = totalGameTime;
            }

            return;
        }

        if (_automationOptions.CutsceneReactivate && _automationCutsceneReactivateStep < 2)
        {
            if (_automationCutsceneReactivateStep == 0)
            {
                string activePanelId = GetActiveDocumentPanelId();
                if (string.IsNullOrWhiteSpace(activePanelId) || !TryGetCutsceneAssetInspectorPanel(activePanelId, out _))
                {
                    return;
                }

                _automationCutscenePanelId = activePanelId;
                ActivateDockPanel(EditorPanelIds.WorldViewport);
                _automationCutsceneReactivateStep = 1;
                EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                    $"[Automation] Activated the world viewport; active document is now '{GetActiveDocumentPanelId()}'");
                return;
            }

            // The same call a click on the tab ends in: the dock raises ActivePanelChanged.
            ActivateDockPanel(_automationCutscenePanelId);
            _automationCutsceneReactivateStep = 2;
            _automationCutsceneEditedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Reactivated the cutscene tab '{_automationCutscenePanelId}'");
            return;
        }

        string documentPanelId = _automationCutscenePanelId ?? GetActiveDocumentPanelId();
        if (string.IsNullOrWhiteSpace(documentPanelId)
            || !TryGetCutsceneAssetInspectorPanel(documentPanelId, out var cutscenePanel)
            || cutscenePanel.LoadedCutsceneAsset?.RootAction == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.CutsceneSelectActionPath) && !_automationCutsceneSelectDone)
        {
            string path = _automationOptions.CutsceneSelectActionPath;
            bool selected = CutsceneActionTree.TryResolvePath(cutscenePanel.LoadedCutsceneAsset.RootAction, path, out var action)
                            && cutscenePanel.SelectAction(action);
            _automationCutsceneSelectDone = true;
            _automationCutsceneEditedAt = totalGameTime;
            _automationCutsceneEditResult = selected ? "selected" : "select failed";
            ReportAutomationStep(selected,
                $"[Automation] Cutscene select-action '{path}': {_automationCutsceneEditResult}");
            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.CutsceneAddActionType) && !_automationCutsceneAddDone)
        {
            string type = _automationOptions.CutsceneAddActionType;
            string error = cutscenePanel.AddAction(type);
            _automationCutsceneAddDone = true;
            _automationCutsceneEditedAt = totalGameTime;
            _automationCutsceneEditResult = error == null ? "added" : $"add failed: {error}";
            ReportAutomationStep(error == null,
                $"[Automation] Cutscene add-action '{type}': {_automationCutsceneEditResult}");
            return;
        }

        if (_automationCutsceneOpIndex < _automationOptions.CutsceneEditOperations.Length)
        {
            ApplyNextAutomationCutsceneOperation(cutscenePanel, totalGameTime);
        }
    }

    // How many frames an operation waits for the tree to have a layout before it is refused.
    private const int AutomationCutsceneOperationMaxWaitFrames = 300;

    /// <summary>
    /// Applies the next operation of <c>--cutscene-edit-ops</c> (ADR-0140, P14) and records its result for the diagnostics. A
    /// refused or unknown operation is written down and the next one follows. An operation that needs the layout of the tree
    /// waits for it, up to <see cref="AutomationCutsceneOperationMaxWaitFrames"/> frames.
    /// </summary>
    private void ApplyNextAutomationCutsceneOperation(CutsceneAssetInspectorPanel document, TimeSpan totalGameTime)
    {
        var operation = _automationOptions.CutsceneEditOperations[_automationCutsceneOpIndex];
        string result = ExecuteAutomationCutsceneOperation(document, operation);
        if (result == null)
        {
            _automationCutsceneOpWaitFrames++;
            if (_automationCutsceneOpWaitFrames <= AutomationCutsceneOperationMaxWaitFrames)
            {
                return;
            }

            result = "refused: the tree has no layout to work from";
        }

        _automationCutsceneOpWaitFrames = 0;
        _automationCutsceneOpIndex++;
        _automationCutsceneEditedAt = totalGameTime;
        _automationCutsceneEditResult = result;
        string line = $"{_automationCutsceneOpIndex}. {operation.Text}: {result}";
        _automationCutsceneOpResults.Add(line);
        ReportAutomationStep(!result.StartsWith("refused", StringComparison.Ordinal),
            $"[Automation] Cutscene edit operation {line}");
    }

    // The result of an operation: "done", or "refused: why". Null when the tree has no layout yet and the operation must be asked again.
    private string ExecuteAutomationCutsceneOperation(CutsceneAssetInspectorPanel document, CutsceneEditOperation operation)
    {
        var root = document.LoadedCutsceneAsset?.RootAction;
        if (root == null)
        {
            return "refused: no cutscene is loaded";
        }

        var selected = document.SelectedAction;
        switch (operation.Name)
        {
            case "select":
                if (string.IsNullOrWhiteSpace(operation.Argument))
                {
                    return "refused: select needs a path";
                }

                return CutsceneActionTree.TryResolvePath(root, operation.Argument, out var toSelect) && document.SelectAction(toSelect)
                    ? "done"
                    : "refused: no action at that path";

            case "add":
                return string.IsNullOrWhiteSpace(operation.Argument)
                    ? "refused: add needs a type"
                    : DescribeAutomationRefusal(document.AddAction(operation.Argument));

            case "move":
            {
                if (string.IsNullOrWhiteSpace(operation.Argument)
                    || !int.TryParse(operation.Detail, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
                {
                    return "refused: move needs a container path and an index, as move:<path>:<index>";
                }

                if (selected == null)
                {
                    return "refused: no action is selected";
                }

                return CutsceneActionTree.TryResolvePath(root, operation.Argument, out var container)
                    ? DescribeAutomationRefusal(document.MoveAction(selected, container, index))
                    : "refused: no container at that path";
            }

            case "up" when operation.Argument == null:
                return DescribeAutomationRefusal(document.MoveSelectedActionUp());

            case "down" when operation.Argument == null:
                return DescribeAutomationRefusal(document.MoveSelectedActionDown());

            case "wrap":
                return string.IsNullOrWhiteSpace(operation.Argument)
                    ? "refused: wrap needs a container type"
                    : DescribeAutomationRefusal(document.WrapSelectedAction(operation.Argument));

            case "ungroup" when operation.Argument == null:
                return DescribeAutomationRefusal(document.UngroupSelectedAction());

            case "copy" when operation.Argument == null:
                return DescribeAutomationRefusal(document.CopySelectedAction());

            case "cut" when operation.Argument == null:
                return DescribeAutomationRefusal(document.CutSelectedAction());

            case "paste" when operation.Argument == null:
                return DescribeAutomationRefusal(document.PasteAction());

            case "duplicate" when operation.Argument == null:
                return DescribeAutomationRefusal(document.DuplicateSelectedAction());

            case "delete" when operation.Argument == null:
                return DescribeAutomationRefusal(document.RemoveSelectedAction());

            case "undo" when operation.Argument == null:
                return TryUndo() ? "done" : "refused: nothing to undo";

            case "redo" when operation.Argument == null:
                return TryRedo() ? "done" : "refused: nothing to redo";

            case "shortcut":
                return ExecuteAutomationCutsceneShortcut(operation.Argument);

            case "menu" when operation.Argument == null:
                return ExecuteAutomationCutsceneMenu(document);

            case "draghover":
                return ExecuteAutomationCutsceneDragHover(document, root, selected, operation);

            case "place":
            {
                if (!CutsceneEditOperation.TryParseSeconds(operation.Argument, out double placeSeconds))
                {
                    return "refused: place needs a time in seconds, as place:<seconds>";
                }

                return selected == null
                    ? "refused: no action is selected to place"
                    : DescribeAutomationRefusal(document.PlaceActionAt(selected, placeSeconds));
            }

            case "retarget":
            {
                // ADR-0314 (P6): the key of the row ('$role' or an entity name), not its label, which changes with the binding.
                // The time is the one the selected action has in the timeline: only the entity changes.
                if (string.IsNullOrWhiteSpace(operation.Argument))
                {
                    return "refused: retarget needs the key of a row, as retarget:<$role or entity name>";
                }

                if (selected == null)
                {
                    return "refused: no action is selected to retarget";
                }

                var layout = document.BuildTimelineLayout(root);
                var item = layout.Items.FirstOrDefault(candidate => ReferenceEquals(candidate.Action, selected) && candidate.IsPrimary);
                return DescribeAutomationRefusal(document.RetargetActionAt(selected, operation.Argument, item?.StartSeconds ?? 0d));
            }

            case "addat":
            {
                if (string.IsNullOrWhiteSpace(operation.Argument)
                    || !CutsceneEditOperation.TryParseSeconds(operation.Detail, out double addSeconds))
                {
                    return "refused: addat needs a type and a time in seconds, as addat:<Type>:<seconds> or addat:<Type>@<entity>:<seconds>";
                }

                // An optional row (ADR-0314, P9): addat:<Type>@<entity>:<seconds> aims the action at a role or an entity.
                var (addType, addEntity) = CutsceneEditOperation.SplitAddAtArgument(operation.Argument);
                if (addType.Length == 0)
                {
                    return "refused: addat needs a type and a time in seconds, as addat:<Type>:<seconds> or addat:<Type>@<entity>:<seconds>";
                }

                return DescribeAutomationRefusal(document.AddActionAt(addType, addSeconds, addEntity));
            }

            case "resize":
                return CutsceneTimelineAutomationOperations.Resize(document, operation);

            case "speed":
                return CutsceneTimelineAutomationOperations.SetSpeed(document, operation);

            default:
                return "refused: unknown or malformed operation";
        }
    }

    private static string DescribeAutomationRefusal(string refusal)
        => refusal == null ? "done" : $"refused: {refusal}";

    // The same methods the global shortcuts call. They act on the active cutscene document, and a refusal shows on the status line of the tree.
    private string ExecuteAutomationCutsceneShortcut(string name)
    {
        if (!IsCutsceneDocumentActive())
        {
            return "refused: the active document is not a cutscene";
        }

        switch (name)
        {
            case "copy":
                ExecuteCopy();
                break;
            case "cut":
                ExecuteCut();
                break;
            case "paste":
                ExecutePaste();
                break;
            case "duplicate":
                ExecuteDuplicate();
                break;
            default:
                return "refused: the shortcut is none of copy, cut, paste and duplicate";
        }

        return $"done (outliner status: '{_cutsceneOutlinerPanel?.StatusText}')";
    }

    private string ExecuteAutomationCutsceneMenu(CutsceneAssetInspectorPanel document)
    {
        if (_cutsceneOutlinerPanel == null || !ReferenceEquals(_cutsceneOutlinerPanel.Document, document))
        {
            return "refused: the outliner is not linked to the document";
        }

        var outcome = _cutsceneOutlinerPanel.TryOpenMenuForAutomation(out string message);
        return outcome switch
        {
            CutsceneOutlinerPanel.AutomationOutcome.NotReady => null,
            CutsceneOutlinerPanel.AutomationOutcome.Done => $"done ({message})",
            _ => $"refused: {message}",
        };
    }

    private string ExecuteAutomationCutsceneDragHover(CutsceneAssetInspectorPanel document, CasaEngine.Framework.Cutscenes.CutsceneActionData root,
        CasaEngine.Framework.Cutscenes.CutsceneActionData selected, CutsceneEditOperation operation)
    {
        if (string.IsNullOrWhiteSpace(operation.Argument) || string.IsNullOrWhiteSpace(operation.Detail))
        {
            return "refused: draghover needs a target path and a zone, as draghover:<path>:<before|after|into>";
        }

        CutsceneDropKind kind;
        switch (operation.Detail.ToLowerInvariant())
        {
            case "before":
                kind = CutsceneDropKind.Before;
                break;
            case "after":
                kind = CutsceneDropKind.After;
                break;
            case "into":
                kind = CutsceneDropKind.Into;
                break;
            default:
                return "refused: the zone is none of before, after and into";
        }

        if (selected == null)
        {
            return "refused: no action is selected to drag";
        }

        if (!CutsceneActionTree.TryResolvePath(root, operation.Argument, out var target))
        {
            return "refused: no action at the target path";
        }

        if (_cutsceneOutlinerPanel == null || !ReferenceEquals(_cutsceneOutlinerPanel.Document, document))
        {
            return "refused: the outliner is not linked to the document";
        }

        var outcome = _cutsceneOutlinerPanel.TrySetDragHoverForAutomation(selected, target, kind, out string message);
        return outcome switch
        {
            CutsceneOutlinerPanel.AutomationOutcome.NotReady => null,
            CutsceneOutlinerPanel.AutomationOutcome.Done => $"done ({message})",
            _ => $"refused: {message}",
        };
    }

    // The resume is dropped when a stop is requested: a stopped preview has no paused play to resume.
    private bool IsAutomationCutscenePreviewResumeRequested()
        => _automationOptions.CutscenePreviewResume && !_automationOptions.CutscenePreviewStop;

    // The simulated input is dropped when a stop is requested, as the resume is: a stopped preview has no play to press an input in.
    private bool IsAutomationCutscenePreviewInputRequested()
        => !string.IsNullOrWhiteSpace(_automationOptions.CutscenePreviewInput) && !_automationOptions.CutscenePreviewStop;

    private bool IsAutomationCutscenePreviewTransportRequested()
        => _automationOptions.CutscenePreviewSeekSeconds.Length > 0
           || _automationOptions.CutscenePreviewStepFrames != 0
           || _automationOptions.CutscenePreviewStop
           || IsAutomationCutscenePreviewResumeRequested()
           || IsAutomationCutscenePreviewInputRequested();

    private bool IsAutomationCutscenePreviewTransportCompleted()
        => IsAutomationCutsceneMainTransportCompleted()
           && (!IsAutomationCutscenePreviewResumeRequested() || _automationCutsceneResumeDone)
           && (!IsAutomationCutscenePreviewInputRequested() || _automationCutsceneInputDone);

    /// <summary>
    /// Applies the cutscene preview transport options after the play and the edits (before them with
    /// <c>--cutscene-edit-after-transport</c>): each seek (the next one starts when the previous one is over), then the
    /// frame steps (previous-frame moves when negative, each one starting when the previous seek is over), then the stop,
    /// then the resume, then the simulated input. One step per frame. The capture delay counts from the end of the last step.
    /// </summary>
    private void TryApplyAutomationCutscenePreviewTransport(TimeSpan totalGameTime)
    {
        if (!_automationAssetOpened
            || !IsAutomationCutscenePreviewTransportRequested()
            || IsAutomationCutscenePreviewTransportCompleted()
            || IsAutomationCutsceneSoundPending()
            || (_automationOptions.CutscenePreviewPlay && !_automationCutscenePlayStarted)
            || (!_automationOptions.CutsceneEditAfterTransport
                && IsAutomationCutsceneEditRequested()
                && !IsAutomationCutsceneEditCompleted()))
        {
            return;
        }

        string documentPanelId = _automationCutscenePanelId ?? GetActiveDocumentPanelId();
        if (string.IsNullOrWhiteSpace(documentPanelId)
            || !TryGetCutsceneAssetInspectorPanel(documentPanelId, out var cutscenePanel)
            || !cutscenePanel.HasPreview)
        {
            return;
        }

        double[] seeks = _automationOptions.CutscenePreviewSeekSeconds;
        if (_automationCutsceneSeekIndex < seeks.Length)
        {
            if (!_automationCutsceneSeekActive)
            {
                double target = seeks[_automationCutsceneSeekIndex];
                bool accepted = cutscenePanel.SeekPreview(target);
                _automationCutsceneTransportResult = string.Create(
                    CultureInfo.InvariantCulture, $"seek {target:0.###} s: {(accepted ? "requested" : "refused")}");
                ReportAutomationStep(accepted,
                    $"[Automation] Cutscene preview {_automationCutsceneTransportResult}");
                if (accepted)
                {
                    _automationCutsceneSeekActive = true;
                }
                else
                {
                    _automationCutsceneSeekIndex++;
                    _automationCutsceneTransportAt = totalGameTime;
                }

                return;
            }

            // The seek is over when the play reached the time, or ended before: the preview is then paused or ended.
            if (cutscenePanel.PreviewStatus == CutscenePreviewStatus.Seeking)
            {
                return;
            }

            _automationCutsceneSeekActive = false;
            _automationCutsceneSeekIndex++;
            _automationCutsceneTransportAt = totalGameTime;
            return;
        }

        int stepFrames = _automationOptions.CutscenePreviewStepFrames;
        if (stepFrames > 0 && _automationCutsceneStepState < 2)
        {
            if (_automationCutsceneStepState == 0)
            {
                bool accepted = cutscenePanel.StepPreviewFrames(stepFrames);
                _automationCutsceneTransportResult = $"step {stepFrames} frames: {(accepted ? "requested" : "refused (no play runs)")}";
                ReportAutomationStep(accepted,
                    $"[Automation] Cutscene preview {_automationCutsceneTransportResult}");
                _automationCutsceneStepState = accepted ? 1 : 2;
                _automationCutsceneTransportAt = totalGameTime;
                return;
            }

            // The steps are done by the next ticks of the preview.
            if (cutscenePanel.PreviewPendingFrameSteps > 0)
            {
                return;
            }

            _automationCutsceneStepState = 2;
            _automationCutsceneTransportAt = totalGameTime;
            return;
        }

        if (stepFrames < 0 && _automationCutsceneStepState < 2)
        {
            // Each previous-frame move is a seek: the next one starts when the previous one is over.
            if (_automationCutsceneStepState == 1 && cutscenePanel.PreviewStatus == CutscenePreviewStatus.Seeking)
            {
                return;
            }

            if (_automationCutsceneBackSteps >= -stepFrames)
            {
                _automationCutsceneStepState = 2;
                _automationCutsceneTransportAt = totalGameTime;
                return;
            }

            bool accepted = cutscenePanel.StepPreviewBack();
            _automationCutsceneBackSteps++;
            _automationCutsceneTransportResult = $"step back {_automationCutsceneBackSteps} of {-stepFrames}: {(accepted ? "requested" : "refused")}";
            ReportAutomationStep(accepted,
                $"[Automation] Cutscene preview {_automationCutsceneTransportResult}");
            _automationCutsceneStepState = accepted ? 1 : 2;
            _automationCutsceneTransportAt = totalGameTime;
            return;
        }

        if (_automationOptions.CutscenePreviewStop && !_automationCutsceneStopDone)
        {
            bool done = cutscenePanel.StopPreview();
            _automationCutsceneStopDone = true;
            _automationCutsceneTransportAt = totalGameTime;
            _automationCutsceneTransportResult = $"stop: {(done ? "done" : "failed")}";
            ReportAutomationStep(done,
                $"[Automation] Cutscene preview {_automationCutsceneTransportResult}");
            return;
        }

        // The resume comes last: after the edits too, once the replay that an edit asked for is over.
        if (IsAutomationCutscenePreviewResumeRequested()
            && !_automationCutsceneResumeDone
            && (!IsAutomationCutsceneEditRequested() || (IsAutomationCutsceneEditCompleted() && IsAutomationCutsceneEditSettled())))
        {
            var status = cutscenePanel.PreviewStatus;
            bool resumed = status == CutscenePreviewStatus.Paused && cutscenePanel.TogglePreviewPlayback();
            _automationCutsceneResumeDone = true;
            _automationCutsceneTransportAt = totalGameTime;
            _automationCutsceneTransportResult = resumed ? "resume: done" : $"resume: refused (status is {status}, not Paused)";
            ReportAutomationStep(resumed,
                $"[Automation] Cutscene preview {_automationCutsceneTransportResult}");
            return;
        }

        // The simulated input comes last, after the resume and once the edits are over.
        if (IsAutomationCutscenePreviewInputRequested()
            && !_automationCutsceneInputDone
            && (!IsAutomationCutscenePreviewResumeRequested() || _automationCutsceneResumeDone)
            && (!IsAutomationCutsceneEditRequested() || (IsAutomationCutsceneEditCompleted() && IsAutomationCutsceneEditSettled())))
        {
            ApplyAutomationCutscenePreviewInput(cutscenePanel, totalGameTime);
        }
    }

    private const int AutomationInputMaxWaitFrames = 120;

    /// <summary>
    /// Presses the armed input of <c>--cutscene-preview-input</c>. With no play running it is refused at once. With a play
    /// running it waits, for 120 editor frames at most, until the preview made a step and an input is armed; a seek in
    /// progress is waited for without counting. Past the delay without an armed input it is refused.
    /// </summary>
    private void ApplyAutomationCutscenePreviewInput(CutsceneAssetInspectorPanel cutscenePanel, TimeSpan totalGameTime)
    {
        string inputName = _automationOptions.CutscenePreviewInput;
        if (cutscenePanel.PreviewStatus == CutscenePreviewStatus.Seeking)
        {
            return;
        }

        bool refused = false;
        string result;
        if (!cutscenePanel.IsPreviewPlayActive)
        {
            refused = true;
            result = $"input '{inputName}': refused (no play runs)";
        }
        else if (cutscenePanel.PreviewStepCount == 0 || cutscenePanel.PreviewArmedInputCount == 0)
        {
            _automationCutsceneInputWaitFrames++;
            if (_automationCutsceneInputWaitFrames <= AutomationInputMaxWaitFrames)
            {
                return;
            }

            refused = true;
            result = $"input '{inputName}': refused (no input was armed after {AutomationInputMaxWaitFrames} frames)";
        }
        else if (cutscenePanel.SimulatePreviewInput(inputName))
        {
            result = $"input '{inputName}': done";
        }
        else
        {
            refused = true;
            result = $"input '{inputName}': refused (not armed, or no play to press it in)";
        }

        _automationCutsceneInputDone = true;
        _automationCutsceneTransportAt = totalGameTime;
        _automationCutsceneInputResult = result;
        _automationCutsceneTransportResult = result;
        ReportAutomationStep(!refused,
            $"[Automation] Cutscene preview {result}");
    }

    private void AppendCutsceneEditorDiagnostics(StringBuilder builder)
    {
        var activeDocument = _editorContext.ActiveDocument;
        builder.AppendLine("Cutscene editor:");
        builder.AppendLine($"  - Select action: {_automationOptions.CutsceneSelectActionPath ?? "<none>"}; add action: {_automationOptions.CutsceneAddActionType ?? "<none>"}; reactivate: {_automationOptions.CutsceneReactivate}; result: {_automationCutsceneEditResult ?? "<none>"}");
        builder.AppendLine($"  - Edit operations: {_automationOptions.CutsceneEditOperations.Length}; applied: {_automationCutsceneOpIndex}");
        for (int index = 0; index < _automationCutsceneOpResults.Count; index++)
        {
            builder.AppendLine($"    - {_automationCutsceneOpResults[index]}");
        }

        builder.AppendLine($"  - Active document kind: {activeDocument?.Kind}, id: '{activeDocument?.Id}'");
        builder.AppendLine($"  - Active history context: {_editorHistory.ActiveContext.Kind}/{_editorHistory.ActiveContext.Id}");

        var document = activeDocument?.Payload as CutsceneAssetInspectorPanel;
        if (document == null)
        {
            builder.AppendLine("  - Active document is not a cutscene");
        }
        else
        {
            var root = document.LoadedCutsceneAsset?.RootAction;
            var selected = document.SelectedAction;
            string selectedPath = root != null && selected != null ? CutsceneActionTree.GetPath(root, selected) : null;
            builder.AppendLine($"  - Selected action: {selectedPath ?? "<none>"} ({selected?.Type ?? "<none>"})");
            builder.AppendLine($"  - Actions in the tree: {(root == null ? 0 : CutsceneActionTree.CountActions(root))}");
            builder.AppendLine($"  - Modified: {document.IsDirty}");
            builder.AppendLine($"  - Clipboard: {document.Clipboard.ContentType ?? "<empty>"}");
            builder.AppendLine("  - Tree plan (path | type | summary):");
            if (root != null)
            {
                AppendCutsceneTreePlan(builder, root, "root_action");
            }
        }

        var outliner = _cutsceneOutlinerPanel;
        if (outliner != null && document != null && ReferenceEquals(outliner.Document, document))
        {
            var dragged = outliner.DragAction;
            var dragRoot = document.LoadedCutsceneAsset?.RootAction;
            if (dragged == null || dragRoot == null)
            {
                builder.AppendLine("  - Drag marker: none");
            }
            else
            {
                var target = outliner.DragTarget;
                string draggedPath = CutsceneActionTree.GetPath(dragRoot, dragged);
                string containerPath = target.Container != null ? CutsceneActionTree.GetPath(dragRoot, target.Container) : null;
                builder.AppendLine($"  - Drag marker: dragging {draggedPath ?? "<unknown>"}; zone {target.Kind}; reference row {target.ReferenceRow}; container {containerPath ?? "<none>"}; index {target.Index}; marker depth {target.MarkerDepth}; accepted: {target.Accepted}; refusal: {target.Refusal ?? "<none>"}");
            }

            builder.AppendLine($"  - Outliner status: {outliner.StatusText}");
        }

        builder.AppendLine($"  - Outliner linked to the active document: {document != null && ReferenceEquals(_cutsceneOutlinerPanel?.Document, document)} (linked: {_cutsceneOutlinerPanel?.Document != null})");
        builder.AppendLine($"  - Details linked to the active document: {document != null && ReferenceEquals(_cutsceneDetailsPanel?.Document, document)} (linked: {_cutsceneDetailsPanel?.Document != null})");
    }

    private static void AppendCutsceneTreePlan(StringBuilder builder, CasaEngine.Framework.Cutscenes.CutsceneActionData action, string path)
    {
        builder.AppendLine($"    {path} | {action.Type} | {CutsceneActionSummary.Describe(action)}");
        var children = CutsceneActionCatalog.GetChildren(action);
        for (int index = 0; index < children.Count; index++)
        {
            AppendCutsceneTreePlan(builder, children[index], $"{path}.actions[{index}]");
        }
    }

    private void AppendCutscenePreviewDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetCutsceneAssetInspectorPanel(activeDocumentPanelId, out var cutscenePanel))
        {
            return;
        }

        builder.AppendLine($"Cutscene preview (play started: {_automationCutscenePlayStarted}):");
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  - Transport options: seek [{string.Join(", ", Array.ConvertAll(_automationOptions.CutscenePreviewSeekSeconds, value => value.ToString(CultureInfo.InvariantCulture)))}]; step {_automationOptions.CutscenePreviewStepFrames}; stop {_automationOptions.CutscenePreviewStop}; resume {_automationOptions.CutscenePreviewResume}{(_automationOptions.CutscenePreviewResume && _automationOptions.CutscenePreviewStop ? " (ignored: stop is requested)" : string.Empty)}; sound {_automationOptions.CutscenePreviewSound} ({_automationCutsceneSoundResult ?? "<none>"}); input '{_automationOptions.CutscenePreviewInput ?? "<none>"}'{(_automationOptions.CutscenePreviewInput != null && _automationOptions.CutscenePreviewStop ? " (ignored: stop is requested)" : string.Empty)} ({_automationCutsceneInputResult ?? "<none>"}); edit after transport {_automationOptions.CutsceneEditAfterTransport}; last: {_automationCutsceneTransportResult ?? "<none>"}"));
        var state = cutscenePanel.GetAutomationStateSnapshot();
        for (int index = 0; index < state.Count; index++)
        {
            builder.AppendLine($"  - {state[index]}");
        }

        _cutsceneTimelinePanel?.AppendAutomationState(builder);
        builder.AppendLine($"Editor current world: {_editorRuntime?.GameManager.CurrentWorld?.Name ?? "<none>"}");
    }

    /// <summary>
    /// ADR-0093 P9: the material, particle, UI screen and sound assets go through <c>asset.open</c>; a world, an entity
    /// asset (ADR-0145, plan P4: it also opens an uncatalogued <c>.entity</c>) and the other asset types keep the editor's own
    /// route (<c>world.open</c> answers later, and <c>asset.open</c> has a closed list).
    /// </summary>
    private bool TryOpenAutomationAsset(string fullPath, string relativePath)
    {
        string assetType = AssetInfo.InferAssetType(fullPath);
        if (!EditorRemoteAssetTypes.IsAutomationOpenable(assetType))
        {
            return TryOpenEditorAsset(fullPath);
        }

        if (TryRunAutomationCommand("asset.open", new { asset = relativePath.Replace('\\', '/') }, out _, out string error))
        {
            return true;
        }

        ReportAutomationFailure($"[Automation] asset.open refused '{relativePath}': {error}");
        return false;
    }

    private void TryOpenStartupAssetIfRequested()
    {
        if (_startupAssetOpenAttempted
            || _automationOptions.HasAutomation
            || string.IsNullOrWhiteSpace(_automationOptions.OpenAssetPath))
        {
            return;
        }

        _startupAssetOpenAttempted = true;

        // ADR-0093 P11 and A3: the startup --open-asset follows the automation path rule.
        if (!TryResolveAutomationProjectPath(_automationOptions.OpenAssetPath, out string fullPath, out _, out string pathError))
        {
            Logs.WriteWarning($"Unable to open startup asset '{_automationOptions.OpenAssetPath}': {pathError}");
            return;
        }

        if (!TryOpenEditorAsset(fullPath))
        {
            Logs.WriteWarning($"Unable to open startup asset '{_automationOptions.OpenAssetPath}' (resolved='{fullPath}').");
        }
    }

    private void TryApplyAutomationParticleAssetCreate(TimeSpan totalGameTime)
    {
        if (_automationParticleCreateAttempted || string.IsNullOrWhiteSpace(_automationOptions.CreateParticleAssetFolder))
        {
            return;
        }

        _automationParticleCreateAttempted = true;
        if (!TryParseParticlePreset(_automationOptions.CreateParticlePresetName, out var presetKind))
        {
            ReportAutomationFailure($"[Automation] Unknown particle preset '{_automationOptions.CreateParticlePresetName}'.");
            return;
        }

        ApplyAutomationProjectDirectory();
        if (!TryResolveAutomationProjectPath(_automationOptions.CreateParticleAssetFolder, out string folderPath, out string folderRelativePath, out string pathError))
        {
            ReportAutomationFailure($"[Automation] Unable to create particle asset in '{_automationOptions.CreateParticleAssetFolder}': {pathError}");
            return;
        }

        if (!Directory.Exists(folderPath))
        {
            ReportAutomationFailure($"[Automation] Unable to create particle asset in '{_automationOptions.CreateParticleAssetFolder}': Cannot create particle asset because folder '{folderPath}' does not exist.");
            return;
        }

        // ADR-0093 P9: particle.create, under the unique name the content browser would choose.
        string assetName = Path.GetFileNameWithoutExtension(CreateUniqueParticleAssetPath(folderPath, presetKind));
        if (!TryRunAutomationCommand(
                "particle.create",
                new { name = assetName, folder = folderRelativePath.Replace('\\', '/'), preset = _automationOptions.CreateParticlePresetName },
                out var created,
                out string errorMessage))
        {
            ReportAutomationFailure($"[Automation] Unable to create particle asset in '{_automationOptions.CreateParticleAssetFolder}': {errorMessage}");
            return;
        }

        string relativePath = created.GetProperty("file").GetString()!.Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, relativePath);
        _automationParticleAssetCreated = true;
        _automationCreatedParticleAssetFullPath = fullPath;
        _automationCreatedParticleAssetRelativePath = relativePath;
        RecordAutomationWrittenFile(fullPath);
        _ = GetOrCreateContentBrowserContent();
        _contentBrowserPanel?.Refresh();

        if (TryOpenAutomationAsset(fullPath, relativePath))
        {
            _automationAssetOpened = true;
            _automationAssetOpenedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Created and opened particle asset='{relativePath}' preset='{presetKind}'");
            return;
        }

        ReportAutomationFailure($"[Automation] Created particle asset='{relativePath}' but failed to open it.");
    }

    private void TryApplyAutomationMaterialEdit(TimeSpan totalGameTime)
    {
        if (_automationMaterialEditAttempted
            || string.IsNullOrWhiteSpace(_automationOptions.SetMaterialPropertyKey)
            || string.IsNullOrWhiteSpace(_automationOptions.SetMaterialPropertyValue))
        {
            return;
        }

        if (!TryGetActiveMaterialInspectorPanel(out var inspectorPanel))
        {
            return;
        }

        _automationMaterialEditAttempted = true;
        if (!TrySnapshotAutomationEditableFile(inspectorPanel, out string snapshotError))
        {
            ReportAutomationFailure($"[Automation] Refused to update material property '{_automationOptions.SetMaterialPropertyKey}': {snapshotError}");
            return;
        }

        // ADR-0093 P9 and P13: material.set_property (the bounds of P5, the material history) then material.save.
        string materialAsset = inspectorPanel.LoadedRelativePath.Replace('\\', '/');
        string statusMessage = null;
        if (TryRunAutomationCommand(
                "material.set_property",
                new { asset = materialAsset, property = _automationOptions.SetMaterialPropertyKey, value = _automationOptions.SetMaterialPropertyValue },
                out _,
                out statusMessage)
            && TryRunAutomationCommand("material.save", new { asset = materialAsset }, out _, out statusMessage))
        {
            RecordAutomationWrittenFile(Path.Combine(EngineEnvironment.ProjectPath, inspectorPanel.LoadedRelativePath));
            if (TryGetMaterialInspectorPanelId(inspectorPanel, out var panelId))
            {
                UpdateDockPanelTitle(panelId, GetMaterialDocumentTitle(panelId));
            }

            _automationMaterialEdited = true;
            _automationMaterialEditedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Updated material property '{_automationOptions.SetMaterialPropertyKey}'='{_automationOptions.SetMaterialPropertyValue}'");
            return;
        }

        ReportAutomationFailure($"[Automation] Failed to update material property '{_automationOptions.SetMaterialPropertyKey}': {statusMessage}");
    }

    private void TryApplyAutomationTextureEdit(TimeSpan totalGameTime)
    {
        string key = _automationOptions.SetTextureSamplerKey;
        string value = _automationOptions.SetTextureSamplerValue;
        if (_automationTextureEditAttempted
            || string.IsNullOrWhiteSpace(key)
            || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (_automationAssetOpenAttempted && !_automationAssetOpened)
        {
            // The open failure is already reported ("Unable to open asset"); there is no document to edit.
            _automationTextureEditAttempted = true;
            ReportAutomationFailure($"[Automation] Refused to update texture sampler '{key}': the texture asset was not opened.");
            return;
        }

        if (!TryFindAutomationTextureDocumentPanel(out string panelId, out var texturePanel))
        {
            return;
        }

        _automationTextureEditAttempted = true;
        if (!TrySnapshotAutomationEditableFile(texturePanel, out string snapshotError))
        {
            ReportAutomationFailure($"[Automation] Refused to update texture sampler '{key}': {snapshotError}");
            return;
        }

        if (!texturePanel.TryApplySamplerEdit(key, value, out string errorMessage)
            || !texturePanel.TrySaveLoadedAsset(out errorMessage))
        {
            ReportAutomationFailure($"[Automation] Failed to update texture sampler '{key}'='{value}': {errorMessage}");
            return;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Texture, panelId));
        UpdateDockPanelTitle(panelId, GetTextureDocumentTitle(panelId));

        // What the diagnostics report is read back from the saved file, not echoed from the request.
        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, texturePanel.LoadedRelativePath);
        RecordAutomationWrittenFile(fullPath);
        if (!TextureAssetDocument.TryReadSamplerValue(fullPath, key, out string readBack))
        {
            ReportAutomationFailure($"[Automation] Failed to update texture sampler '{key}'='{value}': the saved file has no such field.");
            return;
        }

        _automationTextureEditResult = $"{key.Trim().ToLowerInvariant()}={readBack}";
        _automationTextureEdited = true;
        _automationTextureEditedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Updated texture sampler '{key}'='{value}' (saved file: {_automationTextureEditResult})");
    }

    private bool TryFindAutomationTextureDocumentPanel(out string panelId, out TextureAssetDocumentPanel texturePanel)
    {
        string fullPath = ResolveAutomationAssetPath(_automationOptions.OpenAssetPath ?? string.Empty);
        foreach (var pair in _textureDocumentPanels)
        {
            if (!string.IsNullOrWhiteSpace(pair.Value.LoadedRelativePath)
                && string.Equals(Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, pair.Value.LoadedRelativePath)), fullPath, StringComparison.OrdinalIgnoreCase))
            {
                panelId = pair.Key;
                texturePanel = pair.Value;
                return true;
            }
        }

        panelId = null;
        texturePanel = null;
        return false;
    }

    private void TryApplyAutomationStaticModelEdit(TimeSpan totalGameTime)
    {
        string meshIndexText = _automationOptions.SetStaticModelMaterialMeshIndex;
        string materialIdText = _automationOptions.SetStaticModelMaterialId;
        if (_automationStaticModelEditAttempted
            || string.IsNullOrWhiteSpace(meshIndexText)
            || string.IsNullOrWhiteSpace(materialIdText))
        {
            return;
        }

        if (_automationAssetOpenAttempted && !_automationAssetOpened)
        {
            // The open failure is already reported ("Unable to open asset"); there is no document to edit.
            _automationStaticModelEditAttempted = true;
            ReportAutomationFailure($"[Automation] Refused to update static model material '{meshIndexText}': the static model asset was not opened.");
            return;
        }

        if (!TryFindAutomationStaticModelDocumentPanel(out string panelId, out var staticModelPanel))
        {
            return;
        }

        _automationStaticModelEditAttempted = true;
        if (!TrySnapshotAutomationEditableFile(staticModelPanel, out string snapshotError))
        {
            ReportAutomationFailure($"[Automation] Refused to update static model material '{meshIndexText}': {snapshotError}");
            return;
        }

        if (!staticModelPanel.TryApplyMaterialEdit(meshIndexText, materialIdText, out string errorMessage)
            || !staticModelPanel.TrySaveLoadedAsset(out errorMessage))
        {
            ReportAutomationFailure($"[Automation] Failed to update static model material '{meshIndexText}'='{materialIdText}': {errorMessage}");
            return;
        }

        _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, panelId));
        UpdateDockPanelTitle(panelId, GetStaticModelDocumentTitle(panelId));

        // What the diagnostics report is read back from the saved file, not echoed from the request.
        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, staticModelPanel.LoadedRelativePath);
        RecordAutomationWrittenFile(fullPath);
        if (!int.TryParse(meshIndexText.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int meshIndex)
            || !StaticModelAssetDocument.TryReadMeshMaterialId(fullPath, meshIndex, out Guid readBack))
        {
            ReportAutomationFailure($"[Automation] Failed to update static model material '{meshIndexText}'='{materialIdText}': the saved file has no such mesh.");
            return;
        }

        _automationStaticModelEditResult = $"mesh {meshIndex} material_asset_id={readBack:D}";
        _automationStaticModelEdited = true;
        _automationStaticModelEditedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Updated static model material '{meshIndexText}'='{materialIdText}' (saved file: {_automationStaticModelEditResult})");
    }

    private bool TryFindAutomationStaticModelDocumentPanel(out string panelId, out StaticModelAssetDocumentPanel staticModelPanel)
    {
        string fullPath = ResolveAutomationAssetPath(_automationOptions.OpenAssetPath ?? string.Empty);
        foreach (var pair in _staticModelDocumentPanels)
        {
            if (!string.IsNullOrWhiteSpace(pair.Value.LoadedRelativePath)
                && string.Equals(Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, pair.Value.LoadedRelativePath)), fullPath, StringComparison.OrdinalIgnoreCase))
            {
                panelId = pair.Key;
                staticModelPanel = pair.Value;
                return true;
            }
        }

        panelId = null;
        staticModelPanel = null;
        return false;
    }

    private void TryApplyAutomationScreenEdit(TimeSpan totalGameTime)
    {
        if (_automationScreenEditAttempted
            || string.IsNullOrWhiteSpace(_automationOptions.SetScreenPropertyNodeName)
            || string.IsNullOrWhiteSpace(_automationOptions.SetScreenPropertyName))
        {
            return;
        }

        if (_editorContext.ActiveDocument?.Kind != EditorDocumentKind.UIScreen
            || string.IsNullOrWhiteSpace(_editorContext.ActiveDocument.Id)
            || !_screenPreviewPanels.TryGetValue(_editorContext.ActiveDocument.Id, out var previewPanel))
        {
            return;
        }

        _automationScreenEditAttempted = true;

        var node = previewPanel.CurrentDocument?.Root != null
            ? FindAutomationScreenNode(previewPanel.CurrentDocument.Root, _automationOptions.SetScreenPropertyNodeName)
            : null;
        if (node == null)
        {
            ReportAutomationFailure($"[Automation] Screen node '{_automationOptions.SetScreenPropertyNodeName}' or property '{_automationOptions.SetScreenPropertyName}' not found.");
            return;
        }

        string propertyName = _automationOptions.SetScreenPropertyName;
        string oldValue = node.TryGetProperty(propertyName, out var existing) ? existing?.SerializedValue : null;
        string screenError = "the active screen has no asset id";

        // ADR-0093 P9 and P12: screen.set_property, the panel's own command stack (undoable, marks the screen
        // modified), restricted to the inspector's property registry.
        if (!TryGetAssetIdFromPanelId(EditorPanelIds.UIScreenDocumentPrefix, _editorContext.ActiveDocument.Id, out Guid screenAssetId)
            || !TryRunAutomationCommand(
                "screen.set_property",
                new { asset = screenAssetId.ToString(), node = node.Id.Value.ToString(), property = propertyName, value = _automationOptions.SetScreenPropertyValue },
                out _,
                out screenError))
        {
            ReportAutomationFailure($"[Automation] Refused to update screen property '{_automationOptions.SetScreenPropertyNodeName}.{propertyName}': {screenError}");
            return;
        }

        _automationScreenEdited = true;
        _automationScreenEditedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Updated screen property '{_automationOptions.SetScreenPropertyNodeName}.{propertyName}' from '{oldValue ?? "(none)"}' to '{_automationOptions.SetScreenPropertyValue}'");
    }

    private static UIScreenNode FindAutomationScreenNode(UIScreenNode node, string name)
    {
        if (string.Equals(node.Name, name, StringComparison.Ordinal))
        {
            return node;
        }

        foreach (var child in node.Children)
        {
            var found = FindAutomationScreenNode(child, name);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// <c>--save-project</c> automation (T4.4, D13): records each open screen panel's document instance and
    /// dirty state, calls <see cref="SaveCurrentProject"/> once (together with the other dirty documents it
    /// already saves), then waits 60 further calls (frames) before logging, per panel, whether it is still
    /// dirty and whether it kept the same document instance. Unlike the material/particle automation
    /// options, this one snapshots and restores no file: proving the save reaches disk is exactly its
    /// point, so undoing it would defeat the option, and any real launch that uses it is expected to run
    /// under its own external restore (B6, main session).
    /// </summary>
    private void TryApplyAutomationSaveProject(TimeSpan totalGameTime)
    {
        if (_automationSaveProjectLogged || !_automationOptions.SaveProject)
        {
            return;
        }

        if (!_automationSaveProjectAttempted)
        {
            _automationSaveProjectAttempted = true;
            _automationSaveProjectRecords = new List<AutomationSaveProjectRecord>();
            foreach (var pair in _screenPreviewPanels)
            {
                var context = new EditorHistoryContext(EditorHistoryContextKind.UIScreen, pair.Key);
                _automationSaveProjectRecords.Add(new AutomationSaveProjectRecord(
                    pair.Key,
                    GetScreenDocumentTitle(pair.Key),
                    pair.Value.CurrentDocument,
                    _editorDirtyState.IsDirty(context)));
            }

            // ADR-0093 P9: project.save, which also reports a world left unsaved.
            if (!TryRunAutomationCommand("project.save", null, out _, out string saveError))
            {
                ReportAutomationFailure($"[Automation] project.save failed: {saveError}");
            }

            _automationSaveProjectFramesRemaining = 60;
            return;
        }

        if (_automationSaveProjectFramesRemaining > 0)
        {
            _automationSaveProjectFramesRemaining--;
            return;
        }

        foreach (var record in _automationSaveProjectRecords)
        {
            bool sameDocumentInstance = _screenPreviewPanels.TryGetValue(record.PanelId, out var previewPanel)
                && ReferenceEquals(previewPanel.CurrentDocument, record.DocumentBeforeSave);
            bool stillDirty = _editorDirtyState.IsDirty(new EditorHistoryContext(EditorHistoryContextKind.UIScreen, record.PanelId));
            ReportAutomationStep(!stillDirty,
                $"[Automation] Screen '{record.Title}' after save: dirty={stillDirty}, same document instance={sameDocumentInstance}");
        }

        _automationSaveProjectLogged = true;
        _automationSaveProjectLoggedAt = totalGameTime;
    }

    private void TryApplyAutomationParticleEdit(TimeSpan totalGameTime)
    {
        if (_automationParticleEditAttempted
            || string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyKey)
            || string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyValue))
        {
            return;
        }

        if (!TryGetActiveParticleInspectorPanel(out var inspectorPanel))
        {
            return;
        }

        _automationParticleEditAttempted = true;
        if (!TrySnapshotAutomationEditableFile(inspectorPanel, out string snapshotError))
        {
            ReportAutomationFailure($"[Automation] Refused to update particle property '{_automationOptions.SetParticlePropertyKey}': {snapshotError}");
            return;
        }

        // ADR-0093 P9 and P13: particle.set_property (the bounds of P5, the particle history) then particle.save.
        string particleAsset = inspectorPanel.LoadedRelativePath.Replace('\\', '/');
        string statusMessage = null;
        if (TryRunAutomationCommand(
                "particle.set_property",
                new { asset = particleAsset, property = _automationOptions.SetParticlePropertyKey, value = _automationOptions.SetParticlePropertyValue },
                out _,
                out statusMessage)
            && TryRunAutomationCommand("particle.save", new { asset = particleAsset }, out _, out statusMessage))
        {
            RecordAutomationWrittenFile(Path.Combine(EngineEnvironment.ProjectPath, inspectorPanel.LoadedRelativePath));
            if (TryGetParticleInspectorPanelId(inspectorPanel, out var panelId))
            {
                UpdateDockPanelTitle(panelId, GetParticleDocumentTitle(panelId));
            }

            _automationParticleEdited = true;
            _automationParticleEditedAt = totalGameTime;
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                $"[Automation] Updated particle property '{_automationOptions.SetParticlePropertyKey}'='{_automationOptions.SetParticlePropertyValue}'");
            return;
        }

        ReportAutomationFailure($"[Automation] Failed to update particle property '{_automationOptions.SetParticlePropertyKey}': {statusMessage}");
    }

    private void TryApplyAutomationParticleUndoRedo(TimeSpan totalGameTime)
    {
        if (_automationParticleUndoRedoAttempted || !_automationOptions.ParticleUndoRedoSmoke)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyKey) && !_automationParticleEdited)
        {
            return;
        }

        if (!TryGetActiveParticleInspectorPanel(out var inspectorPanel)
            || !TryGetParticleInspectorPanelId(inspectorPanel, out var panelId))
        {
            return;
        }

        _automationParticleUndoRedoAttempted = true;
        var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId);
        _editorHistory.SetActiveContext(historyContext);
        _automationParticleUndoSucceeded = _editorHistory.Undo();
        _automationParticleRedoSucceeded = _automationParticleUndoSucceeded && _editorHistory.Redo();
        _automationParticleUndoRedoAt = totalGameTime;

        ReportAutomationStep(_automationParticleUndoSucceeded && _automationParticleRedoSucceeded,
            $"[Automation] Particle undo/redo smoke undo={_automationParticleUndoSucceeded} redo={_automationParticleRedoSucceeded}");
    }

    private void TryApplyAutomationParticleDrop(TimeSpan totalGameTime)
    {
        if (_automationParticleDropAttempted || string.IsNullOrWhiteSpace(_automationOptions.DropParticleAssetPath))
        {
            return;
        }

        var world = _editorRuntime?.GameManager.CurrentWorld;
        if (world == null)
        {
            return;
        }

        _automationParticleDropAttempted = true;
        var entity = _editorSelection.SelectedEntity ?? FindAutomationEntity(world);
        if (entity == null)
        {
            ReportAutomationFailure($"[Automation] Unable to drop particle asset because no entity is selected.");
            return;
        }

        if (!TryResolveAutomationProjectPath(_automationOptions.DropParticleAssetPath, out string fullPath, out _, out string pathError))
        {
            ReportAutomationFailure($"[Automation] Unable to resolve particle asset drop '{_automationOptions.DropParticleAssetPath}': {pathError}");
            return;
        }

        if (!TryResolveAutomationAssetInfo(fullPath, Constants.FileNameExtensions.Particle, out var assetInfo, out string resolveError))
        {
            ReportAutomationFailure($"[Automation] Unable to resolve particle asset drop '{_automationOptions.DropParticleAssetPath}': {resolveError}");
            return;
        }

        // ADR-0093 P9: particle.drop (one undoable world change), then the dropped component is selected as before.
        if (!TryRunAutomationCommand("particle.drop", new { entity_id = entity.Id, asset = assetInfo.Id.ToString() }, out _, out string dropError))
        {
            ReportAutomationFailure($"[Automation] Unable to drop particle asset '{assetInfo.FileName}' on entity='{entity.Name}': {dropError}");
            return;
        }

        var dropped = entity.GetComponent<ParticleSystemComponent>();
        if (dropped != null)
        {
            SelectAutomationParticleDropTarget(entity, dropped);
        }

        _automationParticleDropped = true;
        _automationParticleDroppedAt = totalGameTime;
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Dropped particle asset '{assetInfo.FileName}' on entity='{entity.Name}'");
    }

    private void SelectAutomationParticleDropTarget(Entity entity, ParticleSystemComponent component)
    {
        _editorSelection.SetSelectedEntity(entity);
        _editorSelection.SetSelectedComponent(component);
        SynchronizeAutomationWorldViewportSelection();
    }

    private bool TrySnapshotAutomationEditableFile(MaterialAssetInspectorPanel inspectorPanel, out string errorMessage)
    {
        errorMessage = null;

        if (inspectorPanel.LoadedMaterialAsset == null || string.IsNullOrWhiteSpace(inspectorPanel.LoadedRelativePath))
        {
            errorMessage = "no loaded material file is associated with the active inspector.";
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, inspectorPanel.LoadedRelativePath);
        if (_automationEditedFileSnapshots.ContainsKey(fullPath))
        {
            return true;
        }

        if (!File.Exists(fullPath))
        {
            errorMessage = $"unable to snapshot '{fullPath}' because the file does not exist.";
            return false;
        }

        _automationEditedFileSnapshots.Add(fullPath, File.ReadAllText(fullPath));
        _automationEditedFilesRestored = false;
        return true;
    }

    private bool TrySnapshotAutomationEditableFile(TextureAssetDocumentPanel texturePanel, out string errorMessage)
    {
        errorMessage = null;

        if (texturePanel.Document == null || string.IsNullOrWhiteSpace(texturePanel.LoadedRelativePath))
        {
            errorMessage = "no loaded texture file is associated with the document.";
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, texturePanel.LoadedRelativePath);
        if (_automationEditedFileByteSnapshots.ContainsKey(fullPath))
        {
            return true;
        }

        if (!File.Exists(fullPath))
        {
            errorMessage = $"unable to snapshot '{fullPath}' because the file does not exist.";
            return false;
        }

        // As bytes, like the static model snapshot below, so that the restore gives back a byte order mark too.
        _automationEditedFileByteSnapshots.Add(fullPath, File.ReadAllBytes(fullPath));
        _automationEditedFilesRestored = false;
        return true;
    }

    /// <summary>
    /// The file is snapshotted as bytes, not as text: a text round trip would not give back a byte order mark or a different
    /// encoding, and the restore must leave the file identical.
    /// </summary>
    private bool TrySnapshotAutomationEditableFile(StaticModelAssetDocumentPanel staticModelPanel, out string errorMessage)
    {
        errorMessage = null;

        if (staticModelPanel.Document == null || string.IsNullOrWhiteSpace(staticModelPanel.LoadedRelativePath))
        {
            errorMessage = "no loaded static model file is associated with the document.";
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, staticModelPanel.LoadedRelativePath);
        if (_automationEditedFileByteSnapshots.ContainsKey(fullPath))
        {
            return true;
        }

        if (!File.Exists(fullPath))
        {
            errorMessage = $"unable to snapshot '{fullPath}' because the file does not exist.";
            return false;
        }

        _automationEditedFileByteSnapshots.Add(fullPath, File.ReadAllBytes(fullPath));
        _automationEditedFilesRestored = false;
        return true;
    }

    private bool TrySnapshotAutomationEditableFile(ParticleAssetInspectorPanel inspectorPanel, out string errorMessage)
    {
        errorMessage = null;

        if (inspectorPanel.LoadedParticleAsset == null || string.IsNullOrWhiteSpace(inspectorPanel.LoadedRelativePath))
        {
            errorMessage = "no loaded particle file is associated with the active inspector.";
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, inspectorPanel.LoadedRelativePath);
        if (_automationEditedFileSnapshots.ContainsKey(fullPath))
        {
            return true;
        }

        if (!File.Exists(fullPath))
        {
            errorMessage = $"unable to snapshot '{fullPath}' because the file does not exist.";
            return false;
        }

        _automationEditedFileSnapshots.Add(fullPath, File.ReadAllText(fullPath));
        _automationEditedFilesRestored = false;
        return true;
    }

    private void RestoreAutomationEditedFilesIfNeeded()
    {
        if (_automationEditedFilesRestored
            || (_automationEditedFileSnapshots.Count == 0 && _automationEditedFileByteSnapshots.Count == 0))
        {
            return;
        }

        foreach (var pair in _automationEditedFileByteSnapshots)
        {
            string fullPath = pair.Key;
            if (!IsAutomationFileUnchangedSinceWrite(fullPath))
            {
                continue;
            }

            if (!File.Exists(fullPath) || !File.ReadAllBytes(fullPath).AsSpan().SequenceEqual(pair.Value))
            {
                File.WriteAllBytes(fullPath, pair.Value);
            }

            ReloadRestoredAutomationAsset(fullPath);
        }

        foreach (var pair in _automationEditedFileSnapshots)
        {
            string fullPath = pair.Key;
            string originalContent = pair.Value;
            if (!IsAutomationFileUnchangedSinceWrite(fullPath))
            {
                continue;
            }

            if (!File.Exists(fullPath) || !string.Equals(File.ReadAllText(fullPath), originalContent, StringComparison.Ordinal))
            {
                File.WriteAllText(fullPath, originalContent);
            }

            ReloadRestoredAutomationAsset(fullPath);
        }

        _automationEditedFilesRestored = true;
    }

    private void DeleteAutomationCreatedParticleAssetIfNeeded()
    {
        if (!_automationOptions.ExitAfterCapture
            || !_automationParticleAssetCreated
            || string.IsNullOrWhiteSpace(_automationCreatedParticleAssetFullPath)
            || string.IsNullOrWhiteSpace(_automationCreatedParticleAssetRelativePath)
            || !IsAutomationFileUnchangedSinceWrite(_automationCreatedParticleAssetFullPath))
        {
            return;
        }

        var assetInfo = AssetCatalog.GetByFileName(_automationCreatedParticleAssetRelativePath)
                        ?? AssetCatalog.GetByFileName(_automationCreatedParticleAssetRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (assetInfo != null)
        {
            EditorAssetCatalogService.Remove(assetInfo.Id);
        }
        else if (File.Exists(_automationCreatedParticleAssetFullPath))
        {
            File.Delete(_automationCreatedParticleAssetFullPath);
        }

        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Automation] Deleted created particle asset='{_automationCreatedParticleAssetRelativePath}'");
    }

    private void ReloadRestoredAutomationAsset(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return;
        }

        string relativePath = NormalizeRelativePath(Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath));
        if (relativePath.EndsWith(Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
            {
                if (string.IsNullOrWhiteSpace(particleInspectorPanel.LoadedRelativePath))
                {
                    continue;
                }

                if (!string.Equals(NormalizeRelativePath(particleInspectorPanel.LoadedRelativePath), relativePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (particleInspectorPanel.ReloadFromDisk()
                    && TryGetParticleInspectorPanelId(particleInspectorPanel, out var panelId))
                {
                    var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Particle, panelId);
                    _editorHistory.Clear(historyContext);
                    _editorDirtyState.MarkSaved(historyContext);
                    UpdateDockPanelTitle(panelId, GetParticleDocumentTitle(panelId));
                }
            }

            if (_editorRuntime == null)
            {
                return;
            }

            Guid particleAssetId = ResolveCatalogParticleAssetId(relativePath);
            if (particleAssetId == Guid.Empty)
            {
                return;
            }

            _editorRuntime.ReloadParticleAsset(particleAssetId);
            Logs.WriteInfo($"[Automation] Restored edited particle '{relativePath}' after diagnostics capture.");
            return;
        }

        if (relativePath.EndsWith(Constants.FileNameExtensions.StaticModel, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var pair in _staticModelDocumentPanels)
            {
                var staticModelPanel = pair.Value;
                if (string.IsNullOrWhiteSpace(staticModelPanel.LoadedRelativePath)
                    || !string.Equals(NormalizeRelativePath(staticModelPanel.LoadedRelativePath), relativePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (staticModelPanel.ReloadFromDisk())
                {
                    _editorHistory.Clear(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, pair.Key));
                    _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.StaticModel, pair.Key));
                    UpdateDockPanelTitle(pair.Key, GetStaticModelDocumentTitle(pair.Key));
                }
            }

            Logs.WriteInfo($"[Automation] Restored edited static model '{relativePath}' after diagnostics capture.");
            return;
        }

        if (relativePath.EndsWith(Constants.FileNameExtensions.Texture, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var pair in _textureDocumentPanels)
            {
                var texturePanel = pair.Value;
                if (string.IsNullOrWhiteSpace(texturePanel.LoadedRelativePath)
                    || !string.Equals(NormalizeRelativePath(texturePanel.LoadedRelativePath), relativePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (texturePanel.ReloadFromDisk())
                {
                    _editorHistory.Clear(new EditorHistoryContext(EditorHistoryContextKind.Texture, pair.Key));
                    _editorDirtyState.MarkSaved(new EditorHistoryContext(EditorHistoryContextKind.Texture, pair.Key));
                    UpdateDockPanelTitle(pair.Key, GetTextureDocumentTitle(pair.Key));
                }
            }

            Logs.WriteInfo($"[Automation] Restored edited texture '{relativePath}' after diagnostics capture.");
            return;
        }

        if (!relativePath.EndsWith(".material", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var materialInspectorPanel in _materialInspectorPanels.Values)
        {
            if (string.IsNullOrWhiteSpace(materialInspectorPanel.LoadedRelativePath))
            {
                continue;
            }

            if (!string.Equals(NormalizeRelativePath(materialInspectorPanel.LoadedRelativePath), relativePath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (materialInspectorPanel.ReloadFromDisk()
                && TryGetMaterialInspectorPanelId(materialInspectorPanel, out var panelId))
            {
                var historyContext = new EditorHistoryContext(EditorHistoryContextKind.Material, panelId);
                _editorHistory.Clear(historyContext);
                _editorDirtyState.MarkSaved(historyContext);
                UpdateDockPanelTitle(panelId, GetMaterialDocumentTitle(panelId));
            }
        }

        if (_editorRuntime == null)
        {
            return;
        }

        Guid materialAssetId = ResolveCatalogMaterialAssetId(relativePath);
        if (materialAssetId == Guid.Empty)
        {
            return;
        }

        _editorRuntime.ReloadMaterialAsset(materialAssetId);
        Logs.WriteInfo($"[Automation] Restored edited material '{relativePath}' after diagnostics capture.");
    }

    private static string ResolveAutomationAssetPath(string assetPath)
    {
        if (Path.IsPathRooted(assetPath))
        {
            return Path.GetFullPath(assetPath);
        }

        return Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, assetPath));
    }

    private static bool TryResolveAutomationAssetInfo(string fullPath, string expectedExtension, out AssetInfo assetInfo, out string errorMessage)
    {
        assetInfo = null!;
        errorMessage = string.Empty;

        if (!File.Exists(fullPath))
        {
            errorMessage = $"file does not exist at '{fullPath}'.";
            return false;
        }

        if (!Path.GetExtension(fullPath).Equals(expectedExtension, StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = $"expected extension '{expectedExtension}'.";
            return false;
        }

        string projectPath = EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            errorMessage = "project path is not available.";
            return false;
        }

        string normalizedProjectPath = Path.GetFullPath(projectPath);
        string normalizedFullPath = Path.GetFullPath(fullPath);
        string projectRootWithSeparator = normalizedProjectPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!normalizedFullPath.StartsWith(projectRootWithSeparator, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedFullPath, normalizedProjectPath, StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = "asset is outside the project directory.";
            return false;
        }

        string relativePath = Path.GetRelativePath(normalizedProjectPath, normalizedFullPath);
        assetInfo = AssetCatalog.GetByFileName(relativePath)
            ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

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

        if (assetInfo != null)
        {
            return true;
        }

        errorMessage = $"asset catalog entry not found for '{relativePath}'.";
        return false;
    }

    private static string NormalizeAssetPath(string path)
    {
        return path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
    }

    private bool TryApplyAutomationSelection()
    {
        var world = _editorRuntime?.GameManager.CurrentWorld;
        if (world == null)
        {
            return false;
        }

        var entity = FindAutomationEntity(world);
        if (entity == null)
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
                $"[Automation] Entity not found: '{_automationOptions.EntityName ?? "<first>"}' index={_automationOptions.EntityIndex}");
            return false;
        }

        var component = FindAutomationComponent(entity);
        bool selectionChanged = !ReferenceEquals(_editorSelection.SelectedEntity, entity)
            || (component != null && !ReferenceEquals(_editorSelection.SelectedComponent, component));

        // ADR-0093 P9: the selection goes through selection.set, with the ids the name and index lookup found.
        if (!TryRunAutomationCommand("selection.set", new { entity_id = entity.Id, component_id = component?.Id }, out _, out string selectError))
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
                $"[Automation] Unable to select entity='{entity.Name}': {selectError}");
            return false;
        }

        if (component != null)
        {
            if (selectionChanged)
            {
                EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
                    $"[Automation] Selected entity='{entity.Name}', component='{component.GetType().Name}'");
            }
        }
        else if (!string.IsNullOrWhiteSpace(_automationOptions.ComponentName))
        {
            ReportAutomationFailure($"[Automation] Component not found on entity='{entity.Name}': '{_automationOptions.ComponentName}'");
        }

        SynchronizeAutomationWorldViewportSelection();
        return true;
    }

    private void SynchronizeAutomationWorldViewportSelection()
    {
        if (!_automationOptions.HasAutomation)
        {
            return;
        }

        _worldViewportPanel?.SetSelectedEntity(GetSelectedWorldEntity());
        _worldViewportPanel?.SetSelectedComponent(_editorSelection.SelectedComponent);
    }

    private Entity FindAutomationEntity(Framework.Scene.World.World world)
    {
        var entities = EnumerateEntities(world.Entities).ToList();
        if (string.IsNullOrWhiteSpace(_automationOptions.EntityName))
        {
            return entities.ElementAtOrDefault(_automationOptions.EntityIndex);
        }

        string expectedName = NormalizeAutomationToken(_automationOptions.EntityName);
        return entities
            .Where(entity => NormalizeAutomationToken(entity.Name) == expectedName)
            .ElementAtOrDefault(_automationOptions.EntityIndex);
    }

    private EntityComponent FindAutomationComponent(Entity entity)
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.ComponentName))
        {
            return null;
        }

        string expectedName = NormalizeAutomationToken(_automationOptions.ComponentName);
        return EnumerateComponents(entity)
            .FirstOrDefault(component => ComponentMatches(component, expectedName));
    }

    /// <summary>The warnings and errors of the engine log (the Logs panel), which the diagnostics buffer does not carry.</summary>
    private void AppendEditorLogDiagnostics(StringBuilder builder)
    {
        builder.AppendLine("Logs:");
        if (_loggerEditor == null)
        {
            return;
        }

        var logEntries = _loggerEditor.Entries;
        for (int i = 0; i < logEntries.Count; i++)
        {
            var entry = logEntries[i];
            if (entry.Verbosity is LogVerbosity.Warning or LogVerbosity.Error)
            {
                builder.AppendLine($"  - {entry.Timestamp:HH:mm:ss.fff} [{entry.Verbosity}] {entry.Message}");
            }
        }
    }

    private void CaptureAutomationDiagnostics()
    {
        string outputPath = ResolveAutomationDiagnosticsPath();
        string outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var entries = EditorDiagnosticsBuffer.GetEntriesSnapshot();
        var builder = new StringBuilder();
        builder.AppendLine("CasaEngine Editor diagnostics");
        builder.AppendLine($"Captured at: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
        builder.AppendLine($"Project: {_automationOptions.ProjectPath}");
        builder.AppendLine($"Open asset: {_automationOptions.OpenAssetPath ?? "<none>"}");
        builder.AppendLine($"Animation clip blend: {_automationAnimationClipBlendResult ?? "<none>"}");
        builder.AppendLine($"Activate panel: {_automationOptions.ActivatePanelId ?? "<none>"}");
        builder.AppendLine($"Logs filter: {_automationOptions.LogsFilter ?? "<none>"}");
        builder.AppendLine($"Content folder: {_automationOptions.ContentBrowserFolderPath ?? "<none>"}");
        builder.AppendLine($"Content scroll: {_automationOptions.ContentBrowserScrollTarget ?? "<none>"}");
        builder.AppendLine($"Dock resize target: {_automationOptions.DockResizeTarget ?? "<none>"}");
        builder.AppendLine($"Dock input drag target: {_automationOptions.DockInputDragTarget ?? "<none>"}");
        builder.AppendLine($"Create particle asset: {_automationOptions.CreateParticleAssetFolder ?? "<none>"}");
        builder.AppendLine($"Create particle preset: {_automationOptions.CreateParticlePresetName ?? "<none>"}");
        builder.AppendLine($"Drop particle asset: {_automationOptions.DropParticleAssetPath ?? "<none>"}");
        builder.AppendLine($"Set particle property: {FormatAutomationParticleEdit()}");
        builder.AppendLine($"Particle undo/redo smoke: {_automationOptions.ParticleUndoRedoSmoke} undo={_automationParticleUndoSucceeded} redo={_automationParticleRedoSucceeded}");
        builder.AppendLine($"Document undo smoke: {_automationOptions.DocumentUndoSmoke} done={_automationDocumentUndoAttempted}");
        builder.AppendLine($"Set material property: {FormatAutomationMaterialEdit()}");
        builder.AppendLine($"Automation texture edit: {FormatAutomationTextureEdit()}");
        builder.AppendLine($"Automation static model edit: {FormatAutomationStaticModelEdit()}");
        builder.AppendLine($"Entity: {_automationOptions.EntityName ?? "<first>"} [{_automationOptions.EntityIndex}]");
        builder.AppendLine($"Component: {_automationOptions.ComponentName ?? "<none>"}");
        string activeDocumentPanelId = GetActiveDocumentPanelId();
        var openDocumentPanelIds = GetOpenDocumentPanelIds();
        builder.AppendLine($"Active document panel: {activeDocumentPanelId ?? "<none>"}");
        builder.AppendLine($"Open document panels: {FormatDocumentPanelIds(openDocumentPanelIds)}");
        AppendWorldViewportDiagnostics(builder);

        if (_automationOptions.PlaySmoke)
        {
            builder.AppendLine("Play smoke:");
            foreach (var result in _automationPlaySmokeResults)
            {
                builder.AppendLine($"  - {result}");
            }
        }

        AppendContentBrowserDiagnostics(builder);
        AppendParticleInspectorDiagnostics(builder, activeDocumentPanelId);
        AppendSpriteInspectorDiagnostics(builder, activeDocumentPanelId);
        AppendCutscenePreviewDiagnostics(builder, activeDocumentPanelId);
        if (IsAutomationCutsceneEditRequested() || _activeCutsceneInspectorPanel != null)
        {
            AppendCutsceneEditorDiagnostics(builder);
        }

        AppendMaterialInspectorDiagnostics(builder, activeDocumentPanelId);
        AppendEntityAssetDiagnostics(builder, activeDocumentPanelId);
        AppendTileMapDiagnostics(builder, activeDocumentPanelId);
        AppendAutomationSelectionDiagnostics(builder);
        builder.AppendLine($"Automation outcome (exit code): {ComputeAutomationExitCode()}");
        AppendEditorLogDiagnostics(builder);
        builder.AppendLine($"Entries: {entries.Count}");
        builder.AppendLine();

        foreach (var entry in entries)
        {
            builder.AppendLine($"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{entry.Verbosity}] {entry.Message}");
        }

        File.WriteAllText(outputPath, builder.ToString());
        EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"[Automation] Diagnostics exported to '{outputPath}'");
    }

    private void AppendWorldViewportDiagnostics(StringBuilder builder)
    {
        if (_worldViewportPanel == null)
        {
            return;
        }

        var viewportStates = _worldViewportPanel.GetAutomationStateSnapshot();
        if (viewportStates.Count == 0)
        {
            return;
        }

        builder.AppendLine("World viewport state:");
        for (int i = 0; i < viewportStates.Count; i++)
        {
            builder.AppendLine($"  - {viewportStates[i]}");
        }
    }

    private void AppendContentBrowserDiagnostics(StringBuilder builder)
    {
        _ = GetOrCreateContentBrowserContent();
        if (_contentBrowserPanel == null)
        {
            return;
        }

        var states = _contentBrowserPanel.GetAutomationStateSnapshot();
        if (states.Count == 0)
        {
            return;
        }

        builder.AppendLine("Content browser state:");
        for (int index = 0; index < states.Count; index++)
        {
            builder.AppendLine($"  - {states[index]}");
        }
    }

    private void AppendMaterialInspectorDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (!TryGetActiveMaterialInspectorPanel(out var inspectorPanel))
        {
            return;
        }

        var propertyStates = inspectorPanel.GetAutomationPropertyStateSnapshot();
        if (propertyStates.Count > 0)
        {
            builder.AppendLine("Material property states:");
            for (int i = 0; i < propertyStates.Count; i++)
            {
                builder.AppendLine($"  - {propertyStates[i]}");
            }
        }

        IReadOnlyList<string> previewStates = Array.Empty<string>();
        if (!string.IsNullOrWhiteSpace(activeDocumentPanelId)
            && _materialViewportPanels.TryGetValue(activeDocumentPanelId, out var materialViewportPanel))
        {
            previewStates = materialViewportPanel.GetAutomationStateSnapshot();
        }
        else
        {
            previewStates = inspectorPanel.GetAutomationPreviewStateSnapshot();
        }

        if (previewStates.Count == 0)
        {
            return;
        }

        builder.AppendLine("Material preview state:");
        for (int i = 0; i < previewStates.Count; i++)
        {
            builder.AppendLine($"  - {previewStates[i]}");
        }
    }

    private void AppendParticleInspectorDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (!TryGetActiveParticleInspectorPanel(out var inspectorPanel))
        {
            return;
        }

        var state = inspectorPanel.GetAutomationStateSnapshot();
        if (state.Count == 0)
        {
            return;
        }

        builder.AppendLine("Particle inspector state:");
        for (int index = 0; index < state.Count; index++)
        {
            builder.AppendLine($"  - {state[index]}");
        }
    }

    private void AppendSpriteInspectorDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (!TryGetActiveSpriteInspectorPanel(out var inspectorPanel)
            || string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetSpriteAssetInspectorPanel(activeDocumentPanelId, out _))
        {
            return;
        }

        var state = inspectorPanel.GetAutomationStateSnapshot();
        if (state.Count == 0)
        {
            return;
        }

        builder.AppendLine("Sprite document state:");
        for (int index = 0; index < state.Count; index++)
        {
            builder.AppendLine($"  - {state[index]}");
        }
    }

    private void AppendEntityAssetDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetEntityAssetEditorPanel(activeDocumentPanelId, out var entityAssetEditorPanel))
        {
            return;
        }

        var state = entityAssetEditorPanel.GetAutomationStateSnapshot();
        if (state.Count == 0)
        {
            return;
        }

        builder.AppendLine("Entity asset document state:");
        for (int index = 0; index < state.Count; index++)
        {
            builder.AppendLine($"  - {state[index]}");
        }

        builder.AppendLine($"World selection preserved after asset open: {!_automationSelectionReappliedAfterAssetOpen}");
    }

    private void AppendTileMapDiagnostics(StringBuilder builder, string activeDocumentPanelId)
    {
        if (string.IsNullOrWhiteSpace(activeDocumentPanelId)
            || !TryGetTileMapEditorPanel(activeDocumentPanelId, out var tileMapEditorPanel))
        {
            return;
        }

        var state = tileMapEditorPanel.GetAutomationStateSnapshot();
        if (state.Count == 0)
        {
            return;
        }

        builder.AppendLine("TileMap document state:");
        for (int index = 0; index < state.Count; index++)
        {
            builder.AppendLine($"  - {state[index]}");
        }
    }

    /// <summary>The requested sampler edit and, once saved, the value read back from the file.</summary>
    private string FormatAutomationTextureEdit()
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.SetTextureSamplerKey)
            || string.IsNullOrWhiteSpace(_automationOptions.SetTextureSamplerValue))
        {
            return "<none>";
        }

        return _automationTextureEditResult != null
            ? $"{_automationTextureEditResult} (read back from the saved file)"
            : $"{_automationOptions.SetTextureSamplerKey}={_automationOptions.SetTextureSamplerValue} (not applied)";
    }

    /// <summary>The requested material edit and, once saved, the id read back from the file.</summary>
    private string FormatAutomationStaticModelEdit()
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.SetStaticModelMaterialMeshIndex)
            || string.IsNullOrWhiteSpace(_automationOptions.SetStaticModelMaterialId))
        {
            return "<none>";
        }

        return _automationStaticModelEditResult != null
            ? $"{_automationStaticModelEditResult} (read back from the saved file)"
            : $"{_automationOptions.SetStaticModelMaterialMeshIndex}={_automationOptions.SetStaticModelMaterialId} (not applied)";
    }

    private string FormatAutomationMaterialEdit()
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.SetMaterialPropertyKey)
            || string.IsNullOrWhiteSpace(_automationOptions.SetMaterialPropertyValue))
        {
            return "<none>";
        }

        return $"{_automationOptions.SetMaterialPropertyKey}={_automationOptions.SetMaterialPropertyValue}";
    }

    private string FormatAutomationParticleEdit()
    {
        if (string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyKey)
            || string.IsNullOrWhiteSpace(_automationOptions.SetParticlePropertyValue))
        {
            return "<none>";
        }

        return $"{_automationOptions.SetParticlePropertyKey}={_automationOptions.SetParticlePropertyValue}";
    }

    private void AppendAutomationSelectionDiagnostics(StringBuilder builder)
    {
        builder.AppendLine($"Selected entity: {DescribeEntity(_editorSelection.SelectedEntity)}");
        builder.AppendLine($"Selected component: {DescribeComponent(_editorSelection.SelectedComponent)}");

        switch (_editorSelection.SelectedComponent)
        {
            case StaticModelSubMeshComponent staticModelSubMeshComponent:
                AppendStaticModelSubMeshDiagnostics(builder, staticModelSubMeshComponent);
                break;

            case StaticModelComponent staticModelComponent:
                AppendStaticModelComponentDiagnostics(builder, staticModelComponent);
                break;

            case ParticleSystemComponent particleSystemComponent:
                AppendParticleSystemComponentDiagnostics(builder, particleSystemComponent);
                break;
        }
    }

    private static void AppendParticleSystemComponentDiagnostics(StringBuilder builder, ParticleSystemComponent component)
    {
        AssetInfo assetInfo = component.ParticleEffectAssetId == Guid.Empty ? null : AssetCatalog.Get(component.ParticleEffectAssetId);
        builder.AppendLine("Particle system component:");
        builder.AppendLine($"  - Asset id: {component.ParticleEffectAssetId}");
        builder.AppendLine($"  - Asset file: {assetInfo?.FileName ?? "<none>"}");
        builder.AppendLine($"  - Runtime loaded: {component.ParticleEffectAsset != null}");
        builder.AppendLine($"  - Play on start: {component.PlayOnStart}");
        builder.AppendLine($"  - Simulate in editor: {component.SimulateInEditor}");
    }

    private static void AppendStaticModelSubMeshDiagnostics(StringBuilder builder, StaticModelSubMeshComponent component)
    {
        builder.AppendLine("Resolved sub-mesh materials:");

        if (component.ModelMesh == null)
        {
            builder.AppendLine("  - <no model mesh>");
            return;
        }

        builder.AppendLine($"  - Default: {DescribeRuntimeMaterial(component.ModelMesh.Material)}");
        if (component.MaterialOverridesBySlotIndex == null || component.MaterialOverridesBySlotIndex.Count == 0)
        {
            builder.AppendLine("  - Overrides: <none>");
            return;
        }

        foreach (var pair in component.MaterialOverridesBySlotIndex)
        {
            builder.AppendLine($"  - Override slot {pair.Key}: {DescribeRuntimeMaterial(pair.Value)}");
        }
    }

    private static void AppendStaticModelComponentDiagnostics(StringBuilder builder, StaticModelComponent component)
    {
        builder.AppendLine("Resolved static model materials:");

        if (component.StaticModel == null)
        {
            builder.AppendLine("  - <no static model>");
            return;
        }

        for (int meshIndex = 0; meshIndex < component.StaticModel.Meshes.Count; meshIndex++)
        {
            var mesh = component.StaticModel.Meshes[meshIndex];
            builder.AppendLine($"  - Mesh {meshIndex}: {DescribeRuntimeMaterial(mesh.Material)}");
        }
    }

    private static string DescribeRuntimeMaterial(MaterialBase material)
    {
        if (material == null)
        {
            return "<null>";
        }

        var builder = new StringBuilder();
        builder.Append(material.GetType().Name);
        builder.Append($" id={material.Id}");
        if (!string.IsNullOrWhiteSpace(material.Name))
        {
            builder.Append($" name={material.Name}");
        }

        switch (material)
        {
            case LitDiffuseMaterial litDiffuseMaterial:
                builder.Append($" diffuse_color={FormatColor(litDiffuseMaterial.DiffuseColor)}");
                builder.Append($" specular_power={litDiffuseMaterial.SpecularPower.ToString("0.###", CultureInfo.InvariantCulture)}");
                builder.Append($" base_color_asset={litDiffuseMaterial.BasColorAssetId}");
                break;

            case UnlitTextureMaterial unlitTextureMaterial:
                builder.Append($" tint={FormatColor(unlitTextureMaterial.Tint)}");
                builder.Append($" alpha={unlitTextureMaterial.Alpha.ToString("0.###", CultureInfo.InvariantCulture)}");
                builder.Append($" base_color_asset={unlitTextureMaterial.BasColorAssetId}");
                break;

            case LitPbrMaterial litPbrMaterial:
                builder.Append($" base_color={FormatColor(litPbrMaterial.BaseColor)}");
                builder.Append($" metallic={litPbrMaterial.Metallic.ToString("0.###", CultureInfo.InvariantCulture)}");
                builder.Append($" roughness={litPbrMaterial.Roughness.ToString("0.###", CultureInfo.InvariantCulture)}");
                builder.Append($" base_color_asset={litPbrMaterial.BaseColorTextureAssetId}");
                break;
        }

        return builder.ToString();
    }

    private static string FormatColor(Color color)
        => string.Create(CultureInfo.InvariantCulture, $"{color.R},{color.G},{color.B},{color.A}");

    private static string FormatDocumentPanelIds(IReadOnlyList<string> panelIds)
    {
        if (panelIds.Count == 0)
        {
            return "<none>";
        }

        return string.Join(", ", panelIds);
    }

    private string ResolveAutomationDiagnosticsPath()
    {
        if (!string.IsNullOrWhiteSpace(_automationOptions.DiagnosticsOutputPath))
        {
            return Path.GetFullPath(_automationOptions.DiagnosticsOutputPath);
        }

        string projectPath = _automationOptions.ProjectPath ?? Path.Combine(Environment.CurrentDirectory, "editor-diagnostics.txt");
        string projectDirectory = Path.GetDirectoryName(projectPath) ?? Environment.CurrentDirectory;
        return Path.Combine(projectDirectory, "editor-diagnostics.txt");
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

    private static IEnumerable<EntityComponent> EnumerateComponents(Entity entity)
    {
        if (entity.RootComponent != null)
        {
            foreach (var component in EnumerateSceneComponents(entity.RootComponent))
            {
                yield return component;
            }
        }

        foreach (var component in entity.Components)
        {
            yield return component;
            if (component is SceneComponent sceneComponent)
            {
                foreach (var child in sceneComponent.Children.SelectMany(EnumerateSceneComponents))
                {
                    yield return child;
                }
            }
        }
    }

    private static IEnumerable<SceneComponent> EnumerateSceneComponents(SceneComponent component)
    {
        yield return component;
        foreach (var child in component.Children)
        {
            foreach (var nested in EnumerateSceneComponents(child))
            {
                yield return nested;
            }
        }
    }

    private static bool ComponentMatches(EntityComponent component, string expectedName)
    {
        string typeName = NormalizeAutomationToken(component.GetType().Name);
        if (typeName == expectedName)
        {
            return true;
        }

        if (typeName.EndsWith("component", StringComparison.Ordinal) && typeName[..^"component".Length] == expectedName)
        {
            return true;
        }

        return expectedName.EndsWith("component", StringComparison.Ordinal)
               && expectedName[..^"component".Length] == typeName;
    }

    private static string NormalizeAutomationToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var characters = value.Where(char.IsLetterOrDigit).ToArray();
        return new string(characters).ToLowerInvariant();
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

    protected override void Draw(GameTime gameTime)
    {
        using var performanceFrame = EditorPerformanceProbe.BeginFrame(nameof(Draw));
        if (EditorPerformanceProbe.IsEnabled)
        {
            EditorPerformanceProbe.SetContext(CreateEditorPerformanceContext());
        }

        using (EditorPerformanceProbe.BeginPhase("ViewportPanels.PrepareForHostDraw"))
        {
            // Rebind views to the current world before the runtime renders them.
            _worldViewportPanel?.PrepareForHostDraw();
        }

        using (EditorPerformanceProbe.BeginPhase("EditorRuntime.DrawHost"))
        {
            try
            {
                _editorRuntime?.DrawHost(gameTime);
            }
            catch (Exception ex) when (_playModeService?.IsPlaySessionActive == true)
            {
                // Fail-stop: gameplay scripts can also throw from their Draw callback.
                Logs.WriteError($"Play mode stopped by an unhandled gameplay draw exception: {ex}");
                StopPlayMode();
            }
        }

        // Refresh the viewport binding after the hosted runtime rendered its view.
        using (EditorPerformanceProbe.BeginPhase("ViewportPanels.DrawViewport"))
        {
            _worldViewportPanel?.DrawViewport(gameTime);
            foreach (var materialViewportPanel in _materialViewportPanels.Values)
            {
                materialViewportPanel.DrawViewport(gameTime);
            }
            foreach (var materialGraphPanel in _materialGraphPanels.Values)
            {
                materialGraphPanel.Preview?.DrawViewport(gameTime);
            }
            foreach (var entityAssetEditorPanel in _entityAssetEditorPanels.Values)
            {
                entityAssetEditorPanel.DrawViewport(gameTime);
            }
            foreach (var assetPreviewPanel in _assetPreviewPanels.Values)
            {
                assetPreviewPanel.DrawViewport(gameTime);
            }
            foreach (var staticModelDocumentPanel in _staticModelDocumentPanels.Values)
            {
                staticModelDocumentPanel.DrawViewport(gameTime);
            }
            foreach (var visualEffectDocumentPanel in _visualEffectDocumentPanels.Values)
            {
                visualEffectDocumentPanel.DrawViewport(gameTime);
            }
            foreach (var animationClipPreviewPanel in _animationClipPreviewPanels.Values)
            {
                animationClipPreviewPanel.DrawViewport(gameTime);
            }
            foreach (var textureDocumentPanel in _textureDocumentPanels.Values)
            {
                textureDocumentPanel.DrawViewport(gameTime);
            }
            foreach (var particleInspectorPanel in _particleInspectorPanels.Values)
            {
                particleInspectorPanel.DrawViewport(gameTime);
            }
            foreach (var animation2dInspectorPanel in _animation2dInspectorPanels.Values)
            {
                animation2dInspectorPanel.DrawViewport(gameTime);
            }
            foreach (var cutsceneInspectorPanel in _cutsceneInspectorPanels.Values)
            {
                cutsceneInspectorPanel.DrawViewport(gameTime);
            }
            foreach (var spriteInspectorPanel in _spriteInspectorPanels.Values)
            {
                spriteInspectorPanel.DrawViewport(gameTime);
            }
            foreach (var tileMapEditorPanel in _tileMapEditorPanels.Values)
            {
                tileMapEditorPanel.DrawViewport(gameTime);
            }
        }

        using (EditorPerformanceProbe.BeginPhase("GraphicsDevice.Clear"))
        {
            GraphicsDevice.Clear(Color.DimGray);
        }

        using (EditorPerformanceProbe.BeginPhase("MGUI.Desktop.Draw"))
        {
            _desktop?.Draw();
            if (_desktop != null)
            {
                UIPerformanceProbe.FlushFrame(_desktop, nameof(GameEditor.Draw));
            }
        }

        using (EditorPerformanceProbe.BeginPhase("Game.DrawBase"))
        {
            base.Draw(gameTime);
        }

        // ADR-0092: a remote capture is taken once the frame is drawn.
        ProcessRemoteCapture();
    }

    /// <summary>
    /// Q-08: Export the current preview surface to a PNG file chosen via SaveFileDialog.
    /// </summary>
    private void ExportPreviewAsPng(UIScreenPreviewPanel panel)
    {
        var document = panel.CurrentDocument;
        if (document == null) return;

        // Use WPF SaveFileDialog through interop
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export screen as PNG",
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = ".png",
            FileName = document.Root?.Name ?? "screen",
        };

        if (dialog.ShowDialog() != true) return;

        if (panel.PreviewFrame is not { } frame) return;

        UIScreenPngExport.Export(GraphicsDevice, () => _desktop?.Draw(), frame.Size, frame.Visible, dialog.FileName);
    }

    private static bool IsShortcutJustPressed(KeyboardState current, KeyboardState previous, Keys key)
        => current.IsKeyDown(key) && !previous.IsKeyDown(key);

    private static readonly HashSet<string> _layoutContainers =
        new(StringComparer.OrdinalIgnoreCase) { "StackPanel", "DockPanel", "Grid", "UniformGrid" };

    private void OnScreenNodeMoveRequested(DocumentNodeId nodeId, int deltaX, int deltaY)
    {
        var document = _activeScreenPreviewPanel?.CurrentDocument;
        if (document == null) return;
        var node = document.FindNode(nodeId);
        if (node == null) return;

        // R-02: inside a layout-driven container → reorder instead of margin move
        if (node.Parent != null && _layoutContainers.Contains(node.Parent.ControlType))
        {
            if (node.Parent.ControlType.Equals("StackPanel", StringComparison.OrdinalIgnoreCase))
            {
                var orientation = node.Parent.Properties.TryGetValue("Orientation", out var op)
                    ? op.SerializedValue ?? "Vertical" : "Vertical";
                bool isHorizontal = orientation.Equals("Horizontal", StringComparison.OrdinalIgnoreCase);
                int delta = isHorizontal ? deltaX : deltaY;
                int oldIdx = node.Parent.IndexOfChild(node);
                int newIdx = Math.Clamp(oldIdx + (delta > 0 ? 1 : -1), 0, node.Parent.Children.Count - 1);
                if (newIdx != oldIdx)
                {
                    if (!TryGetActiveScreenCommandStack(out var reorderCommandStack))
                    {
                        return;
                    }

                    reorderCommandStack.Execute(new MoveChildCommand(node, newIdx));
                    RefreshScreenPanelsAfterCommand();
                }
            }
            return;
        }

        var (left, top, right, bottom) = ParseMargin(
            node.Properties.TryGetValue("Margin", out var mv) ? mv.SerializedValue : null);

        left += deltaX;
        top += deltaY;

        // Q-01: snap to 32 px grid when enabled
        if (_activeScreenPreviewPanel?.SnapToGrid == true)
        {
            const int Grid = 32;
            left = (int)Math.Round((double)left / Grid) * Grid;
            top  = (int)Math.Round((double)top  / Grid) * Grid;
        }

        var newMargin = $"{left},{top},{right},{bottom}";
        var cmd = new SetPropertyCommand(node, "Margin", newMargin);
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(cmd);
        RefreshScreenPanelsAfterCommand();
    }

    private void OnScreenNodeResizeRequested(DocumentNodeId nodeId, ResizeAnchor anchor, int deltaX, int deltaY)
    {
        var document = _activeScreenPreviewPanel?.CurrentDocument;
        if (document == null) return;
        var node = document.FindNode(nodeId);
        if (node == null) return;

        // Use the laid-out size, in screen design pixels (ADR-0277), as baseline when no explicit size is set
        var designSize = _activeScreenPreviewPanel!.GetElementDesignSize(nodeId);
        int baseW = designSize?.X ?? 100;
        int baseH = designSize?.Y ?? 30;

        if (node.Properties.TryGetValue("Width", out var wv) && int.TryParse(wv.SerializedValue, out var parsedW))
            baseW = parsedW;
        if (node.Properties.TryGetValue("Height", out var hv) && int.TryParse(hv.SerializedValue, out var parsedH))
            baseH = parsedH;

        var (marginLeft, marginTop, marginRight, marginBottom) = ParseMargin(
            node.Properties.TryGetValue("Margin", out var mv) ? mv.SerializedValue : null);

        // Each anchor: deltaX/deltaY is raw mouse delta.
        // Anchors that pull a left/top edge adjust both Margin and Width/Height inversely.
        int newW = baseW, newH = baseH;
        switch (anchor)
        {
            case ResizeAnchor.BottomRight:
                newW = Math.Max(8, baseW + deltaX);
                newH = Math.Max(8, baseH + deltaY);
                break;
            case ResizeAnchor.BottomLeft:
                newW = Math.Max(8, baseW - deltaX);
                newH = Math.Max(8, baseH + deltaY);
                marginLeft += baseW - newW; // move left edge rightward if width clamped
                break;
            case ResizeAnchor.TopRight:
                newW = Math.Max(8, baseW + deltaX);
                newH = Math.Max(8, baseH - deltaY);
                marginTop += baseH - newH;
                break;
            case ResizeAnchor.TopLeft:
                newW = Math.Max(8, baseW - deltaX);
                newH = Math.Max(8, baseH - deltaY);
                marginLeft += baseW - newW;
                marginTop  += baseH - newH;
                break;
        }

        var commands = new List<IUIScreenCommand>
        {
            new SetPropertyCommand(node, "Width",  newW.ToString()),
            new SetPropertyCommand(node, "Height", newH.ToString()),
        };

        // Only update Margin when it differs (avoid dirtying the document needlessly)
        var originalMargin = ParseMargin(node.Properties.TryGetValue("Margin", out var omv) ? omv.SerializedValue : null);
        if (marginLeft != originalMargin.left || marginTop != originalMargin.top)
            commands.Add(new SetPropertyCommand(node, "Margin", $"{marginLeft},{marginTop},{marginRight},{marginBottom}"));

        // R-06: group as a single undoable composite
        if (!TryGetActiveScreenCommandStack(out var commandStack))
        {
            return;
        }

        commandStack.Execute(new CompositeCommand("Resize", commands.ToArray()));
        RefreshScreenPanelsAfterCommand();
    }

    private static (int left, int top, int right, int bottom) ParseMargin(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return (0, 0, 0, 0);
        var parts = value.Split(',');
        if (parts.Length == 1 && int.TryParse(parts[0].Trim(), out var u)) return (u, u, u, u);
        if (parts.Length == 2
            && int.TryParse(parts[0].Trim(), out var h)
            && int.TryParse(parts[1].Trim(), out var v)) return (h, v, h, v);
        if (parts.Length >= 4
            && int.TryParse(parts[0].Trim(), out var l)
            && int.TryParse(parts[1].Trim(), out var t)
            && int.TryParse(parts[2].Trim(), out var r)
            && int.TryParse(parts[3].Trim(), out var b)) return (l, t, r, b);
        return (0, 0, 0, 0);
    }
}