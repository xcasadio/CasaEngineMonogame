#nullable enable

using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>Where an element of an effect that has an anchor of its own is placed; <see cref="Action"/> takes the anchor of the action that plays the effect.</summary>
internal enum VisualEffectAnchorSource
{
    Action,
    Position,
    Target,
    Targets,
    Camera,
    Capture,
}

/// <summary>Where an element with a path arrives (ADR-0411); <see cref="None"/> for an element that stays on its anchor.</summary>
internal enum VisualEffectEndAnchorSource
{
    None,
    Position,
    Target,
    Targets,
}

/// <summary>Where the bone of an anchor on a single target comes from (ADR-0385): a fixed bone (or the root), or a bone walk.</summary>
internal enum VisualEffectBoneSource
{
    Bone,
    Walk,
}

/// <summary>
/// Document for a <c>.vfx</c> visual effect asset (ADR-0351): the effect played in the standard viewport (ADR-0307) with
/// play, pause, one step and restart, and in the Inspector its parameters, its elements, their anchors, tracks and keys, the
/// problems the validator finds, and the settings of the preview. Every edit is an entry of the editor history (ADR-0315) made
/// from a snapshot of the effect, so undo and redo put the whole effect back; after an edit the preview replays to its current time.
/// </summary>
/// <remarks>
/// The edits themselves are <see cref="VisualEffectAssetEditing"/> (no UI); this panel draws the rows, runs each edit as one
/// history entry and keeps the preview, the status and the modified state in step. A change of the shape of the Inspector (an
/// element or a key added, a key moved to another place) is shown at the next <see cref="Update"/>, not inside the control
/// that made it. The effect is saved through <see cref="EditorAssetWriterService"/>, also when the validator finds problems:
/// they are shown in the Inspector and the preview refuses to play the effect until they are fixed.
/// </remarks>
internal sealed partial class VisualEffectAssetInspectorPanel : ITimelineTransport, IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "visualeffect";

    /// <summary>Editor key of an asset selector narrowed to the static models.</summary>
    internal const string ModelEditorKey = "vfx-model";

    /// <summary>Editor key of an asset selector narrowed to the particle effects.</summary>
    internal const string ParticleEditorKey = "vfx-particle";

    /// <summary>Editor key of an asset selector narrowed to the textures (the texture of a trail).</summary>
    internal const string TextureEditorKey = "vfx-texture";

    /// <summary>Editor key of an asset selector narrowed to the entities (the stand-in of the preview).</summary>
    internal const string EntityEditorKey = "vfx-entity";

    /// <summary>Editor key of the choice of the cadence of the preview.</summary>
    internal const string CadenceEditorKey = "vfx-cadence";

    private const string BonePoseSampleEditorKey = "vfx-bone-pose-sample";
    private const string AnchorAxesEditorKey = "vfx-anchor-axes";
    internal const string PreviewClipEditorKey = "vfx-preview-clip";
    internal const string PreviewJointEditorKey = PreviewJointProperty.JointEditorKey;

    private const string StaticModelAssetType = "staticmodel";
    private const string ParticleAssetType = "particle";
    private const string TextureAssetType = "texture";
    private const string EntityAssetType = "entity";

    private readonly MGWindow _window;
    private readonly CurveAndGradientEditors _keyEditors;
    private string? _keyEditError;
    private readonly GraphicsDevice? _graphicsDevice;
    private readonly HostedEditorGameAdapter? _editorRuntime;
    private readonly IWindowInputSource? _windowInputSource;
    private readonly DocumentInspectorHistory _history;

    private MGElement? _viewportContent;
    private MGElement? _workspaceContent;
    private SystemOverviewCanvas? _systemOverview;
    private MGElement? _previewWorldContent;
    private MGElement? _inspectorRoot;
    private MGTextBlock? _headerText;
    private MGTextBlock? _sourceText;
    private MGTextBlock? _statusText;
    private MGTextBlock? _playbackText;
    private MGTextBlock? _previewProblemsText;
    private MGTextBlock? _inspectorPreviewProblemsText;
    private MGInspector? _inspector;
    private VisualEffectPreviewViewport? _viewport;
    private WorldViewportPanel? _viewportPanel;
    private CutsceneScreenFadeOverlay? _veilOverlay;
    private string _statusMessage = string.Empty;

    private VisualEffectAsset? _asset;
    private string? _loadedRelativePath;
    private Guid _loadedCatalogId;
    private bool _isDirty;
    private bool _disposed;
    private bool _inspectorRebuildPending;
    private bool _historyStatusRefreshPending;
    private double _previewRestartDelay;
    private double? _previewRefreshTime;
    private int _stepsPerSecond = VisualEffectPreviewPlayback.DefaultStepsPerSecond;
    private bool _loop = true;
    private float _speed = 1f;
    // The path drawn for the selected element: its points at even progresses, both ends included.
    private const int PathPointCount = 33;

    private Guid _previewEntityAssetId = Guid.Empty;
    private Guid _previewEndEntityAssetId = Guid.Empty;
    private float _previewEndDistance = VisualEffectPreviewViewport.DefaultEndDistance;
    private readonly List<Vector3> _highlightedPath = [];
    private CasaEngine.Framework.Scene.Entities.Entity? _highlightEndStandIn;
    private string? _previewClipName;
    private bool _hasStandInForTests;
    private CasaEngine.Framework.Scene.Entities.Entity? _standInForTests;
    private readonly List<EditorJointHighlight> _highlightedJoints = [];
    private CasaEngine.Framework.Scene.Entities.Entity? _highlightStandIn;
    private bool _highlightRefreshPending;
    private float _previewClipSpeed = 1f;
    private bool _previewClipLoop;
    private bool _previewGroupFloor = true;
    private readonly PreviewBackgroundPicker _previewBackground = new();
    private VisualEffectCapturedStandIn _previewCapturedStandIn;
    private bool _previewHideOriginal = true;
    private string _shownPlaybackText = string.Empty;

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    public VisualEffectAssetInspectorPanel(MGWindow window, GraphicsDevice? graphicsDevice, HostedEditorGameAdapter? editorRuntime, IWindowInputSource? windowInputSource = null)
    {
        ArgumentNullException.ThrowIfNull(window);

        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.VisualEffect, OnDocumentChanged);
        Selection = new EffectDocumentSelection(RevealSelection);
        _keyEditors = new CurveAndGradientEditors(window, Selection, EditKeys);
        Selection.SelectionChanged += OnSelectionChanged;
    }

    private void OnSelectionChanged()
    {
        _highlightRefreshPending = true;
    }

    private void RevealSelection()
    {
        FlushPendingRefresh();
        Selection.Reveal(_inspector, scrollToGroup: true);
    }

    internal EffectDocumentSelection Selection { get; }
    internal event Action? TimelineDataChanged;
    internal event Action? PreviewTransportChanged;

    internal bool HasPreview => _viewport != null;
    internal bool IsPreviewPaused => _viewport?.Playback.IsPaused ?? true;
    internal bool IsPreviewSeeking => _viewport?.SeekTargetSeconds.HasValue == true || _previewRefreshTime.HasValue;
    internal double PreviewSeconds => _viewport?.PublishedSeconds ?? 0;

    public VisualEffectAsset? Asset => _asset;

    public string? LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    /// <summary>Text of the status line.</summary>
    public string StatusMessage => _statusMessage;

    public event Action<VisualEffectAssetInspectorPanel>? DirtyStateChanged;

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector? Inspector => _inspector;

    /// <summary>The preview of the effect, or null before the tab is built or without an editor runtime. For tests.</summary>
    internal VisualEffectPreviewViewport? Preview => _viewport;

    /// <summary>
    /// Gives the panel the id of its history context (the id of its tab). From then on an edit is an entry of the editor history
    /// and the modified state of the document is the history's; without it an edit only marks the panel modified.
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    /// <summary>True when the document is modified: its history says so, or an edit that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    /// <summary>Steps per second of the clock the preview plays on (0 follows the time of the world).</summary>
    public int PreviewStepsPerSecond => _stepsPerSecond;

    /// <summary>Reads the effect of a <c>.vfx</c> file. A file that is malformed in places still loads: the validator lists the places.</summary>
    public static bool TryLoadAsset(string fullPath, out VisualEffectAsset? asset, out string error)
    {
        asset = null;
        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.VisualEffect, StringComparison.OrdinalIgnoreCase))
        {
            error = $"'{fullPath}' is not a {Constants.FileNameExtensions.VisualEffect} file.";
            return false;
        }

        try
        {
            var loaded = new VisualEffectAsset();
            loaded.Load(JsonHelper.ParseObject(File.ReadAllText(fullPath)));
            loaded.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            AssetInfo? info = AssetCatalog.GetByFileName(loaded.FileName)
                              ?? AssetCatalog.GetByFileName(loaded.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (info != null)
            {
                loaded.AssetId = info.Id;
            }

            asset = loaded;
            error = string.Empty;
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"Cannot load visual effect asset '{fullPath}'", exception));
            error = $"Cannot load '{fullPath}': {exception.Message}";
            return false;
        }
    }

    // ---- Content -------------------------------------------------------------------------------------------

    internal MGElement CreateWorkspaceContent()
    {
        if (_workspaceContent != null)
        {
            return _workspaceContent;
        }

        _systemOverview = new SystemOverviewCanvas(_window, Selection, ReleaseInputIfOutside);
        _workspaceContent = _systemOverview.CreateWorkspace(CreateContent());

        TimelineDataChanged += RefreshSystemOverview;
        EditorAssetCatalogService.AssetAdded += OnOverviewReferenceChanged;
        EditorAssetCatalogService.AssetRemoved += OnOverviewReferenceChanged;
        EditorAssetCatalogService.AssetRenamed += OnOverviewReferenceRenamed;
        EditorAssetCatalogService.AssetCleared += OnOverviewCatalogCleared;
        RefreshSystemOverview();
        return _workspaceContent;
    }

    internal SystemOverviewCanvas? SystemOverview => _systemOverview;

    private void RefreshSystemOverview()
    {
        if (_asset == null || _systemOverview == null)
        {
            return;
        }

        var nodes = new SystemOverviewCanvas.Node[_asset.Elements.Count];
        for (int i = 0; i < nodes.Length; i++)
        {
            var element = _asset.Elements[i];
            var entry = Selection.Entries[i];
            string path = ElementPrefix + i;
            SystemOverviewCanvas.Row Row(string group, string label) => new(Selection.GetId(path + "/" + group), label);
            var tracks = Row(TracksGroup, "Tracks");
            SystemOverviewCanvas.Row[] PathRow(IVisualEffectPathElement way) => way.EndAnchor == null ? [] : [Row(EndAnchorGroup, "End anchor")];
            SystemOverviewCanvas.Row[] rows = element switch
            {
                VisualEffectMeshElement mesh => [Row(AnchorGroup, "Anchor"), .. PathRow(mesh), Row(ResourcesGroup, "Resources"), tracks],
                VisualEffectParticlesElement particles =>
                    [Row(AnchorGroup, "Anchor"), .. PathRow(particles), Row(ResourcesGroup, DescribeParticleReference(particles.ParticleAssetId)),
                        Row(VelocityFrameGroup, "Initial Velocity Frame"), tracks],
                VisualEffectBoundMeshesElement => [Row(BindingGroup, "Binding"), tracks],
                VisualEffectTrailElement => [Row(BindingGroup, "Binding"), Row(RibbonGroup, "Ribbon"), Row(AppearanceGroup, "Appearance"), tracks],
                VisualEffectBeamElement => [Row(AnchorGroup, "Anchor"), Row(EndAnchorGroup, "End anchor"), Row(BeamGroup, "Beam"), Row(AppearanceGroup, "Appearance"), tracks],
                VisualEffectGroupTintElement => [Row(BindingGroup, "Render group"), tracks],
                VisualEffectScreenVeilElement => [Row(AppearanceGroup, "Appearance"), tracks],
                _ => [tracks],
            };
            string type = DescribeType(element.Type);
            string label = string.IsNullOrWhiteSpace(element.Name) ? type : $"{element.Name} ({type})";
            nodes[i] = new SystemOverviewCanvas.Node(entry.Id, label, rows);
        }

        _systemOverview.SetComposition(Selection.GetId("effect"),
            string.IsNullOrWhiteSpace(_asset.Name) ? "Visual effect" : _asset.Name, nodes);
    }

    private static string DescribeParticleReference(Guid id)
    {
        if (id == Guid.Empty)
        {
            return "Particle: none";
        }

        return AssetCatalog.Get(id) is { } info ? Path.GetFileName(info.FileName) : $"Missing .particle ({id})";
    }

    private void OnOverviewReferenceChanged(object? sender, AssetInfo asset)
    {
        if (string.Equals(asset.AssetType, ParticleAssetType, StringComparison.OrdinalIgnoreCase))
        {
            RefreshSystemOverview();
        }
    }

    private void OnOverviewReferenceRenamed(object? sender, CasaEngine.Core.Design.EventArgs<AssetInfo, string> e)
        => OnOverviewReferenceChanged(sender, e.Value);

    private void OnOverviewCatalogCleared(object? sender, EventArgs e) => RefreshSystemOverview();

    /// <summary>The tab: the playback toolbar above the standard viewport on the preview world. Built on first call.</summary>
    public MGElement CreateContent()
    {
        if (_viewportContent != null)
        {
            return _viewportContent;
        }

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        if (_editorRuntime != null && _graphicsDevice != null && _windowInputSource != null)
        {
            var toolbar = new MGWrapPanel(_window, Orientation.Horizontal)
            {
                Spacing = 4,
                Margin = new Thickness(4, 4, 4, 4),
            };
            toolbar.TryAddChild(CreateButton("Frame effect", FramePreview));
            _playbackText = new MGTextBlock(_window, string.Empty)
            {
                Margin = new Thickness(8, 0, 8, 4),
                Opacity = 0.8f,
                WrapText = true,
            };
            root.TryAddChild(toolbar, Dock.Top);
            root.TryAddChild(_playbackText, Dock.Top);
            _previewProblemsText = new MGTextBlock(_window, string.Empty)
            {
                Margin = new Thickness(8, 0, 8, 4),
                WrapText = true,
            };
            root.TryAddChild(_previewProblemsText, Dock.Top);

            _viewport = new VisualEffectPreviewViewport(_editorRuntime);
            _viewport.Playback.StepsPerSecond = _stepsPerSecond;
            _viewport.Playback.Loop = _loop;
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = false,
                EnablePreviewGizmo = false,
                PlayPauseKey = () => TimelineTransportCommands.PlayPauseFromKey(this),
            };
            _previewWorldContent = _viewportPanel.CreateContent();
            root.TryAddChild(_previewWorldContent, Dock.Top);
            _viewportPanel.SetWorldOverride(_viewport.GetOrCreatePreviewWorld());
            _viewportPanel.SetEnvironmentOverride(_previewBackground.Environment);
            _previewBackground.Changed += () => _viewportPanel?.SetEnvironmentOverride(_previewBackground.Environment);
            // The veils of the effect cover the image of the preview only (ADR-0434).
            _veilOverlay = new CutsceneScreenFadeOverlay(_viewport.Playback.ScreenEffects);
            _viewportPanel.SetPostUiOverlay(_veilOverlay);
            _viewport.SetStandIn(_previewEntityAssetId);
            _viewport.SetEndStandIn(_previewEndEntityAssetId, _previewEndDistance);
            _viewport.SetPreviewClip(_previewClipName, _previewClipSpeed, _previewClipLoop);
            _viewport.ShowGroupFloor = _previewGroupFloor;
            _viewport.CapturedStandIn = _previewCapturedStandIn;
            _viewport.HideOriginal = _previewHideOriginal;
            OpenPreview();
            _inspectorRebuildPending = true;
        }
        else
        {
            SetStatus("The preview needs the editor runtime, which is not available.");
            root.TryAddChild(
                new MGTextBlock(_window, "The preview needs the editor runtime, which is not available.")
                {
                    Margin = new Thickness(8, 6, 8, 4),
                    Opacity = 0.75f,
                    WrapText = true,
                },
                Dock.Top);
        }

        _viewportContent = root;
        UpdatePlaybackText();
        return _viewportContent;
    }

    /// <summary>
    /// The Inspector content of the tab: the name and file of the effect, the status line, Save and Reload, and in an
    /// <see cref="MGInspector"/> the effect, its elements, the problems and the settings of the preview. Built on first call.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, "[b]Visual effect[/b]")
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

        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);
        Selection.ObserveInspectorRows(_inspector);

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

    private static InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(ModelEditorKey, window => CreateAssetEditor(window, StaticModelAssetType));
        registry.Register<Guid>(ParticleEditorKey, window => CreateAssetEditor(window, ParticleAssetType));
        registry.Register<Guid>(TextureEditorKey, window => CreateAssetEditor(window, TextureAssetType));
        registry.Register<Guid>(EntityEditorKey, window => CreateAssetEditor(window, EntityAssetType));
        registry.Register<int>(CadenceEditorKey, window => new IntChoiceValueEditor(window, VisualEffectPreviewPlayback.CadenceChoices));
        registry.Register<EffectBonePoseSample>(BonePoseSampleEditorKey, CreateBonePoseSampleEditor);
        registry.Register<EffectAnchorAxes>(AnchorAxesEditorKey, CreateAnchorAxesEditor);
        registry.Register<CutsceneChoice>(PreviewClipEditorKey, window => new CutsceneChoiceValueEditor(window));
        registry.Register<CutsceneChoice>(PreviewJointEditorKey, window => new CutsceneChoiceValueEditor(window));
        return registry;
    }

    private static IInspectorValueEditor CreateBonePoseSampleEditor(MGWindow window)
    {
        var editor = new InspectorEnumEditor<EffectBonePoseSample>(window);
        var combo = editor.ComboBox;
        combo.DropdownItemTemplate = value =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(Label(value));
            return button;
        };
        combo.SelectedItemTemplate = value => new MGTextBlock(window, Label(value));
        return editor;

        static string Label(EffectBonePoseSample value) => value == EffectBonePoseSample.StepStart ? "Step start" : "Current logical pose";
    }

    private static IInspectorValueEditor CreateAnchorAxesEditor(MGWindow window)
    {
        var editor = new InspectorEnumEditor<EffectAnchorAxes>(window);
        var combo = editor.ComboBox;
        combo.DropdownItemTemplate = value =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(DescribeAnchorAxes(value));
            return button;
        };
        combo.SelectedItemTemplate = value => new MGTextBlock(window, DescribeAnchorAxes(value));
        return editor;
    }

    internal static string DescribeAnchorAxes(EffectAnchorAxes value)
        => value switch
        {
            EffectAnchorAxes.Root => "Root",
            EffectAnchorAxes.RootYaw => "Root yaw",
            _ => "Bone",
        };

    private static IInspectorValueEditor CreateAssetEditor(MGWindow window, string assetType)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = assetInfo => string.Equals(assetInfo.AssetType, assetType, StringComparison.OrdinalIgnoreCase);
        return editor;
    }

    // ---- Frame ---------------------------------------------------------------------------------------------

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

    /// <summary>Shows the changes made since the last frame (the rows, the preview), then runs the preview by the time of the frame.</summary>
    public void Update(GameTime gameTime)
    {
        if (_disposed)
        {
            return;
        }

        FlushPendingRefresh();
        if (_viewport == null)
        {
            return;
        }

        if (_previewRestartDelay > 0)
        {
            _previewRestartDelay -= gameTime.ElapsedGameTime.TotalSeconds;
            if (_previewRestartDelay <= 0)
            {
                RestartPreview(keepTime: true);
            }
        }

        var assessment = _viewport.Assessment;
        _viewport.Update((float)gameTime.ElapsedGameTime.TotalSeconds * _speed);
        // A replay spawns the stand-in again: the highlighted joints are resolved on the new one before the frame is drawn.
        if (!ReferenceEquals(_highlightStandIn, CurrentStandIn) || !ReferenceEquals(_highlightEndStandIn, CurrentEndStandIn))
        {
            RefreshHighlightedJoints();
        }

        RefreshHighlightedPath();
        if (!ReferenceEquals(assessment, _viewport.Assessment))
        {
            UpdatePreviewProblemsText();
        }

        // ADR-0385, O18: the Drawn bone rows read the preview, which draws as it steps: they are read again each frame.
        if (_asset?.BoneWalks.Count > 0)
        {
            _inspector?.RefreshValues();
        }

        UpdateCaptureDescriptions();
        UpdatePlaybackText();
    }

    /// <summary>Refreshes any pending changes to the Inspector's rows. For tests.</summary>
    internal void FlushPendingRefresh()
    {
        if (_historyStatusRefreshPending)
        {
            _historyStatusRefreshPending = false;
            SetStatus(IsModified ? "Effect changed (not saved)" : "Effect is as saved");
        }

        if (_inspectorRebuildPending)
        {
            _inspectorRebuildPending = false;
            RefreshInspectorRows();
        }

        if (_highlightRefreshPending || !ReferenceEquals(_highlightStandIn, CurrentStandIn) || !ReferenceEquals(_highlightEndStandIn, CurrentEndStandIn))
        {
            RefreshHighlightedJoints();
        }
    }

    // ---- Document ------------------------------------------------------------------------------------------

    /// <summary>Shows <paramref name="asset"/> as the document of the file <paramref name="fullPath"/>.</summary>
    public void LoadAsset(VisualEffectAsset asset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _history.Clear();
        _asset = asset;
        Selection.Reset();
        BuildSelectionProjection();
        Selection.Publish();
        // Reset empties the selection without raising SelectionChanged: the highlighted joints of the last document go.
        _highlightRefreshPending = true;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        SetDirty(false);
        _history.MarkSaved();
        _viewport?.InvalidateAssessment();
        _inspectorRebuildPending = false;
        _historyStatusRefreshPending = false;
        RefreshInspectorRows();
        OpenPreview();
        TimelineDataChanged?.Invoke();
    }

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

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out string followError))
        {
            SetStatus(followError);
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out VisualEffectAsset? asset, out string error))
        {
            SetStatus(error);
            return false;
        }

        LoadAsset(asset!, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    public bool TrySaveLoadedAsset(out string? errorMessage)
    {
        errorMessage = null;
        if (_asset == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No visual effect asset is loaded.";
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _asset, EditorAssetSaveSource.VisualEffectEditorPanel);
            SetDirty(false);
            _history.MarkSaved();
            int problems = _asset.Validate().Errors.Count;
            SetStatus(problems == 0 ? $"Saved {_loadedRelativePath}" : $"Saved {_loadedRelativePath} ({problems} problem(s) to fix before it plays)");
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
        if (_systemOverview != null)
        {
            TimelineDataChanged -= RefreshSystemOverview;
            EditorAssetCatalogService.AssetAdded -= OnOverviewReferenceChanged;
            EditorAssetCatalogService.AssetRemoved -= OnOverviewReferenceChanged;
            EditorAssetCatalogService.AssetRenamed -= OnOverviewReferenceRenamed;
            EditorAssetCatalogService.AssetCleared -= OnOverviewCatalogCleared;
        }

        Selection.Reset();

        // The viewport goes first: it stops showing the preview world before the world is released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;
        _veilOverlay?.Dispose();
        _veilOverlay = null;
        _viewport?.Dispose();
        _viewport = null;
    }

    // ---- Edits ---------------------------------------------------------------------------------------------

    /// <summary>Runs a change of the effect as one entry of the editor history; the panel is marked modified when no history holds it.</summary>
    internal DocumentChangeOutcome Edit(string label, Action change, bool rebuildInspector = false)
    {
        if (_asset == null)
        {
            return DocumentChangeOutcome.Unchanged;
        }

        DocumentChangeOutcome outcome = _history.ApplySnapshot(
            label, change, CaptureSnapshot, RestoreSnapshot, EffectEditSnapshot.Comparer, rebuildInspector);
        if (outcome == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }

        if (outcome != DocumentChangeOutcome.Unchanged)
        {
            _historyStatusRefreshPending = false;
            SetStatus($"{label} (not saved)");
        }

        return outcome;
    }

    /// <summary>
    /// Runs an edit that can be refused: <paramref name="change"/> returns the reason it was refused, or null when it made the
    /// edit. A refused edit leaves the effect as it was, writes the reason in the status line and returns false.
    /// </summary>
    internal bool TryEdit(string label, Func<string?> change, bool rebuildInspector = false)
    {
        string? error = null;
        Edit(label, () => error = change(), rebuildInspector);
        if (error != null)
        {
            SetStatus(error);
            return false;
        }

        return _asset != null;
    }

    internal bool AddElement(VisualEffectElementType type)
        => TryEdit($"Add {DescribeType(type)} element", () =>
        {
            VisualEffectAssetEditing.AddElement(_asset!, type);
            return null;
        }, rebuildInspector: true);

    internal bool RemoveElement(int index)
        => TryEdit("Remove element", () =>
        {
            if (!VisualEffectAssetEditing.TryRemoveElement(_asset!, index))
            {
                return "There is no such element.";
            }

            Selection.Remove(ElementPrefix, _asset!.Elements.Count + 1, index);
            return null;
        }, rebuildInspector: true);

    internal bool MoveElement(int index, int delta)
        => TryEdit("Move element", () =>
        {
            if (!VisualEffectAssetEditing.TryMoveElement(_asset!, index, delta))
            {
                return "The element cannot move there.";
            }

            Selection.Move(ElementPrefix, index, index + delta);
            return null;
        }, rebuildInspector: true);

    internal bool AddParameter()
        => TryEdit("Add parameter", () =>
        {
            VisualEffectAssetEditing.AddParameter(_asset!);
            return null;
        }, rebuildInspector: true);

    internal bool RenameParameter(int index, string name)
        => TryEdit("Parameter name", () => VisualEffectAssetEditing.TryRenameParameter(_asset!, index, name, out string error) ? null : error, rebuildInspector: true);

    internal bool RemoveParameter(int index)
        => TryEdit("Remove parameter", () => VisualEffectAssetEditing.TryRemoveParameter(_asset!, index) ? null : "There is no such parameter.", rebuildInspector: true);

    internal bool AddBoneWalk()
        => TryEdit("Add bone walk", () =>
        {
            VisualEffectAssetEditing.AddBoneWalk(_asset!);
            return null;
        }, rebuildInspector: true);

    internal bool RenameBoneWalk(int index, string name)
        => TryEdit("Bone walk name", () => VisualEffectAssetEditing.TryRenameBoneWalk(_asset!, index, name, out string error) ? null : error, rebuildInspector: true);

    internal bool RemoveBoneWalk(int index)
        => TryEdit("Remove bone walk", () => VisualEffectAssetEditing.TryRemoveBoneWalk(_asset!, index, out string error) ? null : error, rebuildInspector: true);

    internal bool AddTrack(int elementIndex, VisualEffectProperty property)
        => TryEdit(
            $"Add {VisualEffectProperties.GetName(property)} track",
            () => WithElement(elementIndex, element => VisualEffectAssetEditing.TryAddTrack(element, property) ? null : "The element cannot animate this property."),
            rebuildInspector: true);

    internal bool RemoveTrack(int elementIndex, VisualEffectProperty property)
        => TryEdit(
            $"Remove {VisualEffectProperties.GetName(property)} track",
            () => WithElement(elementIndex, element =>
            {
                if (!VisualEffectAssetEditing.TryRemoveTrack(element, property))
                {
                    return "The element has no such track.";
                }

                Selection.RemoveBranch(TrackPath(elementIndex, property));
                return null;
            }),
            rebuildInspector: true);

    internal bool AddKey(int elementIndex, VisualEffectProperty property)
        => TryEdit(
            $"Add {VisualEffectProperties.GetName(property)} key",
            () => WithElement(elementIndex, element =>
            {
                if (!VisualEffectAssetEditing.TryAddKey(_asset!, element, property, out double time, out string error))
                {
                    return error;
                }

                var track = element.FindTrack(property)!;
                int index = 0;
                while (track.Keys[index].Time != time)
                {
                    index++;
                }

                Selection.Insert(TrackPath(elementIndex, property) + "/key", track.KeyCount - 1, index);
                return null;
            }),
            rebuildInspector: true);

    internal bool AddTimelineKey(int elementIndex, VisualEffectProperty property, double time)
    {
        int keyIndex = -1;
        bool added = TryEdit(
            $"Add {VisualEffectProperties.GetName(property)} key",
            () => WithElement(elementIndex, element =>
            {
                if (!VisualEffectAssetEditing.TryAddKeyAt(_asset!, element, property, time, out keyIndex, out string error))
                {
                    return error;
                }

                Selection.Insert(TrackPath(elementIndex, property) + "/key", element.FindTrack(property)!.KeyCount - 1, keyIndex);
                return null;
            }),
            rebuildInspector: true);
        if (added)
        {
            Selection.Select(GetTimelineKeyId(elementIndex, property, keyIndex));
        }

        return added;
    }

    internal bool ResizeTimelineLifetime(int elementIndex, double start, double? end)
        => TryEdit("Element lifetime",
            () => WithElement(elementIndex, element => VisualEffectAssetEditing.TrySetLifetime(_asset!, element, start, end, out string error) ? null : error),
            rebuildInspector: true);

    internal bool RemoveKey(int elementIndex, VisualEffectProperty property, int keyIndex)
        => TryEdit(
            $"Remove {VisualEffectProperties.GetName(property)} key",
            () => WithElement(elementIndex, element =>
            {
                if (!VisualEffectAssetEditing.TryRemoveKey(element, property, keyIndex, out string error))
                {
                    return error;
                }

                Selection.Remove(TrackPath(elementIndex, property) + "/key", element.FindTrack(property)!.KeyCount + 1, keyIndex);
                return null;
            }),
            rebuildInspector: true);

    internal bool SetKeyTime(int elementIndex, VisualEffectProperty property, int keyIndex, double time)
        => TryEdit(
            $"{VisualEffectProperties.GetName(property)} key time",
            () => WithElement(elementIndex, element =>
            {
                if (!VisualEffectAssetEditing.TrySetKeyTimeInEffect(_asset!, element, property, keyIndex, time, out int newIndex, out string error))
                {
                    return error;
                }

                Selection.Move(TrackPath(elementIndex, property) + "/key", keyIndex, newIndex);
                return null;
            }),
            rebuildInspector: true);

    internal bool SetKeyValue(int elementIndex, VisualEffectProperty property, int keyIndex, Vector4 value)
        => TryEdit(
            $"{VisualEffectProperties.GetName(property)} key value",
            () => WithElement(elementIndex, element => VisualEffectAssetEditing.TrySetKeyValue(element, property, keyIndex, value, out string error) ? null : error));

    private string? WithElement(int index, Func<VisualEffectElement, string?> change)
    {
        if (_asset == null || index < 0 || index >= _asset.Elements.Count)
        {
            return "There is no such element.";
        }

        return change(_asset.Elements[index]);
    }

    private const string ElementPrefix = "elements/element";
    private const string AnchorGroup = "anchor";
    private const string EndAnchorGroup = "end_anchor";
    private const string PathGroup = "path";
    private const string VelocityFrameGroup = "velocity_frame";
    private const string ResourcesGroup = "resources";
    private const string BindingGroup = "binding";
    private const string RibbonGroup = "ribbon";
    private const string WidthOverTrailGroup = "width_over_trail";
    private const string BeamGroup = "beam";
    private const string WidthOverLengthGroup = "width_over_length";
    private const string ColorOverLengthGroup = "color_over_length";
    private const string AppearanceGroup = "appearance";
    private const string TracksGroup = "tracks";
    private const string FlipbookGroup = "flipbook";
    private const string MorphGroup = "morph";

    private static string TrackPath(int elementIndex, VisualEffectProperty property)
        => $"{ElementPrefix}{elementIndex}/{TracksGroup}/track_{VisualEffectProperties.GetName(property)}";

    internal Guid GetTimelineTrackId(int elementIndex, VisualEffectProperty property)
        => Selection.GetId(TrackPath(elementIndex, property));

    internal Guid GetTimelineKeyId(int elementIndex, VisualEffectProperty property, int keyIndex)
        => Selection.GetId(TrackPath(elementIndex, property) + "/key" + keyIndex);

    private void BuildSelectionProjection()
    {
        Selection.BeginProjection();
        Selection.Add("effect");
        for (int index = 0; index < _asset!.Elements.Count; index++)
        {
            var element = _asset.Elements[index];
            string path = ElementPrefix + index;
            Selection.AddEntry(path, ElementTitle(element, index));
            if (element is VisualEffectMeshElement or VisualEffectParticlesElement)
            {
                Selection.Add(path + "/" + AnchorGroup);
                Selection.Add(path + "/" + EndAnchorGroup);
                if (element is VisualEffectParticlesElement)
                {
                    Selection.Add(path + "/" + VelocityFrameGroup);
                }

                Selection.Add(path + "/" + ResourcesGroup);
            }
            else if (element is VisualEffectBoundMeshesElement or VisualEffectGroupTintElement)
            {
                Selection.Add(path + "/" + BindingGroup);
            }
            else if (element is VisualEffectTrailElement)
            {
                Selection.Add(path + "/" + BindingGroup);
                Selection.Add(path + "/" + RibbonGroup);
                AddKeyPaths($"{path}/{RibbonGroup}/{WidthOverTrailGroup}", "key", ((VisualEffectTrailElement)element).WidthOverTrail.Keys.Count);
                Selection.Add(path + "/" + AppearanceGroup);
            }

            else if (element is VisualEffectScreenVeilElement)
            {
                Selection.Add(path + "/" + AppearanceGroup);
            }
            else if (element is VisualEffectBeamElement beam)
            {
                Selection.Add(path + "/" + AnchorGroup);
                Selection.Add(path + "/" + EndAnchorGroup);
                Selection.Add(path + "/" + BeamGroup);
                AddKeyPaths($"{path}/{BeamGroup}/{WidthOverLengthGroup}", "key", beam.WidthOverLength?.Keys.Count ?? 0);
                Selection.Add(path + "/" + AppearanceGroup);
                AddKeyPaths($"{path}/{AppearanceGroup}/{ColorOverLengthGroup}", "color", beam.ColorOverLength?.ColorKeys.Count ?? 0);
                AddKeyPaths($"{path}/{AppearanceGroup}/{ColorOverLengthGroup}", "alpha", beam.ColorOverLength?.AlphaKeys.Count ?? 0);
            }

            Selection.Add(path + "/" + TracksGroup);
            foreach (var track in element.Tracks)
            {
                string trackPath = TrackPath(index, track.Property);
                Selection.Add(trackPath);
                for (int key = 0; key < track.Track.KeyCount; key++)
                {
                    Selection.Add(trackPath + "/key" + key);
                }
            }
        }

        Selection.EndProjection();
    }

    private void AddKeyPaths(string path, string kind, int count)
    {
        Selection.Add(path);
        for (int index = 0; index < count; index++)
        {
            Selection.Add($"{path}/{kind}{index}");
        }
    }

    private EffectEditSnapshot CaptureSnapshot()
    {
        BuildSelectionProjection();
        return new EffectEditSnapshot(VisualEffectAssetEditing.Capture(_asset!), Selection.Capture());
    }

    private void RestoreSnapshot(EffectEditSnapshot snapshot)
    {
        if (_asset != null)
        {
            _asset = VisualEffectAssetEditing.Restore(snapshot.Data, _asset);
            Selection.Restore(snapshot.Ids);
            BuildSelectionProjection();
            _historyStatusRefreshPending = true;
        }
    }

    private void OnDocumentChanged(bool rebuildInspector)
    {
        Selection.Publish();
        _highlightRefreshPending = true;
        if (_viewport != null)
        {
            _previewRefreshTime ??= _viewport.SeekTargetSeconds;
            _viewport.InvalidateAssessment();
            _previewRestartDelay = 0.2;
            UpdatePreviewProblemsText();
        }

        if (rebuildInspector)
        {
            _inspectorRebuildPending = true;
        }

        TimelineDataChanged?.Invoke();
    }

    // ---- Preview -------------------------------------------------------------------------------------------

    private void OpenPreview()
    {
        if (_viewport == null || _asset == null)
        {
            return;
        }

        _previewRestartDelay = 0;
        _previewRefreshTime = null;
        _viewport.Open(_asset);
        FramePreview();
        UpdatePreviewProblemsText();
        UpdatePlaybackText();
    }

    private void FramePreview()
    {
        if (_viewport != null && _viewportPanel != null)
        {
            _viewportPanel.FocusBounds(_viewport.GetFocusBounds());
        }
    }

    private void RestartPreview(bool keepTime)
    {
        if (_viewport == null || _asset == null)
        {
            return;
        }

        double seconds = _previewRefreshTime ?? _viewport.PublishedSeconds;
        _previewRestartDelay = 0;
        _previewRefreshTime = null;
        if (keepTime)
        {
            _viewport.RestartAt(_asset, seconds);
        }
        else
        {
            _viewport.Start(_asset);
        }

        UpdatePreviewProblemsText();
        UpdatePlaybackText();
    }

    internal void SeekPreview(float seconds)
    {
        if (_viewport == null || _asset == null || !float.IsFinite(seconds))
        {
            return;
        }

        double target = seconds == (float)_asset.DurationSeconds ? _asset.DurationSeconds : seconds;
        if (_previewRestartDelay > 0)
        {
            _viewport.Playback.Pause();
            _previewRefreshTime = target;
        }
        else
        {
            _viewport.RequestSeek(target);
        }

        UpdatePreviewProblemsText();
        UpdatePlaybackText();
    }

    internal void CancelPreviewSeek()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.Playback.Pause();
        _viewport.CancelSeek();
        _previewRefreshTime = null;
        UpdatePlaybackText();
    }

    internal void TogglePlayback()
    {
        if (_viewport == null)
        {
            return;
        }

        VisualEffectPreviewPlayback playback = _viewport.Playback;
        if (playback.IsPaused)
        {
            playback.Resume();
            if (!playback.HasEffect && !IsPreviewSeeking)
            {
                RestartPreview(false);
            }
        }
        else
        {
            playback.Pause();
        }

        _viewport.ClearOpeningNote();
        UpdatePreviewProblemsText();
        UpdatePlaybackText();
    }

    internal void StepPreview()
    {
        if (_viewport == null || IsPreviewSeeking)
        {
            return;
        }

        VisualEffectPreviewPlayback playback = _viewport.Playback;
        playback.Pause();
        if (!playback.HasEffect)
        {
            RestartPreview(false);
        }
        else
        {
            playback.StepOnce();
        }

        _viewport.ClearOpeningNote();
        UpdatePreviewProblemsText();
        UpdatePlaybackText();
    }

    // ---- The preview as the playback bar of the effect timeline sees it (ADR-0550) -----------------------------------

    string? ITimelineTransport.UnavailableReason => _viewport == null ? "The preview needs the editor runtime."
        : _asset == null ? "No document is open."
        : _viewport.Playback.Failure.Length > 0 || _viewport.Assessment.State == VisualEffectPreviewState.Blocked
            ? "Cannot play: see Problems." : null;

    TimelineTransportStatus ITimelineTransport.Status => IsPreviewSeeking ? TimelineTransportStatus.Seeking
        : IsPreviewPaused || HasPreviewEnded ? TimelineTransportStatus.Paused : TimelineTransportStatus.Playing;

    double ITimelineTransport.TimeSeconds => PreviewSeconds;

    double? ITimelineTransport.DurationSeconds => _asset?.DurationSeconds;

    double ITimelineTransport.FrameSeconds => _stepsPerSecond > 0 ? 1.0 / _stepsPerSecond : 1.0 / 60;

    float ITimelineTransport.SeekProgress => _viewport?.SeekTargetSeconds is { } target and > 0
        ? (float)Math.Clamp(_viewport.Playback.ElapsedSeconds / target, 0, 1)
        : 0f;

    bool ITimelineTransport.Loop => _loop;

    float ITimelineTransport.Speed => _speed;

    // The effect stopped at its end and does not start again by itself.
    private bool HasPreviewEnded => !_loop && _viewport?.Playback is { HasEnded: true };

    void ITimelineTransport.TogglePlayPause()
    {
        if (IsPreviewSeeking)
        {
            CancelPreviewSeek();
        }
        else if (HasPreviewEnded && !IsPreviewPaused)
        {
            RestartPreview(false);
        }
        else
        {
            TogglePlayback();
        }
    }

    // Step 0 at once, not a replay, so that Play can follow.
    void ITimelineTransport.GoToStart()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.Playback.Pause();
        _viewport.ClearOpeningNote();
        RestartPreview(false);
    }

    void ITimelineTransport.SeekTo(double seconds)
    {
        if (_viewport == null || _asset == null)
        {
            return;
        }

        if (seconds <= 0)
        {
            ((ITimelineTransport)this).GoToStart();
            return;
        }

        _viewport.Playback.Pause();
        SeekPreview((float)Math.Min(seconds, _asset.DurationSeconds));
    }

    void ITimelineTransport.StepFrame(int direction)
    {
        if (direction > 0)
        {
            CancelPreviewSeek();
            StepPreview();
            return;
        }

        double from = _viewport?.SeekTargetSeconds ?? PreviewSeconds;
        ((ITimelineTransport)this).SeekTo(from - ((ITimelineTransport)this).FrameSeconds);
    }

    void ITimelineTransport.CancelSeek() => CancelPreviewSeek();

    void ITimelineTransport.SetLoop(bool loop)
    {
        SetPreviewLoop(loop);
        UpdatePlaybackText();
    }

    void ITimelineTransport.SetSpeed(float speed)
    {
        if (speed > 0f && float.IsFinite(speed))
        {
            _speed = speed;
            UpdatePlaybackText();
        }
    }

    private void ApplyPreviewEntity()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.SetStandIn(_previewEntityAssetId);
        OpenPreview();
        // The clips offered by Preview clip are those of the new stand-in.
        _inspectorRebuildPending = true;
        _highlightRefreshPending = true;
    }

    private void ApplyPreviewEnd()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.SetEndStandIn(_previewEndEntityAssetId, _previewEndDistance);
        RestartPreview(false);
        // The bones offered on the end anchor are those of the new entity.
        _inspectorRebuildPending = true;
        _highlightRefreshPending = true;
    }

    // Each clip setting restarts the preview at step 0 with a new assessment, keeping pause (ADR-0377). Clip loop restarts too,
    // unlike Loop: the loop of a clip changes the poses shown after its end, so the picture of a given step.
    private void ApplyPreviewClip()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.SetPreviewClip(_previewClipName, _previewClipSpeed, _previewClipLoop);
        RestartPreview(false);
    }

    private void SetPreviewCadence(int stepsPerSecond)
    {
        _stepsPerSecond = stepsPerSecond;
        if (_viewport != null)
        {
            _viewport.Playback.StepsPerSecond = stepsPerSecond;
            RestartPreview(false);
        }
    }

    private void SetPreviewLoop(bool loop)
    {
        _loop = loop;
        if (_viewport != null)
        {
            _viewport.Playback.Loop = loop;
        }
    }

    private void UpdatePlaybackText()
    {
        if (_viewport == null)
        {
            return;
        }

        VisualEffectPreviewPlayback playback = _viewport.Playback;
        string text;
        if (playback.Failure.Length > 0)
        {
            text = "Cannot play: " + playback.Failure;
        }
        else if (_viewport.Assessment.State == VisualEffectPreviewState.Blocked)
        {
            text = "Cannot play: see Problems.";
        }
        else if (_previewRefreshTime.HasValue)
        {
            text = "Waiting to replay edited preview.";
        }
        else if (playback.TotalSteps > 0)
        {
            // The time and the play or pause state are in the playback bar.
            text = string.Create(
                CultureInfo.InvariantCulture,
                $"Step {Math.Min(playback.StepIndex, playback.TotalSteps)} / {playback.TotalSteps}   ({playback.StepsPerSecond} steps/s){(playback.HasEnded ? "   ended" : string.Empty)}");
        }
        else
        {
            text = "World time; 60 Hz seek is approximate" + (playback.HasEnded ? "   ended" : string.Empty);
        }

        if (!string.Equals(text, _shownPlaybackText, StringComparison.Ordinal))
        {
            _shownPlaybackText = text;
            if (_playbackText != null)
            {
                _playbackText.Text = FTTokenizer.EscapeMarkdown(text);
            }
        }

        if (_previewWorldContent != null)
        {
            _previewWorldContent.Visibility = playback.ReplayTargetSeconds.HasValue ? Visibility.Hidden : Visibility.Visible;
        }

        PreviewTransportChanged?.Invoke();
    }

    // ---- Inspector rows ------------------------------------------------------------------------------------

    private void RefreshInspectorRows()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_asset == null)
        {
            _headerText!.Text = "[b]Visual effect[/b]";
            _sourceText!.Text = "No visual effect asset loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _headerText!.Text = EditorMarkup.Bold(_asset.Name ?? string.Empty);
        _sourceText!.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);

        var builder = new InspectorBuilder();
        BuildEffectCategory(builder);
        BuildCapturesCategory(builder);
        BuildElementsCategory(builder);
        BuildProblemsCategory(builder);
        BuildPreviewCategory(builder);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
        Selection.Reveal(_inspector);
    }

    private void BuildEffectCategory(InspectorBuilder builder)
    {
        var effect = builder.Category("effect", "Effect");
        effect.Property(
            "name",
            Property("Name", () => _asset!.Name ?? string.Empty, value => _asset!.Name = value, string.Empty),
            "Name");
        effect.Property(
            "duration",
            Property("Duration", () => _asset!.DurationSeconds, value => _asset!.DurationSeconds = Math.Round(value, 6), 1.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.001, Maximum = 3600.0, Step = 0.05 }),
            "Duration (s)",
            "How long the effect lasts. It covers the elements and the life of their particles.");
        effect.Property(
            "seed",
            Property("Seed", () => _asset!.Seed, value => _asset!.Seed = value, VisualEffectAsset.DefaultSeed),
            "Seed",
            "The seed of the random draws; a play can replace it with the play parameter 'seed'.");
        effect.Property(
            "random_seed",
            Property("Random seed", () => _asset!.RandomSeed, value => _asset!.RandomSeed = value, false),
            "New seed at each play",
            "On: each play that gives no 'seed' draws a new one, so it differs from the others. The preview always shows the same one, until you change the seed above.");
        effect.Property(
            "draw_order",
            Property("Draw order", () => _asset!.DrawOrder, value => _asset!.DrawOrder = value, 0),
            "Draw order",
            "The order of the particles, trails and beams of the effect among the translucent objects of the view, compared before the distance: the smaller value is drawn first. 1 keeps them over a translucent model of 0, -1 behind it. The meshes of the effect do not read it.");

        var parameters = effect.Group("parameters", "Play parameters");
        for (int index = 0; index < _asset!.Parameters.Count; index++)
        {
            int parameterIndex = index;
            var group = parameters.Group($"parameter{parameterIndex}", $"Parameter {parameterIndex + 1}  {_asset.Parameters[parameterIndex].Name}");
            group.Property(
                "name",
                new InspectorProperty<string>(
                        () => ParameterAt(parameterIndex)?.Name ?? string.Empty,
                        value =>
                        {
                            RenameParameter(parameterIndex, value);
                            return true;
                        })
                    .WithDefaultValue(string.Empty),
                "Name");
            group.Property(
                "default",
                Property(
                    "Parameter default",
                    () => ParameterAt(parameterIndex)?.DefaultValue ?? 0f,
                    value => SetParameter(parameterIndex, parameter => parameter.DefaultValue = MathF.Round(value, 4)),
                    1f),
                "Default value");
            group.CustomRow("remove", CreateButton("Remove", () => RemoveParameter(parameterIndex)), spansRow: true);
        }

        parameters.CustomRow("add", CreateButton("Add parameter", () => AddParameter(), preferredWidth: null), spansRow: true);
        BuildBoneWalkRows(effect);
    }

    // ADR-0385: the bone walks the anchors cite, edited through VisualEffectAssetEditing so that a refused value leaves the walk as it was.
    private void BuildBoneWalkRows(InspectorNodeBuilder effect)
    {
        var walks = effect.Group("bone_walks", "Bone walks");
        for (int index = 0; index < _asset!.BoneWalks.Count; index++)
        {
            int walkIndex = index;
            var group = walks.Group($"walk{walkIndex}", $"Walk {walkIndex + 1}  {_asset.BoneWalks[walkIndex].Name}");
            group.Property(
                "name",
                new InspectorProperty<string>(
                        () => BoneWalkAt(walkIndex)?.Name ?? string.Empty,
                        value =>
                        {
                            RenameBoneWalk(walkIndex, value);
                            return true;
                        })
                    .WithDefaultValue(string.Empty),
                "Name",
                "The name the anchors cite; renaming the walk renames their citations.");
            group.Property(
                "target",
                BoneWalkProperty(walkIndex, "Bone walk target", w => w.Target, (w, value) => w.Target = value.Trim(), string.Empty),
                "Target",
                "The entity whose skeleton is walked, or a $role. The anchors that cite the walk take it.");
            group.Property(
                "child_path",
                BoneWalkProperty(walkIndex, "Bone walk child path", w => w.ChildPath ?? string.Empty, (w, value) => w.ChildPath = OptionalChildPath(value), string.Empty),
                "Child path",
                "Case-sensitive child names separated by '/'. Empty: the target itself.");
            group.Property(
                "law",
                BoneWalkProperty(walkIndex, "Bone walk law", w => w.Law, (w, value) =>
                {
                    w.Law = value;
                    if (value == VisualEffectBoneWalkLaw.Uniform)
                    {
                        w.StepMin = VisualEffectBoneWalk.DefaultStepMin;
                        w.StepMax = null;
                        w.Initial = 0;
                    }
                    else
                    {
                        w.StepMax ??= w.StepMin;
                    }
                }, VisualEffectBoneWalkLaw.Walk, rebuild: true),
                "Law",
                "Walk: the previous rank plus a step drawn between the bounds, modulo the number of bones. Uniform: any rank.");
            if (BoneWalkAt(walkIndex)?.Law == VisualEffectBoneWalkLaw.Walk)
            {
                group.Property(
                    "step_min",
                    BoneWalkProperty(walkIndex, "Bone walk step min", w => w.StepMin, (w, value) => w.StepMin = value, VisualEffectBoneWalk.DefaultStepMin)
                        .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Step = 1 }),
                    "Step min",
                    "The smallest step, 0 or more.");
                group.Property(
                    "step_max",
                    BoneWalkProperty(walkIndex, "Bone walk step max", w => w.StepMax ?? w.StepMin, (w, value) => w.StepMax = value, VisualEffectBoneWalk.DefaultStepMin)
                        .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Step = 1 }),
                    "Step max",
                    "The largest step, at least the smallest.");
                group.Property(
                    "initial",
                    BoneWalkProperty(walkIndex, "Bone walk initial", w => w.Initial, (w, value) => w.Initial = value, 0)
                        .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Step = 1 }),
                    "Initial rank",
                    "The previous rank before the first draw.");
            }

            group.Property(
                "bones",
                BoneWalkProperty(walkIndex, "Bone walk bones", w => w.Bones == null ? string.Empty : string.Join(", ", w.Bones), (w, value) =>
                {
                    var names = new List<string>();
                    SetList(names, value);
                    w.Bones = names.Count == 0 ? null : names;
                }, string.Empty),
                "Bones",
                "Joint names in rank order, separated by commas. Empty: the skeleton bones of the skin of the target, by palette index, without the declared attach points.");
            group.CustomRow("remove", CreateButton("Remove", () => RemoveBoneWalk(walkIndex)), spansRow: true);
        }

        walks.CustomRow("add", CreateButton("Add bone walk", () => AddBoneWalk(), preferredWidth: null), spansRow: true);
    }

    private InspectorProperty<T> BoneWalkProperty<T>(int index, string label, Func<VisualEffectBoneWalk, T> read, Action<VisualEffectBoneWalk, T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => BoneWalkAt(index) is { } walk ? read(walk) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditBoneWalk(_asset!, index, walk => write(walk, value), out string error) ? null : error,
                    rebuild))
            .WithDefaultValue(defaultValue);
    }

    private void BuildElementsCategory(InspectorBuilder builder)
    {
        var elements = builder.Category("elements", "Elements");
        if (_asset!.Elements.Count == 0)
        {
            elements.Header("none", "This effect has no element.");
        }

        for (int index = 0; index < _asset.Elements.Count; index++)
        {
            BuildElement(elements, index);
        }

        var add = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        add.TryAddChild(CreateButton("Add mesh", () => AddElement(VisualEffectElementType.Mesh), preferredWidth: null));
        add.TryAddChild(CreateButton("Add particles", () => AddElement(VisualEffectElementType.Particles), preferredWidth: null));
        add.TryAddChild(CreateButton("Add bound meshes", () => AddElement(VisualEffectElementType.BoundMeshes), preferredWidth: null));
        add.TryAddChild(CreateButton("Add trail", () => AddElement(VisualEffectElementType.Trail), preferredWidth: null));
        add.TryAddChild(CreateButton("Add beam", () => AddElement(VisualEffectElementType.Beam), preferredWidth: null));
        add.TryAddChild(CreateButton("Add group tint", () => AddElement(VisualEffectElementType.GroupTint), preferredWidth: null));
        add.TryAddChild(CreateButton("Add screen veil", () => AddElement(VisualEffectElementType.ScreenVeil), preferredWidth: null));
        elements.CustomRow("add", add, spansRow: true);
    }

    private void BuildElement(InspectorNodeBuilder elements, int index)
    {
        VisualEffectElement element = _asset!.Elements[index];
        var group = elements.Group($"element{index}", ElementTitle(element, index));

        group.Property(
            "name",
            new InspectorProperty<string>(
                    () => ElementAt<VisualEffectElement>(index)?.Name ?? string.Empty,
                    value => TryEdit(
                        "Element name",
                        () => VisualEffectAssetEditing.TryRenameElement(_asset!, index, value, out string error) ? null : error,
                        rebuildInspector: true))
                .WithDefaultValue(string.Empty),
            "Name");
        group.Property(
            "start",
            ElementProperty<VisualEffectElement, double>(index, "Element start", e => e.StartSeconds, (e, value) => e.StartSeconds = Math.Round(value, 6), 0.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Start (s)");
        group.Property(
            "hasend",
            ElementProperty<VisualEffectElement, bool>(
                index,
                "Element end",
                e => e.EndSeconds.HasValue,
                (e, value) => e.EndSeconds = value ? _asset!.DurationSeconds : null,
                false,
                rebuild: true),
            "Has end",
            "Off: the element lasts until the end of the effect.");
        if (element.EndSeconds.HasValue)
        {
            group.Property(
                "end",
                ElementProperty<VisualEffectElement, double>(index, "Element end", e => e.EndSeconds ?? e.StartSeconds, (e, value) => e.EndSeconds = Math.Round(value, 6), 0.0)
                    .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
                "End (s)");
        }

        switch (element)
        {
            case VisualEffectMeshElement:
                BuildAnchorRows(group, index);
                BuildPathRows(group, index);
                BuildMeshRows(group.Group(ResourcesGroup, "Resources"), index);
                BuildMeshFlipbookRows(group.Group(FlipbookGroup, "Flipbook"), index);
                BuildMeshMorphRows(group.Group(MorphGroup, "Morph"), index);
                break;
            case VisualEffectParticlesElement:
                BuildAnchorRows(group, index);
                BuildPathRows(group, index);
                BuildVelocityFrameRows(group.Group(VelocityFrameGroup, "Initial Velocity Frame"), index);
                BuildParticlesRows(group.Group(ResourcesGroup, "Resources"), index);
                break;
            case VisualEffectBoundMeshesElement:
                BuildBoundMeshesRows(group.Group(BindingGroup, "Binding"), index);
                break;
            case VisualEffectTrailElement:
                BuildTrailBindingRows(group.Group(BindingGroup, "Binding"), index);
                BuildTrailRibbonRows(group.Group(RibbonGroup, "Ribbon"), index);
                BuildTrailAppearanceRows(group.Group(AppearanceGroup, "Appearance"), index);
                break;
            case VisualEffectBeamElement:
                BuildAnchorRows(group, index);
                BuildBeamEndRows(group.Group(EndAnchorGroup, "End anchor"), index);
                BuildBeamRows(group.Group(BeamGroup, "Beam"), index);
                BuildBeamAppearanceRows(group.Group(AppearanceGroup, "Appearance"), index);
                break;
            case VisualEffectGroupTintElement:
                group.Group(BindingGroup, "Render group").Property(
                    "group",
                    TintedGroupProperty(index),
                    "Group",
                    "The name of a render group, as the Group of the Render Group components of the world writes it.");
                break;
            case VisualEffectScreenVeilElement:
                BuildScreenVeilRows(group.Group(AppearanceGroup, "Appearance"), index);
                break;
        }

        BuildTrackRows(group, index);

        var buttons = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        buttons.TryAddChild(CreateButton("Move up", () => MoveElement(index, -1), preferredWidth: null));
        buttons.TryAddChild(CreateButton("Move down", () => MoveElement(index, 1), preferredWidth: null));
        buttons.TryAddChild(CreateButton("Remove element", () => RemoveElement(index), preferredWidth: null));
        group.CustomRow("actions", buttons, spansRow: true);
    }

    private static string ElementTitle(VisualEffectElement element, int index) => string.IsNullOrWhiteSpace(element.Name)
        ? $"{index + 1}  {DescribeType(element.Type)}"
        : $"{index + 1}  {DescribeType(element.Type)}  {element.Name}";

    private void BuildMeshRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "model",
            // The rows are built again: the morph clips offered are those of the model.
            ElementProperty<VisualEffectMeshElement, Guid>(index, "Mesh model", e => e.ModelAssetId, (e, value) => e.ModelAssetId = value, Guid.Empty, rebuild: true)
                .WithEditorKey(ModelEditorKey),
            "Model");
        BuildMeshCaptureRows(group, index);
        group.Property(
            "blend",
            ElementProperty<VisualEffectMeshElement, RiggedMaterialBlendMode>(index, "Mesh blend", e => e.Blend, (e, value) => e.Blend = value, RiggedMaterialBlendMode.Alpha),
            "Blend");
        group.Property(
            "doublesided",
            ElementProperty<VisualEffectMeshElement, bool>(index, "Mesh double sided", e => e.DoubleSided, (e, value) => e.DoubleSided = value, false),
            "Double sided");
        group.Property(
            "rotation",
            ElementProperty<VisualEffectMeshElement, Vector3>(index, "Mesh rotation", e => e.RotationDegrees, (e, value) => e.RotationDegrees = RoundVector(value), Vector3.Zero),
            "Rotation (degrees)");
        group.Property(
            "facing",
            new InspectorProperty<CameraFacingMode>(
                    () => ElementAt<VisualEffectMeshElement>(index)?.Facing ?? CameraFacingMode.None,
                    value => TryEdit("Mesh facing", () => VisualEffectAssetEditing.TrySetMeshFacing(_asset!, index, value, out string error) ? null : error))
                .WithDefaultValue(CameraFacingMode.None),
            "Facing",
            "The camera of each view the +Z side of the mesh looks at; the rotation applies in its axes. Camera plane: the same for every mesh of the view. "
                + "Camera position: towards the eye. Camera yaw: towards the eye about the vertical of the world.");
        // ADR-0415: leaving the background gives the priority back in the same edit, since the format refuses it alone.
        group.Property(
            "render_layer",
            ElementProperty<VisualEffectMeshElement, MeshRenderLayer>(index, "Mesh render layer", e => e.RenderLayer, (e, value) =>
            {
                e.RenderLayer = value;
                if (value != MeshRenderLayer.Background)
                {
                    e.BackgroundPriority = 0;
                }
            }, MeshRenderLayer.Default, rebuild: true),
            "Render layer",
            "Background: drawn after the sky of the view and behind every ordinary mesh. An opacity track fades it.");
        if (ElementAt<VisualEffectMeshElement>(index)?.RenderLayer == MeshRenderLayer.Background)
        {
            group.Property(
                "background_priority",
                ElementProperty<VisualEffectMeshElement, int>(index, "Mesh background priority", e => e.BackgroundPriority, (e, value) => e.BackgroundPriority = value, 0)
                    .WithMetadata(new InspectorPropertyMetadata { Step = 1.0 }),
                "Background priority",
                "Higher priorities are drawn later, in front of the lower ones.");
        }
    }

    private void BuildScreenVeilRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "blend",
            ScreenVeilProperty(index, "Veil blend", e => e.Blend, (e, value) => e.Blend = value, SpriteBlendMode.AlphaBlend),
            "Blend",
            "How the colour covers the picture: AlphaBlend towards the colour, Additive adds it, Subtractive removes it. The opacity weighs the three.");
        group.Property(
            "layer",
            ScreenVeilProperty(index, "Veil layer", e => e.Layer, (e, value) => e.Layer = value, ScreenEffectLayer.BelowUI),
            "Layer",
            "Under the interface or above it. Ignored while the veil has its own order.");
        group.Property(
            "hasorder",
            ScreenVeilProperty(index, "Veil order", e => e.SortOrder.HasValue, (e, value) => e.SortOrder = value ? ScreenLayerOrder.Veil : null, false, rebuild: true),
            "Own order",
            "On: the veil takes this order among the screen-space layers of the view, whatever its layer.");
        if (ElementAt<VisualEffectScreenVeilElement>(index)?.SortOrder != null)
        {
            group.Property(
                "order",
                ScreenVeilProperty(index, "Veil order", e => e.SortOrder ?? ScreenLayerOrder.Veil, (e, value) => e.SortOrder = value, ScreenLayerOrder.Veil),
                "Order",
                "A higher order draws later: 100 for the veils, 200 for the 2D layer, 1000 for the interface.");
        }
    }

    // A value the format refuses is refused here with its reason, and the effect stays as it was.
    private InspectorProperty<T> ScreenVeilProperty<T>(int index, string label, Func<VisualEffectScreenVeilElement, T> read, Action<VisualEffectScreenVeilElement, T> write, T defaultValue, bool rebuild = false)
        => new InspectorProperty<T>(
                () => ElementAt<VisualEffectScreenVeilElement>(index) is { } veil ? read(veil) : defaultValue,
                value => TryEdit(label, () =>
                {
                    if (ElementAt<VisualEffectScreenVeilElement>(index) is not { } veil)
                    {
                        return null;
                    }

                    T before = read(veil);
                    write(veil, value);
                    if (VisualEffectScreenVeilElement.GetBlendName(veil.Blend) == null)
                    {
                        write(veil, before);
                        return "A screen veil is drawn alpha, additive or subtractive.";
                    }

                    return null;
                }, rebuildInspector: rebuild))
            .WithDefaultValue(defaultValue);

    // ADR-0384: the cells of a texture atlas the mesh shows one after the other. Every row goes through
    // VisualEffectAssetEditing.TryEditMeshFlipbook, so a value the format refuses is refused here with its reason.
    private void BuildMeshFlipbookRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "enabled",
            new InspectorProperty<bool>(
                    () => ElementAt<VisualEffectMeshElement>(index)?.Flipbook != null,
                    value => TryEdit(
                        "Mesh flipbook",
                        () => VisualEffectAssetEditing.TrySetMeshFlipbook(_asset!, index, value)
                            ? null
                            : value && ElementAt<VisualEffectMeshElement>(index)?.FindTrack(VisualEffectProperty.UvOffset) != null
                                ? "A flipbook does not go with a uv_offset track: remove the track first."
                                : "The flipbook is already in this state.",
                        rebuildInspector: true))
                .WithDefaultValue(false),
            "Animate cells",
            "On: the mesh shows one cell of its texture at a time, read row by row from the top; its UV cover one cell.");
        if (ElementAt<VisualEffectMeshElement>(index)?.Flipbook == null)
        {
            return;
        }

        var whole = new InspectorPropertyMetadata { Step = 1.0 };
        group.Property("columns", FlipbookProperty(index, "Flipbook columns", f => f.Columns, (f, value) => f.Columns = value, 1).WithMetadata(whole), "Columns");
        group.Property("rows", FlipbookProperty(index, "Flipbook rows", f => f.Rows, (f, value) => f.Rows = value, 1).WithMetadata(whole), "Rows");
        group.Property(
            "cells_per_page",
            FlipbookProperty(index, "Flipbook cells per page", f => f.EffectiveCellsPerPage, (f, value) => f.CellsPerPage = value == f.CellCount ? null : value, 1)
                .WithMetadata(whole),
            "Cells per page",
            "A page is a block of cells that plays in turn; columns × rows is a multiple of it. All the cells by default.");
        group.Property(
            "frames_per_page",
            FlipbookProperty(index, "Flipbook images per page", f => f.EffectiveFramesPerPage, (f, value) => f.FramesPerPage = value == f.EffectiveCellsPerPage ? null : value, 1)
                .WithMetadata(whole),
            "Images per page",
            "The images shown before the next page. The cells per page by default.");
        group.Property(
            "frames_per_second",
            FlipbookProperty(index, "Flipbook images per second", f => f.FramesPerSecond, (f, value) => f.FramesPerSecond = Math.Round(value, 6),
                    VisualEffectAssetEditing.DefaultMeshFlipbookFramesPerSecond)
                .WithMetadata(new InspectorPropertyMetadata { Step = 1.0 }),
            "Images per second");
        group.Property(
            "start_frame",
            FlipbookProperty(index, "Flipbook start image", f => f.StartFrame, (f, value) => f.StartFrame = value, 0).WithMetadata(whole),
            "Start image",
            "The image shown when the element starts.");
    }

    private InspectorProperty<T> FlipbookProperty<T>(int index, string label, Func<VisualEffectMeshFlipbook, T> read, Action<VisualEffectMeshFlipbook, T> write, T defaultValue)
    {
        return new InspectorProperty<T>(
                () => ElementAt<VisualEffectMeshElement>(index)?.Flipbook is { } flipbook ? read(flipbook) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditMeshFlipbook(_asset!, index, flipbook => write(flipbook, value), out string error) ? null : error))
            .WithDefaultValue(defaultValue);
    }

    // ADR-0410: the clip is chosen among those of the model; the one of another model stays, marked missing. "(none)" plays none.
    private void BuildMeshMorphRows(InspectorNodeBuilder group, int index)
    {
        if (ElementAt<VisualEffectMeshElement>(index) is not { } mesh)
        {
            return;
        }

        var clips = new List<string>(VisualEffectMorphClips.Read(mesh.ModelAssetId));
        group.Property(
            "clip",
            new PreviewClipProperty(
                clips,
                () => ElementAt<VisualEffectMeshElement>(index)?.Morph?.Clip,
                value =>
                {
                    // The value already stored makes no history entry.
                    if (!string.Equals(value ?? string.Empty, ElementAt<VisualEffectMeshElement>(index)?.Morph?.Clip ?? string.Empty, StringComparison.Ordinal))
                    {
                        TryEdit("Morph clip", () => VisualEffectAssetEditing.TrySetMeshMorphClip(_asset!, index, value) ? null : "The morph clip did not change.", rebuildInspector: true);
                    }
                }),
            "Clip",
            clips.Count > 0
                ? "The morph clip of the model the mesh plays from the start of the element; (none) keeps the shape of the model."
                : "This model has no morph clip: a glTF file whose animations change morph weights gives it some.");
        if (mesh.Morph == null)
        {
            return;
        }

        group.Property(
            "speed",
            MorphProperty(index, "Morph speed", m => m.Speed, (m, value) => m.Speed = Math.Round(value, 6), 1.0)
                .WithMetadata(new InspectorPropertyMetadata { Step = 0.1 }),
            "Speed",
            "The seconds of the clip played in one second.");
        group.Property(
            "loop",
            MorphProperty(index, "Morph loop", m => m.Loop, (m, value) => m.Loop = value, false),
            "Loop",
            "On: the clip plays again when it ends. Off: its last shape is held.");
        group.Property(
            "start_seconds",
            MorphProperty(index, "Morph start", m => m.StartSeconds, (m, value) => m.StartSeconds = Math.Round(value, 6), 0.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Clip start (s)",
            "The time of the clip shown when the element starts.");
    }

    private InspectorProperty<T> MorphProperty<T>(int index, string label, Func<VisualEffectMeshMorph, T> read, Action<VisualEffectMeshMorph, T> write, T defaultValue)
    {
        return new InspectorProperty<T>(
                () => ElementAt<VisualEffectMeshElement>(index)?.Morph is { } morph ? read(morph) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditMeshMorph(_asset!, index, morph => write(morph, value), out string error) ? null : error))
            .WithDefaultValue(defaultValue);
    }

    private void BuildParticlesRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "particle",
            ElementProperty<VisualEffectParticlesElement, Guid>(index, "Particle effect", e => e.ParticleAssetId, (e, value) => e.ParticleAssetId = value, Guid.Empty)
                .WithEditorKey(ParticleEditorKey),
            "Particle effect");
        group.Property(
            "cameraoffset",
            ElementProperty<VisualEffectParticlesElement, string>(
                index,
                "Camera offset parameter",
                e => e.CameraOffsetParameter ?? string.Empty,
                (e, value) => e.CameraOffsetParameter = NullIfEmpty(value),
                string.Empty),
            "Camera offset parameter",
            "The play parameter that replaces the camera offset of the particles. Empty: the offset of the particle effect.");
        BuildParticleParameterRows(group, index);
    }

    private void BuildVelocityFrameRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "separate",
            ElementProperty<VisualEffectParticlesElement, bool>(index, "Separate velocity frame",
                e => e.VelocityFrame != null,
                (e, value) => e.VelocityFrame = value ? e.VelocityFrame ?? new EffectVelocityFrameData
                {
                    Target = e.Anchor?.Target is { Length: > 0 } target ? target : "$target",
                    ChildPath = e.Anchor?.ChildPath,
                } : null, false, rebuild: true),
            "Use separate frame",
            "Off: inherit the normal emission axes. On: set initial velocity axes for ordinary World emitters only.");

        if (ElementAt<VisualEffectParticlesElement>(index)?.VelocityFrame == null)
        {
            return;
        }

        // The target and the child path change the joints the bone list offers (ADR-0381): they rebuild the inspector.
        group.Property("target",
            FrameProperty("Velocity frame target", frame => frame.Target, (frame, value) => frame.Target = value.Trim(), string.Empty, rebuild: true),
            "Target", "The name of an entity of the world, or a $role. Preview has only one stand-in for all roles.");
        group.Property("child_path",
            FrameProperty("Velocity frame child path", frame => frame.ChildPath ?? string.Empty,
                (frame, value) => frame.ChildPath = OptionalChildPath(value), string.Empty, rebuild: true),
            "Child path", "Case-sensitive child names separated by '/'. Empty: the target itself.");
        EffectVelocityFrameData shownFrame = ElementAt<VisualEffectParticlesElement>(index)!.VelocityFrame!;
        group.Property("bone",
            JointOrText(
                FrameProperty("Velocity frame bone", frame => frame.Bone ?? string.Empty,
                    (frame, value) => frame.Bone = NullIfEmpty(value), string.Empty),
                shownFrame.Target,
                shownFrame.ChildPath),
            "Bone", "A joint of the resolved entity. Empty: its root axes.");
        group.Property("follow",
            FrameProperty("Velocity frame follow", frame => frame.Follow, (frame, value) => frame.Follow = value, true),
            "Follow", "On: read at every update. Off: read once when the element starts. Independent of Anchor Follow.");

        InspectorProperty<T> FrameProperty<T>(string label, Func<EffectVelocityFrameData, T> read, Action<EffectVelocityFrameData, T> write, T defaultValue, bool rebuild = false)
            => ElementProperty<VisualEffectParticlesElement, T>(index, label,
                e => e.VelocityFrame is { } frame ? read(frame) : defaultValue,
                (e, value) =>
                {
                    if (e.VelocityFrame is { } frame)
                    {
                        write(frame, value);
                    }
                }, defaultValue, rebuild);
    }

    private void BuildBoundMeshesRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "target",
            ElementProperty<VisualEffectBoundMeshesElement, string>(index, "Bound target", e => e.Target, (e, value) => e.Target = value.Trim(), string.Empty),
            "Target",
            "The name of an entity of the world, or a $role.");
        group.Property(
            "child_path",
            ElementProperty<VisualEffectBoundMeshesElement, string>(
                index, "Bound child path", e => e.ChildPath ?? string.Empty, (e, value) => e.ChildPath = OptionalChildPath(value), string.Empty),
            "Child path",
            "Case-sensitive child names separated by '/'. Empty: the target itself.");
        group.Property(
            "filter",
            ElementProperty<VisualEffectBoundMeshesElement, string>(index, "Bound component filter", e => e.ComponentNameFilter ?? string.Empty, (e, value) => e.ComponentNameFilter = NullIfEmpty(value), string.Empty),
            "Component filter",
            "Only the skinned meshes with this component name. Empty: all of them.");
        group.Property(
            "keepatend",
            ElementProperty<VisualEffectBoundMeshesElement, bool>(index, "Bound keep at end", e => e.KeepAtEnd, (e, value) => e.KeepAtEnd = value, false),
            "Keep at end",
            "On: the properties keep the value they reached instead of the value they had.");
        group.Property(
            "dissolve_noise_cells",
            ElementProperty<VisualEffectBoundMeshesElement, float>(
                    index, "Bound dissolve noise cells", e => e.DissolveNoiseCells, (e, value) => e.DissolveNoiseCells = MathF.Round(value, 4), SkinnedDissolve.DefaultNoiseCells)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.5, Maximum = 256.0, Step = 0.5 }),
            "Dissolve noise cells",
            "The grain of the dissolve: noise cells over the largest dimension of the model. More cells, smaller patches.");
    }

    // ADR-0380: every row of a trail goes through VisualEffectAssetEditing.TryEditTrail, so a value the format refuses is refused here
    // with its reason, and the effect stays as it was.
    private void BuildTrailBindingRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "mode",
            new InspectorProperty<VisualEffectTrailMode>(
                    () => ElementAt<VisualEffectTrailElement>(index)?.Mode ?? VisualEffectTrailMode.Band,
                    value => TryEdit(
                        "Trail mode",
                        () => VisualEffectAssetEditing.TrySetTrailMode(_asset!, index, value, out string error) ? null : error,
                        rebuildInspector: true))
                .WithDefaultValue(VisualEffectTrailMode.Band),
            "Mode",
            "Band: a ribbon between two points of what is followed. Line: a ribbon of its own width behind one point.");
        if (ElementAt<VisualEffectTrailElement>(index) is { Mode: VisualEffectTrailMode.Line } line)
        {
            group.Property(
                "source_element",
                new InspectorProperty<string>(
                        () => ElementAt<VisualEffectTrailElement>(index)?.SourceElement ?? string.Empty,
                        value => TryEdit(
                            "Trail source element",
                            () => VisualEffectAssetEditing.TrySetTrailSource(_asset!, index, value, out string error) ? null : error,
                            rebuildInspector: true))
                    .WithDefaultValue(string.Empty),
                "Follows",
                "The name of a mesh or particles element of this effect. Empty: the line follows the target below.");
            if (line.SourceElement != null)
            {
                return;
            }

            group.Property(
                "offset",
                TrailProperty(index, "Trail offset", t => t.Anchor?.Offset ?? Vector3.Zero, (t, value) => (t.Anchor ??= new EffectAnchorData()).Offset = RoundVector(value), Vector3.Zero),
                "Offset (m)",
                "From the followed point, in its axes.");
        }

        group.Property(
            "target",
            TrailProperty(index, "Trail target", t => t.Anchor?.Target ?? string.Empty, (t, value) =>
            {
                EffectAnchorData anchor = t.Anchor ??= new EffectAnchorData();
                anchor.Target = NullIfEmpty(value);
                ResetBonePoseSampleIfUnbound(anchor);
            }, string.Empty, rebuild: true),
            "Target",
            "The name of an entity of the world, or a $role.");
        // The child path changes the joints the bone list offers (ADR-0381): it rebuilds the inspector.
        group.Property(
            "child_path",
            TrailProperty(index, "Trail child path", t => t.Anchor?.ChildPath ?? string.Empty, (t, value) =>
            {
                EffectAnchorData anchor = t.Anchor ??= new EffectAnchorData();
                anchor.ChildPath = OptionalChildPath(value);
            }, string.Empty, rebuild: true),
            "Child path",
            "Case-sensitive child names separated by '/'. Empty: the target itself.");
        EffectAnchorData? shownAnchor = ElementAt<VisualEffectTrailElement>(index)?.Anchor;
        group.Property(
            "bone",
            JointOrText(
                TrailProperty(index, "Trail bone", t => t.Anchor?.Bone ?? string.Empty, (t, value) =>
                {
                    EffectAnchorData anchor = t.Anchor ??= new EffectAnchorData();
                    anchor.Bone = NullIfEmpty(value);
                    ResetBonePoseSampleIfUnbound(anchor);
                }, string.Empty, rebuild: true),
                shownAnchor?.Target,
                shownAnchor?.ChildPath),
            "Bone",
            "A joint of the resolved entity, whose rigid axes carry the base and the tip. Empty: the root of the entity.");
        if (ElementAt<VisualEffectTrailElement>(index)?.Anchor is { } data && HasBonePoseSource(data))
        {
            group.Property(
                "bone_pose_sample",
                TrailProperty(index, "Trail bone pose sample", t => t.Anchor?.BonePoseSample ?? EffectBonePoseSample.CurrentLogicalPose,
                        (t, value) => (t.Anchor ??= new EffectAnchorData()).BonePoseSample = value, EffectBonePoseSample.CurrentLogicalPose)
                    .WithEditorKey(BonePoseSampleEditorKey),
                "Bone pose sample",
                "Step start reads the last valid sample published by a driven clip. Otherwise, the logical pose is used.");
        }
    }

    private void BuildTrailRibbonRows(InspectorNodeBuilder group, int index)
    {
        if (ElementAt<VisualEffectTrailElement>(index) is { Mode: VisualEffectTrailMode.Line } line)
        {
            BuildTrailLineRows(group, index, line);
        }
        else
        {
            BuildTrailBandRows(group, index);
        }

        group.Property(
            "lifetime",
            TrailProperty(index, "Trail segment lifetime", t => t.SegmentLifetimeSeconds, (t, value) => t.SegmentLifetimeSeconds = Math.Round(value, 6), 0.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Segment lifetime (s)",
            "How long a segment is drawn after its most recent sample.");
        group.Property(
            "max_samples",
            TrailProperty(index, "Trail max samples", t => t.MaxSamples, (t, value) => t.MaxSamples = value, VisualEffectTrailElement.DefaultMaxSamples)
                .WithMetadata(new InspectorPropertyMetadata
                {
                    Minimum = VisualEffectTrailElement.MinSamples, Maximum = VisualEffectTrailElement.MaxSamplesLimit, Step = 1,
                }),
            "Max samples",
            "The samples kept, the oldest overwritten first.");
        BuildTrailSmoothingRows(group, index);
    }

    // ADR-0418: the same settings as the ribbon of a particle. The object is replaced, not changed in place, so a refused value
    // leaves the element as it was.
    private void BuildTrailSmoothingRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "smoothing",
            TrailProperty(index, "Trail smoothing", t => t.Smoothing != null, (t, value) => t.Smoothing = value ? t.Smoothing ?? new RibbonSmoothing() : null, false, rebuild: true),
            "Smoothing",
            "Draws a curve through the samples instead of straight segments.");
        if (ElementAt<VisualEffectTrailElement>(index)?.Smoothing == null)
        {
            return;
        }

        var defaults = new RibbonSmoothing();
        group.Property(
            "smoothing_length",
            TrailProperty(index, "Trail max segment length", t => t.Smoothing?.MaxSegmentLength ?? defaults.MaxSegmentLength,
                    (t, value) => t.Smoothing = new RibbonSmoothing { MaxSegmentLength = MathF.Round(value, 6), MaxSubdivisions = t.Smoothing?.MaxSubdivisions ?? defaults.MaxSubdivisions },
                    defaults.MaxSegmentLength)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.001, Step = 0.01 }),
            "Max segment length (m)",
            "The length a piece of the curve should not exceed. Smaller is rounder and draws more quads.");
        group.Property(
            "smoothing_subdivisions",
            TrailProperty(index, "Trail max subdivisions", t => t.Smoothing?.MaxSubdivisions ?? defaults.MaxSubdivisions,
                    (t, value) => t.Smoothing = new RibbonSmoothing { MaxSegmentLength = t.Smoothing?.MaxSegmentLength ?? defaults.MaxSegmentLength, MaxSubdivisions = value },
                    defaults.MaxSubdivisions)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = RibbonSmoothing.MinSubdivisions, Maximum = RibbonSmoothing.MaxSubdivisionsLimit, Step = 1 }),
            "Max subdivisions",
            "The pieces between two samples at most.");
    }

    // ADR-0409: the shape of a line is that of the ribbon of a particle.
    private void BuildTrailLineRows(InspectorNodeBuilder group, int index, VisualEffectTrailElement line)
    {
        group.Property(
            "width",
            TrailProperty(index, "Trail width", t => t.Width, (t, value) => t.Width = MathF.Round(value, 6), 0.1f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.01 }),
            "Width (m)");
        group.Group(WidthOverTrailGroup, "Width over trail").CustomRow(
            "editor",
            _keyEditors.CreateCurveEditor($"{ElementPrefix}{index}/{RibbonGroup}/{WidthOverTrailGroup}", "Trail width over trail", line.WidthOverTrail,
                value => _keyEditError = VisualEffectAssetEditing.TryEditTrail(_asset!, index, t => t.WidthOverTrail = value, out string error) ? null : error),
            spansRow: true);
        group.Property(
            "min_vertex_distance",
            TrailProperty(index, "Trail min vertex distance", t => t.MinVertexDistance, (t, value) => t.MinVertexDistance = MathF.Round(value, 6), 0.05f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.01 }),
            "Min vertex distance (m)",
            "A point is left each time the head has gone this far.");
        group.Property(
            "alignment",
            TrailProperty(index, "Trail alignment", t => t.Alignment, (t, value) => t.Alignment = value, RibbonAlignment.Camera, rebuild: true),
            "Alignment",
            "Camera: the width faces the camera. Axis: the width follows an axis of what is followed.");
        if (line.Alignment == RibbonAlignment.Axis)
        {
            group.Property(
                "width_axis",
                TrailProperty(index, "Trail width axis", t => t.WidthAxis, (t, value) => t.WidthAxis = RoundVector(value), Vector3.Up),
                "Width axis");
        }

        group.Property(
            "jitter",
            TrailProperty(index, "Trail jitter", t => t.Jitter, (t, value) => t.Jitter = MathF.Round(value, 6), 0f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.01 }),
            "Jitter (m)",
            "How far a point behind the head is moved sideways at most.");
        group.Property(
            "jitter_interval",
            TrailProperty(index, "Trail jitter interval", t => t.JitterIntervalSeconds, (t, value) => t.JitterIntervalSeconds = MathF.Round(value, 6), 0f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Jitter interval (s)",
            "The time between two shapes. 0: the line keeps the same one.");
    }

    private void BuildTrailBandRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "base",
            TrailProperty(index, "Trail base", t => t.Base, (t, value) => t.Base = RoundVector(value), Vector3.Zero),
            "Base (m)",
            "One edge of the ribbon, in the rigid axes of the bone (or of the root), in metres.");
        group.Property(
            "tip",
            TrailProperty(index, "Trail tip", t => t.Tip, (t, value) => t.Tip = RoundVector(value), Vector3.Zero),
            "Tip (m)",
            "The other edge of the ribbon; it must differ from the base.");
    }

    private void BuildTrailAppearanceRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "texture",
            TrailProperty(index, "Trail texture", t => t.TextureAssetId ?? Guid.Empty, (t, value) => t.TextureAssetId = value == Guid.Empty ? null : value, Guid.Empty)
                .WithEditorKey(TextureEditorKey),
            "Texture",
            "Empty: the ribbon is white, coloured by the tracks and the age gradient.");
        group.Property(
            "uv_rect",
            TrailProperty(index, "Trail UV rectangle", t => new Vector4(t.UvRect.U0, t.UvRect.V0, t.UvRect.U1, t.UvRect.V1),
                (t, value) => t.UvRect = new VisualEffectUvRect(value.X, value.Y, value.Z, value.W), new Vector4(0f, 0f, 1f, 1f)),
            "UV rectangle (u0, v0, u1, v1)",
            "u along the ribbon, u0 at the most recent sample; v from the base to the tip. A reversed rectangle flips the image.");
        group.Property(
            "texture_mode",
            TrailProperty(index, "Trail UV mode", t => t.TextureMode, (t, value) => t.TextureMode = value, VisualEffectTrailTextureMode.Stretch),
            "UV mode",
            "Stretch: the rectangle spread over the lifetime. Repeat per segment: the whole rectangle on each segment.");
        group.Property(
            "blend",
            TrailProperty(index, "Trail blend", t => t.Blend, (t, value) => t.Blend = value, RiggedMaterialBlendMode.Alpha),
            "Blend",
            "Alpha, additive or subtractive.");
        group.Property(
            "age_gradient",
            TrailProperty(index, "Trail age gradient", t => t.AgeColorStart.HasValue, (t, value) =>
            {
                t.AgeColorStart = value ? t.AgeColorStart ?? Vector4.One : null;
                t.AgeColorEnd = value ? t.AgeColorEnd ?? new Vector4(1f, 1f, 1f, 0f) : null;
            }, false, rebuild: true),
            "Age gradient",
            "On: the colour of each corner goes from the start colour at age 0 to the end colour at the lifetime.");
        if (ElementAt<VisualEffectTrailElement>(index)?.AgeColorStart.HasValue == true)
        {
            group.Property(
                "age_start",
                TrailProperty(index, "Trail age start colour", t => t.AgeColorStart ?? Vector4.One, (t, value) => t.AgeColorStart = value, Vector4.One)
                    .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
                "Start colour");
            group.Property(
                "age_end",
                TrailProperty(index, "Trail age end colour", t => t.AgeColorEnd ?? Vector4.One, (t, value) => t.AgeColorEnd = value, Vector4.One)
                    .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
                "End colour");
        }
    }

    private InspectorProperty<T> TrailProperty<T>(int index, string label, Func<VisualEffectTrailElement, T> read, Action<VisualEffectTrailElement, T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => ElementAt<VisualEffectTrailElement>(index) is { } trail ? read(trail) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditTrail(_asset!, index, trail => write(trail, value), out string error) ? null : error,
                    rebuild))
            .WithDefaultValue(defaultValue);
    }

    // ADR-0416: the second end of a beam, which it cannot do without.
    private void BuildBeamEndRows(InspectorNodeBuilder end, int index)
    {
        end.Property(
            "source",
            new InspectorProperty<VisualEffectEndAnchorSource>(
                    () => GetEndAnchorSource(index),
                    value => TryEdit("End anchor source", () => SetEndAnchorSource(index, value), rebuildInspector: true))
                .WithDefaultValue(VisualEffectEndAnchorSource.Target),
            "Ends on",
            "Where the beam goes to, at the same instant as its anchor. A beam always has an end.");
        var reference = new AnchorRef(index, true);
        if (AnchorAt(reference) is { } data)
        {
            BuildPlaceRows(end, reference, data);
        }
    }

    // Every row goes through VisualEffectAssetEditing.TryEditBeam, so a value the format refuses is refused here with its reason.
    private void BuildBeamRows(InspectorNodeBuilder group, int index)
    {
        VisualEffectBeamElement beam = ElementAt<VisualEffectBeamElement>(index)!;
        group.Property(
            "segments",
            BeamProperty(index, "Beam segments", b => b.Segments, (b, value) => b.Segments = value, VisualEffectBeamElement.DefaultSegments)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 1, Maximum = VisualEffectBeamElement.MaxSegments, Step = 1 }),
            "Segments",
            "How many equal parts the beam is cut into. More segments, finer bends.");
        group.Property(
            "width",
            BeamProperty(index, "Beam width", b => b.Width, (b, value) => b.Width = MathF.Round(value, 6), 0.05f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.01 }),
            "Width (m)");
        group.Property(
            "jitter",
            BeamProperty(index, "Beam jitter", b => b.Jitter, (b, value) => b.Jitter = MathF.Round(value, 6), 0f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.05 }),
            "Jitter (m)",
            "How far a point is moved off the straight line at most. The two ends never move.");
        group.Property(
            "jitter_interval",
            BeamProperty(index, "Beam jitter interval", b => b.JitterIntervalSeconds, (b, value) => b.JitterIntervalSeconds = Math.Round(value, 6), 0.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Jitter interval (s)",
            "The time between two shapes. 0: the beam keeps the same one.");
        group.Property(
            "jitter_smooth",
            BeamProperty(index, "Beam smooth jitter", b => b.JitterSmooth, (b, value) => b.JitterSmooth = value, false),
            "Smooth jitter",
            "Off: the whole shape changes at once. On: each point eases to its next place, at its own moment.");
        group.Property(
            "jitter_scroll",
            BeamProperty(index, "Beam jitter scroll", b => b.JitterScrollSpeed, (b, value) => b.JitterScrollSpeed = MathF.Round(value, 6), 0f)
                .WithMetadata(new InspectorPropertyMetadata { Step = 0.1 }),
            "Jitter scroll (lengths/s)",
            "How fast the bends travel along the beam: 1 goes from the anchor to the end anchor in one second. Below 0: the other way.");

        BuildBeamWidthCurveRows(group, index, beam.WidthOverLength);

        group.Property(
            "has_branches",
            BeamProperty(index, "Beam branches", b => b.Branches != null,
                (b, value) => b.Branches = value ? b.Branches ?? new VisualEffectBeamBranches { Count = VisualEffectAssetEditing.DefaultBeamBranchCount } : null, false, rebuild: true),
            "Branches",
            "On: branches leave the beam at an inner point, take its colour there and taper to nothing.");
        if (beam.Branches == null)
        {
            return;
        }

        InspectorPropertyMetadata part = new() { Minimum = 0.0, Maximum = 1.0, Step = 0.05 };
        group.Property(
            "branch_count",
            BranchProperty(index, "Branch count", b => b.Count, (b, value) => b.Count = value, VisualEffectAssetEditing.DefaultBeamBranchCount)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 1, Maximum = VisualEffectBeamBranches.MaxCount, Step = 1 }),
            "Branch count");
        group.Property(
            "branch_length_min",
            BranchProperty(index, "Branch shortest length", b => b.LengthMin, (b, value) => b.LengthMin = MathF.Round(value, 6), VisualEffectBeamBranches.DefaultLengthMin).WithMetadata(part),
            "Branch shortest length",
            "As a part of the length of the beam: 0.2 is a fifth of it.");
        group.Property(
            "branch_length_max",
            BranchProperty(index, "Branch longest length", b => b.LengthMax, (b, value) => b.LengthMax = MathF.Round(value, 6), VisualEffectBeamBranches.DefaultLengthMax).WithMetadata(part),
            "Branch longest length",
            "As a part of the length of the beam.");
        group.Property(
            "branch_angle",
            BranchProperty(index, "Branch angle", b => b.AngleDegrees, (b, value) => b.AngleDegrees = MathF.Round(value, 6), VisualEffectBeamBranches.DefaultAngleDegrees)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 90.0, Step = 1.0 }),
            "Branch angle (degrees)",
            "The largest angle between a branch and the beam.");
        group.Property(
            "branch_segments",
            BranchProperty(index, "Branch segments", b => b.Segments, (b, value) => b.Segments = value, VisualEffectBeamBranches.DefaultSegments)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 1, Maximum = VisualEffectBeamElement.MaxSegments, Step = 1 }),
            "Branch segments");
        group.Property(
            "branch_width",
            BranchProperty(index, "Branch width", b => b.WidthScale, (b, value) => b.WidthScale = MathF.Round(value, 6), VisualEffectBeamBranches.DefaultWidthScale).WithMetadata(part),
            "Branch width",
            "At the start of a branch, as a part of the width of the beam there.");
    }

    private void BuildBeamAppearanceRows(InspectorNodeBuilder group, int index)
    {
        VisualEffectBeamElement beam = ElementAt<VisualEffectBeamElement>(index)!;
        group.Property(
            "texture",
            BeamProperty(index, "Beam texture", b => b.TextureAssetId ?? Guid.Empty, (b, value) => b.TextureAssetId = value == Guid.Empty ? null : value, Guid.Empty)
                .WithEditorKey(TextureEditorKey),
            "Texture",
            "u goes along the beam. Empty: the beam is white, coloured by its gradient and its tracks.");
        group.Property(
            "texture_mode",
            BeamProperty(index, "Beam texture mode", b => b.TextureMode, (b, value) =>
            {
                b.TextureMode = value;
                b.TextureTileLength = value == VisualEffectBeamTextureMode.Tile ? b.TextureTileLength ?? VisualEffectAssetEditing.DefaultBeamTileLength : null;
            }, VisualEffectBeamTextureMode.Stretch, rebuild: true),
            "Texture mode",
            "Stretch: once along the beam. Repeat per segment: once on each segment. Tile: repeated at a fixed length. A texture offset track makes it scroll.");
        if (beam.TextureMode == VisualEffectBeamTextureMode.Tile)
        {
            group.Property(
                "texture_tile_length",
                BeamProperty(index, "Beam tile length", b => b.TextureTileLength ?? VisualEffectAssetEditing.DefaultBeamTileLength, (b, value) => b.TextureTileLength = MathF.Round(value, 6),
                        VisualEffectAssetEditing.DefaultBeamTileLength)
                    .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.1 }),
                "Tile length (m)",
                "The length of the beam one texture covers.");
        }

        group.Property(
            "blend",
            BeamProperty(index, "Beam blend", b => b.Blend, (b, value) => b.Blend = value, RiggedMaterialBlendMode.Alpha),
            "Blend",
            "The blend the beam starts with; a blend track changes it.");

        group.Property(
            "has_color",
            BeamProperty(index, "Beam colour over length", b => b.ColorOverLength != null, (b, value) => b.ColorOverLength = value ? b.ColorOverLength ?? ColorGradient.White : null, false, rebuild: true),
            "Color over length",
            "On: a gradient from the anchor (0) to the end anchor (1). A key above 1 gives more light.");
        if (beam.ColorOverLength is { } gradient)
        {
            string path = $"{ElementPrefix}{index}/{AppearanceGroup}/{ColorOverLengthGroup}";
            group.Group(ColorOverLengthGroup, "Color over length").CustomRow(
                "editor",
                _keyEditors.CreateGradientEditor(path, "Beam colour over length", gradient, value => EditBeamKeys(index, b => b.ColorOverLength = value), atBirth: false),
                spansRow: true);
        }
    }

    private void BuildBeamWidthCurveRows(InspectorNodeBuilder group, int index, FloatCurve? curve)
    {
        group.Property(
            "has_width_curve",
            BeamProperty(index, "Beam width over length", b => b.WidthOverLength != null, (b, value) => b.WidthOverLength = value ? b.WidthOverLength ?? FloatCurve.Constant(1f) : null, false, rebuild: true),
            "Width over length",
            "On: a factor of the width from the anchor (0) to the end anchor (1).");
        if (curve != null)
        {
            group.Group(WidthOverLengthGroup, "Width over length").CustomRow(
                "editor",
                _keyEditors.CreateCurveEditor($"{ElementPrefix}{index}/{BeamGroup}/{WidthOverLengthGroup}", "Beam width over length", curve, value => EditBeamKeys(index, b => b.WidthOverLength = value)),
                spansRow: true);
        }
    }

    private void EditBeamKeys(int index, Action<VisualEffectBeamElement> change)
        => _keyEditError = VisualEffectAssetEditing.TryEditBeam(_asset!, index, change, out string error) ? null : error;

    // A change of the keys of a curve or of a gradient. When the format refuses it, the keys keep their identities and the rows show them again.
    private void EditKeys(Action change, string label, bool rebuild)
    {
        bool accepted = TryEdit(label, () =>
        {
            IReadOnlyDictionary<string, Guid> ids = Selection.Capture();
            _keyEditError = null;
            change();
            if (_keyEditError != null)
            {
                Selection.Restore(ids);
            }

            return _keyEditError;
        }, rebuild);
        if (!accepted)
        {
            _inspectorRebuildPending = true;
        }
    }

    private InspectorProperty<T> BeamProperty<T>(int index, string label, Func<VisualEffectBeamElement, T> read, Action<VisualEffectBeamElement, T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => ElementAt<VisualEffectBeamElement>(index) is { } beam ? read(beam) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditBeam(_asset!, index, beam => write(beam, value), out string error) ? null : error,
                    rebuild))
            .WithDefaultValue(defaultValue);
    }

    private InspectorProperty<T> BranchProperty<T>(int index, string label, Func<VisualEffectBeamBranches, T> read, Action<VisualEffectBeamBranches, T> write, T defaultValue)
        => BeamProperty(index, label, beam => beam.Branches is { } branches ? read(branches) : defaultValue, (beam, value) =>
        {
            if (beam.Branches is { } branches)
            {
                write(branches, value);
            }
        }, defaultValue);

    // The anchor of an element, the end anchor of its path (ADR-0411) or of its beam (ADR-0416), or the anchor of the camera of an
    // image (ADR-0568), whose index is then the one of the image. An index alone is the anchor of an element.
    private readonly record struct AnchorRef(int Index, bool IsEnd, bool IsCapture = false)
    {
        public static implicit operator AnchorRef(int element) => new(element, false);
    }

    // ADR-0411: where the element arrives, and how it goes there. The rows of the way are there once there is an arrival.
    private void BuildPathRows(InspectorNodeBuilder group, int index)
    {
        var end = group.Group(EndAnchorGroup, "End anchor");
        end.Property(
            "source",
            new InspectorProperty<VisualEffectEndAnchorSource>(
                    () => GetEndAnchorSource(index),
                    value => TryEdit("End anchor source", () => SetEndAnchorSource(index, value), rebuildInspector: true))
                .WithDefaultValue(VisualEffectEndAnchorSource.None),
            "Arrives on",
            "None: the element stays on its anchor. Otherwise it goes from its anchor to this one. None also removes its path and its path_progress track.");
        var reference = new AnchorRef(index, true);
        if (AnchorAt(reference) is not { } data)
        {
            return;
        }

        BuildPlaceRows(end, reference, data);
        BuildWayRows(group.Group(PathGroup, "Path"), index);
    }

    private void BuildWayRows(InspectorNodeBuilder path, int index)
    {
        EffectPathData? data = (ElementAt<VisualEffectElement>(index) as IVisualEffectPathElement)?.Path;
        path.Property(
            "has_speed",
            PathProperty(index, "Path constant speed", p => p.Speed.HasValue, (p, value) => p.Speed = value ? p.Speed ?? 5f : null, false, rebuild: true),
            "Constant speed",
            "Off: the path_progress track gives the progress, or the life of the element without one. On: the distance at the start over the speed gives the time of the arrival.");
        if (data?.Speed != null)
        {
            path.Property(
                "speed",
                PathProperty(index, "Path speed", p => p.Speed ?? 5f, (p, value) => p.Speed = value, 5f)
                    .WithMetadata(new InspectorPropertyMetadata { Step = 0.5 }),
                "Speed (m/s)");
        }

        path.Property(
            "at_arrival",
            PathProperty(index, "Path arrival", p => p.AtArrival, (p, value) => p.AtArrival = value, EffectPathArrival.Hold),
            "At the arrival",
            "Hold: the element stays there until its end. End: it ends on the first step it is there.");
        path.Property(
            "orient",
            PathProperty(index, "Path orientation", p => p.Orient, (p, value) => p.Orient = value, EffectPathOrientation.None),
            "Orient",
            "Along: the forward of the model (-Z) follows the path, arc included. It does not go with a facing nor with an inherited rotation.");
        path.Property(
            "has_arc",
            PathProperty(index, "Path arc", p => p.Arc != null, (p, value) => p.Arc = value ? p.Arc ?? new EffectPathArcData { Up = 1f } : null, false, rebuild: true),
            "Arc",
            "A curve added to the line: these distances half way, nothing at both ends.");
        if (data?.Arc != null)
        {
            path.Property("arc_side", ArcProperty(index, "Path arc side", a => a.Side, (a, value) => a.Side = value, 0f), "Arc side (m)", "To the right when one looks at the arrival.");
            path.Property("arc_up", ArcProperty(index, "Path arc up", a => a.Up, (a, value) => a.Up = value, 1f), "Arc up (m)");
            path.Property(
                "arc_scale_by",
                ArcProperty(index, "Path arc scale", a => a.ScaleByParameter ?? string.Empty, (a, value) => a.ScaleByParameter = NullIfEmpty(value), string.Empty),
                "Arc scale parameter",
                "A play parameter that multiplies the arc, to give every play its own curve. Empty: none.");
        }

        path.Property(
            "has_wave",
            PathProperty(index, "Path wave", p => p.Wave != null,
                (p, value) => p.Wave = value ? p.Wave ?? new EffectPathWaveData { Side = 0.25f, FrequencyHz = 1f } : null, false, rebuild: true),
            "Wave",
            "An oscillation added to the line, along one direction. For a helix, use a position track.");
        if (data?.Wave != null)
        {
            path.Property("wave_side", WaveProperty(index, "Path wave side", w => w.Side, (w, value) => w.Side = value, 0.25f), "Wave side (m)", "To the right when one looks at the arrival.");
            path.Property("wave_up", WaveProperty(index, "Path wave up", w => w.Up, (w, value) => w.Up = value, 0f), "Wave up (m)");
            path.Property("wave_frequency", WaveProperty(index, "Path wave frequency", w => w.FrequencyHz, (w, value) => w.FrequencyHz = value, 1f), "Wave frequency (Hz)");
            path.Property("wave_phase", WaveProperty(index, "Path wave phase", w => w.PhaseDegrees, (w, value) => w.PhaseDegrees = value, 0f), "Wave phase (degrees)");
            path.Property(
                "wave_taper",
                WaveProperty(index, "Path wave taper", w => w.Taper, (w, value) => w.Taper = value, false),
                "Wave taper",
                "On: the wave is nothing at both ends, so the element leaves and arrives exactly on its anchors.");
            path.Property(
                "wave_scale_by",
                WaveProperty(index, "Path wave scale", w => w.ScaleByParameter ?? string.Empty, (w, value) => w.ScaleByParameter = NullIfEmpty(value), string.Empty),
                "Wave scale parameter",
                "A play parameter that multiplies the wave. Empty: none.");
        }
    }

    // Every row goes through VisualEffectAssetEditing.TryEditPath, so a value the format refuses is refused here with its reason.
    private InspectorProperty<T> PathProperty<T>(int index, string label, Func<EffectPathData, T> read, Action<EffectPathData, T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => ElementAt<VisualEffectElement>(index) is IVisualEffectPathElement { Path: { } way } ? read(way) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditPath(_asset!, index, way => write(way, value), out string error) ? null : error,
                    rebuild))
            .WithDefaultValue(defaultValue);
    }

    private InspectorProperty<T> ArcProperty<T>(int index, string label, Func<EffectPathArcData, T> read, Action<EffectPathArcData, T> write, T defaultValue)
        => PathProperty(index, label, way => way.Arc is { } arc ? read(arc) : defaultValue, (way, value) => write(way.Arc ??= new EffectPathArcData(), value), defaultValue);

    private InspectorProperty<T> WaveProperty<T>(int index, string label, Func<EffectPathWaveData, T> read, Action<EffectPathWaveData, T> write, T defaultValue)
        => PathProperty(index, label, way => way.Wave is { } wave ? read(wave) : defaultValue, (way, value) => write(way.Wave ??= new EffectPathWaveData(), value), defaultValue);

    private VisualEffectEndAnchorSource GetEndAnchorSource(int index)
        => AnchorAt(new AnchorRef(index, true)) is not { } end ? VisualEffectEndAnchorSource.None
            : end.Position.HasValue ? VisualEffectEndAnchorSource.Position
            : end.Target != null ? VisualEffectEndAnchorSource.Target
            : VisualEffectEndAnchorSource.Targets;

    // The offset, the height and the follow of the arrival are kept from one source to another.
    private string? SetEndAnchorSource(int index, VisualEffectEndAnchorSource source)
    {
        EffectAnchorData? end = null;
        if (source != VisualEffectEndAnchorSource.None)
        {
            EffectAnchorData? previous = AnchorAt(new AnchorRef(index, true));
            end = new EffectAnchorData
            {
                Offset = previous?.Offset ?? Vector3.Zero,
                OffsetTurnParameter = previous?.OffsetTurnParameter,
                GroundHeight = previous?.GroundHeight,
                Follow = previous?.Follow ?? true,
            };
            end.OffsetScaleParameters.AddRange(previous?.OffsetScaleParameters ?? []);
            end.OffsetAddParameters.AddRange(previous?.OffsetAddParameters ?? []);
            switch (source)
            {
                case VisualEffectEndAnchorSource.Position:
                    end.Position = Vector3.Zero;
                    break;
                case VisualEffectEndAnchorSource.Target:
                    end.Target = VisualEffectAssetEditing.DefaultEndAnchorTarget;
                    break;
                default:
                    end.Targets.Add(VisualEffectAssetEditing.DefaultEndAnchorTarget);
                    break;
            }
        }

        return VisualEffectAssetEditing.TrySetEndAnchor(_asset!, index, end, out string error) ? null : error;
    }

    private void BuildAnchorRows(InspectorNodeBuilder group, int index)
    {
        var anchor = group.Group(AnchorGroup, "Anchor");
        anchor.Property(
            "source",
            new InspectorProperty<VisualEffectAnchorSource>(
                    () => GetAnchorSource(AnchorAt(index)),
                    value =>
                    {
                        TryEdit("Anchor source", () => SetAnchorSource(index, value), rebuildInspector: true);
                        return true;
                    })
                .WithDefaultValue(VisualEffectAnchorSource.Action),
            "Place on",
            "Action: the anchor of the action that plays the effect. Camera: a place in the image of every view. Capture: the frame of an image taken by the camera of the view.");

        EffectAnchorData? data = AnchorAt(index);
        if (data == null)
        {
            return;
        }

        if (data.Camera != null)
        {
            BuildCameraAnchorRows(anchor, index);
            BuildOffsetParameterRows(anchor, index);
            return;
        }

        if (data.Capture != null)
        {
            BuildCaptureAnchorRows(anchor, index);
            BuildOffsetParameterRows(anchor, index);
            return;
        }

        BuildPlaceRows(anchor, index, data);
    }

    // The rows of a place in the world: an anchor, the end anchor of a path, which takes neither a rotation nor a bone walk, or the
    // anchor of the camera of an image, which takes no bone walk, and a rotation only when it is declared.
    private void BuildPlaceRows(InspectorNodeBuilder anchor, AnchorRef index, EffectAnchorData data)
    {
        if (data.Position.HasValue)
        {
            anchor.Property(
                "position",
                AnchorProperty(index, "Anchor position", a => a.Position ?? Vector3.Zero, (a, value) => a.Position = RoundVector(value), Vector3.Zero),
                "Position");
        }

        if (data.Target != null)
        {
            anchor.Property(
                "target",
                AnchorProperty(index, "Anchor target", a => a.Target ?? string.Empty, (a, value) =>
                {
                    a.Target = value.Trim();
                    ResetBonePoseSampleIfUnbound(a);
                    VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(a);
                }, string.Empty, rebuild: true),
                "Target",
                "The name of an entity of the world, or a $role.");
            if (!data.Position.HasValue && data.Targets.Count == 0)
            {
                // The child path changes the joints the bone list offers (ADR-0381): it rebuilds the inspector.
                anchor.Property(
                    "child_path",
                    AnchorProperty(index, "Anchor child path", a => a.ChildPath ?? string.Empty, (a, value) => a.ChildPath = OptionalChildPath(value), string.Empty, rebuild: true),
                    "Child path",
                    "Case-sensitive child names separated by '/'. Empty: the target itself.");
            }

            if (index is { IsEnd: false, IsCapture: false } && !data.Position.HasValue && data.Targets.Count == 0)
            {
                anchor.Property(
                    "bone_source",
                    new InspectorProperty<VisualEffectBoneSource>(
                            () => AnchorAt(index)?.BoneWalk != null ? VisualEffectBoneSource.Walk : VisualEffectBoneSource.Bone,
                            value =>
                            {
                                TryEdit("Anchor bone source", () => SetBoneSource(index.Index, value), rebuildInspector: true);
                                return true;
                            })
                        .WithDefaultValue(VisualEffectBoneSource.Bone),
                    "Bone source",
                    "Bone: a fixed bone, or the root without one. Walk: a bone drawn by a bone walk of the effect when the element starts.");
            }

            if (data.BoneWalk != null)
            {
                BuildBoneWalkSourceRows(anchor, index.Index);
            }
            else
            {
                // Under targets a bone is never valid (ADR-0381 D9): no list, the text shows what is stored.
                anchor.Property(
                    "bone",
                    JointOrText(
                        AnchorProperty(index, "Anchor bone", a => a.Bone ?? string.Empty, (a, value) =>
                        {
                            a.Bone = NullIfEmpty(value);
                            ResetBonePoseSampleIfUnbound(a);
                            VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(a);
                        }, string.Empty, rebuild: true),
                        data.Targets.Count == 0 ? data.Target : null,
                        data.ChildPath),
                    "Bone",
                    "A joint of the resolved entity. Empty: its root.");
            }
        }

        if (!index.IsCapture && HasBonePoseSource(data))
        {
            anchor.Property(
                "bone_pose_sample",
                AnchorProperty(index, "Bone pose sample", a => a.BonePoseSample, (a, value) => a.BonePoseSample = value,
                        EffectBonePoseSample.CurrentLogicalPose)
                    .WithEditorKey(BonePoseSampleEditorKey),
                "Bone pose sample",
                "Step start reads the last valid sample published by a driven clip. Otherwise, the logical pose is used.");
        }

        if (data.Targets.Count > 0)
        {
            anchor.Property(
                "targets",
                AnchorProperty(index, "Anchor targets", a => string.Join(", ", a.Targets), (a, value) => SetList(a.Targets, value), string.Empty),
                "Targets",
                "Entity names or $roles, separated by commas: the anchor is the centre of their roots.");
        }

        anchor.Property(
            "offset",
            AnchorProperty(index, "Anchor offset", a => a.Offset, (a, value) => a.Offset = RoundVector(value), Vector3.Zero),
            "Offset (m)",
            "In world axes unless the bone or root axes offset is on.");
        // ADR-0396: the two options rebuild the inspector, which shows the axes row while one of them is on. A beam has no orientation (ADR-0416).
        bool hasOrientation = index.IsCapture
            ? CaptureAt(index.Index)?.Camera.Type != VisualEffectCaptureCameraType.View
            : ElementAt<VisualEffectBeamElement>(index.Index) == null;
        if (!index.IsEnd && hasOrientation)
        {
            anchor.Property(
                "inherit_bone_rotation",
                AnchorProperty(index, "Inherit bone rotation", a => a.InheritBoneRotation, (a, value) =>
                {
                    a.InheritBoneRotation = value;
                    VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(a);
                }, false, rebuild: true),
                "Inherit rotation (bone or root)",
                "Off: use the element orientation. On: the rotation of the axes the axes row chooses.");
        }

        anchor.Property(
            "offset_in_bone_space",
            AnchorProperty(index, "Bone-space offset", a => a.OffsetInBoneSpace, (a, value) =>
            {
                a.OffsetInBoneSpace = value;
                VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(a);
            }, false, rebuild: true),
            "Offset in bone or root axes",
            "Off: world axes. On: the rigid axes the axes row chooses.");
        if (VisualEffectAssetEditing.HasAnchorAxesChoice(data))
        {
            anchor.Property(
                "axes",
                new InspectorProperty<EffectAnchorAxes>(
                        () => AnchorAt(index)?.Axes ?? EffectAnchorAxes.Bone,
                        value => TryEdit("Anchor axes", () => SetAnchorAxes(index, value)))
                    .WithDefaultValue(EffectAnchorAxes.Bone)
                    .WithEditorKey(AnchorAxesEditorKey),
                "Axes",
                "Bone: the axes of the bone, or of the root without one. Root: the position follows the bone, the axes are those of the root. Root yaw: the heading of the root only.");
        }
        anchor.Property(
            "project_to_height",
            AnchorProperty(index, "Project to world Y", a => a.GroundHeight.HasValue, (a, value) => a.GroundHeight = value ? a.GroundHeight ?? 0f : null, false),
            "Project to world Y",
            "Off: keep the Y of the anchor plus offset. On: replace it with a fixed world height.");
        anchor.Property(
            "ground_height",
            AnchorProperty(index, "Projection height", a => a.GroundHeight ?? 0f, (a, value) => a.GroundHeight = value, 0f)
                .WithIsEnabled(() => AnchorAt(index)?.GroundHeight.HasValue == true)
                .WithMetadata(new InspectorPropertyMetadata { Step = 0.1 }),
            "Projection height (m)");
        if (!index.IsCapture || CaptureAt(index.Index)?.Update == VisualEffectCaptureUpdate.EveryFrame)
        {
            anchor.Property(
                "follow",
                AnchorProperty(index, "Anchor follow", a => a.Follow, (a, value) => a.Follow = value, true),
                "Follow",
                index.IsCapture ? "On: read at every update. Off: read once when the image starts." : "On: read at every update. Off: read once when the element starts.");
        }

        BuildOffsetParameterRows(anchor, index);
    }

    // ADR-0412: the frame of the camera of each view. The options that read an entity or the world do not go with it.
    private void BuildCameraAnchorRows(InspectorNodeBuilder anchor, int index)
    {
        anchor.Property(
            "camera_distance",
            CameraAnchorProperty(index, "Camera distance", c => c.Distance, (c, value) => c.Distance = MathF.Round(value, 6), VisualEffectAssetEditing.DefaultCameraAnchorDistance)
                .WithMetadata(new InspectorPropertyMetadata { Step = 0.1 }),
            "Distance (m)",
            "In front of the eye, between the near and far planes of the camera. The nearer objects of the world hide the element.");
        if (ElementAt<VisualEffectMeshElement>(index) != null)
        {
            anchor.Property(
                "camera_unit",
                CameraAnchorProperty(index, "Camera unit", c => c.Unit, (c, value) => c.Unit = value, EffectCameraUnit.Meters),
                "Unit",
                "What a length of 1 is. View height: the height of the image. View: its width for x and its height for y, so a panel of 1 by 1 covers it. "
                    + "Meters depends on the field of view, which the preview does not share with the game.");
        }

        anchor.Property(
            "offset",
            AnchorProperty(index, "Anchor offset", a => a.Offset, (a, value) => a.Offset = RoundVector(value), Vector3.Zero),
            "Offset",
            "In the unit of the anchor: x to the right of the image, y to its top, z towards the eye.");
    }

    private InspectorProperty<T> CameraAnchorProperty<T>(int index, string label, Func<EffectCameraAnchorData, T> read, Action<EffectCameraAnchorData, T> write, T defaultValue)
    {
        return new InspectorProperty<T>(
                () => AnchorAt(index)?.Camera is { } camera ? read(camera) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditCameraAnchor(_asset!, index, camera => write(camera, value), out string error) ? null : error))
            .WithDefaultValue(defaultValue);
    }

    private void BuildOffsetParameterRows(InspectorNodeBuilder anchor, AnchorRef index)
    {
        anchor.Property(
            "offsetscale",
            AnchorProperty(index, "Anchor offset scale", a => string.Join(", ", a.OffsetScaleParameters), (a, value) => SetList(a.OffsetScaleParameters, value), string.Empty),
            "Offset scale parameters",
            "Three play parameter names (x, y, z) that multiply the offset. Empty: none.");
        anchor.Property(
            "offsetturn",
            AnchorProperty(index, "Anchor offset turn", a => a.OffsetTurnParameter ?? string.Empty, (a, value) => a.OffsetTurnParameter = NullIfEmpty(value), string.Empty),
            "Offset turn parameter",
            "A play parameter in degrees that turns the offset about the vertical axis. Empty: none.");
        anchor.Property(
            "offsetadd",
            AnchorProperty(index, "Anchor offset add", a => string.Join(", ", a.OffsetAddParameters), (a, value) => SetList(a.OffsetAddParameters, value), string.Empty),
            "Offset add parameters",
            "Three play parameter names (x, y, z) added to the offset. Empty: none.");
    }

    // ADR-0385: the walk an anchor draws its bone from, and the bone it drew at the step the preview shows (O18).
    private void BuildBoneWalkSourceRows(InspectorNodeBuilder anchor, int index)
    {
        var walks = new List<PreviewJoint>(_asset!.BoneWalks.Count);
        for (int walk = 0; walk < _asset.BoneWalks.Count; walk++)
        {
            walks.Add(new PreviewJoint(_asset.BoneWalks[walk].Name, walk, IsSkinBone: true));
        }

        anchor.Property(
            "bone_walk",
            new PreviewJointProperty(
                walks,
                () => AnchorAt(index)?.BoneWalk,
                value => TryEdit("Anchor bone walk", () => SetBoneWalk(index, value), rebuildInspector: true)),
            "Bone walk",
            "The bone walk of the effect that draws the bone. The anchor takes the target and child path of the walk.");
        anchor.Property(
            "drawn_bone",
            new InspectorProperty<string>(() => DescribeDrawnBone(index)),
            "Drawn bone",
            "The bone the element drew at the step the preview shows.");
    }

    private string DescribeDrawnBone(int index)
        => _viewport?.Playback is { } playback && playback.TryGetDrawnBone(index, out string joint) ? joint : "(not drawn yet)";

    private string? SetBoneSource(int index, VisualEffectBoneSource source)
    {
        if (AnchorAt(index) is not { } anchor)
        {
            return "This element has no anchor.";
        }

        if (source == VisualEffectBoneSource.Bone)
        {
            anchor.BoneWalk = null;
            VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor);
            return null;
        }

        if (_asset!.BoneWalks.Count == 0)
        {
            return "Add a bone walk to the effect first.";
        }

        return anchor.BoneWalk != null ? null : SetBoneWalk(index, _asset.BoneWalks[0].Name);
    }

    private string? SetBoneWalk(int index, string? name)
    {
        if (AnchorAt(index) is not { } anchor)
        {
            return "This element has no anchor.";
        }

        if (name == null)
        {
            anchor.BoneWalk = null;
            VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor);
            return null;
        }

        VisualEffectBoneWalk? walk = _asset!.BoneWalks.Find(candidate => candidate.Name == name);
        if (walk == null)
        {
            return $"The effect has no bone walk named '{name}'.";
        }

        anchor.Bone = null;
        anchor.BoneWalk = walk.Name;
        anchor.Target = walk.Target;
        anchor.ChildPath = walk.ChildPath;
        return null;
    }

    private void BuildTrackRows(InspectorNodeBuilder group, int index)
    {
        VisualEffectElement element = _asset!.Elements[index];
        new EffectTrackRows(_window, new ElementTrackHost(this, index))
            .Build(group.Group(TracksGroup, "Tracks"), element.Tracks, VisualEffectAssetEditing.GetAddableProperties(element));
    }

    /// <summary>The tracks of an element for the shared rows. A refusal is written in the status line by the edit itself.</summary>
    private sealed class ElementTrackHost(VisualEffectAssetInspectorPanel owner, int elementIndex) : IEffectTrackEditHost
    {
        public EffectTrack? FindTrack(VisualEffectProperty property) => owner.TrackAt(elementIndex, property);

        public bool AllowsSmoothCurve => false;

        public string? AddTrack(VisualEffectProperty property) => Shown(owner.AddTrack(elementIndex, property));

        public string? RemoveTrack(VisualEffectProperty property) => Shown(owner.RemoveTrack(elementIndex, property));

        public string? AddKey(VisualEffectProperty property) => Shown(owner.AddKey(elementIndex, property));

        public string? RemoveKey(VisualEffectProperty property, int keyIndex) => Shown(owner.RemoveKey(elementIndex, property, keyIndex));

        public string? SetKeyTime(VisualEffectProperty property, int keyIndex, double time) => Shown(owner.SetKeyTime(elementIndex, property, keyIndex, time));

        public string? SetKeyValue(VisualEffectProperty property, int keyIndex, Vector4 value) => Shown(owner.SetKeyValue(elementIndex, property, keyIndex, value));

        public string? ChangeTrack(VisualEffectProperty property, string label, Func<List<VisualEffectPropertyTrack>, string?> change, bool rebuild)
            => Shown(owner.TryEdit(label, () => owner.WithElement(elementIndex, element => change(element.Tracks)), rebuild));

        public (string Label, string? Tooltip)? DescribeValue(VisualEffectProperty property) => property switch
        {
            // ADR-0396: the pivot of the model, in metres from the anchor, in the axes of the offset of the anchor.
            VisualEffectProperty.Position => ("Pivot (m)", "Added to the anchor position, in world axes unless the bone or root axes offset is on. The model grows and turns about it."),
            // ADR-0414: in sizes of the texture.
            VisualEffectProperty.UvOffset when owner.ElementAt<VisualEffectBeamElement>(elementIndex) != null
                => ("Offset (texture sizes)", "Added to the texture coordinates, x along the beam: from 0 to -1 the texture goes one size towards the end anchor. The texture repeats."),
            VisualEffectProperty.VisibleLength => ("Visible length (0 to 1)", "The part of the beam that is drawn, from its anchor: from 0 to 1 the beam is drawn end to end."),
            VisualEffectProperty.UvOffset => ("Offset (texture sizes)", "Added to the texture coordinates: 1 is one full turn, and a value may go past it. The texture repeats or stretches as its material says."),
            _ => null,
        };

        public bool IsHdrColor(VisualEffectProperty property) => property == VisualEffectProperty.Color
            && (owner.ElementAt<VisualEffectMeshElement>(elementIndex) != null || owner.ElementAt<VisualEffectParticlesElement>(elementIndex) != null
                || owner.ElementAt<VisualEffectBeamElement>(elementIndex) != null);

        public void OnRefusalChanged()
        {
        }

        private static string? Shown(bool accepted) => null;
    }

    private void BuildProblemsCategory(InspectorBuilder builder)
    {
        var problems = builder.Category("problems", "Problems");
        var assessment = _viewport?.Assessment ?? VisualEffectPreviewAssessment.Unchecked;
        if (_viewport != null)
        {
            _inspectorPreviewProblemsText = new MGTextBlock(_window, string.Empty) { WrapText = true };
            problems.CustomRow("state", _inspectorPreviewProblemsText, spansRow: true);
            UpdatePreviewProblemsText();
        }
        else
        {
            problems.Header("state", DescribePreviewState(assessment.State));
            var validation = _asset!.Validate();
            for (int index = 0; index < validation.Errors.Count; index++)
            {
                var error = validation.Errors[index];
                AddProblem(index, $"{error.Path}: {error.Message}");
            }
        }

        void AddProblem(int index, string message)
        {
            problems.CustomRow(
                $"problem{index}",
                new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(message))
                {
                    Opacity = 0.85f,
                    WrapText = true,
                },
                spansRow: true);
        }
    }

    private void UpdatePreviewProblemsText()
    {
        if (_viewport == null)
        {
            return;
        }

        // The state is said above the view and the problems are listed once, in the Problems category.
        if (_previewProblemsText != null)
        {
            _previewProblemsText.Text = FormatPreviewState(_viewport.Assessment, _viewport.OpeningNote);
        }

        if (_inspectorPreviewProblemsText != null)
        {
            _inspectorPreviewProblemsText.Text = FormatPreviewProblems(_viewport.Assessment);
        }
    }

    private static string FormatPreviewState(VisualEffectPreviewAssessment assessment, string openingNote)
    {
        string state = DescribePreviewState(assessment.State);
        if (assessment.Problems.Count > 0)
        {
            state += ": see Problems.";
        }

        if (openingNote.Length > 0)
        {
            state += "\n" + openingNote;
        }

        return FTTokenizer.EscapeMarkdown(state);
    }

    private static string FormatPreviewProblems(VisualEffectPreviewAssessment assessment) => assessment.Problems.Count == 0
        ? "No problems."
        : FTTokenizer.EscapeMarkdown(string.Join("\n", assessment.Problems));

    private static string DescribePreviewState(VisualEffectPreviewState state) => state switch
    {
        VisualEffectPreviewState.Ready => "Preview ready",
        VisualEffectPreviewState.Degraded => "Preview degraded",
        VisualEffectPreviewState.Blocked => "Preview blocked",
        _ => "Preview not checked",
    };

    private void BuildPreviewCategory(InspectorBuilder builder)
    {
        var preview = builder.Category("preview", "Preview");
        preview.Property(
            "cadence",
            new InspectorProperty<int>(
                    () => _stepsPerSecond,
                    value =>
                    {
                        SetPreviewCadence(value);
                        return true;
                    })
                .WithEditorKey(CadenceEditorKey)
                .WithDefaultValue(VisualEffectPreviewPlayback.DefaultStepsPerSecond),
            "Steps per second",
            "The clock the effect is played on, in whole steps, as a game with a fixed rate plays it. 0: the time of the world.");
        preview.Property(
            "entity",
            new InspectorProperty<Guid>(
                    () => _previewEntityAssetId,
                    value =>
                    {
                        _previewEntityAssetId = value;
                        ApplyPreviewEntity();
                        return true;
                    })
                .WithEditorKey(EntityEditorKey)
                .WithDefaultValue(Guid.Empty),
            "Preview entity",
            "An entity of the project that the roles and the anchors of the effect are bound to, for example a character for a bound_meshes element. Not saved.");

        preview.Property(
            "end_entity",
            new InspectorProperty<Guid>(
                    () => _previewEndEntityAssetId,
                    value =>
                    {
                        _previewEndEntityAssetId = value;
                        ApplyPreviewEnd();
                        return true;
                    })
                .WithEditorKey(EntityEditorKey)
                .WithDefaultValue(Guid.Empty),
            "Preview end entity",
            "An entity of the project that the roles named only by an end anchor are bound to. None: an empty place. Not saved.");
        preview.Property(
            "end_distance",
            new InspectorProperty<float>(
                    () => _previewEndDistance,
                    value =>
                    {
                        if (!float.IsFinite(value) || value < 0f)
                        {
                            return false;
                        }

                        _previewEndDistance = value;
                        ApplyPreviewEnd();
                        return true;
                    })
                .WithDefaultValue(VisualEffectPreviewViewport.DefaultEndDistance)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.5 }),
            "Preview end distance (m)",
            "How far the end entity is in front of the preview entity, or of the origin without one. Not saved.");

        var clipNames = new List<string>();
        _viewport?.CollectStandInClipNames(clipNames);
        preview.Property(
            "clip",
            new PreviewClipProperty(clipNames, () => _previewClipName, value =>
            {
                _previewClipName = value;
                ApplyPreviewClip();
            }),
            "Preview clip",
            "A clip of the preview entity, played with the effect on the same clock, as a PlayClip action. At a stepped cadence it is posed "
                + "before the effect at each step, so Step start anchors read the pose of the step. Not saved.");
        preview.Property(
            "clip_speed",
            new InspectorProperty<float>(
                    () => _previewClipSpeed,
                    value =>
                    {
                        if (!float.IsFinite(value) || value <= 0f)
                        {
                            return false;
                        }

                        _previewClipSpeed = value;
                        ApplyPreviewClip();
                        return true;
                    })
                .WithDefaultValue(1f),
            "Clip speed",
            "Playback speed of the preview clip, strictly positive, as PlayClip's speed. Not saved.");
        preview.Property(
            "clip_loop",
            new InspectorProperty<bool>(
                    () => _previewClipLoop,
                    value =>
                    {
                        _previewClipLoop = value;
                        ApplyPreviewClip();
                        return true;
                    })
                .WithDefaultValue(false),
            "Clip loop",
            "Repeats the preview clip, as PlayClip's loop; otherwise it holds its last pose. Not saved.");
        preview.Property(
            "background",
            new InspectorProperty<PreviewBackground>(
                    () => _previewBackground.Selected,
                    value =>
                    {
                        _previewBackground.Selected = value;
                        return true;
                    })
                .WithDefaultValue(PreviewBackground.Dark),
            "Background",
            "Behind the preview. A subtractive blend cannot be seen on the dark one. Not saved.");
        preview.Property(
            "group_floor",
            new InspectorProperty<bool>(
                    () => _previewGroupFloor,
                    value =>
                    {
                        _previewGroupFloor = value;
                        if (_viewport != null)
                        {
                            _viewport.ShowGroupFloor = value;
                            RestartPreview(true);
                        }

                        return true;
                    })
                .WithDefaultValue(true),
            "Group floor",
            "Shows a floor in the first render group the effect tints; the preview entity is in no group, unless an image shows one. Not saved.");
        BuildPreviewCaptureRows(preview);
    }

    /// <summary>
    /// A clip as a drop-down: "(none)", then the clips of the stand-in (ADR-0377) or the morph clips of a model (ADR-0410). A chosen
    /// clip it does not have is shown marked "(missing)" and kept, so that choosing another entity or model does not lose it.
    /// </summary>
    internal sealed class PreviewClipProperty : IInspectorProperty<CutsceneChoice>, ICutsceneChoiceSource
    {
        private const string NoneLabel = "(none)";
        private readonly List<CutsceneChoice> _choices;
        private readonly Func<string?> _read;
        private readonly Action<string?> _write;
        private string? _missingName;
        private CutsceneChoice _missingChoice;

        public PreviewClipProperty(List<string> clipNames, Func<string?> read, Action<string?> write)
        {
            _read = read;
            _write = write;
            _choices = new List<CutsceneChoice>(clipNames.Count + 1) { new(NoneLabel, string.Empty) };
            for (int index = 0; index < clipNames.Count; index++)
            {
                _choices.Add(new CutsceneChoice(clipNames[index], clipNames[index]));
            }
        }

        public IReadOnlyList<CutsceneChoice> Choices => _choices;

        public Type ValueType => typeof(CutsceneChoice);

        public string EditorKey => PreviewClipEditorKey;

        public bool IsReadOnly => false;

        public bool IsEnabled => true;

        public bool HasMixedValues => false;

        public bool CanResetToDefault => !string.IsNullOrEmpty(_read());

        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;

        public void ResetToDefault() => _write(null);

        public object GetBoxedValue() => GetValue();

        public CutsceneChoice GetValue()
        {
            string? name = _read();
            if (string.IsNullOrEmpty(name))
            {
                return _choices[0];
            }

            for (int index = 1; index < _choices.Count; index++)
            {
                if (string.Equals(_choices[index].Value, name, StringComparison.Ordinal))
                {
                    return _choices[index];
                }
            }

            // Built when the stored name changes only: the inspector reads its values every frame.
            if (!string.Equals(_missingName, name, StringComparison.Ordinal))
            {
                _missingName = name;
                _missingChoice = new CutsceneChoice(name + " (missing)", name);
            }

            return _missingChoice;
        }

        public bool TrySetValue(CutsceneChoice value)
        {
            if (!_choices.Contains(value))
            {
                // The missing entry is the value already stored: nothing to write.
                return true;
            }

            _write(value.Value.Length == 0 ? null : value.Value);
            return true;
        }
    }

    /// <summary>Tests: the stand-in whose joints the bone lists offer, without a preview viewport; the inspector is rebuilt.</summary>
    internal void SetStandInForTests(CasaEngine.Framework.Scene.Entities.Entity? standIn)
    {
        _hasStandInForTests = true;
        _standInForTests = standIn;
        _inspectorRebuildPending = true;
        _highlightRefreshPending = true;
    }

    private CasaEngine.Framework.Scene.Entities.Entity? CurrentStandIn => _hasStandInForTests ? _standInForTests : _viewport?.StandIn;

    private CasaEngine.Framework.Scene.Entities.Entity? CurrentEndStandIn => _hasStandInForTests ? null : _viewport?.EndStandIn;

    // The entity of the preview a reference is bound to: the end stand-in for a role only an end anchor names (ADR-0411), the floor for a
    // captured role it stands for (ADR-0568).
    private CasaEngine.Framework.Scene.Entities.Entity? StandInOf(string? target)
        => _asset != null && VisualEffectPreviewViewport.IsEndRole(_asset, target) && CurrentEndStandIn is { } end ? end
            : _asset != null && _viewport?.IsFloorRole(_asset, target) == true ? _viewport.GroupFloor
            : CurrentStandIn;

    /// <summary>The points of the path of the selected element at the step the preview shows (ADR-0411), as given to the preview view; empty without one.</summary>
    internal IReadOnlyList<Vector3> HighlightedPath => _highlightedPath;

    // Read again at each frame: the anchors of a path move with the preview.
    private void RefreshHighlightedPath()
    {
        _highlightedPath.Clear();
        int element = FindSelectedElement();
        if (element >= 0 && _viewport?.Playback is { } playback)
        {
            for (int index = 0; index < PathPointCount
                && playback.TryGetPathPoint(element, index / (float)(PathPointCount - 1), out Vector3 point); index++)
            {
                _highlightedPath.Add(point);
            }
        }

        _viewportPanel?.SetHighlightedPath(_highlightedPath);
    }

    /// <summary>
    /// The joints the selected element cites on the stand-in, by the bone of its anchor and of its velocity frame (ADR-0381), as
    /// given to the preview view to draw highlighted.
    /// </summary>
    internal IReadOnlyList<EditorJointHighlight> HighlightedJoints => _highlightedJoints;

    // Resolved again when the selection or the document changes and each time the stand-in is spawned again: a joint of a removed
    // stand-in is never kept.
    private void RefreshHighlightedJoints()
    {
        _highlightRefreshPending = false;
        _highlightedJoints.Clear();
        var standIn = CurrentStandIn;
        _highlightStandIn = standIn;
        _highlightEndStandIn = CurrentEndStandIn;
        int element = FindSelectedElement();
        if (standIn != null && element >= 0)
        {
            // Under targets a bone is never valid (ADR-0381 D9): nothing is cited there, as nothing is listed.
            if (AnchorAt(element) is { } anchor && anchor.Targets.Count == 0)
            {
                if (anchor.BoneWalk != null)
                {
                    AddBoneWalkCandidates(standIn, anchor);
                }
                else
                {
                    AddHighlightedJoint(StandInOf(anchor.Target) ?? standIn, anchor.Target, anchor.ChildPath, anchor.Bone);
                }
            }


            if (ElementAt<VisualEffectParticlesElement>(element)?.VelocityFrame is { } frame)
            {
                AddHighlightedJoint(StandInOf(frame.Target) ?? standIn, frame.Target, frame.ChildPath, frame.Bone);
            }

            if (ElementAt<VisualEffectTrailElement>(element)?.Anchor is { } trailAnchor)
            {
                AddHighlightedJoint(StandInOf(trailAnchor.Target) ?? standIn, trailAnchor.Target, trailAnchor.ChildPath, trailAnchor.Bone);
            }
        }

        if (element >= 0 && AnchorAt(new AnchorRef(element, true)) is { Targets.Count: 0 } end && StandInOf(end.Target) is { } endStandIn)
        {
            AddHighlightedJoint(endStandIn, end.Target, end.ChildPath, end.Bone);
        }

        _viewportPanel?.SetHighlightedJoints(_highlightedJoints);
    }

    // ADR-0385, O18: the candidates of the cited walk, as the joints a fixed bone cites: the named joints, or the
    // skeleton bones of the skin (ADR-0395).
    private void AddBoneWalkCandidates(CasaEngine.Framework.Scene.Entities.Entity standIn, EffectAnchorData anchor)
    {
        if (_asset!.BoneWalks.Find(walk => walk.Name == anchor.BoneWalk) is not { } walk)
        {
            return;
        }

        if (walk.Bones != null)
        {
            foreach (string bone in walk.Bones)
            {
                AddHighlightedJoint(standIn, walk.Target, walk.ChildPath, bone);
            }

            return;
        }

        var joints = new List<PreviewJoint>();
        VisualEffectPreviewViewport.CollectJoints(standIn, walk.Target, walk.ChildPath, joints);
        foreach (PreviewJoint joint in joints)
        {
            if (joint.IsSkinBone)
            {
                AddHighlightedJoint(standIn, walk.Target, walk.ChildPath, joint.Name);
            }
        }
    }

    private void AddHighlightedJoint(CasaEngine.Framework.Scene.Entities.Entity standIn, string? target, string? childPath, string? bone)
    {
        if (VisualEffectPreviewViewport.TryFindJoint(standIn, target, childPath, bone, out var mesh, out int index))
        {
            _highlightedJoints.Add(new EditorJointHighlight(mesh!, index));
        }
    }

    // The element the selection is in: itself or one of its rows, or -1.
    private int FindSelectedElement()
    {
        int count = _asset?.Elements.Count ?? 0;
        for (int index = 0; index < count; index++)
        {
            Guid id = Selection.GetId(ElementPrefix + index.ToString(CultureInfo.InvariantCulture));
            if (id != Guid.Empty && Selection.IsSelectedOrAncestor(id))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// The bone row of an anchor or a velocity frame (ADR-0381 D3, D6): a list of the joints of the stand-in when
    /// <paramref name="target"/> is a role the stand-in takes, otherwise <paramref name="text"/>, the text row. The list writes
    /// through <paramref name="text"/>, so its edits are the same history entries.
    /// </summary>
    private IInspectorProperty JointOrText(InspectorProperty<string> text, string? target, string? childPath)
    {
        var joints = new List<PreviewJoint>();
        VisualEffectPreviewViewport.CollectJoints(StandInOf(target), target, childPath, joints);

        return joints.Count == 0
            ? text
            : new PreviewJointProperty(joints, () => text.GetValue(), value => text.TrySetValue(value ?? string.Empty));
    }

    // ---- Property helpers ----------------------------------------------------------------------------------

    private InspectorProperty<T> Property<T>(string label, Func<T> read, Action<T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(read, value =>
            {
                Edit(label, () => write(value), rebuild);
                return true;
            })
            .WithDefaultValue(defaultValue);
    }

    private InspectorProperty<T> ElementProperty<TElement, T>(int index, string label, Func<TElement, T> read, Action<TElement, T> write, T defaultValue, bool rebuild = false)
        where TElement : VisualEffectElement
    {
        return new InspectorProperty<T>(
                () => ElementAt<TElement>(index) is { } element ? read(element) : defaultValue,
                value =>
                {
                    Edit(label, () =>
                    {
                        if (ElementAt<TElement>(index) is { } element)
                        {
                            write(element, value);
                        }
                    }, rebuild);
                    return true;
                })
            .WithDefaultValue(defaultValue);
    }

    private InspectorProperty<string> TintedGroupProperty(int index)
        => new(
            () => ElementAt<VisualEffectGroupTintElement>(index) is { } tint ? tint.Group : string.Empty,
            value => TryEdit("Tinted group", () =>
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    return "A group tint needs the name of a render group.";
                }

                if (ElementAt<VisualEffectGroupTintElement>(index) is { } tint)
                {
                    tint.Group = value.Trim();
                }

                return null;
            }));

    private InspectorProperty<T> AnchorProperty<T>(AnchorRef index, string label, Func<EffectAnchorData, T> read, Action<EffectAnchorData, T> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => AnchorAt(index) is { } anchor ? read(anchor) : defaultValue,
                value =>
                {
                    Edit(label, () =>
                    {
                        if (AnchorAt(index) is { } anchor)
                        {
                            write(anchor, value);
                        }
                    }, rebuild);
                    return true;
                })
            .WithDefaultValue(defaultValue);
    }

    private T? ElementAt<T>(int index)
        where T : VisualEffectElement
        => _asset != null && index >= 0 && index < _asset.Elements.Count ? _asset.Elements[index] as T : null;

    private EffectAnchorData? AnchorAt(AnchorRef reference)
        => reference.IsCapture ? CaptureAt(reference.Index)?.Camera.Anchor
            : ElementAt<VisualEffectElement>(reference.Index) is IVisualEffectTwoAnchorElement element
            ? reference.IsEnd ? element.EndAnchor : element.Anchor
            : null;

    private EffectTrack? TrackAt(int elementIndex, VisualEffectProperty property)
        => _asset != null && elementIndex >= 0 && elementIndex < _asset.Elements.Count ? _asset.Elements[elementIndex].FindTrack(property) : null;

    private VisualEffectBoneWalk? BoneWalkAt(int index)
        => _asset != null && index >= 0 && index < _asset.BoneWalks.Count ? _asset.BoneWalks[index] : null;

    private VisualEffectParameter? ParameterAt(int index)
        => _asset != null && index >= 0 && index < _asset.Parameters.Count ? _asset.Parameters[index] : null;

    private void SetParameter(int index, Action<VisualEffectParameter> change)
    {
        if (ParameterAt(index) is { } parameter)
        {
            change(parameter);
        }
    }

    private static VisualEffectAnchorSource GetAnchorSource(EffectAnchorData? anchor)
    {
        if (anchor == null)
        {
            return VisualEffectAnchorSource.Action;
        }

        if (anchor.Position.HasValue)
        {
            return VisualEffectAnchorSource.Position;
        }

        if (anchor.Camera != null)
        {
            return VisualEffectAnchorSource.Camera;
        }

        if (anchor.Capture != null)
        {
            return VisualEffectAnchorSource.Capture;
        }

        return anchor.Target != null ? VisualEffectAnchorSource.Target : VisualEffectAnchorSource.Targets;
    }

    private static bool HasBonePoseSource(EffectAnchorData anchor)
        => GetAnchorSource(anchor) == VisualEffectAnchorSource.Target && anchor.Targets.Count == 0
            && !string.IsNullOrWhiteSpace(anchor.Target)
            && (!string.IsNullOrWhiteSpace(anchor.Bone) || !string.IsNullOrWhiteSpace(anchor.BoneWalk));

    private static void ResetBonePoseSampleIfUnbound(EffectAnchorData anchor)
    {
        if (!HasBonePoseSource(anchor))
        {
            anchor.BonePoseSample = EffectBonePoseSample.CurrentLogicalPose;
        }
    }

    private string? SetAnchorSource(int index, VisualEffectAnchorSource source)
    {
        VisualEffectElement? element = _asset != null && index >= 0 && index < _asset.Elements.Count ? _asset.Elements[index] : null;
        if (element is not IVisualEffectTwoAnchorElement placed)
        {
            return "This element has no anchor.";
        }

        if (source == VisualEffectAnchorSource.Camera && element is VisualEffectParticlesElement { VelocityFrame: not null })
        {
            return "A camera anchor does not go with an initial velocity frame: remove the frame first.";
        }

        if (source == VisualEffectAnchorSource.Camera && element is VisualEffectBeamElement)
        {
            return "The frame of a camera has no place in the world, so a beam cannot start there.";
        }

        if (source == VisualEffectAnchorSource.Camera && element is IVisualEffectPathElement { EndAnchor: not null })
        {
            return "The frame of a camera has no place in the world, so it cannot start a path: remove the end anchor first.";
        }

        if (source == VisualEffectAnchorSource.Capture && GetCaptureAnchorRefusal(element) is { } refusal)
        {
            return refusal;
        }

        EffectAnchorData? anchor = AnchorAt(index);
        if (source == VisualEffectAnchorSource.Action)
        {
            placed.Anchor = null;
            return null;
        }

        if (anchor == null)
        {
            anchor = new EffectAnchorData();
            placed.Anchor = anchor;
        }

        anchor.Position = null;
        anchor.Target = null;
        anchor.ChildPath = null;
        anchor.Bone = null;
        anchor.BoneWalk = null;
        anchor.BonePoseSample = EffectBonePoseSample.CurrentLogicalPose;
        anchor.Axes = EffectAnchorAxes.Bone;
        anchor.Targets.Clear();
        anchor.Camera = null;
        anchor.Capture = null;
        switch (source)
        {
            case VisualEffectAnchorSource.Capture:
                VisualEffectAssetEditing.SetCaptureAnchor((VisualEffectMeshElement)element, anchor, FindViewCapture()!);
                break;
            case VisualEffectAnchorSource.Camera:
                // The options the format refuses with a camera go back to their default in the same edit (ADR-0412).
                VisualEffectAssetEditing.SetCameraAnchor(element, anchor);
                break;
            case VisualEffectAnchorSource.Position:
                anchor.Position = Vector3.Zero;
                break;
            case VisualEffectAnchorSource.Target:
                anchor.Target = "$target";
                break;
            case VisualEffectAnchorSource.Targets:
                anchor.Targets.Add("$target");
                break;
        }

        return null;
    }

    private string? SetAnchorAxes(AnchorRef index, EffectAnchorAxes axes)
    {
        if (AnchorAt(index) is not { } anchor)
        {
            return "This element has no anchor.";
        }

        return VisualEffectAssetEditing.TrySetAnchorAxes(anchor, axes, out string error) ? null : error;
    }

    private static void SetList(List<string> list, string text)
    {
        list.Clear();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            list.Add(part);
        }
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? OptionalChildPath(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static Vector3 RoundVector(Vector3 value) => new(MathF.Round(value.X, 4), MathF.Round(value.Y, 4), MathF.Round(value.Z, 4));

    private static string DescribeType(VisualEffectElementType type)
    {
        return type switch
        {
            VisualEffectElementType.Mesh => "mesh",
            VisualEffectElementType.Particles => "particles",
            VisualEffectElementType.BoundMeshes => "bound meshes",
            VisualEffectElementType.Trail => "trail",
            VisualEffectElementType.GroupTint => "group tint",
            VisualEffectElementType.ScreenVeil => "screen veil",
            VisualEffectElementType.Beam => "beam",
            _ => type.ToString(),
        };
    }

    // ---- UI helpers ----------------------------------------------------------------------------------------

    private MGButton CreateButton(string label, Action onClick, int? preferredWidth = 84)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = preferredWidth,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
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
            _statusText.Text = FTTokenizer.EscapeMarkdown(_statusMessage);
        }
    }
}
