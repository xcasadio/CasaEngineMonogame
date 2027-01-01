#nullable enable

using CasaEngine.Editor.Controls.Timeline.Playback;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.Editor.Controls.Timeline.Menu;
using CasaEngine.Editor.Styling;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The timeline of the active cutscene document (ADR-0137): a projection of its action tree on rows and times,
/// a playhead that follows the preview, and a selection shared with the outliner. The tree stays the model: the projection is
/// read-only, except that an item the placement rule allows (ADR-0141, P5) can be dragged in time, which writes the tree through
/// the document, and the right edge of the bar of an action that declares a duration (ADR-0280) can be dragged to change that
/// duration. The model is rebuilt when the document changes or a new duration is measured, never per frame; per frame only
/// the playhead moves. A right click on an item opens the structure menu shared with the outliner (P8, P12); the empty space
/// of a row offers "Add here" at the time of the cursor when the selection gives a Parallel to receive the action (ADR-0141),
/// and the track headers have no menu. A dragged bar keeps the place where it was grabbed while it follows the cursor.
/// The timeline takes the keyboard focus when it is clicked: the delete key removes the selected action, and the space bar, Home, End
/// and the arrows drive the preview transport, with Alt and an arrow moving the selected clip by one frame (ADR-0280).
/// </summary>
internal sealed class CutsceneTimelinePanel : ITimelineContextMenuProvider, ITimelineTransport
{
    private const string NoDocumentMessage = "No cutscene is open.";
    private const string NoPreviewMessage = "This document has no preview.";
    private const double NudgeEpsilonSeconds = 1e-6;
    private const float EmptyOpenBarSeconds = 0.25f;
    private const int CompactTrackRowHeight = 23;
    private const float FitMarginFraction = 0.04f;

    // P7: when an item can be dragged, the model is longer than the cutscene by a quarter of it, and by 2 s at least, so that the item can be dragged later than the end.
    private const double DisplayMarginFraction = 0.25;
    private const double DisplayMarginMinimumSeconds = 2d;

    // Frames to wait after a selection before bringing its track into view: the layout of the new model must have run.
    private const int RevealDelayFrames = 2;

    private readonly MGWindow _window;
    private readonly Dictionary<CutsceneActionData, Guid[]> _itemIds = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Guid, CutsceneActionData> _actionsByItemId = [];
    private readonly CutsceneTimelineLabelRoom _labelRoom = new();
    private bool _hasDraggableItem;

    // The tracks of the last model, and the rows (label, sub-row count) they were made for.
    private readonly List<TimelineTrack> _tracks = new();
    private readonly List<(string Label, int SubRowCount)> _trackRows = new();

    // ADR-0638: the rows of the points and keys of the movement actions, shown for the session unless the Keys button hides them.
    private bool _showKeys = true;
    private Dictionary<CutsceneMovementKey, Guid> _keyItemIds = [];

    private MGDockPanel? _root;
    private MGTextBlock? _emptyText;
    private TimelineControl? _timeline;
    private TimelineTransportBar? _bar;
    private TimelineSoundButton? _soundButton;
    private bool _shownSoundOn;
    private CutsceneAssetInspectorPanel? _extrasDocument;
    private int _lastArmedInputVersion = -1;
    private int _lastSignalNamesVersion = -1;
    private CutsceneAssetInspectorPanel? _document;
    private CutsceneTimelineLayout _layout = CutsceneTimelineLayout.Empty;
    private int _lastTimingsVersion;
    private float _playhead;
    private float? _lastSeekRequestSeconds;
    private bool _lastSeekRequestAccepted;
    private bool _syncingSelection;
    private bool _fitPending;
    private bool _fitApplied;
    private float _fitPixelsPerSecond;
    private float _fitWidth;
    private Guid _revealTrackId;
    private int _revealDelay;
    private float? _lastPlaceRequestSeconds;
    private string? _lastPlaceRefusal;

    // ADR-0314 (P6): the row of each track of the model, for a drop on another track, and the last such drop.
    private readonly Dictionary<Guid, CutsceneTimelineRow> _rowsByTrackId = [];
    private string? _lastRetargetRequest;
    private string? _lastRetargetRefusal;

    // ADR-0314 (P8): the selected actions other than the one of the document, kept by action across a rebuild, and the last group move.
    private readonly List<CutsceneActionData> _extraSelectedActions = [];
    private string? _lastGroupMoveRefusal;
    private float? _lastResizeRequestSeconds;
    private string? _lastResizeRefusal;
    private CutsceneTimelineKeyRequest? _lastKeyRequest;
    private string? _lastDeleteRefusal;

    public CutsceneTimelinePanel(MGWindow window)
    {
        _window = window;
    }

    /// <summary>The document the panel is attached to, or null.</summary>
    public CutsceneAssetInspectorPanel? Document => _document;

    /// <summary>The projection currently shown.</summary>
    public CutsceneTimelineLayout Layout => _layout;

    /// <summary>The generic timeline control, or null before <see cref="CreateContent"/>.</summary>
    internal TimelineControl? Timeline => _timeline;

    /// <summary>The playback bar above the timeline, or null before <see cref="CreateContent"/>.</summary>
    internal TimelineTransportBar? Bar => _bar;

    /// <summary>The playhead position last pushed to the control, in seconds.</summary>
    public float PlayheadSeconds => _playhead;

    /// <summary>The play time of the last move requested from the ruler or the track area, bounded to the projection, or null when none was requested.</summary>
    public float? LastSeekRequestSeconds => _lastSeekRequestSeconds;

    /// <summary>Whether the document accepted the last request; false when it has no preview to move.</summary>
    public bool LastSeekRequestAccepted => _lastSeekRequestAccepted;

    /// <summary>The time an item was last dropped at after a drag, or null when none was dropped.</summary>
    public float? LastPlaceRequestSeconds => _lastPlaceRequestSeconds;

    /// <summary>The message that refused the last drop of an item, or null when it was done or none was dropped.</summary>
    public string? LastPlaceRefusal => _lastPlaceRefusal;

    /// <summary>The entity of the last drop on another row (ADR-0314), or null.</summary>
    public string? LastRetargetRequest => _lastRetargetRequest;

    /// <summary>Why the last drop on another row was refused, or null when it was done (or there was none).</summary>
    public string? LastRetargetRefusal => _lastRetargetRefusal;

    /// <summary>The selected actions other than the one of the document (ADR-0314), in the order they were added.</summary>
    public IReadOnlyList<CutsceneActionData> ExtraSelectedActions => _extraSelectedActions;

    /// <summary>Why the last move of several actions was refused, or null when it was done (or there was none).</summary>
    public string? LastGroupMoveRefusal => _lastGroupMoveRefusal;

    /// <summary>The duration an item was last resized to after a drag of its right edge, or null when none was resized.</summary>
    public float? LastResizeRequestSeconds => _lastResizeRequestSeconds;

    /// <summary>The message that refused the last resize of an item, or null when it was done or none was resized.</summary>
    public string? LastResizeRefusal => _lastResizeRefusal;

    /// <summary>The last request made from the keyboard while the timeline has the focus (ADR-0280, P12), or null when none was made.</summary>
    internal CutsceneTimelineKeyRequest? LastKeyRequest => _lastKeyRequest;

    /// <summary>The message that refused the last deletion asked with the delete key, or null when it was done or none was asked.</summary>
    public string? LastDeleteRefusal => _lastDeleteRefusal;

    /// <summary>
    /// The duration the timeline model shows for a cutscene that lasts <paramref name="realSeconds"/> (P7). When an item of the
    /// model can be dragged (<paramref name="hasDraggableItem"/>), it is the real duration plus the larger of a quarter of it and
    /// 2 s, so that the item can be dragged later than the end; otherwise the room would serve nothing and it is the real duration.
    /// The playhead, the seeks and the open bars keep the real duration.
    /// </summary>
    public static double GetDisplayedDuration(double realSeconds, bool hasDraggableItem)
    {
        double real = double.IsFinite(realSeconds) && realSeconds > 0 ? realSeconds : 0;
        return hasDraggableItem ? real + Math.Max(real * DisplayMarginFraction, DisplayMarginMinimumSeconds) : real;
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        _bar = new TimelineTransportBar(_window);
        _root.TryAddChild(_bar.Element, Dock.Top);

        _emptyText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 6, 8, 6),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };
        _root.TryAddChild(_emptyText, Dock.Top);

        // ADR-0280 (P10, P13): the timeline takes the keyboard focus on a click, and its subclass hands the keys of the transport to this panel.
        _timeline = new TimelineControl(_window, verticalScroll: true, preciseHitTest: true, trackRowHeight: CompactTrackRowHeight,
            rulerDragScrub: true, keepGrabOffset: true, trackChange: true, multiSelect: true)
        {
            TransportKeys = HandleTimelineKey,
            ItemRenderer = new CutsceneTimelineItemRenderer(),
            CornerHeaderText = "Rows",
            EditPolicy = new CutsceneTimelineEditPolicy { Owner = this },
            IsFocusable = true,
        };

        // The control calls the policy to align a drag only while the snapping is enabled: the policy aligns on the frames of the preview.
        _timeline.SnapSettings.IsEnabled = true;
        _timeline.SnapSettings.Mode = TimelineSnapMode.Frame;
        _timeline.SnapSettings.FrameRate = (float)CutsceneTimelineProjection.FramesPerSecond;
        _timeline.ContextMenuProvider = this;
        _timeline.ItemTimeEditCommitted += OnTimelineItemTimeEditCommitted;
        _timeline.ItemTrackChangeCommitted += OnTimelineItemTrackChangeCommitted;
        _timeline.SelectedItemsChanged += OnTimelineSelectedItemsChanged;
        _timeline.ItemsMoveCommitted += OnTimelineItemsMoveCommitted;
        _timeline.ItemsDeleteRequested += OnTimelineItemsDeleteRequested;
        _timeline.ItemResizeCommitted += OnTimelineItemResizeCommitted;
        _timeline.DeleteRequested += OnTimelineDeleteRequested;
        _timeline.SelectedItemChanged += OnTimelineSelectedItemChanged;
        _timeline.TimeScrubbed += OnTimelineTimeScrubbed;

        // The last child of the dock panel fills what is left of the tab, so the control has a bounded height.
        _root.TryAddChild(_timeline, Dock.Left);
        _bar.Timeline = _timeline;
        BindTransport();

        Rebuild();
        return _root;
    }

    /// <summary>Attaches the panel to a cutscene document, or detaches it with null.</summary>
    public void SetEditorPanel(CutsceneAssetInspectorPanel? document)
    {
        if (ReferenceEquals(_document, document))
        {
            return;
        }

        if (_document != null)
        {
            _document.DocumentChanged -= OnDocumentChanged;
            _document.SelectionChanged -= OnDocumentSelectionChanged;
            _document.SelectedKeyChanged -= OnDocumentSelectedKeyChanged;
            _document.IsPlayPastDrawnLap = false;
        }

        _document = document;
        if (_document != null)
        {
            _document.DocumentChanged += OnDocumentChanged;
            _document.SelectionChanged += OnDocumentSelectionChanged;
            _document.SelectedKeyChanged += OnDocumentSelectedKeyChanged;
        }

        _itemIds.Clear();
        _actionsByItemId.Clear();
        _keyItemIds.Clear();
        _tracks.Clear();
        _trackRows.Clear();
        _fitPending = _document != null;
        _fitApplied = false;
        BindTransport();
        Rebuild();
    }

    /// <summary>Called once per frame: moves the playhead, fits the zoom and reveals the selection once the layout is there; rebuilds only when a new measure arrived.</summary>
    public void Update()
    {
        if (_timeline == null)
        {
            return;
        }

        RefreshExtras();
        _bar!.Update();
        if (_document == null)
        {
            return;
        }

        var preview = _document.Preview;
        if (preview != null && preview.TimingsVersion != _lastTimingsVersion)
        {
            RefreshTimes();
        }

        // The playhead stays where the play stopped, ended or was moved; the view only follows an advancing play.
        double elapsed = preview?.ElapsedSeconds ?? 0d;
        _playhead = (float)_layout.MapPlayTime(elapsed);
        _document.IsPlayPastDrawnLap = preview is { IsPlaying: true } && _layout.IsPastDrawnLap(elapsed);
        _timeline.SetCurrentTimeSeconds(_playhead);
        if (preview != null && preview.Status is CutscenePreviewStatus.Playing or CutscenePreviewStatus.Seeking)
        {
            _timeline.EnsureTimeVisible(_playhead);
        }

        UpdateFit();
        UpdateReveal();
    }

    /// <summary>
    /// Fits the zoom to the projection once the control has a width: when the panel is bound to a document, and again while the
    /// width changes and the user has not zoomed since. A rebuild for the same document keeps the zoom.
    /// </summary>
    private void UpdateFit()
    {
        var timeline = _timeline!;
        if (timeline.Model == null || timeline.Visibility != Visibility.Visible)
        {
            return;
        }

        float width = timeline.VisibleTimeAreaWidth;
        if (width <= 0f)
        {
            return;
        }

        if (!_fitPending)
        {
            bool userZoomed = Math.Abs(timeline.PixelsPerSecond - _fitPixelsPerSecond) > 0.01f;
            if (!_fitApplied || userZoomed || Math.Abs(width - _fitWidth) < 0.5f)
            {
                return;
            }
        }

        if (timeline.FitTimeToWidth(GetContentSeconds(timeline.Model), FitMarginFraction))
        {
            _fitPending = false;
            _fitApplied = true;
            _fitWidth = width;
            _fitPixelsPerSecond = timeline.PixelsPerSecond;
        }
    }

    // The fit reads the duration of the model, the room of P7 included when there is one, so that all the content the control
    // can scroll to is inside the visible width and no horizontal scroll bar appears; the playhead and the seeks keep the real duration.
    private static float GetContentSeconds(TimelineModel model)
    {
        float seconds = model.DurationSeconds;
        for (int index = 0; index < model.Items.Count; index++)
        {
            var item = model.Items[index];
            seconds = Math.Max(seconds, item.StartTime + item.Duration);
        }

        return seconds;
    }

    private void UpdateReveal()
    {
        if (_revealTrackId == Guid.Empty)
        {
            return;
        }

        if (_revealDelay > 0)
        {
            _revealDelay--;
            return;
        }

        var timeline = _timeline!;
        if (timeline.TrackAreaViewportHeight <= 0)
        {
            return;
        }

        timeline.EnsureTrackVisible(_revealTrackId);
        _revealTrackId = Guid.Empty;
    }

    /// <summary>Appends the state shown by the timeline, one line per fact, for the automation diagnostics.</summary>
    public void AppendAutomationState(StringBuilder builder)
    {
        var preview = _document?.Preview;
        bool playing = preview != null && preview.IsPlaying;
        double elapsed = preview?.ElapsedSeconds ?? 0d;
        long frames = preview?.ElapsedFrames ?? 0;
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Cutscene timeline (attached: {_document != null}, playing: {playing}):"));
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Play time: {elapsed:0.000} s, {frames} frames; playhead: {_playhead:0.000} s; total duration: {_layout.DurationSeconds:0.###} s"));
        builder.AppendLine($"  - Transport text: {_document?.TransportText}");
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Last seek request from the ruler: {(_lastSeekRequestSeconds.HasValue ? _lastSeekRequestSeconds.Value.ToString("0.000", CultureInfo.InvariantCulture) + " s" : "<none>")} (accepted: {_lastSeekRequestAccepted})"));

        var root = _document?.LoadedCutsceneAsset?.RootAction;
        var model = _timeline?.Model;
        int trackCount = model?.Tracks.Count ?? 0;
        int itemCount = model?.Items.Count ?? 0;
        builder.AppendLine($"  - Tracks: {trackCount}, items: {itemCount}");
        if (model != null)
        {
            var trackIndexes = new Dictionary<Guid, int>();
            for (int index = 0; index < model.Tracks.Count; index++)
            {
                trackIndexes[model.Tracks[index].Id] = index;
            }

            for (int index = 0; index < model.Items.Count; index++)
            {
                var item = model.Items[index];
                trackIndexes.TryGetValue(item.TrackId, out int trackIndex);
                var info = item.Source as CutsceneTimelineItemInfo;
                string state = info == null ? "?" : info.Item.IsMeasured ? "measured" : info.Item.IsEstimated ? "estimated" : "exact";
                string shape = info == null ? item.Kind.ToString() : info.Item.Shape.ToString();
                builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"  - Item track {trackIndex} '{model.Tracks[trackIndex].Label}' | {item.DisplayName} | start {item.StartTime:0.###} s | duration {item.Duration:0.###} s | {shape} | {state}{(info is { Item.IsPicked: false } ? ", not picked" : string.Empty)} | {DescribeDragRule(root, info)}"));
            }
        }

        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Last drop: {(_lastPlaceRequestSeconds.HasValue ? _lastPlaceRequestSeconds.Value.ToString("0.000", CultureInfo.InvariantCulture) + " s" : "<none>")}; refusal: {_lastPlaceRefusal ?? "<none>"}"));
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  - Last row change: {_lastRetargetRequest ?? "<none>"}; refusal: {_lastRetargetRefusal ?? "<none>"}"));
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  - Other selected actions: {_extraSelectedActions.Count}; last group move refusal: {_lastGroupMoveRefusal ?? "<none>"}"));
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Last resize: {(_lastResizeRequestSeconds.HasValue ? _lastResizeRequestSeconds.Value.ToString("0.000", CultureInfo.InvariantCulture) + " s" : "<none>")}; refusal: {_lastResizeRefusal ?? "<none>"}"));
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Last key request: {DescribeKeyRequest(_lastKeyRequest)}"));
        builder.AppendLine($"  - Last delete: refusal: {_lastDeleteRefusal ?? "<none>"}");
        builder.AppendLine($"  - Playhead is a snap target: {IsPlayheadSnapTarget}");
        if (root != null)
        {
            AppendParallelStarts(builder, root, "root_action");
        }

        string selected = "<none>";
        var selectedId = _timeline?.ViewState.SelectedItemId;
        if (selectedId.HasValue && model != null)
        {
            for (int index = 0; index < model.Items.Count; index++)
            {
                if (model.Items[index].Id == selectedId.Value)
                {
                    selected = model.Items[index].DisplayName;
                    break;
                }
            }
        }

        builder.AppendLine($"  - Selected item: {selected}");
        builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  - Track area: viewport {_timeline?.TrackAreaViewportHeight ?? 0} px, content {_timeline?.TrackAreaContentHeight ?? 0} px, overflow: {(_timeline?.TrackAreaContentHeight ?? 0) > (_timeline?.TrackAreaViewportHeight ?? 0)}, vertical bar shown: {_timeline?.IsVerticalScrollBarVisible ?? false}, scroll {_timeline?.ScrollY ?? 0f:0.#}"));
    }

    private static string DescribeKeyRequest(CutsceneTimelineKeyRequest? request)
    {
        if (request == null)
        {
            return "<none>";
        }

        string target = request.TargetSeconds.HasValue
            ? request.TargetSeconds.Value.ToString("0.000", CultureInfo.InvariantCulture) + " s"
            : "<none>";
        return string.Create(CultureInfo.InvariantCulture,
            $"{request.Action}; target: {target}; accepted: {request.Accepted}; refusal: {request.Refusal ?? "<none>"}");
    }

    // The diagnostics of an item: what dragging it does (P5) and the lowest time it can be dragged to.
    private static string DescribeDragRule(CutsceneActionData? root, CutsceneTimelineItemInfo? info)
    {
        if (root == null || info == null)
        {
            return "drag: unknown";
        }

        var rule = CutscenePlacement.Resolve(root, info.Item);
        switch (rule.Kind)
        {
            case CutscenePlacementKind.ChangeAt:
                return string.Create(CultureInfo.InvariantCulture,
                    $"drag: changes the At {CutsceneActionTree.GetPath(root, rule.At!)} (seconds {rule.At!.Seconds:0.###}); lowest {info.LowestInstantSeconds:0.###} s");
            case CutscenePlacementKind.WrapInAt:
                return string.Create(CultureInfo.InvariantCulture,
                    $"drag: wraps {CutsceneActionTree.GetPath(root, rule.Node!)} in an At (in the Parallel {CutsceneActionTree.GetPath(root, rule.Parallel!)}); lowest {info.LowestInstantSeconds:0.###} s");
            default:
                return "drag: none";
        }
    }

    // One line per Parallel of the tree: the time at which it starts in the timeline.
    private void AppendParallelStarts(StringBuilder builder, CutsceneActionData action, string path)
    {
        if (action is ParallelCutsceneActionData)
        {
            string start = _layout.TryGetContainerStart(action, out double startSeconds)
                ? startSeconds.ToString("0.###", CultureInfo.InvariantCulture) + " s"
                : "<not in the timeline>";
            builder.AppendLine($"  - Parallel {path} starts at {start}");
        }

        var children = CutsceneActionCatalog.GetChildren(action);
        for (int index = 0; index < children.Count; index++)
        {
            AppendParallelStarts(builder, children[index], $"{path}.actions[{index}]");
        }
    }

    private void OnDocumentChanged(CutsceneAssetInspectorPanel document)
    {
        Rebuild();
    }

    private void OnDocumentSelectionChanged(CutsceneAssetInspectorPanel document)
    {
        if (_syncingSelection)
        {
            return;
        }

        // ADR-0314 (P8): a selection made elsewhere (the tree, the Inspector) leaves the group, unless it picks one of its actions.
        var selected = document.SelectedAction;
        if (selected == null || !_extraSelectedActions.Remove(selected))
        {
            _extraSelectedActions.Clear();
        }

        SelectDocumentActionInTimeline();
    }

    private void OnDocumentSelectedKeyChanged(CutsceneAssetInspectorPanel document)
    {
        if (!_syncingSelection)
        {
            SelectDocumentActionInTimeline();
        }
    }

    private void OnTimelineSelectedItemsChanged(IReadOnlyList<TimelineItem> items)
    {
        // The first item is the one of the document (OnTimelineSelectedItemChanged selects it); the others are kept here, by action.
        if (_syncingSelection)
        {
            return;
        }

        _extraSelectedActions.Clear();
        for (int index = 1; index < items.Count; index++)
        {
            if (items[index].Source is CutsceneTimelineItemInfo info && !_extraSelectedActions.Contains(info.Item.Action))
            {
                _extraSelectedActions.Add(info.Item.Action);
            }
        }
    }

    private List<CutsceneActionData> GetActions(IReadOnlyList<TimelineItem> items)
    {
        var actions = new List<CutsceneActionData>(items.Count);
        foreach (var item in items)
        {
            if (item.Source is CutsceneTimelineItemInfo info && !actions.Contains(info.Item.Action))
            {
                actions.Add(info.Item.Action);
            }
        }

        return actions;
    }

    private void OnTimelineItemsMoveCommitted(IReadOnlyList<TimelineItem> items, float offsetSeconds)
    {
        // ADR-0314 (P8): every selected action moves by the same offset, as one entry, or nothing moves and the refusal names the action.
        if (_document == null)
        {
            return;
        }

        _lastGroupMoveRefusal = _document.MoveActionsBy(GetActions(items), offsetSeconds);
        if (_lastGroupMoveRefusal != null)
        {
            Logs.WriteWarning(_lastGroupMoveRefusal);
        }
    }

    private void OnTimelineItemsDeleteRequested(IReadOnlyList<TimelineItem> items)
    {
        if (_document == null)
        {
            _lastDeleteRefusal = "No cutscene is open.";
            return;
        }

        var actions = GetActions(items);
        if (actions.Count == 0)
        {
            // Only keys are selected: the delete key removes the first one, as keys are edited one at a time.
            foreach (var item in items)
            {
                if (item.Source is CutsceneTimelineKeyInfo key)
                {
                    _lastDeleteRefusal = _document.RemoveKey(key.Key.Key);
                    return;
                }
            }
        }

        _lastDeleteRefusal = _document.RemoveActions(actions);
        if (_lastDeleteRefusal == null)
        {
            _extraSelectedActions.Clear();
        }
    }

    private void OnTimelineSelectedItemChanged(TimelineItem? item)
    {
        // A click in the empty space clears the control's selection but not the document's (ADR-0137).
        if (_syncingSelection || item == null || _document == null)
        {
            return;
        }

        if (item.Source is CutsceneTimelineKeyInfo key)
        {
            _syncingSelection = true;
            try
            {
                _document.SelectKey(key.Key.Key);
            }
            finally
            {
                _syncingSelection = false;
            }

            return;
        }

        if (item.Source is not CutsceneTimelineItemInfo info)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            _document.SelectAction(info.Item.Action);
            _document.SelectKey(null);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    /// <summary>
    /// The time of a key released at <paramref name="seconds"/> of the cutscene, counted from the start of its action. The control
    /// gives a <see cref="float"/>: far from the start, a time on a frame would not come out exactly, so it is put back on it.
    /// </summary>
    internal static double GetKeyTime(float seconds, double actionStartSeconds)
    {
        double time = seconds - actionStartSeconds;
        double onFrame = Math.Round(time * 60d) / 60d;
        return Math.Abs(time - onFrame) < 1e-4 ? onFrame : time;
    }

    private void OnTimelineItemTimeEditCommitted(TimelineItem item, float seconds)
    {
        // The control has bounded and aligned the time; the document converts it by difference into the delay of an At (P6) and
        // refuses what the rule does not allow, in which case nothing changes and the item is drawn at its place by the next model.
        if (_document != null && item.Source is CutsceneTimelineKeyInfo key)
        {
            // Only the time of the key changes, and it is chosen.
            _lastPlaceRequestSeconds = seconds;
            _lastPlaceRefusal = _document.MoveKey(key.Key.Key, GetKeyTime(seconds, key.Key.ActionStartSeconds));
            _document.SelectKey(key.Key.Key);
            return;
        }

        if (_document == null || item.Source is not CutsceneTimelineItemInfo info)
        {
            return;
        }

        _lastPlaceRequestSeconds = seconds;
        _lastPlaceRefusal = _document.PlaceActionAt(info.Item.Action, seconds);
    }

    private void OnTimelineItemTrackChangeCommitted(TimelineItem item, TimelineTrack track, float seconds)
    {
        // A key has no other row: a release on one is a change of its time (ADR-0638).
        if (item.Source is CutsceneTimelineKeyInfo)
        {
            OnTimelineItemTimeEditCommitted(item, seconds);
            return;
        }

        // ADR-0314 (P6): a drop on a role row or a named entity row gives the action that role or entity, and places its time by the
        // same entry; a drop on a row of a kind (Flow, Screen, Audio...) is refused and changes nothing.
        if (_document == null || item.Source is not CutsceneTimelineItemInfo info)
        {
            return;
        }

        _lastRetargetRequest = null;
        if (!_rowsByTrackId.TryGetValue(track.Id, out var row)
            || row.Kind is not (CutsceneTimelineRowKind.Role or CutsceneTimelineRowKind.Entity)
            || string.IsNullOrEmpty(row.EntityName))
        {
            _lastRetargetRefusal = $"Only a role row or an entity row can receive an action, not '{row?.Label ?? track.Label}'.";
            Logs.WriteWarning(_lastRetargetRefusal);
            return;
        }

        _lastRetargetRequest = row.EntityName;
        _lastRetargetRefusal = _document.RetargetActionAt(info.Item.Action, row.EntityName, seconds);
        if (_lastRetargetRefusal != null)
        {
            Logs.WriteWarning(_lastRetargetRefusal);
        }
    }

    private void OnTimelineItemResizeCommitted(TimelineItem item, float startSeconds, float durationSeconds)
    {
        // Only the right edge is resized: the start stays. The document aligns the duration on the frames and writes it in the
        // declared property of the action; a refusal changes nothing and the bar is drawn at its place by the next model.
        if (_document == null || item.Source is not CutsceneTimelineItemInfo info)
        {
            return;
        }

        _lastResizeRequestSeconds = durationSeconds;
        _lastResizeRefusal = _document.ResizeActionTo(info.Item.Action, durationSeconds);
    }

    private void OnTimelineDeleteRequested(TimelineItem item)
    {
        // The delete key removes the action of the selected item, by the operation the outliner uses; a refusal changes nothing.
        if (_document != null && item.Source is CutsceneTimelineKeyInfo key)
        {
            _lastDeleteRefusal = _document.RemoveKey(key.Key.Key);
            return;
        }

        if (_document == null || item.Source is not CutsceneTimelineItemInfo info)
        {
            _lastDeleteRefusal = "No cutscene is open.";
            return;
        }

        _syncingSelection = true;
        try
        {
            _document.SelectAction(info.Item.Action);
        }
        finally
        {
            _syncingSelection = false;
        }

        _lastDeleteRefusal = _document.RemoveSelectedAction();
    }

    /// <summary>
    /// Applies a key of the timeline (ADR-0280, P12 and P14): the space bar plays or pauses, Home goes to 0, End goes to the end of
    /// the timeline, the right and left arrows step one frame forward and back, and Alt with an arrow moves the selected clip by one
    /// frame. One press, one request; the request is kept in <see cref="LastKeyRequest"/>. Returns true for every key of this list,
    /// whether the document accepts the request or not, so that the timeline keeps the focus; false for any other key.
    /// </summary>
    internal bool HandleTimelineKey(Keys key, bool altDown)
    {
        switch (key)
        {
            case Keys.Space:
                _lastKeyRequest = RequestPlayPause();
                return true;
            case Keys.Home:
                _lastKeyRequest = RequestGoToStart();
                return true;
            case Keys.End:
                _lastKeyRequest = RequestSeek(CutsceneTimelineKeyAction.GoToEnd, _layout.DurationSeconds);
                return true;
            case Keys.Right:
                _lastKeyRequest = altDown ? RequestNudge(1) : RequestStep(1);
                return true;
            case Keys.Left:
                _lastKeyRequest = altDown ? RequestNudge(-1) : RequestStep(-1);
                return true;
            default:
                return false;
        }
    }

    private CutsceneTimelineKeyRequest RequestPlayPause()
    {
        const CutsceneTimelineKeyAction kind = CutsceneTimelineKeyAction.PlayPause;
        if (_document == null)
        {
            return new CutsceneTimelineKeyRequest(kind, null, false, NoDocumentMessage);
        }

        return _document.TogglePreviewPlayback()
            ? new CutsceneTimelineKeyRequest(kind, null, true, null)
            : new CutsceneTimelineKeyRequest(kind, null, false, NoPreviewMessage);
    }

    private CutsceneTimelineKeyRequest RequestSeek(CutsceneTimelineKeyAction kind, double seconds)
    {
        if (_document == null)
        {
            return new CutsceneTimelineKeyRequest(kind, seconds, false, NoDocumentMessage);
        }

        return _document.SeekPreview(seconds)
            ? new CutsceneTimelineKeyRequest(kind, seconds, true, null)
            : new CutsceneTimelineKeyRequest(kind, seconds, false, NoPreviewMessage);
    }

    // The same request as the start button of the bar: the preview world goes back to its state before any play (ADR-0550).
    private CutsceneTimelineKeyRequest RequestGoToStart()
    {
        const CutsceneTimelineKeyAction kind = CutsceneTimelineKeyAction.GoToStart;
        if (_document == null)
        {
            return new CutsceneTimelineKeyRequest(kind, 0d, false, NoDocumentMessage);
        }

        return _document.StopPreview()
            ? new CutsceneTimelineKeyRequest(kind, 0d, true, null)
            : new CutsceneTimelineKeyRequest(kind, 0d, false, NoPreviewMessage);
    }

    // The same requests as the previous and next image buttons of the bar.
    private CutsceneTimelineKeyRequest RequestStep(int frames)
    {
        var kind = frames > 0 ? CutsceneTimelineKeyAction.StepForward : CutsceneTimelineKeyAction.StepBack;
        double target = Math.Max(0d, _playhead + (frames * (double)CutscenePreviewTransport.StepSeconds));
        if (_document == null)
        {
            return new CutsceneTimelineKeyRequest(kind, target, false, NoDocumentMessage);
        }

        bool accepted = frames > 0 ? _document.StepPreviewForward() : _document.StepPreviewBack();
        string? refusal = accepted ? null : NoPreviewMessage;
        return new CutsceneTimelineKeyRequest(kind, target, accepted, refusal);
    }

    // P14: the selected clip moves by one frame through the placement of the document, one history entry; below its lowest instant nothing is called.
    private CutsceneTimelineKeyRequest RequestNudge(int frames)
    {
        var kind = frames > 0 ? CutsceneTimelineKeyAction.NudgeForward : CutsceneTimelineKeyAction.NudgeBack;
        if (_document == null)
        {
            return new CutsceneTimelineKeyRequest(kind, null, false, NoDocumentMessage);
        }

        if (GetSelectedItemInfo() is not { } info)
        {
            return new CutsceneTimelineKeyRequest(kind, null, false, "No action is selected in the timeline.");
        }

        if (!info.CanDrag)
        {
            return new CutsceneTimelineKeyRequest(kind, null, false, "This action cannot be placed in time.");
        }

        double target = info.Item.StartSeconds + (frames / CutscenePlacement.FramesPerSecond);
        if (target < info.LowestInstantSeconds - NudgeEpsilonSeconds)
        {
            return new CutsceneTimelineKeyRequest(kind, target, false, "The clip cannot start before the lowest instant of its container.");
        }

        string? refusal = _document.PlaceActionAt(info.Item.Action, target);
        return new CutsceneTimelineKeyRequest(kind, target, refusal == null, refusal);
    }

    private CutsceneTimelineItemInfo? GetSelectedItemInfo()
    {
        var selectedId = _timeline?.ViewState.SelectedItemId;
        var model = _timeline?.Model;
        if (!selectedId.HasValue || model == null)
        {
            return null;
        }

        for (int index = 0; index < model.Items.Count; index++)
        {
            if (model.Items[index].Id == selectedId.Value)
            {
                return model.Items[index].Source as CutsceneTimelineItemInfo;
            }
        }

        return null;
    }

    /// <summary>The entity of a role or entity row, the one an action added on it gets (ADR-0314, P9); null for any other row.</summary>
    internal string? GetRowEntity(TimelineTrack? track)
    {
        return track != null
               && _rowsByTrackId.TryGetValue(track.Id, out var row)
               && row.Kind is CutsceneTimelineRowKind.Role or CutsceneTimelineRowKind.Entity
            ? row.EntityName
            : null;
    }

    MGContextMenu? ITimelineContextMenuProvider.CreateContextMenu(TimelineControl timeline, TimelineTrack? track, TimelineItem? item, float cursorTime)
    {
        if (_document == null)
        {
            return null;
        }

        // The empty space offers "Add here" at the time of the cursor (ADR-0141), when the selection gives a Parallel to receive
        // the action; otherwise it has no menu. On a role or entity row the action is aimed at it (ADR-0314, P9).
        if (item == null)
        {
            return CutsceneActionMenu.CreateAddHere(_window, _document, cursorTime, null, GetRowEntity(track));
        }

        if (item.Source is CutsceneTimelineKeyInfo key)
        {
            var menu = new MGContextMenu(_window, string.Empty);
            menu.AddButton("Delete key", _ => _lastDeleteRefusal = _document?.RemoveKey(key.Key.Key));
            return menu;
        }

        // The structure operations act on an action, which an item stands for.
        if (item.Source is not CutsceneTimelineItemInfo info)
        {
            return null;
        }

        // The right click has already selected the item; doing it again is without effect, and it keeps the menu right
        // when the provider is asked without that click.
        _syncingSelection = true;
        try
        {
            _document.SelectAction(info.Item.Action);
        }
        finally
        {
            _syncingSelection = false;
        }

        return CutsceneActionMenu.Create(_window, _document, null);
    }

    MGContextMenu? ITimelineContextMenuProvider.CreateTrackHeaderContextMenu(TimelineControl timeline, TimelineTrack track)
    {
        return null;
    }

    /// <summary>
    /// True when a dragged or resized edge may snap to the playhead: the document has no preview, no play runs, or the play is
    /// paused (a click in the ruler leaves it paused). False while the preview plays or seeks, since the playhead then moves.
    /// </summary>
    internal bool IsPlayheadSnapTarget
    {
        get
        {
            var preview = _document?.Preview;
            return preview == null || CutscenePreviewTransport.IsPlayheadAtRest(preview.IsPlaying, preview.TransportMode);
        }
    }

    /// <summary>
    /// Fills <paramref name="candidates"/> with the times the dragged edge of <paramref name="item"/> may snap to, and gives the
    /// snapping threshold in seconds at the current zoom (ADR-0280, P6): the start and the end of the other items, and the playhead
    /// when it is at rest (<see cref="IsPlayheadSnapTarget"/>). False, with nothing filled, when there is no cutscene or the zoom
    /// is not known.
    /// </summary>
    internal bool TryCollectSnapCandidates(TimelineItem item, CutsceneTimelineItemInfo info, CutsceneSnapEdge edge, List<double> candidates, out double thresholdSeconds)
    {
        thresholdSeconds = 0d;
        var root = _document?.LoadedCutsceneAsset?.RootAction;
        float pixelsPerSecond = _timeline?.PixelsPerSecond ?? 0f;
        if (_timeline == null || root == null || !float.IsFinite(pixelsPerSecond) || pixelsPerSecond <= 0f)
        {
            return false;
        }

        double? playhead = IsPlayheadSnapTarget ? _timeline.CurrentTimeSeconds : null;
        CutsceneTimelineSnap.CollectCandidates(root, _layout, info.Item.Action, edge, playhead, candidates);
        thresholdSeconds = CutsceneTimelineEditPolicy.SnapThresholdPixels / pixelsPerSecond;
        return true;
    }

    // The playback bar (ADR-0550): the preview belongs to the document, the end of the cutscene to the projection shown here.
    private void BindTransport()
    {
        if (_timeline == null)
        {
            return;
        }

        ITimelineTransport? transport = _document == null ? null : this;
        _timeline.Transport = transport;
        _bar!.Transport = transport;
        RefreshExtras();
    }

    /// <summary>
    /// What only a cutscene adds to the bar: its sound and the inputs the play waits for. The buttons are rebuilt when the
    /// versions of the inputs change, never from a click: a button is not removed while its own click is handled.
    /// </summary>
    private void RefreshExtras()
    {
        if (_bar == null)
        {
            return;
        }

        var document = _document;
        var preview = document?.Preview;
        int version = preview?.ArmedInputVersion ?? -1;
        int signalVersion = preview?.SignalNamesVersion ?? -1;
        bool soundOn = document?.IsPreviewSoundOn ?? false;
        if (!ReferenceEquals(document, _extrasDocument) || version != _lastArmedInputVersion || signalVersion != _lastSignalNamesVersion)
        {
            _extrasDocument = document;
            _lastArmedInputVersion = version;
            _lastSignalNamesVersion = signalVersion;
            _soundButton = null;
            _bar.Extras.TryRemoveAll();
            if (document == null)
            {
                return;
            }

            AddKeysButton();
            if (preview == null)
            {
                return;
            }

            _shownSoundOn = soundOn;
            _soundButton = AddSoundButton(() => document.SetPreviewSound(!document.IsPreviewSoundOn));
            _soundButton.Show(soundOn);
            AddRestartButton(document.RestartPreview);
            var names = preview.ArmedInputNames;
            for (int index = 0; index < names.Count; index++)
            {
                string name = names[index];
                AddExtraButton(string.Concat("Press \"", name, "\""), () => document.SimulatePreviewInput(name));
            }

            // One button per signal the cutscene waits for (ADR-0344), as the game would send it.
            var signals = preview.SignalNames;
            for (int index = 0; index < signals.Count; index++)
            {
                string signal = signals[index];
                AddExtraButton(string.Concat("Signal \"", signal, "\""), () => document.SendPreviewSignal(signal));
            }
        }
        else if (_soundButton != null && soundOn != _shownSoundOn)
        {
            _shownSoundOn = soundOn;
            _soundButton.Show(soundOn);
        }
    }

    // ADR-0638: shows or hides the rows of the keys. The button stays: only its text and the model change.
    private void AddKeysButton()
    {
        MGTextBlock? text = null;
        text = AddExtraButton(_showKeys ? "Keys: on" : "Keys: off", () =>
        {
            SetShowKeys(!_showKeys);
            text!.Text = _showKeys ? "Keys: on" : "Keys: off";
            return true;
        });
    }

    /// <summary>What the Keys button does: shows or hides the rows of the keys.</summary>
    internal void SetShowKeys(bool show)
    {
        _showKeys = show;
        Rebuild();
    }

    private TimelineSoundButton AddSoundButton(Func<bool> onClick)
    {
        var button = new TimelineSoundButton(_window, () =>
        {
            onClick();
            _timeline?.Focus();
        });
        _bar!.AddExtra(button.Element);
        return button;
    }

    // Unlike Start, which goes back to time 0 with the same draws, Restart draws the random branches and delays again (ADR-0544).
    private void AddRestartButton(Action restart)
    {
        var button = (MGButton)AddExtraButton("Restart", () =>
        {
            restart();
            return true;
        }).Parent;
        var toolTip = new MGToolTip(_window, button, 0, 0);
        toolTip.SetContent(new MGTextBlock(_window, "Restart: play from the start with new random draws"));
        button.ToolTip = toolTip;
    }

    private MGTextBlock AddExtraButton(string label, Func<bool> onClick)
    {
        var text = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(label));
        var button = new MGButton(_window, _ =>
        {
            onClick();
            _timeline?.Focus();
        })
        {
            Padding = new Thickness(6, 0, 6, 0),
        };
        button.SetContent(text);
        _bar!.AddExtra(button);
        return text;
    }

    string? ITimelineTransport.UnavailableReason => _document is { HasPreview: true } ? null : NoPreviewMessage;

    TimelineTransportStatus ITimelineTransport.Status => _document?.PreviewStatus switch
    {
        CutscenePreviewStatus.Playing => TimelineTransportStatus.Playing,
        CutscenePreviewStatus.Seeking => TimelineTransportStatus.Seeking,
        _ => TimelineTransportStatus.Paused,
    };

    double ITimelineTransport.TimeSeconds => _document?.Preview?.ElapsedSeconds ?? 0d;

    double? ITimelineTransport.DurationSeconds => _layout.DurationSeconds > 0d ? _layout.DurationSeconds : null;

    double ITimelineTransport.FrameSeconds => CutscenePreviewTransport.StepSeconds;

    float ITimelineTransport.SeekProgress
        => _document?.Preview is { SeekTargetSeconds: > 0d } preview ? (float)(preview.ElapsedSeconds / preview.SeekTargetSeconds) : 0f;

    // A play that is over is started again by the document; a paused play goes on, even past the end the timeline knows.
    bool ITimelineTransport.IsAtEnd => false;

    bool ITimelineTransport.Loop => _document?.PreviewLoop ?? false;

    float ITimelineTransport.Speed => _document?.PreviewSpeed ?? CutscenePreviewTransport.NormalSpeed;

    void ITimelineTransport.TogglePlayPause() => _document?.TogglePreviewPlayback();

    void ITimelineTransport.GoToStart() => _document?.StopPreview();

    void ITimelineTransport.SeekTo(double seconds) => _document?.SeekPreview(seconds);

    void ITimelineTransport.StepFrame(int direction)
    {
        if (direction > 0)
        {
            _document?.StepPreviewForward();
        }
        else
        {
            _document?.StepPreviewBack();
        }
    }

    void ITimelineTransport.CancelSeek() => _document?.CancelPreviewSeek();

    void ITimelineTransport.SetLoop(bool loop) => _document?.SetPreviewLoop(loop);

    void ITimelineTransport.SetSpeed(float speed) => _document?.SetPreviewSpeed(speed);

    private void OnTimelineTimeScrubbed(float seconds)
    {
        // A click moves the preview to that time and leaves it paused there; without a preview the playhead goes back.
        float target = Math.Clamp(seconds, 0f, (float)_layout.DurationSeconds);
        _lastSeekRequestSeconds = target;
        _lastSeekRequestAccepted = _document != null && _document.SeekPreview(target);
        if (!_lastSeekRequestAccepted)
        {
            _timeline?.SetCurrentTimeSeconds(_playhead);
        }
    }

    private void SelectDocumentActionInTimeline()
    {
        if (_timeline == null)
        {
            return;
        }

        Guid? itemId = null;
        var action = _document?.SelectedAction;
        if (action != null && _itemIds.TryGetValue(action, out var ids))
        {
            // The action's own item first; a Repeat is shown by its lap.
            for (int index = 0; index < ids.Length && itemId == null; index++)
            {
                if (ids[index] != Guid.Empty && _actionsByItemId.ContainsKey(ids[index]))
                {
                    itemId = ids[index];
                }
            }
        }

        // A chosen key is shown on its own item, when the keys are shown.
        if (_document?.SelectedKey is { } chosenKey && _keyItemIds.TryGetValue(chosenKey, out Guid keyItemId))
        {
            itemId = keyItemId;
        }

        // ADR-0314 (P8): the other selected actions keep their items while they are still in the timeline.
        var extraIds = new List<Guid>(_extraSelectedActions.Count);
        if (itemId.HasValue)
        {
            _extraSelectedActions.RemoveAll(extra => !_itemIds.ContainsKey(extra) || ReferenceEquals(extra, action));
            foreach (var extra in _extraSelectedActions)
            {
                var extraItemIds = _itemIds[extra];
                for (int index = 0; index < extraItemIds.Length; index++)
                {
                    if (extraItemIds[index] != Guid.Empty && _actionsByItemId.ContainsKey(extraItemIds[index]))
                    {
                        extraIds.Add(extraItemIds[index]);
                        break;
                    }
                }
            }
        }
        else
        {
            _extraSelectedActions.Clear();
        }

        _syncingSelection = true;
        try
        {
            _timeline.SetSelectedItemIds(itemId, extraIds);
        }
        finally
        {
            _syncingSelection = false;
        }

        if (!itemId.HasValue)
        {
            // The control selects the first track by default: with nothing selected no row should look selected.
            _timeline.ClearSelectedTrack();
            _revealTrackId = Guid.Empty;
            return;
        }

        if (_timeline.Model != null)
        {
            var items = _timeline.Model.Items;
            for (int index = 0; index < items.Count; index++)
            {
                if (items[index].Id == itemId.Value)
                {
                    // Revealed by Update once the layout is available: before it the viewport has no height.
                    _revealTrackId = items[index].TrackId;
                    _revealDelay = RevealDelayFrames;
                    break;
                }
            }
        }
    }

    private void Rebuild()
    {
        Rebuild(null);
    }

    /// <summary>Rebuilds the structure and the times of the model, from <paramref name="layout"/> when one was just projected.</summary>
    private void Rebuild(CutsceneTimelineLayout? layout)
    {
        if (_timeline == null)
        {
            return;
        }

        var preview = _document?.Preview;
        _lastTimingsVersion = preview?.TimingsVersion ?? 0;

        var root = _document?.LoadedCutsceneAsset?.RootAction;
        if (_document == null || root == null)
        {
            _layout = CutsceneTimelineLayout.Empty;
            _itemIds.Clear();
            _actionsByItemId.Clear();
            _keyItemIds.Clear();
            _timeline.SetModel(null);
            ShowEmpty(_document == null ? "No cutscene is open." : "This cutscene has no action to show.");
            return;
        }

        _layout = layout ?? CutsceneTimelineProjection.Build(root, preview?.Timings.Durations, _document.TimelineClipDurations, preview?.SpritePositions, _document.LoadedCutsceneAsset?.Roles, preview?.Binding.EntityNames, preview?.RandomSeed ?? 0, _document.TimelineDialogues);
        _timeline.SetModel(BuildModel(_layout, root));
        ShowEmpty(_layout.Items.Count == 0 ? "This cutscene has no action to show." : null);
        SelectDocumentActionInTimeline();
    }

    /// <summary>
    /// A measure changed the times of the play (ADR-0310): the projection is made again, and when it keeps the structure of
    /// the model (same items, rows and shapes) only the times of the items are written; otherwise the model is rebuilt.
    /// </summary>
    private void RefreshTimes()
    {
        var preview = _document?.Preview;
        var root = _document?.LoadedCutsceneAsset?.RootAction;
        var model = _timeline?.Model;
        if (_timeline == null || preview == null || root == null || model == null)
        {
            Rebuild();
            return;
        }

        _lastTimingsVersion = preview.TimingsVersion;
        ApplyMeasuredLayout(CutsceneTimelineProjection.Build(root, preview.Timings.Durations, _document!.TimelineClipDurations, preview.SpritePositions, _document.LoadedCutsceneAsset?.Roles, preview.Binding.EntityNames, preview.RandomSeed, _document.TimelineDialogues));
    }

    /// <summary>
    /// Shows a projection made after a measure: only the times when it keeps the structure of the model, else a rebuild.
    /// True when only the times were written.
    /// </summary>
    internal bool ApplyMeasuredLayout(CutsceneTimelineLayout layout)
    {
        var model = _timeline?.Model;
        if (_timeline == null || model == null || !HasSameStructure(model, layout))
        {
            Rebuild(layout);
            return false;
        }

        _layout = layout;
        ApplyTimes(model, layout);
        _timeline.NotifyItemTimesChanged();
        return true;
    }

    /// <summary>Rebuilds the structure and the times from a projection (tests: the reference of <see cref="ApplyMeasuredLayout"/>).</summary>
    internal void RebuildFrom(CutsceneTimelineLayout layout)
    {
        Rebuild(layout);
    }

    /// <summary>True when <paramref name="layout"/> makes the same items as the model: the same rows, and item by item the same action, role, shape, row, sub-row and label.</summary>
    private bool HasSameStructure(TimelineModel model, CutsceneTimelineLayout layout)
    {
        var items = layout.Items;
        int keyCount = _showKeys ? layout.Keys.Count : 0;
        if (model.Items.Count != items.Count + keyCount || !HasSameRows(layout))
        {
            return false;
        }

        for (int index = 0; index < keyCount; index++)
        {
            CutsceneTimelineKey key = layout.Keys[index];
            if (model.Items[items.Count + index].Source is not CutsceneTimelineKeyInfo info
                || info.Key.Key != key.Key
                || info.Key.RowIndex != key.RowIndex
                || info.Key.IsPicked != key.IsPicked)
            {
                return false;
            }
        }

        for (int index = 0; index < items.Count; index++)
        {
            var source = items[index];
            if (model.Items[index].Source is not CutsceneTimelineItemInfo info)
            {
                return false;
            }

            var built = info.Item;
            if (!ReferenceEquals(built.Action, source.Action)
                || built.Role != source.Role
                || built.Shape != source.Shape
                || built.RowIndex != source.RowIndex
                || built.SubRow != source.SubRow
                || built.IsPrimary != source.IsPrimary
                || built.IsPicked != source.IsPicked
                || !string.Equals(built.Label, source.Label, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Writes the times of the items of the model from the projection, item by item in the order of the projection: start,
    /// duration, tooltip, the projected item and the lowest instant of a drag, then the total duration and the room of
    /// every label. The rebuild of the structure and the refresh of the times both use it.
    /// </summary>
    private void ApplyTimes(TimelineModel model, CutsceneTimelineLayout layout)
    {
        var items = layout.Items;
        for (int index = 0; index < items.Count; index++)
        {
            var source = items[index];
            var timelineItem = model.Items[index];
            var info = (CutsceneTimelineItemInfo)timelineItem.Source!;
            var rule = info.PlacementRule;

            float duration = (float)source.DurationSeconds;
            switch (source.Shape)
            {
                case CutsceneTimelineItemShape.Marker:
                    duration = 0f;
                    break;
                case CutsceneTimelineItemShape.OpenBar:
                    duration = Math.Max((float)(layout.DurationSeconds - source.StartSeconds), EmptyOpenBarSeconds);
                    break;
            }

            timelineItem.StartTime = (float)source.StartSeconds;
            timelineItem.Duration = duration;
            timelineItem.ToolTipText = string.Create(CultureInfo.InvariantCulture, $"{source.Summary}\nStart {source.StartSeconds:0.###} s, duration {source.DurationSeconds:0.###} s{(source.IsEstimated && !source.IsMeasured ? " (estimated)" : string.Empty)}{GetRandomToolTip(source)}{GetDragToolTip(rule)}{(timelineItem.CanChangeTrack ? "\nDrag to another row: changes its entity, keeps its time." : string.Empty)}");
            info.Item = source;
            info.LowestInstantSeconds = rule.CanDrag
                ? (float)CutscenePlacement.LowestInstant(rule.Kind == CutscenePlacementKind.ChangeAt ? rule.At!.Seconds : 0d, source.StartSeconds)
                : 0f;
        }

        if (_showKeys)
        {
            ApplyKeyTimes(model, layout);
        }

        // P7: the room after the end serves only to drag an item later than it.
        model.DurationSeconds = (float)GetDisplayedDuration(layout.DurationSeconds, _hasDraggableItem);

        // Labels never meet (CutsceneTimelineLabelRoom): a marker has room up to the next item of its track and none on a bar;
        // a bar label starts after a marker drawn on its start and ends before a marker drawn over it.
        _labelRoom.Compute(model.Items);
        for (int index = 0; index < items.Count; index++)
        {
            var info = (CutsceneTimelineItemInfo)model.Items[index].Source!;
            info.NextStartSeconds = _labelRoom.GetNextStartSeconds(index);
            info.LabelInset = _labelRoom.GetLabelInset(index);
            info.LabelEndSeconds = _labelRoom.GetLabelEndSeconds(index);
        }
    }

    // The keys follow the items of the actions in the model, in the order of the projection, which groups them by action and kind:
    // the neighbours of a key, which bound its drag, are next to it.
    private static void ApplyKeyTimes(TimelineModel model, CutsceneTimelineLayout layout)
    {
        var keys = layout.Keys;
        for (int index = 0; index < keys.Count; index++)
        {
            CutsceneTimelineKey key = keys[index];
            var timelineItem = model.Items[layout.Items.Count + index];
            var info = (CutsceneTimelineKeyInfo)timelineItem.Source!;
            info.Key = key;

            double lowest = key.ActionStartSeconds;
            if (index > 0 && IsSameTrack(keys[index - 1].Key, key.Key))
            {
                lowest = keys[index - 1].Seconds + FollowPathEditing.MinimumGapSeconds;
            }

            double highest = index + 1 < keys.Count && IsSameTrack(keys[index + 1].Key, key.Key)
                ? keys[index + 1].Seconds - FollowPathEditing.MinimumGapSeconds
                : float.MaxValue;

            // Neighbours closer than the gap leave the key where it is.
            info.LowestSeconds = (float)(lowest > highest ? key.Seconds : lowest);
            info.HighestSeconds = (float)(lowest > highest ? key.Seconds : highest);

            timelineItem.StartTime = (float)key.Seconds;
            timelineItem.ToolTipText = string.Create(CultureInfo.InvariantCulture,
                $"{timelineItem.DisplayName}\nAt {key.Seconds:0.###} s, {key.Seconds - key.ActionStartSeconds:0.###} s after the start of its action.\nDrag in time: changes its time only.");
        }
    }

    private static bool IsSameTrack(CutsceneMovementKey left, CutsceneMovementKey right)
        => ReferenceEquals(left.Action, right.Action) && left.Kind == right.Kind;

    private static string GetKeyRowLabel(CutsceneMovementKeyKind kind) => kind switch
    {
        CutsceneMovementKeyKind.Point => "  points",
        CutsceneMovementKeyKind.Position => "  position",
        CutsceneMovementKeyKind.Rotation => "  rotation",
        _ => "  scale",
    };

    // The rows of the model: those of the projection, each followed by one row per kind of key of its actions (ADR-0638). They
    // depend on the cutscene and the Keys button only, never on the selection.
    private List<(string Label, int SubRowCount, int RowIndex, CutsceneMovementKeyKind? Kind)> GetDisplayRows(CutsceneTimelineLayout layout)
    {
        var rows = new List<(string, int, int, CutsceneMovementKeyKind?)>(layout.Rows.Count);
        for (int rowIndex = 0; rowIndex < layout.Rows.Count; rowIndex++)
        {
            rows.Add((layout.Rows[rowIndex].Label, layout.Rows[rowIndex].SubRowCount, rowIndex, null));
            if (!_showKeys)
            {
                continue;
            }

            for (var kind = CutsceneMovementKeyKind.Point; kind <= CutsceneMovementKeyKind.Scale; kind++)
            {
                for (int index = 0; index < layout.Keys.Count; index++)
                {
                    if (layout.Keys[index].RowIndex == rowIndex && layout.Keys[index].Key.Kind == kind)
                    {
                        rows.Add((GetKeyRowLabel(kind), 1, rowIndex, kind));
                        break;
                    }
                }
            }
        }

        return rows;
    }

    private void ShowEmpty(string? message)
    {
        if (_emptyText != null)
        {
            _emptyText.Text = message ?? string.Empty;
            _emptyText.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (_timeline != null)
        {
            _timeline.Visibility = message == null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private TimelineModel BuildModel(CutsceneTimelineLayout layout, CutsceneActionData root)
    {
        var model = new TimelineModel
        {
            DurationSeconds = (float)layout.DurationSeconds,
            TimeUnit = TimelineTimeUnit.Seconds,
            FrameRate = (float)CutsceneTimelineProjection.FramesPerSecond,
        };

        // One track per sub-row: the control draws one row per track. The tracks of the previous model are kept while the
        // rows are the same, so that their header rows are kept too (TimelineTrackHeaderPanel.RefreshRows).
        bool sameRows = HasSameRows(layout);
        if (!sameRows)
        {
            _tracks.Clear();
            _trackRows.Clear();
        }

        _rowsByTrackId.Clear();
        var trackIds = new Guid[layout.Rows.Count][];
        var keyTrackIds = new Dictionary<(int RowIndex, CutsceneMovementKeyKind Kind), Guid>();
        int trackIndex = 0;
        foreach (var display in GetDisplayRows(layout))
        {
            var ids = new Guid[display.SubRowCount];
            for (int sub = 0; sub < ids.Length; sub++)
            {
                TimelineTrack track;
                if (sameRows)
                {
                    track = _tracks[trackIndex];
                }
                else
                {
                    track = new TimelineTrack
                    {
                        Label = sub == 0 ? display.Label : string.Empty,
                        IsEditable = false,
                    };
                    _tracks.Add(track);
                }

                trackIndex++;
                ids[sub] = track.Id;
                _rowsByTrackId[track.Id] = layout.Rows[display.RowIndex];
                model.Tracks.Add(track);
            }

            if (!sameRows)
            {
                _trackRows.Add((display.Label, display.SubRowCount));
            }

            if (display.Kind is { } kind)
            {
                keyTrackIds[(display.RowIndex, kind)] = ids[0];
            }
            else
            {
                trackIds[display.RowIndex] = ids;
            }
        }

        var previousIds = new Dictionary<CutsceneActionData, Guid[]>(_itemIds, ReferenceEqualityComparer.Instance);
        _itemIds.Clear();
        _actionsByItemId.Clear();

        var items = layout.Items;
        bool hasDraggableItem = false;
        var parents = new CutsceneActionParentIndex(root);
        for (int index = 0; index < items.Count; index++)
        {
            var source = items[index];
            var row = layout.Rows[source.RowIndex];
            int subRow = Math.Min(source.SubRow, trackIds[source.RowIndex].Length - 1);

            TimelineItemKind kind = source.Shape switch
            {
                CutsceneTimelineItemShape.Marker => TimelineItemKind.Instant,
                CutsceneTimelineItemShape.Range => TimelineItemKind.Range,
                _ => TimelineItemKind.Duration,
            };

            // P5: only the item the placement rule allows is dragged, in time only: it does not change track.
            var rule = CutscenePlacement.Resolve(parents, source);
            bool canDrag = rule.CanDrag;
            hasDraggableItem |= canDrag;

            // ADR-0280: every primary item is editable (the delete key and the resize reach it); CanMove and CanResizeEnd say alone
            // what is dragged and what is resized. Only the bar of an action that declares a duration is resized, by its right edge.
            // ADR-0314 (P7): the bar of a PlayClip that does not loop is resized too, to change its speed; the flag depends on the type
            // and loop only, not on the clip length, so that it stays right when only the times are written (ADR-0310).
            bool canResize = source.Role == CutsceneTimelineItemRole.Action
                && ((source.Shape == CutsceneTimelineItemShape.Bar && CutsceneActionDuration.HasDeclaredDuration(source.Action))
                    || CutsceneActionDuration.ResizesClipSpeed(source.Action));

            // The times (start, duration, tooltip, room of the label) are written by ApplyTimes.
            var timelineItem = new TimelineItem
            {
                Id = GetItemId(previousIds, source),
                TrackId = trackIds[source.RowIndex][subRow],
                Kind = kind,
                ItemType = source.Action.Type,
                DisplayName = source.Label,
                IsEditable = source.IsPrimary,
                CanMove = canDrag,

                // ADR-0314 (O4): an action that no drag places in time, but that has an entity, still changes row by a vertical
                // drag that keeps its time.
                CanChangeTrack = !canDrag && source.IsPrimary && source.Role == CutsceneTimelineItemRole.Action
                    && CutsceneRetarget.FindEntityProperty(source.Action) != null,
                CanResizeEnd = canResize,
                Source = new CutsceneTimelineItemInfo(source, row.Kind, source.Action.Type, double.PositiveInfinity, 0f, source.EndSeconds, canDrag, 0f, canResize)
                {
                    PlacementRule = rule,
                },
            };
            model.Items.Add(timelineItem);
        }

        var previousKeyIds = _keyItemIds;
        _keyItemIds = [];
        if (_showKeys)
        {
            for (int index = 0; index < layout.Keys.Count; index++)
            {
                CutsceneTimelineKey key = layout.Keys[index];
                Guid id = previousKeyIds.TryGetValue(key.Key, out Guid previous) ? previous : Guid.NewGuid();
                _keyItemIds[key.Key] = id;
                model.Items.Add(new TimelineItem
                {
                    Id = id,
                    TrackId = keyTrackIds[(key.RowIndex, key.Key.Kind)],
                    Kind = TimelineItemKind.Instant,
                    ItemType = key.Key.Action.Type,
                    DisplayName = string.Create(CultureInfo.InvariantCulture, $"{(key.Key.Kind == CutsceneMovementKeyKind.Point ? "Point" : "Key")} {key.Key.Index + 1}"),
                    IsEditable = true,
                    CanMove = true,
                    CanChangeTrack = false,
                    // Keys are edited one at a time: a selection with other items does not turn the drag of a key into a group move.
                    MovesAlone = true,
                    Source = new CutsceneTimelineKeyInfo(key),
                });
            }

            hasDraggableItem |= layout.Keys.Count > 0;
        }

        _hasDraggableItem = hasDraggableItem;
        ApplyTimes(model, layout);

        return model;
    }

    private bool HasSameRows(CutsceneTimelineLayout layout)
    {
        var rows = GetDisplayRows(layout);
        if (rows.Count != _trackRows.Count)
        {
            return false;
        }

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            var previous = _trackRows[rowIndex];
            if (row.SubRowCount != previous.SubRowCount || !string.Equals(row.Label, previous.Label, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    // ADR-0544: what the draws of the preview decided, for a Wait whose length varies and for a branch.
    private static string GetRandomToolTip(CutsceneTimelineItem item)
    {
        string bounds = item.Action is WaitCutsceneActionData { RandomExtraSeconds: > 0f } wait
            ? string.Create(CultureInfo.InvariantCulture, $"\nLasts {wait.Seconds:0.###} to {wait.Seconds + wait.RandomExtraSeconds:0.###} s: the bar shows the draw of the preview.")
            : string.Empty;
        return item.IsPicked ? bounds : bounds + "\nIn a branch that the preview does not pick: Restart draws again.";
    }

    private static string GetDragToolTip(CutscenePlacementRule rule)
    {
        return rule.Kind switch
        {
            CutscenePlacementKind.ChangeAt => string.Create(CultureInfo.InvariantCulture, $"\nDrag in time: changes the delay of its At (now {rule.At!.Seconds:0.###} s{(rule.At.RandomExtraSeconds > 0f ? string.Create(CultureInfo.InvariantCulture, $", plus up to {rule.At.RandomExtraSeconds:0.###} s at random") : string.Empty)})."),
            CutscenePlacementKind.WrapInAt => "\nDrag in time: wraps it in an At.",
            _ => string.Empty,
        };
    }

    private Guid GetItemId(Dictionary<CutsceneActionData, Guid[]> previousIds, CutsceneTimelineItem source)
    {
        if (!_itemIds.TryGetValue(source.Action, out var ids))
        {
            ids = previousIds.TryGetValue(source.Action, out var previous) ? previous : new Guid[3];
            _itemIds[source.Action] = ids;
        }

        int slot = (int)source.Role;
        if (ids[slot] == Guid.Empty)
        {
            ids[slot] = Guid.NewGuid();
        }

        _actionsByItemId[ids[slot]] = source.Action;
        return ids[slot];
    }
}
