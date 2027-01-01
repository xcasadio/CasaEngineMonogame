using System.Reflection;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The HDR colour factor of a particle drawn by the particle renderer (ADR-0397): the base technique and the HDR one draw the same
/// pixels with the factor 1, a quad and a mesh particle read the same value, the factor scales the light before the blending,
/// an 8-bit target clamps, the UI keeps its technique, the device states come back and a draw allocates nothing. The camera
/// looks down on the origin through a 2 × 2 orthographic projection; the cases read the centre pixel of a 32 × 32 target.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParticleHdrColorGpuTests
{
    private const int Size = 32;
    private const float Tolerance = 0.01f;
    private static readonly Guid ModelId = Guid.Parse("3f0c8d0e-58a3-4d55-9a3b-6f3f1d4e0a63");

    /// <summary>
    /// The before and after of the existing particles: quads of the factor 1 (every particle without HDR colour, and every trail)
    /// are drawn with the base technique, the shader they had before the HDR factor, so their pixels do not change by a bit. On
    /// OpenGL the factor of the HDR technique is interpolated across the triangle, and an interpolated 1 can move a pixel by one
    /// level. The base technique is also the one the clone keeps between draws.
    /// </summary>
    [GpuTheory]
    [InlineData(false, SurfaceFormat.Color)]
    [InlineData(true, SurfaceFormat.Color)]
    [InlineData(false, SurfaceFormat.HalfVector4)]
    [InlineData(true, SurfaceFormat.HalfVector4)]
    public void AtTheFactorOne_TheQuadsAreDrawnWithTheBaseTechnique(bool linear, SurfaceFormat format)
    {
        Run(format, linear, (scene, renderer) =>
        {
            Assert.Equal(ParticleRendererComponent.BaseTechniqueName, Effect(renderer).CurrentTechnique.Name);
            var packets = new[]
            {
                Quad(new Color(200, 100, 50, 255), ParticleBlendMode.Alpha, new Vector3(-0.4f, 0f, 0.3f), 1.2f),
                Quad(new Color(30, 160, 220, 128), ParticleBlendMode.Additive, new Vector3(0.3f, 0f, -0.2f), 1.0f),
                Quad(new Color(240, 80, 120, 200), ParticleBlendMode.Multiply, new Vector3(0.1f, 0f, 0.4f), 0.9f),
                Quad(new Color(90, 250, 10, 64), ParticleBlendMode.Alpha, Vector3.Zero, 0.7f),
            };
            packets[3].ColorScale = Vector3.One;
            Assert.All(packets, packet => Assert.True(ParticleRendererComponent.HasUnitColorFactor(in packet)));

            var pixels = scene.RenderAll(renderer, packets);

            Assert.Equal(ParticleRendererComponent.BaseTechniqueName, Effect(renderer).CurrentTechnique.Name);
            Assert.Contains(pixels, value => value != scene.ClearBits);
        });
    }

    /// <summary>
    /// Quads of one render state are cut where the factor changes between 1 and another value, so that each run of quads keeps
    /// one technique; quads with factors other than 1 share the HDR one.
    /// </summary>
    [GpuFact]
    public void TheTechnique_ChangesOnlyWhereTheFactorChangesBetweenOneAndAnotherValue()
    {
        Run(SurfaceFormat.HalfVector4, linear: true, (scene, renderer) =>
        {
            ParticleRenderPacket At(float x, Vector3 factor)
            {
                ParticleRenderPacket packet = Quad(new Color(200, 100, 50, 255), ParticleBlendMode.Additive, new Vector3(x, 0f, 0f), 0.3f);
                packet.ColorScale = factor;
                return packet;
            }

            int DrawCalls(ParticleRenderPacket[] packets, out string technique)
            {
                var stats = new RenderStats();
                var frame = scene.Frame;
                scene.Device.SetRenderTarget(scene.Target);
                renderer.Submit(packets);
                renderer.Flush(in frame, stats);
                scene.Device.SetRenderTarget(null);
                technique = Effect(renderer).CurrentTechnique.Name;
                return stats.DrawCalls;
            }

            Assert.Equal(1, DrawCalls([At(-0.5f, Vector3.One), At(0f, Vector3.One), At(0.5f, Vector3.One)], out string allOne));
            Assert.Equal(ParticleRendererComponent.BaseTechniqueName, allOne);
            Assert.Equal(1, DrawCalls([At(-0.5f, new Vector3(2f)), At(0f, new Vector3(0.5f, 3f, 1f))], out string allHdr));
            Assert.Equal(ParticleRendererComponent.HdrScaleTechniqueName, allHdr);
            Assert.Equal(3, DrawCalls([At(-0.5f, Vector3.One), At(0f, new Vector3(2f)), At(0.5f, Vector3.One)], out string mixed));
            Assert.Equal(ParticleRendererComponent.BaseTechniqueName, mixed);
        });
    }

    /// <summary>
    /// ADR-0397 R1: one HDR particle, drawn as a quad and as a mesh, has the same value: k from its factor alone. A negative
    /// component (a <c>color</c> track scaled by a negative <c>scale_by</c>) is drawn as 0 by both.
    /// </summary>
    [GpuTheory]
    [InlineData(false, 2.0f, 1.0f, 0.5f)]
    [InlineData(true, 2.0f, 1.0f, 0.5f)]
    [InlineData(false, -1.0f, 1.0f, 0.5f)]
    [InlineData(true, -1.0f, 1.0f, 0.5f)]
    [InlineData(false, -2.0f, -0.5f, 3.0f)]
    [InlineData(true, -2.0f, -0.5f, 3.0f)]
    public void AnHdrParticle_HasTheSameValue_AsAQuadAndAsAMesh(bool linear, float red, float green, float blue)
    {
        Run(SurfaceFormat.HalfVector4, linear, (scene, renderer) =>
        {
            var model = CreateModel();
            var assets = new AssetContentManager();
            assets.Initialize(scene.Device);
            ConfigureCatalog(assets, model);
            using var resources = new ParticleMeshResources(CreateMeshAsset().Emitters[0], assets);
            var factor = new Vector3(red, green, blue);
            var colour = new Color(255, 255, 128, 255);
            try
            {
                var quad = Quad(colour, ParticleBlendMode.Alpha, Vector3.Zero, 1.5f);
                quad.ColorScale = factor;
                var mesh = new ParticleRenderPacket
                {
                    RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity,
                    Color = colour, Alpha = 1f, Size = Vector2.One, ColorScale = factor,
                };

                var asQuad = scene.RenderCentre(renderer, quad);
                var asMesh = scene.RenderCentre(renderer, mesh);

                var drawn = Vector3.Max(factor, Vector3.Zero);
                float k = MathF.Max(1.0f, MathF.Max(drawn.X, MathF.Max(drawn.Y, drawn.Z)));
                var expected = k * Decode(new Vector3(1.0f, 1.0f, 128.0f / 255.0f) * drawn / k, linear);
                AssertColor(expected, asQuad, "quad");
                AssertColor(expected, asMesh, "mesh");
            }
            finally
            {
                model.Meshes[0].VertexBuffer?.Dispose();
                model.Meshes[0].IndexBuffer?.Dispose();
            }
        });
    }

    /// <summary>ADR-0397: in additive on the HDR target, the factor 2 adds twice the light of the factor 1, in both pipelines.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFactorTwo_AddsTwiceTheLightOfTheFactorOne_OnTheHdrTarget(bool linear)
    {
        Run(SurfaceFormat.HalfVector4, linear, (scene, renderer) =>
        {
            var packet = Quad(new Color(200, 100, 50, 255), ParticleBlendMode.Additive, Vector3.Zero, 1.5f);
            var once = scene.RenderCentre(renderer, packet);
            packet.ColorScale = new Vector3(2.0f);
            var twice = scene.RenderCentre(renderer, packet);

            var background = new Vector3(scene.Clear.X, scene.Clear.Y, scene.Clear.Z);
            AssertColor(background + 2.0f * (new Vector3(once.X, once.Y, once.Z) - background), twice, $"linear {linear}");
            Assert.True(twice.X > 1.0f, $"above 1 on the HDR target: {twice}");
        });
    }

    /// <summary>
    /// ADR-0397: on an 8-bit target a channel above 1 is clamped to 1. Without decoding, a channel of factor 1 keeps its byte; in
    /// the linear pipeline the intensity k is the same for the three channels, so the others are k × decode(c / k).
    /// </summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnHdrFactor_OnAnEightBitTarget_IsClampedChannelByChannel(bool linear)
    {
        Run(SurfaceFormat.Color, linear, (scene, renderer) =>
        {
            scene.Clear = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
            var packet = Quad(new Color(200, 100, 100, 255), ParticleBlendMode.Additive, Vector3.Zero, 1.5f);
            var once = scene.RenderCentre(renderer, packet);
            packet.ColorScale = new Vector3(2.0f, 1.0f, 1.0f);
            var clamped = scene.RenderCentre(renderer, packet);

            Assert.True(once.X < 1.0f, $"below 1 with the factor 1: {once}");
            Assert.Equal(1.0f, clamped.X);
            if (!linear)
            {
                // Without decoding, k × c / k is c: a channel of factor 1 keeps its byte.
                Assert.Equal(once.Y, clamped.Y);
                Assert.Equal(once.Z, clamped.Z);
            }

            // The other channels follow the law: k × decode(colour × factor / k), with k = 2.
            var expected = 2.0f * Decode(new Vector3(200.0f, 50.0f, 50.0f) / 255.0f, linear);
            Assert.InRange(clamped.Y, expected.Y - 1.0f / 255.0f, expected.Y + 1.0f / 255.0f);
            Assert.InRange(clamped.Z, expected.Z - 1.0f / 255.0f, expected.Z + 1.0f / 255.0f);
        });
    }

    /// <summary>ADR-0397: the factor scales the colour before the blending, the same for the three blend modes of particles.</summary>
    [GpuFact]
    public void TheBlendModes_CombineAnHdrParticleWithTheTarget()
    {
        Run(SurfaceFormat.HalfVector4, linear: false, (scene, renderer) =>
        {
            var colour = new Color(128, 64, 0, 128);
            var source = colour.ToVector4();
            var rgb = new Vector3(source.X, source.Y, source.Z);
            var target = new Vector3(scene.Clear.X, scene.Clear.Y, scene.Clear.Z);

            Vector4 Draw(ParticleBlendMode mode)
            {
                var packet = Quad(colour, mode, Vector3.Zero, 1.5f);
                packet.ColorScale = new Vector3(2.0f);
                return scene.RenderCentre(renderer, packet);
            }

            // BlendState.AlphaBlend: source × 1 + target × (1 − alpha).
            AssertColor(2.0f * rgb + target * (1.0f - source.W), Draw(ParticleBlendMode.Alpha), "alpha");
            // BlendState.Additive: source × alpha + target.
            AssertColor(target + 2.0f * rgb * source.W, Draw(ParticleBlendMode.Additive), "additive");
            // Multiply: source × target.
            AssertColor(target * 2.0f * rgb, Draw(ParticleBlendMode.Multiply), "multiply");
        });
    }

    /// <summary>
    /// ADR-0438: the subtractive blend takes the colour times the alpha away from the target, the same for a quad and for a mesh,
    /// with the HDR intensity, and leaves the alpha of the target.
    /// </summary>
    [GpuTheory]
    [InlineData(false, 255, 1.0f)]
    [InlineData(true, 255, 1.0f)]
    [InlineData(false, 128, 1.0f)]
    [InlineData(true, 128, 1.0f)]
    [InlineData(false, 0, 1.0f)]
    [InlineData(true, 128, 2.0f)]
    public void TheSubtractiveBlend_TakesTheLightAwayFromTheTarget_AsAQuadAndAsAMesh(bool linear, int alpha, float factor)
    {
        Run(SurfaceFormat.HalfVector4, linear, (scene, renderer) =>
        {
            scene.Clear = new Vector4(2.0f, 2.0f, 2.0f, 0.75f);
            var model = CreateModel();
            var assets = new AssetContentManager();
            assets.Initialize(scene.Device);
            ConfigureCatalog(assets, model);
            ParticleEffectAsset asset = CreateMeshAsset();
            asset.Emitters[0].FindModule<DrawModule>().BlendMode = ParticleBlendMode.Subtractive;
            using var resources = new ParticleMeshResources(asset.Emitters[0], assets);
            var colour = new Color(64, 128, 0, alpha);
            try
            {
                var quad = Quad(colour, ParticleBlendMode.Subtractive, Vector3.Zero, 1.5f);
                quad.ColorScale = new Vector3(factor);
                var mesh = new ParticleRenderPacket
                {
                    RenderMode = ParticleRenderMode.Mesh, MeshResources = resources, MeshOrientation = Quaternion.Identity,
                    Color = colour, Alpha = alpha / 255f, Size = Vector2.One, ColorScale = new Vector3(factor),
                    BlendMode = ParticleBlendMode.Subtractive,
                };

                Vector3 light = factor * Decode(new Vector3(64f, 128f, 0f) / 255f, linear);
                Vector3 expected = new Vector3(2.0f) - light * (alpha / 255f);
                foreach (var (packet, label) in new[] { (quad, "quad"), (mesh, "mesh") })
                {
                    var actual = scene.RenderCentre(renderer, packet);
                    AssertColor(expected, actual, $"{label}, linear {linear}, alpha {alpha}, factor {factor}");
                    Assert.Equal(0.75f, actual.W);
                }
            }
            finally
            {
                model.Meshes[0].VertexBuffer?.Dispose();
                model.Meshes[0].IndexBuffer?.Dispose();
            }
        });
    }

    /// <summary>ADR-0438: an 8-bit target clamps the subtraction at 0; a floating-point one goes below, as for the models.</summary>
    [GpuTheory]
    [InlineData(SurfaceFormat.Color, 0.0f)]
    [InlineData(SurfaceFormat.HalfVector4, -0.5f)]
    public void TheSubtractiveBlend_IsClampedAtZeroOnAnEightBitTargetOnly(SurfaceFormat format, float expected)
    {
        Run(format, linear: false, (scene, renderer) =>
        {
            var actual = scene.RenderCentre(renderer, Quad(Color.White, ParticleBlendMode.Subtractive, Vector3.Zero, 1.5f));
            Assert.InRange(actual.X, expected - Tolerance, expected + Tolerance);
        });
    }

    /// <summary>ADR-0409: an explicit quad follows the HDR factor of its packet and gives the pixels of a billboard of the same corners.</summary>
    [GpuTheory]
    [InlineData(false, 1.0f)]
    [InlineData(true, 1.0f)]
    [InlineData(false, 2.0f)]
    [InlineData(true, 2.0f)]
    public void AnExplicitQuad_WithAnHdrFactor_GivesThePixelsOfABillboard(bool linear, float factor)
    {
        Run(SurfaceFormat.HalfVector4, linear, (scene, renderer) =>
        {
            ParticleRenderPacket billboard = Quad(new Color(200, 100, 50, 200), ParticleBlendMode.Additive, new Vector3(0.1f, 0f, 0.2f), 1.1f);
            billboard.ColorScale = new Vector3(factor, factor * 0.5f, 1f);
            ulong[] expected = scene.RenderAll(renderer, [billboard]);

            ulong[] actual = scene.RenderAll(renderer, [Explicit(renderer, scene, billboard)]);

            Assert.Equal(expected, actual);
            Assert.Contains(actual, value => value != scene.ClearBits);
        });
    }

    /// <summary>
    /// ADR-0409: one packet draws several consecutive quads, in its place among the billboards; the quads it does not own stay
    /// apart, and the buffers grow for a packet that was not reserved.
    /// </summary>
    [GpuFact]
    public void APacketOfSeveralExplicitQuads_DrawsThemAllInItsPlace()
    {
        Run(SurfaceFormat.Color, linear: false, (scene, renderer) =>
        {
            const int Quads = 3000;
            ParticleRenderPacket Behind(Color color) => Quad(color, ParticleBlendMode.Alpha, Vector3.Zero, 2f) with { SortMode = ParticleSortMode.Distance, DistanceToCameraSquared = 9f };
            ParticleRenderPacket front = Quad(Color.Blue, ParticleBlendMode.Alpha, new Vector3(0.75f, 0f, 0f), 0.5f) with { SortMode = ParticleSortMode.Distance, DistanceToCameraSquared = 1f };

            // The ribbon covers the left half: every quad is the same but the last one, at the top.
            Span<VertexPositionColorTexture> vertices = renderer.ExplicitQuads.Add(Quads, out int first);
            for (int quad = 0; quad < Quads; quad++)
            {
                WriteQuad(vertices.Slice(quad * 4, 4), quad == Quads - 1 ? new Vector3(-0.5f, 0f, -0.5f) : new Vector3(-0.5f, 0f, 0.5f), 0.5f, Color.Lime);
            }

            ParticleRenderPacket ribbon = Quad(Color.White, ParticleBlendMode.Alpha, Vector3.Zero, 1f) with { SortMode = ParticleSortMode.Distance, DistanceToCameraSquared = 4f };
            ribbon.SetExplicitQuads(first, Quads);
            Assert.Equal(Quads, ribbon.QuadCount);
            ParticleRenderPacket other = ribbon;
            WriteQuad(renderer.ExplicitQuads.Add(1, out int otherFirst), new Vector3(0.75f, 0f, 0.75f), 0.25f, Color.Yellow);
            other.SetExplicitQuads(otherFirst, 1);

            renderer.Update(new GameTime());
            Color[] pixels = scene.RenderAll(renderer, [front, other, ribbon, Behind(Color.Red)]).Select(value => new Color((uint)value)).ToArray();

            Color At(float x, float z) => pixels[(int)((z + 1f) * Size / 2) * Size + (int)((x + 1f) * Size / 2)];
            Assert.Equal(Color.Lime, At(-0.5f, 0.5f));
            Assert.Equal(Color.Lime, At(-0.5f, -0.5f));
            Assert.Equal(Color.Blue, At(0.75f, 0f));
            Assert.Equal(Color.Yellow, At(0.75f, 0.75f));
            Assert.Equal(Color.Red, At(0.4f, 0f));
            Assert.Equal(4, renderer.FrameFlushedParticleCount);
            Assert.Equal(0, renderer.ExplicitQuads.Count);

            // The billboards use the fallback texture and the explicit quads white: three runs, red, both ribbons, blue.
            Assert.Equal(3, renderer.FrameDrawCallCount);
        });
    }

    /// <summary>ADR-0409: without a texture, a stretched billboard looks like a billboard and shares its draw; a ribbon is white.</summary>
    [GpuTheory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void AStretchedBillboardWithoutTexture_SharesTheDrawOfTheBillboards(bool stretched, int drawCalls)
    {
        Run(SurfaceFormat.Color, linear: false, (scene, renderer) =>
        {
            ParticleRenderPacket billboard = Quad(Color.White, ParticleBlendMode.Alpha, new Vector3(-0.5f, 0f, 0f), 0.5f);
            ParticleRenderPacket other = Explicit(renderer, scene, Quad(Color.White, ParticleBlendMode.Alpha, new Vector3(0.5f, 0f, 0f), 0.5f)) with { KeepsFallbackTexture = stretched };
            renderer.Update(new GameTime());

            scene.RenderAll(renderer, [billboard, other]);

            Assert.Equal(drawCalls, renderer.FrameDrawCallCount);
        });
    }

    private static ParticleRenderPacket Explicit(ParticleRendererComponent renderer, Scene scene, ParticleRenderPacket packet)
    {
        Matrix view = scene.Frame.View;
        ParticleRendererComponent.WriteBillboardVertices(in packet, new Vector3(view.M11, view.M21, view.M31), new Vector3(view.M12, view.M22, view.M32),
            renderer.ExplicitQuads.Add(1, out int first));
        packet.SetExplicitQuads(first, 1);
        return packet;
    }

    private static void WriteQuad(Span<VertexPositionColorTexture> vertices, Vector3 center, float halfSize, Color color)
    {
        vertices[0] = new VertexPositionColorTexture(center + new Vector3(-halfSize, 0f, -halfSize), color, Vector2.Zero);
        vertices[1] = new VertexPositionColorTexture(center + new Vector3(halfSize, 0f, -halfSize), color, Vector2.UnitX);
        vertices[2] = new VertexPositionColorTexture(center + new Vector3(halfSize, 0f, halfSize), color, Vector2.One);
        vertices[3] = new VertexPositionColorTexture(center + new Vector3(-halfSize, 0f, halfSize), color, Vector2.UnitY);
    }

    /// <summary>The UI draws with the shared instance of the effect and its first technique; only the clone of the particles changes.</summary>
    [GpuFact]
    public void TheUiKeepsTheBaseTechnique_OfTheSharedEffect()
    {
        Run(SurfaceFormat.Color, linear: false, (scene, renderer) =>
        {
            var shared = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TexturedPrimitiveContentName);

            Assert.NotSame(shared, Effect(renderer));
            Assert.Same(shared.Techniques[0], shared.CurrentTechnique);
            Assert.Equal("TexturedPrimitive", shared.CurrentTechnique.Name);
            Assert.NotNull(Effect(renderer).Techniques[ParticleRendererComponent.HdrScaleTechniqueName]);
        });
    }

    /// <summary>An HDR draw gives the device states back and allocates nothing once warm.</summary>
    [GpuFact]
    public void AnHdrDraw_RestoresTheDeviceStates_AndAllocatesNothing()
    {
        Run(SurfaceFormat.HalfVector4, linear: true, (scene, renderer) =>
        {
            var packets = new[]
            {
                Quad(new Color(200, 100, 50, 255), ParticleBlendMode.Additive, Vector3.Zero, 1.5f),
                Quad(new Color(30, 160, 220, 128), ParticleBlendMode.Alpha, new Vector3(0.3f, 0f, 0f), 1.0f),
            };
            packets[0].ColorScale = new Vector3(4.0f, 2.0f, 1.0f);
            packets[1].ColorScale = new Vector3(0.5f, 3.0f, 1.0f);
            var device = scene.Device;
            device.SetRenderTarget(scene.Target);
            device.BlendState = BlendState.NonPremultiplied;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.PointWrap;
            var frame = scene.Frame;
            var gameTime = new GameTime();

            void Draw()
            {
                renderer.Update(gameTime);
                renderer.Submit(packets);
                renderer.Flush(in frame);
            }

            for (int i = 0; i < 30; i++)
            {
                Draw();
            }

            long before = AllocationWindow.Start();
            for (int i = 0; i < 60; i++)
            {
                Draw();
            }

            Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Same(BlendState.NonPremultiplied, device.BlendState);
            Assert.Same(DepthStencilState.None, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);
            device.SetRenderTarget(null);
        });
    }

    private static void Run(SurfaceFormat format, bool linear, Action<Scene, ParticleRendererComponent> body)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousTargets = device.GetRenderTargets();
            using var target = new RenderTarget2D(device, Size, Size, false, format, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var renderer = new ParticleRendererComponent(GpuDeviceHost.Instance.Game);
            try
            {
                renderer.Initialize();
                // A white billboard texture, so a value read is the colour of the particle (the fallback one is a checker).
                var field = typeof(ParticleRendererComponent).GetField("_fallbackTexture", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var white = new Texture2D(device, 1, 1);
                white.SetData(new[] { Color.White });
                ((Texture2D)field.GetValue(renderer)!).Dispose();
                field.SetValue(renderer, white);
                body(new Scene(device, target, linear), renderer);
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static Effect Effect(ParticleRendererComponent renderer)
        => (Effect)typeof(ParticleRendererComponent).GetField("_effect", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;

    private static ParticleRenderPacket Quad(Color color, ParticleBlendMode mode, Vector3 position, float size) => new()
    {
        Position = position, Size = new Vector2(size), Color = color, BlendMode = mode, FlipbookColumns = 1, FlipbookRows = 1,
    };

    private static Vector3 Decode(Vector3 color, bool linear)
        => linear ? new Vector3(MathF.Pow(color.X, 2.2f), MathF.Pow(color.Y, 2.2f), MathF.Pow(color.Z, 2.2f)) : color;

    private static void AssertColor(Vector3 expected, Vector4 actual, string label)
        => Assert.True(
            MathF.Abs(expected.X - actual.X) < Tolerance && MathF.Abs(expected.Y - actual.Y) < Tolerance
            && MathF.Abs(expected.Z - actual.Z) < Tolerance,
            $"{label}: expected {expected}, got {actual}");

    internal static ParticleEffectAsset CreateMeshAsset()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Hdr mesh", MaxParticles = 1, Looping = false };
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = ModelId;
        asset.Emitters.Add(emitter);
        return asset;
    }

    /// <summary>A flat white square of side 1 on the ground plane, without vertex colours, texture or light.</summary>
    internal static StaticModel CreateModel()
    {
        var mesh = new StaticModelMesh
        {
            Material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, DiffuseColor = Color.White },
        };
        mesh.SetData(
        [
            new VertexPositionNormalTexture(new Vector3(-0.5f, 0f, -0.5f), Vector3.Up, Vector2.Zero),
            new VertexPositionNormalTexture(new Vector3(0.5f, 0f, -0.5f), Vector3.Up, Vector2.UnitX),
            new VertexPositionNormalTexture(new Vector3(0.5f, 0f, 0.5f), Vector3.Up, Vector2.One),
            new VertexPositionNormalTexture(new Vector3(-0.5f, 0f, 0.5f), Vector3.Up, Vector2.UnitY),
        ], [0, 1, 2, 0, 2, 3]);
        var model = new StaticModel { RootNode = new StaticModelNode() };
        model.RootNode.Children.Add(new StaticModelNode { MeshIndex = 0 });
        model.Meshes.Add(mesh);
        return model;
    }

    internal static void ConfigureCatalog(AssetContentManager assets, StaticModel model)
    {
        var info = new AssetInfo(ModelId) { Name = "Hdr square", FileName = "square.staticModel" };
        assets.RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => id == ModelId ? info : null);
        assets.RegisterAssetLoader(typeof(StaticModel), new ModelLoader(model));
    }

    private sealed class ModelLoader(StaticModel model) : IAssetLoader
    {
        public bool IsFileSupported(string fileName) => true;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => model;
    }

    private sealed class Scene
    {
        public Scene(GraphicsDevice device, RenderTarget2D target, bool linear)
        {
            Device = device;
            Target = target;
            var eye = new Vector3(0f, 3f, 0f);
            var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Forward),
                Matrix.CreateOrthographic(2f, 2f, 0.1f, 10f), eye, new Rectangle(0, 0, Size, Size));
            Frame = frame with { Environment = frame.Environment with { LinearColorActive = linear } };
        }

        public GraphicsDevice Device { get; }

        public RenderTarget2D Target { get; }

        public RenderFrame Frame { get; }

        public Vector4 Clear { get; set; } = new(0.5f, 0.5f, 0.5f, 1.0f);

        /// <summary>The raw bits of a pixel of the clear colour, as <see cref="RenderAll"/> returns them.</summary>
        public ulong ClearBits => Target.Format == SurfaceFormat.Color
            ? new Color(Clear).PackedValue
            : new HalfVector4(Clear).PackedValue;

        /// <summary>Draws the packets over the clear colour and returns the raw bits of every pixel.</summary>
        public ulong[] RenderAll(ParticleRendererComponent renderer, IReadOnlyList<ParticleRenderPacket> packets)
        {
            Begin();
            var frame = Frame;
            renderer.Submit(packets);
            renderer.Flush(in frame);
            Device.SetRenderTarget(null);
            if (Target.Format == SurfaceFormat.Color)
            {
                var bytes = new Color[Size * Size];
                Target.GetData(bytes);
                return bytes.Select(pixel => (ulong)pixel.PackedValue).ToArray();
            }

            var halves = new HalfVector4[Size * Size];
            Target.GetData(halves);
            return halves.Select(pixel => pixel.PackedValue).ToArray();
        }

        public Vector4 RenderCentre(ParticleRendererComponent renderer, in ParticleRenderPacket packet)
        {
            Begin();
            var frame = Frame;
            renderer.Submit(in packet);
            renderer.Flush(in frame);
            Device.SetRenderTarget(null);
            int centre = (Size / 2) * Size + Size / 2;
            if (Target.Format == SurfaceFormat.Color)
            {
                var bytes = new Color[Size * Size];
                Target.GetData(bytes);
                return bytes[centre].ToVector4();
            }

            var halves = new HalfVector4[Size * Size];
            Target.GetData(halves);
            return halves[centre].ToVector4();
        }

        private void Begin()
        {
            Device.SetRenderTarget(Target);
            Device.Viewport = new Viewport(0, 0, Size, Size);
            Device.BlendState = BlendState.Opaque;
            Device.DepthStencilState = DepthStencilState.Default;
            Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Clear, 1.0f, 0);
        }
    }
}
