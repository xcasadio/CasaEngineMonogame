using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The shaders of the debug views (ADR-0509) on a real device: each view paints exactly the pixels the ordinary shader paints,
/// holes of a cut-out texture included, for a static mesh, for instances and for a skinned mesh in both skinning modes.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class DebugViewShaderGpuTests
{
    private const int Size = 64;
    private const float Distance = 10.0f;
    private const float Half = 2.0f;

    private static readonly Color Background = new(0, 0, 0, 0);
    private static readonly string[] Views = { "Unlit", "Normals", "Depth", "Overdraw" };

    [GpuFact]
    public void AStaticMesh_IsPaintedWhereTheSceneDepthShaderPaintsIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Matrix world = Matrix.CreateTranslation(0.0f, 0.0f, -Distance);
            bool[] expected = Kept(rig.DrawStatic(rig.SceneDepth, "SceneDepth_Textured", world));
            AssertCutOutSquare(expected);

            foreach (string view in Views)
            {
                Assert.Equal(expected, Kept(rig.DrawStatic(rig.DebugView, $"Debug{view}", world)));
            }
        });
    }

    [GpuFact]
    public void Instances_ArePaintedWhereTheSameStaticDrawsPaintThem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Matrix[] worlds =
            {
                Matrix.CreateScale(0.5f) * Matrix.CreateTranslation(-2.0f, 1.0f, -Distance),
                Matrix.CreateScale(0.75f) * Matrix.CreateRotationZ(0.5f) * Matrix.CreateTranslation(2.0f, -1.0f, -Distance),
            };

            foreach (string view in Views)
            {
                bool[] first = Kept(rig.DrawStatic(rig.DebugView, $"Debug{view}", worlds[0]));
                bool[] second = Kept(rig.DrawStatic(rig.DebugView, $"Debug{view}", worlds[1]));
                bool[] both = first.Zip(second, static (a, b) => a || b).ToArray();
                Assert.Contains(true, both);

                Assert.Equal(both, Kept(rig.DrawInstanced($"Debug{view}_Instanced", worlds)));
            }
        });
    }

    [GpuFact]
    public void ASkinnedMesh_IsPaintedWhereItsColourTechniquePaintsIt_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string mode in new[] { string.Empty, "DualQuaternion" })
            {
                bool[] expected = Kept(rig.DrawSkinned($"RiggedModelDraw{mode}"));
                AssertCutOutSquare(expected);

                foreach (string view in Views)
                {
                    Assert.Equal(expected, Kept(rig.DrawSkinned($"RiggedModelDebug{view}{mode}")));
                }
            }
        });
    }

    // The PBR colour technique cuts on the base colour alpha too; the caller of a view says so with DebugBaseColorAlphaCut.
    [GpuFact]
    public void APbrSkinnedMeshCutByItsBaseColourAlpha_IsCutByTheViewsToo()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string mode in new[] { string.Empty, "DualQuaternion" })
            {
                bool[] expected = Kept(rig.DrawSkinned($"RiggedModelDrawPbr{mode}", baseAlpha: 0.4f));
                Assert.DoesNotContain(true, expected);

                foreach (string view in Views)
                {
                    Assert.Equal(expected, Kept(rig.DrawSkinned($"RiggedModelDebug{view}{mode}", 0.4f, baseAlphaCuts: true)));
                }
            }
        });
    }

    [GpuFact]
    public void TheNormalAndTheDepthViews_WriteTheValuesReadBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Matrix world = Matrix.CreateTranslation(0.0f, 0.0f, -Distance);
            const int Opaque = Size / 2 * Size + Size / 2 + 2;

            // The square faces +Z: its normal reads (0.5, 0.5, 1).
            Color normal = rig.DrawStatic(rig.DebugView, "DebugNormals", world)[Opaque];
            Assert.InRange(normal.R, 127, 128);
            Assert.InRange(normal.G, 127, 128);
            Assert.Equal(255, normal.B);

            // Twice the distance of the square: about half of the range.
            Color depth = rig.DrawStatic(rig.DebugView, "DebugDepth", world)[Opaque];
            Assert.InRange(depth.R, 126, 130);
        });
    }

    private static bool[] Kept(Color[] pixels) => Array.ConvertAll(pixels, static pixel => pixel != Background);

    // A square with holes: some pixels painted, and fewer than the square covers.
    private static void AssertCutOutSquare(bool[] kept)
    {
        int painted = kept.Count(static value => value);
        Assert.True(painted > 0, "Nothing was painted.");

        int left = Size, right = 0, top = Size, bottom = 0;
        for (int i = 0; i < kept.Length; i++)
        {
            if (kept[i])
            {
                left = Math.Min(left, i % Size);
                right = Math.Max(right, i % Size);
                top = Math.Min(top, i / Size);
                bottom = Math.Max(bottom, i / Size);
            }
        }

        Assert.True(painted < (right - left + 1) * (bottom - top + 1), "The cut-out left no hole.");
    }

    private sealed class Rig : IDisposable
    {
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly RenderTarget2D _target;
        private readonly Texture2D _texture;
        private readonly VertexBuffer _vertices;
        private readonly IndexBuffer _indices;
        private readonly DynamicVertexBuffer _instances;
        private readonly Effect _skin;
        private readonly CasaEngine.Framework.Rendering.Models.RiggedModel.RiggedModelMesh _skinned;
        private readonly SkinnedGpuScene.Pose _pose = new();
        private readonly Matrix _viewProjection =
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up)
            * Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f);

        public Effect DebugView { get; }

        public Effect SceneDepth { get; }

        public Rig()
        {
            var content = GpuDeviceHost.Instance.Game.Content;
            DebugView = content.Load<Effect>(BuiltInShaderCatalog.DebugViewContentName).Clone();
            SceneDepth = content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName).Clone();
            _skin = content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName).Clone();
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);

            // A checkerboard of opaque and transparent texels: the holes of a cut-out.
            _texture = new Texture2D(_device, 4, 4);
            var texels = new Color[16];
            for (int i = 0; i < texels.Length; i++)
            {
                texels[i] = (i % 4 + i / 4) % 2 == 0 ? Color.White : new Color(255, 255, 255, 0);
            }

            _texture.SetData(texels);

            VertexPositionNormalTexture[] corners =
            {
                new(new Vector3(-Half, -Half, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f)),
                new(new Vector3(-Half, Half, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f)),
                new(new Vector3(Half, Half, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f)),
                new(new Vector3(Half, -Half, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f)),
            };
            _vertices = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, corners.Length, BufferUsage.None);
            _vertices.SetData(corners);
            _indices = new IndexBuffer(_device, IndexElementSize.SixteenBits, 6, BufferUsage.None);
            _indices.SetData(new ushort[] { 0, 1, 2, 0, 2, 3 });
            _instances = new DynamicVertexBuffer(_device, InstanceData.VertexDeclaration, 8, BufferUsage.WriteOnly);
            _skinned = SkinnedGpuScene.Quad(_device, Half);
        }

        public Color[] DrawStatic(Effect effect, string technique, Matrix world)
        {
            Begin(effect, technique, world);
            _device.SetVertexBuffer(_vertices);
            _device.Indices = _indices;
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
            return Read();
        }

        public Color[] DrawInstanced(string technique, Matrix[] worlds)
        {
            var data = Array.ConvertAll(worlds, static world => InstanceData.FromMatrix(world));
            _instances.SetData(data, 0, data.Length, SetDataOptions.Discard);
            Begin(DebugView, technique, Matrix.Identity);
            _device.SetVertexBuffers(new VertexBufferBinding(_vertices), new VertexBufferBinding(_instances, 0, 1));
            _device.Indices = _indices;
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, data.Length);
            _device.SetVertexBuffer(null);
            return Read();
        }

        public Color[] DrawSkinned(string technique, float baseAlpha = 1.0f, bool baseAlphaCuts = false)
        {
            _skin.Parameters[ShaderParameterNames.Bones]?.SetValue(_pose.SkinningPalette);
            _skin.Parameters[ShaderParameterNames.BonesDualQuaternion]?.SetValue(_pose.DualQuaternionSkinningPalette);
            _skin.Parameters[ShaderParameterNames.SkinnedSourceCoverage]?.SetValue(Vector4.Zero);
            _skin.Parameters[ShaderParameterNames.SkinnedOverrideCoverage]?.SetValue(Vector4.Zero);
            _skin.Parameters[ShaderParameterNames.SkinnedDissolveAmount]?.SetValue(0.0f);
            _skin.Parameters["SkinnedFlipbookSource"]?.SetValue(Vector4.Zero);
            _skin.Parameters["DebugBaseColorAlphaCut"]?.SetValue(baseAlphaCuts ? 1.0f : 0.0f);
            Begin(_skin, technique, Matrix.Identity, baseAlpha);
            _device.SetVertexBuffer(_skinned.VertexBuffer);
            _device.Indices = _skinned.IndexBuffer;
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
            return Read();
        }

        public void Dispose()
        {
            _instances.Dispose();
            _indices.Dispose();
            _vertices.Dispose();
            _texture.Dispose();
            _target.Dispose();
            _skin.Dispose();
            SceneDepth.Dispose();
            DebugView.Dispose();
            _skinned.VertexBuffer?.Dispose();
            _skinned.IndexBuffer?.Dispose();
        }

        private void Begin(Effect effect, string technique, Matrix world, float baseAlpha = 1.0f)
        {
            _device.SetRenderTarget(_target);
            _device.Viewport = new Viewport(0, 0, Size, Size);
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SamplerStates[0] = SamplerState.PointClamp;
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Background, 1.0f, 0);

            effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(world * _viewProjection);
            effect.Parameters["World"]?.SetValue(world);
            effect.Parameters["WorldInverseTranspose"]?.SetValue(Matrix.Transpose(Matrix.Invert(world)));
            effect.Parameters["EyePosition"]?.SetValue(Vector3.Zero);
            effect.Parameters["BaseColor"]?.SetValue(new Vector4(1.0f, 1.0f, 1.0f, baseAlpha));
            effect.Parameters[ShaderParameterNames.HasBaseColorTexture]?.SetValue(1.0f);
            effect.Parameters[ShaderParameterNames.AlphaCutoff]?.SetValue(0.5f);
            effect.Parameters["DebugDepthRange"]?.SetValue(Distance * 2.0f);
            effect.Parameters["UvTransform"]?.SetValue(new Vector4(1.0f, 1.0f, 0.0f, 0.0f));
            effect.Parameters["UvWrapRect"]?.SetValue(Vector4.Zero);
            effect.Parameters["CameraOcclusionDither"]?.SetValue(Vector4.Zero);
            effect.Parameters["WarpEyeStrength"]?.SetValue(Vector4.Zero);
            effect.Parameters["WarpForwardPivot"]?.SetValue(Vector4.Zero);
            effect.Parameters["WarpViewProjRowY"]?.SetValue(Vector4.Zero);
            effect.Parameters[ShaderParameterNames.BasColorTexture]?.SetValue(_texture);

            effect.CurrentTechnique = effect.Techniques[technique];
            effect.CurrentTechnique.Passes[0].Apply();
        }

        private Color[] Read()
        {
            _device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }
    }
}
