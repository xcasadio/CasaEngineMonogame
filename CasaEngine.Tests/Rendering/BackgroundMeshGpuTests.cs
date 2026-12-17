using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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

        public Scene()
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
            View = new RenderView(new World(), null, _surface);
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

        public IViewFlushableRenderer[] Renderers(bool reverse)
            => reverse ? [_skinnedRenderer, _staticRenderer] : [_staticRenderer, _skinnedRenderer];

        public void Flush(in RenderFrame frame, bool reverse, RenderView view = null)
            => DefaultViewPipeline.FlushRenderers(Device, view ?? View, in frame, Renderers(reverse),
                skipPostTonemapRenderers: frame.Environment.LinearColorActive);

        public void FlushStatic(in RenderFrame frame) => _staticRenderer.Flush(in frame, View.RenderStats);

        public void SubmitStatic(float distance, MeshRenderLayer layer, StaticModelMesh mesh = null, int priority = 0)
            => _staticRenderer.AddMesh(mesh ?? _quad, Matrix.CreateTranslation(0, 0, -distance), Matrix.Identity,
                null, null, null, false, false, null, layer, priority);

        public void SubmitSkinned(float distance, MeshRenderLayer layer, int priority = 0)
            => _skinnedRenderer.AddMesh(_rig, Matrix.CreateTranslation(0, 0, -distance), _pose,
                SkinningModeSelection.LinearBlend, false, false, null, null, Vector3.One, 0f, null, 1f,
                Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, layer, priority);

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
