using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(GpuDeviceCollection.Name)]
public sealed class BackgroundMeshGpuTests
{
    [GpuFact]
    public void TheFartherForegroundWinsWithEitherFamilyInTheBackgroundAndEitherRendererOrder()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();

            foreach (bool linear in new[] { false, true })
            foreach (bool reverse in new[] { false, true })
            foreach (bool staticIsBackground in new[] { false, true })
            {
                var frame = scene.Frame(linear);
                scene.Begin();
                if (!staticIsBackground)
                {
                    scene.SubmitStatic(10f, MeshRenderLayer.Default);
                }
                else
                {
                    scene.SubmitSkinned(10f, MeshRenderLayer.Default);
                }
                scene.Flush(in frame, reverse);
                var foreground = scene.Pixel();
                Assert.NotEqual(SkinnedGpuScene.BackgroundBytes, foreground);

                scene.Begin();
                if (staticIsBackground)
                {
                    scene.SubmitStatic(5f, MeshRenderLayer.Background);
                    scene.SubmitSkinned(10f, MeshRenderLayer.Default);
                }
                else
                {
                    scene.SubmitStatic(10f, MeshRenderLayer.Default);
                    scene.SubmitSkinned(5f, MeshRenderLayer.Background);
                }
                scene.Flush(in frame, reverse);
                Assert.Equal(foreground, scene.Pixel());

                scene.Begin();
                scene.Flush(in frame, !reverse);
                Assert.Equal(SkinnedGpuScene.BackgroundBytes, scene.Pixel());
            }
        });
    }

    [GpuFact]
    public void SkinnedBackgroundSubmissionsAllocateNothingAfterDirectAndSharedFlushes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const int batchSize = 64;
            const int measuredBatches = 16;
            using var scene = new Scene();
            var frame = scene.Frame(false);
            scene.Begin();
            scene.SubmitSkinned(8f, MeshRenderLayer.Background);
            scene.FlushSkinned(in frame);
            var skinned = scene.Pixel();
            Assert.NotEqual(SkinnedGpuScene.BackgroundBytes, skinned);
            Assert.NotEqual(Color.Lime, skinned);

            for (int batch = 0; batch < 4; batch++)
            {
                scene.Begin();
                SubmitBatch(batch);
                FlushBatch(batch);
            }

            long bytes = 0;
            for (int batch = 0; batch < measuredBatches; batch++)
            {
                scene.Begin();
                long before = AllocationWindow.Start();
                SubmitBatch(batch);
                bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                FlushBatch(batch);
            }

            Assert.True(bytes == 0, $"Background draws allocated {bytes} bytes in {batchSize * measuredBatches} submissions.");

            void SubmitBatch(int batch)
            {
                for (int i = 0; i < batchSize; i++)
                {
                    scene.SubmitSkinned(8f, MeshRenderLayer.Background, priority: batch, positionX: i * 0.01f);
                }
            }

            void FlushBatch(int batch)
            {
                if (batch % 2 == 0)
                {
                    scene.FlushSkinned(in frame);
                }
                else
                {
                    scene.SubmitStatic(5f, MeshRenderLayer.Background, priority: batch - 1);
                    scene.Flush(in frame, reverse: false);
                }
                Assert.Equal(skinned, scene.Pixel());
            }
        });
    }

    [GpuFact]
    public void IncompatibleViewsAreRejectedBeforeDrawingAndDoNotLeakIntoTheNextView()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var noDepth = new RenderTarget2D(scene.Device, 32, 32, false, SurfaceFormat.Color, DepthFormat.None);
            var frame = scene.Frame(false);

            scene.Begin();
            scene.View.ClearDepthBuffer = false;
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.SubmitSkinned(10f, MeshRenderLayer.Default);
            Assert.Throws<InvalidOperationException>(() => scene.Flush(in frame, false));
            Assert.Equal(SkinnedGpuScene.BackgroundBytes, scene.Pixel());

            scene.View.ClearDepthBuffer = true;
            scene.Device.SetRenderTarget(noDepth);
            scene.Device.Clear(Color.Black);
            scene.SubmitSkinned(5f, MeshRenderLayer.Background);
            Assert.Throws<InvalidOperationException>(() => scene.Flush(in frame, true));

            scene.Begin();
            scene.Flush(in frame, true);
            Assert.Equal(SkinnedGpuScene.BackgroundBytes, scene.Pixel());
        });
    }

    [GpuFact]
    public void ABackgroundDrawFailureRestoresStateAndLeavesNoDepthOrCommandsForTheNextView()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var badMesh = CreateQuad(scene.Device, new FailingMaterial());
            using var vertices = badMesh.VertexBuffer;
            using var indices = badMesh.IndexBuffer;
            var frame = scene.Frame(false);
            scene.Begin();
            var device = scene.Device;
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            var rasterizer = device.RasterizerState;
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.SubmitStatic(5f, MeshRenderLayer.Background, badMesh);
            scene.SubmitStatic(4f, MeshRenderLayer.Default, badMesh);
            var error = Assert.Throws<InvalidOperationException>(() => scene.Flush(in frame, reverse: false));
            Assert.Equal("Material bind failed.", error.Message);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(rasterizer, device.RasterizerState);
            Assert.Equal(Color.Lime, scene.BoundPixel(16, 16));

            scene.SubmitSkinned(10f, MeshRenderLayer.Default);
            scene.Flush(in frame, reverse: true);
            Assert.True(scene.Pixel().R > 0);
        });
    }

    [GpuFact]
    public void OneOpaqueDrawOccludesItselfRegardlessOfIndexOrder()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var material = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                AmbientColor = Vector3.One,
                DepthStencilState = DepthStencilState.None,
            };
            foreach (bool nearFirst in new[] { false, true })
            {
                var mesh = new StaticModelMesh { Name = "Overlapping quads", Material = material };
                uint[] near = [0, 1, 2, 0, 2, 3];
                uint[] far = [4, 5, 6, 4, 6, 7];
                mesh.SetData([.. QuadVertices(-3), .. QuadVertices(-6)], nearFirst ? [.. near, .. far] : [.. far, .. near]);
                mesh.SetColors([Color.Red, Color.Red, Color.Red, Color.Red, Color.Blue, Color.Blue, Color.Blue, Color.Blue]);
                mesh.Initialize(scene.Device);
                using var vertices = mesh.VertexBuffer;
                using var indices = mesh.IndexBuffer;
                var frame = scene.Frame(false);

                scene.Begin();
                scene.SubmitStatic(0f, MeshRenderLayer.Default, mesh);
                scene.FlushStatic(in frame);
                var withoutDepth = scene.Pixel();
                Assert.Equal(nearFirst, withoutDepth.B > withoutDepth.R);

                scene.Begin();
                scene.SubmitStatic(0f, MeshRenderLayer.Background, mesh);
                scene.FlushStatic(in frame);
                var withDepth = scene.Pixel();
                Assert.True(withDepth.R > withDepth.B, $"The nearest part must win in one draw: {withDepth}.");
                Assert.Equal(1, scene.View.RenderStats.OpaqueItems);
            }
        });
    }

    [GpuFact]
    public void TheCutoutShowsTheSkyAndDoesNotOccludeTheOtherBackgroundFamily()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var sky = new TextureCube(scene.Device, 1, false, SurfaceFormat.Color);
            foreach (var face in Enum.GetValues<CubeMapFace>())
            {
                sky.SetData(face, new[] { Color.Blue });
            }
            using var mask = new Texture2D(scene.Device, 2, 1);
            mask.SetData(new[] { Color.White, Color.Transparent });
            var quad = CreateQuad(scene.Device, new UnlitTextureMaterial
            {
                Tint = Color.Lime, BasColor = mask, Queue = RenderQueue.AlphaTest, AlphaCutoff = 0.5f,
                RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp,
            });
            using var vertices = quad.VertexBuffer;
            using var indices = quad.IndexBuffer;
            var frame = scene.Frame(false) with
            {
                Environment = new ResolvedEnvironmentSettings { BackgroundMode = EnvironmentBackgroundMode.Environment, BackgroundCubemap = sky },
            };

            scene.Begin();
            scene.SubmitStatic(5f, MeshRenderLayer.Background, quad);
            scene.SubmitSkinned(8f, MeshRenderLayer.Background);
            scene.Flush(in frame, reverse: true);
            Assert.Equal(Color.Lime, scene.Pixel(10));
            Assert.True(scene.Pixel(21).R > 0);
            Assert.Equal(Color.Blue, scene.Pixel(30));

            foreach (float distance in new[] { 0.25f, 150f })
            {
                scene.Begin();
                scene.SubmitStatic(distance, MeshRenderLayer.Background);
                scene.Flush(in frame, reverse: false);
                Assert.Equal(Color.Blue, scene.Pixel());
            }
        });
    }

    [GpuFact]
    public void BackgroundBlendingReadsTheGroupsOpaqueDepthWithoutWritingIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var translucent = CreateQuad(scene.Device, new UnlitTextureMaterial
            {
                Tint = Color.Red, Alpha = 0.5f, Queue = RenderQueue.Transparent, BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.None, RasterizerState = RasterizerState.CullNone,
            });
            using var vertices = translucent.VertexBuffer;
            using var indices = translucent.IndexBuffer;
            var frame = scene.Frame(false);

            scene.Begin();
            scene.SubmitStatic(8f, MeshRenderLayer.Background, translucent);
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.FlushStatic(in frame);
            Assert.Equal(Color.Lime, scene.Pixel());

            scene.Begin();
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.SubmitStatic(3f, MeshRenderLayer.Background, translucent);
            scene.FlushStatic(in frame);
            var blended = scene.Pixel();
            Assert.InRange(blended.R, 127, 128);
            Assert.InRange(blended.G, 127, 128);
            Assert.Equal(0, blended.B);

            var overlapping = new StaticModelMesh { Name = "Overlapping translucent quads", Material = translucent.Material };
            overlapping.SetData([.. QuadVertices(-3), .. QuadVertices(-4)], [0u, 1u, 2u, 0u, 2u, 3u, 4u, 5u, 6u, 4u, 6u, 7u]);
            overlapping.Initialize(scene.Device);
            using var overlappingVertices = overlapping.VertexBuffer;
            using var overlappingIndices = overlapping.IndexBuffer;
            scene.Begin();
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.SubmitStatic(0f, MeshRenderLayer.Background, overlapping);
            scene.FlushStatic(in frame);
            blended = scene.Pixel();
            Assert.InRange(blended.R, 190, 192);
            Assert.InRange(blended.G, 63, 65);
        });
    }

    /// <summary>ADR-0415: an effect mesh of the background fades over what is behind it, by priority, and stays behind the actors.</summary>
    [GpuFact]
    public void AnEffectMeshOfTheBackground_FadesOverTheBackdropBehindEveryActor()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var red = CreateQuad(scene.Device, new UnlitTextureMaterial { Tint = Color.Red, RasterizerState = RasterizerState.CullNone });
            using var vertices = red.VertexBuffer;
            using var indices = red.IndexBuffer;
            var sky = new StaticModelEffectDraw();
            var tunnel = new StaticModelEffectDraw { Opacity = 0.5f };
            var frame = scene.Frame(false);

            // The tunnel is farther than the sky and still in front of it, by its priority.
            scene.Begin();
            scene.SubmitStatic(8f, MeshRenderLayer.Background, red, priority: 1, effect: tunnel);
            scene.SubmitStatic(5f, MeshRenderLayer.Background, effect: sky);
            scene.FlushStatic(in frame);
            var faded = scene.Pixel();
            Assert.InRange(faded.R, 127, 128);
            Assert.InRange(faded.G, 127, 128);

            // At opacity 0 what is behind it is unchanged.
            tunnel.Opacity = 0f;
            scene.Begin();
            scene.SubmitStatic(8f, MeshRenderLayer.Background, red, priority: 1, effect: tunnel);
            scene.SubmitStatic(5f, MeshRenderLayer.Background, effect: sky);
            scene.FlushStatic(in frame);
            Assert.Equal(Color.Lime, scene.Pixel());

            // An actor behind both in depth is drawn over them.
            tunnel.Opacity = 1f;
            scene.Begin();
            scene.SubmitStatic(3f, MeshRenderLayer.Background, red, priority: 1, effect: tunnel);
            scene.SubmitStatic(10f, MeshRenderLayer.Default);
            scene.FlushStatic(in frame);
            Assert.Equal(Color.Lime, scene.Pixel());
        });
    }

    [GpuFact]
    public void BackgroundPriorityWinsAcrossFamiliesAndOpposingCameras()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();

            foreach (bool opposingCamera in new[] { false, true })
            {
                var frame = scene.Frame(false);
                if (opposingCamera)
                {
                    var position = new Vector3(0, 0, -13);
                    var view = Matrix.CreateLookAt(position, Vector3.Zero, Vector3.Up);
                    frame = frame with { View = view, ViewProjection = view * frame.Projection, CameraPosition = position };
                }

                scene.Begin();
                scene.SubmitSkinned(8f, MeshRenderLayer.Background);
                scene.Flush(in frame, reverse: false);
                var skinned = scene.Pixel();
                Assert.NotEqual(SkinnedGpuScene.BackgroundBytes, skinned);
                Assert.NotEqual(Color.Lime, skinned);

                foreach (bool reverse in new[] { false, true })
                {
                    scene.Begin();
                    scene.SubmitSkinned(8f, MeshRenderLayer.Background, priority: int.MaxValue);
                    scene.SubmitStatic(5f, MeshRenderLayer.Background, priority: int.MinValue);
                    scene.Flush(in frame, reverse);
                    Assert.Equal(skinned, scene.Pixel());

                    scene.Begin();
                    scene.SubmitSkinned(8f, MeshRenderLayer.Background, priority: int.MinValue);
                    scene.SubmitStatic(5f, MeshRenderLayer.Background, priority: int.MaxValue);
                    scene.Flush(in frame, reverse);
                    Assert.Equal(Color.Lime, scene.Pixel());

                    scene.Begin();
                    scene.SubmitSkinned(8f, MeshRenderLayer.Background);
                    scene.SubmitStatic(5f, MeshRenderLayer.Background);
                    scene.Flush(in frame, reverse);
                    Assert.Equal(opposingCamera ? skinned : Color.Lime, scene.Pixel());
                }
            }
        });
    }

    [GpuFact]
    public void HigherPriorityCutoutRevealsTheLowerGroupThroughItsHoles()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var mask = new Texture2D(scene.Device, 2, 1);
            mask.SetData(new[] { Color.White, Color.Transparent });
            var cutout = CreateQuad(scene.Device, new UnlitTextureMaterial
            {
                Tint = Color.Lime, BasColor = mask, Queue = RenderQueue.AlphaTest, AlphaCutoff = 0.5f,
                RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp,
            });
            using var vertices = cutout.VertexBuffer;
            using var indices = cutout.IndexBuffer;
            var frame = scene.Frame(false);

            scene.Begin();
            scene.SubmitSkinned(5f, MeshRenderLayer.Background);
            scene.Flush(in frame, reverse: false);
            var lower = scene.Pixel(21);
            Assert.NotEqual(SkinnedGpuScene.BackgroundBytes, lower);

            scene.Begin();
            scene.SubmitStatic(8f, MeshRenderLayer.Background, cutout, priority: 1);
            scene.SubmitSkinned(5f, MeshRenderLayer.Background);
            scene.Flush(in frame, reverse: false);
            Assert.Equal(Color.Lime, scene.Pixel(10));
            Assert.Equal(lower, scene.Pixel(21));
        });
    }

    [GpuFact]
    public void BackgroundBlendingComposesOverLowerPriorityColorButNotOverHigherPriorityOpaque()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var translucent = CreateQuad(scene.Device, new UnlitTextureMaterial
            {
                Tint = Color.Red, Alpha = 0.5f, Queue = RenderQueue.Transparent, BlendState = BlendState.NonPremultiplied,
                RasterizerState = RasterizerState.CullNone,
            });
            using var vertices = translucent.VertexBuffer;
            using var indices = translucent.IndexBuffer;
            var frame = scene.Frame(false);

            scene.Begin();
            scene.SubmitStatic(8f, MeshRenderLayer.Background, translucent, priority: 1);
            scene.SubmitStatic(5f, MeshRenderLayer.Background);
            scene.FlushStatic(in frame);
            var blended = scene.Pixel();
            Assert.InRange(blended.R, 127, 128);
            Assert.InRange(blended.G, 127, 128);
            Assert.Equal(0, blended.B);

            scene.Begin();
            scene.SubmitStatic(5f, MeshRenderLayer.Background, priority: 1);
            scene.SubmitStatic(3f, MeshRenderLayer.Background, translucent);
            scene.FlushStatic(in frame);
            Assert.Equal(Color.Lime, scene.Pixel());
        });
    }

    [GpuFact]
    public void SharedTargetResetIsBoundedByViewportAndScissorAndPreservesColorAndStencil()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var device = scene.Device;
            using var state = new GraphicsStateGuard(device);
            var firstViewport = new Viewport(6, 4, 20, 24);
            var scissor = new Rectangle(0, 9, 19, 12);
            using var clipped = new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true };
            using var stencilAtDepth = new DepthStencilState
            {
                DepthBufferWriteEnable = false, StencilEnable = true, StencilFunction = CompareFunction.Equal, ReferenceStencil = 7,
            };
            using var stencilOnly = new DepthStencilState
            {
                DepthBufferEnable = false, StencilEnable = true, StencilFunction = CompareFunction.Equal, ReferenceStencil = 7,
            };
            using var probe = new BasicEffect(device) { VertexColorEnabled = true };
            var frame = scene.Frame(false);
            scene.Begin();
            device.Clear(ClearOptions.Target | ClearOptions.Stencil, Color.Purple, 1f, 7);
            device.RasterizerState = RasterizerState.CullNone;
            DrawProbe(Color.Purple, DepthStencilState.Default, 0.2f);
            device.Viewport = firstViewport;
            device.ScissorRectangle = scissor;
            device.RasterizerState = clipped;
            try
            {
                scene.SubmitStatic(5f, MeshRenderLayer.Background);
                scene.Flush(in frame, reverse: false);
                Assert.Equal(firstViewport, device.Viewport);
                Assert.Equal(scissor, device.ScissorRectangle);
                Assert.Same(clipped, device.RasterizerState);
                Assert.Equal(Color.Lime, scene.BoundPixel(15, 15));
                Assert.Equal(Color.Purple, scene.BoundPixel(22, 15));
                Assert.Equal(Color.Purple, scene.BoundPixel(3, 15));

                // A second view on the same target keeps the old depth intact, without invoking the initial clear.
                device.Viewport = new Viewport(0, 0, 6, 32);
                device.RasterizerState = RasterizerState.CullNone;
                var secondView = new RenderView(new World(), null, scene.View.Surface) { ClearDepthBuffer = false };
                scene.SubmitStatic(5f, MeshRenderLayer.Default);
                scene.Flush(in frame, reverse: true, secondView);
                Assert.Equal(Color.Purple, scene.BoundPixel(3, 15));
                Assert.Equal(Color.Purple, scene.BoundPixel(22, 15));

                device.Viewport = new Viewport(0, 0, 32, 32);
                DrawProbe(Color.Blue, stencilAtDepth);
                Assert.Equal(Color.Blue, scene.BoundPixel(15, 15));
                Assert.Equal(Color.Purple, scene.BoundPixel(22, 15));
                Assert.Equal(Color.Purple, scene.BoundPixel(3, 15));

                DrawProbe(Color.Yellow, stencilOnly);
                Assert.Equal(Color.Yellow, scene.BoundPixel(15, 15));
                Assert.Equal(Color.Yellow, scene.BoundPixel(22, 15));
                Assert.Equal(Color.Yellow, scene.BoundPixel(3, 15));
            }
            finally
            {
                device.SetVertexBuffer(null);
                device.Indices = null;
                device.DepthStencilState = DepthStencilState.Default;
                device.RasterizerState = RasterizerState.CullNone;
            }

            void DrawProbe(Color color, DepthStencilState state, float z = 0.8f)
            {
                probe.CurrentTechnique.Passes[0].Apply();
                device.DepthStencilState = state;
                device.BlendState = BlendState.Opaque;
                device.DrawUserPrimitives(PrimitiveType.TriangleList, new VertexPositionColor[]
                {
                    new(new Vector3(-1, -1, z), color),
                    new(new Vector3(3, -1, z), color),
                    new(new Vector3(-1, 3, z), color),
                }, 0, 1);
            }
        });
    }

    [GpuFact]
    public void ABufferedHdrViewCompositesTheBackgroundBeforeTonemapping()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var pool = new RenderTargetPool(scene.Device);
            using var sprites = new SpriteBatch(scene.Device);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            using var pipeline = new RenderPipeline(scene.Device, scene.Renderers(reverse: true), sprites);
            try
            {
                pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                var camera = new PerspectiveCameraComponent { FarPlane = 100f, NearPlane = 0.5f };
                camera.SetPositionAndTarget(Vector3.Zero, -Vector3.UnitZ);
                camera.OnScreenResized(SkinnedGpuScene.Size, SkinnedGpuScene.Size);
                scene.View.Camera = camera;
                scene.View.World.EnvironmentSettings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
                scene.View.World.EnvironmentSettings.MarkDirty();
                scene.Begin();
                scene.Device.SetRenderTarget(null);
                pipeline.BeforeViewRender = _ => scene.SubmitStatic(10f, MeshRenderLayer.Default);
                pipeline.Render([scene.View]);
                var foreground = scene.Pixel();
                Assert.True(foreground.G > foreground.R && foreground.G > foreground.B,
                    $"The foreground reference must be green: {foreground}.");
                Assert.True(pipeline.HdrTargetCreationCount > 0);

                pipeline.BeforeViewRender = _ =>
                {
                    scene.SubmitSkinned(5f, MeshRenderLayer.Background);
                    scene.SubmitStatic(10f, MeshRenderLayer.Default);
                };
                pipeline.Render([scene.View]);
                Assert.Equal(foreground, scene.Pixel());
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    [GpuFact]
    public void EffectsAndDepthTestedParticlesSeeTheActorButNotTheBackdrop()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var particles = new ParticleRendererComponent(GpuDeviceHost.Instance.Game);
            particles.Initialize();
            var disk = CreateDisk(scene.Device);
            using var vertices = disk.VertexBuffer;
            using var indices = disk.IndexBuffer;
            var frame = scene.Frame(false);

            foreach (var mode in new[] { RiggedMaterialBlendMode.Additive, RiggedMaterialBlendMode.Subtractive, (RiggedMaterialBlendMode?)null })
            {
                var effect = mode is { } blend ? new StaticModelEffectDraw
                {
                    BlendMode = blend, ColorMultiplier = new Vector3(0f, 0.4f, 0.4f),
                } : null;

                var clear = Render(MeshRenderLayer.Background, false, 5.01f, draw: false);
                var throughBackground = Render(MeshRenderLayer.Background, false, 5.01f);
                Assert.Equal(clear, Render(MeshRenderLayer.Default, false, 5.01f));
                Assert.True(mode == RiggedMaterialBlendMode.Subtractive ? throughBackground.G < clear.G : throughBackground.B > clear.B);
                Assert.Equal(throughBackground, Render(MeshRenderLayer.Background, false, 5f));
                Assert.Equal(throughBackground, Render(MeshRenderLayer.Background, false, 4.99f));

                var actor = Render(MeshRenderLayer.Background, true, 12f, draw: false);
                Assert.Equal(actor, Render(MeshRenderLayer.Background, true, 12f));
                Assert.NotEqual(actor, Render(MeshRenderLayer.Background, true, 8f));

                Color Render(MeshRenderLayer layer, bool withActor, float distance, bool draw = true)
                {
                    scene.Begin();
                    scene.SubmitStatic(5f, layer);
                    if (withActor)
                    {
                        scene.SubmitSkinned(10f, MeshRenderLayer.Default);
                    }
                    if (draw && effect is not null)
                    {
                        scene.SubmitStatic(distance, MeshRenderLayer.Default, disk, effect: effect);
                    }
                    if (draw && mode is null)
                    {
                        particles.Submit(new ParticleRenderPacket
                        {
                            Position = new Vector3(0, 0, -distance), Size = new Vector2(6f), Color = Color.Blue,
                            DepthTest = true, BlendMode = ParticleBlendMode.Additive,
                        });
                    }
                    scene.Flush(in frame, reverse: false, extra: particles);
                    return scene.Pixel();
                }
            }
        });
    }

    [GpuFact]
    public void BlendedBackgroundNeverUsesTheExplicitOrImplicitNearestLayerDepthPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var near = SkinnedGpuScene.Quad(scene.Device, 3f);
            using var vertices = near.VertexBuffer;
            using var indices = near.IndexBuffer;
            for (int i = 0; i < near.Vertices.Length; i++)
            {
                near.Vertices[i].Position.Z += 2f;
            }
            near.VertexBuffer.SetData(near.Vertices);
            near.Centroid = new Vector3(0, 0, 2);
            var model = new RiggedModel { Meshes = [scene.SkinnedQuad, near] };
            var frame = scene.Frame(false);

            foreach (bool implicitFade in new[] { false, true })
            {
                var explicitLayer = implicitFade ? SkinnedBlendLayering.AllLayers : SkinnedBlendLayering.NearestLayer;
                var background = Render(MeshRenderLayer.Background, explicitLayer, implicitFade);
                Assert.Equal(Render(MeshRenderLayer.Background, SkinnedBlendLayering.AllLayers, false), background);
                Assert.Equal(Render(MeshRenderLayer.Default, SkinnedBlendLayering.AllLayers, false), background);
                Assert.NotEqual(Render(MeshRenderLayer.Default, explicitLayer, implicitFade), background);

                Color Render(MeshRenderLayer layer, SkinnedBlendLayering layering, bool fade)
                {
                    scene.Begin();
                    scene.SubmitSkinned(8f, layer, model: model, opacity: 0.5f, blendMode: RiggedMaterialBlendMode.Alpha,
                        layering: layering, implicitFade: fade);
                    scene.Flush(in frame, reverse: true);
                    return scene.Pixel();
                }
            }
        });
    }

    [GpuFact]
    public void NeitherBackgroundFamilyChangesTheAtlasOrSamplesItsPreviousContents()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var pool = new RenderTargetPool(scene.Device);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            var material = new BindingProbeMaterial { RasterizerState = RasterizerState.CullNone };
            var quad = CreateQuad(scene.Device, material);
            using var vertices = quad.VertexBuffer;
            using var indices = quad.IndexBuffer;
            var frame = scene.Frame(false) with { Shadows = new ShadowSettings { Enabled = true, Resolution = 128 } };
            frame.Lighting.AddDirectionalLight(new Framework.Rendering.DirectionalLight(-Vector3.UnitZ, Vector3.One, Vector3.Zero, castShadows: true));
            scene.LinkSkinnedShadowCasters();
            try
            {
                foreach (bool reverse in new[] { false, true })
                {
                    var baseline = RenderAtlas(null, null, reverse);
                    Assert.Contains(baseline, d => d < 0.99f);
                    var bothBackground = RenderAtlas(MeshRenderLayer.Background, MeshRenderLayer.Background, reverse);
                    Assert.Equal(baseline, bothBackground);
                    Assert.False(baseline.AsSpan().SequenceEqual(RenderAtlas(MeshRenderLayer.Default, MeshRenderLayer.Background, reverse)));
                    Assert.False(baseline.AsSpan().SequenceEqual(RenderAtlas(MeshRenderLayer.Background, MeshRenderLayer.Default, reverse)));
                }

                RenderAtlas(MeshRenderLayer.Default, null, reverse: false);
                var previousAtlas = scene.ShadowAtlas;
                Assert.NotNull(previousAtlas);
                Assert.Equal(1f, material.Shader.Effect.Parameters[ShaderParameterNames.ReceiveShadows].GetValueSingle());
                Assert.Equal(1f, material.Shader.Effect.Parameters[ShaderParameterNames.ActiveShadowLightCount].GetValueSingle());
                Assert.Same(previousAtlas, material.Shader.Effect.Parameters[ShaderParameterNames.ShadowMapTexture].GetValueTexture2D());
                var overrides = new MaterialPropertyBlock();
                overrides.SetFloat(ShaderParameterNames.ReceiveShadows, 1f);
                overrides.SetFloat(ShaderParameterNames.ActiveShadowLightCount, 1f);
                overrides.SetTexture(ShaderParameterNames.ShadowMapTexture, previousAtlas);
                scene.Begin();
                scene.SubmitStatic(6f, MeshRenderLayer.Background, quad, castShadows: true, overrides: overrides);
                scene.Flush(in frame, reverse: false);
                Assert.Equal(0f, material.Shader.Effect.Parameters[ShaderParameterNames.ReceiveShadows].GetValueSingle());
                Assert.Equal(0f, material.Shader.Effect.Parameters[ShaderParameterNames.ActiveShadowLightCount].GetValueSingle());
                Assert.Null(material.Shader.Effect.Parameters[ShaderParameterNames.ShadowMapTexture].GetValueTexture2D());

                float[] RenderAtlas(MeshRenderLayer? staticLayer, MeshRenderLayer? skinnedLayer, bool reverse)
                {
                    scene.Begin();
                    scene.SubmitSkinned(9f, MeshRenderLayer.Default, positionX: -4f, castShadows: true);
                    if (staticLayer is { } staticValue)
                    {
                        scene.SubmitStatic(6f, staticValue, quad, positionX: 4f, castShadows: true);
                    }
                    if (skinnedLayer is { } skinnedValue)
                    {
                        scene.SubmitSkinned(6f, skinnedValue, positionX: 10f, castShadows: true);
                    }
                    scene.Flush(in frame, reverse);
                    var atlas = scene.ShadowAtlas;
                    Assert.NotNull(atlas);
                    Assert.Equal(SurfaceFormat.Single, atlas.Format);
                    var data = new float[atlas.Width * atlas.Height];
                    atlas.GetData(data);
                    return data;
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    [GpuFact]
    public void HdrSsaoLeavesTheBackdropAndAdjacentActorOpenButStillDarkensNormalContact()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var pool = new RenderTargetPool(scene.Device);
            using var sprites = new SpriteBatch(scene.Device);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            var probe = new SceneDepthProbe();
            using var pipeline = new RenderPipeline(scene.Device, scene.Renderers(false, probe), sprites);
            try
            {
                var content = GpuDeviceHost.Instance.Game.Content;
                pipeline.SetTonemapEffect(content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                pipeline.SetSsaoEffect(content.Load<Effect>(BuiltInShaderCatalog.SsaoContentName));
                scene.SetPerspectiveCamera();
                var environment = scene.View.World.EnvironmentSettings;
                environment.AmbientColor = Vector3.One;
                environment.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
                environment.ColorPipeline.SsaoIntensity = 1f;
                environment.ColorPipeline.SsaoRadius = 4f;

                foreach (bool skinnedBackground in new[] { false, true })
                {
                    var reference = Render(MeshRenderLayer.Background, false);
                    var isolated = Render(MeshRenderLayer.Background, true);
                    Assert.Equal(1, scene.View.RenderStats.SsaoPasses);
                    Assert.Equal(SceneDepthPrepass.BackgroundDepth, probe.Backdrop);
                    Assert.InRange(probe.Actor, 11.9f, 12.1f);
                    var actorOnly = Render(null, true);
                    for (int i = 0; i < reference.Length; i++)
                    {
                        var before = reference[i];
                        var after = isolated[i];
                        Assert.True(Math.Abs(before.R - after.R) <= 1 && Math.Abs(before.G - after.G) <= 1
                            && Math.Abs(before.B - after.B) <= 1, $"Unexpected AO at pixel {i}: {before} became {after}.");
                        if (i % SkinnedGpuScene.Size is >= 16 and <= 21)
                        {
                            Assert.Equal(actorOnly[i], after);
                        }
                    }
                    var normalNoAo = Render(MeshRenderLayer.Default, false);
                    var normalAo = Render(MeshRenderLayer.Default, true);
                    Assert.InRange(probe.Backdrop, 9.9f, 10.1f);
                    int darkening = Enumerable.Range(16, 5).Max(x =>
                    {
                        int index = 16 * SkinnedGpuScene.Size + x;
                        var before = normalNoAo[index];
                        var after = normalAo[index];
                        return Math.Max(before.R - after.R, before.G - after.G);
                    });
                    Assert.True(darkening > 5, $"Expected normal contact occlusion at the actor's edge, got {darkening}/255.");

                    Color[] Render(MeshRenderLayer? layer, bool ssao)
                    {
                        environment.ColorPipeline.SsaoEnabled = ssao;
                        environment.MarkDirty();
                        pipeline.BeforeViewRender = _ =>
                        {
                            if (skinnedBackground)
                            {
                                if (layer is { } background)
                                {
                                    scene.SubmitSkinned(10f, background, positionX: -3f);
                                }
                                scene.SubmitStatic(12f, MeshRenderLayer.Default, positionX: 3f);
                            }
                            else
                            {
                                if (layer is { } background)
                                {
                                    scene.SubmitStatic(10f, background, positionX: -3f);
                                }
                                scene.SubmitSkinned(12f, MeshRenderLayer.Default, positionX: 3f);
                            }
                        };
                        pipeline.Render([scene.View]);
                        return scene.Pixels();
                    }
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    [GpuFact]
    public void FlaresSeeOnlyForegroundOccludersInLegacyAndLinearHdr()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            using var pool = new RenderTargetPool(host.GraphicsDevice);
            using var sprites = new SpriteBatch(host.GraphicsDevice);
            using var white = new Texture2D(host.GraphicsDevice, 1, 1);
            white.SetData([Color.White]);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            try
            {
                foreach (var mode in new[] { ColorPipelineMode.Legacy, ColorPipelineMode.LinearHdr })
                {
                    var harness = new WorldVideoHarness(null, host.GraphicsDevice);
                    using var scene = new Scene(harness.World);
                    using var query = host.Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName).Clone();
                    using var flares = new LensFlareRendererComponent(harness.Game) { QueryEffect = query, TextureResolver = _ => white };
                    var backdropFlare = AddFlare(-2.5f, Color.Red);
                    var actorFlare = AddFlare(2.5f, Color.Blue);
                    scene.SetPerspectiveCamera();
                    var environment = scene.View.World.EnvironmentSettings;
                    environment.ColorPipeline.Mode = mode;
                    environment.MarkDirty();
                    using var pipeline = new RenderPipeline(scene.Device, scene.Renderers(false, flares), sprites);
                    pipeline.SetTonemapEffect(host.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                    var backdropLayer = MeshRenderLayer.Default;
                    pipeline.BeforeViewRender = view =>
                    {
                        scene.SubmitStatic(6f, backdropLayer, positionX: -3f);
                        scene.SubmitSkinned(8f, MeshRenderLayer.Default, positionX: 3f);
                        flares.BeginView(view);
                    };

                    WaitForVisibility(0f);
                    var masked = scene.Pixels();
                    backdropLayer = MeshRenderLayer.Background;
                    WaitForVisibility(1f);
                    var visible = scene.Pixels();
                    Assert.True(visible[16 * SkinnedGpuScene.Size + 8].R > masked[16 * SkinnedGpuScene.Size + 8].R);
                    Assert.Equal(masked[16 * SkinnedGpuScene.Size + 24], visible[16 * SkinnedGpuScene.Size + 24]);

                    LensFlareComponent AddFlare(float x, Color color)
                    {
                        var flare = new LensFlareComponent { LocalPosition = new Vector3(x, 0, -12f), Occlusion = true };
                        flare.Elements.Add(new LensFlareElement { TextureAssetId = Guid.NewGuid(), Position = 1f, Scale = 1f, Color = color });
                        EditorWorldEditingService.AddEntity(harness.World, new Entity { RootComponent = flare });
                        return flare;
                    }

                    void WaitForVisibility(float expected)
                    {
                        for (int i = 0; i < 120; i++)
                        {
                            flares.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 30.0)));
                            pipeline.Render([scene.View]);
                            var backdropState = flares.GetOcclusionState(backdropFlare, scene.View);
                            var actorState = flares.GetOcclusionState(actorFlare, scene.View);
                            if (backdropState is { HasResult: true } && actorState is { HasResult: true }
                                && MathF.Abs(backdropState.Visibility - expected) < 0.001f && actorState.Visibility == 0f)
                            {
                                return;
                            }
                            Thread.Sleep(5);
                        }
                        Assert.Fail($"Unexpected flare visibility in {mode}: backdrop {flares.GetOcclusionState(backdropFlare, scene.View)?.Visibility}, "
                            + $"actor {flares.GetOcclusionState(actorFlare, scene.View)?.Visibility}; expected {expected} and 0.");
                    }
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly StaticMeshRendererComponent _staticRenderer;
        private readonly SkinnedMeshRendererComponent _skinnedRenderer;
        private readonly StaticModelMesh _quad;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly RenderTargetSurface _surface;
        private readonly SkinnedGpuScene.Pose _pose = new(0);

        public GraphicsDevice Device => _game.GraphicsDevice;
        public RenderView View { get; }
        public RenderTarget2D ShadowAtlas => _staticRenderer.ShadowResources.ShadowMapAtlas;
        public RiggedModel.RiggedModelMesh SkinnedQuad => _skinnedQuad;

        public Scene(World world = null)
        {
            _staticRenderer = new StaticMeshRendererComponent(_game);
            _skinnedRenderer = new SkinnedMeshRendererComponent(_game);
            _staticRenderer.Initialize();
            _skinnedRenderer.Initialize();
            _quad = CreateQuad(Device, new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone });
            _skinnedQuad = SkinnedGpuScene.Quad(Device, 3f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };
            const int size = SkinnedGpuScene.Size;
            _surface = new RenderTargetSurface(Device, size, size, depthFormat: DepthFormat.Depth24Stencil8);
            View = new RenderView(world ?? new World(), null, _surface);
        }

        public RenderFrame Frame(bool linear) => SkinnedGpuScene.Frame() with
        {
            Environment = SkinnedGpuScene.Frame().Environment with { LinearColorActive = linear },
            Lighting = new LightingContext { AmbientColor = Vector3.One },
        };

        public void Begin()
        {
            View.RenderStats.Reset();
            SkinnedGpuScene.Begin(Device, _surface.RenderTarget);
            Device.ScissorRectangle = Device.Viewport.Bounds;
        }

        public Color Pixel(int x = 16, int y = 16) => SkinnedGpuScene.ReadPixel(Device, _surface.RenderTarget, x, y);

        public Color BoundPixel(int x, int y)
        {
            var pixels = new Color[SkinnedGpuScene.Size * SkinnedGpuScene.Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels[y * SkinnedGpuScene.Size + x];
        }

        public Color[] Pixels()
        {
            Device.SetRenderTarget(null);
            var pixels = new Color[SkinnedGpuScene.Size * SkinnedGpuScene.Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public void SetPerspectiveCamera()
        {
            var camera = new PerspectiveCameraComponent { FarPlane = 100f, NearPlane = 0.5f, FieldOfView = MathHelper.PiOver4 };
            camera.SetPositionAndTarget(Vector3.Zero, -Vector3.UnitZ);
            camera.OnScreenResized(SkinnedGpuScene.Size, SkinnedGpuScene.Size);
            View.Camera = camera;
        }

        public IViewFlushableRenderer[] Renderers(bool reverse, IViewFlushableRenderer extra = null)
        {
            IViewFlushableRenderer[] meshes = reverse ? [_skinnedRenderer, _staticRenderer] : [_staticRenderer, _skinnedRenderer];
            return extra is null ? meshes : [.. meshes, extra];
        }

        public void Flush(in RenderFrame frame, bool reverse, RenderView view = null, IViewFlushableRenderer extra = null)
            => DefaultViewPipeline.FlushRenderers(Device, view ?? View, in frame, Renderers(reverse, extra),
                skipPostTonemapRenderers: frame.Environment.LinearColorActive);

        public void FlushStatic(in RenderFrame frame) => _staticRenderer.Flush(in frame, View.RenderStats);

        public void FlushSkinned(in RenderFrame frame) => _skinnedRenderer.Flush(in frame, View.RenderStats);

        public void LinkSkinnedShadowCasters()
            => _staticRenderer.RegisterPostShadowCallback(context => _skinnedRenderer.DrawShadowCasters(in context));

        public void SubmitStatic(float distance, MeshRenderLayer layer, StaticModelMesh mesh = null, int priority = 0,
            float positionX = 0f, StaticModelEffectDraw effect = null, bool castShadows = false, MaterialPropertyBlock overrides = null)
            => _staticRenderer.AddMesh(mesh ?? _quad, Matrix.CreateTranslation(positionX, 0, -distance), Matrix.Identity,
                null, overrides, null, castShadows, true, effect, layer, priority);

        public void SubmitSkinned(float distance, MeshRenderLayer layer, int priority = 0, float positionX = 0f,
            RiggedModel model = null, float opacity = 1f, RiggedMaterialBlendMode? blendMode = null,
            SkinnedBlendLayering layering = SkinnedBlendLayering.AllLayers, bool implicitFade = false, bool castShadows = false)
            => _skinnedRenderer.AddMesh(model ?? _rig, Matrix.CreateTranslation(positionX, 0, -distance), _pose,
                SkinningModeSelection.LinearBlend, castShadows, true, null, null, Vector3.One, 0f, blendMode, opacity,
                Vector3.One, 0f, layering, implicitFade, layer, priority, SkinnedDissolve.None);

        public void Dispose()
        {
            Device.SetRenderTarget(null);
            _surface.Dispose();
            _quad.VertexBuffer.Dispose();
            _quad.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            _game.Components.Remove(_staticRenderer);
            _game.Components.Remove(_skinnedRenderer);
            _staticRenderer.Dispose();
            _skinnedRenderer.Dispose();
        }
    }

    private sealed class SceneDepthProbe : IViewFlushableRenderer
    {
        public float Backdrop { get; private set; }
        public float Actor { get; private set; }

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            if (frame.SceneDepth?.Target is not { } target)
            {
                return;
            }

            Backdrop = ReadDepth(8);
            Actor = ReadDepth(21);

            float ReadDepth(int x)
            {
                var pixel = new Rectangle(x, 16, 1, 1);
                switch (target.Format)
                {
                    case SurfaceFormat.Single:
                        var single = new float[1];
                        target.GetData(0, pixel, single, 0, 1);
                        return single[0];
                    case SurfaceFormat.HalfSingle:
                        var half = new HalfSingle[1];
                        target.GetData(0, pixel, half, 0, 1);
                        return half[0].ToSingle();
                    case SurfaceFormat.HalfVector4:
                        var vector = new HalfVector4[1];
                        target.GetData(0, pixel, vector, 0, 1);
                        return vector[0].ToVector4().X;
                    default:
                        throw new InvalidOperationException($"Unexpected depth format: {target.Format}");
                }
            }
        }
    }

    private sealed class BindingProbeMaterial : LitDiffuseMaterial
    {
        public ShaderWrapper Shader { get; private set; }

        public override void Bind(ShaderWrapper shader, in RenderContext context, Matrix world)
        {
            base.Bind(shader, in context, world);
            Shader = shader;
        }
    }

    private static StaticModelMesh CreateDisk(GraphicsDevice device)
    {
        const int sides = 16;
        var vertices = new VertexPositionNormalTexture[sides + 1];
        var indices = new uint[sides * 3];
        vertices[0] = new VertexPositionNormalTexture(Vector3.Zero, Vector3.UnitZ, new Vector2(0.5f));
        for (int i = 0; i < sides; i++)
        {
            float angle = MathHelper.TwoPi * i / sides;
            vertices[i + 1] = new VertexPositionNormalTexture(new Vector3(3f * MathF.Cos(angle), 3f * MathF.Sin(angle), 0f),
                Vector3.UnitZ, Vector2.Zero);
            indices[i * 3 + 1] = (uint)(i + 1);
            indices[i * 3 + 2] = (uint)((i + 1) % sides + 1);
        }
        var mesh = new StaticModelMesh { Name = "Projected disk", Material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone } };
        mesh.SetData(vertices, indices);
        mesh.Initialize(device);
        return mesh;
    }

    private static StaticModelMesh CreateQuad(GraphicsDevice device, MaterialBase material)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        mesh.SetData(QuadVertices(0), [0u, 1u, 2u, 0u, 2u, 3u]);
        mesh.Initialize(device);
        return mesh;
    }

    private static VertexPositionNormalTexture[] QuadVertices(float z) =>
        [
            new(new Vector3(-3, -3, z), Vector3.UnitZ, Vector2.UnitY),
            new(new Vector3(-3, 3, z), Vector3.UnitZ, Vector2.Zero),
            new(new Vector3(3, 3, z), Vector3.UnitZ, Vector2.UnitX),
            new(new Vector3(3, -3, z), Vector3.UnitZ, Vector2.One),
        ];

    private sealed class FailingMaterial : UnlitTextureMaterial
    {
        public override void Bind(ShaderWrapper shader, in RenderContext context, Matrix world)
            => throw new InvalidOperationException("Material bind failed.");
    }
}
