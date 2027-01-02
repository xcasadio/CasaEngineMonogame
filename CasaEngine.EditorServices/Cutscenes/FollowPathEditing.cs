using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The edits of the points of a <c>FollowPath</c> (ADR-0638). The list of an action is never changed here: an edit gives a new list
/// of copies, which <see cref="SetFollowPathPointsCommand"/> writes. The times of the points stay finite, not negative and strictly
/// increasing, and a path keeps at least one point.
/// </summary>
public static class FollowPathEditing
{
    /// <summary>The smallest gap a drag leaves between two points, in seconds.</summary>
    public const float MinimumGapSeconds = 1f / 60f;

    /// <summary>Why the points cannot be edited, because the file holds them malformed; null when they can.</summary>
    public static string? GetEditRefusal(FollowPathCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (action.FormatErrors.TryGetValue("points", out string? error))
        {
            return error;
        }

        for (int index = 0; index < action.Points.Count; index++)
        {
            foreach (string pointError in action.Points[index].FormatErrors.Values)
            {
                return $"points[{index.ToString(CultureInfo.InvariantCulture)}]: {pointError}";
            }
        }

        return null;
    }

    /// <summary>A copy of the points that shares nothing with them.</summary>
    public static List<FollowPathPoint> Copy(IReadOnlyList<FollowPathPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var copies = new List<FollowPathPoint>(points.Count);
        for (int index = 0; index < points.Count; index++)
        {
            FollowPathPoint point = points[index];
            var copy = new FollowPathPoint { Time = point.Time, Position = point.Position };
            if (point.Event is { } source)
            {
                copy.Event = new EventCutsceneActionData { Name = source.Name, Payload = source.Payload };
                CopyErrors(source.FormatErrors, copy.Event.FormatErrors);
            }

            CopyErrors(point.FormatErrors, copy.FormatErrors);
            copies.Add(copy);
        }

        return copies;
    }

    /// <summary>True when both lists hold the same times, positions and events.</summary>
    public static bool AreSame(IReadOnlyList<FollowPathPoint> first, IReadOnlyList<FollowPathPoint> second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        if (first.Count != second.Count)
        {
            return false;
        }

        for (int index = 0; index < first.Count; index++)
        {
            FollowPathPoint a = first[index];
            FollowPathPoint b = second[index];
            if (a.Time != b.Time
                || a.Position != b.Position
                || (a.Event == null) != (b.Event == null)
                || a.Event?.Name != b.Event?.Name
                || a.Event?.Payload != b.Event?.Payload)
            {
                return false;
            }
        }

        return true;
    }

    public static List<FollowPathPoint>? TrySetPosition(IReadOnlyList<FollowPathPoint> points, int index, Vector3 position, out string error)
    {
        if (!HasPoint(points, index, out error))
        {
            return null;
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            error = "A position must be three finite numbers.";
            return null;
        }

        List<FollowPathPoint> result = Copy(points);
        result[index].Position = position;
        return result;
    }

    /// <summary>Sets the time of a point. A time that is not strictly between those of its neighbours is refused.</summary>
    public static List<FollowPathPoint>? TrySetTime(IReadOnlyList<FollowPathPoint> points, int index, float time, out string error)
    {
        if (!HasPoint(points, index, out error))
        {
            return null;
        }

        if (!float.IsFinite(time) || time < 0f)
        {
            error = "A time must be a number of seconds greater than or equal to zero.";
            return null;
        }

        if (index > 0 && points[index - 1].Time is { } before && !(time > before))
        {
            error = $"The time must be greater than {Format(before)} s, the time of the point before it.";
            return null;
        }

        if (index + 1 < points.Count && points[index + 1].Time is { } after && !(time < after))
        {
            error = $"The time must be less than {Format(after)} s, the time of the point after it.";
            return null;
        }

        List<FollowPathPoint> result = Copy(points);
        result[index].Time = time;
        return result;
    }

    /// <summary>
    /// The time a dragged point can take: <paramref name="time"/> held at <see cref="MinimumGapSeconds"/> at least from its
    /// neighbours and not below 0. Neighbours closer than that leave the point where it is.
    /// </summary>
    public static float ClampTime(IReadOnlyList<FollowPathPoint> points, int index, float time)
    {
        ArgumentNullException.ThrowIfNull(points);

        float minimum = index > 0 ? points[index - 1].Time.GetValueOrDefault() + MinimumGapSeconds : 0f;
        float maximum = index + 1 < points.Count ? points[index + 1].Time.GetValueOrDefault() - MinimumGapSeconds : float.MaxValue;
        return minimum > maximum ? points[index].Time.GetValueOrDefault() : Math.Clamp(time, minimum, maximum);
    }

    /// <summary>
    /// A new list with the whole path moved so that its first point is at <paramref name="start"/>. Refused for a path with a
    /// point without a position.
    /// </summary>
    public static List<FollowPathPoint>? TryStartAt(IReadOnlyList<FollowPathPoint> points, Vector3 start, out string error)
    {
        ArgumentNullException.ThrowIfNull(points);

        error = string.Empty;
        List<FollowPathPoint> result = Copy(points);
        if (result.Count == 0 || result.Exists(point => !point.Position.HasValue))
        {
            error = "Every point needs a position.";
            return null;
        }

        Vector3 delta = start - result[0].Position!.Value;
        for (int index = 0; index < result.Count; index++)
        {
            Vector3 position = result[index].Position!.Value;
            Vector3 moved = position + delta;
            result[index].Position = new Vector3(
                delta.X == 0f ? position.X : MathF.Round(moved.X, 4),
                delta.Y == 0f ? position.Y : MathF.Round(moved.Y, 4),
                delta.Z == 0f ? position.Z : MathF.Round(moved.Z, 4));
        }

        return result;
    }

    /// <summary>True when the point has a finite time and a finite position.</summary>
    public static bool HasPlace(FollowPathPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);

        return point.Time is { } time && float.IsFinite(time)
            && point.Position is { } position && float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }

    /// <summary>
    /// A new list where the times of the points between the first and the last one follow the distance travelled, so that the
    /// path is walked at a regular speed (ADR-0638). Positions and the two end times are kept. <paramref name="up"/> is the
    /// vertical axis of the world, which the shape of a smooth path depends on. Refused when two points in a row are at the
    /// same position: they would get the same time.
    /// </summary>
    public static List<FollowPathPoint>? TryDistributeTimes(
        IReadOnlyList<FollowPathPoint> points, FollowPathShape shape, Vector3 up, out string error)
    {
        ArgumentNullException.ThrowIfNull(points);

        error = string.Empty;
        List<FollowPathPoint> result = Copy(points);
        if (result.Exists(point => !HasPlace(point)))
        {
            error = "Every point needs a finite time and position.";
            return null;
        }

        if (result.Count < 3)
        {
            return result;
        }

        var path = new CutscenePath();
        path.SetPoints(result, shape, FollowPathEase.None, up);
        int last = result.Count - 1;
        double length = path.DistanceToPoint(last);
        double start = result[0].Time!.Value;
        double duration = result[last].Time!.Value - start;
        if (!(duration > 0d))
        {
            error = "The time of the last point must be later than the first one.";
            return null;
        }

        float previous = result[0].Time!.Value;
        for (int index = 1; index <= last; index++)
        {
            bool waits = path.DistanceToPoint(index) <= path.DistanceToPoint(index - 1);
            float time = index == last
                ? result[last].Time!.Value
                : MathF.Round((float)(start + duration * path.DistanceToPoint(index) / length), 6);
            if (waits || !(time > previous))
            {
                error = $"The points {index.ToString(CultureInfo.InvariantCulture)} and {(index + 1).ToString(CultureInfo.InvariantCulture)} are at the same place: they would get the same time.";
                return null;
            }

            result[index].Time = time;
            previous = time;
        }

        return result;
    }

    /// <summary>A new list with one more point after the last one: one second later and one unit further along X.</summary>
    public static List<FollowPathPoint> Append(IReadOnlyList<FollowPathPoint> points)
    {
        List<FollowPathPoint> result = Copy(points);
        FollowPathPoint? last = result.Count > 0 ? result[^1] : null;
        result.Add(new FollowPathPoint
        {
            Time = last == null ? 0f : last.Time.GetValueOrDefault() + 1f,
            Position = last == null ? Vector3.Zero : last.Position.GetValueOrDefault() + Vector3.UnitX,
        });
        return result;
    }

    /// <summary>
    /// A new list with a point at <paramref name="time"/> where the path is at that time: on <paramref name="path"/> when given,
    /// which is the one of these points as the action plays it, else on the line between two points, on the first point before
    /// it, on the last point after it. A time that already has a point is refused.
    /// </summary>
    public static List<FollowPathPoint>? TryInsertAt(
        IReadOnlyList<FollowPathPoint> points, float time, out int index, out string error, CutscenePath? path = null)
    {
        ArgumentNullException.ThrowIfNull(points);

        index = 0;
        if (!float.IsFinite(time) || time < 0f)
        {
            error = "A time must be a number of seconds greater than or equal to zero.";
            return null;
        }

        while (index < points.Count && points[index].Time.GetValueOrDefault() < time)
        {
            index++;
        }

        if (index < points.Count && points[index].Time.GetValueOrDefault() == time)
        {
            error = $"There is already a point at {Format(time)} s.";
            return null;
        }

        Vector3 position = Vector3.Zero;
        if (path != null)
        {
            position = path.PositionAt(time);
        }
        else if (points.Count > 0)
        {
            if (index == 0)
            {
                position = points[0].Position.GetValueOrDefault();
            }
            else if (index == points.Count)
            {
                position = points[^1].Position.GetValueOrDefault();
            }
            else
            {
                float start = points[index - 1].Time.GetValueOrDefault();
                float share = (time - start) / (points[index].Time.GetValueOrDefault() - start);
                position = Vector3.Lerp(points[index - 1].Position.GetValueOrDefault(), points[index].Position.GetValueOrDefault(), share);
            }
        }

        error = string.Empty;
        List<FollowPathPoint> result = Copy(points);
        result.Insert(index, new FollowPathPoint { Time = time, Position = position });
        return result;
    }

    public static List<FollowPathPoint>? TryRemove(IReadOnlyList<FollowPathPoint> points, int index, out string error)
    {
        if (!HasPoint(points, index, out error))
        {
            return null;
        }

        if (points.Count == 1)
        {
            error = "A FollowPath keeps at least one point.";
            return null;
        }

        List<FollowPathPoint> result = Copy(points);
        result.RemoveAt(index);
        return result;
    }

    /// <summary>The <c>seconds</c> of an action with these points: raised to the time of the last one when it is too short.</summary>
    public static float? RaisedSeconds(float? seconds, IReadOnlyList<FollowPathPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        return seconds is { } value && points.Count > 0 && points[^1].Time is { } last && value < last ? last : seconds;
    }

    private static bool HasPoint(IReadOnlyList<FollowPathPoint> points, int index, out string error)
    {
        ArgumentNullException.ThrowIfNull(points);

        bool exists = index >= 0 && index < points.Count;
        error = exists ? string.Empty : "The point is not in the path.";
        return exists;
    }

    private static void CopyErrors(Dictionary<string, string> source, Dictionary<string, string> target)
    {
        foreach (KeyValuePair<string, string> error in source)
        {
            target[error.Key] = error.Value;
        }
    }

    private static string Format(float seconds) => seconds.ToString("0.###", CultureInfo.InvariantCulture);
}
