using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The GPU query of the occlusion test of a lens flare (ADR-0262): the members of <see cref="OcclusionQuery"/> the test
/// uses, so the logic of <see cref="LensFlareOcclusionState"/> can be exercised without a device.
/// </summary>
internal interface IVisibilityQuery : IDisposable
{
    void Begin();

    void End();

    /// <summary>True when the result can be read without waiting.</summary>
    bool IsComplete { get; }

    /// <summary>Number of pixels that passed the depth test between <see cref="Begin"/> and <see cref="End"/>.</summary>
    int PixelCount { get; }
}

/// <summary><see cref="IVisibilityQuery"/> over an <see cref="OcclusionQuery"/> of MonoGame (not available in the Reach profile).</summary>
internal sealed class GpuVisibilityQuery : IVisibilityQuery
{
    private readonly OcclusionQuery _query;

    public GpuVisibilityQuery(GraphicsDevice device)
    {
        _query = new OcclusionQuery(device);
    }

    public void Begin() => _query.Begin();

    public void End() => _query.End();

    public bool IsComplete => _query.IsComplete;

    public int PixelCount => _query.PixelCount;

    public void Dispose() => _query.Dispose();
}

/// <summary>
/// Pure computations of the occlusion of a lens flare (ADR-0262): the test square, the visibility a query result gives, the
/// depth the square is drawn at, the fade step. No device, no allocation.
/// </summary>
internal static class LensFlareOcclusion
{
    /// <summary>
    /// Side in pixels of the test square: <paramref name="occlusionSize"/> times the reference size
    /// <c>(int)(size * viewportWidth)</c> of the flare, at least one pixel.
    /// </summary>
    public static int ComputeSide(float size, float occlusionSize, int viewportWidth)
    {
        int reference = (int)(size * viewportWidth);
        int side = (int)(reference * occlusionSize);
        return side < 1 ? 1 : side;
    }

    /// <summary>
    /// The square of side <paramref name="side"/> centred on <paramref name="source"/> (in pixels relative to the top left
    /// corner of the view), clipped to the view. Empty when it lies entirely outside the view.
    /// </summary>
    public static Rectangle ComputeSquare(Point source, int side, int viewportWidth, int viewportHeight)
    {
        int left = Math.Max(source.X - side / 2, 0);
        int top = Math.Max(source.Y - side / 2, 0);
        int right = Math.Min(source.X - side / 2 + side, viewportWidth);
        int bottom = Math.Min(source.Y - side / 2 + side, viewportHeight);

        if (right <= left || bottom <= top)
        {
            return Rectangle.Empty;
        }

        return new Rectangle(left, top, right - left, bottom - top);
    }

    /// <summary>Share of the <paramref name="area"/> of the square that passed the depth test, within [0, 1].</summary>
    public static float ComputeVisibility(int pixelCount, int area)
    {
        if (area <= 0 || pixelCount <= 0)
        {
            return 0f;
        }

        return pixelCount >= area ? 1f : pixelCount / (float)area;
    }

    /// <summary>
    /// Normalized depth (0 near plane, 1 far plane) the test square is drawn at: that of the source, within [0, 1]. A source
    /// beyond the far plane (a sun) gives exactly 1, the depth of the cleared buffer, which the test passes (less or equal)
    /// wherever nothing was drawn. The source must be in front of the camera (positive clip <c>w</c>).
    /// </summary>
    public static float ComputeDepth(Vector3 sourcePosition, Matrix viewProjection)
    {
        Vector4 clip = Vector4.Transform(new Vector4(sourcePosition, 1f), viewProjection);
        float depth = clip.Z / clip.W;

        if (!(depth > 0f))
        {
            return 0f;
        }

        return depth < 1f ? depth : 1f;
    }

    /// <summary>
    /// One step of the fade: <paramref name="current"/> covers the share <c>1 - exp(-rate * dt)</c> of its gap to
    /// <paramref name="target"/>. A rate of zero or less follows the target at once.
    /// </summary>
    public static float Advance(float current, float target, float rate, float dt)
    {
        if (rate <= 0f)
        {
            return target;
        }

        if (dt <= 0f)
        {
            return current;
        }

        return current + (target - current) * (1f - MathF.Exp(-rate * dt));
    }
}

/// <summary>
/// The measure of the occlusion of one lens flare in one view (ADR-0262): two queries used in turn, the visibility they
/// measured and the smoothed visibility the flare is drawn with. A query is begun only when it is free (never begun, or its
/// result already read); a pending one is never restarted, and a result is read only when it is complete.
/// </summary>
internal sealed class LensFlareOcclusionState : IDisposable
{
    private const int QueryCount = 2;

    private readonly IVisibilityQuery[] _queries = new IVisibilityQuery[QueryCount];
    private readonly bool[] _pending = new bool[QueryCount];
    private readonly int[] _areas = new int[QueryCount];
    private readonly long[] _sequences = new long[QueryCount];
    private long _issued;
    private long _accepted;
    private int _next;
    private int _active = -1;

    /// <summary>True once a result has been read; before it nothing is drawn.</summary>
    public bool HasResult { get; private set; }

    /// <summary>The last visibility measured, within [0, 1].</summary>
    public float Measured { get; private set; }

    /// <summary>The visibility the flare is drawn with: the first measure, then the measure approached by <see cref="Advance"/>.</summary>
    public float Visibility { get; private set; }

    /// <summary>Number of queries not yet read.</summary>
    public int PendingCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < QueryCount; i++)
            {
                if (_pending[i])
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Reads the results that are complete, oldest query first; never waits.</summary>
    public void CollectResults()
    {
        if (_sequences[0] <= _sequences[1])
        {
            Collect(0);
            Collect(1);
        }
        else
        {
            Collect(1);
            Collect(0);
        }
    }

    private void Collect(int index)
    {
        if (!_pending[index] || !_queries[index].IsComplete)
        {
            return;
        }

        _pending[index] = false;

        // A result older than one already taken is dropped (the queries of a device complete in order, this only guards it).
        if (_sequences[index] <= _accepted)
        {
            return;
        }

        _accepted = _sequences[index];
        Measured = LensFlareOcclusion.ComputeVisibility(_queries[index].PixelCount, _areas[index]);

        if (!HasResult)
        {
            HasResult = true;
            Visibility = Measured;
        }
    }

    /// <summary>
    /// Begins a query on a free slot (creating its query with <paramref name="createQuery"/> the first time) for a square of
    /// <paramref name="area"/> pixels; false, nothing begun, when both are pending. <see cref="End"/> must follow.
    /// </summary>
    public bool TryBegin(Func<IVisibilityQuery> createQuery, int area)
    {
        System.Diagnostics.Debug.Assert(_active < 0, "LensFlareOcclusionState.TryBegin while a query is active.");

        int index = -1;
        for (int i = 0; i < QueryCount && index < 0; i++)
        {
            int candidate = (_next + i) % QueryCount;
            if (!_pending[candidate])
            {
                index = candidate;
            }
        }

        if (index < 0)
        {
            return false;
        }

        _queries[index] ??= createQuery();
        _queries[index].Begin();
        _active = index;
        _areas[index] = area;
        _sequences[index] = ++_issued;
        return true;
    }

    /// <summary>Ends the query begun by <see cref="TryBegin"/>; its result is read later by <see cref="CollectResults"/>.</summary>
    public void End()
    {
        System.Diagnostics.Debug.Assert(_active >= 0, "LensFlareOcclusionState.End without TryBegin.");

        int index = _active;
        _active = -1;
        _queries[index].End();
        _pending[index] = true;
        _next = (index + 1) % QueryCount;
    }

    /// <summary>Moves the visibility toward its measure by the step of <paramref name="dt"/> seconds at <paramref name="rate"/> per second.</summary>
    public void Advance(float dt, float rate)
    {
        if (HasResult)
        {
            Visibility = LensFlareOcclusion.Advance(Visibility, Measured, rate, dt);
        }
    }

    public void Dispose()
    {
        for (int i = 0; i < QueryCount; i++)
        {
            _queries[i]?.Dispose();
            _queries[i] = null;
            _pending[i] = false;
        }
    }
}
