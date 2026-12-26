using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The meshes of a camera occluder that gives way (ADR-0394 D10): out of the colour passes and the scene depth pre-pass of the
/// view, still in the shadow map. The renderers are fed directly, as in <see cref="BackgroundMeshGpuTests"/>, and one test goes
/// through a world draw with two cameras.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CameraOccluderGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    [GpuFact]
    public void AnOccludedStaticMesh_LeavesTheColourPass_AndKeepsItsShadow()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var pool = new RenderTargetPool(scene.Device);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            try
            {
                RenderFrame frame = scene.ShadowFrame();

                (Color drawnPixel, float[] drawnAtlas, RenderStats drawnStats) = Render(occlusion: 0f);
                (Color hiddenPixel, float[] hiddenAtlas, RenderStats hiddenStats) = Render(occlusion: 1f);

                Assert.Equal(Color.Lime, drawnPixel);
                Assert.Equal(SkinnedGpuScene.BackgroundBytes, hiddenPixel);
                Assert.Contains(drawnAtlas, depth => depth < 0.99f);
                Assert.Equal(drawnAtlas, hiddenAtlas);
                Assert.Equal(1, drawnStats.OpaqueItems);
                Assert.Equal(0, drawnStats.CameraOccludedItems);
                Assert.Equal(0, hiddenStats.OpaqueItems);
                Assert.Equal(1, hiddenStats.CameraOccludedItems);

                (Color, float[], RenderStats) Render(float occlusion)
                {
                    scene.Begin();
                    scene.SubmitStatic(occlusion, castShadows: true);
                    scene.Flush(in frame);
                    float[] atlas = scene.ReadAtlas();
                    var stats = new RenderStats();
                    stats.OpaqueItems = scene.View.RenderStats.OpaqueItems;
                    stats.CameraOccludedItems = scene.View.RenderStats.CameraOccludedItems;
                    return (scene.Pixel(), atlas, stats);
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    // An opacity below 1 is what FadeEntity sets (ADR-0346): the faded mesh is in the blended layers, and gives way all the same.
    [GpuTheory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void AnOccludedSkinnedMesh_LeavesTheColourPass_AndKeepsItsShadow(float opacity)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var pool = new RenderTargetPool(scene.Device);
            var previous = RenderTargetPool.Shared;
            RenderTargetPool.Shared = pool;
            scene.LinkSkinnedShadowCasters();
            try
            {
                RenderFrame frame = scene.ShadowFrame();

                (Color drawnPixel, float[] drawnAtlas, int drawnOccluded) = Render(occlusion: 0f);
                (Color hiddenPixel, float[] hiddenAtlas, int hiddenOccluded) = Render(occlusion: 1f);

                Assert.NotEqual(SkinnedGpuScene.BackgroundBytes, drawnPixel);
                Assert.Equal(SkinnedGpuScene.BackgroundBytes, hiddenPixel);
                Assert.Contains(drawnAtlas, depth => depth < 0.99f);
                Assert.Equal(drawnAtlas, hiddenAtlas);
                Assert.Equal(0, drawnOccluded);
                Assert.Equal(1, hiddenOccluded);

                (Color, float[], int) Render(float occlusion)
                {
                    scene.Begin();
                    // A static caster too: the skinned casters are drawn after the static shadow pass, into its atlas.
                    scene.SubmitStatic(0f, castShadows: true, positionX: 20f);
                    scene.SubmitSkinned(occlusion, castShadows: true, opacity);
                    scene.Flush(in frame);
                    float[] atlas = scene.ReadAtlas();
                    return (scene.Pixel(), atlas, scene.View.RenderStats.CameraOccludedItems);
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    [GpuFact]
    public void TheSceneDepthPrepass_SkipsAnOccludedItem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var hdr = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var prepass = new SceneDepthPrepass();
            var pass = new SceneDepthPass
            {
                SceneDepthShader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName)),
            };
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            StaticModelMesh quad = Quad(device, material);
            try
            {
                (float[] drawn, int drawnDraws) = Run(occlusion: 0f);
                (float[] hidden, int hiddenDraws) = Run(occlusion: 1f);
                (float[] empty, _) = Run(occlusion: null);

                Assert.Equal(1, drawnDraws);
                Assert.Equal(0, hiddenDraws);
                Assert.NotEqual(empty, drawn);
                Assert.Equal(empty, hidden);
            }
            finally
            {
                prepass.Deactivate();
                device.SetRenderTarget(null);
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }

            (float[], int) Run(float? occlusion)
            {
                prepass.Deactivate();
                device.SetRenderTarget(hdr);
                device.Viewport = new Viewport(0, 0, Size, Size);
                device.DepthStencilState = DepthStencilState.Default;
                device.ScissorRectangle = new Rectangle(0, 0, Size, Size);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1f, 0);
                Assert.True(prepass.Activate(device, depth));
                var stats = new RenderStats();
                var items = new List<RenderItem>();
                if (occlusion is float value)
                {
                    items.Add(new RenderItem
                    {
                        Mesh = quad,
                        Material = material,
                        ComponentCastShadows = true,
                        ComponentReceiveShadows = true,
                        World = Matrix.CreateTranslation(0f, 0f, -6f),
                        WorldInverseTranspose = Matrix.Identity,
                        CameraOcclusion = value,
                    });
                }

                var context = new RenderContext
                {
                    Device = device,
                    Frame = SkinnedGpuScene.Frame(),
                    SceneDepth = prepass,
                    Stats = stats,
                };
                pass.Execute(context, items, new RenderStateCache(), new ShaderBindCache(), null!);
                device.SetRenderTarget(null);
                var values = new float[Size * Size];
                depth.GetData(values);
                return (values, stats.SceneDepthStaticDraws);
            }
        });
    }

    [GpuFact]
    public void AMarkedEntity_GivesWayInTheViewOfOneCameraOnly_ThroughTheWorldDraw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            harness.Game.Components.Add(renderer);
            StaticModelMesh quad = Quad(device, new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone });
            try
            {
                World world = harness.World;
                var wall = new Entity { Name = "Wall", RootComponent = new StaticModelSubMeshComponent { ModelMesh = quad } };
                wall.RootComponent.LocalPosition = new Vector3(0f, 0f, -6f);
                var marker = new CameraOccluderComponent();
                wall.AddComponent(marker);
                world.AddEntityReferenceImmediate(new EntityReference { Entity = wall }, wall);

                // Both cameras at the origin looking down -Z; the first aims at a point behind the wall, the second has no point.
                PerspectiveCameraComponent aiming = Camera(new Vector3(0f, 0f, -12f));
                PerspectiveCameraComponent free = Camera(new Vector3(0f, 0f, -12f));
                free.ClearKeptTarget();

                world.RuntimeSystems.CameraOccluders.BeginFrame(1f / 60f);
                (Color aimingPixel, RenderStats aimingStats) = RenderView(world, renderer, aiming);
                (Color freePixel, RenderStats freeStats) = RenderView(world, renderer, free);

                Assert.Equal(SkinnedGpuScene.BackgroundBytes, aimingPixel);
                Assert.Equal(Color.Lime, freePixel);
                Assert.Equal(1, aimingStats.CameraOccludersTested);
                Assert.Equal(1, aimingStats.CameraOccludersHidden);
                Assert.Equal(1, aimingStats.CameraOccludedItems);
                Assert.Equal(1, freeStats.CameraOccludersTested);
                Assert.Equal(0, freeStats.CameraOccludersHidden);
                Assert.Equal(1, freeStats.OpaqueItems);
                Assert.Equal(1f, marker.CurrentViewVisibility);
                Assert.True(wall.IsVisible);

                // The world draw allocates the same with the wall given way as with the wall drawn: hiding it costs nothing.
                RenderFrame aimingFrame = Frame(aiming);
                RenderFrame freeFrame = Frame(free);
                for (int warmUp = 0; warmUp < 3; warmUp++)
                {
                    DrawWorld(world, renderer, in aimingFrame);
                    DrawWorld(world, renderer, in freeFrame);
                }

                long hiddenBytes = MeasureWorldDraw(world, renderer, in aimingFrame);
                long drawnBytes = MeasureWorldDraw(world, renderer, in freeFrame);
                Assert.Equal(drawnBytes, hiddenBytes);
            }
            finally
            {
                device.SetRenderTarget(null);
                harness.Game.Components.Remove(renderer);
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }
        });
    }

    private static PerspectiveCameraComponent Camera(Vector3 target)
    {
        var camera = new PerspectiveCameraComponent { FarPlane = 100f, NearPlane = 0.5f, FieldOfView = MathHelper.PiOver4 };
        camera.SetPositionAndTarget(Vector3.Zero, target);
        camera.OnScreenResized(Size, Size);
        return camera;
    }

    private static RenderFrame Frame(PerspectiveCameraComponent camera)
        => new(camera.ViewMatrix, camera.ProjectionMatrix, camera.Position, new Rectangle(0, 0, Size, Size)) { Camera = camera };

    private static (Color, RenderStats) RenderView(World world, StaticMeshRendererComponent renderer, PerspectiveCameraComponent camera)
    {
        GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
        using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        SkinnedGpuScene.Begin(device, target);
        var view = new RenderView(world, null, null);
        RenderFrame frame = Frame(camera);
        DefaultViewPipeline.Instance.RenderScene(device, view, in frame, new IViewFlushableRenderer[] { renderer });
        return (SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2), view.RenderStats);
    }

    // The submission side of a view: the world draw, then the submissions are dropped without a flush.
    private static void DrawWorld(World world, StaticMeshRendererComponent renderer, in RenderFrame frame)
    {
        world.Draw(in frame);
        renderer.ClearSubmissions();
    }

    private static long MeasureWorldDraw(World world, StaticMeshRendererComponent renderer, in RenderFrame frame)
    {
        long before = AllocationWindow.Start();
        world.Draw(in frame);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        renderer.ClearSubmissions();
        return allocated;
    }

    private static StaticModelMesh Quad(GraphicsDevice device, MaterialBase material)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        mesh.SetData(
            new VertexPositionNormalTexture[]
            {
                new(new Vector3(-3, -3, 0), Vector3.UnitZ, Vector2.UnitY),
                new(new Vector3(-3, 3, 0), Vector3.UnitZ, Vector2.Zero),
                new(new Vector3(3, 3, 0), Vector3.UnitZ, Vector2.UnitX),
                new(new Vector3(3, -3, 0), Vector3.UnitZ, Vector2.One),
            },
            [0u, 1u, 2u, 0u, 2u, 3u]);
        mesh.Initialize(device);
        return mesh;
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
        private readonly SkinnedGpuScene.Pose _pose = new(6f);

        public Scene()
        {
            _staticRenderer = new StaticMeshRendererComponent(_game);
            _skinnedRenderer = new SkinnedMeshRendererComponent(_game);
            _staticRenderer.Initialize();
            _skinnedRenderer.Initialize();
            _quad = Quad(Device, new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone });
            _skinnedQuad = SkinnedGpuScene.Quad(Device, 3f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };
            _surface = new RenderTargetSurface(Device, Size, Size, depthFormat: DepthFormat.Depth24Stencil8);
            View = new RenderView(new World(), null, _surface);
        }

        public GraphicsDevice Device => _game.GraphicsDevice;

        public RenderView View { get; }

        public RenderFrame ShadowFrame()
        {
            RenderFrame frame = SkinnedGpuScene.Frame() with
            {
                Lighting = new LightingContext { AmbientColor = Vector3.One },
                Shadows = new ShadowSettings { Enabled = true, Resolution = 128 },
            };
            frame.Lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(-Vector3.UnitZ, Vector3.One, Vector3.Zero, castShadows: true));
            return frame;
        }

        public void Begin()
        {
            View.RenderStats.Reset();
            SkinnedGpuScene.Begin(Device, _surface.RenderTarget);
            Device.ScissorRectangle = Device.Viewport.Bounds;
        }

        public Color Pixel() => SkinnedGpuScene.ReadPixel(Device, _surface.RenderTarget, Size / 2, Size / 2);

        public float[] ReadAtlas()
        {
            RenderTarget2D atlas = _staticRenderer.ShadowResources.ShadowMapAtlas;
            Assert.NotNull(atlas);
            var data = new float[atlas.Width * atlas.Height];
            atlas.GetData(data);
            return data;
        }

        public void LinkSkinnedShadowCasters()
            => _staticRenderer.RegisterPostShadowCallback(context => _skinnedRenderer.DrawShadowCasters(in context));

        public void Flush(in RenderFrame frame)
            => DefaultViewPipeline.FlushRenderers(Device, View, in frame, new IViewFlushableRenderer[] { _staticRenderer, _skinnedRenderer },
                skipPostTonemapRenderers: false);

        public void SubmitStatic(float occlusion, bool castShadows, float positionX = 0f)
            => _staticRenderer.AddMesh(_quad, Matrix.CreateTranslation(positionX, 0f, -6f), Matrix.Identity,
                null, null, null, castShadows, true, null, MeshRenderLayer.Default, 0, cameraOcclusion: occlusion);

        public void SubmitSkinned(float occlusion, bool castShadows, float opacity = 1f)
            => _skinnedRenderer.AddMesh(_rig, Matrix.Identity, _pose,
                SkinningModeSelection.LinearBlend, castShadows, true, null, null, Vector3.One, 0f, null, opacity,
                Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, MeshRenderLayer.Default, 0, SkinnedDissolve.None, occlusion);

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
}
