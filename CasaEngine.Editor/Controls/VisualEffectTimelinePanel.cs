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
    private const string Instructions = "Drag lifetime edges or keys. Right-click a track to add a key; select a key to edit its value in the Inspector.";
    private readonly MGDockPanel _root;
    private readonly MGTextBlock _message;
    private VisualEffectAssetInspectorPanel? _document;

    public VisualEffectTimelinePanel(MGWindow window)
    {
        _root = new MGDockPanel(window);
        _message = new MGTextBlock(window, Instructions) { Margin = new Thickness(8, 4), WrapText = true };
        _root.TryAddChild(_message, Dock.Top);

        Timeline = new TimelineControl(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: 25)
        {
            CornerHeaderText = "Elements / Properties",
            ContextMenuProvider = this,
            IsFocusable = true,
            PlayheadEnabled = false,
            PreserveRequestedEditBounds = true,
            CancelDragWithEscape = true,
        };
        Timeline.SelectedTrackChanged += track => Select(track?.Id);
        Timeline.SelectedItemChanged += item => Select(item?.Id ?? Timeline.ViewState.SelectedTrackId);
        Timeline.ItemTimeEditCommitted += MoveKey;
        Timeline.ItemResizeCommitted += ResizeLifetime;
        Timeline.DeleteRequested += RemoveKey;
        Timeline.DuplicateRequested += (_, _) => ShowMessage("To add a key, right-click at the time you want on a property track.");
        _root.TryAddChild(Timeline, Dock.Left);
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
            _document.TimelineDataChanged -= Rebuild;
            _document.Selection.SelectionChanged -= SyncSelection;
        }

        _document = document;
        if (_document != null)
        {
            _document.TimelineDataChanged += Rebuild;
            _document.Selection.SelectionChanged += SyncSelection;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        Timeline.CancelPointerEdit();
        Timeline.SetModel(_document == null ? null : VisualEffectTimelineProjection.Build(_document));
        ShowMessage(_document?.Asset?.Elements.Count > 0 ? Instructions : "This effect has no elements to show.");
        SyncSelection();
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
        if (trackId == Guid.Empty)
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
