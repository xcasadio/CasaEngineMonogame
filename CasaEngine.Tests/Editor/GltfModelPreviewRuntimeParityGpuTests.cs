using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0290, the acceptance of the chantier: the glTF preview draws a model with vertex colours, an embedded image and a skeleton
/// with the same pixels as a game entity whose <see cref="SkinnedMeshComponent"/> names a <c>.model</c> of the same file, through
/// the real flush of the skinned renderer, under the same lighting. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class GltfModelPreviewRuntimeParityGpuTests
{
    private const int Size = 64;
    private const float Distance = 3.0f;
    private static readonly Color Clear = new(64, 128, 192, 255);

    [GpuFact]
    public void SpawnedPreviewEntity_DrawsItsSkinnedMeshChild()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var scope = new GltfPreviewRuntimeScope(device);
            var renderer = new SkinnedMeshRendererComponent(game);
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                scope.Game.Components.Add(renderer);
                scope.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
                var source = new Entity { Name = "Stand-in", RootComponent = new StaticModelComponent() };
                source.AddChild(new Entity
                {
                    Name = "Model",
                    RootComponent = new SkinnedMeshComponent { SkinnedMeshAssetId = GltfPreviewRuntimeScope.ModelId },
                });
                Guid entityId = scope.SaveEntity(source);

                var spawned = scope.World.SpawnEntity<Entity>(entityId);
                scope.World.Update(0f);
                var mesh = Assert.IsType<SkinnedMeshComponent>(Assert.Single(spawned.Children).RootComponent);
                Assert.Equal(GltfPreviewRuntimeScope.ModelId, mesh.SkinnedMeshAssetId);
                Assert.NotNull(mesh.SkinnedMesh?.RiggedModel);
                Color[] pixels = Render(device, renderer, target, mesh, spawned);
                Assert.Contains(pixels, pixel => pixel != Clear);
            }
            finally
            {
                scope.Game.Components.Remove(renderer);
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ThePreview_DrawsTheSamePixelsAsAGameEntity_WithTheVertexColourAndTheEmbeddedImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var scope = new GltfPreviewRuntimeScope(device);
            var renderer = new SkinnedMeshRendererComponent(game);
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            RiggedModel previewModel = null;
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                // The entities look the renderer up in the game of their world (SkinnedMeshComponent.InitializeWithWorld).
                scope.Game.Components.Add(renderer);

                // The game: an entity on the .model, which names the .glb.
                var runtimeComponent = new SkinnedMeshComponent { SkinnedMeshAssetId = GltfPreviewRuntimeScope.ModelId };
                scope.Attach(runtimeComponent);

                // The preview: the file read by the preview, drawn by the component the preview builds.
                previewModel = GltfModelPreview.Load(scope.GlbFullPath, scope.Content);
                Assert.NotNull(previewModel);
                var previewComponent = GltfModelPreview.CreateComponent(previewModel);
                scope.Attach(previewComponent);

                Color[] runtimePixels = Render(device, renderer, target, runtimeComponent);
                Color[] previewPixels = Render(device, renderer, target, previewComponent);

                Assert.NotSame(runtimeComponent.SkinnedMesh.RiggedModel, previewComponent.SkinnedMesh.RiggedModel);
                Assert.Equal(runtimePixels, previewPixels);

                // The pixels carry the colour of the data, not a neutral gray: the left half is the white texel times the reddish
                // vertex colour, the right half the blue texel times it (no red left).
                Color left = previewPixels[(Size / 2) * Size + Size / 2 - Size / 8];
                Color right = previewPixels[(Size / 2) * Size + Size / 2 + Size / 8];
                Assert.NotEqual(Clear, left);
                Assert.NotEqual(Clear, right);
                Assert.True(left.R > left.G + 40 && left.R > left.B + 40, $"left {left}");
                Assert.True(right.B > right.R + 20 && right.B > right.G, $"right {right}");
            }
            finally
            {
                scope.Game.Components.Remove(renderer);
                game.Components.Remove(renderer);
                renderer.Dispose();
                previewModel?.Dispose();
            }
        });
    }

    /// <summary>ADR-0607: in a world without light, a file marked unlit keeps its colours, in the preview as in the game.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePreview_FollowsTheUnlitMarkOfTheFile_AsTheGameDoes(bool unlit)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var scope = new GltfPreviewRuntimeScope(device, unlit);
            var renderer = new SkinnedMeshRendererComponent(game);
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            RiggedModel previewModel = null;
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                scope.Game.Components.Add(renderer);
                var runtimeComponent = new SkinnedMeshComponent { SkinnedMeshAssetId = GltfPreviewRuntimeScope.ModelId };
                scope.Attach(runtimeComponent);
                previewModel = GltfModelPreview.Load(scope.GlbFullPath, scope.Content);
                var previewComponent = GltfModelPreview.CreateComponent(previewModel);
                scope.Attach(previewComponent);

                Color[] runtimePixels = Render(device, renderer, target, runtimeComponent, ambient: 0.0f);
                Color[] previewPixels = Render(device, renderer, target, previewComponent, ambient: 0.0f);

                Assert.Equal(runtimePixels, previewPixels);
                Color left = previewPixels[(Size / 2) * Size + Size / 2 - Size / 8];
                // The left texel, 255 in red, times the vertex colour.
                Assert.True(unlit ? left.R > 200 : left.R == 0, $"{left}");
            }
            finally
            {
                scope.Game.Components.Remove(renderer);
                game.Components.Remove(renderer);
                renderer.Dispose();
                previewModel?.Dispose();
            }
        });
    }

    private static Color[] Render(GraphicsDevice device, SkinnedMeshRendererComponent renderer, RenderTarget2D target, SkinnedMeshComponent component, Entity entity = null,
        float ambient = 1.0f)
    {
        component.Position = new Vector3(0.0f, 0.0f, -Distance);
        component.Update(0.0f);

        device.SetRenderTarget(target);
        device.Viewport = new Viewport(0, 0, Size, Size);
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.RasterizerState = RasterizerState.CullCounterClockwise;
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Clear, 1.0f, 0);

        var frame = new RenderFrame(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f),
            Vector3.Zero,
            new Rectangle(0, 0, Size, Size))
        {
            Lighting = new LightingContext { AmbientColor = new Vector3(ambient) },
        };

        var stats = new RenderStats();
        if (entity == null)
        {
            component.Draw(0.0f);
        }
        else
        {
            entity.Draw(0.0f);
        }
        renderer.Flush(in frame, stats);
        Assert.True(stats.DrawCalls > 0, "the renderer drew the model");

        device.SetRenderTarget(null);
        var pixels = new Color[Size * Size];
        target.GetData(pixels);
        return pixels;
    }
}
