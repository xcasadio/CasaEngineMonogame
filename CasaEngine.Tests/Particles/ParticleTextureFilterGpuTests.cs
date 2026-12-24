using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The texture filter of an emitter drawn by the particle renderer (ADR-0472). The texture has two texels, black and white,
/// side by side: drawn large, a <see cref="ParticleTextureFilter.Point"/> quad has these two colours only, and a
/// <see cref="ParticleTextureFilter.Linear"/> one has the greys between them.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParticleTextureFilterGpuTests
{
    private const int Size = 32;

    [GpuFact]
    public void Point_DrawsBlocks_AndLinear_DrawsAGradient()
        => Run((scene, renderer) =>
        {
            Color[] point = Draw(scene, renderer, out _, Quad(ParticleTextureFilter.Point, 0f, 2f));
            Color[] linear = Draw(scene, renderer, out _, Quad(ParticleTextureFilter.Linear, 0f, 2f));

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Assert.Equal(x < Size / 2 ? Color.Black : Color.White, point[y * Size + x]);
                }
            }
            Assert.True(Greys(linear, 0, Size) > 100, "the linear quad has greys");
        });

    [GpuFact]
    public void TwoEmitters_KeepTheirOwnFilter_InOneFlush()
        => Run((scene, renderer) =>
        {
            Color[] pixels = Draw(scene, renderer, out RenderStats stats,
                Quad(ParticleTextureFilter.Point, -0.5f, 1f), Quad(ParticleTextureFilter.Linear, 0.5f, 1f));
            Assert.Equal(0, Greys(pixels, 0, Size / 2));
            Assert.True(Greys(pixels, Size / 2, Size) > 50, "the linear quad has greys");
            Assert.Equal(2, stats.DrawCalls);

            pixels = Draw(scene, renderer, out _,
                Quad(ParticleTextureFilter.Linear, -0.5f, 1f), Quad(ParticleTextureFilter.Point, 0.5f, 1f));
            Assert.True(Greys(pixels, 0, Size / 2) > 50, "the linear quad has greys");
            Assert.Equal(0, Greys(pixels, Size / 2, Size));

            Draw(scene, renderer, out stats, Quad(ParticleTextureFilter.Point, -0.5f, 1f), Quad(ParticleTextureFilter.Point, 0.5f, 1f));
            Assert.Equal(1, stats.DrawCalls);
        });

    [GpuFact]
    public void AfterAMesh_TheQuadsGetTheirFilterBack()
        => Run((scene, renderer) =>
        {
            var model = ParticleHdrColorGpuTests.CreateModel();
            var assets = new AssetContentManager();
            assets.Initialize(scene.Device);
            ParticleHdrColorGpuTests.ConfigureCatalog(assets, model);
            using var resources = new ParticleMeshResources(ParticleHdrColorGpuTests.CreateMeshAsset().Emitters[0], assets);
            var mesh = new ParticleRenderPacket
            {
                RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity,
                Color = Color.White, Alpha = 1f, Size = new Vector2(0.01f), Position = new Vector3(0f, -1f, 0f),
            };
            try
            {
                Color[] pixels = Draw(scene, renderer, out RenderStats stats, Quad(ParticleTextureFilter.Point, -0.5f, 1f), mesh,
                    Quad(ParticleTextureFilter.Point, 0.5f, 1f));
                Assert.Equal(3, stats.DrawCalls);
                Assert.Equal(0, Greys(pixels, 0, Size));

                pixels = Draw(scene, renderer, out _, Quad(ParticleTextureFilter.Point, -0.5f, 1f), mesh,
                    Quad(ParticleTextureFilter.Linear, 0.5f, 1f));
                Assert.Equal(0, Greys(pixels, 0, Size / 2));
                Assert.True(Greys(pixels, Size / 2, Size) > 50, "the linear quad has greys");
            }
            finally
            {
                model.Meshes[0].VertexBuffer?.Dispose();
                model.Meshes[0].IndexBuffer?.Dispose();
            }
        });

    [GpuFact]
    public void APointDraw_RestoresTheSampler_AndAllocatesNothing()
        => Run((scene, renderer) =>
        {
            var packets = new[] { Quad(ParticleTextureFilter.Point, -0.5f, 1f), Quad(ParticleTextureFilter.Linear, 0f, 1f), Quad(ParticleTextureFilter.Point, 0.5f, 1f) };
            var device = scene.Device;
            device.SetRenderTarget(scene.Target);
            device.SamplerStates[0] = SamplerState.AnisotropicWrap;
            var frame = scene.Frame;
            var gameTime = new GameTime();

            void DrawAll(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    renderer.Update(gameTime);
                    renderer.Submit(packets);
                    renderer.Flush(in frame);
                }
            }

            DrawAll(30);
            long before = AllocationWindow.Start();
            DrawAll(60);

            Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Same(SamplerState.AnisotropicWrap, device.SamplerStates[0]);
            device.SetRenderTarget(null);
        });

    private static void Run(Action<ParticleHdrColorGpuTests.Scene, ParticleRendererComponent> body)
        => ParticleHdrColorGpuTests.Run(SurfaceFormat.Color, linear: false, (scene, renderer) =>
        {
            // The texture of an emitter without one: the renderer disposes it.
            var field = typeof(ParticleRendererComponent).GetField("_fallbackTexture", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var texture = new Texture2D(scene.Device, 2, 1);
            texture.SetData(new[] { Color.Black, Color.White });
            ((Texture2D)field.GetValue(renderer)!).Dispose();
            field.SetValue(renderer, texture);
            scene.Clear = new Vector4(0f, 0f, 0f, 1f);
            body(scene, renderer);
        });

    private static ParticleRenderPacket Quad(ParticleTextureFilter filter, float x, float size)
    {
        ParticleRenderPacket packet = ParticleHdrColorGpuTests.Quad(Color.White, ParticleBlendMode.Alpha, new Vector3(x, 0f, 0f), size);
        packet.TextureFilter = filter;
        return packet;
    }

    private static Color[] Draw(ParticleHdrColorGpuTests.Scene scene, ParticleRendererComponent renderer, out RenderStats stats, params ParticleRenderPacket[] packets)
    {
        stats = new RenderStats();
        scene.Begin();
        var frame = scene.Frame;
        renderer.Submit(packets);
        renderer.Flush(in frame, stats);
        scene.Device.SetRenderTarget(null);
        var pixels = new Color[Size * Size];
        scene.Target.GetData(pixels);
        return pixels;
    }

    private static int Greys(Color[] pixels, int fromColumn, int toColumn)
    {
        int count = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int column = i % Size;
            if (column >= fromColumn && column < toColumn && pixels[i].R is > 5 and < 250)
            {
                count++;
            }
        }
        return count;
    }
}
