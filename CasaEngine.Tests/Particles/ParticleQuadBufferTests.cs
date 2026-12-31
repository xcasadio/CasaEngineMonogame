using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Reflection;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The vertex buffer of the particle renderer (ADR-0590): it at least doubles, so a crowd that grows slowly does not make a buffer per view.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParticleQuadBufferTests
{
    [GpuFact]
    public void TheVertexBuffer_DoublesWhenItIsFull_AndServesTheNextViews()
    {
        Run((renderer, draw) =>
        {
            draw(1);
            DynamicVertexBuffer first = Buffer(renderer);
            int quads = first.VertexCount / 4;

            draw(quads + 1);
            DynamicVertexBuffer second = Buffer(renderer);
            Assert.NotSame(first, second);
            Assert.Equal(first.VertexCount * 2, second.VertexCount);

            foreach (int more in new[] { 2, 3, 50, quads })
            {
                draw(quads + more);
                Assert.Same(second, Buffer(renderer));
            }

            // More than the double: what the view needs.
            draw(quads * 5);
            Assert.Equal(quads * 5 * 4, Buffer(renderer).VertexCount);
        });
    }

    [GpuFact]
    public void ReservationsThatGrowOneByOne_KeepTheVertexBuffer()
    {
        Run((renderer, draw) =>
        {
            draw(1);
            int quads = Buffer(renderer).VertexCount / 4;
            renderer.ReserveCapacity(1, quads + 1);
            draw(1);
            DynamicVertexBuffer buffer = Buffer(renderer);
            for (int component = 0; component < 20; component++)
            {
                renderer.ReserveCapacity(1, 1);
                draw(1);
                Assert.Same(buffer, Buffer(renderer));
            }
        });
    }

    private static void Run(Action<ParticleRendererComponent, Action<int>> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            GpuDeviceHost host = GpuDeviceHost.Instance;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            test(renderer, quads => VisualEffectTrailDrawTests.Render(renderer, host.GraphicsDevice, () =>
            {
                for (int quad = 0; quad < quads; quad++)
                {
                    renderer.Submit(new ParticleRenderPacket { Size = Vector2.One, Color = Color.White, Alpha = 1f, FlipbookColumns = 1, FlipbookRows = 1 });
                }
            }));
        });

    private static DynamicVertexBuffer Buffer(ParticleRendererComponent renderer)
        => (DynamicVertexBuffer)typeof(ParticleRendererComponent).GetField("_vertexBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
}
