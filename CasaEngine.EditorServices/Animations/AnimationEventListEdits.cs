#nullable enable

using CasaEngine.Framework.Assets.Animations;

namespace CasaEngine.EditorServices.Animations;

/// <summary>An animation event of an open clip, with an identifier kept in memory only: a selection survives a sort.</summary>
public readonly record struct EditableAnimationEvent(int Id, AnimationEventAsset Event);

/// <summary>
/// The outcome of one edit of a list of events: the list, the events to select, why something was refused (or null) and
/// whether the list differs.
/// </summary>
public sealed record AnimationEventListEdit(
    IReadOnlyList<EditableAnimationEvent> Events,
    IReadOnlyList<int> SelectedIds,
    string? Message,
    bool Changed);

/// <summary>
/// The edits of the list of events of a skeletal clip (ADR-0557). Every result is sorted by time; events at one instant
/// keep their order, and a new one goes after them. A time placed by an edit stays between the first image (1/60 s) and
/// the end of the clip; an event that the file already puts outside keeps its time until it is moved. Two events equal in
/// everything are never created.
/// </summary>
public static class AnimationEventListEdits
{
    /// <summary>The first instant a placed event can take. A time of 0 typed in the Inspector is kept (ADR-0617).</summary>
    public const float FirstImageSeconds = 1f / 60f;

    public const string DefaultName = "NewEvent";

    public const string DuplicateMessage = "The same event is already there.";

    private const float SameInstant = 0.0001f;

    /// <summary>Gives the events of a file their identifiers, in the order of the file.</summary>
    public static IReadOnlyList<EditableAnimationEvent> FromAssets(IReadOnlyList<AnimationEventAsset> events)
    {
        ArgumentNullException.ThrowIfNull(events);

        var result = new EditableAnimationEvent[events.Count];
        for (var index = 0; index < events.Count; index++)
        {
            result[index] = new EditableAnimationEvent(index + 1, events[index]);
        }

        return result;
    }

    /// <summary>Adds an event named <see cref="DefaultName"/> at a time, and selects it.</summary>
    public static AnimationEventListEdit Add(IReadOnlyList<EditableAnimationEvent> events, float timeSeconds, float durationSeconds)
        => Insert(events, [new AnimationEventAsset(0f, DefaultName)], timeSeconds, durationSeconds);

    /// <summary>
    /// Adds copies of events (a paste or a duplicate): the earliest goes to <paramref name="timeSeconds"/>, the others keep
    /// their distance to it, and the block stops at the limits of the clip. The added events are selected.
    /// </summary>
    public static AnimationEventListEdit Insert(
        IReadOnlyList<EditableAnimationEvent> events,
        IReadOnlyList<AnimationEventAsset> copies,
        float timeSeconds,
        float durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(copies);

        if (copies.Count == 0)
        {
            return new AnimationEventListEdit(events, [], null, false);
        }

        var earliest = copies.Min(copy => copy.TimeSeconds);
        var latest = copies.Max(copy => copy.TimeSeconds);
        var shift = ClampShift(timeSeconds - earliest, earliest, latest, durationSeconds);

        var result = events.ToList();
        var selected = new List<int>(copies.Count);
        string? message = null;
        var changed = false;
        var nextId = NextId(events);
        foreach (var copy in copies.OrderBy(copy => copy.TimeSeconds))
        {
            var placed = copy with { TimeSeconds = Limit(copy.TimeSeconds + shift, durationSeconds) };
            var existing = result.FindIndex(item => IsSame(item.Event, placed));
            if (existing >= 0)
            {
                selected.Add(result[existing].Id);
                message = DuplicateMessage;
                continue;
            }

            result.Add(new EditableAnimationEvent(nextId, placed));
            selected.Add(nextId++);
            changed = true;
        }

        return new AnimationEventListEdit(changed ? Sort(result) : events, selected, message, changed);
    }

    /// <summary>
    /// Moves events together by <paramref name="deltaSeconds"/>: the group stops as a block at the limits. Refused as a whole
    /// when a moved event would equal another one.
    /// </summary>
    public static AnimationEventListEdit Move(
        IReadOnlyList<EditableAnimationEvent> events,
        IReadOnlyCollection<int> ids,
        float deltaSeconds,
        float durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(ids);

        var moved = events.Where(item => ids.Contains(item.Id)).ToList();
        var selected = moved.Select(item => item.Id).ToList();
        if (moved.Count == 0 || deltaSeconds == 0f)
        {
            return new AnimationEventListEdit(events, selected, null, false);
        }

        var shift = ClampShift(deltaSeconds,
            moved.Min(item => item.Event.TimeSeconds),
            moved.Max(item => item.Event.TimeSeconds),
            durationSeconds);
        var result = new List<EditableAnimationEvent>(events.Count);
        foreach (var item in events)
        {
            result.Add(ids.Contains(item.Id)
                ? item with { Event = item.Event with { TimeSeconds = Limit(item.Event.TimeSeconds + shift, durationSeconds) } }
                : item);
        }

        for (var index = 0; index < result.Count; index++)
        {
            if (!ids.Contains(result[index].Id))
            {
                continue;
            }

            for (var other = 0; other < result.Count; other++)
            {
                if (other != index && IsSame(result[index].Event, result[other].Event))
                {
                    return new AnimationEventListEdit(events, [result[other].Id], DuplicateMessage, false);
                }
            }
        }

        var changed = !result.SequenceEqual(events);
        return new AnimationEventListEdit(changed ? Sort(result) : events, selected, null, changed);
    }

    public static AnimationEventListEdit Delete(IReadOnlyList<EditableAnimationEvent> events, IReadOnlyCollection<int> ids)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(ids);

        var result = events.Where(item => !ids.Contains(item.Id)).ToList();
        var changed = result.Count != events.Count;
        return new AnimationEventListEdit(changed ? result : events, [], null, changed);
    }

    /// <summary>
    /// Writes one event again, as a field of the Inspector does. A changed time may be typed down to 0 (the game then never
    /// fires the event) and up to the end of the clip.
    /// </summary>
    public static AnimationEventListEdit Replace(
        IReadOnlyList<EditableAnimationEvent> events,
        int id,
        AnimationEventAsset value,
        float durationSeconds)
    {
        ArgumentNullException.ThrowIfNull(events);

        var result = events.ToList();
        var index = result.FindIndex(item => item.Id == id);
        if (index < 0)
        {
            return new AnimationEventListEdit(events, [], null, false);
        }

        if (value.TimeSeconds != result[index].Event.TimeSeconds)
        {
            value = value with { TimeSeconds = Math.Clamp(value.TimeSeconds, 0f, Math.Max(0f, durationSeconds)) };
        }

        if (value.Equals(result[index].Event))
        {
            return new AnimationEventListEdit(events, [id], null, false);
        }

        for (var other = 0; other < result.Count; other++)
        {
            if (other != index && IsSame(value, result[other].Event))
            {
                return new AnimationEventListEdit(events, [result[other].Id], DuplicateMessage, false);
            }
        }

        result[index] = result[index] with { Event = value };
        return new AnimationEventListEdit(Sort(result), [id], null, true);
    }

    private static bool IsSame(AnimationEventAsset left, AnimationEventAsset right)
        => Math.Abs(left.TimeSeconds - right.TimeSeconds) < SameInstant
           && (left with { TimeSeconds = right.TimeSeconds }).Equals(right);

    // A clip shorter than one image has only its end to offer.
    private static float LowestInstant(float durationSeconds) => Math.Min(FirstImageSeconds, Math.Max(0f, durationSeconds));

    private static float Limit(float timeSeconds, float durationSeconds)
        => Math.Clamp(timeSeconds, LowestInstant(durationSeconds), Math.Max(0f, durationSeconds));

    // The shift of a block, so that its first and last events stay in the clip; the end wins when the block does not fit.
    private static float ClampShift(float shift, float earliest, float latest, float durationSeconds)
    {
        var lowest = LowestInstant(durationSeconds) - earliest;
        var highest = Math.Max(0f, durationSeconds) - latest;
        return lowest > highest ? highest : Math.Clamp(shift, lowest, highest);
    }

    private static int NextId(IReadOnlyList<EditableAnimationEvent> events)
    {
        var next = 1;
        for (var index = 0; index < events.Count; index++)
        {
            next = Math.Max(next, events[index].Id + 1);
        }

        return next;
    }

    // OrderBy is stable: events at one instant keep their order.
    private static IReadOnlyList<EditableAnimationEvent> Sort(List<EditableAnimationEvent> events)
        => events.OrderBy(item => item.Event.TimeSeconds).ToList();
}
