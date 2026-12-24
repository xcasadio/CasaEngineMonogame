#nullable enable

using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// The edits of a list of keyed tracks, one per property: the tracks of an element of a <c>.vfx</c> effect and those of an
/// <c>AnimateTransform</c> cutscene action (ADR-0405). A track is never changed in place: an edit replaces it, so a copy of the list
/// is a snapshot of it. Every edit of a key keeps the curves of the keys.
/// </summary>
public static class EffectTrackEditing
{
    /// <summary>The track of <paramref name="property"/>, or null.</summary>
    public static EffectTrack? Find(IReadOnlyList<VisualEffectPropertyTrack> tracks, VisualEffectProperty property)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        for (int index = 0; index < tracks.Count; index++)
        {
            if (tracks[index].Property == property)
            {
                return tracks[index].Track;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds a track for <paramref name="property"/> with one key at time 0 that holds
    /// <see cref="VisualEffectAssetEditing.GetDefaultValue"/>. False when the list already has one.
    /// </summary>
    public static bool TryAddTrack(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property)
    {
        if (Find(tracks, property) != null)
        {
            return false;
        }

        EffectTrackKind kind = VisualEffectProperties.GetFixedKind(property) ?? EffectTrackKind.Number;
        EffectTrackInterpolation interpolation = IsAlwaysStep(kind) ? EffectTrackInterpolation.Step : EffectTrackInterpolation.Linear;
        var track = new EffectTrack(kind, interpolation);
        track.AddKey(0.0, VisualEffectAssetEditing.GetDefaultValue(property));
        tracks.Add(new VisualEffectPropertyTrack(property, track));
        return true;
    }

    public static bool TryRemoveTrack(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        for (int index = 0; index < tracks.Count; index++)
        {
            if (tracks[index].Property == property)
            {
                tracks.RemoveAt(index);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Changes how the track of <paramref name="property"/> goes from key to key. False when there is no such track, or when the
    /// track holds booleans or choices, which are always read as steps.
    /// </summary>
    public static bool TrySetInterpolation(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, EffectTrackInterpolation interpolation)
    {
        EffectTrack? track = Find(tracks, property);
        if (track == null || IsAlwaysStep(track.Kind) || !Enum.IsDefined(interpolation))
        {
            return false;
        }

        return Replace(tracks, property, Rebuild(track, track.Kind, interpolation, track.Keys));
    }

    /// <summary>
    /// Makes the scale track a number (one value for the three axes: the first axis is kept) or a vector (the number on every axis).
    /// False when there is no scale track or when it already is of that kind.
    /// </summary>
    public static bool TrySetScaleKind(List<VisualEffectPropertyTrack> tracks, EffectTrackKind kind)
    {
        EffectTrack? track = Find(tracks, VisualEffectProperty.Scale);
        if (track == null || track.Kind == kind || kind is not (EffectTrackKind.Number or EffectTrackKind.Vector3))
        {
            return false;
        }

        var keys = new List<EffectTrackKey>(track.KeyCount);
        foreach (EffectTrackKey key in track.Keys)
        {
            Vector4 value = kind == EffectTrackKind.Vector3
                ? new Vector4(key.Value.X, key.Value.X, key.Value.X, 0f)
                : new Vector4(key.Value.X, 0f, 0f, 0f);
            keys.Add(new EffectTrackKey(key.Time, value, key.Interpolation));
        }

        return Replace(tracks, VisualEffectProperty.Scale, Rebuild(track, kind, track.Interpolation, keys));
    }

    /// <summary>Changes the parameter that multiplies the track, null for none. False when there is no such track.</summary>
    public static bool TrySetScaleBy(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, string? parameter)
        => TryChange(tracks, property, track => track.ScaleByParameter = parameter);

    /// <summary>Changes the lower bound of the track, null for none. False when there is no such track.</summary>
    public static bool TrySetMin(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, float? min)
        => TryChange(tracks, property, track => track.Min = min);

    /// <summary>Changes the upper bound of the track, null for none. False when there is no such track.</summary>
    public static bool TrySetMax(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, float? max)
        => TryChange(tracks, property, track => track.Max = max);

    /// <summary>
    /// Adds a key to the track of <paramref name="property"/>, holding the value the track has at the time of the new key: after the
    /// last key by <see cref="VisualEffectAssetEditing.DefaultKeySpacingSeconds"/> when that is within
    /// <paramref name="durationSeconds"/>, else half way between the last key and that duration, else half way between the last two
    /// keys. Without a duration the track grows after its last key.
    /// </summary>
    public static bool TryAddKey(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, double? durationSeconds, out double time, out string error)
    {
        time = 0.0;
        EffectTrack? track = Find(tracks, property);
        if (track == null)
        {
            error = DescribeMissingTrack(property);
            return false;
        }

        double last = track.KeyCount == 0 ? 0.0 : track.LastKeyTime;
        double candidate = last + VisualEffectAssetEditing.DefaultKeySpacingSeconds;
        if (track.KeyCount == 0)
        {
            candidate = 0.0;
        }
        else if (candidate > durationSeconds)
        {
            candidate = last + (durationSeconds.Value - last) * 0.5;
            if (candidate <= last && track.KeyCount >= 2)
            {
                candidate = (track.Keys[track.KeyCount - 2].Time + last) * 0.5;
            }
        }

        if (HasKeyAt(track, candidate))
        {
            error = "There is no free time left to add a key: change the time of a key first.";
            return false;
        }

        Vector4 value = track.KeyCount == 0 ? VisualEffectAssetEditing.GetDefaultValue(property) : track.Evaluate(candidate);
        InsertKey(tracks, property, track, candidate, value);
        time = candidate;
        error = string.Empty;
        return true;
    }

    /// <summary>Adds a key at <paramref name="time"/> that holds the value the track has there before its bounds. False when a key is already there.</summary>
    public static bool TryAddKeyAt(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, double time, out int keyIndex, out string error)
    {
        keyIndex = -1;
        EffectTrack? track = Find(tracks, property);
        if (track == null)
        {
            error = DescribeMissingTrack(property);
            return false;
        }

        if (HasKeyAt(track, time))
        {
            error = $"Another key is already at {time} seconds.";
            return false;
        }

        EffectTrack sample = track;
        if (track.Min.HasValue || track.Max.HasValue)
        {
            // Store a raw key, not a value already clamped before the play parameter is applied.
            sample = Rebuild(track, track.Kind, track.Interpolation, track.Keys);
            sample.Min = null;
            sample.Max = null;
        }

        Vector4 value = sample.KeyCount == 0 ? VisualEffectAssetEditing.GetDefaultValue(property) : sample.Evaluate(time);
        keyIndex = InsertKey(tracks, property, track, time, value);
        error = string.Empty;
        return true;
    }

    /// <summary>Removes the key at <paramref name="keyIndex"/>. A track keeps at least one key: remove the track to remove the last one.</summary>
    public static bool TryRemoveKey(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, int keyIndex, out string error)
    {
        if (!TryFindKey(tracks, property, keyIndex, out EffectTrack? track, out error))
        {
            return false;
        }

        if (track!.KeyCount == 1)
        {
            error = "A track keeps at least one key: remove the track instead.";
            return false;
        }

        var keys = new List<EffectTrackKey>(track.Keys);
        keys.RemoveAt(keyIndex);
        return Replace(tracks, property, Rebuild(track, track.Kind, track.Interpolation, keys));
    }

    /// <summary>
    /// Moves the key at <paramref name="keyIndex"/> to <paramref name="time"/>. The keys stay sorted, so the index of the key may change;
    /// <paramref name="newIndex"/> is where it is now. False for a time that is not finite or that another key already has.
    /// </summary>
    public static bool TrySetKeyTime(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, int keyIndex, double time, out int newIndex, out string error)
    {
        newIndex = keyIndex;
        if (!TryFindKey(tracks, property, keyIndex, out EffectTrack? track, out error))
        {
            return false;
        }

        if (!double.IsFinite(time))
        {
            error = "A key time must be a finite number.";
            return false;
        }

        for (int index = 0; index < track!.KeyCount; index++)
        {
            if (index != keyIndex && track.Keys[index].Time == time)
            {
                error = $"Another key is already at {time} seconds.";
                return false;
            }
        }

        var keys = new List<EffectTrackKey>(track.Keys);
        keys[keyIndex] = new EffectTrackKey(time, keys[keyIndex].Value, keys[keyIndex].Interpolation);
        keys.Sort(static (left, right) => left.Time.CompareTo(right.Time));
        newIndex = keys.FindIndex(key => key.Time == time);
        return Replace(tracks, property, Rebuild(track, track.Kind, track.Interpolation, keys));
    }

    /// <summary>Sets the value of the key at <paramref name="keyIndex"/>. False for a value with a component that is not finite.</summary>
    public static bool TrySetKeyValue(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, int keyIndex, Vector4 value, out string error)
    {
        if (!TryFindKey(tracks, property, keyIndex, out EffectTrack? track, out error))
        {
            return false;
        }

        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) || !float.IsFinite(value.W))
        {
            error = "A key value must be a finite number.";
            return false;
        }

        var keys = new List<EffectTrackKey>(track!.Keys);
        keys[keyIndex] = new EffectTrackKey(keys[keyIndex].Time, value, keys[keyIndex].Interpolation);
        return Replace(tracks, property, Rebuild(track, track.Kind, track.Interpolation, keys));
    }

    /// <summary>
    /// Sets the curve of the segment the key at <paramref name="keyIndex"/> opens, null for the interpolation of the track
    /// (ADR-0405 D3). False for a track of booleans or choices, always read as steps.
    /// </summary>
    public static bool TrySetKeyCurve(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, int keyIndex, EffectTrackInterpolation? curve, out string error)
    {
        if (!TryFindKey(tracks, property, keyIndex, out EffectTrack? track, out error))
        {
            return false;
        }

        if (IsAlwaysStep(track!.Kind) || (curve is { } value && !Enum.IsDefined(value)))
        {
            error = "The keys of this track take no curve: it is always read as steps.";
            return false;
        }

        var keys = new List<EffectTrackKey>(track.Keys);
        keys[keyIndex] = new EffectTrackKey(keys[keyIndex].Time, keys[keyIndex].Value, curve);
        return Replace(tracks, property, Rebuild(track, track.Kind, track.Interpolation, keys));
    }

    /// <summary>True for a track of booleans or choices, which has no curve.</summary>
    public static bool IsAlwaysStep(EffectTrackKind kind) => kind is EffectTrackKind.Boolean or EffectTrackKind.Enum;

    private static bool TryFindKey(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, int keyIndex, out EffectTrack? track, out string error)
    {
        track = Find(tracks, property);
        if (track == null || keyIndex < 0 || keyIndex >= track.KeyCount)
        {
            error = "There is no such key.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryChange(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, Action<EffectTrack> change)
    {
        if (Find(tracks, property) is not { } track)
        {
            return false;
        }

        EffectTrack changed = Rebuild(track, track.Kind, track.Interpolation, track.Keys);
        change(changed);
        return Replace(tracks, property, changed);
    }

    private static int InsertKey(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, EffectTrack track, double time, Vector4 value)
    {
        int keyIndex = 0;
        while (keyIndex < track.KeyCount && track.Keys[keyIndex].Time < time)
        {
            keyIndex++;
        }

        var keys = new List<EffectTrackKey>(track.Keys);
        // The new key opens the second half of the segment it splits: it keeps the curve of that segment.
        keys.Insert(keyIndex, new EffectTrackKey(time, value, keyIndex > 0 ? keys[keyIndex - 1].Interpolation : null));
        Replace(tracks, property, Rebuild(track, track.Kind, track.Interpolation, keys));
        return keyIndex;
    }

    private static bool HasKeyAt(EffectTrack track, double time)
    {
        for (int index = 0; index < track.KeyCount; index++)
        {
            if (track.Keys[index].Time == time)
            {
                return true;
            }
        }

        return false;
    }

    private static string DescribeMissingTrack(VisualEffectProperty property) => $"There is no {VisualEffectProperties.GetName(property)} track.";

    private static EffectTrack Rebuild(EffectTrack source, EffectTrackKind kind, EffectTrackInterpolation interpolation, IEnumerable<EffectTrackKey> keys)
    {
        var rebuilt = new EffectTrack(kind, interpolation)
        {
            ScaleByParameter = source.ScaleByParameter,
            Min = source.Min,
            Max = source.Max,
        };
        foreach (EffectTrackKey key in keys)
        {
            rebuilt.AddKey(key.Time, key.Value, key.Interpolation);
        }

        return rebuilt;
    }

    private static bool Replace(List<VisualEffectPropertyTrack> tracks, VisualEffectProperty property, EffectTrack replacement)
    {
        for (int index = 0; index < tracks.Count; index++)
        {
            if (tracks[index].Property == property)
            {
                tracks[index] = new VisualEffectPropertyTrack(property, replacement);
                return true;
            }
        }

        return false;
    }
}
