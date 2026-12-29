using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The debug views that replace a shader, through the whole pipeline, on a static square on the left and a skinned one on the
/// right, both facing the camera: the values read back are the values of the surface, with no effect after the scene. Skipped
/// where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderDebugViewsGpuTests
{
    private const int Size = 128;

    [GpuFact]
    public void Unlit_ShowsTheColoursOfTheMaterials_AsTheyAreWritten_WithNoEffectAfterTheScene()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(linearHdr: true);
            Color[] world = scene.Draw();

            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Unlit };
            Color[] unlit = scene.Draw();

            Assert.Equal(new Color(40, 200, 90), Left(unlit));
            // The skinned view multiplies the vertex colour of the mesh, as the lit technique does.
            AssertClose(new Color(176, 12, 12), Right(unlit), 1);

            scene.View.DebugState = null;
            Assert.Equal(world, scene.Draw());
        });
    }

    [GpuFact]
    public void Normals_ShowTheNormalOfTheSurface_OfStaticAndSkinnedMeshes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Normals };
            Color[] normals = scene.Draw();

            AssertClose(new Color(128, 128, 255), Left(normals));
            AssertClose(new Color(128, 128, 255), Right(normals));
        });
    }

    [GpuFact]
    public void Normals_TurnTheNormalOfADoubleSidedSkinnedFaceTowardsTheSideSeen()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // The mesh keeps its normal, and is turned around: the camera sees its back.
            using var scene = new Scene(skinnedTurned: true);
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Normals };

            // Turned by half a turn the normal points away, to -Z; on the side seen the lit shader turns it back.
            AssertClose(new Color(128, 128, 255), Right(scene.Draw()));
        });
    }

    [GpuFact]
    public void Normals_FollowTheNormalMapTheLightingReads()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // Every texel of the map says "along the tangent", which the square has along +X.
            using var scene = new Scene(normalMapped: true);
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Normals };

            AssertClose(new Color(255, 128, 128), Left(scene.Draw()));
        });
    }

    [GpuFact]
    public void Depth_ShowsTheDistanceToTheEye_OverTheRange()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Depth, DepthRange = 10f };
            Color[] depth = scene.Draw();

            // The pixel read is at about (±1.1, 0, 0), the eye at (0, 0, 5).
            int expected = (int)MathF.Round(MathF.Sqrt(25f + 1.21f) / 10f * 255f);
            AssertClose(new Color(expected, expected, expected), Left(depth), 3);
            AssertClose(new Color(expected, expected, expected), Right(depth), 3);
        });
    }

    [GpuFact]
    public void AShaderOfTheProject_KeepsItsDraw_AndIsCounted()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(projectShader: true);
            Color[] world = scene.Draw();
            var state = new RenderDebugState { Mode = DebugRenderMode.Depth };
            scene.View.DebugState = state;
            Color[] depth = scene.Draw();

            Assert.Equal(Right(world), Right(depth));
            Assert.NotEqual(Left(world), Left(depth));
            Assert.Equal(1, state.SkippedItems);

            // The count is the one of the last render, not a total.
            scene.Draw();
            Assert.Equal(1, state.SkippedItems);
        });
    }

    private static Color Left(Color[] pixels) => pixels[Size / 2 * Size + 38];

    private static Color Right(Color[] pixels) => pixels[Size / 2 * Size + 89];

    private static void AssertClose(Color expected, Color actual, int tolerance = 2)
        => Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance,
            $"expected {expected}, got {actual}");

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly SpriteBatch _spriteBatch;
        private readonly RenderPipeline _pipeline;
        private readonly StaticMeshRendererComponent _static;
        private readonly SkinnedMeshRendererComponent _skinned;
        private readonly StaticModelMesh _quad;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0f);
        private readonly LitDiffuseMaterial _skinnedMaterial;
        private readonly Texture2D _normalMap;
        private readonly Texture2D _white;
        private readonly RenderTargetSurface _surface;
        private readonly Matrix _skinnedWorld;

        public Scene(bool linearHdr = false, bool skinnedTurned = false, bool normalMapped = false, bool projectShader = false)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;

            _static = new StaticMeshRendererComponent(_game);
            _static.Initialize();
            _skinned = new SkinnedMeshRendererComponent(_game);
            _skinned.Initialize();

            _white = new Texture2D(device, 1, 1);
            _white.SetData(new[] { Color.White });
            var staticMaterial = new LitDiffuseMaterial
            {
                DiffuseColor = new Color(40, 200, 90),
                RasterizerState = RasterizerState.CullNone,
            };
            _quad = new StaticModelMesh { Name = "Quad", Material = staticMaterial };
            Vector3[] corners = [new(-0.8f, -0.8f, 0), new(-0.8f, 0.8f, 0), new(0.8f, 0.8f, 0), new(0.8f, -0.8f, 0)];
            Vector2[] uvs = [Vector2.UnitY, Vector2.Zero, Vector2.UnitX, Vector2.One];
            if (normalMapped)
            {
                _normalMap = new Texture2D(device, 1, 1);
                _normalMap.SetData(new[] { new Color(255, 128, 128) });
                staticMaterial.BasColor = _white;
                staticMaterial.NormalMap = _normalMap;
                _quad.SetData(
                    corners.Select((c, i) => new VertexPositionNormalTextureTangent(c, Vector3.UnitZ, uvs[i], new Vector4(1, 0, 0, 1))).ToArray(),
                    [0u, 1u, 2u, 0u, 2u, 3u]);
            }
            else
            {
                _quad.SetData(
                    corners.Select((c, i) => new VertexPositionNormalTexture(c, Vector3.UnitZ, uvs[i])).ToArray(),
                    [0u, 1u, 2u, 0u, 2u, 3u]);
            }

            _quad.Initialize(device);
            _skinnedQuad = SkinnedGpuScene.Quad(device, 0.8f);
            _skinnedQuad.IsDoubleSided = skinnedTurned;
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };
            _skinnedMaterial = new LitDiffuseMaterial { DiffuseColor = new Color(220, 30, 60) };
            if (projectShader)
            {
                _skinnedMaterial.ShaderAssetId = Guid.NewGuid();
            }

            _skinnedWorld = (skinnedTurned ? Matrix.CreateRotationY(MathHelper.Pi) : Matrix.Identity)
                * Matrix.CreateTranslation(1.1f, 0f, 0f);

            _spriteBatch = new SpriteBatch(device);
            _pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _static, _skinned }, _spriteBatch);
            _pipeline.SetTonemapEffect(_game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));

            var world = new World();
            if (linearHdr)
            {
                world.EnvironmentSettings.ColorPipeline.Mode = Framework.Rendering.Environment.ColorPipelineMode.LinearHdr;
                world.EnvironmentSettings.MarkDirty();
            }

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0f, 0f, 5f), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            camera.FarPlane = 100f;
            camera.NearPlane = 0.5f;

            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, _pool);
            View = new RenderView(world, camera, _surface);
        }

        public RenderView View { get; }

        public Color[] Draw()
        {
            _static.AddMesh(_quad, Matrix.CreateTranslation(-1.1f, 0f, 0f), Matrix.Identity);
            _skinned.AddMesh(_rig, _skinnedWorld, _pose, SkinningModeSelection.LinearBlend, false, false, _skinnedMaterial);
            _pipeline.Render(new[] { View });

            _game.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _game.GraphicsDevice.SetRenderTarget(null);
            _pipeline.Dispose();
            _surface.Dispose();
            _spriteBatch.Dispose();
            _quad.VertexBuffer.Dispose();
            _quad.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            _white.Dispose();
            _normalMap?.Dispose();
            _game.Components.Remove(_static);
            _game.Components.Remove(_skinned);
            _static.Dispose();
            _skinned.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }
    }
}
