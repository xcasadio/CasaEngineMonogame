#nullable enable

using System;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Menu;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

internal sealed class ParticleTimelinePanel : ITimelineContextMenuProvider
{
    private const string Instructions = "Scrub the ruler to seek. Drag bursts or the end of a cycle; right-click for more actions. Lifetime keys stay in the Inspector (0–1).";
    private readonly MGDockPanel _root;
    private readonly MGTextBlock _message;
    private readonly MGTextBlock _transport;
    private readonly MGTextBlock _playLabel;
    private readonly MGButton _play;
    private readonly MGButton _step;
    private readonly MGButton _cancel;
    private float _projectedEnd;

    internal TimelineControl Timeline { get; }
    internal ParticleAssetInspectorPanel? Document { get; private set; }

    internal ParticleTimelinePanel(MGWindow window)
    {
        _root = new MGDockPanel(window);
        var toolbar = new MGStackPanel(window, Orientation.Horizontal) { Spacing = 4, Margin = new Thickness(4) };
        _playLabel = new MGTextBlock(window, "Play");
        _play = AddButton(_playLabel, TogglePlayback, 60);
        _step = AddButton(new MGTextBlock(window, "Step"), () => Document?.Preview?.StepPreview(), 52);
        _cancel = AddButton(new MGTextBlock(window, "Cancel seek"), () => Document?.Preview?.CancelSeek(), 94);
        _root.TryAddChild(toolbar, Dock.Top);
        _transport = new MGTextBlock(window, string.Empty) { Margin = new Thickness(8, 0), WrapText = true };
        _root.TryAddChild(_transport, Dock.Top);
        _message = new MGTextBlock(window, Instructions) { Margin = new Thickness(8, 4), WrapText = true };
        _root.TryAddChild(_message, Dock.Top);

        Timeline = new TimelineControl(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: 25, rulerDragScrub: true)
        {
            CornerHeaderText = "Emitters / Bursts",
            ContextMenuProvider = this,
            IsFocusable = true,
            PreserveRequestedEditBounds = true,
            CancelDragWithEscape = true,
        };
        Timeline.SelectedTrackChanged += track => Select(track?.Id);
        Timeline.SelectedItemChanged += item => Select(item?.Id ?? Timeline.ViewState.SelectedTrackId);
        Timeline.ItemTimeEditCommitted += MoveBurst;
        Timeline.ItemResizeCommitted += ResizeCycle;
        Timeline.DeleteRequested += RemoveBurst;
        Timeline.TimeScrubbed += seconds =>
        {
            Document?.Preview?.Seek(seconds);
            SyncTransport();
        };
        _root.TryAddChild(Timeline, Dock.Left);
        Rebuild();

        MGButton AddButton(MGTextBlock label, Action click, int width)
        {
            var button = new MGButton(window, _ => click()) { PreferredWidth = width };
            label.HorizontalAlignment = HorizontalAlignment.Center;
            button.SetContent(label);
            toolbar.TryAddChild(button);
            return button;
        }
    }

    internal MGElement CreateContent() => _root;

    internal void SetDocument(ParticleAssetInspectorPanel? document)
    {
        if (ReferenceEquals(Document, document))
        {
            return;
        }
        if (Document is { } previous)
        {
            Timeline.Ruler.CancelScrub();
            previous.TimelineDataChanged -= Rebuild;
            previous.Selection.SelectionChanged -= SyncSelection;
            if (previous.Preview is { } preview)
            {
                preview.TransportChanged -= SyncTransport;
            }
        }
        Document = document;
        if (document != null)
        {
            document.TimelineDataChanged += Rebuild;
            document.Selection.SelectionChanged += SyncSelection;
            if (document.Preview is { } preview)
            {
                preview.TransportChanged += SyncTransport;
            }
        }
        Rebuild();
    }

    private void Rebuild()
    {
        Timeline.CancelPointerEdit();
        var model = Document == null ? null : ParticleTimelineProjection.Build(Document);
        _projectedEnd = model?.DurationSeconds ?? 0;
        Timeline.SetModel(model);
        Report(Document?.LoadedParticleAsset?.Emitters.Count > 0 ? null : "This particle effect has no emitters to show.");
        SyncSelection();
        SyncTransport();
    }

    private void TogglePlayback()
    {
        if (Document?.Preview is { } preview)
        {
            if (preview.IsPlaying && !preview.IsSeeking)
            {
                preview.PausePreview();
            }
            else
            {
                preview.PlayPreview();
            }
        }
    }

    private void SyncTransport()
    {
        var preview = Document?.Preview;
        bool seeking = preview?.IsSeeking == true;
        bool available = preview?.CanPlay == true;
        _play.IsEnabled = available && !seeking;
        _step.IsEnabled = available && !seeking;
        _cancel.IsEnabled = seeking;
        _playLabel.Text = preview?.IsPlaying == true && !seeking ? "Pause" : "Play";
        _transport.SetText(available ? preview!.TransportText : string.Empty, MGTextInvalidationMode.ReflowLocal);

        float current = preview?.PreviewSeconds ?? 0f;
        if (Timeline.Model is { } model)
        {
            model.DurationSeconds = Math.Max(_projectedEnd, current);
        }
        Timeline.SetCurrentTimeSeconds(current);
    }

    private void SyncSelection()
    {
        Guid selected = Document?.Selection.SelectedId ?? Guid.Empty;
        Guid entry = Document?.Selection.SelectedEntryId ?? Guid.Empty;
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

    private void Select(Guid? id) => Document?.Selection.Select(id ?? Guid.Empty);

    public MGContextMenu? CreateContextMenu(TimelineControl timeline, TimelineTrack? track, TimelineItem? item, float cursorTime)
    {
        if (track == null || Document is not { LoadedParticleAsset: { } asset } document)
        {
            return null;
        }
        for (int i = 0; i < asset.Emitters.Count; i++)
        {
            int index = i;
            if (track.Id == document.GetBurstTrackId(index))
            {
                var menu = new MGContextMenu(_root.SelfOrParentWindow, string.Empty);
                if (item == null)
                {
                    menu.AddButton("Add burst here", _ => Report(document.EditTimelineBurst(index, null, cursorTime)));
                }
                else
                {
                    menu.AddButton("Edit burst counts in Inspector", _ => Select(item.Id));
                    menu.AddButton("Delete burst", _ => RemoveBurst(item));
                }
                return menu;
            }
        }
        return CreateTrackHeaderContextMenu(timeline, track);
    }

    public MGContextMenu? CreateTrackHeaderContextMenu(TimelineControl timeline, TimelineTrack track)
    {
        if (Document is not { } document)
        {
            return null;
        }
        for (int i = 0; i < document.Selection.Entries.Count; i++)
        {
            if (track.Id == document.Selection.Entries[i].Id)
            {
                Guid curve = document.GetLifetimeCurveId(i);
                var menu = new MGContextMenu(_root.SelfOrParentWindow, string.Empty);
                menu.AddButton("Open Size Curve in Inspector (0–1)", _ => Select(curve));
                return menu;
            }
        }
        return null;
    }

    private void MoveBurst(TimelineItem item, float time)
    {
        if (ReferenceEquals(Timeline.FindItem(item.Id), item) && item.Source is ParticleTimelineProjection.Address { BurstIndex: >= 0 } address)
        {
            Report(Document!.EditTimelineBurst(address.EmitterIndex, address.BurstIndex, time));
        }
    }

    private void ResizeCycle(TimelineItem item, float start, float duration)
    {
        if (ReferenceEquals(Timeline.FindItem(item.Id), item) && item.Source is ParticleTimelineProjection.Address { BurstIndex: -1 } address)
        {
            Report(Document!.ResizeTimelineCycle(address.EmitterIndex, duration));
        }
    }

    private void RemoveBurst(TimelineItem item)
    {
        if (ReferenceEquals(Timeline.FindItem(item.Id), item) && item.Source is ParticleTimelineProjection.Address { BurstIndex: >= 0 } address)
        {
            Document!.RemoveBurst(address.EmitterIndex, address.BurstIndex);
        }
    }

    private void Report(string? message) => _message.Text = message ?? Instructions;
}
