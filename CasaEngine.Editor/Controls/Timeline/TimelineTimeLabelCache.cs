#nullable enable

using System.Collections.Generic;

namespace CasaEngine.Editor.Controls.Timeline;

/// <summary>The texts of the ruler ticks, formatted once: the ruler asks for them at each draw.</summary>
internal sealed class TimelineTimeLabelCache
{
    // Far more than the ticks of one view; reaching it starts over rather than growing with every zoom and scroll.
    private const int Capacity = 4096;

    private readonly Dictionary<float, string> _labels = new();
    private TimelineTimeUnit _unit;
    private float _frameRate;

    public string Get(float timeSeconds, TimelineTimeUnit unit, float frameRate)
    {
        if (unit != _unit || frameRate != _frameRate || _labels.Count >= Capacity)
        {
            _labels.Clear();
            _unit = unit;
            _frameRate = frameRate;
        }

        if (!_labels.TryGetValue(timeSeconds, out var label))
        {
            label = TimelineTickCalculator.FormatTimeLabel(timeSeconds, unit, frameRate);
            _labels.Add(timeSeconds, label);
        }

        return label;
    }
}
