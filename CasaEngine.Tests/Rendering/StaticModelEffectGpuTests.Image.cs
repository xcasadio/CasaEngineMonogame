using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A captured image on an effect mesh (ADR-0413): it holds display colours or linear light, is opaque or premultiplied by its coverage,
/// and is drawn by views of both colour pipelines, with the tint and the opacity of any texture.
/// </summary>
public partial class StaticModelEffectGpuTests
{
    private static readonly Vector3 ImageModulation = new(0.5f, 1f, 0.8f);
    private static readonly Vector4 ImageBackground = new(0.25f, 0.125f, 0.5f, 1f);

    private static SceneCapture Image(RenderTarget2D target, bool isLinear, bool transparent)
    {
        SceneCaptureCamera camera = SceneCaptureCamera.OfView(Vector3.Zero, 1f, 1f);
        var description = new SceneCaptureDescription("image", new Framework.Scene.World.World(), [new Entity()], in camera, 16, 16, transparent ? null : Color.Black);
        return new SceneCapture(description, null) { State = SceneCaptureState.Taken, Target = target, IsLinear = isLinear };
    }

    private static RenderTarget2D Texels(Scene scene, params Vector4[] texels)
    {
        var target = new RenderTarget2D(scene.Device, texels.Length, 1, false, SurfaceFormat.HalfVector4, DepthFormat.None);
        target.SetData(texels.Select(texel => new HalfVector4(texel)).ToArray());
        return target;
    }

    private static Vector3 Power(Vector3 color, float exponent)
        => new(MathF.Pow(color.X, exponent), MathF.Pow(color.Y, exponent), MathF.Pow(color.Z, exponent));

    // The colour the view shows for an image of this colour, over nothing.
    private static Vector3 Shown(Vector3 image, bool isLinear, bool linearView, float tintAmount)
    {
        Vector3 modulation = Vector3.Lerp(ImageModulation, new Vector3(0f, 1f, 0.5f), tintAmount);
        Vector3 display = isLinear ? Power(image, 1f / 2.2f) : image;
        return linearView ? Power(display * modulation, 2.2f) : (isLinear ? Vector3.Min(display, Vector3.One) : display) * modulation;
    }

    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnImage_IsReadInTheColoursItWasTakenIn(bool isLinear, bool linearView)
    {
        Run(scene =>
        {
            // Linear light goes above 1.
            Vector3 color = isLinear ? new Vector3(2.5f, 0.4f, 0.05f) : new Vector3(0.9f, 0.4f, 0.05f);
            using RenderTarget2D opaque = Texels(scene, new Vector4(color, 1f));
            using RenderTarget2D half = Texels(scene, new Vector4(color * 0.5f, 0.5f));
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var background = new Vector3(ImageBackground.X, ImageBackground.Y, ImageBackground.Z);
            foreach (float tint in new[] { 0f, 0.25f })
            {
                Vector3 expected = Shown(color, isLinear, linearView, tint);
                var effect = new StaticModelEffectDraw { ColorMultiplier = ImageModulation, BaseTintColor = new Vector3(0f, 1f, 0.5f), BaseTintAmount = tint };
                effect.ShowImage(Image(opaque, isLinear, transparent: false));
                AssertClose(expected, scene.Draw(material, effect, clear: ImageBackground, linear: linearView), "blended");

                effect.IsOpaque = true;
                AssertClose(expected, scene.Draw(material, effect, clear: ImageBackground, linear: linearView), "opaque surface");
                Assert.Equal((RenderQueue.Opaque, null), (effect.Resolve(material).Queue, effect.Resolve(material).ShadowMaskTexture));

                effect.IsOpaque = false;
                effect.Opacity = 0.8f;
                effect.ShowImage(Image(half, isLinear, transparent: true));
                AssertClose(expected * 0.4f + background * 0.6f, scene.Draw(material, effect, clear: ImageBackground, linear: linearView), "half covered");
            }
        });
    }

    /// <summary>What glows out of a silhouette has a colour and no coverage: it is light to add, when both are in the same colours.</summary>
    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheGlowAroundASilhouette_IsAddedInTheSameColours_AndLostAcrossThem(bool isLinear, bool linearView)
    {
        Run(scene =>
        {
            var glow = new Vector3(0.25f, 0.5f, 0.125f);
            using RenderTarget2D texels = Texels(scene, new Vector4(glow, 0f));
            var effect = new StaticModelEffectDraw { ColorMultiplier = ImageModulation, Opacity = 0.5f };
            effect.ShowImage(Image(texels, isLinear, transparent: true));

            Vector4 actual = scene.Draw(new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone }, effect, clear: ImageBackground, linear: linearView);

            Vector3 light = isLinear != linearView ? Vector3.Zero : glow * (linearView ? Power(ImageModulation, 2.2f) : ImageModulation) * 0.5f;
            AssertClose(new Vector3(ImageBackground.X, ImageBackground.Y, ImageBackground.Z) + light, actual, "glow");
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEdgeOfASilhouette_IsNeitherDarkerNorLighter(bool linear)
    {
        Run(scene =>
        {
            using RenderTarget2D texels = Texels(scene, new Vector4(0f, 1f, 0f, 1f), Vector4.Zero);
            var effect = new StaticModelEffectDraw();
            effect.ShowImage(Image(texels, linear, transparent: true));
            scene.Draw(new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.LinearClamp }, effect,
                clear: new Vector4(1f, 0f, 0f, 1f), linear: linear);
            scene.Device.SetRenderTarget(null);
            var pixels = new HalfVector4[Size * Size];
            scene.Target.GetData(pixels);

            // Green covers red: what one gains, the other loses.
            Vector4[] row = pixels.Skip(Size / 2 * Size).Take(Size).Select(pixel => pixel.ToVector4()).ToArray();
            Assert.All(row, pixel => Assert.Equal(1f, pixel.X + pixel.Y, 2));
            Assert.Contains(row, pixel => pixel.Y is > 0.1f and < 0.9f);
        });
    }

    [GpuFact]
    public void AMeshIsNotDrawn_WhileItsImageIsMissing()
    {
        Run(scene =>
        {
            using RenderTarget2D texels = Texels(scene, Vector4.One);
            SceneCapture image = Image(texels, isLinear: false, transparent: false);
            var effect = new StaticModelEffectDraw();
            Assert.True(effect.IsDrawn);

            effect.ShowImage(image);
            Assert.True(effect.IsDrawn);
            foreach (SceneCaptureState state in new[] { SceneCaptureState.Waiting, SceneCaptureState.Failed, SceneCaptureState.Lost, SceneCaptureState.Released })
            {
                image.State = state;
                Assert.False(effect.IsDrawn);
            }

            effect.ShowImage(null);
            Assert.False(effect.IsDrawn);
        });
    }

    private static void AssertClose(Vector3 expected, Vector4 actual, string because)
        => Assert.True(
            MathF.Abs(expected.X - actual.X) < 0.006f && MathF.Abs(expected.Y - actual.Y) < 0.006f && MathF.Abs(expected.Z - actual.Z) < 0.006f,
            $"{because}: {actual} for {expected}");
}
