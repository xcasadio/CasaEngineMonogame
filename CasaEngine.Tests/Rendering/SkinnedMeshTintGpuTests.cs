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
/// ADR-0291 on a real device: the tint of a skinned mesh moves the final colour of every pixel towards the tint colour,
/// <c>lerp(colour, tint, amount)</c>, before the premultiplication by the alpha. Checked on the renderer (its own list, and the
/// transparent queue of a view) in both skinning modes and both materials, on an opaque, a blended and a legacy (no imported
/// material) mesh. The target is 8-bit (<see cref="SurfaceFormat.Color"/>). The lighting is a white ambient and no light, so the
/// shader colour is the vertex colour. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshTintGpuTests
{
    private const int Size = 32;
    private const float Distance = 10.0f;
    private const float Alpha = 0.5f;
    private const float Step = 1.0f / 255.0f;

    private static readonly Vector3 MeshColor = new(0.8f, 0.4f, 0.2f);
    private static readonly Vector3 TintColor = new(0.1f, 0.9f, 0.5f);
    private static readonly Color BackgroundBytes = new(204, 38, 128, 64);

    private enum Kind
    {
        Legacy,
        Opaque,
        Blend,
    }

    [GpuFact]
    public void TheTint_MovesTheFinalColourTowardsTheTintColour_OnEveryPath()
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
                var mesh = Quad(device, 100.0f);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (var kind in new[] { Kind.Legacy, Kind.Opaque, Kind.Blend })
                foreach (bool viewQueue in new[] { false, true })
                foreach (float amount in new[] { 0.0f, 0.5f, 1.0f })
                {
                    mesh.ImportedMaterial = Material(kind);
                    Begin(device, target);
                    var previousBlend = device.BlendState;
                    var previousDepth = device.DepthStencilState;
                    var stats = new RenderStats();
                    renderer.AddMesh(model, Matrix.Identity, new TestPose(Distance), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        TintColor, amount, null, 1.0f);
                    Submit(renderer, device, frame, stats, viewQueue);

                    Assert.Same(previousBlend, device.BlendState);
                    Assert.Same(previousDepth, device.DepthStencilState);
                    AssertColour(kind, amount, ReadPixel(device, target, Size / 2, Size / 2), $"{mode}, pbr={pbr}, {kind}, viewQueue={viewQueue}, amount={amount}");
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
    public void ATintAmountOfZero_GivesTheSameBytesAsTheMeshWithoutTint()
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
                var mesh = Quad(device, 100.0f);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (var kind in new[] { Kind.Legacy, Kind.Opaque, Kind.Blend })
                {
                    mesh.ImportedMaterial = Material(kind);

                    Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new TestPose(Distance), mode, true, true, null, pbr ? new LitPbrMaterial() : null);
                    Submit(renderer, device, frame, new RenderStats(), viewQueue: false);
                    var without = ReadPixel(device, target, Size / 2, Size / 2);

                    Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new TestPose(Distance), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        TintColor, 0.0f, null, 1.0f);
                    Submit(renderer, device, frame, new RenderStats(), viewQueue: false);
                    var withZero = ReadPixel(device, target, Size / 2, Size / 2);

                    Assert.Equal(without, withZero);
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
    public void ATintedComponent_DoesNotChangeTheNextOne()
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
                // Two small quads side by side: the left one tinted, the right one not, drawn in this order by the same flush.
                var left = Quad(device, 2.0f);
                var right = Quad(device, 2.0f);
                left.ImportedMaterial = Material(Kind.Opaque);
                right.ImportedMaterial = Material(Kind.Opaque);
                var leftModel = new RiggedModel { Meshes = new[] { left } };
                var rightModel = new RiggedModel { Meshes = new[] { right } };
                var frame = Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                {
                    Begin(device, target);
                    renderer.AddMesh(leftModel, Matrix.CreateTranslation(-3.0f, 0.0f, 0.0f), new TestPose(Distance), mode, true, true, null,
                        pbr ? new LitPbrMaterial() : null, TintColor, 1.0f, null, 1.0f);
                    renderer.AddMesh(rightModel, Matrix.CreateTranslation(3.0f, 0.0f, 0.0f), new TestPose(Distance), mode, true, true, null,
                        pbr ? new LitPbrMaterial() : null);
                    Submit(renderer, device, frame, new RenderStats(), viewQueue: false);

                    var tinted = ReadPixel(device, target, 8, Size / 2);
                    var plain = ReadPixel(device, target, 24, Size / 2);
                    AssertRgb(TintColor, tinted, $"{mode}, pbr={pbr}, tinted component");
                    AssertRgb(MeshColor, plain, $"{mode}, pbr={pbr}, component after the tinted one");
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
    public void TheImmediateDraw_IsNotTinted_EvenWhenTheEffectWasLeftTinted()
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
            shader.SetParameter(ShaderParameterNames.SkinnedTintColor, TintColor);
            shader.SetParameter(ShaderParameterNames.SkinnedTintAmount, 1.0f);

            using var white = new Texture2D(device, 1, 1);
            white.SetData(new[] { Color.White });
            var mesh = Quad(device, 100.0f);
            mesh.Texture = white;
            mesh.ImportedMaterial = Material(Kind.Opaque);
            var model = new RiggedModel { Effect = effect, Meshes = new[] { mesh } };
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -Distance);
            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                model.SkinningMode = mode;
                Begin(device, target);
                model.Draw(device, Matrix.Identity, frame.ViewProjection);
                AssertRgb(MeshColor, ReadPixel(device, target, Size / 2, Size / 2), $"immediate {mode}");
            }
        });
    }

    private static void Submit(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderFrame frame, RenderStats stats, bool viewQueue)
    {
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

    private static void AssertColour(Kind kind, float amount, Color actual, string label)
    {
        Vector3 tinted = Vector3.Lerp(MeshColor, TintColor, amount);
        Vector4 background = BackgroundBytes.ToVector4();
        var backgroundRgb = new Vector3(background.X, background.Y, background.Z);
        if (kind == Kind.Blend)
        {
            // The tint comes before the premultiplication: dst' = tinted * a + dst * (1 - a).
            Vector3 expected = tinted * Alpha + backgroundRgb * (1.0f - Alpha);
            AssertRgb(expected, actual, label);
            Assert.True(Near(Alpha + background.W * (1.0f - Alpha), actual.A / 255.0f), $"{label}: alpha {actual.A}");
        }
        else
        {
            AssertRgb(tinted, actual, label);
        }
    }

    private static void AssertRgb(Vector3 expected, Color actual, string label)
    {
        Vector4 value = actual.ToVector4();
        Assert.True(Near(expected.X, value.X) && Near(expected.Y, value.Y) && Near(expected.Z, value.Z),
            $"{label}: expected RGB {expected * 255.0f} but was {actual}");
    }

    // One quantization step, plus a margin for the float representation of the expected value.
    private static bool Near(float expected, float actual) => MathF.Abs(expected - actual) <= Step + 1e-4f;

    private static RiggedModelMaterial Material(Kind kind) => kind switch
    {
        Kind.Legacy => null,
        Kind.Opaque => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Opaque,
            BaseColorFactor = Vector4.One,
        },
        _ => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Blend,
            BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, Alpha),
        },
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

    private static Color ReadPixel(GraphicsDevice device, RenderTarget2D target, int x, int y)
    {
        device.SetRenderTarget(null);
        var pixels = new Color[Size * Size];
        target.GetData(pixels);
        return pixels[y * Size + x];
    }

    /// <summary>A double-sided square of 2 * <paramref name="half"/> units centred on the bone, of the vertex colour <see cref="MeshColor"/>.</summary>
    private static RiggedModel.RiggedModelMesh Quad(GraphicsDevice device, float half)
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
                Vertex(-half, -half, 0.0f, 1.0f), Vertex(-half, half, 0.0f, 0.0f),
                Vertex(half, half, 1.0f, 0.0f), Vertex(half, -half, 1.0f, 1.0f),
            },
            Indices = new[] { 0, 1, 2, 0, 2, 3 },
            IsDoubleSided = true,
            Centroid = Vector3.Zero,
        };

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

            DualQuaternionSkinningPalette[1] = new Vector4(0.0f, 0.0f, -distance * 0.5f, 0.0f);
        }

        public Matrix[] SkinningPalette { get; }

        public Vector4[] DualQuaternionSkinningPalette { get; }

        public bool CanUseDualQuaternionSkinning => true;

        public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration) => null;

        public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh) => Matrix.Identity;
    }
}
