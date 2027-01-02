#nullable enable

using CasaEngine.Framework.Particles.Authoring;
using System;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline;

namespace CasaEngine.Editor.Controls;

internal static class ParticleTimelineProjection
{
    /// <summary>What an item is: an emission cycle, or a burst of a module of the stack.</summary>
    internal readonly record struct Address(int EmitterIndex, int ModuleIndex = -1, int BurstIndex = -1);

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
            model.Tracks.Add(new TimelineTrack { Id = entry.Id, Label = entry.Label, IsEditable = false });
            // One track per bursts module, in the order of the stack; an emitter without one keeps a track to add its first burst.
            int trackCount = 0;
            for (int module = 0; module < emitter.Modules.Count; module++)
            {
                if (emitter.Modules[module] is BurstsModule bursts)
                {
                    trackCount++;
                    string label = trackCount == 1 ? "    Bursts" : $"    Bursts {trackCount}";
                    model.Tracks.Add(new TimelineTrack { Id = document.GetBurstTrackId(index, module), Label = bursts.Enabled ? label : label + " (off)", IsEditable = false });
                }
            }

            if (trackCount == 0)
            {
                model.Tracks.Add(new TimelineTrack { Id = document.GetBurstTrackId(index, -1), Label = "    Bursts", IsEditable = false });
            }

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

            for (int module = 0; module < emitter.Modules.Count; module++)
            {
                if (emitter.Modules[module] is not BurstsModule bursts)
                {
                    continue;
                }

                for (int burstIndex = 0; burstIndex < bursts.Bursts.Count; burstIndex++)
                {
                    var burst = bursts.Bursts[burstIndex];
                    float time = emitter.StartDelay + burst.Time;
                    if (!float.IsFinite(time) || burst.Time < 0f || burst.Time > emitter.Duration)
                    {
                        continue;
                    }

                    model.Items.Add(new TimelineItem
                    {
                        Id = document.GetBurstId(index, module, burstIndex),
                        TrackId = document.GetBurstTrackId(index, module),
                        StartTime = time,
                        Kind = TimelineItemKind.Instant,
                        ItemType = "Burst",
                        ToolTipText = string.Create(CultureInfo.InvariantCulture, $"Burst {burstIndex + 1}: {burst.Time:G} s into the cycle, count {burst.CountMin}–{burst.CountMax}."),
                        Source = new Address(index, module, burstIndex),
                    });
                }
            }
        }

        return model;
    }
}
