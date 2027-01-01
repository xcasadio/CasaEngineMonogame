using System.Diagnostics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

[Collection(GpuDeviceCollection.Name)]
public sealed class DebugOverlayGpuTests
{
    [GpuFact]
    public void TheTextIsKept_BetweenTwoRefreshes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var spriteBatch = new SpriteBatch(device);
            using var fontSystem = new FontSystem();
            fontSystem.AddFont(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "ttf", "LiberationSans-Regular.ttf")));
            using var surface = new RenderTargetSurface(device, 256, 256);
            var view = new RenderView(new World(), new Camera2dComponent(), surface) { Name = "overlay" };
            long now = 0;
            var overlay = new DebugOverlay(spriteBatch, fontSystem, () => now);
            var viewport = new Rectangle(0, 0, 256, 256);
            try
            {
                surface.Apply(device);
                for (int i = 0; i < 3; i++)
                {
                    overlay.Draw(view, viewport, 0.016f);
                }

                view.RenderStats.DrawCalls = 7;
                now = Stopwatch.Frequency / 4;
                long before = AllocationWindow.Start();
                for (int i = 0; i < 20; i++)
                {
                    overlay.Draw(view, viewport, 0.016f);
                }

                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.Equal(0, allocated);
                Assert.DoesNotContain(overlay.LinesOf(view), line => line.StartsWith("Draws: 7 "));

                now = Stopwatch.Frequency;
                overlay.Draw(view, viewport, 0.016f);

                Assert.Contains(overlay.LinesOf(view), line => line.StartsWith("Draws: 7 "));
            }
            finally
            {
                device.SetRenderTarget(null);
                overlay.Dispose();
            }
        });
    }
}
