#nullable enable

using CasaEngine.Framework.Particles.Authoring;
using System;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline;

namespace CasaEngine.Editor.Controls;

internal static class ParticleTimelineProjection
{
    internal readonly record struct Address(int EmitterIndex, int BurstIndex = -1);

    internal static TimelineModel Build(ParticleAssetInspectorPanel document)
    {
        var model = new TimelineModel { TimeUnit = TimelineTimeUnit.Seconds };
        if (document.LoadedParticleAsset is not { } asset)
        {
            return model;
        }

        for (int index = 0; index < asset.Emitters.Count; index++)
        {
            var emitter = asset.Emitters[index];
            var entry = document.Selection.Entries[index];
            Guid burstTrack = document.GetBurstTrackId(index);
            model.Tracks.Add(new TimelineTrack { Id = entry.Id, Label = entry.Label, IsEditable = false });
            model.Tracks.Add(new TimelineTrack { Id = burstTrack, Label = "    Bursts", IsEditable = false });

            float end = emitter.StartDelay + emitter.Duration;
            if (!float.IsFinite(end) || emitter.StartDelay < 0f || emitter.Duration <= 0f)
            {
                continue;
            }

            model.DurationSeconds = Math.Max(model.DurationSeconds, end);
            model.Items.Add(new TimelineItem
            {
                Id = entry.Id,
                TrackId = entry.Id,
                StartTime = emitter.StartDelay,
                Duration = emitter.Duration,
                Kind = TimelineItemKind.Duration,
                ItemType = "Emission",
                DisplayName = emitter.Looping ? "Cycle (repeats)" : "Emission cycle",
                CanMove = false,
                CanResizeEnd = true,
                Source = new Address(index),
            });

            var bursts = emitter.FindModule<BurstsModule>()?.Bursts;
            for (int burstIndex = 0; burstIndex < bursts?.Count; burstIndex++)
            {
                var burst = bursts[burstIndex];
                float time = emitter.StartDelay + burst.Time;
                if (!float.IsFinite(time) || burst.Time < 0f || burst.Time > emitter.Duration)
                {
                    continue;
                }

                model.Items.Add(new TimelineItem
                {
                    Id = document.GetBurstId(index, burstIndex),
                    TrackId = burstTrack,
                    StartTime = time,
                    Kind = TimelineItemKind.Instant,
                    ItemType = "Burst",
                    ToolTipText = string.Create(CultureInfo.InvariantCulture, $"Burst {burstIndex + 1}: {burst.Time:G} s into the cycle, count {burst.CountMin}–{burst.CountMax}."),
                    Source = new Address(index, burstIndex),
                });
            }
        }

        return model;
    }
}
