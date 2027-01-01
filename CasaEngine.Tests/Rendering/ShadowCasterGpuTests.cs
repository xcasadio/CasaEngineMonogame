using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The casters the camera does not see, on a real device: a lit wall in view, a caster behind the camera between it and the
/// sun. The shadow map holds the caster and the colour image shows its shadow, not the caster, with either renderer order.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ShadowCasterGpuTests
{
    private const float CasterZ = 2f;

    [GpuFact]
    public void AStaticCasterBehindTheCamera_ShadowsTheWall_AndIsNotDrawn()
        => AssertTheShadowOfAnOffScreenCaster(skinned: false);

    [GpuFact]
    public void ASkinnedCasterBehindTheCamera_ShadowsTheWall_WithTheSkinnedFlushedBeforeOrAfterTheStatic()
        => AssertTheShadowOfAnOffScreenCaster(skinned: true);

    // Once warm, the casters add no allocation to a flush: the same view without them is the reference.
    [GpuFact]
    public void TheOffScreenCasters_AllocateNothing_InTheFlushOfTheView()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            foreach (bool skinnedFirst in new[] { false, true })
            {
                scene.MeasureFlushes(skinnedFirst, casters: false);
                scene.MeasureFlushes(skinnedFirst, casters: true);
                long reference = scene.MeasureFlushes(skinnedFirst, casters: false);
                long measured = scene.MeasureFlushes(skinnedFirst, casters: true);

                Assert.Equal(reference, measured);
                Assert.True(scene.ShadowAtlasMinimum() < 0.99f, "The measured flushes did not draw a caster.");
            }
        });
    }

    [GpuFact]
    public void TheShadowCastersOfTheAnimatedCharacters_AllocateNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.MeasureFlushes(skinnedFirst: false, casters: true);
            scene.SkinnedShadowBytes = 0;

            scene.MeasureFlushes(skinnedFirst: false, casters: true);

            Assert.True(scene.ShadowAtlasMinimum() < 0.99f, "The measured flushes did not draw a caster.");
            Assert.Equal(0, scene.SkinnedShadowBytes);
        });
    }

    private static void AssertTheShadowOfAnOffScreenCaster(bool skinned)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            foreach (bool skinnedFirst in new[] { false, true })
            {
                Color lit = scene.Render(skinnedFirst, caster: null);
                Assert.Equal(1f, scene.ShadowAtlasMinimum());
                Assert.True(lit.R > 200, $"The wall must be lit without a caster: {lit}.");

                Color shadowed = scene.Render(skinnedFirst, skinned);
                Assert.True(scene.ShadowAtlasMinimum() < 0.99f, "The shadow map does not hold the caster.");
                Assert.True(shadowed.R < 100, $"The wall must be shadowed by the caster: {shadowed}.");
                // Beside the shadow the wall stays lit, and the caster itself (lime) is nowhere in the image.
                Assert.DoesNotContain(scene.Pixels(), pixel => pixel.G > 200 && pixel.R < 100);

                Color next = scene.Render(skinnedFirst, caster: null);
                Assert.Equal(1f, scene.ShadowAtlasMinimum());
                Assert.Equal(lit, next);
            }
        });
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly StaticMeshRendererComponent _staticRenderer;
        private readonly SkinnedMeshRendererComponent _skinnedRenderer;
        private readonly StaticModelMesh _wall;
        private readonly StaticModelMesh _casterQuad;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0);
        private readonly RenderTargetSurface _surface;
        private readonly RenderView _view;
        private readonly LightingContext _lighting = new();
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;

        // Allocated by the shadow casters of the skinned renderer, summed over the flushes.
        public long SkinnedShadowBytes { get; set; }

        public Scene()
        {
            _staticRenderer = new StaticMeshRendererComponent(_game);
            _skinnedRenderer = new SkinnedMeshRendererComponent(_game);
            _staticRenderer.Initialize();
            _skinnedRenderer.Initialize();
            _staticRenderer.RegisterPostShadowCallback(context =>
            {
                var before = AllocationWindow.Start();
                _skinnedRenderer.DrawShadowCasters(in context);
                SkinnedShadowBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            });

            GraphicsDevice device = _game.GraphicsDevice;
            // As in a running game: the pooled atlas keeps its content when the skinned casters rebind it.
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;
            _wall = Quad(device, 4f, new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                AmbientColor = Vector3.Zero,
                SpecularColor = Vector3.Zero,
            });
            _casterQuad = Quad(device, 1f, new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone });
            _skinnedQuad = SkinnedGpuScene.Quad(device, 1f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };
            _surface = new RenderTargetSurface(device, SkinnedGpuScene.Size, SkinnedGpuScene.Size, depthFormat: DepthFormat.Depth24Stencil8);
            _view = new RenderView(new World(), null, _surface);
            _lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(
                -Vector3.UnitZ, Vector3.One, Vector3.Zero, castShadows: true));
        }

        // caster: null for none, true for the skinned one, false for the static one.
        public Color Render(bool skinnedFirst, bool? caster)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            var frame = SkinnedGpuScene.Frame() with
            {
                Lighting = _lighting,
                Shadows = new ShadowSettings { Enabled = true, Resolution = 256, MaxDistance = 20f },
            };
            SkinnedGpuScene.Begin(device, _surface.RenderTarget);
            device.ScissorRectangle = device.Viewport.Bounds;

            // The wall is in view and receives only.
            _staticRenderer.AddMesh(_wall, Matrix.CreateTranslation(0f, 0f, -SkinnedGpuScene.Distance), Matrix.Identity,
                castShadows: false);

            var behind = Matrix.CreateTranslation(0f, 0f, CasterZ);
            if (caster == false)
            {
                _staticRenderer.AddShadowCaster(_casterQuad, behind, null, null, 0d, null);
            }
            else if (caster == true)
            {
                _skinnedRenderer.AddShadowCaster(_rig, behind, _pose, SkinningModeSelection.LinearBlend, null, null, null, 1f,
                    SkinnedDissolve.None, null);
            }

            IViewFlushableRenderer[] renderers = skinnedFirst
                ? [_skinnedRenderer, _staticRenderer]
                : [_staticRenderer, _skinnedRenderer];
            DefaultViewPipeline.FlushRenderers(device, _view, in frame, renderers, skipPostTonemapRenderers: false);

            Assert.Equal(0, _staticRenderer.PendingShadowCasterCount);
            Assert.Equal(0, _skinnedRenderer.PendingShadowCasterCount);
            return SkinnedGpuScene.ReadPixel(device, _surface.RenderTarget, 16, 16);
        }

        // The bytes allocated by 50 flushes of the view, with the static and the skinned caster or without any.
        public long MeasureFlushes(bool skinnedFirst, bool casters)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            var frame = SkinnedGpuScene.Frame() with
            {
                Lighting = _lighting,
                Shadows = new ShadowSettings { Enabled = true, Resolution = 256, MaxDistance = 20f },
            };
            IViewFlushableRenderer[] renderers = skinnedFirst
                ? [_skinnedRenderer, _staticRenderer]
                : [_staticRenderer, _skinnedRenderer];
            var wall = Matrix.CreateTranslation(0f, 0f, -SkinnedGpuScene.Distance);
            var behind = Matrix.CreateTranslation(0f, 0f, CasterZ);
            SkinnedGpuScene.Begin(device, _surface.RenderTarget);
            device.ScissorRectangle = device.Viewport.Bounds;

            long before = AllocationWindow.Start();
            for (int i = 0; i < 50; i++)
            {
                _staticRenderer.AddMesh(_wall, wall, Matrix.Identity, castShadows: false);
                if (casters)
                {
                    _staticRenderer.AddShadowCaster(_casterQuad, behind, null, null, 0d, null);
                    _skinnedRenderer.AddShadowCaster(_rig, behind, _pose, SkinningModeSelection.LinearBlend, null, null, null,
                        1f, SkinnedDissolve.None, null);
                }

                DefaultViewPipeline.FlushRenderers(device, _view, in frame, renderers, skipPostTonemapRenderers: false);
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        public Color[] Pixels()
        {
            var pixels = new Color[SkinnedGpuScene.Size * SkinnedGpuScene.Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public float ShadowAtlasMinimum()
        {
            RenderTarget2D atlas = _staticRenderer.ShadowResources.ShadowMapAtlas;
            Assert.NotNull(atlas);
            Assert.Equal(SurfaceFormat.Single, atlas.Format);
            var data = new float[atlas.Width * atlas.Height];
            atlas.GetData(data);
            return data.Min();
        }

        private static StaticModelMesh Quad(GraphicsDevice device, float half, MaterialBase material)
        {
            var mesh = new StaticModelMesh { Name = "Quad", Material = material };
            mesh.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-half, -half, 0f), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-half, half, 0f), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(half, half, 0f), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(half, -half, 0f), Vector3.UnitZ, Vector2.One),
                },
                new uint[] { 0, 1, 2, 0, 2, 3 });
            mesh.Initialize(device);
            return mesh;
        }

        public void Dispose()
        {
            _game.GraphicsDevice.SetRenderTarget(null);
            _surface.Dispose();
            _wall.VertexBuffer.Dispose();
            _wall.IndexBuffer.Dispose();
            _casterQuad.VertexBuffer.Dispose();
            _casterQuad.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            _game.Components.Remove(_staticRenderer);
            _game.Components.Remove(_skinnedRenderer);
            _staticRenderer.Dispose();
            _skinnedRenderer.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }
    }
}
