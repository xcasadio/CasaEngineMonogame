#nullable enable

using System;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Menu;
using CasaEngine.Editor.Controls.Timeline.Playback;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

internal sealed class ParticleTimelinePanel : ITimelineContextMenuProvider
{
    private const string Instructions = "Scrub the ruler to seek. Drag bursts or the end of a cycle; right-click for more actions. Lifetime keys stay in the Inspector (0–1).";
    private readonly MGDockPanel _root;
    private readonly TimelineTransportBar _bar;
    private float _projectedEnd;

    internal TimelineControl Timeline { get; }
    internal ParticleAssetInspectorPanel? Document { get; private set; }

    internal ParticleTimelinePanel(MGWindow window)
    {
        _root = new MGDockPanel(window);
        _bar = new TimelineTransportBar(window);
        var help = new MGToolTip(window, _bar.Element, 0, 0);
        help.SetContent(new MGTextBlock(help, Instructions) { WrapText = true, MaxWidth = 360 });
        _bar.Element.ToolTip = help;
        _root.TryAddChild(_bar.Element, Dock.Top);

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
        _bar.Timeline = Timeline;
        Rebuild();
    }

    internal TimelineTransportBar Bar => _bar;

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
        Timeline.Transport = document?.Preview;
        _bar.Transport = document?.Preview;
        _bar.Message = string.Empty;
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

    private void SyncTransport()
    {
        float current = Document?.Preview?.PreviewSeconds ?? 0f;
        if (Timeline.Model is { } model)
        {
            model.DurationSeconds = Math.Max(_projectedEnd, current);
        }
        Timeline.SetCurrentTimeSeconds(current);
        _bar.Update();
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
            for (int m = -1; m < asset.Emitters[index].Modules.Count; m++)
            {
                int module = m;
                if (track.Id != document.GetBurstTrackId(index, module))
                {
                    continue;
                }

                var menu = new MGContextMenu(_root.SelfOrParentWindow, string.Empty);
                if (item == null)
                {
                    menu.AddButton("Add burst here", _ => Report(document.EditTimelineBurst(index, module, null, cursorTime)));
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
                if (curve == Guid.Empty)
                {
                    return null;
                }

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
            Report(Document!.EditTimelineBurst(address.EmitterIndex, address.ModuleIndex, address.BurstIndex, time));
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
            Document!.RemoveBurst(address.EmitterIndex, address.ModuleIndex, address.BurstIndex);
        }
    }

    private void Report(string? message) => _bar.Message = message ?? string.Empty;
}
