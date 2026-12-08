using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The small scene shared by the skinned mesh GPU tests of ADR-0291: a 32 x 32 8-bit target cleared to a known colour, a camera looking
/// down -Z, a double-sided square on bone 0 of the vertex colour <see cref="MeshColor"/>, and a pose that puts bone 0 at (0, 0, -distance)
/// in both skinning modes.
/// </summary>
internal static class SkinnedGpuScene
{
    public const int Size = 32;
    public const float Distance = 10.0f;
    public const float Step = 1.0f / 255.0f;

    /// <summary>The colour of the mesh (vertex colour, white ambient: the shader colour).</summary>
    public static readonly Vector3 MeshColor = new(0.8f, 0.4f, 0.2f);

    /// <summary>The background, as stored bytes.</summary>
    public static readonly Color BackgroundBytes = new(204, 38, 128, 64);

    public static RenderFrame Frame() => new(
        Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
        Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f),
        Vector3.Zero,
        new Rectangle(0, 0, Size, Size));

    public static void Begin(GraphicsDevice device, RenderTarget2D target)
    {
        device.SetRenderTarget(target);
        device.Viewport = new Viewport(0, 0, Size, Size);
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.RasterizerState = RasterizerState.CullCounterClockwise;
        device.SamplerStates[0] = SamplerState.LinearClamp;
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, BackgroundBytes, 1.0f, 0);
    }

    public static Color ReadPixel(GraphicsDevice device, RenderTarget2D target, int x, int y)
    {
        device.SetRenderTarget(null);
        var pixels = new Color[Size * Size];
        target.GetData(pixels);
        return pixels[y * Size + x];
    }

    /// <summary>One quantization step, plus a margin for the float representation of the expected value.</summary>
    public static bool Near(float expected, float actual) => MathF.Abs(expected - actual) <= Step + 1e-4f;

    /// <summary>A double-sided square of 2 * <paramref name="half"/> units centred on the bone, of the vertex colour <see cref="MeshColor"/> and the vertex alpha <paramref name="vertexAlpha"/>.</summary>
    public static RiggedModel.RiggedModelMesh Quad(GraphicsDevice device, float half, float vertexAlpha = 1.0f)
    {
        var color = new Vector4(MeshColor, vertexAlpha);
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
    public sealed class Pose : ISkinnedMeshPoseProvider
    {
        public Pose(float distance = Distance)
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
