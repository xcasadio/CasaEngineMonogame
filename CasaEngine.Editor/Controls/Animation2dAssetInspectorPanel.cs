using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Styling;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Input.Keyboard;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

internal sealed class Animation2dAssetInspectorPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "animation2d";

    /// <summary>Editor key of the sprite selector of a part, narrowed to the sprite assets.</summary>
    internal const string SpriteEditorKey = "animation2d-sprite";

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly Dictionary<Guid, SpriteData> _spriteDataById = new();
    private readonly Dictionary<Guid, AssetHandle<SpriteData>> _spriteDataHandleById = new();
    private readonly List<Guid> _spriteIdsToResolve = new();
    private readonly List<TimelineDisplayLane> _timelineDisplayLanes = new();
    private readonly List<TimelineDisplayEventItem> _timelineDisplayEvents = new();

    private MGDockPanel _root;
    private MGDockPanel _inspectorRoot;
    private MGDockPanel _timelineRoot;
    private WorldViewportPanel _previewViewportPanel;
    private Entity _previewEntity;
    private AnimatedSpriteComponent _previewSpriteComponent;
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _timelineText;
    private MGTextBlock _timelineZoomText;
    private Animation2dTimelineControl _timelineControl;
    private Animation2dTimelinePlaybackController _timelinePlaybackController;
    private MGButton _timelinePlayButton;
    private MGButton _timelinePauseButton;
    private MGButton _timelineStopButton;
    private MGInspector _inspector;

    private Animation2dData _animationData;
    private string _loadedRelativePath;
    private string _historyContextId;
    private float _previewDurationSeconds;
    private float _previewTimeSeconds;
    private float _timelineZoomFactor = 1f;
    private int _selectedLaneIndex = -1;
    private int _selectedEventIndex = -1;
    private TimelineClipboardItem _copiedTimelineItem;
    private bool _isDirty;
    private bool _isPreviewPlaying;
    private bool _isPreviewLooping;
    private bool _isApplyingHistorySnapshot;
    private bool _suppressControlCallbacks;
    private bool _isTimelineTimeTextWidthApplied;
    private bool _disposed;

    private const float TimelineMinimumZoomFactor = 0.5f;
    private const float TimelineMaximumZoomFactor = 5.0f;
    private const float TimelineBasePixelsPerSecond = 96f;
    // Largeur reservee a l'affichage du temps : "xxx.xxxs/xxx.xxxs".
    private const int TimelineTimeTextLength = 8;
    private const string TimelineTimeTextTemplate = "000.000s/000.000s";

    private enum TimelineDisplayEventSourceKind
    {
        PersistedEvent,
        TrackKeyframe,
    }

    private enum TimelineDisplayLaneSourceKind
    {
        TrackKeyframes,
        PersistedEvents,
    }

    private readonly record struct TimelineDisplayEventLocator(
        TimelineDisplayEventSourceKind SourceKind,
        Animation2dTrackProperty? TrackProperty,
        int TrackIndex,
        string TargetPartId,
        string EventName,
        Guid SpriteAssetId,
        float TimeSeconds,
        Vector2 Vector2Value,
        bool BoolValue,
        int IntValue,
        float FloatValue);

    private sealed class TimelineClipboardItem
    {
        public TimelineDisplayEventSourceKind SourceKind { get; init; }

        public Animation2dTrackProperty? TrackProperty { get; init; }

        public string EventName { get; init; } = string.Empty;

        public Guid SpriteAssetId { get; init; }

        /// <summary>The <c>sound</c> of a copied event, kept by the paste (ADR-0362).</summary>
        public AnimationEventSoundAsset Sound { get; init; }

        public Vector2 Vector2Value { get; init; }

        public bool BoolValue { get; init; }

        public int IntValue { get; init; }

        public float FloatValue { get; init; }
    }

    private sealed class AnimationHistorySnapshot
    {
        public required JObject Document { get; init; }

        public required Guid AssetId { get; init; }

        public required string FileName { get; init; }

        public required float PreviewTimeSeconds { get; init; }

        public required int SelectedLaneIndex { get; init; }

        public required TimelineDisplayEventLocator? SelectedEventLocator { get; init; }
    }

    private sealed class TimelineDisplayLane
    {
        public TimelineDisplayLane(string label, TimelineDisplayLaneSourceKind sourceKind, string laneId = "", string targetPartId = "", bool isEditable = true)
        {
            Label = label;
            SourceKind = sourceKind;
            LaneId = laneId ?? string.Empty;
            TargetPartId = targetPartId ?? string.Empty;
            IsEditable = isEditable;
        }

        public string Label { get; }

        public TimelineDisplayLaneSourceKind SourceKind { get; }

        public string LaneId { get; }

        public string TargetPartId { get; }

        public bool IsEditable { get; }
    }

    private sealed class TimelineDisplayEventItem
    {
        public TimelineDisplayEventItem(
            AnimationEventAsset eventValue,
            TimelineDisplayEventSourceKind sourceKind,
            int laneIndex,
            string laneLabel,
            Animation2dTrackProperty? trackProperty = null,
            int trackIndex = -1,
            int keyframeIndex = -1,
            int eventIndex = -1,
            string valueText = "",
            Vector2 vector2Value = default,
            bool boolValue = false,
            int intValue = 0,
            float floatValue = 0f)
        {
            Event = eventValue;
            SourceKind = sourceKind;
            LaneIndex = laneIndex;
            LaneLabel = laneLabel;
            TrackProperty = trackProperty;
            TrackIndex = trackIndex;
            KeyframeIndex = keyframeIndex;
            EventIndex = eventIndex;
            ValueText = valueText;
            Vector2Value = vector2Value;
            BoolValue = boolValue;
            IntValue = intValue;
            FloatValue = floatValue;
        }

        public AnimationEventAsset Event { get; }

        public TimelineDisplayEventSourceKind SourceKind { get; }

        public int LaneIndex { get; }

        public string LaneLabel { get; }

        public Animation2dTrackProperty? TrackProperty { get; }

        public int TrackIndex { get; }

        public int KeyframeIndex { get; }

        public int EventIndex { get; }

        public string ValueText { get; }

        public Vector2 Vector2Value { get; }

        public bool BoolValue { get; }

        public int IntValue { get; }

        public float FloatValue { get; }
    }

    public Animation2dAssetInspectorPanel(
        MGWindow window,
        GraphicsDevice graphicsDevice,
        HostedEditorGameAdapter editorRuntime,
        IWindowInputSource windowInputSource)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        // Without a runtime (the inspector alone, in tests) there is no preview world: only the inspector and the document exist.
        _previewWorldDriver = editorRuntime == null
            ? null
            : new PreviewWorldDriver(
                _editorRuntime,
                new PreviewWorldDriverOptions
                {
                    WorldName = "Animation2D Preview",
                    UpdateMode = PreviewWorldUpdateMode.Continuous,
                });
    }

    public Animation2dData LoadedAnimationData => _animationData;

    public string LoadedRelativePath => _loadedRelativePath;

    /// <summary>The panel's own flag: changes made without the history (no history context). Changes made through the history are
    /// counted by <see cref="EditorDirtyStateService"/>; <see cref="IsModified"/> is both (ADR-0318, D7).</summary>
    public bool IsDirty => _isDirty;

    /// <summary>True when the document differs from its file: the panel's own flag, or the history since the last save.</summary>
    internal bool IsModified => _isDirty || (TryGetHistoryContext(out EditorHistoryContext context) && EditorDirtyStateService.Current.IsDirty(context));

    public event Action<Animation2dAssetInspectorPanel> DirtyStateChanged;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _previewViewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
        {
            EnablePreviewSelection = false,
            EnablePreviewGizmo = false,
            ShowEditorOverlays = false,
            UseFront2dCamera = true,
        };

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(_previewViewportPanel.CreateContent(), Dock.Top);

        if (_previewWorldDriver?.World != null)
        {
            _previewViewportPanel.SetWorldOverride(_previewWorldDriver.World);
            _previewViewportPanel.FocusEntity(_previewEntity);
        }

        return _root;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, string.Empty);
        _sourceText = new MGTextBlock(_window, string.Empty);
        _statusText = new MGTextBlock(_window, string.Empty);

        // The animation fields: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 4, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        _inspectorRoot = new MGDockPanel(_window)
        {
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _inspectorRoot.TryAddChild(_inspector, Dock.Top);

        RefreshInspector();
        return _inspectorRoot;
    }

    private static InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(SpriteEditorKey, CreateSpriteEditor);
        return registry;
    }

    /// <summary>The selector of a sprite, narrowed to the sprite assets.</summary>
    private static IInspectorValueEditor CreateSpriteEditor(MGWindow window)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = IsSpriteAsset;
        return editor;
    }

    public MGElement CreateTimelineContent()
    {
        if (_timelineRoot != null)
        {
            return _timelineRoot;
        }

        _timelineRoot = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _timelineRoot.TryAddChild(CreateTimelinePanel(), Dock.Top);
        RefreshTimelineText();
        return _timelineRoot;
    }

    public void LoadAsset(Animation2dData animationData, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(animationData);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _animationData = animationData;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        RebuildTimelineDisplayEvents();
        ClampSelectedEventIndex();
        SetDirty(false);
        RebuildPreviewState();

        if (TryGetHistoryContext(out var historyContext))
        {
            EditorDirtyStateService.Current.MarkSaved(historyContext);
        }

        RefreshInspector();
    }

    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _historyContextId = historyContextId;
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath) || IsModified)
        {
            SetStatus(IsModified ? $"Unsaved changes kept for {_loadedRelativePath}" : "No Animation2D asset is loaded.");
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var animationData))
        {
            SetStatus($"Unable to reload {_loadedRelativePath}.");
            return false;
        }

        LoadAsset(animationData, fullPath);
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
        => TrySaveLoadedAsset(out errorMessage, force: false);

    /// <summary>Writes the asset to its file. False, with a message, when it cannot be saved. With <paramref name="force"/>
    /// false, an unmodified panel is left alone and reported saved; with true, the file is always written (the caller
    /// has decided the document is modified by a source other than this panel's own flag).</summary>
    public bool TrySaveLoadedAsset(out string errorMessage, bool force)
    {
        errorMessage = null;
        if (_animationData == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No Animation2D asset is loaded.";
            return false;
        }

        if (!force && !IsModified)
        {
            SetStatus($"Already saved {_loadedRelativePath}");
            return true;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _animationData, EditorAssetSaveSource.Animation2dEditorPanel);
            SetDirty(false);

            if (TryGetHistoryContext(out var historyContext))
            {
                EditorDirtyStateService.Current.MarkSaved(historyContext);
            }

            SetStatus($"Saved {_loadedRelativePath}");
            RefreshInspector();
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            SetStatus($"Failed to save {_loadedRelativePath}: {exception.Message}");
            return false;
        }
    }

    public void Update(GameTime gameTime)
    {
        if (_disposed)
        {
            return;
        }

        _previewWorldDriver?.Tick(gameTime);

        // Le monde de preview tourne sous GameplayExecutionPolicies.EditorPreview : les
        // AnimatedSpriteComponent ne s'auto-avancent pas. La lecture est donc pilotee ici.
        if (_isPreviewPlaying)
        {
            AdvancePreviewTime((float)gameTime.ElapsedGameTime.TotalSeconds);
        }
        else if (_previewSpriteComponent != null)
        {
            _previewTimeSeconds = _previewSpriteComponent.CurrentAnimationTimeSeconds;
        }

        if (!IsTimelinePresentationAttached())
        {
            return;
        }

        RefreshTimelineText();
        RefreshTimelineControls();
        RefreshTimelinePlaybackState();
    }

    public void DrawViewport(GameTime gameTime)
    {
        _previewViewportPanel?.DrawViewport(gameTime);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseSpriteDataHandles();
        _previewViewportPanel?.Dispose();
        _previewWorldDriver?.Dispose();
        _previewViewportPanel = null;
        _previewEntity = null;
        _previewSpriteComponent = null;
    }

    /// <summary>Gives back every sprite data hold taken by <see cref="ResolveSprite"/>, and clears the lookup table.</summary>
    private void ReleaseSpriteDataHandles()
    {
        foreach (var handle in _spriteDataHandleById.Values)
        {
            handle.Dispose();
        }

        _spriteDataHandleById.Clear();
        _spriteDataById.Clear();
    }

    public bool TryRefreshReferencedSpriteAsset(Guid spriteAssetId, SpriteData savedSpriteData = null)
    {
        if (_disposed || _animationData == null || spriteAssetId == Guid.Empty)
        {
            return false;
        }

        _spriteIdsToResolve.Clear();
        Animation2dSpriteReferenceCollector.Collect(_animationData, _spriteIdsToResolve);
        bool isReferencedSprite = false;
        for (var index = 0; index < _spriteIdsToResolve.Count; index++)
        {
            if (_spriteIdsToResolve[index] != spriteAssetId)
            {
                continue;
            }

            isReferencedSprite = true;
            break;
        }

        if (!isReferencedSprite)
        {
            return false;
        }

        // spriteData is supplied directly by the reload service when available; otherwise a fresh,
        // uncounted read is enough here since the preview only needs one snapshot of it. Either way, give
        // back whatever sprite data hold this panel took itself, so it does not keep pinning a stale
        // instance the manager may have already replaced.
        SpriteData spriteData = savedSpriteData ?? _editorRuntime.AssetContentManager.LoadCopy<SpriteData>(spriteAssetId);
        if (_spriteDataHandleById.Remove(spriteAssetId, out var staleHandle))
        {
            staleHandle.Dispose();
        }
        _spriteDataById[spriteAssetId] = spriteData;

        if (_previewSpriteComponent != null)
        {
            _previewSpriteComponent.ReloadSpriteAsset(spriteAssetId, spriteData);
            if (_previewSpriteComponent.CurrentCompositionState != null
                && Animation2dBoundsCalculator.TryCalculateLocalBounds(_previewSpriteComponent.CurrentCompositionState, _spriteDataById, out var localBounds))
            {
                Vector3 center = (localBounds.Min + localBounds.Max) * 0.5f;
                _previewSpriteComponent.Position = new Vector3(-center.X, -center.Y, 0f);
                _previewViewportPanel?.FocusEntity(_previewEntity);
            }

            _previewWorldDriver?.RefreshNow();
        }

        return true;
    }

    public static bool TryLoadAsset(string fullPath, out Animation2dData animationData)
    {
        animationData = new Animation2dData();

        if (!File.Exists(fullPath)
            || !string.Equals(Path.GetExtension(fullPath), Constants.FileNameExtensions.Animation2d, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var document = JObject.Parse(File.ReadAllText(fullPath));
            animationData.Load(document);
            animationData.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(animationData.FileName)
                            ?? AssetCatalog.GetByFileName(animationData.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                animationData.Name = assetInfo.Name;
                animationData.AssetId = assetInfo.Id;
                animationData.FileName = assetInfo.FileName;
            }
            else
            {
                animationData.AssetId = animationData.Id;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_animationData == null)
        {
            ClearTimelineDisplayLanes();
            ClearTimelineDisplayEvents();
            _selectedLaneIndex = -1;
            _selectedEventIndex = -1;
            var empty = new InspectorBuilder();
            AddHint(empty.Category("animation", "Animation"), "empty", "No animation asset loaded.");
            ShowInspectorTree(empty);
            RefreshTimelineText();
            RefreshTimelineControls();
            RefreshTimelineData();
            return;
        }

        RebuildTimelineDisplayLanes();
        RebuildTimelineDisplayEvents();
        ClampSelectedLaneIndex();
        ClampSelectedEventIndex();

        var builder = new InspectorBuilder();
        var animation = builder.Category("animation", "Animation");
        animation.Property(
            "type",
            new InspectorProperty<AnimationType>(
                () => _animationData?.AnimationType ?? AnimationType.Once,
                value =>
                {
                    ApplyAnimationType(value);
                    return true;
                }),
            "Type");

        if (!TryGetSelectedEvent(out var selectedEvent) || selectedEvent == null)
        {
            if (TryGetSelectedLane(out var selectedLane) && TryGetLanePart(selectedLane, out int selectedPartIndex, out Animation2dPartData selectedPart))
            {
                BuildPartCategory(builder, selectedLane.Label, selectedPartIndex, selectedPart);
            }
            else
            {
                var selection = builder.Category("selection", "Selection");
                AddHint(
                    selection,
                    "hint",
                    _timelineDisplayLanes.Count == 0
                        ? "Timeline is empty. Use Insert or right click in the timeline to add an item."
                        : "Select a keyframe or a track to inspect it.");

                if (_timelineDisplayLanes.Count == 0)
                {
                    selection.CustomRow("addtrack", CreateButton("Add track", () => ExecuteHistoryMutation("Add track", () => CreateTrack(-1))), spansRow: true);
                }
            }
        }
        else
        {
            BuildSelectedEventCategory(builder, selectedEvent);
        }

        ShowInspectorTree(builder);
        RefreshTimelineText();
        RefreshTimelineControls();
        RefreshTimelineData();
    }

    private void ShowInspectorTree(InspectorBuilder builder)
    {
        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    /// <summary>A line of dimmed explanatory text in a category: not a property, so a row of the host.</summary>
    private void AddHint(InspectorNodeBuilder parent, string name, string text)
    {
        parent.CustomRow(
            name,
            new MGTextBlock(_window, EscapeMarkup(text))
            {
                Opacity = EditorThemePalette.SecondaryTextOpacity,
                WrapText = true,
            },
            spansRow: true);
    }

    /// <summary>The properties of the part of the selected track lane, each written as one entry of the editor history.</summary>
    private void BuildPartCategory(InspectorBuilder builder, string title, int index, Animation2dPartData part)
    {
        var category = builder.Category("part", title);
        AddHint(category, "id", part.Id);
        category.Property(
            "name",
            CreateProperty(() => part.Name ?? string.Empty, value => ApplyPartName(part, value)),
            "Name");
        category.Property(
            "sprite",
            CreateProperty(() => part.DefaultSpriteId, value => ApplyPartSpriteId(part, value)).WithEditorKey(SpriteEditorKey),
            "Sprite");
        category.Property("positionx", CreateProperty(() => part.DefaultPosition.X, value => ApplyPartPositionX(part, value)), "Position X");
        category.Property("positiony", CreateProperty(() => part.DefaultPosition.Y, value => ApplyPartPositionY(part, value)), "Position Y");
        category.Property("rotation", CreateProperty(() => part.DefaultRotation, value => ApplyPartRotation(part, value)), "Rotation");
        category.Property("draworder", CreateProperty(() => part.DefaultDrawOrder, value => ApplyPartDrawOrder(part, value)), "Draw Order");
        category.Property("visible", CreateProperty(() => part.DefaultVisible, value => ApplyPartVisible(part, value)), "Visible");
        category.Property("flipx", CreateProperty(() => part.DefaultFlipX, value => ApplyPartFlipX(part, value)), "Flip X");
        category.Property("flipy", CreateProperty(() => part.DefaultFlipY, value => ApplyPartFlipY(part, value)), "Flip Y");
        AddHint(category, "index", $"index={index.ToString(CultureInfo.InvariantCulture)}");
    }

    /// <summary>The time and the type-specific values of the selected timeline item.</summary>
    private void BuildSelectedEventCategory(InspectorBuilder builder, TimelineDisplayEventItem selectedEvent)
    {
        var category = builder.Category("event", GetSelectedEventTitle(selectedEvent));
        category.Property(
            "time",
            new InspectorProperty<float>(
                    () => selectedEvent.Event.TimeSeconds,
                    value =>
                    {
                        if (value < 0f)
                        {
                            SetStatus("Invalid event time.");
                            return false;
                        }

                        ApplySelectedEventTime(selectedEvent, value);
                        return true;
                    })
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d }),
            "Time");

        switch (selectedEvent.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                category.Property(
                    "type",
                    CreateProperty(() => selectedEvent.Event.EventName ?? string.Empty, value => ApplyPersistedSelectedEventName(selectedEvent, value)),
                    "Type");
                if (CanSelectSpriteForEvent(selectedEvent))
                {
                    category.Property(
                        "sprite",
                        CreateProperty(() => selectedEvent.Event.SpriteAssetId, value => ApplySelectedEventSprite(selectedEvent, value)).WithEditorKey(SpriteEditorKey),
                        "Sprite");
                }

                break;

            case TimelineDisplayEventSourceKind.TrackKeyframe:
                switch (selectedEvent.TrackProperty)
                {
                    case Animation2dTrackProperty.Sprite:
                        category.Property(
                            "sprite",
                            CreateProperty(() => selectedEvent.Event.SpriteAssetId, value => ApplySelectedEventSprite(selectedEvent, value)).WithEditorKey(SpriteEditorKey),
                            "Sprite");
                        break;

                    case Animation2dTrackProperty.Position:
                        category.Property("posx", CreateProperty(() => selectedEvent.Vector2Value.X, value => ApplyTrackSelectedEventVector2X(selectedEvent, value)), "Pos X");
                        category.Property("posy", CreateProperty(() => selectedEvent.Vector2Value.Y, value => ApplyTrackSelectedEventVector2Y(selectedEvent, value)), "Pos Y");
                        break;

                    case Animation2dTrackProperty.Visible:
                    case Animation2dTrackProperty.FlipX:
                    case Animation2dTrackProperty.FlipY:
                        category.Property("value", CreateProperty(() => selectedEvent.BoolValue, value => ApplyTrackSelectedEventBoolValue(selectedEvent, value)), "Value");
                        break;

                    case Animation2dTrackProperty.DrawOrder:
                        category.Property("value", CreateProperty(() => selectedEvent.IntValue, value => ApplyTrackSelectedEventIntValue(selectedEvent, value)), "Value");
                        break;

                    case Animation2dTrackProperty.Rotation:
                        category.Property("value", CreateProperty(() => selectedEvent.FloatValue, value => ApplyTrackSelectedEventFloatValue(selectedEvent, value)), "Value");
                        break;
                }

                break;
        }
    }

    /// <summary>A property whose write goes through the apply method of the value, itself one entry of the editor history.</summary>
    private static InspectorProperty<T> CreateProperty<T>(Func<T> read, Action<T> write)
    {
        return new InspectorProperty<T>(
            read,
            value =>
            {
                write(value);
                return true;
            });
    }

    private void SaveLoadedAsset()
    {
        if (!TrySaveLoadedAsset(out string errorMessage) && !string.IsNullOrWhiteSpace(errorMessage))
        {
            SetStatus(errorMessage);
        }
    }

    private void ReloadLoadedAsset()
    {
        if (!ReloadFromDisk())
        {
            SetStatus("Unable to reload Animation2D asset.");
        }
    }

    private void ApplyAnimationType(AnimationType animationType)
    {
        ExecuteHistoryMutation("Update animation type", () => ApplyAnimationTypeCore(animationType));
    }

    private void ApplyAnimationTypeCore(AnimationType animationType)
    {
        if (_animationData == null || _animationData.AnimationType == animationType)
        {
            return;
        }

        _animationData.AnimationType = animationType;
        MarkEdited("Updated animation type.");
    }

    private void AddAnimationEvent()
    {
        if (_animationData == null)
        {
            return;
        }

        _animationData.Events.Add(new AnimationEventAsset(0f, "NewEvent", Guid.Empty, ResolveSelectedLaneTargetPartId()));
        MarkEdited("Added animation event.");
        RefreshInspector();
    }

    private void ApplyPartName(Animation2dPartData part, string value)
    {
        ExecuteHistoryMutation("Update part name", () => ApplyPartNameCore(part, value));
    }

    private void ApplyPartNameCore(Animation2dPartData part, string value)
    {
        string newName = (value ?? string.Empty).Trim();
        if (part.Name == newName)
        {
            return;
        }

        part.Name = newName;
        MarkEdited("Updated part name.");
    }

    private void ApplyPartSpriteId(Animation2dPartData part, Guid spriteId)
    {
        ExecuteHistoryMutation("Update part sprite", () => ApplyPartSpriteIdCore(part, spriteId));
    }

    private void ApplyPartSpriteIdCore(Animation2dPartData part, Guid spriteId)
    {
        if (part.DefaultSpriteId == spriteId)
        {
            return;
        }

        part.DefaultSpriteId = spriteId;
        MarkEdited("Updated part sprite id.");
    }

    private void ApplyPartPositionX(Animation2dPartData part, float x)
    {
        ExecuteHistoryMutation("Update part X position", () =>
        {
            if (part.DefaultPosition.X == x)
            {
                return;
            }

            part.DefaultPosition = new Vector2(x, part.DefaultPosition.Y);
            MarkEdited("Updated part X position.");
        });
    }

    private void ApplyPartPositionY(Animation2dPartData part, float y)
    {
        ExecuteHistoryMutation("Update part Y position", () =>
        {
            if (part.DefaultPosition.Y == y)
            {
                return;
            }

            part.DefaultPosition = new Vector2(part.DefaultPosition.X, y);
            MarkEdited("Updated part Y position.");
        });
    }

    private void ApplyPartRotation(Animation2dPartData part, float rotation)
    {
        ExecuteHistoryMutation("Update part rotation", () =>
        {
            if (Math.Abs(part.DefaultRotation - rotation) < 0.0001f)
            {
                return;
            }

            part.DefaultRotation = rotation;
            MarkEdited("Updated part rotation.");
        });
    }

    private void ApplyPartDrawOrder(Animation2dPartData part, int drawOrder)
    {
        ExecuteHistoryMutation("Update part draw order", () =>
        {
            if (part.DefaultDrawOrder == drawOrder)
            {
                return;
            }

            part.DefaultDrawOrder = drawOrder;
            MarkEdited("Updated part draw order.");
        });
    }

    private void ApplyPartVisible(Animation2dPartData part, bool isVisible)
    {
        ExecuteHistoryMutation("Update part visibility", () =>
        {
            if (part.DefaultVisible == isVisible)
            {
                return;
            }

            part.DefaultVisible = isVisible;
            MarkEdited("Updated part visibility.");
        });
    }

    private void ApplyPartFlipX(Animation2dPartData part, bool isFlipX)
    {
        ExecuteHistoryMutation("Update part flip X", () =>
        {
            if (part.DefaultFlipX == isFlipX)
            {
                return;
            }

            part.DefaultFlipX = isFlipX;
            MarkEdited("Updated part flip X.");
        });
    }

    private void ApplyPartFlipY(Animation2dPartData part, bool isFlipY)
    {
        ExecuteHistoryMutation("Update part flip Y", () =>
        {
            if (part.DefaultFlipY == isFlipY)
            {
                return;
            }

            part.DefaultFlipY = isFlipY;
            MarkEdited("Updated part flip Y.");
        });
    }

    private void ApplySelectedEventTime(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        ExecuteHistoryMutation("Update timeline item time", () => ApplySelectedEventTimeCore(selectedEvent, timeSeconds));
    }

    private void ApplySelectedEventTimeCore(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null)
        {
            return;
        }

        switch (selectedEvent.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                ApplyPersistedSelectedEventTime(selectedEvent, timeSeconds);
                break;

            case TimelineDisplayEventSourceKind.TrackKeyframe:
                ApplyTrackSelectedEventTime(selectedEvent, timeSeconds);
                break;
        }
    }

    private static void SortGuidKeyframes(List<Animation2dGuidKeyframeData> keyframes)
    {
        keyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));
    }

    private static void SortVector2Keyframes(List<Animation2dVector2KeyframeData> keyframes)
    {
        keyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));
    }

    private static void SortBoolKeyframes(List<Animation2dBoolKeyframeData> keyframes)
    {
        keyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));
    }

    private static void SortIntKeyframes(List<Animation2dIntKeyframeData> keyframes)
    {
        keyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));
    }

    private static void SortFloatKeyframes(List<Animation2dFloatKeyframeData> keyframes)
    {
        keyframes.Sort(static (left, right) => left.TimeSeconds.CompareTo(right.TimeSeconds));
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 92,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void MarkEdited(string message)
    {
        SetDirty(true);
        SetStatus(message);
        RebuildPreviewState();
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

    private void SetStatus(string message)
    {
        if (_statusText != null)
        {
            _statusText.Text = EscapeMarkup(message);
        }
    }

    private MGButton CreateTimelinePlaybackButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            Padding = new Thickness(6, 2, 6, 2),
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void PlayPreview()
    {
        if (_animationData == null || _previewDurationSeconds <= 0f)
        {
            return;
        }

        // Une animation non bouclee arretee en fin de piste ne repart pas : on repositionne le
        // curseur au debut avant de relancer la lecture.
        if (!_isPreviewLooping && _previewTimeSeconds >= _previewDurationSeconds)
        {
            SeekPreviewTime(0f);
        }

        SetPreviewPlaying(true);
    }

    private void PausePreview()
    {
        SetPreviewPlaying(false);
    }

    private void StopPreview()
    {
        SetPreviewPlaying(false);
        SeekPreviewTime(0f);
        _timelineControl?.EnsureTimeVisible(0f);
    }

    private void AdvancePreviewTime(float elapsedSeconds)
    {
        if (_previewSpriteComponent == null || _previewDurationSeconds <= 0f)
        {
            SetPreviewPlaying(false);
            return;
        }

        float nextTimeSeconds = _previewTimeSeconds + Math.Max(0f, elapsedSeconds);
        if (nextTimeSeconds >= _previewDurationSeconds)
        {
            if (_isPreviewLooping)
            {
                nextTimeSeconds %= _previewDurationSeconds;
            }
            else
            {
                nextTimeSeconds = _previewDurationSeconds;
                SetPreviewPlaying(false);
            }
        }

        ApplyPreviewTime(nextTimeSeconds);
    }

    private void SetPreviewPlaying(bool isPlaying)
    {
        _isPreviewPlaying = isPlaying;
        SyncTimelinePlaybackController();
        ApplyPreviewPlaybackState();
        RefreshTimelineControls();
    }

    private void SyncTimelinePlaybackController()
    {
        if (_timelinePlaybackController == null)
        {
            return;
        }

        if (_isPreviewPlaying)
        {
            _timelinePlaybackController.Play();
        }
        else
        {
            _timelinePlaybackController.Pause();
        }
    }

    private MGElement CreateTimelinePanel()
    {
        var stack = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
            Margin = new Thickness(8, 6, 8, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var playbackRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        _timelinePlayButton = CreateTimelinePlaybackButton("Play", PlayPreview);
        _timelinePauseButton = CreateTimelinePlaybackButton("Pause", PausePreview);
        _timelineStopButton = CreateTimelinePlaybackButton("Stop", StopPreview);
        playbackRow.TryAddChild(_timelinePlayButton);
        playbackRow.TryAddChild(_timelinePauseButton);
        playbackRow.TryAddChild(_timelineStopButton);

        // Largeur fixe : le texte du temps change a chaque frame, il ne doit pas decaler ce qui suit.
        _timelineText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = false,
            ScaleDimensionsWithResponsive = false,
        };
        _timelineZoomText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };
        playbackRow.TryAddChild(_timelineText);
        playbackRow.TryAddChild(_timelineZoomText);
        stack.TryAddChild(playbackRow);

        _timelineControl = new Animation2dTimelineControl(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinimumPixelsPerSecond = TimelineBasePixelsPerSecond * TimelineMinimumZoomFactor,
            MaximumPixelsPerSecond = TimelineBasePixelsPerSecond * TimelineMaximumZoomFactor,
        };
        _timelineControl.EditPolicy = new Animation2dTimelineEditPolicy();
        // Snapping reste desactive par defaut pour conserver le comportement time-based actuel.
        _timelineControl.SnapSettings.IsEnabled = false;
        // La preview avance dans Update() de ce panneau ; le controleur expose seek/etat de lecture.
        _timelinePlaybackController = new Animation2dTimelinePlaybackController(() => _previewTimeSeconds, SeekPreviewTime);
        SyncTimelinePlaybackController();
        _timelineControl.PlaybackController = _timelinePlaybackController;
        _timelineControl.ItemSelected += SelectEvent;
        _timelineControl.TrackSelected += SelectLane;
        _timelineControl.TrackLabelEdited += OnTimelineLaneLabelEdited;
        _timelineControl.TrackPropertyInsertRequested += OnTimelineTrackPropertyInsertRequested;
        _timelineControl.TrackRequested += OnTimelineTrackRequested;
        _timelineControl.TrackDeleted += OnTimelineTrackDeleted;
        _timelineControl.ItemCopied += OnTimelineEventCopied;
        _timelineControl.ItemPasted += OnTimelineEventPasted;
        _timelineControl.PersistedItemInsertRequested += OnTimelinePersistedEventInsertRequested;
        _timelineControl.ScrubRequested += SeekPreviewTime;
        _timelineControl.PixelsPerSecondChanged += OnTimelinePixelsPerSecondChanged;
        _timelineControl.ItemTimeEdited += OnTimelineEventTimeEdited;
        _timelineControl.ItemDuplicated += OnTimelineEventDuplicated;
        _timelineControl.ItemDeleted += OnTimelineEventDeleted;
        _timelineControl.TrackInsertRequested += OnTimelineLaneInsertRequested;

        var surface = new MGBorder(
            _window,
            new Thickness(1),
            new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PreviewSurfaceBorder)))
        {
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(EditorThemePalette.PreviewSurfaceBackground)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        surface.SetContent(_timelineControl);
        stack.TryAddChild(surface);

        var panel = new MGBorder(
            _window,
            new Thickness(1),
            new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PreviewSurfaceBorder)))
        {
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(EditorThemePalette.ContentBackground)),
            Margin = new Thickness(4, 0, 4, 4),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        panel.SetContent(stack);
        RefreshTimelineControls();
        RefreshTimelineData();
        return panel;
    }

    private void RebuildPreviewState()
    {
        _previewDurationSeconds = 0f;
        _isPreviewLooping = false;
        ReleaseSpriteDataHandles();
        _spriteIdsToResolve.Clear();

        if (_animationData == null)
        {
            ClearTimelineDisplayLanes();
            ClearTimelineDisplayEvents();
            _selectedLaneIndex = -1;
            _selectedEventIndex = -1;
            _previewTimeSeconds = 0f;
            _previewWorldDriver?.Clear();
            _previewViewportPanel?.SetWorldOverride(null);
            _previewEntity = null;
            _previewSpriteComponent = null;
            RefreshTimelineText();
            RefreshTimelineControls();
            RefreshTimelineData();
            return;
        }

        RebuildTimelineDisplayLanes();
        RebuildTimelineDisplayEvents();
        ClampSelectedLaneIndex();
        ClampSelectedEventIndex();

        if (_previewWorldDriver == null)
        {
            RefreshTimelineText();
            RefreshTimelineControls();
            RefreshTimelineData();
            return;
        }

        var composition = Animation2dCompositionAdapter.Create(_animationData);
        _previewDurationSeconds = composition.DurationSeconds;
        _isPreviewLooping = composition.IsLooping;

        var unresolvedSpriteCount = 0;
        Animation2dSpriteReferenceCollector.Collect(_animationData, _spriteIdsToResolve);
        for (var index = 0; index < _spriteIdsToResolve.Count; index++)
        {
            try
            {
                ResolveSprite(_spriteIdsToResolve[index]);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or ArgumentException)
            {
                unresolvedSpriteCount++;
                Logs.WriteException(exception);
            }
        }

        var boundsSampler = new Animation2dCompositionSampler(composition);
        boundsSampler.Reset();
        var previewPosition = Vector3.Zero;
        if (Animation2dBoundsCalculator.TryCalculateLocalBounds(boundsSampler.RuntimeState, _spriteDataById, out var bounds))
        {
            var center = (bounds.Min + bounds.Max) * 0.5f;
            previewPosition = new Vector3(-center.X, -center.Y, 0f);
        }

        RebuildPreviewWorld(previewPosition);
        _previewTimeSeconds = Math.Clamp(_previewTimeSeconds, 0f, Math.Max(0f, _previewDurationSeconds));
        ApplyPreviewPlaybackState();
        SeekPreviewTime(_previewTimeSeconds);
        if (unresolvedSpriteCount > 0)
        {
            SetStatus($"Animation2D preview has {unresolvedSpriteCount.ToString(CultureInfo.InvariantCulture)} unresolved sprite reference(s).");
        }

        RefreshTimelineText();
        RefreshTimelineControls();
        RefreshTimelineData();
    }

    private void RebuildPreviewWorld(Vector3 previewPosition)
    {
        _previewEntity = null;
        _previewSpriteComponent = null;

        if (_animationData == null)
        {
            _previewWorldDriver.Clear();
            _previewViewportPanel?.SetWorldOverride(null);
            return;
        }

        var animationData = _animationData;
        _previewWorldDriver.Rebuild(world =>
        {
            var entity = new Entity
            {
                Name = string.IsNullOrWhiteSpace(animationData.Name) ? "Animation2D Preview" : animationData.Name,
            };

            var spriteComponent = new AnimatedSpriteComponent
            {
                CreatePhysicsForEachFrame = false,
                Position = previewPosition,
            };

            entity.RootComponent = spriteComponent;
            world.AddEntity(entity);

            _previewEntity = entity;
            _previewSpriteComponent = spriteComponent;
        });

        if (_previewSpriteComponent != null)
        {
            _previewSpriteComponent.AddAnimation(new Animation2d(animationData));
            if (_previewSpriteComponent.Animations.Count > 0)
            {
                _previewSpriteComponent.SetCurrentAnimation(0, true);
            }

            _previewSpriteComponent.IsPlaybackPaused = !_isPreviewPlaying;
        }

        _previewWorldDriver.RefreshNow();
        if (_previewViewportPanel != null)
        {
            _previewViewportPanel.SetWorldOverride(_previewWorldDriver.World);
            _previewViewportPanel.FocusEntity(_previewEntity);
        }
    }

    private void ResolveSprite(Guid spriteId)
    {
        if (spriteId == Guid.Empty || _spriteDataById.ContainsKey(spriteId))
        {
            return;
        }

        var handle = _editorRuntime.AssetContentManager.Acquire<SpriteData>(spriteId);
        _spriteDataHandleById[spriteId] = handle;
        _spriteDataById.Add(spriteId, handle.Asset);
    }

    private void RefreshTimelineText()
    {
        if (_timelineText == null)
        {
            return;
        }

        ApplyTimelineTimeTextWidth();

        if (_animationData == null)
        {
            _timelineText.Text = $"{FormatTimelineSeconds(0f)}/{FormatTimelineSeconds(0f)}";
            if (_timelineZoomText != null)
            {
                _timelineZoomText.Text = "No animation loaded.";
            }

            return;
        }

        _timelineText.Text = $"{FormatTimelineSeconds(_previewTimeSeconds)}/{FormatTimelineSeconds(_previewDurationSeconds)}";
        if (_timelineZoomText != null)
        {
            _timelineZoomText.Text = $"Zoom:{FormatZoomPercentage(_timelineZoomFactor)}";
        }
    }

    /// <summary>Reserve une largeur fixe pour l'affichage du temps afin que le reste de la barre ne
    /// bouge pas a chaque frame. La mesure est faite une seule fois, des que la police est resolue.</summary>
    private void ApplyTimelineTimeTextWidth()
    {
        if (_timelineText == null || _isTimelineTimeTextWidthApplied)
        {
            return;
        }

        Vector2 textSize = _timelineText.MeasureText(TimelineTimeTextTemplate, false, false);
        if (textSize.X <= 0f)
        {
            return;
        }

        int width = (int)MathF.Ceiling(textSize.X);
        _timelineText.MinWidth = width;
        _timelineText.PreferredWidth = width;
        _isTimelineTimeTextWidthApplied = true;
    }

    private bool IsTimelinePresentationAttached()
    {
        MGElement current = _timelineRoot;
        while (current != null && current.Parent != null)
        {
            current = current.Parent;
        }

        return current is MGWindow;
    }

    private void RefreshTimelineData()
    {
        if (_timelineControl == null)
        {
            return;
        }

        _timelineControl.IsEnabled = _animationData != null;
        _timelineControl.PixelsPerSecond = TimelineBasePixelsPerSecond * _timelineZoomFactor;
        if (_animationData == null)
        {
            _timelineControl.SetTimelineData(null, null, _previewDurationSeconds);
        }
        else
        {
            var laneData = new List<Animation2dTimelineTrackData>(_timelineDisplayLanes.Count);
            var eventData = new List<Animation2dTimelineItemData>(_timelineDisplayEvents.Count);

            for (var laneIndex = 0; laneIndex < _timelineDisplayLanes.Count; laneIndex++)
            {
                TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
                laneData.Add(new Animation2dTimelineTrackData(
                    lane.Label,
                    lane.IsEditable,
                    AllowsPropertyInsert: lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes,
                    AllowsCustomEventInsert: true,
                    AllowsTrackInsert: true,
                    AllowsTrackDelete: lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes,
                    DeletableTrackProperties: lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
                        ? GetTrackPropertiesForLane(lane.TargetPartId)
                        : null));
            }

            for (var index = 0; index < _timelineDisplayEvents.Count; index++)
            {
                TimelineDisplayEventItem item = _timelineDisplayEvents[index];
                eventData.Add(new Animation2dTimelineItemData(item.LaneIndex, item.Event.TimeSeconds, item.Event.EventName, item.ValueText, true, BuildTimelineToolTipText(item)));
            }

            _timelineControl.SetTimelineData(laneData, eventData, _previewDurationSeconds);
        }

        _timelineControl.SetPlaybackState(_previewTimeSeconds, _selectedEventIndex, _selectedLaneIndex);
    }

    private void RefreshTimelinePlaybackState()
    {
        if (_timelineControl == null)
        {
            return;
        }

        _timelineControl.SetPlaybackState(_previewTimeSeconds, _selectedEventIndex, _selectedLaneIndex);
        if (_isPreviewPlaying)
        {
            _timelineControl.EnsureTimeVisible(_previewTimeSeconds);
        }
    }

    private void SelectEvent(int eventIndex)
    {
        if (_animationData == null)
        {
            return;
        }

        if (eventIndex < 0)
        {
            if (_selectedEventIndex < 0)
            {
                return;
            }

            _selectedEventIndex = -1;
            SetStatus(_selectedLaneIndex >= 0 && _selectedLaneIndex < _timelineDisplayLanes.Count
                ? $"Lane {EscapeMarkup(_timelineDisplayLanes[_selectedLaneIndex].Label)} selected."
                : "Timeline selection cleared.");
            RefreshTimelineText();
            RefreshTimelinePlaybackState();
            RefreshInspector();
            return;
        }

        if (eventIndex >= _timelineDisplayEvents.Count)
        {
            return;
        }

        if (_selectedEventIndex == eventIndex)
        {
            return;
        }

        _selectedEventIndex = eventIndex;
        _selectedLaneIndex = _timelineDisplayEvents[eventIndex].LaneIndex;
        SetStatus($"Selected {DescribeEvent(_timelineDisplayEvents[eventIndex].Event)}.");
        RefreshTimelineText();
        RefreshTimelinePlaybackState();
        RefreshInspector();
    }

    private void SelectLane(int laneIndex)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return;
        }

        if (_selectedLaneIndex == laneIndex && _selectedEventIndex < 0)
        {
            return;
        }

        _selectedLaneIndex = laneIndex;
        if (_selectedEventIndex >= 0 && _timelineDisplayEvents[_selectedEventIndex].LaneIndex != laneIndex)
        {
            _selectedEventIndex = -1;
        }

        SetStatus($"Selected lane {EscapeMarkup(_timelineDisplayLanes[laneIndex].Label)}.");
        RefreshTimelineText();
        RefreshTimelinePlaybackState();
        RefreshInspector();
    }

    private void ClampSelectedLaneIndex()
    {
        if (_animationData == null || _timelineDisplayLanes.Count == 0)
        {
            _selectedLaneIndex = -1;
            return;
        }

        if (_selectedLaneIndex < 0 || _selectedLaneIndex >= _timelineDisplayLanes.Count)
        {
            _selectedLaneIndex = 0;
        }
    }

    private void ClampSelectedEventIndex()
    {
        if (_animationData == null || _timelineDisplayEvents.Count == 0)
        {
            _selectedEventIndex = -1;
            return;
        }

        if (_selectedEventIndex < 0 || _selectedEventIndex >= _timelineDisplayEvents.Count)
        {
            _selectedEventIndex = -1;
        }
    }

    private bool TryGetSelectedLane(out TimelineDisplayLane lane)
    {
        if (_animationData == null || _selectedLaneIndex < 0 || _selectedLaneIndex >= _timelineDisplayLanes.Count)
        {
            lane = null;
            return false;
        }

        lane = _timelineDisplayLanes[_selectedLaneIndex];
        return true;
    }

    private bool TryGetLanePart(TimelineDisplayLane lane, out int partIndex, out Animation2dPartData part)
    {
        partIndex = -1;
        part = null;
        if (_animationData == null || lane == null || string.IsNullOrWhiteSpace(lane.TargetPartId))
        {
            return false;
        }

        for (var index = 0; index < _animationData.Parts.Count; index++)
        {
            Animation2dPartData candidate = _animationData.Parts[index];
            if (!string.Equals(candidate.Id, lane.TargetPartId, StringComparison.Ordinal))
            {
                continue;
            }

            partIndex = index;
            part = candidate;
            return true;
        }

        return false;
    }

    private string ResolveSelectedLaneTargetPartId()
    {
        if (TryGetSelectedLane(out TimelineDisplayLane lane)
            && lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
            && !string.IsNullOrWhiteSpace(lane.TargetPartId))
        {
            return lane.TargetPartId;
        }

        if (_animationData != null && _animationData.Parts.Count == 1)
        {
            return _animationData.Parts[0].Id;
        }

        return string.Empty;
    }

    private bool TryGetSelectedEvent(out TimelineDisplayEventItem animationEvent)
    {
        if (_animationData == null || _selectedEventIndex < 0 || _selectedEventIndex >= _timelineDisplayEvents.Count)
        {
            animationEvent = null;
            return false;
        }

        animationEvent = _timelineDisplayEvents[_selectedEventIndex];
        return true;
    }

    private void RebuildTimelineDisplayEvents()
    {
        ClearTimelineDisplayEvents();
        if (_animationData == null)
        {
            return;
        }

        var laneIndexByTargetPartId = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var laneIndex = 0; laneIndex < _timelineDisplayLanes.Count; laneIndex++)
        {
            TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
            if (lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes && !string.IsNullOrWhiteSpace(lane.TargetPartId))
            {
                laneIndexByTargetPartId[lane.TargetPartId] = laneIndex;
            }
        }

        for (var trackIndex = 0; trackIndex < _animationData.Tracks.Count; trackIndex++)
        {
            Animation2dTrackData track = _animationData.Tracks[trackIndex];
            if (!laneIndexByTargetPartId.TryGetValue(track.TargetPartId, out int laneIndex))
            {
                continue;
            }

            string laneLabel = _timelineDisplayLanes[laneIndex].Label;
            string trackItemLabel = GetTimelineTrackEventLabel(track.Property);

            switch (track.Property)
            {
                case Animation2dTrackProperty.Sprite:
                    for (var keyframeIndex = 0; keyframeIndex < track.SpriteKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dGuidKeyframeData keyframe = track.SpriteKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, keyframe.Value, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                            valueText: keyframe.Value.ToString("D")));
                    }
                    break;

                case Animation2dTrackProperty.Position:
                    for (var keyframeIndex = 0; keyframeIndex < track.PositionKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dVector2KeyframeData keyframe = track.PositionKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, Guid.Empty, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                            valueText: FormatVector2(keyframe.Value),
                            vector2Value: keyframe.Value));
                    }
                    break;

                case Animation2dTrackProperty.Visible:
                    for (var keyframeIndex = 0; keyframeIndex < track.VisibleKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dBoolKeyframeData keyframe = track.VisibleKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, Guid.Empty, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                            valueText: keyframe.Value.ToString(CultureInfo.InvariantCulture),
                            boolValue: keyframe.Value));
                    }
                    break;

                case Animation2dTrackProperty.DrawOrder:
                    for (var keyframeIndex = 0; keyframeIndex < track.DrawOrderKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dIntKeyframeData keyframe = track.DrawOrderKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, Guid.Empty, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                            valueText: keyframe.Value.ToString(CultureInfo.InvariantCulture),
                            intValue: keyframe.Value));
                    }
                    break;

                case Animation2dTrackProperty.FlipX:
                case Animation2dTrackProperty.FlipY:
                    for (var keyframeIndex = 0; keyframeIndex < track.FlipKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dBoolKeyframeData keyframe = track.FlipKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, Guid.Empty, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                            valueText: keyframe.Value.ToString(CultureInfo.InvariantCulture),
                            boolValue: keyframe.Value));
                    }
                    break;

                case Animation2dTrackProperty.Rotation:
                    for (var keyframeIndex = 0; keyframeIndex < track.RotationKeyframes.Count; keyframeIndex++)
                    {
                        Animation2dFloatKeyframeData keyframe = track.RotationKeyframes[keyframeIndex];
                        _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                            new AnimationEventAsset(keyframe.TimeSeconds, trackItemLabel, Guid.Empty, track.TargetPartId),
                            TimelineDisplayEventSourceKind.TrackKeyframe,
                            laneIndex,
                            laneLabel,
                            track.Property,
                            trackIndex,
                            keyframeIndex,
                                valueText: FormatFloat(keyframe.Value),
                                floatValue: keyframe.Value));
                    }
                    break;
            }
        }

        int eventsLaneIndex = FindPersistedEventsLaneIndex();
        if (_animationData.Events.Count > 0)
        {
            for (var index = 0; index < _animationData.Events.Count; index++)
            {
                AnimationEventAsset animationEvent = _animationData.Events[index];
                int laneIndex;
                if (string.IsNullOrWhiteSpace(animationEvent.TargetPartId))
                {
                    if (eventsLaneIndex < 0)
                    {
                        continue;
                    }

                    laneIndex = eventsLaneIndex;
                }
                else if (!laneIndexByTargetPartId.TryGetValue(animationEvent.TargetPartId, out laneIndex))
                {
                    continue;
                }

                _timelineDisplayEvents.Add(new TimelineDisplayEventItem(
                    animationEvent,
                    TimelineDisplayEventSourceKind.PersistedEvent,
                    laneIndex,
                    _timelineDisplayLanes[laneIndex].Label,
                    eventIndex: index));
            }
        }
    }

    private void ClearTimelineDisplayEvents()
    {
        _timelineDisplayEvents.Clear();
    }

    private void RebuildTimelineDisplayLanes()
    {
        ClearTimelineDisplayLanes();
        if (_animationData == null)
        {
            return;
        }

        var seenTargetPartIds = new HashSet<string>(StringComparer.Ordinal);
        for (var partIndex = 0; partIndex < _animationData.Parts.Count; partIndex++)
        {
            Animation2dPartData part = _animationData.Parts[partIndex];
            if (string.IsNullOrWhiteSpace(part.Id) || !seenTargetPartIds.Add(part.Id))
            {
                continue;
            }

            _timelineDisplayLanes.Add(new TimelineDisplayLane(GetTimelineLaneLabel(part.Id, _timelineDisplayLanes.Count, -1), TimelineDisplayLaneSourceKind.TrackKeyframes, part.Id, part.Id, isEditable: true));
        }

        for (var trackIndex = 0; trackIndex < _animationData.Tracks.Count; trackIndex++)
        {
            Animation2dTrackData track = _animationData.Tracks[trackIndex];
            if (string.IsNullOrWhiteSpace(track.TargetPartId) || !seenTargetPartIds.Add(track.TargetPartId))
            {
                continue;
            }

            _timelineDisplayLanes.Add(new TimelineDisplayLane(GetTimelineLaneLabel(track.TargetPartId, _timelineDisplayLanes.Count, trackIndex), TimelineDisplayLaneSourceKind.TrackKeyframes, track.TargetPartId, track.TargetPartId, isEditable: true));
        }

        var hasLegacyGlobalEvents = false;
        for (var index = 0; index < _animationData.Events.Count; index++)
        {
            string targetPartId = _animationData.Events[index].TargetPartId;
            if (string.IsNullOrWhiteSpace(targetPartId))
            {
                hasLegacyGlobalEvents = true;
                continue;
            }

            if (!seenTargetPartIds.Add(targetPartId))
            {
                continue;
            }

            _timelineDisplayLanes.Add(new TimelineDisplayLane(GetTimelineLaneLabel(targetPartId, _timelineDisplayLanes.Count, -1), TimelineDisplayLaneSourceKind.TrackKeyframes, targetPartId, targetPartId, isEditable: true));
        }

        if (hasLegacyGlobalEvents)
        {
            _timelineDisplayLanes.Add(new TimelineDisplayLane(_animationData.GetEventTrackName(), TimelineDisplayLaneSourceKind.PersistedEvents, isEditable: true));
        }
    }

    private void ClearTimelineDisplayLanes()
    {
        _timelineDisplayLanes.Clear();
    }

    private void OnTimelineEventTimeEdited(int eventIndex, float timeSeconds)
    {
        if (TryGetTimelineDisplayEvent(eventIndex, out var timelineEvent) && timelineEvent != null)
        {
            ApplySelectedEventTime(timelineEvent, timeSeconds);
        }
    }

    private void OnTimelineEventDuplicated(int eventIndex, float timeSeconds)
    {
        if (TryGetTimelineDisplayEvent(eventIndex, out var timelineEvent) && timelineEvent != null)
        {
            ExecuteHistoryMutation("Duplicate timeline item", () => DuplicateTimelineDisplayEvent(timelineEvent, timeSeconds));
        }
    }

    private void OnTimelineEventDeleted(int eventIndex)
    {
        if (TryGetTimelineDisplayEvent(eventIndex, out var timelineEvent) && timelineEvent != null)
        {
            ExecuteHistoryMutation("Delete timeline item", () => DeleteTimelineDisplayEvent(timelineEvent));
        }
    }

    private void OnTimelineLaneInsertRequested(int laneIndex, float timeSeconds)
    {
        ExecuteHistoryMutation("Insert timeline item", () => InsertTimelineItem(laneIndex, timeSeconds));
    }

    private void OnTimelineLaneLabelEdited(int laneIndex, string label)
    {
        ExecuteHistoryMutation("Rename track", () => OnTimelineLaneLabelEditedCore(laneIndex, label));
    }

    private void OnTimelineLaneLabelEditedCore(int laneIndex, string label)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return;
        }

        TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
        if (lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes)
        {
            if (!TryGetLanePart(lane, out _, out Animation2dPartData part))
            {
                return;
            }

            string normalizedName = label.Trim();
            if (string.Equals(part.Name, normalizedName, StringComparison.Ordinal))
            {
                return;
            }

            part.Name = normalizedName;
            SetDirty(true);
            SetStatus(string.IsNullOrWhiteSpace(normalizedName)
                ? "Reset track name to default."
                : $"Renamed track to {EscapeMarkup(normalizedName)}.");
            RebuildPreviewState();
            RefreshInspector();
            return;
        }

        if (lane.SourceKind == TimelineDisplayLaneSourceKind.PersistedEvents)
        {
            string normalizedName = string.IsNullOrWhiteSpace(label)
                ? _animationData.GetDefaultLegacyEventTrackName()
                : label.Trim();
            if (string.Equals(_animationData.EventTrackName, normalizedName, StringComparison.Ordinal))
            {
                return;
            }

            _animationData.EventTrackName = normalizedName;
            SetDirty(true);
            SetStatus($"Renamed track to {EscapeMarkup(normalizedName)}.");
            RefreshInspector();
        }
    }

    private void OnTimelineTrackPropertyInsertRequested(Animation2dTrackProperty property, int contextLaneIndex, float timeSeconds)
    {
        ExecuteHistoryMutation("Add track keyframe", () => OnTimelineTrackPropertyInsertRequestedCore(property, contextLaneIndex, timeSeconds));
    }

    private void OnTimelineTrackPropertyInsertRequestedCore(Animation2dTrackProperty property, int contextLaneIndex, float timeSeconds)
    {
        if (_animationData == null)
        {
            return;
        }

        if (!TryResolveInsertionTargetPartId(contextLaneIndex, out string targetPartId))
        {
            SetStatus("Select a track lane to choose the target part for the new keyframe.");
            return;
        }

        int trackIndex = FindTrackIndex(targetPartId, property);
        if (trackIndex < 0)
        {
            trackIndex = _animationData.Tracks.Count;
            _animationData.Tracks.Add(new Animation2dTrackData
            {
                LaneId = targetPartId,
                Name = GetDefaultTrackName(trackIndex),
                TargetPartId = targetPartId,
                Property = property,
                Interpolation = Animation2dInterpolationMode.Step,
            });
        }

        InsertTrackKeyframe(new TimelineDisplayLane(GetTimelineLaneLabel(targetPartId, FindTimelineDisplayLaneIndexByTargetPartId(targetPartId), trackIndex), TimelineDisplayLaneSourceKind.TrackKeyframes, targetPartId, targetPartId, isEditable: false), timeSeconds, property);
    }

    private void OnTimelinePersistedEventInsertRequested(int laneIndex, float timeSeconds)
    {
        ExecuteHistoryMutation("Add custom event", () => InsertPersistedEvent(laneIndex, timeSeconds));
    }

    private void OnTimelineTrackRequested(int contextLaneIndex)
    {
        ExecuteHistoryMutation("Add track", () => CreateTrack(contextLaneIndex));
    }

    private void OnTimelineTrackDeleted(int laneIndex)
    {
        ExecuteHistoryMutation("Delete track", () => DeleteTrack(laneIndex));
    }

    private void OnTimelineEventCopied(int eventIndex)
    {
        if (!TryGetTimelineDisplayEvent(eventIndex, out TimelineDisplayEventItem timelineEvent))
        {
            return;
        }

        _copiedTimelineItem = CreateClipboardItem(timelineEvent);
        SetStatus($"Copied {EscapeMarkup(GetSelectedEventTitle(timelineEvent))}.");
    }

    private void OnTimelineEventPasted(int sourceEventIndex, int laneIndex, float timeSeconds)
    {
        ExecuteHistoryMutation("Paste timeline item", () => OnTimelineEventPastedCore(sourceEventIndex, laneIndex, timeSeconds));
    }

    private void OnTimelineEventPastedCore(int sourceEventIndex, int laneIndex, float timeSeconds)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return;
        }

        if (_copiedTimelineItem == null && TryGetTimelineDisplayEvent(sourceEventIndex, out TimelineDisplayEventItem sourceEvent))
        {
            _copiedTimelineItem = CreateClipboardItem(sourceEvent);
        }

        if (_copiedTimelineItem == null)
        {
            SetStatus("Copy a timeline item before pasting.");
            return;
        }

        TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
        switch (_copiedTimelineItem.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                if (lane.SourceKind != TimelineDisplayLaneSourceKind.TrackKeyframes
                    && lane.SourceKind != TimelineDisplayLaneSourceKind.PersistedEvents)
                {
                    SetStatus("Custom events can only be pasted on a track lane.");
                    return;
                }

                var pastedEvent = new AnimationEventAsset(timeSeconds, _copiedTimelineItem.EventName, _copiedTimelineItem.SpriteAssetId, ResolvePersistedEventTargetPartId(laneIndex))
                {
                    Sound = _copiedTimelineItem.Sound,
                };
                if (ContainsPersistedEvent(pastedEvent))
                {
                    SetStatus("An identical event already exists at this time.");
                    return;
                }

                _animationData.Events.Add(pastedEvent);
                SortAnimationEvents(_animationData.Events);
                FinalizeTimelineMutation("Pasted event.", new TimelineDisplayEventLocator(
                    TimelineDisplayEventSourceKind.PersistedEvent,
                    null,
                    -1,
                    pastedEvent.TargetPartId,
                    pastedEvent.EventName,
                    pastedEvent.SpriteAssetId,
                    pastedEvent.TimeSeconds,
                    Vector2.Zero,
                    false,
                    0,
                    0f), laneIndex, true);
                return;

            case TimelineDisplayEventSourceKind.TrackKeyframe:
                if (lane.SourceKind != TimelineDisplayLaneSourceKind.TrackKeyframes
                    || string.IsNullOrWhiteSpace(lane.TargetPartId)
                    || !_copiedTimelineItem.TrackProperty.HasValue)
                {
                    SetStatus("Track keyframes can only be pasted on a track lane.");
                    return;
                }

                int targetTrackIndex = FindTrackIndex(lane.TargetPartId, _copiedTimelineItem.TrackProperty.Value);
                if (targetTrackIndex < 0)
                {
                    targetTrackIndex = _animationData.Tracks.Count;
                    _animationData.Tracks.Add(new Animation2dTrackData
                    {
                        LaneId = lane.TargetPartId,
                        Name = GetDefaultTrackName(targetTrackIndex),
                        TargetPartId = lane.TargetPartId,
                        Property = _copiedTimelineItem.TrackProperty.Value,
                        Interpolation = Animation2dInterpolationMode.Step,
                    });
                }

                switch (_copiedTimelineItem.TrackProperty.Value)
                {
                    case Animation2dTrackProperty.Sprite:
                        UpsertSpriteTrackKeyframe(targetTrackIndex, timeSeconds, _copiedTimelineItem.SpriteAssetId, _copiedTimelineItem.TrackProperty.Value, laneIndex, false);
                        return;

                    case Animation2dTrackProperty.Position:
                        UpsertPositionTrackKeyframe(targetTrackIndex, timeSeconds, _copiedTimelineItem.Vector2Value, _copiedTimelineItem.TrackProperty.Value, laneIndex, false);
                        return;

                    case Animation2dTrackProperty.Visible:
                    case Animation2dTrackProperty.FlipX:
                    case Animation2dTrackProperty.FlipY:
                        UpsertBoolTrackKeyframe(targetTrackIndex, timeSeconds, _copiedTimelineItem.BoolValue, _copiedTimelineItem.TrackProperty.Value, laneIndex, false);
                        return;

                    case Animation2dTrackProperty.DrawOrder:
                        UpsertDrawOrderTrackKeyframe(targetTrackIndex, timeSeconds, _copiedTimelineItem.IntValue, _copiedTimelineItem.TrackProperty.Value, laneIndex, false);
                        return;

                    case Animation2dTrackProperty.Rotation:
                        UpsertRotationTrackKeyframe(targetTrackIndex, timeSeconds, _copiedTimelineItem.FloatValue, _copiedTimelineItem.TrackProperty.Value, laneIndex, false);
                        return;
                }

                break;
        }
    }

    private static TimelineClipboardItem CreateClipboardItem(TimelineDisplayEventItem timelineEvent)
    {
        return new TimelineClipboardItem
        {
            SourceKind = timelineEvent.SourceKind,
            TrackProperty = timelineEvent.TrackProperty,
            EventName = timelineEvent.Event.EventName,
            SpriteAssetId = timelineEvent.Event.SpriteAssetId,
            Sound = timelineEvent.Event.Sound,
            Vector2Value = timelineEvent.Vector2Value,
            BoolValue = timelineEvent.BoolValue,
            IntValue = timelineEvent.IntValue,
            FloatValue = timelineEvent.FloatValue,
        };
    }

    private bool TryGetTimelineDisplayEvent(int eventIndex, out TimelineDisplayEventItem timelineEvent)
    {
        if (_animationData == null || eventIndex < 0 || eventIndex >= _timelineDisplayEvents.Count)
        {
            timelineEvent = null;
            return false;
        }

        timelineEvent = _timelineDisplayEvents[eventIndex];
        return true;
    }

    private void InsertTimelineItem(int laneIndex, float timeSeconds)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return;
        }

        TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
        switch (lane.SourceKind)
        {
            case TimelineDisplayLaneSourceKind.PersistedEvents:
                InsertPersistedEvent(laneIndex, timeSeconds);
                break;

            case TimelineDisplayLaneSourceKind.TrackKeyframes:
                InsertTrackKeyframe(lane, timeSeconds);
                break;
        }
    }

    private void CreateTrack(int contextLaneIndex)
    {
        if (_animationData == null)
        {
            return;
        }

        string previousDefaultEventTrackName = _animationData.GetDefaultLegacyEventTrackName();
        string targetPartId = CreateUniqueTrackPartId();
        string trackName = GetDefaultTrackName(_animationData.Parts.Count);
        _animationData.Parts.Add(new Animation2dPartData
        {
            Id = targetPartId,
            Name = trackName,
            DefaultVisible = true,
        });

        UpdateDefaultLegacyEventTrackName(previousDefaultEventTrackName);
        SetDirty(true);
        SetStatus($"Added track {EscapeMarkup(trackName)}.");
        RebuildPreviewState();
        _selectedLaneIndex = FindTimelineDisplayLaneIndexByTargetPartId(targetPartId);
        _selectedEventIndex = -1;
        RefreshInspector();
    }

    private void DeleteTrack(int laneIndex)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return;
        }

        TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
        if (lane.SourceKind != TimelineDisplayLaneSourceKind.TrackKeyframes || string.IsNullOrWhiteSpace(lane.TargetPartId))
        {
            return;
        }

        int oldTrackCount = _animationData.Tracks.Count;
        string previousDefaultEventTrackName = _animationData.GetDefaultLegacyEventTrackName();
        string targetPartId = lane.TargetPartId;
        bool removedAnything = false;

        for (var index = _animationData.Tracks.Count - 1; index >= 0; index--)
        {
            if (!string.Equals(_animationData.Tracks[index].TargetPartId, targetPartId, StringComparison.Ordinal))
            {
                continue;
            }

            _animationData.Tracks.RemoveAt(index);
            removedAnything = true;
        }

        for (var index = _animationData.Events.Count - 1; index >= 0; index--)
        {
            if (!string.Equals(_animationData.Events[index].TargetPartId, targetPartId, StringComparison.Ordinal))
            {
                continue;
            }

            _animationData.Events.RemoveAt(index);
            removedAnything = true;
        }

        for (var index = _animationData.Parts.Count - 1; index >= 0; index--)
        {
            if (!string.Equals(_animationData.Parts[index].Id, targetPartId, StringComparison.Ordinal))
            {
                continue;
            }

            _animationData.Parts.RemoveAt(index);
            removedAnything = true;
            break;
        }

        if (!removedAnything)
        {
            return;
        }

        NormalizeTrackNamesAfterStructureChange(oldTrackCount, previousDefaultEventTrackName);
        SetDirty(true);
        SetStatus($"Deleted track {EscapeMarkup(lane.Label)}.");
        RebuildPreviewState();
        _selectedLaneIndex = Math.Clamp(laneIndex - 1, 0, Math.Max(0, _timelineDisplayLanes.Count - 1));
        _selectedEventIndex = -1;
        RefreshInspector();
    }

    private void InsertPersistedEvent(int laneIndex, float timeSeconds)
    {
        if (_animationData == null)
        {
            return;
        }

        var newEvent = new AnimationEventAsset(timeSeconds, "NewEvent", Guid.Empty, ResolvePersistedEventTargetPartId(laneIndex));
        if (ContainsPersistedEvent(newEvent))
        {
            SetStatus("An identical event already exists at this time.");
            return;
        }

        _animationData.Events.Add(newEvent);
        SortAnimationEvents(_animationData.Events);
        FinalizeTimelineMutation("Added event.", new TimelineDisplayEventLocator(
            TimelineDisplayEventSourceKind.PersistedEvent,
            null,
            -1,
            newEvent.TargetPartId,
            newEvent.EventName,
            newEvent.SpriteAssetId,
            newEvent.TimeSeconds,
            Vector2.Zero,
            false,
            0,
            0f), laneIndex, true);
    }

    private void InsertTrackKeyframe(TimelineDisplayLane lane, float timeSeconds, Animation2dTrackProperty? forcedProperty = null)
    {
        if (_animationData == null || string.IsNullOrWhiteSpace(lane.TargetPartId))
        {
            return;
        }

        Animation2dTrackProperty property = forcedProperty ?? ResolvePreferredTrackPropertyForLane(lane);
        int trackIndex = FindTrackIndex(lane.TargetPartId, property);
        if (trackIndex < 0)
        {
            trackIndex = _animationData.Tracks.Count;
            _animationData.Tracks.Add(new Animation2dTrackData
            {
                LaneId = lane.TargetPartId,
                Name = GetDefaultTrackName(trackIndex),
                TargetPartId = lane.TargetPartId,
                Property = property,
                Interpolation = Animation2dInterpolationMode.Step,
            });
        }

        if (!TrySampleTrackPartState(trackIndex, timeSeconds, out var partState))
        {
            return;
        }

        int laneIndex = FindTimelineDisplayLaneIndexByTargetPartId(lane.TargetPartId);
        switch (property)
        {
            case Animation2dTrackProperty.Sprite:
                UpsertSpriteTrackKeyframe(trackIndex, timeSeconds, partState.SpriteId, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.Position:
                UpsertPositionTrackKeyframe(trackIndex, timeSeconds, partState.Position, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.Visible:
                UpsertBoolTrackKeyframe(trackIndex, timeSeconds, partState.Visible, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.DrawOrder:
                UpsertDrawOrderTrackKeyframe(trackIndex, timeSeconds, partState.DrawOrder, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.FlipX:
                UpsertBoolTrackKeyframe(trackIndex, timeSeconds, partState.FlipX, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.FlipY:
                UpsertBoolTrackKeyframe(trackIndex, timeSeconds, partState.FlipY, property, laneIndex, true);
                break;

            case Animation2dTrackProperty.Rotation:
                UpsertRotationTrackKeyframe(trackIndex, timeSeconds, partState.Rotation, property, laneIndex, true);
                break;
        }
    }

    private void DuplicateTimelineDisplayEvent(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null)
        {
            return;
        }

        switch (selectedEvent.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                DuplicatePersistedEvent(selectedEvent, timeSeconds);
                break;

            case TimelineDisplayEventSourceKind.TrackKeyframe:
                DuplicateTrackKeyframe(selectedEvent, timeSeconds);
                break;
        }
    }

    private void DuplicatePersistedEvent(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null || selectedEvent.EventIndex < 0 || selectedEvent.EventIndex >= _animationData.Events.Count)
        {
            return;
        }

        var duplicatedEvent = _animationData.Events[selectedEvent.EventIndex] with { TimeSeconds = timeSeconds };
        if (ContainsPersistedEvent(duplicatedEvent))
        {
            SetStatus("An identical event already exists at this time.");
            return;
        }

        _animationData.Events.Add(duplicatedEvent);
        SortAnimationEvents(_animationData.Events);
        FinalizeTimelineMutation("Duplicated event.", CreateLocator(selectedEvent, duplicatedEvent.TimeSeconds, duplicatedEvent.SpriteAssetId, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue), selectedEvent.LaneIndex, true);
    }

    private void DuplicateTrackKeyframe(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null || selectedEvent.TrackProperty == null)
        {
            return;
        }

        switch (selectedEvent.TrackProperty.Value)
        {
            case Animation2dTrackProperty.Sprite:
                UpsertSpriteTrackKeyframe(selectedEvent.TrackIndex, timeSeconds, selectedEvent.Event.SpriteAssetId, selectedEvent.TrackProperty.Value, selectedEvent.LaneIndex, false);
                break;

            case Animation2dTrackProperty.Position:
                UpsertPositionTrackKeyframe(selectedEvent.TrackIndex, timeSeconds, selectedEvent.Vector2Value, selectedEvent.TrackProperty.Value, selectedEvent.LaneIndex, false);
                break;

            case Animation2dTrackProperty.Visible:
            case Animation2dTrackProperty.FlipX:
            case Animation2dTrackProperty.FlipY:
                UpsertBoolTrackKeyframe(selectedEvent.TrackIndex, timeSeconds, selectedEvent.BoolValue, selectedEvent.TrackProperty.Value, selectedEvent.LaneIndex, false);
                break;

            case Animation2dTrackProperty.DrawOrder:
                UpsertDrawOrderTrackKeyframe(selectedEvent.TrackIndex, timeSeconds, selectedEvent.IntValue, selectedEvent.TrackProperty.Value, selectedEvent.LaneIndex, false);
                break;

            case Animation2dTrackProperty.Rotation:
                UpsertRotationTrackKeyframe(selectedEvent.TrackIndex, timeSeconds, selectedEvent.FloatValue, selectedEvent.TrackProperty.Value, selectedEvent.LaneIndex, false);
                break;
        }
    }

    private void DeleteTimelineDisplayEvent(TimelineDisplayEventItem selectedEvent)
    {
        if (_animationData == null)
        {
            return;
        }

        switch (selectedEvent.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                if (selectedEvent.EventIndex < 0 || selectedEvent.EventIndex >= _animationData.Events.Count)
                {
                    return;
                }

                _animationData.Events.RemoveAt(selectedEvent.EventIndex);
                break;

            case TimelineDisplayEventSourceKind.TrackKeyframe:
                DeleteTrackKeyframe(selectedEvent);
                break;
        }

        FinalizeTimelineMutation("Deleted timeline item.", null, selectedEvent.LaneIndex, false);
    }

    private void DeleteTrackKeyframe(TimelineDisplayEventItem selectedEvent)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0)
        {
            return;
        }

        Animation2dTrackData track = _animationData.Tracks[selectedEvent.TrackIndex];
        switch (selectedEvent.TrackProperty)
        {
            case Animation2dTrackProperty.Sprite when selectedEvent.KeyframeIndex < track.SpriteKeyframes.Count:
                track.SpriteKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;

            case Animation2dTrackProperty.Position when selectedEvent.KeyframeIndex < track.PositionKeyframes.Count:
                track.PositionKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;

            case Animation2dTrackProperty.Visible when selectedEvent.KeyframeIndex < track.VisibleKeyframes.Count:
                track.VisibleKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;

            case Animation2dTrackProperty.DrawOrder when selectedEvent.KeyframeIndex < track.DrawOrderKeyframes.Count:
                track.DrawOrderKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;

            case Animation2dTrackProperty.FlipX when selectedEvent.KeyframeIndex < track.FlipKeyframes.Count:
            case Animation2dTrackProperty.FlipY when selectedEvent.KeyframeIndex < track.FlipKeyframes.Count:
                track.FlipKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;

            case Animation2dTrackProperty.Rotation when selectedEvent.KeyframeIndex < track.RotationKeyframes.Count:
                track.RotationKeyframes.RemoveAt(selectedEvent.KeyframeIndex);
                break;
        }
    }

    private bool TrySampleTrackPartState(int trackIndex, float timeSeconds, out Animation2dPartRuntimeState partState)
    {
        partState = null!;
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return false;
        }

        Animation2dTrackData track = _animationData.Tracks[trackIndex];
        Animation2dCompositionSampler sampler = new(Animation2dCompositionAdapter.Create(_animationData));
        sampler.Seek(timeSeconds);
        if (!sampler.RuntimeState.TryGetPart(track.TargetPartId, out partState))
        {
            SetStatus($"Track target part not found: {track.TargetPartId}");
            return false;
        }

        return true;
    }

    private void UpsertSpriteTrackKeyframe(int trackIndex, float timeSeconds, Guid spriteAssetId, Animation2dTrackProperty property, int laneIndex, bool isInsert)
    {
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[trackIndex].SpriteKeyframes;
        int existingIndex = FindGuidKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && keyframes[existingIndex].Value == spriteAssetId)
        {
            SetStatus("An identical sprite keyframe already exists at this time.");
            return;
        }

        if (existingIndex >= 0)
        {
            keyframes[existingIndex] = new Animation2dGuidKeyframeData(timeSeconds, spriteAssetId);
        }
        else
        {
            keyframes.Add(new Animation2dGuidKeyframeData(timeSeconds, spriteAssetId));
        }

        SortGuidKeyframes(keyframes);
        FinalizeTimelineMutation(existingIndex >= 0 ? "Updated sprite keyframe." : isInsert ? "Added sprite keyframe." : "Duplicated sprite keyframe.", new TimelineDisplayEventLocator(TimelineDisplayEventSourceKind.TrackKeyframe, property, trackIndex, _animationData.Tracks[trackIndex].TargetPartId, property.ToString(), spriteAssetId, timeSeconds, Vector2.Zero, false, 0, 0f), laneIndex, true);
    }

    private void UpsertPositionTrackKeyframe(int trackIndex, float timeSeconds, Vector2 value, Animation2dTrackProperty property, int laneIndex, bool isInsert)
    {
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[trackIndex].PositionKeyframes;
        int existingIndex = FindVector2KeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && keyframes[existingIndex].Value == value)
        {
            SetStatus("An identical position keyframe already exists at this time.");
            return;
        }

        if (existingIndex >= 0)
        {
            keyframes[existingIndex] = new Animation2dVector2KeyframeData(timeSeconds, value);
        }
        else
        {
            keyframes.Add(new Animation2dVector2KeyframeData(timeSeconds, value));
        }

        SortVector2Keyframes(keyframes);
        FinalizeTimelineMutation(existingIndex >= 0 ? "Updated position keyframe." : isInsert ? "Added position keyframe." : "Duplicated position keyframe.", new TimelineDisplayEventLocator(TimelineDisplayEventSourceKind.TrackKeyframe, property, trackIndex, _animationData.Tracks[trackIndex].TargetPartId, property.ToString(), Guid.Empty, timeSeconds, value, false, 0, 0f), laneIndex, true);
    }

    private void UpsertBoolTrackKeyframe(int trackIndex, float timeSeconds, bool value, Animation2dTrackProperty property, int laneIndex, bool isInsert)
    {
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        List<Animation2dBoolKeyframeData> keyframes = property == Animation2dTrackProperty.Visible
            ? _animationData.Tracks[trackIndex].VisibleKeyframes
            : _animationData.Tracks[trackIndex].FlipKeyframes;

        int existingIndex = FindBoolKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && keyframes[existingIndex].Value == value)
        {
            SetStatus($"An identical {property} keyframe already exists at this time.");
            return;
        }

        if (existingIndex >= 0)
        {
            keyframes[existingIndex] = new Animation2dBoolKeyframeData(timeSeconds, value);
        }
        else
        {
            keyframes.Add(new Animation2dBoolKeyframeData(timeSeconds, value));
        }

        SortBoolKeyframes(keyframes);
        FinalizeTimelineMutation(existingIndex >= 0 ? $"Updated {property} keyframe." : isInsert ? $"Added {property} keyframe." : $"Duplicated {property} keyframe.", new TimelineDisplayEventLocator(TimelineDisplayEventSourceKind.TrackKeyframe, property, trackIndex, _animationData.Tracks[trackIndex].TargetPartId, property.ToString(), Guid.Empty, timeSeconds, Vector2.Zero, value, 0, 0f), laneIndex, true);
    }

    private void UpsertDrawOrderTrackKeyframe(int trackIndex, float timeSeconds, int value, Animation2dTrackProperty property, int laneIndex, bool isInsert)
    {
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[trackIndex].DrawOrderKeyframes;
        int existingIndex = FindIntKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && keyframes[existingIndex].Value == value)
        {
            SetStatus("An identical draw order keyframe already exists at this time.");
            return;
        }

        if (existingIndex >= 0)
        {
            keyframes[existingIndex] = new Animation2dIntKeyframeData(timeSeconds, value);
        }
        else
        {
            keyframes.Add(new Animation2dIntKeyframeData(timeSeconds, value));
        }

        SortIntKeyframes(keyframes);
        FinalizeTimelineMutation(existingIndex >= 0 ? "Updated draw order keyframe." : isInsert ? "Added draw order keyframe." : "Duplicated draw order keyframe.", new TimelineDisplayEventLocator(TimelineDisplayEventSourceKind.TrackKeyframe, property, trackIndex, _animationData.Tracks[trackIndex].TargetPartId, property.ToString(), Guid.Empty, timeSeconds, Vector2.Zero, false, value, 0f), laneIndex, true);
    }

    private void UpsertRotationTrackKeyframe(int trackIndex, float timeSeconds, float value, Animation2dTrackProperty property, int laneIndex, bool isInsert)
    {
        if (_animationData == null || trackIndex < 0 || trackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[trackIndex].RotationKeyframes;
        int existingIndex = FindFloatKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && Math.Abs(keyframes[existingIndex].Value - value) < 0.0001f)
        {
            SetStatus("An identical rotation keyframe already exists at this time.");
            return;
        }

        if (existingIndex >= 0)
        {
            keyframes[existingIndex] = new Animation2dFloatKeyframeData(timeSeconds, value);
        }
        else
        {
            keyframes.Add(new Animation2dFloatKeyframeData(timeSeconds, value));
        }

        SortFloatKeyframes(keyframes);
        FinalizeTimelineMutation(existingIndex >= 0 ? "Updated rotation keyframe." : isInsert ? "Added rotation keyframe." : "Duplicated rotation keyframe.", new TimelineDisplayEventLocator(TimelineDisplayEventSourceKind.TrackKeyframe, property, trackIndex, _animationData.Tracks[trackIndex].TargetPartId, property.ToString(), Guid.Empty, timeSeconds, Vector2.Zero, false, 0, value), laneIndex, true);
    }

    private void FinalizeTimelineMutation(string message, TimelineDisplayEventLocator? locator, int laneIndex, bool restoreSelection)
    {
        SetDirty(true);
        SetStatus(message);
        _selectedLaneIndex = laneIndex;
        _selectedEventIndex = -1;
        RebuildPreviewState();
        if (restoreSelection && locator.HasValue)
        {
            RestoreSelectedEvent(locator.Value);
        }

        RefreshInspector();
    }

    private bool ContainsPersistedEvent(AnimationEventAsset candidate)
    {
        if (_animationData == null)
        {
            return false;
        }

        for (var index = 0; index < _animationData.Events.Count; index++)
        {
            AnimationEventAsset animationEvent = _animationData.Events[index];
            if (animationEvent.TimeSeconds == candidate.TimeSeconds
                && string.Equals(animationEvent.EventName, candidate.EventName, StringComparison.Ordinal)
                && animationEvent.SpriteAssetId == candidate.SpriteAssetId
                && string.Equals(animationEvent.TargetPartId, candidate.TargetPartId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryResolveInsertionTargetPartId(int contextLaneIndex, out string targetPartId)
    {
        targetPartId = string.Empty;
        if (_animationData == null)
        {
            return false;
        }

        if (contextLaneIndex >= 0
            && contextLaneIndex < _timelineDisplayLanes.Count)
        {
            TimelineDisplayLane contextLane = _timelineDisplayLanes[contextLaneIndex];
            if (contextLane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
                && !string.IsNullOrWhiteSpace(contextLane.TargetPartId))
            {
                targetPartId = contextLane.TargetPartId;
                return !string.IsNullOrWhiteSpace(targetPartId);
            }
        }

        if (_selectedEventIndex >= 0
            && _selectedEventIndex < _timelineDisplayEvents.Count)
        {
            TimelineDisplayEventItem selectedEvent = _timelineDisplayEvents[_selectedEventIndex];
            if (!string.IsNullOrWhiteSpace(selectedEvent.Event.TargetPartId))
            {
                targetPartId = selectedEvent.Event.TargetPartId;
                return !string.IsNullOrWhiteSpace(targetPartId);
            }
        }

        if (_selectedLaneIndex >= 0
            && _selectedLaneIndex < _timelineDisplayLanes.Count)
        {
            TimelineDisplayLane selectedLane = _timelineDisplayLanes[_selectedLaneIndex];
            if (selectedLane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
                && !string.IsNullOrWhiteSpace(selectedLane.TargetPartId))
            {
                targetPartId = selectedLane.TargetPartId;
                return !string.IsNullOrWhiteSpace(targetPartId);
            }
        }

        if (_animationData.Parts.Count == 1)
        {
            targetPartId = _animationData.Parts[0].Id;
            return !string.IsNullOrWhiteSpace(targetPartId);
        }

        return false;
    }

    private string ResolvePersistedEventTargetPartId(int laneIndex)
    {
        if (_animationData == null || laneIndex < 0 || laneIndex >= _timelineDisplayLanes.Count)
        {
            return string.Empty;
        }

        TimelineDisplayLane lane = _timelineDisplayLanes[laneIndex];
        return lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
            ? lane.TargetPartId
            : string.Empty;
    }

    private int FindTrackIndex(string targetPartId, Animation2dTrackProperty property)
    {
        if (_animationData == null)
        {
            return -1;
        }

        for (var index = 0; index < _animationData.Tracks.Count; index++)
        {
            Animation2dTrackData track = _animationData.Tracks[index];
            if (string.Equals(track.TargetPartId, targetPartId, StringComparison.Ordinal)
                && track.Property == property)
            {
                return index;
            }
        }

        return -1;
    }

    private int FindTimelineDisplayLaneIndexByTargetPartId(string targetPartId)
    {
        if (string.IsNullOrWhiteSpace(targetPartId))
        {
            return -1;
        }

        for (var index = 0; index < _timelineDisplayLanes.Count; index++)
        {
            TimelineDisplayLane lane = _timelineDisplayLanes[index];
            if (lane.SourceKind == TimelineDisplayLaneSourceKind.TrackKeyframes
                && string.Equals(lane.TargetPartId, targetPartId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private int FindPersistedEventsLaneIndex()
    {
        for (var index = 0; index < _timelineDisplayLanes.Count; index++)
        {
            if (_timelineDisplayLanes[index].SourceKind == TimelineDisplayLaneSourceKind.PersistedEvents)
            {
                return index;
            }
        }

        return -1;
    }

    private Animation2dTrackProperty ResolvePreferredTrackPropertyForLane(TimelineDisplayLane lane)
    {
        int selectedEventIndex = _selectedEventIndex;
        if (selectedEventIndex >= 0 && selectedEventIndex < _timelineDisplayEvents.Count)
        {
            TimelineDisplayEventItem selectedEvent = _timelineDisplayEvents[selectedEventIndex];
            if (selectedEvent.SourceKind == TimelineDisplayEventSourceKind.TrackKeyframe
                && selectedEvent.TrackProperty.HasValue
                && selectedEvent.LaneIndex == FindTimelineDisplayLaneIndexByTargetPartId(lane.TargetPartId))
            {
                return selectedEvent.TrackProperty.Value;
            }
        }

        if (_animationData != null)
        {
            for (var trackIndex = 0; trackIndex < _animationData.Tracks.Count; trackIndex++)
            {
                Animation2dTrackData track = _animationData.Tracks[trackIndex];
                if (string.Equals(track.TargetPartId, lane.TargetPartId, StringComparison.Ordinal))
                {
                    return track.Property;
                }
            }
        }

        return Animation2dTrackProperty.Sprite;
    }

    private IReadOnlyList<Animation2dTrackProperty> GetTrackPropertiesForLane(string targetPartId)
    {
        var properties = new List<Animation2dTrackProperty>();
        if (_animationData == null || string.IsNullOrWhiteSpace(targetPartId))
        {
            return properties;
        }

        for (var trackIndex = 0; trackIndex < _animationData.Tracks.Count; trackIndex++)
        {
            Animation2dTrackData track = _animationData.Tracks[trackIndex];
            if (string.Equals(track.TargetPartId, targetPartId, StringComparison.Ordinal))
            {
                properties.Add(track.Property);
            }
        }

        return properties;
    }

    private string GetTimelineLaneLabel(string targetPartId, int laneOrdinal, int primaryTrackIndex)
    {
        if (_animationData != null)
        {
            string laneName = _animationData.GetLaneDisplayName(targetPartId, laneOrdinal);
            if (!string.IsNullOrWhiteSpace(laneName))
            {
                return laneName;
            }

            if (primaryTrackIndex >= 0 && primaryTrackIndex < _animationData.Tracks.Count)
            {
                string trackName = _animationData.GetTrackName(primaryTrackIndex);
                if (!string.IsNullOrWhiteSpace(trackName) && !IsDefaultTrackName(trackName))
                {
                    return trackName;
                }
            }
        }

        return string.IsNullOrWhiteSpace(targetPartId)
            ? GetDefaultTrackName(laneOrdinal)
            : targetPartId;
    }

    private string BuildTimelineToolTipText(TimelineDisplayEventItem item)
    {
        var lines = new List<string>(5)
        {
            $"Track: {item.LaneLabel}",
            $"Type: {item.Event.EventName}",
            $"Time: {FormatSeconds(item.Event.TimeSeconds)}",
        };

        if (IsAttachmentTimelineEvent(item) && TryGetAttachmentDurationSeconds(item, out float durationSeconds))
        {
            lines.Add($"Duration: {FormatSeconds(durationSeconds)}");
        }

        return string.Join('\n', lines);
    }

    private bool TryGetAttachmentDurationSeconds(TimelineDisplayEventItem item, out float durationSeconds)
    {
        durationSeconds = 0f;

        float nextAttachmentTime = float.PositiveInfinity;
        for (var index = 0; index < _timelineDisplayEvents.Count; index++)
        {
            TimelineDisplayEventItem candidate = _timelineDisplayEvents[index];
            if (ReferenceEquals(candidate, item)
                || candidate.LaneIndex != item.LaneIndex
                || !IsAttachmentTimelineEvent(candidate)
                || candidate.Event.TimeSeconds <= item.Event.TimeSeconds + TimelineControlMetrics.Epsilon)
            {
                continue;
            }

            nextAttachmentTime = MathF.Min(nextAttachmentTime, candidate.Event.TimeSeconds);
        }

        if (float.IsFinite(nextAttachmentTime))
        {
            durationSeconds = Math.Max(0f, nextAttachmentTime - item.Event.TimeSeconds);
            return true;
        }

        if (_previewDurationSeconds > item.Event.TimeSeconds + TimelineControlMetrics.Epsilon)
        {
            durationSeconds = Math.Max(0f, _previewDurationSeconds - item.Event.TimeSeconds);
            return true;
        }

        return false;
    }

    private static bool IsAttachmentTimelineEvent(TimelineDisplayEventItem item)
    {
        return item.SourceKind == TimelineDisplayEventSourceKind.TrackKeyframe && item.TrackProperty == Animation2dTrackProperty.Sprite
            || string.Equals(item.Event.EventName, "attachment", StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateDefaultLegacyEventTrackName(string previousDefaultEventTrackName)
    {
        if (_animationData == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_animationData.EventTrackName)
            || string.Equals(_animationData.EventTrackName, previousDefaultEventTrackName, StringComparison.Ordinal)
            || IsDefaultTrackName(_animationData.EventTrackName))
        {
            _animationData.EventTrackName = _animationData.GetDefaultLegacyEventTrackName();
        }
    }

    private void NormalizeTrackNamesAfterStructureChange(int oldTrackCount, string previousDefaultEventTrackName)
    {
        if (_animationData == null)
        {
            return;
        }

        for (var index = 0; index < _animationData.Tracks.Count; index++)
        {
            string previousDefaultName = index < oldTrackCount
                ? GetDefaultTrackName(index)
                : string.Empty;

            if (string.IsNullOrWhiteSpace(_animationData.Tracks[index].Name)
                || string.Equals(_animationData.Tracks[index].Name, previousDefaultName, StringComparison.Ordinal)
                || IsDefaultTrackName(_animationData.Tracks[index].Name))
            {
                _animationData.Tracks[index].Name = GetDefaultTrackName(index);
            }
        }

        UpdateDefaultLegacyEventTrackName(previousDefaultEventTrackName);
    }

    private static bool IsDefaultTrackName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !name.StartsWith("Track ", StringComparison.Ordinal))
        {
            return false;
        }

        return int.TryParse(name.AsSpan(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
    }

    private static string GetDefaultTrackName(int trackIndex)
    {
        return $"Track {trackIndex + 1}";
    }

    private string CreateUniqueTrackPartId()
    {
        if (_animationData == null)
        {
            return "track_1";
        }

        var nextIndex = 1;
        while (true)
        {
            string candidate = $"track_{nextIndex.ToString(CultureInfo.InvariantCulture)}";
            var exists = false;
            for (var index = 0; index < _animationData.Parts.Count; index++)
            {
                if (!string.Equals(_animationData.Parts[index].Id, candidate, StringComparison.Ordinal))
                {
                    continue;
                }

                exists = true;
                break;
            }

            if (!exists)
            {
                return candidate;
            }

            nextIndex++;
        }
    }

    private static int FindGuidKeyframeIndexAtTime(List<Animation2dGuidKeyframeData> keyframes, float timeSeconds)
    {
        for (var index = 0; index < keyframes.Count; index++)
        {
            if (Math.Abs(keyframes[index].TimeSeconds - timeSeconds) < TimelineControlMetrics.Epsilon)
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindVector2KeyframeIndexAtTime(List<Animation2dVector2KeyframeData> keyframes, float timeSeconds)
    {
        for (var index = 0; index < keyframes.Count; index++)
        {
            if (Math.Abs(keyframes[index].TimeSeconds - timeSeconds) < TimelineControlMetrics.Epsilon)
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindBoolKeyframeIndexAtTime(List<Animation2dBoolKeyframeData> keyframes, float timeSeconds)
    {
        for (var index = 0; index < keyframes.Count; index++)
        {
            if (Math.Abs(keyframes[index].TimeSeconds - timeSeconds) < TimelineControlMetrics.Epsilon)
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindIntKeyframeIndexAtTime(List<Animation2dIntKeyframeData> keyframes, float timeSeconds)
    {
        for (var index = 0; index < keyframes.Count; index++)
        {
            if (Math.Abs(keyframes[index].TimeSeconds - timeSeconds) < TimelineControlMetrics.Epsilon)
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindFloatKeyframeIndexAtTime(List<Animation2dFloatKeyframeData> keyframes, float timeSeconds)
    {
        for (var index = 0; index < keyframes.Count; index++)
        {
            if (Math.Abs(keyframes[index].TimeSeconds - timeSeconds) < TimelineControlMetrics.Epsilon)
            {
                return index;
            }
        }

        return -1;
    }

    private List<string> BuildValidationMessages()
    {
        var messages = new List<string>();
        if (_animationData == null)
        {
            return messages;
        }

        if (_animationData.Parts.Count == 0)
        {
            messages.Add("Animation has no parts.");
        }

        if (_animationData.Tracks.Count == 0)
        {
            messages.Add("Animation has no tracks.");
        }

        if (!_animationData.AreEventsSortedByTime())
        {
            messages.Add("Events are not sorted by time.");
        }

        foreach (var invalidPartId in _animationData.GetInvalidTrackTargetPartIds())
        {
            messages.Add($"Track targets missing part: {EscapeMarkup(invalidPartId)}");
        }

        foreach (var invalidPartId in _animationData.GetInvalidEventTargetPartIds())
        {
            messages.Add($"Event targets missing part: {EscapeMarkup(invalidPartId)}");
        }

        return messages;
    }

    private static string DescribeEvent(AnimationEventAsset animationEvent)
    {
        return $"{animationEvent.EventName} @ {FormatSeconds(animationEvent.TimeSeconds)}";
    }

    private static string FormatVector2(Vector2 value)
    {
        return $"({FormatFloat(value.X)}, {FormatFloat(value.Y)})";
    }

    private void ApplyPreviewPlaybackState()
    {
        if (_previewSpriteComponent != null)
        {
            _previewSpriteComponent.IsPlaybackPaused = !_isPreviewPlaying;
        }
    }

    private void SeekPreviewTime(float timeSeconds)
    {
        ApplyPreviewTime(timeSeconds);
        RefreshTimelineText();
        RefreshTimelineControls();
        RefreshTimelinePlaybackState();
    }

    private void ApplyPreviewTime(float timeSeconds)
    {
        _previewTimeSeconds = Math.Clamp(timeSeconds, 0f, Math.Max(0f, _previewDurationSeconds));
        _previewSpriteComponent?.SeekCurrentAnimation(_previewTimeSeconds);
    }

    private void RefreshTimelineControls()
    {
        _suppressControlCallbacks = true;

        bool canPlay = _animationData != null && _previewDurationSeconds > 0f;
        if (_timelinePlayButton != null)
        {
            _timelinePlayButton.IsEnabled = canPlay && !_isPreviewPlaying;
        }

        if (_timelinePauseButton != null)
        {
            _timelinePauseButton.IsEnabled = canPlay && _isPreviewPlaying;
        }

        if (_timelineStopButton != null)
        {
            // Stop n'a de sens que si la lecture est en cours ou si le curseur a quitte le debut.
            _timelineStopButton.IsEnabled = canPlay && (_isPreviewPlaying || _previewTimeSeconds > 0f);
        }

        _suppressControlCallbacks = false;
    }

    private void OnTimelinePixelsPerSecondChanged(float pixelsPerSecond)
    {
        float actualZoomFactor = Math.Clamp(pixelsPerSecond / TimelineBasePixelsPerSecond, TimelineMinimumZoomFactor, TimelineMaximumZoomFactor);
        if (Math.Abs(_timelineZoomFactor - actualZoomFactor) < 0.001f)
        {
            return;
        }

        _timelineZoomFactor = actualZoomFactor;
        RefreshTimelineControls();
    }

    private static string FormatZoomPercentage(float zoomFactor)
    {
        int percentage = (int)MathF.Round(zoomFactor * 100f);
        return $"{percentage.ToString(CultureInfo.InvariantCulture)} %";
    }

    private bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Animation2d, _historyContextId);
        return true;
    }

    private void ExecuteHistoryMutation(string description, Action mutation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(mutation);

        if (_animationData == null)
        {
            return;
        }

        if (_isApplyingHistorySnapshot || !TryGetHistoryContext(out EditorHistoryContext historyContext))
        {
            mutation();
            return;
        }

        // A change made through the history leaves the panel's own flag as it was: the modified mark follows the history and its
        // save point (ADR-0318, D7). The mutation marks the panel edited, as it does without a history context.
        bool wasDirty = _isDirty;
        AnimationHistorySnapshot before = CaptureHistorySnapshot();
        mutation();
        AnimationHistorySnapshot after = CaptureHistorySnapshot();
        SetDirty(wasDirty);
        if (HistorySnapshotsEqual(before, after))
        {
            return;
        }

        ApplyHistorySnapshot(before);
        EditorHistoryService.Current.Execute(
            historyContext,
            new EditorDelegateCommand(
                description,
                () => ApplyHistorySnapshot(after),
                () => ApplyHistorySnapshot(before)));

        SetStatus(description);
    }

    private AnimationHistorySnapshot CaptureHistorySnapshot()
    {
        return new AnimationHistorySnapshot
        {
            Document = SerializeAnimationData(_animationData),
            AssetId = _animationData.AssetId,
            FileName = _animationData.FileName ?? string.Empty,
            PreviewTimeSeconds = _previewTimeSeconds,
            SelectedLaneIndex = _selectedLaneIndex,
            SelectedEventLocator = TryGetSelectedEventLocator(out TimelineDisplayEventLocator locator) ? locator : null,
        };
    }

    private void ApplyHistorySnapshot(AnimationHistorySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _isApplyingHistorySnapshot = true;
        try
        {
            Animation2dData animationData = new();
            animationData.Load((JObject)snapshot.Document.DeepClone());
            animationData.AssetId = snapshot.AssetId;
            animationData.FileName = snapshot.FileName;

            _animationData = animationData;
            _previewTimeSeconds = snapshot.PreviewTimeSeconds;
            _selectedLaneIndex = snapshot.SelectedLaneIndex;
            _selectedEventIndex = -1;

            RebuildPreviewState();
            if (snapshot.SelectedEventLocator.HasValue)
            {
                RestoreSelectedEvent(snapshot.SelectedEventLocator.Value);
            }

            RefreshInspector();
        }
        finally
        {
            _isApplyingHistorySnapshot = false;
        }
    }

    private bool TryGetSelectedEventLocator(out TimelineDisplayEventLocator locator)
    {
        if (TryGetTimelineDisplayEvent(_selectedEventIndex, out TimelineDisplayEventItem selectedEvent))
        {
            locator = CreateLocator(
                selectedEvent,
                selectedEvent.Event.TimeSeconds,
                selectedEvent.Event.SpriteAssetId,
                selectedEvent.Vector2Value,
                selectedEvent.BoolValue,
                selectedEvent.IntValue,
                selectedEvent.FloatValue);
            return true;
        }

        locator = default;
        return false;
    }

    private static bool HistorySnapshotsEqual(AnimationHistorySnapshot left, AnimationHistorySnapshot right)
    {
        return left.AssetId == right.AssetId
            && string.Equals(left.FileName, right.FileName, StringComparison.Ordinal)
            && Math.Abs(left.PreviewTimeSeconds - right.PreviewTimeSeconds) < 0.0001f
            && left.SelectedLaneIndex == right.SelectedLaneIndex
            && Nullable.Equals(left.SelectedEventLocator, right.SelectedEventLocator)
            && JToken.DeepEquals(left.Document, right.Document);
    }

    private static JObject SerializeAnimationData(Animation2dData animationData)
    {
        animationData.EnsureTrackNames();

        JObject node = new()
        {
            ["id"] = animationData.Id.ToString(),
            ["name"] = animationData.Name,
            ["animation_type"] = animationData.AnimationType.ToString(),
            ["event_track_name"] = animationData.GetEventTrackName(),
        };

        if (animationData.Parts.Count > 0)
        {
            JArray parts = new();
            foreach (Animation2dPartData part in animationData.Parts)
            {
                parts.Add(SerializeAnimationPart(part));
            }

            node.Add("parts", parts);
        }

        if (animationData.Tracks.Count > 0)
        {
            JArray tracks = new();
            for (var trackIndex = 0; trackIndex < animationData.Tracks.Count; trackIndex++)
            {
                tracks.Add(SerializeAnimationTrack(animationData.Tracks[trackIndex], animationData.GetTrackName(trackIndex)));
            }

            node.Add("tracks", tracks);
        }

        JArray events = new();
        foreach (AnimationEventAsset animationEvent in animationData.Events)
        {
            if (string.Equals(animationEvent.EventName, Animation2dEventNames.Restart, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            events.Add(AnimationEventAssetJsonSerializer.Save(animationEvent));
        }

        if (events.Count > 0)
        {
            node.Add("events", events);
        }

        return node;
    }

    private static JObject SerializeAnimationPart(Animation2dPartData part)
    {
        return new JObject
        {
            ["id"] = part.Id,
            ["name"] = part.Name,
            ["default_sprite_id"] = part.DefaultSpriteId,
            ["default_position"] = SerializeVector2(part.DefaultPosition),
            ["default_rotation"] = part.DefaultRotation,
            ["default_draw_order"] = part.DefaultDrawOrder,
            ["default_visible"] = part.DefaultVisible,
            ["default_flip_x"] = part.DefaultFlipX,
            ["default_flip_y"] = part.DefaultFlipY,
        };
    }

    private static JObject SerializeAnimationTrack(Animation2dTrackData track, string trackName)
    {
        JObject node = new()
        {
            ["lane_id"] = string.IsNullOrWhiteSpace(track.LaneId) ? track.TargetPartId : track.LaneId,
            ["name"] = trackName,
            ["target_part_id"] = track.TargetPartId,
            ["property"] = track.Property.ToString(),
            ["interpolation"] = track.Interpolation.ToString(),
        };

        AddGuidKeyframes(node, "sprite_keyframes", track.SpriteKeyframes);
        AddVector2Keyframes(node, "position_keyframes", track.PositionKeyframes);
        AddBoolKeyframes(node, "visible_keyframes", track.VisibleKeyframes);
        AddIntKeyframes(node, "draw_order_keyframes", track.DrawOrderKeyframes);
        AddBoolKeyframes(node, "flip_keyframes", track.FlipKeyframes);
        AddFloatKeyframes(node, "rotation_keyframes", track.RotationKeyframes);
        AddCornersKeyframes(node, "corner_keyframes", track.CornerKeyframes);
        return node;
    }

    // ADR-0069: the corner track is not shown in the timeline, but the snapshot keeps it (the undo must not lose it).
    private static void AddCornersKeyframes(JObject node, string key, IReadOnlyList<Animation2dCornersKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dCornersKeyframeData keyframe in keyframes)
        {
            JObject keyframeNode = new()
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["enabled"] = keyframe.Enabled,
            };

            if (keyframe.Enabled)
            {
                keyframeNode["top_left"] = SerializeVector2(keyframe.TopLeft);
                keyframeNode["top_right"] = SerializeVector2(keyframe.TopRight);
                keyframeNode["bottom_left"] = SerializeVector2(keyframe.BottomLeft);
                keyframeNode["bottom_right"] = SerializeVector2(keyframe.BottomRight);
                keyframeNode["source_offset"] = new JObject
                {
                    ["x"] = keyframe.SourceOffset.X,
                    ["y"] = keyframe.SourceOffset.Y,
                };
            }

            keyframeArray.Add(keyframeNode);
        }

        node.Add(key, keyframeArray);
    }

    private static JObject SerializeVector2(Vector2 value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
        };
    }

    private static void AddGuidKeyframes(JObject node, string key, IReadOnlyList<Animation2dGuidKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dGuidKeyframeData keyframe in keyframes)
        {
            keyframeArray.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframeArray);
    }

    private static void AddVector2Keyframes(JObject node, string key, IReadOnlyList<Animation2dVector2KeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dVector2KeyframeData keyframe in keyframes)
        {
            keyframeArray.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = SerializeVector2(keyframe.Value),
            });
        }

        node.Add(key, keyframeArray);
    }

    private static void AddBoolKeyframes(JObject node, string key, IReadOnlyList<Animation2dBoolKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dBoolKeyframeData keyframe in keyframes)
        {
            keyframeArray.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframeArray);
    }

    private static void AddIntKeyframes(JObject node, string key, IReadOnlyList<Animation2dIntKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dIntKeyframeData keyframe in keyframes)
        {
            keyframeArray.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframeArray);
    }

    private static void AddFloatKeyframes(JObject node, string key, IReadOnlyList<Animation2dFloatKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        JArray keyframeArray = new();
        foreach (Animation2dFloatKeyframeData keyframe in keyframes)
        {
            keyframeArray.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframeArray);
    }

    private void ApplySelectedEventSprite(TimelineDisplayEventItem selectedEvent, Guid spriteAssetId)
    {
        ExecuteHistoryMutation("Update timeline item sprite", () => ApplySelectedEventSpriteCore(selectedEvent, spriteAssetId));
    }

    private void ApplySelectedEventSpriteCore(TimelineDisplayEventItem selectedEvent, Guid spriteAssetId)
    {
        if (_animationData == null)
        {
            return;
        }

        switch (selectedEvent.SourceKind)
        {
            case TimelineDisplayEventSourceKind.PersistedEvent:
                ApplyPersistedSelectedEventSprite(selectedEvent, spriteAssetId);
                break;

            case TimelineDisplayEventSourceKind.TrackKeyframe when selectedEvent.TrackProperty == Animation2dTrackProperty.Sprite:
                ApplySpriteTrackSelectedEventSprite(selectedEvent, spriteAssetId);
                break;
        }
    }

    private void ApplyPersistedSelectedEventName(TimelineDisplayEventItem selectedEvent, string value)
    {
        ExecuteHistoryMutation("Update event type", () => ApplyPersistedSelectedEventNameCore(selectedEvent, value));
    }

    private void ApplyPersistedSelectedEventNameCore(TimelineDisplayEventItem selectedEvent, string value)
    {
        if (_animationData == null || selectedEvent.EventIndex < 0 || selectedEvent.EventIndex >= _animationData.Events.Count)
        {
            return;
        }

        string eventName = value.Trim();
        if (string.IsNullOrWhiteSpace(eventName))
        {
            SetStatus("Invalid event type.");
            return;
        }

        var animationEvent = _animationData.Events[selectedEvent.EventIndex];
        if (string.Equals(animationEvent.EventName, eventName, StringComparison.Ordinal))
        {
            return;
        }

        var updatedEvent = animationEvent with { EventName = eventName };
        _animationData.Events[selectedEvent.EventIndex] = updatedEvent;
        FinalizeSelectedEventEdit("Updated event type.", CreateLocator(selectedEvent, updatedEvent.TimeSeconds, updatedEvent.SpriteAssetId, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue, updatedEvent.EventName));
    }

    private void ApplyPersistedSelectedEventTime(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null || selectedEvent.EventIndex < 0 || selectedEvent.EventIndex >= _animationData.Events.Count)
        {
            return;
        }

        var animationEvent = _animationData.Events[selectedEvent.EventIndex];
        if (animationEvent.TimeSeconds == timeSeconds)
        {
            return;
        }

        var updatedEvent = animationEvent with { TimeSeconds = timeSeconds };
        _animationData.Events[selectedEvent.EventIndex] = updatedEvent;
        SortAnimationEvents(_animationData.Events);
        FinalizeSelectedEventEdit("Updated event time.", CreateLocator(selectedEvent, updatedEvent.TimeSeconds, updatedEvent.SpriteAssetId, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue));
    }

    private void ApplyPersistedSelectedEventSprite(TimelineDisplayEventItem selectedEvent, Guid spriteAssetId)
    {
        if (_animationData == null || selectedEvent.EventIndex < 0 || selectedEvent.EventIndex >= _animationData.Events.Count)
        {
            return;
        }

        var animationEvent = _animationData.Events[selectedEvent.EventIndex];
        if (animationEvent.SpriteAssetId == spriteAssetId)
        {
            return;
        }

        var updatedEvent = animationEvent with { SpriteAssetId = spriteAssetId };
        _animationData.Events[selectedEvent.EventIndex] = updatedEvent;
        FinalizeSelectedEventEdit("Updated event sprite.", CreateLocator(selectedEvent, updatedEvent.TimeSeconds, updatedEvent.SpriteAssetId, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue));
    }

    private void ApplyTrackSelectedEventTime(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.TrackProperty == null)
        {
            return;
        }

        Animation2dTrackData track = _animationData.Tracks[selectedEvent.TrackIndex];
        switch (selectedEvent.TrackProperty.Value)
        {
            case Animation2dTrackProperty.Sprite:
                ApplySpriteTrackSelectedEventTime(selectedEvent, timeSeconds);
                break;

            case Animation2dTrackProperty.Position:
                if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= track.PositionKeyframes.Count)
                {
                    return;
                }

                MovePositionKeyframe(track.PositionKeyframes, selectedEvent.KeyframeIndex, timeSeconds, selectedEvent.Vector2Value);
                FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, Guid.Empty, selectedEvent.Vector2Value, false, 0, 0f));
                break;

            case Animation2dTrackProperty.Visible:
                if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= track.VisibleKeyframes.Count)
                {
                    return;
                }

                MoveBoolKeyframe(track.VisibleKeyframes, selectedEvent.KeyframeIndex, timeSeconds, selectedEvent.BoolValue);
                FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, Guid.Empty, Vector2.Zero, selectedEvent.BoolValue, 0, 0f));
                break;

            case Animation2dTrackProperty.DrawOrder:
                if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= track.DrawOrderKeyframes.Count)
                {
                    return;
                }

                MoveIntKeyframe(track.DrawOrderKeyframes, selectedEvent.KeyframeIndex, timeSeconds, selectedEvent.IntValue);
                FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, Guid.Empty, Vector2.Zero, false, selectedEvent.IntValue, 0f));
                break;

            case Animation2dTrackProperty.FlipX:
            case Animation2dTrackProperty.FlipY:
                if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= track.FlipKeyframes.Count)
                {
                    return;
                }

                MoveBoolKeyframe(track.FlipKeyframes, selectedEvent.KeyframeIndex, timeSeconds, selectedEvent.BoolValue);
                FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, Guid.Empty, Vector2.Zero, selectedEvent.BoolValue, 0, 0f));
                break;

            case Animation2dTrackProperty.Rotation:
                if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= track.RotationKeyframes.Count)
                {
                    return;
                }

                MoveFloatKeyframe(track.RotationKeyframes, selectedEvent.KeyframeIndex, timeSeconds, selectedEvent.FloatValue);
                FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, Guid.Empty, Vector2.Zero, false, 0, selectedEvent.FloatValue));
                break;
        }
    }

    private void ApplySpriteTrackSelectedEventTime(TimelineDisplayEventItem selectedEvent, float timeSeconds)
    {
        if (_animationData == null
            || selectedEvent.TrackIndex < 0
            || selectedEvent.TrackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].SpriteKeyframes;
        if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        var keyframe = keyframes[selectedEvent.KeyframeIndex];
        if (keyframe.TimeSeconds == timeSeconds)
        {
            return;
        }

        keyframes[selectedEvent.KeyframeIndex] = new Animation2dGuidKeyframeData(timeSeconds, keyframe.Value);
        SortGuidKeyframes(keyframes);
        FinalizeSelectedEventEdit("Updated keyframe time.", CreateLocator(selectedEvent, timeSeconds, keyframe.Value, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue));
    }

    private void ApplySpriteTrackSelectedEventSprite(TimelineDisplayEventItem selectedEvent, Guid spriteAssetId)
    {
        if (_animationData == null
            || selectedEvent.TrackIndex < 0
            || selectedEvent.TrackIndex >= _animationData.Tracks.Count)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].SpriteKeyframes;
        if (selectedEvent.KeyframeIndex < 0 || selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        var keyframe = keyframes[selectedEvent.KeyframeIndex];
        if (keyframe.Value == spriteAssetId)
        {
            return;
        }

        keyframes[selectedEvent.KeyframeIndex] = new Animation2dGuidKeyframeData(keyframe.TimeSeconds, spriteAssetId);
        FinalizeSelectedEventEdit("Updated keyframe sprite.", CreateLocator(selectedEvent, keyframe.TimeSeconds, spriteAssetId, selectedEvent.Vector2Value, selectedEvent.BoolValue, selectedEvent.IntValue, selectedEvent.FloatValue));
    }

    private void ApplyTrackSelectedEventVector2X(TimelineDisplayEventItem selectedEvent, float x)
    {
        ExecuteHistoryMutation("Update position X", () => ApplyTrackSelectedEventVector2XCore(selectedEvent, x));
    }

    private void ApplyTrackSelectedEventVector2XCore(TimelineDisplayEventItem selectedEvent, float x)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].PositionKeyframes;
        if (selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        Vector2 newValue = new(x, keyframes[selectedEvent.KeyframeIndex].Value.Y);
        keyframes[selectedEvent.KeyframeIndex] = new Animation2dVector2KeyframeData(keyframes[selectedEvent.KeyframeIndex].TimeSeconds, newValue);
        FinalizeSelectedEventEdit("Updated position keyframe X.", CreateLocator(selectedEvent, keyframes[selectedEvent.KeyframeIndex].TimeSeconds, Guid.Empty, newValue, false, 0, 0f));
    }

    private void ApplyTrackSelectedEventVector2Y(TimelineDisplayEventItem selectedEvent, float y)
    {
        ExecuteHistoryMutation("Update position Y", () => ApplyTrackSelectedEventVector2YCore(selectedEvent, y));
    }

    private void ApplyTrackSelectedEventVector2YCore(TimelineDisplayEventItem selectedEvent, float y)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].PositionKeyframes;
        if (selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        Vector2 newValue = new(keyframes[selectedEvent.KeyframeIndex].Value.X, y);
        keyframes[selectedEvent.KeyframeIndex] = new Animation2dVector2KeyframeData(keyframes[selectedEvent.KeyframeIndex].TimeSeconds, newValue);
        FinalizeSelectedEventEdit("Updated position keyframe Y.", CreateLocator(selectedEvent, keyframes[selectedEvent.KeyframeIndex].TimeSeconds, Guid.Empty, newValue, false, 0, 0f));
    }

    private void ApplyTrackSelectedEventBoolValue(TimelineDisplayEventItem selectedEvent, bool value)
    {
        ExecuteHistoryMutation($"Update {selectedEvent.TrackProperty} value", () => ApplyTrackSelectedEventBoolValueCore(selectedEvent, value));
    }

    private void ApplyTrackSelectedEventBoolValueCore(TimelineDisplayEventItem selectedEvent, bool value)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0 || selectedEvent.TrackProperty == null)
        {
            return;
        }

        List<Animation2dBoolKeyframeData> keyframes = selectedEvent.TrackProperty == Animation2dTrackProperty.Visible
            ? _animationData.Tracks[selectedEvent.TrackIndex].VisibleKeyframes
            : _animationData.Tracks[selectedEvent.TrackIndex].FlipKeyframes;
        if (selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        keyframes[selectedEvent.KeyframeIndex] = new Animation2dBoolKeyframeData(keyframes[selectedEvent.KeyframeIndex].TimeSeconds, value);
        FinalizeSelectedEventEdit($"Updated {selectedEvent.TrackProperty} keyframe value.", CreateLocator(selectedEvent, keyframes[selectedEvent.KeyframeIndex].TimeSeconds, Guid.Empty, Vector2.Zero, value, 0, 0f));
    }

    private void ApplyTrackSelectedEventIntValue(TimelineDisplayEventItem selectedEvent, int drawOrder)
    {
        ExecuteHistoryMutation("Update draw order", () => ApplyTrackSelectedEventIntValueCore(selectedEvent, drawOrder));
    }

    private void ApplyTrackSelectedEventIntValueCore(TimelineDisplayEventItem selectedEvent, int drawOrder)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].DrawOrderKeyframes;
        if (selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        keyframes[selectedEvent.KeyframeIndex] = new Animation2dIntKeyframeData(keyframes[selectedEvent.KeyframeIndex].TimeSeconds, drawOrder);
        FinalizeSelectedEventEdit("Updated draw order keyframe value.", CreateLocator(selectedEvent, keyframes[selectedEvent.KeyframeIndex].TimeSeconds, Guid.Empty, Vector2.Zero, false, drawOrder, 0f));
    }

    private void ApplyTrackSelectedEventFloatValue(TimelineDisplayEventItem selectedEvent, float floatValue)
    {
        ExecuteHistoryMutation("Update rotation", () => ApplyTrackSelectedEventFloatValueCore(selectedEvent, floatValue));
    }

    private void ApplyTrackSelectedEventFloatValueCore(TimelineDisplayEventItem selectedEvent, float floatValue)
    {
        if (_animationData == null || selectedEvent.TrackIndex < 0 || selectedEvent.TrackIndex >= _animationData.Tracks.Count || selectedEvent.KeyframeIndex < 0)
        {
            return;
        }

        var keyframes = _animationData.Tracks[selectedEvent.TrackIndex].RotationKeyframes;
        if (selectedEvent.KeyframeIndex >= keyframes.Count)
        {
            return;
        }

        keyframes[selectedEvent.KeyframeIndex] = new Animation2dFloatKeyframeData(keyframes[selectedEvent.KeyframeIndex].TimeSeconds, floatValue);
        FinalizeSelectedEventEdit("Updated rotation keyframe value.", CreateLocator(selectedEvent, keyframes[selectedEvent.KeyframeIndex].TimeSeconds, Guid.Empty, Vector2.Zero, false, 0, floatValue));
    }

    private void FinalizeSelectedEventEdit(string message, TimelineDisplayEventLocator locator)
    {
        SetDirty(true);
        SetStatus(message);
        RebuildPreviewState();
        RestoreSelectedEvent(locator);
        RefreshInspector();
    }

    private void RestoreSelectedEvent(TimelineDisplayEventLocator locator)
    {
        int selectedIndex = FindDisplayEventIndex(locator);
        if (selectedIndex >= 0)
        {
            _selectedEventIndex = selectedIndex;
            _selectedLaneIndex = _timelineDisplayEvents[selectedIndex].LaneIndex;
        }
    }

    private int FindDisplayEventIndex(TimelineDisplayEventLocator locator)
    {
        for (var index = 0; index < _timelineDisplayEvents.Count; index++)
        {
            var candidate = _timelineDisplayEvents[index];
            if (candidate.SourceKind != locator.SourceKind)
            {
                continue;
            }

            if (locator.SourceKind == TimelineDisplayEventSourceKind.TrackKeyframe
                && (candidate.TrackProperty != locator.TrackProperty
                    || !string.Equals(candidate.Event.TargetPartId, locator.TargetPartId, StringComparison.Ordinal)))
            {
                continue;
            }

            if (locator.SourceKind == TimelineDisplayEventSourceKind.PersistedEvent
                && !string.Equals(candidate.Event.TargetPartId, locator.TargetPartId, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.Equals(candidate.Event.EventName, locator.EventName, StringComparison.Ordinal)
                || candidate.Event.TimeSeconds != locator.TimeSeconds)
            {
                continue;
            }

            if (candidate.SourceKind == TimelineDisplayEventSourceKind.PersistedEvent && candidate.Event.SpriteAssetId != locator.SpriteAssetId)
            {
                continue;
            }

            if (candidate.SourceKind == TimelineDisplayEventSourceKind.TrackKeyframe)
            {
                switch (candidate.TrackProperty)
                {
                    case Animation2dTrackProperty.Sprite when candidate.Event.SpriteAssetId != locator.SpriteAssetId:
                        continue;

                    case Animation2dTrackProperty.Position when candidate.Vector2Value != locator.Vector2Value:
                        continue;

                    case Animation2dTrackProperty.Visible:
                    case Animation2dTrackProperty.FlipX:
                    case Animation2dTrackProperty.FlipY:
                        if (candidate.BoolValue != locator.BoolValue)
                        {
                            continue;
                        }

                        break;

                    case Animation2dTrackProperty.DrawOrder when candidate.IntValue != locator.IntValue:
                        continue;

                    case Animation2dTrackProperty.Rotation when Math.Abs(candidate.FloatValue - locator.FloatValue) > 0.0001f:
                        continue;
                }
            }

            return index;
        }

        return -1;
    }

    private static TimelineDisplayEventLocator CreateLocator(TimelineDisplayEventItem selectedEvent, float timeSeconds, Guid spriteAssetId, Vector2 vector2Value, bool boolValue, int intValue, float floatValue, string eventName = null)
    {
        return new TimelineDisplayEventLocator(
            selectedEvent.SourceKind,
            selectedEvent.TrackProperty,
            selectedEvent.TrackIndex,
            selectedEvent.Event.TargetPartId,
            eventName ?? selectedEvent.Event.EventName,
            spriteAssetId,
            timeSeconds,
            vector2Value,
            boolValue,
            intValue,
            floatValue);
    }

    private static void SortAnimationEvents(List<AnimationEventAsset> events)
    {
        events.Sort(static (left, right) =>
        {
            int laneOrder = string.Compare(left.TargetPartId, right.TargetPartId, StringComparison.Ordinal);
            if (laneOrder != 0)
            {
                return laneOrder;
            }

            int timeOrder = left.TimeSeconds.CompareTo(right.TimeSeconds);
            if (timeOrder != 0)
            {
                return timeOrder;
            }

            return string.Compare(left.EventName, right.EventName, StringComparison.Ordinal);
        });
    }

    private static bool CanSelectSpriteForEvent(TimelineDisplayEventItem selectedEvent)
    {
        return selectedEvent.SourceKind == TimelineDisplayEventSourceKind.TrackKeyframe && selectedEvent.TrackProperty == Animation2dTrackProperty.Sprite
            || string.Equals(selectedEvent.Event.EventName, Animation2dEventNames.ChangeSprite, StringComparison.Ordinal)
            || string.Equals(selectedEvent.Event.EventName, "attachment", StringComparison.Ordinal);
    }

    private static string GetSelectedEventTitle(TimelineDisplayEventItem selectedEvent)
    {
        string typeLabel = selectedEvent.SourceKind == TimelineDisplayEventSourceKind.PersistedEvent
            ? selectedEvent.Event.EventName
            : selectedEvent.TrackProperty?.ToString() ?? selectedEvent.Event.EventName;
        return $"{selectedEvent.LaneLabel} / {typeLabel}";
    }

    private static void MovePositionKeyframe(List<Animation2dVector2KeyframeData> keyframes, int keyframeIndex, float timeSeconds, Vector2 value)
    {
        int existingIndex = FindVector2KeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && existingIndex != keyframeIndex)
        {
            keyframes[existingIndex] = new Animation2dVector2KeyframeData(timeSeconds, value);
            keyframes.RemoveAt(keyframeIndex > existingIndex ? keyframeIndex : keyframeIndex + 1);
        }
        else
        {
            keyframes[keyframeIndex] = new Animation2dVector2KeyframeData(timeSeconds, value);
        }

        SortVector2Keyframes(keyframes);
    }

    private static void MoveBoolKeyframe(List<Animation2dBoolKeyframeData> keyframes, int keyframeIndex, float timeSeconds, bool value)
    {
        int existingIndex = FindBoolKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && existingIndex != keyframeIndex)
        {
            keyframes[existingIndex] = new Animation2dBoolKeyframeData(timeSeconds, value);
            keyframes.RemoveAt(keyframeIndex > existingIndex ? keyframeIndex : keyframeIndex + 1);
        }
        else
        {
            keyframes[keyframeIndex] = new Animation2dBoolKeyframeData(timeSeconds, value);
        }

        SortBoolKeyframes(keyframes);
    }

    private static void MoveIntKeyframe(List<Animation2dIntKeyframeData> keyframes, int keyframeIndex, float timeSeconds, int value)
    {
        int existingIndex = FindIntKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && existingIndex != keyframeIndex)
        {
            keyframes[existingIndex] = new Animation2dIntKeyframeData(timeSeconds, value);
            keyframes.RemoveAt(keyframeIndex > existingIndex ? keyframeIndex : keyframeIndex + 1);
        }
        else
        {
            keyframes[keyframeIndex] = new Animation2dIntKeyframeData(timeSeconds, value);
        }

        SortIntKeyframes(keyframes);
    }

    private static void MoveFloatKeyframe(List<Animation2dFloatKeyframeData> keyframes, int keyframeIndex, float timeSeconds, float value)
    {
        int existingIndex = FindFloatKeyframeIndexAtTime(keyframes, timeSeconds);
        if (existingIndex >= 0 && existingIndex != keyframeIndex)
        {
            keyframes[existingIndex] = new Animation2dFloatKeyframeData(timeSeconds, value);
            keyframes.RemoveAt(keyframeIndex > existingIndex ? keyframeIndex : keyframeIndex + 1);
        }
        else
        {
            keyframes[keyframeIndex] = new Animation2dFloatKeyframeData(timeSeconds, value);
        }

        SortFloatKeyframes(keyframes);
    }

    private static string GetTimelineTrackEventLabel(Animation2dTrackProperty property)
    {
        return property switch
        {
            Animation2dTrackProperty.Sprite => "attachment",
            Animation2dTrackProperty.Position => "localPositionOffset",
            Animation2dTrackProperty.Visible => "visible",
            Animation2dTrackProperty.FlipX => "flipX",
            Animation2dTrackProperty.FlipY => "flipY",
            Animation2dTrackProperty.Rotation => "rotation",
            Animation2dTrackProperty.DrawOrder => "drawOrder",
            _ => property.ToString(),
        };
    }

    private static bool IsSpriteAsset(AssetInfo assetInfo)
    {
        return string.Equals(assetInfo.AssetType, "sprite", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Path.GetExtension(assetInfo.FileName), Constants.FileNameExtensions.Sprite, StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatSeconds(float value)
        => value.ToString("0.###", CultureInfo.InvariantCulture) + "s";

    /// <summary>Format a largeur constante (jusqu'a "999.999s") pour l'entete de la timeline.</summary>
    private static string FormatTimelineSeconds(float value)
        => (value.ToString("0.000", CultureInfo.InvariantCulture) + "s").PadLeft(TimelineTimeTextLength);

    private static string FormatFloat(float value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string EscapeMarkup(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace("[", "[[]", StringComparison.Ordinal).Replace("]", "[]]", StringComparison.Ordinal);
    }
}