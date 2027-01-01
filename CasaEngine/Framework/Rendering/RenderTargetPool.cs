using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// A simple pool of <see cref="RenderTarget2D"/> objects keyed by (width, height, format, depth, mipmaps).
/// Avoids repeated GPU allocation/deallocation when views are resized during docking operations.
///
/// Usage:
/// <code>
/// var rt = RenderTargetPool.Shared.Acquire(width, height, SurfaceFormat.Color, DepthFormat.Depth24);
/// // ... use rt ...
/// RenderTargetPool.Shared.Release(rt);
/// </code>
///
/// Lifetime: call <see cref="DisposeAll"/> when the game exits or the device is reset. While the game runs,
/// the engine frees the targets nobody took for a while (ADR-0630).
/// </summary>
public sealed class RenderTargetPool : IDisposable
{
    // Key = (width, height, surfaceFormat, depthFormat, mipMap)
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat, bool), List<(RenderTarget2D Target, long ReleasedAt)>> _pool = new();

    // A free target unused for this long is freed (ADR-0630). Elapsed time, not frames: the frame rate does not change it.
    private static readonly long IdleDelay = 5 * Stopwatch.Frequency;
    private readonly GraphicsDevice _graphicsDevice;
    private bool _disposed;

    // Stamps the releases, in Stopwatch ticks. A test replaces it.
    internal Func<long> Clock { get; set; } = Stopwatch.GetTimestamp;

    /// <summary>A process-wide shared pool. Assign to the engine's GameManager or CasaEngineGame.</summary>
    public static RenderTargetPool Shared { get; set; }

    /// <summary>
    /// Total number of render targets currently tracked (acquired + in pool).
    /// Useful for leak detection in tests/sandbox.
    /// </summary>
    public int TotalCount { get; private set; }

    /// <summary>Number of render targets currently available in the pool (not in use).</summary>
    public int FreeCount
    {
        get
        {
            int count = 0;
            foreach (var free in _pool.Values) count += free.Count;
            return count;
        }
    }

    public RenderTargetPool(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
    }

    public static RenderTargetPool Resolve(RenderTargetPool renderTargetPool)
    {
        return renderTargetPool ?? Shared;
    }

    /// <summary>
    /// Returns an RT with the requested dimensions and format.
    /// If a matching RT is in the pool it is reused; otherwise a new one is created.
    /// </summary>
    /// <param name="mipMap">True for a target with a full mipmap chain, that the device fills each time the target is unbound.</param>
    public RenderTarget2D Acquire(
        int           width,
        int           height,
        SurfaceFormat surfaceFormat = SurfaceFormat.Color,
        DepthFormat   depthFormat   = DepthFormat.Depth24,
        bool          mipMap        = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var key = (width, height, surfaceFormat, depthFormat, mipMap);

        if (_pool.TryGetValue(key, out var free) && free.Count > 0)
        {
            // The most recently released first, so the targets a frame does not need grow old and are freed.
            var target = free[^1].Target;
            free.RemoveAt(free.Count - 1);
            return target;
        }

        // Create a brand-new RT. The count grows once the target exists: a format the device refuses throws from the
        // constructor and must not leave a phantom target in the count (the colour pipeline probes HDR formats).
        var renderTarget = new RenderTarget2D(
            _graphicsDevice,
            Math.Max(1, width),
            Math.Max(1, height),
            mipMap,
            surfaceFormat,
            depthFormat,
            0,
            RenderTargetUsage.PreserveContents);
        TotalCount++;
        return renderTarget;
    }

    /// <summary>
    /// Returns a render target to the pool so it can be reused.
    /// The caller must NOT use <paramref name="rt"/> after calling this.
    /// </summary>
    public void Release(RenderTarget2D rt)
    {
        if (_disposed || rt.IsDisposed)
        {
            return;
        }

        var key = (rt.Width, rt.Height, rt.Format, rt.DepthStencilFormat, rt.LevelCount > 1);

        if (!_pool.TryGetValue(key, out var free))
        {
            free = new List<(RenderTarget2D Target, long ReleasedAt)>();
            _pool[key] = free;
        }

        free.Add((rt, Clock()));
    }

    /// <summary>
    /// Disposes the free targets released more than five seconds before <paramref name="now"/> (a
    /// <see cref="Stopwatch.GetTimestamp"/> value) and returns how many. The engine calls it between two frames, so a
    /// target is never disposed while a draw still uses it. A target taken again every frame is never that old.
    /// </summary>
    internal int ReleaseIdle(long now)
    {
        var disposed = 0;
        foreach (var pair in _pool)
        {
            // Released in order, so the oldest are at the front.
            var free = pair.Value;
            var idle = 0;
            while (idle < free.Count && now - free[idle].ReleasedAt > IdleDelay)
            {
                free[idle].Target.Dispose();
                idle++;
            }

            free.RemoveRange(0, idle);
            TotalCount -= idle;
            disposed += idle;

            if (free.Count == 0)
            {
                _pool.Remove(pair.Key);
            }
        }

        return disposed;
    }

    /// <summary>
    /// Disposes and removes all pooled render targets that are currently free
    /// (not acquired). Safe to call periodically to trim memory usage.
    /// </summary>
    public void Trim()
    {
        foreach (var free in _pool.Values)
        {
            foreach (var entry in free)
            {
                TotalCount--;
                entry.Target.Dispose();
            }
        }
        _pool.Clear();
    }

    /// <summary>
    /// Disposes the free (not acquired) render targets of one exact (width, height, format, depth, mipmaps) key and returns how many
    /// were disposed. Targets of other keys, and targets currently acquired, are left alone.
    /// </summary>
    public int TrimFree(int width, int height, SurfaceFormat surfaceFormat, DepthFormat depthFormat, bool mipMap = false)
    {
        var key = (width, height, surfaceFormat, depthFormat, mipMap);
        if (!_pool.TryGetValue(key, out var free))
        {
            return 0;
        }

        int disposed = 0;
        foreach (var entry in free)
        {
            TotalCount--;
            disposed++;
            entry.Target.Dispose();
        }

        _pool.Remove(key);
        return disposed;
    }

    /// <summary>
    /// Disposes all render targets in the pool (does not affect acquired RTs).
    /// Should be called on game exit or device reset.
    /// </summary>
    public void DisposeAll() => Trim();

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            Trim();
        }
    }
}
