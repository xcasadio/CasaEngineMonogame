using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Effects;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// Where a morph channel is at a time (ADR-0410): two keys and how far it is from the first to the second, 0 when it is on the first
/// one. Two equal samples give the same shape.
/// </summary>
internal readonly record struct StaticMorphSample(int From, int To, float Amount);

/// <summary>The time of a morph clip and the keys of its channels at that time (ADR-0410). Allocates nothing.</summary>
internal static class StaticMorphSampler
{
    /// <summary>
    /// The time in the clip of <paramref name="time"/>, which goes on past the end of the clip: brought back into the clip when it
    /// loops, held at its last instant otherwise. A time closer than <see cref="EffectTrack.StepSnapSeconds"/> to the end of a
    /// loop is the start of the next one.
    /// </summary>
    public static double GetClipTime(StaticMorphClip clip, double time, bool loop)
    {
        double duration = clip.DurationSeconds;
        if (!loop || duration <= 0.0)
        {
            return Math.Clamp(time, 0.0, Math.Max(duration, 0.0));
        }

        double folded = time - Math.Floor(time / duration) * duration;
        return folded < 0.0 || duration - folded <= EffectTrack.StepSnapSeconds ? 0.0 : folded;
    }

    /// <summary>
    /// The keys of <paramref name="channel"/> at <paramref name="clipTime"/>: the first key before it, the last one after it. A key
    /// is reached <see cref="EffectTrack.StepSnapSeconds"/> before its time, so one that falls on a step is shown at that step.
    /// </summary>
    public static StaticMorphSample Sample(StaticMorphChannel channel, double clipTime)
    {
        StaticMorphKey[] keys = channel.Keys;
        double reached = clipTime + EffectTrack.StepSnapSeconds;
        int low = 0;
        int high = keys.Length - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (keys[middle].Time <= reached)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (low == keys.Length - 1 || channel.Interpolation == AnimationInterpolationMode.Step)
        {
            return new StaticMorphSample(low, low, 0f);
        }

        double from = keys[low].Time;
        float amount = (float)((clipTime - from) / (keys[low + 1].Time - from));
        return amount > 0f ? new StaticMorphSample(low, low + 1, Math.Min(amount, 1f)) : new StaticMorphSample(low, low, 0f);
    }

    /// <summary>The weights of <paramref name="channel"/> for a sample of it.</summary>
    public static StaticMorphShape GetShape(StaticMorphChannel channel, in StaticMorphSample sample)
        => new(channel.Keys[sample.From].Weights, channel.Keys[sample.To].Weights, sample.Amount);
}
