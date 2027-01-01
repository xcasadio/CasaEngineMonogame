using System.Diagnostics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>A surface that changes size gives its old targets back to the pool, which frees them once they stay unused.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class RenderTargetPoolIdleGpuTests(ITestOutputHelper output)
{
    [GpuFact]
    public void ASurfaceThatPassedThroughAHundredSizes_KeepsOnlyItsCurrentTargetOnceTheOthersAreIdle()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var pool = new RenderTargetPool(device);
            using var surface = new RenderTargetSurface(device, 300, 200, renderTargetPool: pool);

            for (var i = 1; i < 100; i++)
            {
                surface.EnsureSize(300 + i, 200);
                Draw(device, surface, Color.Red);
            }

            var peak = pool.TotalCount;
            var peakBytes = Bytes(surface, peak);

            pool.ReleaseIdle(Stopwatch.GetTimestamp() + Stopwatch.Frequency * 3600);

            output.WriteLine($"targets before sweep: {peak} (~{peakBytes / 1048576.0:F1} MB), after: {pool.TotalCount} (~{Bytes(surface, pool.TotalCount) / 1048576.0:F1} MB)");
            Assert.Equal(100, peak);
            Assert.Equal(1, pool.TotalCount);
            Assert.False(surface.RenderTarget.IsDisposed);
            Assert.Equal(Color.Red, ReadPixel(surface.RenderTarget));
            Draw(device, surface, Color.Lime);
            Assert.Equal(Color.Lime, ReadPixel(surface.RenderTarget));
        });
    }

    [GpuFact]
    public void ATargetReleasedAndTakenAgainEveryFrame_IsNeverFreed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var pool = new RenderTargetPool(GpuDeviceHost.Instance.GraphicsDevice);
            var now = 0L;
            pool.Clock = () => now;
            var first = pool.Acquire(32, 32);

            for (var frame = 1; frame <= 100; frame++)
            {
                pool.Release(first);
                // One second per frame: far longer than the delay in total, never longer since the last release.
                now = Stopwatch.Frequency * frame;
                pool.ReleaseIdle(now);
                Assert.Same(first, pool.Acquire(32, 32));
            }

            Assert.False(first.IsDisposed);
            Assert.Equal(1, pool.TotalCount);
            first.Dispose();
        });
    }

    [GpuFact]
    public void TargetsBeyondWhatEveryFrameNeeds_AreFreed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var now = 0L;
            using var pool = new RenderTargetPool(GpuDeviceHost.Instance.GraphicsDevice);
            pool.Clock = () => now;
            var targets = new[] { pool.Acquire(32, 32), pool.Acquire(32, 32), pool.Acquire(32, 32) };
            foreach (var target in targets)
            {
                pool.Release(target);
            }

            // From here a frame needs one target of that size.
            for (var frame = 1; frame <= 10; frame++)
            {
                now = Stopwatch.Frequency * frame;
                pool.ReleaseIdle(now);
                var taken = pool.Acquire(32, 32);
                Assert.False(taken.IsDisposed);
                pool.Release(taken);
            }

            Assert.Equal(1, pool.TotalCount);
            Assert.Single(targets, target => !target.IsDisposed);
        });
    }

    // Colour and depth, four bytes each, of targets the size of the current one.
    private static long Bytes(RenderTargetSurface surface, int count)
        => (long)count * surface.RenderTarget.Width * surface.RenderTarget.Height * 8;

    private static void Draw(GraphicsDevice device, RenderTargetSurface surface, Color color)
    {
        surface.Apply(device);
        device.Clear(color);
        surface.Restore(device);
    }

    private static Color ReadPixel(RenderTarget2D target)
    {
        var pixel = new Color[1];
        target.GetData(0, new Rectangle(0, 0, 1, 1), pixel, 0, 1);
        return pixel[0];
    }
}
