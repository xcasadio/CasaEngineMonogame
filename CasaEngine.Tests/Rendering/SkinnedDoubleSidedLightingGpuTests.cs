using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0518: a double-sided skinned mesh is lit on the side the camera sees, whatever the device states of the draws before it, for a
/// perspective or an orthographic camera, a mirrored mesh, a render target or the back buffer. The square faces +Z; the camera looks
/// at it from the front or from behind. No light but one directional light, so a face turned away from it is black.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedDoubleSidedLightingGpuTests
{
    private const int Size = 64;

    private static readonly string[] Techniques =
    {
        "RiggedModelDraw", "RiggedModelDrawDualQuaternion", "RiggedModelDrawPbr", "RiggedModelDrawPbrDualQuaternion",
    };

    private static readonly Vector3 Centre = new(0.0f, 0.0f, -SkinnedGpuScene.Distance);

    private static readonly Matrix FrontView = Matrix.CreateLookAt(Vector3.Zero, Centre, Vector3.Up);
    private static readonly Matrix BackView = Matrix.CreateLookAt(new Vector3(0.0f, 0.0f, -2.0f * SkinnedGpuScene.Distance), Centre, Vector3.Up);
    private static readonly Matrix Perspective = Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f);
    private static readonly Matrix Orthographic = Matrix.CreateOrthographic(10.0f, 10.0f, 0.5f, 100.0f);

    /// <summary>Travels toward -Z: it lights the side of the square that faces +Z.</summary>
    private static readonly Vector3 LightOnFront = -Vector3.UnitZ;

    [GpuTheory]
    [InlineData("perspective")]
    [InlineData("orthographic")]
    [InlineData("mirrored")]
    public void TheSideTheCameraSees_IsLit_WhicheverItIs(string scene)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Matrix projection = scene == "orthographic" ? Orthographic : Perspective;
            // A mirror in X about the centre of the square: the winding flips, the geometry and the normal stay.
            Matrix world = scene == "mirrored" ? Matrix.CreateScale(-1.0f, 1.0f, 1.0f) : Matrix.Identity;
            foreach (string technique in Techniques)
            {
                foreach (bool seenFromBehind in new[] { false, true })
                {
                    Matrix view = seenFromBehind ? BackView : FrontView;
                    Vector3 towardCamera = seenFromBehind ? -Vector3.UnitZ : Vector3.UnitZ;
                    // The usual winding left on the device: under it VFACE calls the mirrored square a back face.
                    var before = RasterizerState.CullCounterClockwise;
                    float lit = rig.Level(technique, view, projection, world, -towardCamera, before: before);
                    float unlit = rig.Level(technique, view, projection, world, towardCamera, before: before);
                    Assert.True(lit > 0.05f && unlit < 0.01f,
                        $"{scene}, {technique}, behind={seenFromBehind}: {lit} under the light on the seen side, {unlit} under the other");
                }
            }
        });
    }

    [GpuFact]
    public void ASteepFaceAwayFromTheEyePointOfAnOrthographicCamera_IsStillLit()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            // The square turned 75 degrees and moved right: the eye point is behind its plane, the parallel rays of the camera are not.
            Matrix world = Matrix.CreateTranslation(-Centre) * Matrix.CreateRotationY(MathHelper.ToRadians(75.0f))
                * Matrix.CreateTranslation(Centre + new Vector3(8.0f, 0.0f, 0.0f));
            Matrix projection = Matrix.CreateOrthographic(24.0f, 24.0f, 0.5f, 100.0f);
            var view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
            int column = (int)(Size * (0.5f + 8.0f / 24.0f));
            foreach (string technique in Techniques)
            {
                float lit = rig.Level(technique, view, projection, world, LightOnFront, column);
                Assert.True(lit > 0.02f, $"{technique}: {lit}");
            }
        });
    }

    [GpuFact]
    public void TheLighting_DoesNotDependOnTheTarget_NorOnTheCullModeDrawnBefore()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in Techniques)
            {
                float reference = rig.Level(technique, FrontView, Perspective, Matrix.Identity, LightOnFront);
                Assert.True(reference > 0.05f, $"{technique}: {reference}");
                foreach (bool backBuffer in new[] { false, true })
                foreach (RasterizerState before in new[] { RasterizerState.CullClockwise, RasterizerState.CullCounterClockwise })
                foreach (bool beforeOnBackBuffer in new[] { false, true })
                {
                    rig.Level(technique, FrontView, Perspective, Matrix.Identity, LightOnFront, before: before, backBuffer: beforeOnBackBuffer);
                    float level = rig.Level(technique, FrontView, Perspective, Matrix.Identity, LightOnFront, backBuffer: backBuffer);
                    Assert.True(MathF.Abs(level - reference) < 0.02f,
                        $"{technique}, backBuffer={backBuffer}, before={before.Name} on backBuffer={beforeOnBackBuffer}: {level} against {reference}");
                }
            }
        });
    }

    [GpuFact]
    public void FacesSeenOnEdge_DrawNoNaN()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (float degrees in new[] { 89.0f, 89.9f, 90.0f, 90.1f, 91.0f })
            foreach (string technique in Techniques)
            {
                Matrix world = Matrix.CreateTranslation(-Centre) * Matrix.CreateRotationY(MathHelper.ToRadians(degrees))
                    * Matrix.CreateTranslation(Centre);
                foreach (Vector4 pixel in rig.Pixels(technique, FrontView, Orthographic, world, LightOnFront))
                {
                    Assert.True(float.IsFinite(pixel.X) && float.IsFinite(pixel.Y) && float.IsFinite(pixel.Z), $"{technique}, {degrees}: {pixel}");
                }
            }
        });
    }

    /// <summary>A clone of the skinning effect, a 64 x 64 HDR target, and the double-sided square of <see cref="SkinnedGpuScene"/>.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly Effect _effect;
        private readonly ShaderWrapper _shader;
        private readonly RenderTarget2D _target;
        private readonly Texture2D _texture;
        private readonly CasaEngine.Framework.Rendering.Models.RiggedModel.RiggedModelMesh _mesh;
        private readonly SkinnedGpuScene.Pose _pose = new();

        public Rig()
        {
            _effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName).Clone();
            _shader = new ShaderWrapper(_effect);
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _texture = new Texture2D(_device, 1, 1);
            _texture.SetData(new[] { Color.White });
            _mesh = SkinnedGpuScene.Quad(_device, 3.0f);
        }

        /// <summary>The red of the centre pixel (or of <paramref name="column"/> on the middle row).</summary>
        public float Level(string technique, Matrix view, Matrix projection, Matrix world, Vector3 lightDirection, int column = Size / 2,
            RasterizerState before = null, bool backBuffer = false)
            => Pixels(technique, view, projection, world, lightDirection, before, backBuffer)[(Size / 2) * Size + column].X;

        public Vector4[] Pixels(string technique, Matrix view, Matrix projection, Matrix world, Vector3 lightDirection,
            RasterizerState before = null, bool backBuffer = false)
        {
            _device.SetRenderTarget(backBuffer ? null : _target);
            _device.Viewport = new Viewport(0, 0, Size, Size);
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = before ?? RasterizerState.CullNone;
            _device.SamplerStates[0] = SamplerState.PointClamp;
            // The clear applies `before`, and with it the front face winding; the square itself is drawn without culling.
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1.0f, 0);
            _device.RasterizerState = RasterizerState.CullNone;

            var lighting = new LightingContext { AmbientColor = Vector3.Zero };
            lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(lightDirection, new Vector3(0.8f), Vector3.Zero));
            Matrix inverseView = Matrix.Invert(view);
            var frame = new RenderFrame(view, projection, inverseView.Translation, new Rectangle(0, 0, Size, Size)) with { Lighting = lighting };
            var context = new RenderContext { Device = _device, Frame = frame, Lighting = lighting, Environment = frame.Environment, Stats = new RenderStats() };
            new ShaderBindCache().BindGlobals(_shader, in context);
            if (technique.Contains("Pbr", StringComparison.Ordinal))
            {
                new LitPbrMaterial { BaseColor = Color.White, Roughness = 1.0f }.Bind(_shader, in context, world);
                _effect.Parameters[ShaderParameterNames.HasBaseColorTexture]?.SetValue(1.0f);
            }
            else
            {
                new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White, SpecularColor = Vector3.Zero, SpecularPower = 8.0f }
                    .Bind(_shader, in context, world);
            }

            _effect.Parameters[ShaderParameterNames.BasColorTexture]?.SetValue(_texture);
            _effect.Parameters[ShaderParameterNames.Bones]?.SetValue(_pose.SkinningPalette);
            _effect.Parameters[ShaderParameterNames.BonesDualQuaternion]?.SetValue(_pose.DualQuaternionSkinningPalette);
            _effect.Parameters[ShaderParameterNames.SkinnedSourceCoverage]?.SetValue(Vector4.Zero);
            _effect.Parameters[ShaderParameterNames.SkinnedOverrideCoverage]?.SetValue(Vector4.Zero);
            _effect.Parameters[ShaderParameterNames.SkinnedDoubleSided]?.SetValue(1.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput]?.SetValue(0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedTintAmount]?.SetValue(0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedBaseTintAmount]?.SetValue(0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedDissolveAmount]?.SetValue(0.0f);

            _effect.CurrentTechnique = _effect.Techniques[technique];
            _effect.CurrentTechnique.Passes[0].Apply();
            _device.SetVertexBuffer(_mesh.VertexBuffer);
            _device.Indices = _mesh.IndexBuffer;
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _mesh.NumberOfIndices / 3);

            var pixels = new Vector4[Size * Size];
            if (backBuffer)
            {
                var bytes = new Color[Size * Size];
                _device.GetBackBufferData(new Rectangle(0, 0, Size, Size), bytes, 0, bytes.Length);
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = bytes[i].ToVector4();
                }

                return pixels;
            }

            _device.SetRenderTarget(null);
            var halves = new HalfVector4[Size * Size];
            _target.GetData(halves);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = halves[i].ToVector4();
            }

            return pixels;
        }

        public void Dispose()
        {
            _texture.Dispose();
            _target.Dispose();
            _effect.Dispose();
            _mesh.VertexBuffer?.Dispose();
            _mesh.IndexBuffer?.Dispose();
        }
    }
}
