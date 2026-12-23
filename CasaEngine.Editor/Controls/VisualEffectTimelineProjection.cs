#nullable enable

using System;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Framework.Effects;

namespace CasaEngine.Editor.Controls;

internal static class VisualEffectTimelineProjection
{
    internal readonly record struct Address(int ElementIndex, VisualEffectProperty? Property = null, int KeyIndex = -1);

    public static TimelineModel Build(VisualEffectAssetInspectorPanel document)
    {
        var model = new TimelineModel { TimeUnit = TimelineTimeUnit.Seconds };
        if (document.Asset is not { } asset)
        {
            return model;
        }

        model.DurationSeconds = float.IsFinite((float)asset.DurationSeconds) ? Math.Max(0, (float)asset.DurationSeconds) : 0;
        for (int index = 0; index < asset.Elements.Count; index++)
        {
            var element = asset.Elements[index];
            var entry = document.Selection.Entries[index];
            model.Tracks.Add(new TimelineTrack { Id = entry.Id, Label = entry.Label, IsEditable = false });

            double end = element.EndSeconds ?? asset.DurationSeconds;
            if (float.IsFinite((float)element.StartSeconds) && float.IsFinite((float)end) && end > element.StartSeconds)
            {
                model.Items.Add(new TimelineItem
                {
                    Id = entry.Id,
                    TrackId = entry.Id,
                    StartTime = (float)element.StartSeconds,
                    Duration = (float)end - (float)element.StartSeconds,
                    Kind = TimelineItemKind.Duration,
                    ItemType = "Lifetime",
                    DisplayName = element.EndSeconds.HasValue ? "Lifetime" : "Until effect end",
                    ToolTipText = string.Create(CultureInfo.InvariantCulture, $"Active from {element.StartSeconds:G} s (inclusive) to {end:G} s (exclusive)."),
                    CanMove = false,
                    CanResizeStart = true,
                    CanResizeEnd = true,
                    Source = new Address(index),
                });
            }

            foreach (var propertyTrack in element.Tracks)
            {
                var property = propertyTrack.Property;
                var track = propertyTrack.Track;
                Guid trackId = document.GetTimelineTrackId(index, property);
                string propertyName = VisualEffectProperties.GetName(property);
                model.Tracks.Add(new TimelineTrack
                {
                    Id = trackId,
                    Label = $"    {propertyName} ({track.Kind})",
                    IsEditable = false,
                });

                for (int keyIndex = 0; keyIndex < track.KeyCount; keyIndex++)
                {
                    var key = track.Keys[keyIndex];
                    float time = (float)key.Time;
                    if (!float.IsFinite(time))
                    {
                        continue;
                    }

                    model.Items.Add(new TimelineItem
                    {
                        Id = document.GetTimelineKeyId(index, property, keyIndex),
                        TrackId = trackId,
                        Kind = TimelineItemKind.Instant,
                        StartTime = time,
                        ItemType = "Key",
                        ToolTipText = string.Create(CultureInfo.InvariantCulture, $"{propertyName} at {key.Time:G} s. Edit its value in the Inspector."),
                        Source = new Address(index, property, keyIndex),
                    });
                }
            }
        }

        return model;
    }
}
