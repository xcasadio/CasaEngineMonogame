using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0350 on a real device: the source rectangle of a texture flipbook shows the current frame rectangle of the same texture,
/// the rest of the texture is unchanged, a model drawn with the same texture and no flipbook shows the texture as it is, and
/// the renderer leaves the region off after its flush. The quad fills the 32 x 32 target with the texture coordinates 0 to 1, so
/// pixel (x, y) reads near ((x + 0.5) / 32, (y + 0.5) / 32). The texture is 4 x 4, nearest filtering: texel (0, 0) red (the source
/// rectangle), texel (2, 0) green (the second frame), every other texel white. White ambient, no light: the shader colour is
/// the texel times the vertex colour.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshTextureFlipbookGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    // Half the side of a quad at the distance of the scene that fills a vertical field of view of 60 degrees.
    private static readonly float FillHalf = SkinnedGpuScene.Distance * MathF.Tan(MathF.PI / 6.0f);

    [GpuFact]
    public void TheRegionShowsTheCurrentFrame_TheRestAndASharedTextureStayUnchanged()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var texture = new Texture2D(device, 4, 4);
            var texels = new Color[16];
            Array.Fill(texels, Color.White);
            texels[0] = new Color(255, 0, 0, 255);
            texels[2] = new Color(0, 255, 0, 255);
            texture.SetData(texels);

            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, FillHalf);
                mesh.Texture = texture;
                mesh.TextureName = "Face";
                mesh.UseNearestFiltering = true;
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                {
                    string label = $"{mode}, pbr={pbr}";

                    // First frame: the source rectangle shows itself (red).
                    var first = Draw(renderer, device, target, model, frame, mode, pbr, new Region(new Rectangle(0, 0, 1, 1), new Point(0, 0)));
                    Assert.True(first.R > 100 && first.G < 20, $"{label}: first frame {first}");

                    // Second frame: the source rectangle shows texel (2, 0) (green); outside it the texture is unchanged.
                    var region = new Region(new Rectangle(0, 0, 1, 1), new Point(2, 0));
                    var second = Draw(renderer, device, target, model, frame, mode, pbr, region);
                    Assert.True(second.G > 50 && second.R < 20, $"{label}: second frame {second}");
                    var outside = DrawAndRead(renderer, device, target, model, frame, mode, pbr, region, 20, 20);
                    var plainOutside = DrawAndRead(renderer, device, target, model, frame, mode, pbr, null, 20, 20);
                    Assert.Equal(plainOutside, outside);
                    var besideRegion = DrawAndRead(renderer, device, target, model, frame, mode, pbr, region, 12, 4);
                    Assert.Equal(DrawAndRead(renderer, device, target, model, frame, mode, pbr, null, 12, 4), besideRegion);

                    // The same texture without a flipbook, drawn after one with it in the same flush, still shows red in the region.
                    SkinnedGpuScene.Begin(device, target);
                    renderer.AddMesh(model, Matrix.CreateTranslation(0f, 0f, -1f), new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        Vector3.One, 0f, null, 1f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, region);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        Vector3.One, 0f, null, 1f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, null);
                    renderer.Flush(frame, new RenderStats());
                    var shared = SkinnedGpuScene.ReadPixel(device, target, 4, 4);
                    Assert.True(shared.R > 100 && shared.G < 20, $"{label}: shared texture {shared}");

                    // The texture itself was never written.
                    var read = new Color[16];
                    texture.GetData(read);
                    Assert.Equal(texels, read);
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void TheFlushLeavesTheRegionOff()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var texture = new Texture2D(device, 4, 4);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, FillHalf);
                mesh.Texture = texture;
                var model = new RiggedModel { Meshes = new[] { mesh } };

                Draw(renderer, device, target, model, SkinnedGpuScene.Frame(), SkinningModeSelection.LinearBlend, false,
                    new Region(new Rectangle(1, 1, 2, 2), new Point(0, 0)));

                var effect = game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
                Assert.Equal(Vector4.Zero, effect.Parameters[ShaderParameterNames.SkinnedFlipbookSource].GetValueVector4());
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static Color Draw(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderTarget2D target, RiggedModel model,
        RenderFrame frame, SkinningModeSelection mode, bool pbr, Region region)
        => DrawAndRead(renderer, device, target, model, frame, mode, pbr, region, 4, 4);

    private static Color DrawAndRead(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderTarget2D target, RiggedModel model,
        RenderFrame frame, SkinningModeSelection mode, bool pbr, Region region, int x, int y)
    {
        SkinnedGpuScene.Begin(device, target);
        renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
            Vector3.One, 0f, null, 1f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, region);
        renderer.Flush(frame, new RenderStats());
        return SkinnedGpuScene.ReadPixel(device, target, x, y);
    }

    private sealed class Region : ISkinnedMeshTextureRegionSource
    {
        private readonly Rectangle _source;
        private readonly Point _frameOrigin;

        public Region(Rectangle source, Point frameOrigin)
        {
            _source = source;
            _frameOrigin = frameOrigin;
        }

        public bool TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin)
        {
            source = _source;
            frameOrigin = _frameOrigin;
            return true;
        }
    }
}
