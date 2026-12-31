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
/// Lifetime: call <see cref="DisposeAll"/> when the game exits or the device is reset.
/// </summary>
public sealed class RenderTargetPool : IDisposable
{
    // Key = (width, height, surfaceFormat, depthFormat, mipMap)
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat, bool), Queue<RenderTarget2D>> _pool = new();
    private readonly GraphicsDevice _graphicsDevice;
    private bool _disposed;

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
            foreach (var queue in _pool.Values) count += queue.Count;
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

        if (_pool.TryGetValue(key, out var queue) && queue.Count > 0)
        {
            return queue.Dequeue();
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

        if (!_pool.TryGetValue(key, out var queue))
        {
            queue = new Queue<RenderTarget2D>();
            _pool[key] = queue;
        }

        queue.Enqueue(rt);
    }

    /// <summary>
    /// Disposes and removes all pooled render targets that are currently free
    /// (not acquired). Safe to call periodically to trim memory usage.
    /// </summary>
    public void Trim()
    {
        foreach (var queue in _pool.Values)
        {
            while (queue.TryDequeue(out var rt))
            {
                TotalCount--;
                rt.Dispose();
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
        if (!_pool.TryGetValue(key, out var queue))
        {
            return 0;
        }

        int disposed = 0;
        while (queue.TryDequeue(out var rt))
        {
            TotalCount--;
            disposed++;
            rt.Dispose();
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
