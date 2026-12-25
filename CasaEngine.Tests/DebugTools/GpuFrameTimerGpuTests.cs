using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The timestamp queries of <c>perf.gpu</c> on the card of the machine.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GpuFrameTimerGpuTests
{
    private const int Size = 1024;

    [GpuFact]
    public void AHeavierPass_CostsMore_AndLeavesNoOpenGlError()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var support = GlGpuQueries.Open();
            Assert.True(support.Queries != null, support.Reason);
            var queries = (GlGpuQueries)support.Queries;
            using var target = new RenderTarget2D(device, Size, Size);
            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Color.White });
            using var spriteBatch = new SpriteBatch(device);
            queries.Error();
            try
            {
                var light = Measure(device, target, spriteBatch, texture, queries, 20);
                var heavy = Measure(device, target, spriteBatch, texture, queries, 400);

                Assert.True(light > 0f, $"light pass: {light} ms");
                Assert.True(heavy > light * 3f, $"light pass: {light} ms, heavy pass: {heavy} ms");
                Assert.Equal(0, queries.Error());
            }
            finally
            {
                device.SetRenderTarget(null);
            }
        });
    }

    // The mean time the card gives a pass of this many quads over the whole target.
    private static float Measure(GraphicsDevice device, RenderTarget2D target, SpriteBatch spriteBatch, Texture2D texture,
        GlGpuQueries queries, int quads)
    {
        using var timer = new GpuFrameTimer(queries);
        var recorder = new FrameRecorder { Gpu = timer };
        var pixel = new Color[1];
        for (var frame = 0; frame < 200 && timer.SampleCount < 10; frame++)
        {
            recorder.BeginFrame();
            device.SetRenderTarget(target);
            recorder.Begin("draw");
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            for (var i = 0; i < quads; i++)
            {
                spriteBatch.Draw(texture, new Rectangle(0, 0, Size, Size), new Color(1, 1, 1, 1));
            }

            spriteBatch.End();
            recorder.End();
            device.SetRenderTarget(null);
            recorder.EndFrame();
            // Submits the work, as the presentation of a game does: the results come from a card that has started.
            target.GetData(0, new Rectangle(0, 0, 1, 1), pixel, 0, 1);
        }

        Assert.True(timer.SampleCount >= 10, $"{timer.SampleCount} results read");
        return timer.Average(0);
    }
}
