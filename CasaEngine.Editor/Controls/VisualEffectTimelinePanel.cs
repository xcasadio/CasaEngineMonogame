#nullable enable

using System;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Menu;
using CasaEngine.Framework.Effects;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

internal sealed class VisualEffectTimelinePanel : ITimelineContextMenuProvider
{
    private const string Instructions = "Scrub the ruler to seek. Drag lifetime edges or keys; right-click a track to add a key.";
    private readonly MGDockPanel _root;
    private readonly MGTextBlock _message;
    private readonly MGTextBlock _transportText;
    private readonly MGTextBlock _playLabel;
    private readonly MGButton _play;
    private readonly MGButton _step;
    private readonly MGButton _cancel;
    private VisualEffectAssetInspectorPanel? _document;

    public VisualEffectTimelinePanel(MGWindow window)
    {
        _root = new MGDockPanel(window);
        var toolbar = new MGStackPanel(window, Orientation.Horizontal) { Spacing = 4, Margin = new Thickness(4) };
        _playLabel = new MGTextBlock(window, "Play");
        _play = AddButton(_playLabel, () => _document?.TogglePlayback(), 60);
        _step = AddButton(new MGTextBlock(window, "Step"), () => _document?.StepPreview(), 52);
        _cancel = AddButton(new MGTextBlock(window, "Cancel seek"), () => _document?.CancelPreviewSeek(), 94);
        _root.TryAddChild(toolbar, Dock.Top);
        _transportText = new MGTextBlock(window, string.Empty) { Margin = new Thickness(8, 0), WrapText = true };
        _root.TryAddChild(_transportText, Dock.Top);
        _message = new MGTextBlock(window, Instructions) { Margin = new Thickness(8, 4), WrapText = true };
        _root.TryAddChild(_message, Dock.Top);

        Timeline = new TimelineControl(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: 25, rulerDragScrub: true)
        {
            CornerHeaderText = "Elements / Properties",
            ContextMenuProvider = this,
            IsFocusable = true,
            PreserveRequestedEditBounds = true,
            CancelDragWithEscape = true,
        };
        Timeline.SelectedTrackChanged += track => Select(track?.Id);
        Timeline.SelectedItemChanged += item => Select(item?.Id ?? Timeline.ViewState.SelectedTrackId);
        Timeline.ItemTimeEditCommitted += MoveKey;
        Timeline.ItemResizeCommitted += ResizeLifetime;
        Timeline.DeleteRequested += RemoveKey;
        Timeline.DuplicateRequested += (_, _) => ShowMessage("To add a key, right-click at the time you want on a property track.");
        Timeline.TimeScrubbed += seconds =>
        {
            _document?.SeekPreview(seconds);
            SyncTransport();
        };
        _root.TryAddChild(Timeline, Dock.Left);
        SyncTransport();

        MGButton AddButton(MGTextBlock label, Action click, int width)
        {
            var button = new MGButton(window, _ => click()) { PreferredWidth = width };
            label.HorizontalAlignment = HorizontalAlignment.Center;
            button.SetContent(label);
            toolbar.TryAddChild(button);
            return button;
        }
    }

    internal TimelineControl Timeline { get; }
    internal VisualEffectAssetInspectorPanel? Document => _document;
    internal string Message => _message.Text;

    public MGElement CreateContent() => _root;

    public void SetDocument(VisualEffectAssetInspectorPanel? document)
    {
        if (ReferenceEquals(_document, document))
        {
            return;
        }

        if (_document != null)
        {
            Timeline.Ruler.CancelScrub();
            _document.TimelineDataChanged -= Rebuild;
            _document.Selection.SelectionChanged -= SyncSelection;
            _document.PreviewTransportChanged -= SyncTransport;
        }

        _document = document;
        if (_document != null)
        {
            _document.TimelineDataChanged += Rebuild;
            _document.Selection.SelectionChanged += SyncSelection;
            _document.PreviewTransportChanged += SyncTransport;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        Timeline.CancelPointerEdit();
        Timeline.SetModel(_document == null ? null : VisualEffectTimelineProjection.Build(_document));
        ShowMessage(_document?.Asset?.Elements.Count > 0 ? Instructions : "This effect has no elements to show.");
        SyncSelection();
        SyncTransport();
    }

    private void SyncTransport()
    {
        bool available = _document?.HasPreview == true;
        bool seeking = _document?.IsPreviewSeeking == true;
        _play.IsEnabled = available;
        _step.IsEnabled = available && !seeking;
        _cancel.IsEnabled = seeking;
        _playLabel.Text = _document?.IsPreviewPaused == false ? "Pause" : "Play";
        string text = available ? _document!.PreviewTransportText : string.Empty;
        if (_transportText.Text != text)
        {
            _transportText.Text = text;
        }

        Timeline.SetCurrentTimeSeconds((float)(_document?.PreviewSeconds ?? 0));
    }

    private void Select(Guid? id) => _document?.Selection.Select(id ?? Guid.Empty);

    private void SyncSelection()
    {
        Guid selected = _document?.Selection.SelectedId ?? Guid.Empty;
        Guid entry = _document?.Selection.SelectedEntryId ?? Guid.Empty;
        if (Timeline.FindItem(selected) is { } item)
        {
            Timeline.SetSelectedItemId(selected, notify: false);
            Timeline.EnsureTrackVisible(item.TrackId);
            return;
        }

        Timeline.SetSelectedItemId(null, notify: false);
        Guid trackId = Timeline.GetTrack(selected) != null ? selected : entry;
        if (Timeline.GetTrack(trackId) == null)
        {
            Timeline.ClearSelectedTrack();
        }
        else
        {
            Timeline.SetSelectedTrackId(trackId, notify: false);
            Timeline.EnsureTrackVisible(trackId);
        }
    }

    public MGContextMenu? CreateContextMenu(TimelineControl timeline, TimelineTrack? track, TimelineItem? item, float cursorTime)
    {
        if (track == null || !TryFindProperty(track.Id, out _, out _))
        {
            return null;
        }

        var menu = new MGContextMenu(_root.SelfOrParentWindow, string.Empty);
        if (item == null)
        {
            menu.AddButton("Add key here", _ => InsertKey(track.Id, cursorTime));
        }
        else
        {
            menu.AddButton("Edit key value in Inspector", _ => Select(item.Id));
            menu.AddButton("Delete key", _ => RemoveKey(item));
        }

        return menu;
    }

    public MGContextMenu? CreateTrackHeaderContextMenu(TimelineControl timeline, TimelineTrack track) => null;

    internal void InsertKey(Guid trackId, float time)
    {
        if (_document?.Asset is { } asset && TryFindProperty(trackId, out int index, out var property))
        {
            var track = asset.Elements[index].FindTrack(property)!;
            Report(_document.AddTimelineKey(index, property, KeyTime(time, asset, track)));
        }
    }

    private void MoveKey(TimelineItem item, float time)
    {
        if (_document?.Asset is { } asset && item.Source is VisualEffectTimelineProjection.Address { Property: { } property } address)
        {
            var track = asset.Elements[address.ElementIndex].FindTrack(property)!;
            Report(_document.SetKeyTime(address.ElementIndex, property, address.KeyIndex, KeyTime(time, asset, track)));
        }
    }

    private void ResizeLifetime(TimelineItem item, float start, float duration)
    {
        if (_document?.Asset is not { } asset || item.Source is not VisualEffectTimelineProjection.Address address
            || address.Property.HasValue)
        {
            return;
        }

        var element = asset.Elements[address.ElementIndex];
        bool movesStart = start != item.StartTime;
        double newStart = movesStart ? ModelTime(start, asset) : element.StartSeconds;
        double? newEnd = movesStart ? element.EndSeconds : ModelTime(start + duration, asset);
        Report(_document.ResizeTimelineLifetime(address.ElementIndex, newStart, newEnd));
    }

    private void RemoveKey(TimelineItem item)
    {
        if (_document != null && item.Source is VisualEffectTimelineProjection.Address { Property: { } property } address
            && ReferenceEquals(Timeline.FindItem(item.Id), item))
        {
            Report(_document.RemoveKey(address.ElementIndex, property, address.KeyIndex));
        }
        else if (ReferenceEquals(Timeline.FindItem(item.Id), item))
        {
            ShowMessage("Use the Inspector to remove an element. Delete in the timeline removes keys only.");
        }
    }

    private bool TryFindProperty(Guid trackId, out int elementIndex, out VisualEffectProperty property)
    {
        if (_document?.Asset is { } asset)
        {
            for (int index = 0; index < asset.Elements.Count; index++)
            {
                foreach (var track in asset.Elements[index].Tracks)
                {
                    if (_document.GetTimelineTrackId(index, track.Property) == trackId)
                    {
                        elementIndex = index;
                        property = track.Property;
                        return true;
                    }
                }
            }
        }

        elementIndex = -1;
        property = default;
        return false;
    }

    private static double KeyTime(float time, VisualEffectAsset asset, EffectTrack track)
    {
        foreach (var key in track.Keys)
        {
            if (time == (float)key.Time)
            {
                return key.Time;
            }
        }

        return ModelTime(time, asset);
    }

    private static double ModelTime(float time, VisualEffectAsset asset)
        => time == (float)asset.DurationSeconds ? asset.DurationSeconds : Math.Round((double)time, 6);

    private void Report(bool accepted) => ShowMessage(accepted ? Instructions : _document!.StatusMessage);

    private void ShowMessage(string text) => _message.Text = FTTokenizer.EscapeMarkdown(text);
}
