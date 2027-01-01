using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The place of the entity of a <see cref="FollowPathCutsceneActionData"/> as a function of the time since the start of the
/// action (ADR-0638): linear between two points, on the first point before its time and on the last one from its time on, as the
/// action plays it. Filled once with <see cref="SetPoints"/>; reading it allocates nothing.
/// </summary>
public sealed class CutscenePath
{
    private float[] _times = Array.Empty<float>();
    private Vector3[] _positions = Array.Empty<Vector3>();

    /// <summary>The number of points.</summary>
    public int Count { get; private set; }

    /// <summary>The time of the first point, 0 without points.</summary>
    public float StartSeconds => Count == 0 ? 0f : _times[0];

    /// <summary>The time of the last point, 0 without points.</summary>
    public float EndSeconds => Count == 0 ? 0f : _times[Count - 1];

    /// <summary>Takes the times and positions of <paramref name="points"/>; allocates only when there are more than before.</summary>
    public void SetPoints(IReadOnlyList<FollowPathPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        Count = points.Count;
        if (_times.Length < Count)
        {
            _times = new float[Count];
            _positions = new Vector3[Count];
        }

        for (int index = 0; index < Count; index++)
        {
            _times[index] = points[index].Time.GetValueOrDefault();
            _positions[index] = points[index].Position.GetValueOrDefault();
        }
    }

    /// <summary>The position at <paramref name="seconds"/> since the start of the action; zero without points.</summary>
    public Vector3 PositionAt(double seconds)
    {
        if (Count == 0)
        {
            return Vector3.Zero;
        }

        int last = Count - 1;
        if (last == 0 || seconds <= _times[0])
        {
            return _positions[0];
        }

        if (seconds >= _times[last])
        {
            return _positions[last];
        }

        // The last segment that starts at or before the time.
        int low = 0;
        int high = last - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_times[middle] <= seconds)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        float from = _times[low];
        float to = _times[low + 1];
        float amount = (float)((seconds - from) / (to - from));
        return Vector3.Lerp(_positions[low], _positions[low + 1], amount);
    }
}
