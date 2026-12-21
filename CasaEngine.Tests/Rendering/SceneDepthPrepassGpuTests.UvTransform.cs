using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The texture coordinate transform of the static mesh materials (ADR-0324) on a real device: the five effects declare
/// <c>UvTransform</c> (a float4; the build of the tests, DesktopGL, does not keep its HLSL initial value, which reads (0, 0, 0, 0):
/// every draw must write it, as the material binds and the draw sites do), the colour pass and the depth pre-pass draw a render item with its
/// transform (an offset of half the texture swaps the two halves of a two-texel texture, in colour and in the alpha-test cut-out),
/// the shadow pass writes it, and a material bind gives the identity back.
/// </summary>
public partial class SceneDepthPrepassGpuTests
{
    private static readonly MaterialUvTransform HalfTurn = new(Vector2.One, new Vector2(0.5f, 0.0f));

    [GpuTheory]
    [InlineData(BuiltInShaderCatalog.LitForwardContentName)]
    [InlineData(BuiltInShaderCatalog.LitPbrContentName)]
    [InlineData(BuiltInShaderCatalog.UnlitTextureContentName)]
    [InlineData(BuiltInShaderCatalog.SceneDepthContentName)]
    [InlineData(BuiltInShaderCatalog.ShadowDepthContentName)]
    public void EveryStaticMeshEffect_DeclaresTheUvTransformAsAFloat4(string contentName)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(contentName);

            var parameter = effect.Parameters[ShaderParameterNames.UvTransform];
            Assert.NotNull(parameter);
            Assert.Equal(EffectParameterClass.Vector, parameter.ParameterClass);
            Assert.Equal(EffectParameterType.Single, parameter.ParameterType);
            Assert.Equal(4, parameter.ColumnCount);
        });
    }

    [GpuFact]
    public void TheColourPass_DrawsTheItemWithItsTransform_AndTheMaterialBindGivesTheIdentityBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.UnlitTextureContentName);
            var shader = new ShaderWrapper(effect);
            var selector = new RenderShaderSelector(shader);

            // Left texel red, right texel green, point sampling with wrap: the left half of the screen reads red without transform.
            using var texture = new Texture2D(rig.Device, 2, 1);
            texture.SetData(new[] { new Color(255, 0, 0, 255), new Color(0, 255, 0, 255) });
            var material = new UnlitTextureMaterial
            {
                BasColor = texture,
                RasterizerState = RasterizerState.CullNone,
                SamplerState = SamplerState.PointWrap,
            };
            var quad = rig.Quad(material, left: false);

            Vector4[] Draw(MaterialUvTransform transform)
            {
                rig.Begin();
                rig.Prepass.Deactivate();
                var item = rig.StaticItem(quad, material, 20.0f);
                item.UvTransform = transform;
                var context = rig.Context(rig.Stats);
                context.Lighting = new LightingContext();
                new OpaquePass().Execute(context, new List<RenderItem> { item }, new RenderStateCache(), new ShaderBindCache(), selector);
                rig.Device.SetRenderTarget(null);
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                int row = Size / 2;
                return new[] { pixels[row * Size + Size / 4].ToVector4(), pixels[row * Size + 3 * Size / 4].ToVector4() };
            }

            var identity = Draw(MaterialUvTransform.Identity);
            var shifted = Draw(HalfTurn);
            _output.WriteLine($"Identity: left {identity[0]}, right {identity[1]}; offset 0.5: left {shifted[0]}, right {shifted[1]}.");

            Assert.True(identity[0].X > 0.9f && identity[0].Y < 0.1f, "left is red without transform");
            Assert.True(identity[1].Y > 0.9f && identity[1].X < 0.1f, "right is green without transform");
            Assert.True(shifted[0].Y > 0.9f && shifted[0].X < 0.1f, "left is green with the offset");
            Assert.True(shifted[1].X > 0.9f && shifted[1].Y < 0.1f, "right is red with the offset");
            Assert.Equal(HalfTurn.ScaleOffset, effect.Parameters[ShaderParameterNames.UvTransform]!.GetValueVector4());

            // A material bind (the path of a draw that is not a render item) writes the identity.
            var context = rig.Context(rig.Stats);
            material.Bind(shader, in context, Matrix.Identity);
            Assert.Equal(MaterialUvTransform.IdentityScaleOffset, effect.Parameters[ShaderParameterNames.UvTransform]!.GetValueVector4());
        });
    }

    [GpuFact]
    public void TheDepthPrepassCutOut_FollowsTheTransformOfTheItem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            // Left texel opaque, right texel transparent. With the offset of half the texture, the left half reads the transparent
            // texel and the right half wraps to the opaque one: the hole moves to the left.
            using var texture = new Texture2D(rig.Device, 2, 1);
            texture.SetData(new[] { new Color(255, 255, 255, 255), new Color(255, 255, 255, 0) });
            var material = new LitDiffuseMaterial
            {
                Queue = RenderQueue.AlphaTest,
                AlphaCutoff = 0.5f,
                BasColor = texture,
                RasterizerState = RasterizerState.CullNone,
                SamplerState = SamplerState.PointWrap,
            };

            rig.Begin();
            var item = rig.StaticItem(rig.Quad(material, left: false), material, 20.0f);
            item.UvTransform = HalfTurn;
            rig.RunStaticPass(new List<RenderItem> { item });

            var depth = rig.ReadDepth();
            int row = Size / 2;
            float left = depth[row * Size + Size / 4];
            float right = depth[row * Size + 3 * Size / 4];
            _output.WriteLine($"Shifted cut-out: left {left}, right {right}.");
            Assert.Equal(Background, left);
            Assert.True(MathF.Abs(right - 20.0f) <= 0.2f, $"right reads {right}");
            var sceneDepthEffect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName);
            Assert.Equal(HalfTurn.ScaleOffset, sceneDepthEffect.Parameters[ShaderParameterNames.UvTransform]!.GetValueVector4());
        });
    }

    [GpuFact]
    public void TheShadowPass_WritesTheTransformOfTheCaster()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.ShadowDepthContentName);
            var pass = new ShadowPass { ShadowShader = new ShaderWrapper(effect) };
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var transform = new MaterialUvTransform(new Vector2(2.0f, 3.0f), new Vector2(0.25f, 0.75f));

            rig.Begin();
            var shadowRig = CreateShadowRig(rig, 0.0f);
            var item = WallItem(rig, rig.Quad(material, left: true), material, 20.0f);
            item.UvTransform = transform;
            pass.Execute(shadowRig.Context, new List<RenderItem> { item }, new RenderStateCache(), new ShaderBindCache(), null!);

            Assert.Equal(transform.ScaleOffset, effect.Parameters[ShaderParameterNames.UvTransform]!.GetValueVector4());
        });
    }
}
