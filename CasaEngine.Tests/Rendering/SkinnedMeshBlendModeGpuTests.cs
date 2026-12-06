using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0288 on a real device: an imported <c>BLEND</c> material whose blend mode is additive or subtractive gives, per channel,
/// <c>background + rgb * a</c> bounded at 1 and <c>background - rgb * a</c> bounded at 0, and keeps the alpha of the target; an
/// alpha material keeps its former result. Checked on the renderer (its own transparent list, and the transparent queue of a view
/// through <c>DrawTransparent</c>) in both skinning modes and both materials, and on the immediate draw of <see cref="RiggedModel"/>.
/// The target is 8-bit (<see cref="SurfaceFormat.Color"/>) so that the bounds are those of the blender. The lighting is a white
/// ambient and no light, so the shader colour is the vertex colour. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshBlendModeGpuTests
{
    private const int Size = 32;
    private const float Distance = 10.0f;
    private const float Alpha = 0.5f;
    private const float Step = 1.0f / 255.0f;

    // The colour of the mesh (vertex colour, white ambient: the shader colour) and the background, as stored bytes.
    private static readonly Vector3 MeshColor = new(0.8f, 0.4f, 0.2f);
    private static readonly Color BackgroundBytes = new(204, 38, 128, 64);

    [GpuFact]
    public void TheRenderer_AddsOrSubtractsThePremultipliedColour_AndKeepsTheTargetAlpha()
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
                var mesh = Quad(device);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (bool viewQueue in new[] { false, true })
                foreach (var blendMode in new[] { RiggedMaterialBlendMode.Alpha, RiggedMaterialBlendMode.Additive, RiggedMaterialBlendMode.Subtractive })
                {
                    mesh.ImportedMaterial = Material(blendMode);
                    Begin(device, target);
                    var previousBlend = device.BlendState;
                    var previousDepth = device.DepthStencilState;
                    var stats = new RenderStats();
                    renderer.AddMesh(model, Matrix.Identity, new TestPose(Distance), mode, true, true, null, pbr ? new LitPbrMaterial() : null);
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

                    Assert.Same(previousBlend, device.BlendState);
                    Assert.Same(previousDepth, device.DepthStencilState);
                    AssertBlended(blendMode, ReadCentre(device, target), $"{mode}, pbr={pbr}, viewQueue={viewQueue}, {blendMode}");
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
    public void TheImmediateDraw_AddsOrSubtractsThePremultipliedColour_AndKeepsTheTargetAlpha()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            var frame = Frame();
            var context = new RenderContext
            {
                Device = device,
                Frame = frame,
                Lighting = new LightingContext { AmbientColor = Vector3.One },
                Stats = new RenderStats(),
            };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);

            // The immediate draw skips a mesh without a texture when no renderer has set RiggedModel.DefaultTexture: bind a white one.
            using var white = new Texture2D(device, 1, 1);
            white.SetData(new[] { Color.White });
            var mesh = Quad(device);
            mesh.Texture = white;
            var model = new RiggedModel { Effect = effect, Meshes = new[] { mesh } };
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -Distance);
            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            foreach (var blendMode in new[] { RiggedMaterialBlendMode.Alpha, RiggedMaterialBlendMode.Additive, RiggedMaterialBlendMode.Subtractive })
            {
                model.SkinningMode = mode;
                mesh.ImportedMaterial = Material(blendMode);
                Begin(device, target);
                var previousBlend = device.BlendState;
                var previousDepth = device.DepthStencilState;
                model.Draw(device, Matrix.Identity, frame.ViewProjection);

                Assert.Same(previousBlend, device.BlendState);
                Assert.Same(previousDepth, device.DepthStencilState);
                AssertBlended(blendMode, ReadCentre(device, target), $"immediate {mode}, {blendMode}");
            }
        });
    }

    private static void AssertBlended(RiggedMaterialBlendMode blendMode, Color actual, string label)
    {
        Vector4 background = BackgroundBytes.ToVector4();
        var backgroundRgb = new Vector3(background.X, background.Y, background.Z);
        Vector3 premultiplied = MeshColor * Alpha;
        Vector3 expected;
        float expectedAlpha;
        switch (blendMode)
        {
            case RiggedMaterialBlendMode.Additive:
                expected = Vector3.Min(backgroundRgb + premultiplied, Vector3.One);
                expectedAlpha = background.W;
                break;
            case RiggedMaterialBlendMode.Subtractive:
                expected = Vector3.Max(backgroundRgb - premultiplied, Vector3.Zero);
                expectedAlpha = background.W;
                break;
            default:
                // BlendState.AlphaBlend on a premultiplied output, as before ADR-0288.
                expected = premultiplied + backgroundRgb * (1.0f - Alpha);
                expectedAlpha = Alpha + background.W * (1.0f - Alpha);
                break;
        }

        Vector4 value = actual.ToVector4();
        Assert.True(Near(expected.X, value.X) && Near(expected.Y, value.Y) && Near(expected.Z, value.Z),
            $"{label}: expected RGB {expected * 255.0f} but was {actual}");
        Assert.True(Near(expectedAlpha, value.W), $"{label}: expected alpha {expectedAlpha * 255.0f} but was {actual.A}");
        if (blendMode != RiggedMaterialBlendMode.Alpha)
        {
            // The target alpha is kept exactly, not only within the tolerance.
            Assert.Equal(BackgroundBytes.A, actual.A);
        }
    }

    // One quantization step, plus a margin for the float representation of the expected value.
    private static bool Near(float expected, float actual) => MathF.Abs(expected - actual) <= Step + 1e-4f;

    private static RiggedModelMaterial Material(RiggedMaterialBlendMode blendMode) => new()
    {
        AlphaMode = RiggedMaterialAlphaMode.Blend,
        BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, Alpha),
        BlendMode = blendMode,
    };

    private static RenderFrame Frame() => new(
        Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
        Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f),
        Vector3.Zero,
        new Rectangle(0, 0, Size, Size));

    private static void Begin(GraphicsDevice device, RenderTarget2D target)
    {
        device.SetRenderTarget(target);
        device.Viewport = new Viewport(0, 0, Size, Size);
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.RasterizerState = RasterizerState.CullCounterClockwise;
        device.SamplerStates[0] = SamplerState.LinearClamp;
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, BackgroundBytes, 1.0f, 0);
    }

    private static Color ReadCentre(GraphicsDevice device, RenderTarget2D target)
    {
        device.SetRenderTarget(null);
        var pixels = new Color[Size * Size];
        target.GetData(pixels);
        return pixels[(Size / 2) * Size + Size / 2];
    }

    /// <summary>A double-sided quad of 200 x 200 units centred on the bone, of the vertex colour <see cref="MeshColor"/>.</summary>
    private static RiggedModel.RiggedModelMesh Quad(GraphicsDevice device)
    {
        var color = new Vector4(MeshColor, 1.0f);
        VertexPositionTextureNormalTangentWeights Vertex(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x, y, 0.0f),
            Color = color,
            Normal = Vector3.UnitZ,
            TextureCoordinate = new Vector2(u, v),
            Tangent = Vector3.UnitX,
            BiTangent = Vector3.UnitY,
            BlendIndices = Vector4.Zero,
            BlendWeights = new Vector4(1.0f, 0.0f, 0.0f, 0.0f),
        };

        var mesh = new RiggedModel.RiggedModelMesh
        {
            Vertices = new[]
            {
                Vertex(-100.0f, -100.0f, 0.0f, 1.0f), Vertex(-100.0f, 100.0f, 0.0f, 0.0f),
                Vertex(100.0f, 100.0f, 1.0f, 0.0f), Vertex(100.0f, -100.0f, 1.0f, 1.0f),
            },
            Indices = new[] { 0, 1, 2, 0, 2, 3 },
            IsDoubleSided = true,
            Centroid = Vector3.Zero,
        };

        // 16-bit indices, as the other skinned GPU tests build them; the mesh keeps valid buffers of the same device.
        var vertexBuffer = new VertexBuffer(device, VertexPositionTextureNormalTangentWeights.VertexDeclaration, mesh.Vertices.Length, BufferUsage.None);
        vertexBuffer.SetData(mesh.Vertices);
        var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, mesh.Indices.Length, BufferUsage.None);
        indexBuffer.SetData(Array.ConvertAll(mesh.Indices, static index => (ushort)index));
        SetPrivateProperty(mesh, "VertexBuffer", vertexBuffer);
        SetPrivateProperty(mesh, "IndexBuffer", indexBuffer);
        return mesh;
    }

    private static void SetPrivateProperty(object target, string name, object value)
    {
        target.GetType().GetProperty(name)!.GetSetMethod(nonPublic: true)!.Invoke(target, new[] { value });
    }

    /// <summary>A skinned pose that puts bone 0 at (0, 0, -distance) in both skinning modes, with a rigid palette elsewhere.</summary>
    private sealed class TestPose : ISkinnedMeshPoseProvider
    {
        public TestPose(float distance)
        {
            SkinningPalette = new Matrix[128];
            for (int i = 0; i < SkinningPalette.Length; i++)
            {
                SkinningPalette[i] = Matrix.Identity;
            }

            SkinningPalette[0] = Matrix.CreateTranslation(0.0f, 0.0f, -distance);

            DualQuaternionSkinningPalette = new Vector4[256];
            for (int i = 0; i < 128; i++)
            {
                DualQuaternionSkinningPalette[i * 2] = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
                DualQuaternionSkinningPalette[i * 2 + 1] = Vector4.Zero;
            }

            // A translation t is the dual part (t / 2, 0) of a unit real part (0, 0, 0, 1).
            DualQuaternionSkinningPalette[1] = new Vector4(0.0f, 0.0f, -distance * 0.5f, 0.0f);
        }

        public Matrix[] SkinningPalette { get; }

        public Vector4[] DualQuaternionSkinningPalette { get; }

        public bool CanUseDualQuaternionSkinning => true;

        public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration) => null;

        public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh) => Matrix.Identity;
    }
}
