using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The wireframe view of the debug tools, through the whole pipeline, on a static and on a skinned square facing the camera:
/// the edges are painted, the inside of a triangle is not, a face turned away stays hidden, and drawing again makes no new
/// state. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderDebugWireframeGpuTests
{
    private const int Size = 128;

    [GpuFact]
    public void Wireframe_PaintsTheEdgesOnly_OfStaticAndSkinnedMeshes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(RasterizerState.CullNone);
            Color[] solid = scene.Draw();

            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Wireframe };
            Color[] lines = scene.Draw();

            Color background = solid[0];
            foreach (int column in new[] { Size / 4, Size * 3 / 4 })
            {
                int inside = Count(solid, column, background);
                int painted = Count(lines, column, background);
                Assert.True(inside > 200, $"the square at column {column} is not drawn: {inside}");
                Assert.InRange(painted, 20, inside / 3);
            }

            scene.View.DebugState = null;
            Assert.Equal(solid, scene.Draw());
        });
    }

    // What is drawn after the meshes of the view, here its labels, must not get their line state.
    [GpuFact]
    public void Wireframe_LeavesTheRasterizerStateOfBeforeToWhatIsDrawnAfterTheView()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(RasterizerState.CullNone);
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Wireframe };
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            device.RasterizerState = RasterizerState.CullClockwise;

            RasterizerState seen = scene.RasterizerStateAfterTheView();

            Assert.Equal(FillMode.Solid, seen.FillMode);
        });
    }

    [GpuFact]
    public void Wireframe_KeepsTheHiddenFaces_AndMakesItsStatesOnce()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(RasterizerState.CullClockwise);
            Color[] solid = scene.Draw();
            var state = new RenderDebugState { Mode = DebugRenderMode.Wireframe };
            scene.View.DebugState = state;
            Color[] lines = scene.Draw();

            // The material of the static square culls the side the camera sees: nothing of it, lines included.
            Assert.Equal(0, Count(solid, Size / 4, solid[0]));
            Assert.Equal(0, Count(lines, Size / 4, solid[0]));

            int states = state.WireframeStateCount;
            Assert.InRange(states, 1, 4);
            for (int i = 0; i < 10; i++)
            {
                scene.Draw();
            }

            Assert.Equal(states, state.WireframeStateCount);
        });
    }

    // The painted pixels of the half of the picture a column belongs to.
    private static int Count(Color[] pixels, int column, Color background)
    {
        int first = column < Size / 2 ? 0 : Size / 2;
        int count = 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = first; x < first + Size / 2; x++)
            {
                count += pixels[y * Size + x] != background ? 1 : 0;
            }
        }

        return count;
    }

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
        private readonly RenderTargetSurface _surface;

        public Scene(RasterizerState staticRasterizer)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;

            _static = new StaticMeshRendererComponent(_game);
            _static.Initialize();
            _skinned = new SkinnedMeshRendererComponent(_game);
            _skinned.Initialize();

            _quad = new StaticModelMesh
            {
                Name = "Quad",
                Material = new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = staticRasterizer },
            };
            _quad.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-0.8f, -0.8f, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-0.8f, 0.8f, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(0.8f, 0.8f, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(0.8f, -0.8f, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            _quad.Initialize(device);
            _skinnedQuad = SkinnedGpuScene.Quad(device, 0.8f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };

            _spriteBatch = new SpriteBatch(device);
            _pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _static, _skinned }, _spriteBatch);

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0f, 0f, 5f), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            camera.FarPlane = 100f;
            camera.NearPlane = 0.5f;

            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, _pool);
            View = new RenderView(new World(), camera, _surface);
        }

        public RenderView View { get; }

        public RasterizerState RasterizerStateAfterTheView()
        {
            RasterizerState seen = null;
            _pipeline.HasViewLabels = () => true;
            _pipeline.DrawViewLabels = (_, _) => seen = _game.GraphicsDevice.RasterizerState;
            Draw();
            return seen;
        }

        public Color[] Draw()
        {
            _static.AddMesh(_quad, Matrix.CreateTranslation(-1.1f, 0f, 0f), Matrix.Identity);
            _skinned.AddMesh(_rig, Matrix.CreateTranslation(1.1f, 0f, 0f), _pose, SkinningModeSelection.LinearBlend);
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
            _game.Components.Remove(_static);
            _game.Components.Remove(_skinned);
            _static.Dispose();
            _skinned.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }
    }
}
