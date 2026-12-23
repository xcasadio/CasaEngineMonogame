using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

[Collection(GpuDeviceCollection.Name)]
public sealed class GridCompositingGpuTests
{
    [GpuFact]
    public void The3dGridDrawsOverBackgroundButStillTestsForegroundDepth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            var game = host.Game;
            using var renderer = new SkinnedMeshRendererComponent(game);
            using var grid = new GridComponent(game);
            const int size = SkinnedGpuScene.Size;
            using var target = new RenderTarget2D(device, size, size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0,
                RenderTargetUsage.PreserveContents);
            var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
            var view = new RenderView(new World(), null, null);
            IViewFlushableRenderer[] renderers = [renderer];
            var mesh = SkinnedGpuScene.Quad(device, 3f);
            var model = new RiggedModel { Meshes = [mesh] };
            var pose = new SkinnedGpuScene.Pose();
            var placement = new GridPlacement(1f, new Vector3(0f, 0f, -12f));
            var pipeline = new OverlayViewPipeline
            {
                RenderGroundGridAction = (gd, _, renderedFrame) => grid.DrawForView(gd, in renderedFrame, ViewportUpAxis.Z, in placement),
            };
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                grid.Initialize();

                var gridOnly = Draw(null, false);
                var defaultBackdrop = Draw(MeshRenderLayer.Default, false);
                var backgroundBackdrop = Draw(MeshRenderLayer.Background, false);
                var foregroundOnly = Draw(null, true);
                var defaultWithForeground = Draw(MeshRenderLayer.Default, true);
                var backgroundWithForeground = Draw(MeshRenderLayer.Background, true);
                int exposedLines = 0;
                int coveredLines = 0;

                for (int i = 0; i < gridOnly.Length; i++)
                {
                    if (gridOnly[i] == SkinnedGpuScene.BackgroundBytes || defaultBackdrop[i] == gridOnly[i])
                    {
                        continue;
                    }

                    Assert.Equal(gridOnly[i], backgroundBackdrop[i]);
                    if (foregroundOnly[i] == gridOnly[i])
                    {
                        exposedLines++;
                        Assert.Equal(gridOnly[i], backgroundWithForeground[i]);
                        Assert.Equal(defaultBackdrop[i], defaultWithForeground[i]);
                    }
                    else
                    {
                        coveredLines++;
                        Assert.NotEqual(defaultBackdrop[i], foregroundOnly[i]);
                        Assert.Equal(foregroundOnly[i], backgroundWithForeground[i]);
                        Assert.Equal(foregroundOnly[i], defaultWithForeground[i]);
                    }
                }

                Assert.True(exposedLines > 10);
                Assert.True(coveredLines > 10);
            }
            finally
            {
                device.SetRenderTarget(null);
                game.Components.Remove(grid);
                game.Components.Remove(renderer);
                mesh.VertexBuffer.Dispose();
                mesh.IndexBuffer.Dispose();
            }

            Color[] Draw(MeshRenderLayer? backdrop, bool foreground)
            {
                SkinnedGpuScene.Begin(device, target);
                device.ScissorRectangle = device.Viewport.Bounds;
                if (backdrop is { } layer)
                {
                    Submit(Matrix.Identity, layer, Vector3.One, 0f);
                }

                if (foreground)
                {
                    Submit(Matrix.CreateTranslation(3f, 0f, 2f), MeshRenderLayer.Default, new Vector3(0.1f, 0.8f, 0.2f), 1f);
                }

                pipeline.RenderView(device, view, in frame, renderers);
                device.SetRenderTarget(null);
                var pixels = new Color[size * size];
                target.GetData(pixels);
                return pixels;
            }

            void Submit(Matrix world, MeshRenderLayer layer, Vector3 tint, float tintAmount) =>
                renderer.AddMesh(model, world, pose, SkinningModeSelection.LinearBlend, false, false, null, null,
                    tint, tintAmount, null, 1f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, layer, 0, SkinnedDissolve.None);
        });
    }

    [GpuFact]
    public void The3dGridIsAlphaCompositedBehindTheMeshAndOccludesItInFront()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            var game = host.Game;
            using var renderer = new SkinnedMeshRendererComponent(game);
            using var grid = new GridComponent(game);
            const int size = SkinnedGpuScene.Size;
            using var target = new RenderTarget2D(device, size, size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0,
                RenderTargetUsage.PreserveContents);
            var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
            var view = new RenderView(new World(), null, null);
            IViewFlushableRenderer[] renderers = [renderer];
            var mesh = SkinnedGpuScene.Quad(device, 3f);
            var model = new RiggedModel { Meshes = [mesh] };
            var pose = new SkinnedGpuScene.Pose();
            var pipeline = new OverlayViewPipeline();
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                grid.Initialize();

                var opaqueMesh = Draw(null, 1f, nearest: false);
                foreach (float gridZ in new[] { -12f, -8f })
                {
                    var placement = new GridPlacement(1f, new Vector3(0f, 0f, gridZ));
                    var gridOnly = Draw(placement, null, nearest: false);
                    foreach (bool nearest in new[] { false, true })
                    {
                        var result = Draw(placement, 0.5f, nearest);
                        int overlaps = 0;
                        int outside = 0;
                        for (int i = 0; i < result.Length; i++)
                        {
                            if (gridOnly[i] == SkinnedGpuScene.BackgroundBytes)
                            {
                                continue;
                            }

                            if (opaqueMesh[i] == SkinnedGpuScene.BackgroundBytes)
                            {
                                outside++;
                                Assert.Equal(gridOnly[i], result[i]);
                                continue;
                            }

                            overlaps++;
                            if (gridZ > -SkinnedGpuScene.Distance)
                            {
                                Assert.Equal(gridOnly[i], result[i]);
                            }
                            else
                            {
                                Vector4 expected = (opaqueMesh[i].ToVector4() + gridOnly[i].ToVector4()) * 0.5f;
                                Vector4 error = expected - result[i].ToVector4();
                                Assert.True(MathF.Max(MathF.Abs(error.X), MathF.Max(MathF.Abs(error.Y), MathF.Abs(error.Z))) <= 2f / 255f,
                                    $"Rear grid must be blended under the mesh at pixel {i}, nearest={nearest}: expected {expected * 255f}, was {result[i]}.");
                            }
                        }

                        Assert.True(overlaps > 20);
                        Assert.True(outside > 20);
                    }
                }

                Color[] Draw(GridPlacement? placement, float? opacity, bool nearest)
                {
                    SkinnedGpuScene.Begin(device, target);
                    pipeline.RenderGroundGridAction = placement is { } drawPlacement
                        ? (gd, _, renderedFrame) => grid.DrawForView(gd, in renderedFrame, ViewportUpAxis.Z, in drawPlacement)
                        : null;
                    if (opacity is { } alpha)
                    {
                        renderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, false, false, null, null,
                            Vector3.One, 0f, alpha < 1f ? RiggedMaterialBlendMode.Alpha : null, alpha, Vector3.One, 0f,
                            nearest ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers);
                    }

                    pipeline.RenderView(device, view, in frame, renderers);
                    device.SetRenderTarget(null);
                    var pixels = new Color[size * size];
                    target.GetData(pixels);
                    return pixels;
                }
            }
            finally
            {
                device.SetRenderTarget(null);
                game.Components.Remove(grid);
                game.Components.Remove(renderer);
                mesh.VertexBuffer.Dispose();
                mesh.IndexBuffer.Dispose();
            }
        });
    }
}
