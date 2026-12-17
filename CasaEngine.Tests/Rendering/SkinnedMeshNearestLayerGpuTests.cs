using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0316 on a real device: a component in <see cref="SkinnedBlendLayering.NearestLayer"/> blends only its nearest layer where it covers
/// itself; <see cref="SkinnedBlendLayering.AllLayers"/> blends every layer; a transparent primitive of another component that lies behind
/// stays visible when it is sorted before the component and is hidden where the component covers it when it is sorted after. Every case
/// runs through the renderer's own transparent list and through the view's transparent queue. The scene of <see cref="SkinnedGpuScene"/>:
/// 8-bit target, white ambient and no light, so the shader colour is the vertex colour. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshNearestLayerGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    // The two quads of the layered component: the back one at the distance of the scene, the front one nearer by FrontOffset.
    private const float FrontOffset = 2.0f;

    // The quad of the other component lies behind both by OtherOffset; a centroid moved towards the camera sorts it after them.
    private const float OtherOffset = -3.0f;
    private const float NearCentroid = 12.0f;

    private static readonly Vector3 MeshColor = SkinnedGpuScene.MeshColor;

    // The other component's colour: the final tint of ADR-0295 at amount 1, so it differs from the mesh colour on the green channel.
    private static readonly Vector3 OtherColor = new(0.0f, 0.2f, 0.0f);

    [Fact]
    public void TheColourPassDepthState_TestsLessEqual_WithoutWritingDepth()
    {
        // The colour pass of a component in NearestLayer keeps DepthStencilState.DepthRead: the nearest layer passes its own depth.
        Assert.True(DepthStencilState.DepthRead.DepthBufferEnable);
        Assert.False(DepthStencilState.DepthRead.DepthBufferWriteEnable);
        Assert.Equal(CompareFunction.LessEqual, DepthStencilState.DepthRead.DepthBufferFunction);
        Assert.Equal(ColorWriteChannels.None, SkinnedMaterialCoverage.DepthOnlyBlendState.ColorWriteChannels);
    }

    [GpuFact]
    public void TwoLayersOfOneComponent_BlendBothInAllLayers_AndOnlyTheNearestInNearestLayer()
    {
        Run((renderer, device, target, frame, layered, pose) =>
        {
            foreach (var blendMode in new[] { RiggedMaterialBlendMode.Additive, RiggedMaterialBlendMode.Alpha })
            foreach (float opacity in new[] { 1.0f, 0.5f })
            foreach (var layering in new[] { SkinnedBlendLayering.AllLayers, SkinnedBlendLayering.NearestLayer })
            foreach (bool viewQueue in new[] { false, true })
            {
                SkinnedGpuScene.Begin(device, target);
                var previousBlend = device.BlendState;
                var previousDepth = device.DepthStencilState;
                renderer.AddMesh(layered, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, true, true, null, null,
                    Vector3.One, 0.0f, blendMode, opacity, Vector3.One, 0.0f, layering);
                Submit(renderer, device, frame, viewQueue);

                Assert.Same(previousBlend, device.BlendState);
                Assert.Same(previousDepth, device.DepthStencilState);
                int layers = layering == SkinnedBlendLayering.NearestLayer ? 1 : 2;
                Vector4 expected = Background();
                for (int i = 0; i < layers; i++)
                {
                    expected = Blend(blendMode, expected, MeshColor, opacity);
                }

                AssertPixel(expected, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2), blendMode != RiggedMaterialBlendMode.Alpha,
                    $"{blendMode}, opacity={opacity}, {layering}, viewQueue={viewQueue}");
            }
        });
    }

    [GpuFact]
    public void TheImplicitFadeDoesNotPutAnAuthoredBlendInItsDepthPass()
    {
        Run((renderer, device, target, frame, layered, pose) =>
        {
            layered.Meshes[0].ImportedMaterial = new RiggedModelMaterial { AlphaMode = RiggedMaterialAlphaMode.Blend };
            foreach (bool viewQueue in new[] { false, true })
            {
                SkinnedGpuScene.Begin(device, target);
                renderer.AddMesh(layered, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, true, true, null, null,
                    Vector3.One, 0f, RiggedMaterialBlendMode.Alpha, 0.5f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, true);
                Submit(renderer, device, frame, viewQueue);

                var mode = RiggedMaterialBlendMode.Alpha;
                var expected = Blend(mode, Blend(mode, Background(), MeshColor, 0.5f), MeshColor, 0.5f);
                AssertPixel(expected, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2), false, $"viewQueue={viewQueue}");
            }
        });
    }

    [GpuFact]
    public void AnotherTransparentBehind_IsVisibleWhenSortedBefore_AndHiddenWhereCoveredWhenSortedAfter()
    {
        Run((renderer, device, target, frame, layered, pose) =>
        {
            var other = SkinnedGpuScene.Quad(device, 100.0f);
            var otherModel = new RiggedModel { Meshes = new[] { other } };
            var otherPose = new LayeredPose(new SkinnedGpuScene.Pose(SkinnedGpuScene.Distance - OtherOffset));

            foreach (bool sortedAfter in new[] { false, true })
            foreach (bool viewQueue in new[] { false, true })
            {
                other.Centroid = sortedAfter ? new Vector3(0.0f, 0.0f, NearCentroid) : Vector3.Zero;
                SkinnedGpuScene.Begin(device, target);
                renderer.AddMesh(otherModel, Matrix.Identity, otherPose, SkinningModeSelection.LinearBlend, true, true, null, null,
                    OtherColor, 1.0f, RiggedMaterialBlendMode.Additive, 1.0f);
                renderer.AddMesh(layered, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, true, true, null, null,
                    Vector3.One, 0.0f, RiggedMaterialBlendMode.Additive, 1.0f, Vector3.One, 0.0f, SkinnedBlendLayering.NearestLayer);
                Submit(renderer, device, frame, viewQueue);

                // Sorted before: the other quad is drawn first and stays under the nearest layer. Sorted after: the depth written by the
                // layered component rejects it where the component covers it (ADR-0316, consequences).
                Vector4 expected = Background();
                if (!sortedAfter)
                {
                    expected = Blend(RiggedMaterialBlendMode.Additive, expected, OtherColor, 1.0f);
                }

                expected = Blend(RiggedMaterialBlendMode.Additive, expected, MeshColor, 1.0f);
                AssertPixel(expected, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2), true,
                    $"sortedAfter={sortedAfter}, viewQueue={viewQueue}");
            }
        });
    }

    private delegate void Scenario(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderTarget2D target, RenderFrame frame,
        RiggedModel layered, LayeredPose pose);

    private static void Run(Scenario scenario)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var back = SkinnedGpuScene.Quad(device, 100.0f);
                var front = SkinnedGpuScene.Quad(device, 100.0f);
                var layered = new RiggedModel { Meshes = new[] { back, front } };
                var pose = new LayeredPose(new SkinnedGpuScene.Pose());
                pose.Offsets[front] = Matrix.CreateTranslation(0.0f, 0.0f, FrontOffset);
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
                scenario(renderer, device, target, frame, layered, pose);
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static void Submit(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderFrame frame, bool viewQueue)
    {
        var stats = new RenderStats();
        if (viewQueue)
        {
            var queue = new ViewTransparentQueue();
            renderer.FlushForView(in frame, stats, queue);
            queue.Draw(device, in frame, stats);
        }
        else
        {
            renderer.Flush(in frame, stats);
        }
    }

    private static Vector4 Background() => SkinnedGpuScene.BackgroundBytes.ToVector4();

    /// <summary>One layer of colour <paramref name="colour"/> and coverage <paramref name="coverage"/> blended over <paramref name="target"/> (ADR-0292 states).</summary>
    private static Vector4 Blend(RiggedMaterialBlendMode blendMode, Vector4 target, Vector3 colour, float coverage)
    {
        var rgb = new Vector3(target.X, target.Y, target.Z);
        Vector3 premultiplied = colour * coverage;
        if (blendMode == RiggedMaterialBlendMode.Additive)
        {
            rgb = Vector3.Min(rgb + premultiplied, Vector3.One);
            return new Vector4(rgb, target.W);
        }

        // BlendState.AlphaBlend on a premultiplied output.
        rgb = premultiplied + rgb * (1.0f - coverage);
        return new Vector4(rgb, coverage + target.W * (1.0f - coverage));
    }

    private static void AssertPixel(Vector4 expected, Color actual, bool alphaKept, string label)
    {
        // Each layer is quantized to 8 bits before the next one is blended: two quantization steps of margin for two layers.
        Vector4 value = actual.ToVector4();
        bool near = MathF.Abs(expected.X - value.X) <= 2.0f * SkinnedGpuScene.Step + 1e-4f
            && MathF.Abs(expected.Y - value.Y) <= 2.0f * SkinnedGpuScene.Step + 1e-4f
            && MathF.Abs(expected.Z - value.Z) <= 2.0f * SkinnedGpuScene.Step + 1e-4f
            && MathF.Abs(expected.W - value.W) <= 2.0f * SkinnedGpuScene.Step + 1e-4f;
        Assert.True(near, $"{label}: expected {expected * 255.0f} but was {actual}");
        if (alphaKept)
        {
            Assert.Equal(SkinnedGpuScene.BackgroundBytes.A, actual.A);
        }
    }

    /// <summary>The pose of <see cref="SkinnedGpuScene.Pose"/> with a node transform per mesh, so the meshes of one model lie at different depths.</summary>
    private sealed class LayeredPose : ISkinnedMeshPoseProvider
    {
        private readonly SkinnedGpuScene.Pose _pose;

        public LayeredPose(SkinnedGpuScene.Pose pose) => _pose = pose;

        public Dictionary<RiggedModel.RiggedModelMesh, Matrix> Offsets { get; } = new();

        public Matrix[] SkinningPalette => _pose.SkinningPalette;

        public Vector4[] DualQuaternionSkinningPalette => _pose.DualQuaternionSkinningPalette;

        public bool CanUseDualQuaternionSkinning => true;

        public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration) => null;

        public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh) => Offsets.TryGetValue(mesh, out var offset) ? offset : Matrix.Identity;
    }
}
