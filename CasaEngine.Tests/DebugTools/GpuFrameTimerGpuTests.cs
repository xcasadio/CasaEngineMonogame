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
    private const int LightQuads = 20;
    private const int HeavyQuads = 400;
    private const int Frames = 20;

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
                var (light, heavy) = Measure(device, target, spriteBatch, texture, queries);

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

    // The shortest time the card gives each pass. A timestamp counts real time: another program drawing on the card, or a card
    // that leaves its low clock, only lengthens a pass, so the mean of a few frames does not measure the work. Both passes are
    // drawn in every frame, so that they meet the same card.
    private static (float Light, float Heavy) Measure(GraphicsDevice device, RenderTarget2D target, SpriteBatch spriteBatch,
        Texture2D texture, GlGpuQueries queries)
    {
        using var timer = new GpuFrameTimer(queries);
        var recorder = new FrameRecorder { Gpu = timer };
        var pixel = new Color[1];
        var light = float.MaxValue;
        var heavy = float.MaxValue;
        var lightSum = 0f;
        var heavySum = 0f;
        var read = 0;
        for (var frame = 0; frame < 200 && read < Frames; frame++)
        {
            recorder.BeginFrame();
            device.SetRenderTarget(target);
            // Only the step named draw and those inside it are timed: draw is step 0, light 1, heavy 2.
            recorder.Begin("draw");
            Draw(recorder, "light", LightQuads, spriteBatch, texture);
            Draw(recorder, "heavy", HeavyQuads, spriteBatch, texture);
            recorder.End();
            device.SetRenderTarget(null);
            recorder.EndFrame();
            // Submits the work, as the presentation of a game does: the results come from a card that has started.
            target.GetData(0, new Rectangle(0, 0, 1, 1), pixel, 0, 1);

            var count = timer.SampleCount;
            if (count > read)
            {
                // The timer gives means: the frames it read now are what they added to the sums.
                var newLightSum = timer.Average(1) * count;
                var newHeavySum = timer.Average(2) * count;
                light = Math.Min(light, (newLightSum - lightSum) / (count - read));
                heavy = Math.Min(heavy, (newHeavySum - heavySum) / (count - read));
                lightSum = newLightSum;
                heavySum = newHeavySum;
                read = count;
            }
        }

        Assert.True(read >= Frames, $"{read} results read");
        return (light, heavy);
    }

    private static void Draw(FrameRecorder recorder, string step, int quads, SpriteBatch spriteBatch, Texture2D texture)
    {
        recorder.Begin(step);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        for (var i = 0; i < quads; i++)
        {
            spriteBatch.Draw(texture, new Rectangle(0, 0, Size, Size), new Color(1, 1, 1, 1));
        }

        spriteBatch.End();
        recorder.End();
    }
}
