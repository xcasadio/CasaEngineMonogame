using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A static model drawn by an effect draw (ADR-0351 P10) through the real flush of the static renderer: no lighting, the
/// vertex colours kept, the four techniques (textured or not, with vertex colours or not), the three blend modes, the opacity,
/// the colour multiplier, the base tint, the depth read, the two faces, and the wiring from the model component to the renderer.
/// The render target is a half-float one cleared to a known colour; every case reads the centre pixel. Skipped where no device
/// can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public partial class StaticModelEffectGpuTests
{
    private const int Size = 32;
    private const float Tolerance = 0.01f;

    private static readonly Vector4 Black = new(0.0f, 0.0f, 0.0f, 1.0f);

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [GpuTheory]
    [InlineData(0.0f)]
    [InlineData(1.0f)]
    public void TheEffectDraw_HasNoLighting_AndKeepsTheVertexColours(float ambient)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, DiffuseColor = Color.White };
            var effect = new StaticModelEffectDraw();

            var drawn = scene.Draw(source, effect, vertexColor: Color.Red, ambient: ambient);
            var lit = scene.Draw(source, effectDraw: null, vertexColor: Color.Red, ambient: ambient);

            AssertColor(new Vector3(1.0f, 0.0f, 0.0f), drawn, "effect draw");
            if (ambient == 0.0f)
            {
                // The proof discriminates: the same mesh drawn lit is black without a light.
                Assert.True(lit.X < 0.1f, $"the lit draw has no light ({lit})");
            }
        });
    }

    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EachTechnique_MultipliesTheTexelTheVertexColourAndTheColourMultiplier(bool textured, bool vertexColors)
    {
        Run(scene =>
        {
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { new Color(204, 102, 51) });
            var source = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                BasColor = textured ? texture : null,
            };
            var effect = new StaticModelEffectDraw { ColorMultiplier = new Vector3(0.5f, 1.0f, 2.0f) };

            var pixel = scene.Draw(source, effect, vertexColors ? new Color(255, 128, 255) : null);

            var expected = new Vector3(0.5f, 1.0f, 2.0f);
            if (textured)
            {
                expected *= new Vector3(0.8f, 0.4f, 0.2f);
            }

            if (vertexColors)
            {
                expected *= new Vector3(1.0f, 128.0f / 255.0f, 1.0f);
            }

            // The half-float target holds values above 1.
            AssertColor(expected, pixel, $"textured {textured}, vertex colours {vertexColors}");
        });
    }

    [GpuFact]
    public void TheBlendModes_AlphaAdditiveAndSubtractive_CombineWithTheTarget()
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var background = new Vector4(0.5f, 0.5f, 0.5f, 1.0f);
            var colour = new Vector3(0.4f, 0.2f, 0.0f);
            var effect = new StaticModelEffectDraw { ColorMultiplier = colour, Opacity = 0.5f };

            effect.BlendMode = RiggedMaterialBlendMode.Alpha;
            AssertColor(colour * 0.5f + new Vector3(0.5f) * 0.5f, scene.Draw(source, effect, clear: background), "alpha");

            effect.BlendMode = RiggedMaterialBlendMode.Additive;
            AssertColor(new Vector3(0.5f) + colour * 0.5f, scene.Draw(source, effect, clear: background), "additive");

            effect.BlendMode = RiggedMaterialBlendMode.Subtractive;
            AssertColor(new Vector3(0.5f) - colour * 0.5f, scene.Draw(source, effect, clear: background), "subtractive");

        });
    }

    [GpuFact]
    public void TheOpacity_WeightsTheContribution_AndZeroDrawsNothing()
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive };
            var background = new Vector4(0.1f, 0.2f, 0.3f, 1.0f);

            foreach (float opacity in new[] { 0.0f, 0.25f, 1.0f })
            {
                effect.Opacity = opacity;
                AssertColor(new Vector3(0.1f, 0.2f, 0.3f) + new Vector3(opacity * 0.5f), scene.Draw(source, effect, clear: background, vertexColor: new Color(128, 128, 128)), $"opacity {opacity}");
            }
        });
    }

    [GpuFact]
    public void TheBaseTint_MovesTheModulationTowardsItsColour_BeforeTheTexel()
    {
        Run(scene =>
        {
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { new Color(204, 102, 51) });
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, BasColor = texture };
            var effect = new StaticModelEffectDraw { BaseTintColor = new Vector3(1.0f, 0.0f, 0.0f), BaseTintAmount = 0.0f };
            var texel = new Vector3(0.8f, 0.4f, 0.2f);

            AssertColor(texel, scene.Draw(source, effect), "amount 0");

            effect.BaseTintAmount = 0.5f;
            AssertColor(texel * new Vector3(1.0f, 0.5f, 0.5f), scene.Draw(source, effect), "amount 0.5");

            effect.BaseTintAmount = 1.0f;
            AssertColor(texel * new Vector3(1.0f, 0.0f, 0.0f), scene.Draw(source, effect), "amount 1");

            // A target above 1 brightens the texel; the vertex colour is part of the modulation that tends to the target.
            effect.BaseTintColor = new Vector3(1.5f, 1.5f, 1.5f);
            AssertColor(texel * 1.5f, scene.Draw(source, effect, vertexColor: new Color(51, 51, 51)), "target above 1");
        });
    }

    [GpuFact]
    public void TheEffectMesh_ReadsTheDepth_WithoutWritingIt()
    {
        Run(scene =>
        {
            var opaque = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                DiffuseColor = Color.White,
                EmissiveColor = new Vector3(1.0f, 0.0f, 0.0f),
                AmbientColor = Vector3.Zero,
            };
            var effectSource = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive, ColorMultiplier = new Vector3(0.0f, 0.5f, 0.0f) };

            // The effect mesh behind the opaque one is hidden by it; in front of it, it adds its colour.
            var behind = scene.DrawTwo(opaque, 10.0f, effectSource, effect, 20.0f);
            var inFront = scene.DrawTwo(opaque, 10.0f, effectSource, effect, 5.0f);

            Assert.True(behind.X > 0.5f && behind.Y < 0.01f, $"behind the opaque mesh: {behind}");
            Assert.True(inFront.X > 0.5f && MathF.Abs(inFront.Y - 0.5f) < Tolerance, $"in front of the opaque mesh: {inFront}");
        });
    }

    [GpuFact]
    public void DoubleSided_DrawsTheBackFaces_AndTheRasterizerOfTheSourceDecidesOtherwise()
    {
        Run(scene =>
        {
            // The quad faces the camera clockwise: culling clockwise faces hides it.
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullClockwise };
            var effect = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive };
            var background = new Vector4(0.1f, 0.1f, 0.1f, 1.0f);

            AssertColor(new Vector3(0.1f), scene.Draw(source, effect, clear: background), "single sided");

            effect.DoubleSided = true;
            AssertColor(new Vector3(1.1f), scene.Draw(source, effect, clear: background), "double sided");
        });
    }

    [GpuFact]
    public void TheEffectDraw_LeavesTheTargetTheViewportAndTheScissorAsItFoundThem()
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive };
            var scissor = new Rectangle(3, 4, 20, 21);
            var viewport = new Viewport(0, 0, Size, Size);
            using var quad = scene.CreateQuad(source, vertexColor: null);

            scene.Submit(
                () =>
                {
                    scene.Device.ScissorRectangle = scissor;
                    scene.Renderer.AddMesh(quad.Mesh, Scene.WorldAt(10.0f), Matrix.Identity, null, null, null, true, true, effect);
                },
                Black,
                afterFlush: () =>
                {
                    Assert.Same(scene.Target, scene.Device.GetRenderTargets()[0].RenderTarget);
                    Assert.Equal(viewport.Bounds, scene.Device.Viewport.Bounds);
                    Assert.Equal(scissor, scene.Device.ScissorRectangle);
                });
        });
    }

    [GpuTheory]
    [InlineData(RiggedMaterialBlendMode.Alpha)]
    [InlineData(RiggedMaterialBlendMode.Additive)]
    [InlineData(RiggedMaterialBlendMode.Subtractive)]
    public void TheEffectDraw_ThroughTheViewTransparentQueue_RestoresTheBlendDepthRasterizerAndSamplerStates(RiggedMaterialBlendMode blendMode)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { BlendMode = blendMode, ColorMultiplier = new Vector3(0.4f, 0.2f, 0.0f) };
            var background = new Vector4(0.5f, 0.5f, 0.5f, 1.0f);
            using var quad = scene.CreateQuad(source, vertexColor: null);

            var pixel = scene.SubmitThroughView(
                () => scene.Renderer.AddMesh(quad.Mesh, Scene.WorldAt(10.0f), Matrix.Identity, null, null, null, true, true, effect),
                background);

            // The draw happened through the queue with the blend mode of the effect draw ...
            var expected = blendMode switch
            {
                RiggedMaterialBlendMode.Additive => new Vector3(0.9f, 0.7f, 0.5f),
                RiggedMaterialBlendMode.Subtractive => new Vector3(0.1f, 0.3f, 0.5f),
                _ => new Vector3(0.4f, 0.2f, 0.0f),
            };
            AssertColor(expected, pixel, blendMode.ToString());
            Assert.True(scene.ViewStatesRestored, "the queue restored the blend, depth, rasterizer and sampler states it found");
        });
    }

    [GpuFact]
    public void TheModelComponent_PassesItsEffectDrawToTheRenderer_ThroughItsGeneratedSubMeshes()
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var model = new StaticModelComponent
            {
                EffectDraw = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive, ColorMultiplier = new Vector3(0.0f, 0.5f, 0.0f) },
            };
            var sub = new StaticModelSubMeshComponent { IsGeneratedFromModel = true };
            sub.LocalTransform.Scale = new Vector3(20.0f);
            sub.LocalTransform.Position = new Vector3(0.0f, 0.0f, -10.0f);
            model.AddChildComponent(sub);
            typeof(StaticModelSubMeshComponent)
                .GetField("_meshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(sub, scene.Renderer);

            using var mesh = scene.CreateQuad(source, vertexColor: null);
            sub.ModelMesh = mesh.Mesh;

            var withEffect = scene.Submit(() => model.Draw(0.0f), Black);
            model.EffectDraw = null;
            var withoutEffect = scene.Submit(() => model.Draw(0.0f), Black);

            AssertColor(new Vector3(0.0f, 0.5f, 0.0f), withEffect, "with the effect draw");
            // Lit without a light: black.
            Assert.True(withoutEffect.Y < 0.1f, $"without the effect draw the model is lit: {withoutEffect}");
        });
    }

    /// <summary>
    /// ADR-0384: an atlas of 2 × 4 cells of plain colours, sampled by points; the centre of the quad (UV 0.5) shows the centre of
    /// the cell the UV transform selects. The identity is drawn by the other cases of this class.
    /// </summary>
    [GpuFact]
    public void TheUvTransform_ShowsOneCellOfTheAtlas()
    {
        Run(scene =>
        {
            const int columns = 2;
            const int rows = 4;
            var colors = new Color[columns * rows];
            for (int cell = 0; cell < colors.Length; cell++)
            {
                colors[cell] = new Color(cell * 32, 255 - cell * 32, cell % 2 == 0 ? 255 : 0);
            }

            using var atlas = new Texture2D(scene.Device, columns, rows);
            atlas.SetData(colors);
            var source = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                BasColor = atlas,
                SamplerState = SamplerState.PointClamp,
                DiffuseColor = Color.White,
            };

            for (int cell = 0; cell < colors.Length; cell++)
            {
                var effect = new StaticModelEffectDraw
                {
                    UvTransform = new Vector4(1f / columns, 1f / rows, cell % columns / (float)columns, cell / columns / (float)rows),
                };
                Vector4 pixel = scene.Draw(source, effect);
                AssertColor(colors[cell].ToVector3(), pixel, $"cell {cell}");
            }
        });
    }

    /// <summary>
    /// ADR-0476: an effect plays a flipbook of 2 × 2 cells with texture tracks that show one quarter of the cell. The draw values it
    /// reaches select one texel of an atlas of 4 × 4, so a wrong order (cell first, tracks after) shows another texel.
    /// </summary>
    [GpuFact]
    public void TheUvTracksOfAnEffect_ShowTheirPartOfTheCell()
    {
        Run(scene =>
        {
            const int size = 4;
            var colors = new Color[size * size];
            for (int texel = 0; texel < colors.Length; texel++)
            {
                colors[texel] = new Color(texel * 16, 255 - texel * 16, texel % 2 == 0 ? 255 : 0);
            }

            using var atlas = new Texture2D(scene.Device, size, size);
            atlas.SetData(colors);
            var source = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                BasColor = atlas,
                SamplerState = SamplerState.PointClamp,
                DiffuseColor = Color.White,
            };

            var played = new CasaEngine.Tests.Effects.VisualEffectRenderClockTests.TrackedScene(attachBody: false);
            VisualEffectMeshElement mesh = played.Mesh(start: 0, end: null, new EffectAnchorData { Position = Vector3.Zero });
            mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 2, Rows = 2, FramesPerSecond = 1.0, StartFrame = 3 };
            var scale = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear);
            scale.AddVector2Key(0.0, new Vector2(0.5f, 0.5f));
            var offset = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear);
            offset.AddVector2Key(0.0, new Vector2(0.5f, 0f));
            mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvScale, scale));
            mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, offset));
            StaticModelEffectDraw effect = ((StaticModelComponent)played.PlayOne(mesh).RootComponent!).EffectDraw!;

            // The last cell holds the columns 2 and 3 of the rows 2 and 3; its top right quarter is the texel (3, 2).
            AssertColor(colors[2 * size + 3].ToVector3(), scene.Draw(source, effect), "texel (3, 2)");
        });
    }

    /// <summary>
    /// ADR-0414: a texture set on the draw replaces the base texture of every slot from the next draw on, an untextured slot
    /// included, at the same offset; null or a disposed texture gives the model its own look back, with one warning.
    /// </summary>
    [GpuFact]
    public void TheTextureOverride_ReplacesTheTextureOfEverySlot_UntilItIsNullOrDisposed()
    {
        Run(scene =>
        {
            using var own = new Texture2D(scene.Device, 1, 1);
            own.SetData(new[] { new Color(0, 0, 255) });
            var produced = new Texture2D(scene.Device, 2, 1);
            produced.SetData(new[] { new Color(255, 0, 0), new Color(0, 255, 0) });
            var textured = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone, BasColor = own, SamplerState = SamplerState.PointWrap, DiffuseColor = Color.White,
            };
            var untextured = new UnlitTextureMaterial { RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointWrap, Tint = Color.White };
            var effect = new StaticModelEffectDraw();
            AssertColor(new Vector3(0.0f, 0.0f, 1.0f), scene.Draw(textured, effect), "own texture");
            AssertColor(Vector3.One, scene.Draw(untextured, effect), "own colour");

            // UV 0.5 plus 0.25 then 0.75, repeated by the sampler of the model: the second texel, then the first.
            effect.TextureOverride = produced;
            foreach (MaterialBase source in new MaterialBase[] { textured, untextured })
            {
                effect.UvTransform = new Vector4(1.0f, 1.0f, 0.25f, 0.0f);
                AssertColor(new Vector3(0.0f, 1.0f, 0.0f), scene.Draw(source, effect), $"{source.GetType().Name}, offset 0.25");
                effect.UvTransform = new Vector4(1.0f, 1.0f, 0.75f, 0.0f);
                AssertColor(new Vector3(1.0f, 0.0f, 0.0f), scene.Draw(source, effect), $"{source.GetType().Name}, offset 0.75");
            }

            effect.TextureOverride = null;
            AssertColor(new Vector3(0.0f, 0.0f, 1.0f), scene.Draw(textured, effect), "null again");
            Assert.False(produced.IsDisposed);

            effect.TextureOverride = produced;
            produced.Dispose();
            var logger = new WarningLogger();
            Logs.AddLogger(logger);
            try
            {
                AssertColor(new Vector3(0.0f, 0.0f, 1.0f), scene.Draw(textured, effect), "disposed");
                AssertColor(Vector3.One, scene.Draw(untextured, effect), "disposed, untextured");
            }
            finally
            {
                Logs.Close();
            }

            Assert.Single(logger.Warnings, warning => warning.Contains("texture override", StringComparison.Ordinal));
        });
    }

    /// <summary>
    /// ADR-0384: the particle renderer keeps its own clone of the shader, taken with the values the shared shader holds, a
    /// flipbook cell included. A mesh particle binds the effect draw of its emitter, which never sets the UV transform: every
    /// bind writes the identity, so the cell of an effect mesh never reaches a particle.
    /// </summary>
    [GpuFact]
    public void AMeshParticle_BindsTheIdentityUvTransform_AfterACellOfAnEffectMesh()
    {
        Run(scene =>
        {
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, BasColor = texture };
            scene.Draw(source, new StaticModelEffectDraw { UvTransform = new Vector4(0.5f, 0.25f, 0.5f, 0.75f) });

            var particles = new ParticleRendererComponent(GpuDeviceHost.Instance.Game);
            try
            {
                particles.Initialize();
                var shader = (ShaderWrapper)typeof(ParticleRendererComponent)
                    .GetField("_meshShader", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(particles)!;
                shader.SetParameter(ShaderParameterNames.EffectUvTransform, new Vector4(0.5f, 0.25f, 0.5f, 0.75f));

                // The draw of a mesh particle: the effect draw of ParticleMeshResources, resolved and bound to the clone.
                var context = new RenderContext { Device = scene.Device, Frame = new RenderFrame { ViewProjection = Matrix.Identity } };
                new StaticModelEffectDraw().Resolve(source).Bind(shader, in context, Matrix.Identity);
                Assert.Equal(StaticModelEffectDraw.IdentityUvTransform, shader.GetParameter(ShaderParameterNames.EffectUvTransform)!.GetValueVector4());
            }
            finally
            {
                GpuDeviceHost.Instance.Game.Components.Remove(particles);
                particles.Dispose();
            }
        });
    }

    /// <summary>
    /// ADR-0397: an HDR colour is a base colour, c / k, decoded by the pipeline, times the linear intensity k = max(1, max(c)).
    /// In the legacy pipeline the decoding is the identity and the pixel is c; in the linear one 2.0 doubles the light.
    /// </summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnHdrColour_IsItsBaseColourDecoded_TimesItsIntensity(bool linear)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { ColorMultiplier = new Vector3(2.0f, 1.0f, 0.5f) };

            var pixel = scene.Draw(source, effect, linear: linear);

            AssertColor(2.0f * Decode(new Vector3(1.0f, 0.5f, 0.25f), linear), pixel, $"linear {linear}");
        });
    }

    /// <summary>ADR-0397 R2: the base tint moves the base colour towards its colour and the intensity towards 1, by the same amount.</summary>
    [GpuTheory]
    [InlineData(false, 0.0f)]
    [InlineData(false, 0.5f)]
    [InlineData(false, 1.0f)]
    [InlineData(true, 0.0f)]
    [InlineData(true, 0.5f)]
    [InlineData(true, 1.0f)]
    public void TheBaseTint_OfAnHdrColour_MovesItsIntensityTowardsOne(bool linear, float amount)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var tint = new Vector3(0.0f, 0.2f, 1.0f);
            var effect = new StaticModelEffectDraw
            {
                ColorMultiplier = new Vector3(2.0f, 1.0f, 0.5f), BaseTintColor = tint, BaseTintAmount = amount,
            };

            var pixel = scene.Draw(source, effect, linear: linear);

            var modulation = Vector3.Lerp(new Vector3(1.0f, 0.5f, 0.25f), tint, amount);
            float intensity = MathHelper.Lerp(2.0f, 1.0f, amount);
            AssertColor(intensity * Decode(modulation, linear), pixel, $"linear {linear}, amount {amount}");
            if (amount == 1.0f)
            {
                AssertColor(Decode(tint, linear), pixel, "the tint alone");
            }
        });
    }

    /// <summary>ADR-0397: in additive on the HDR target, a colour twice as large adds twice the light, in the linear pipeline too.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADoubledHdrColour_AddsTwiceTheLight_OnTheHdrTarget(bool linear)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var clear = new Vector4(0.1f, 0.1f, 0.1f, 1.0f);
            var effect = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive, ColorMultiplier = new Vector3(1.0f, 0.5f, 0.25f) };
            var once = scene.Draw(source, effect, clear: clear, linear: linear);

            effect.ColorMultiplier = new Vector3(2.0f, 1.0f, 0.5f);
            var twice = scene.Draw(source, effect, clear: clear, linear: linear);

            var background = new Vector3(clear.X, clear.Y, clear.Z);
            var added = new Vector3(once.X, once.Y, once.Z) - background;
            AssertColor(background + 2.0f * added, twice, $"linear {linear}");
            Assert.True(twice.X > 2.0f, $"above 1 on the HDR target: {twice}");
        });
    }

    /// <summary>ADR-0397: the HDR law comes before the blending, so every blend mode combines the HDR colour with the target.</summary>
    [GpuFact]
    public void TheBlendModes_CombineAnHdrColourWithTheTarget()
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var background = new Vector4(0.5f, 0.5f, 0.5f, 1.0f);
            var colour = new Vector3(1.6f, 0.8f, 0.0f);
            var effect = new StaticModelEffectDraw { ColorMultiplier = colour, Opacity = 0.25f };

            effect.BlendMode = RiggedMaterialBlendMode.Alpha;
            AssertColor(colour * 0.25f + new Vector3(0.5f) * 0.75f, scene.Draw(source, effect, clear: background), "alpha");

            effect.BlendMode = RiggedMaterialBlendMode.Additive;
            AssertColor(new Vector3(0.5f) + colour * 0.25f, scene.Draw(source, effect, clear: background), "additive");

            effect.BlendMode = RiggedMaterialBlendMode.Subtractive;
            AssertColor(new Vector3(0.5f) - colour * 0.25f, scene.Draw(source, effect, clear: background), "subtractive");
        });
    }

    /// <summary>ADR-0397: an 8-bit target clamps each channel to 1, the others keep their value.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnHdrColour_OnAnEightBitTarget_IsClampedChannelByChannel(bool linear)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw { ColorMultiplier = new Vector3(2.0f, 0.5f, 0.0f) };

            var pixel = scene.Draw(source, effect, linear: linear);

            Assert.Equal(1.0f, pixel.X);
            Assert.Equal(0.0f, pixel.Z);
            Assert.InRange(pixel.Y, 2.0f * Decode(new Vector3(0.25f), linear).Y - 0.01f, 2.0f * Decode(new Vector3(0.25f), linear).Y + 0.01f);
        }, SurfaceFormat.Color);
    }

    /// <summary>ADR-0397 R1: a mesh particle gives its HDR factor apart; its k is that of the factor, its 8-bit colour stays below 1.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheHdrFactorOfAMeshParticle_TakesItsIntensityFromTheFactorAlone(bool linear)
    {
        Run(scene =>
        {
            var source = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var colour = new Vector3(0.5f, 1.0f, 1.0f);
            var effect = new StaticModelEffectDraw { ColorMultiplier = colour, ColorIntensity = new Vector3(2.0f, 1.0f, 0.5f) };

            var pixel = scene.Draw(source, effect, linear: linear);

            AssertColor(2.0f * Decode(colour * new Vector3(1.0f, 0.5f, 0.25f), linear), pixel, $"linear {linear}");
        });
    }

    private static Vector3 Decode(Vector3 color, bool linear)
        => linear ? new Vector3(MathF.Pow(color.X, 2.2f), MathF.Pow(color.Y, 2.2f), MathF.Pow(color.Z, 2.2f)) : color;

    private static void AssertColor(Vector3 expected, Vector4 actual, string label)
    {
        Assert.True(
            MathF.Abs(expected.X - actual.X) < Tolerance && MathF.Abs(expected.Y - actual.Y) < Tolerance
            && MathF.Abs(expected.Z - actual.Z) < Tolerance,
            $"{label}: expected {expected}, got {actual}");
    }

    private static void Run(Action<Scene> body, SurfaceFormat format = SurfaceFormat.HalfVector4)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, format, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            try
            {
                body(new Scene(device, target, renderer));
            }
            finally
            {
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private sealed class QuadMesh : IDisposable
    {
        public StaticModelMesh Mesh { get; init; } = null!;

        public void Dispose()
        {
            Mesh.VertexBuffer?.Dispose();
            Mesh.IndexBuffer?.Dispose();
        }
    }

    private sealed class Scene
    {
        public Scene(GraphicsDevice device, RenderTarget2D target, StaticMeshRendererComponent renderer)
        {
            Device = device;
            Target = target;
            Renderer = renderer;
        }

        public GraphicsDevice Device { get; }

        public RenderTarget2D Target { get; }

        public StaticMeshRendererComponent Renderer { get; }

        public QuadMesh CreateQuad(MaterialBase material, Color? vertexColor)
        {
            var mesh = new StaticModelMesh { Name = "Quad", Material = material };
            var positions = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
            var uvs = new[] { new Vector2(0, 1), Vector2.Zero, new Vector2(1, 0), Vector2.One };
            mesh.SetData(
                positions.Select((p, i) => new VertexPositionNormalTexture(p, Vector3.UnitZ, uvs[i])).ToArray(),
                new uint[] { 0, 1, 2, 0, 2, 3 });
            if (vertexColor is { } color)
            {
                mesh.SetColors(Enumerable.Repeat(color, positions.Length).ToArray());
            }

            mesh.Initialize(Device);
            return new QuadMesh { Mesh = mesh };
        }

        /// <summary>One quad of the source material, drawn by the effect draw or lit, over <paramref name="clear"/>.</summary>
        public Vector4 Draw(
            MaterialBase source,
            StaticModelEffectDraw? effectDraw,
            Color? vertexColor = null,
            Vector4? clear = null,
            float ambient = 0.5f,
            bool linear = false)
        {
            using var quad = CreateQuad(source, vertexColor);
            return Submit(
                () => Renderer.AddMesh(quad.Mesh, WorldAt(10.0f), Matrix.Identity, null, null, null, true, true, effectDraw),
                clear ?? Black,
                ambient,
                linear: linear);
        }

        /// <summary>An opaque quad at one distance and an effect quad at another, in one flush.</summary>
        public Vector4 DrawTwo(MaterialBase opaque, float opaqueDistance, MaterialBase effectSource, StaticModelEffectDraw effectDraw, float effectDistance)
        {
            using var first = CreateQuad(opaque, vertexColor: null);
            using var second = CreateQuad(effectSource, vertexColor: null);
            return Submit(
                () =>
                {
                    Renderer.AddMesh(first.Mesh, WorldAt(opaqueDistance), Matrix.Identity, null, null, null, true, true, null);
                    Renderer.AddMesh(second.Mesh, WorldAt(effectDistance), Matrix.Identity, null, null, null, true, true, effectDraw);
                },
                Black,
                ambient: 0.0f);
        }

        /// <summary>
        /// Like <see cref="Submit"/>, but the transparent items go through a <see cref="ViewTransparentQueue"/> as in a view
        /// (flush, then the queue draw), after sentinel device states were set; <see cref="ViewStatesRestored"/> tells whether
        /// the queue gave them back.
        /// </summary>
        public Vector4 SubmitThroughView(Action submit, Vector4 clear)
        {
            var blend = BlendState.NonPremultiplied;
            var depth = DepthStencilState.None;
            var rasterizer = RasterizerState.CullClockwise;
            var sampler0 = SamplerState.PointWrap;
            var sampler1 = SamplerState.LinearWrap;
            var queue = new ViewTransparentQueue();
            Renderer.ViewTransparentQueue = queue;
            try
            {
                return Submit(
                    submit,
                    clear,
                    ambient: 0.0f,
                    afterFlush: () =>
                    {
                        Device.BlendState = blend;
                        Device.DepthStencilState = depth;
                        Device.RasterizerState = rasterizer;
                        Device.SamplerStates[0] = sampler0;
                        Device.SamplerStates[1] = sampler1;
                        var frame = new RenderFrame(
                            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
                            Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f),
                            Vector3.Zero,
                            new Rectangle(0, 0, Size, Size))
                        {
                            Lighting = new LightingContext { AmbientColor = Vector3.Zero },
                        };
                        queue.Draw(Device, in frame, new RenderStats());
                        ViewStatesRestored =
                            ReferenceEquals(blend, Device.BlendState)
                            && ReferenceEquals(depth, Device.DepthStencilState)
                            && ReferenceEquals(rasterizer, Device.RasterizerState)
                            && ReferenceEquals(sampler0, Device.SamplerStates[0])
                            && ReferenceEquals(sampler1, Device.SamplerStates[1]);
                    });
            }
            finally
            {
                Renderer.ViewTransparentQueue = null;
            }
        }

        public bool ViewStatesRestored { get; private set; }

        public Vector4 Submit(Action submit, Vector4 clear, float ambient = 0.5f, Action? afterFlush = null, bool linear = false)
        {
            Device.SetRenderTarget(Target);
            Device.Viewport = new Viewport(0, 0, Size, Size);
            Device.BlendState = BlendState.Opaque;
            Device.DepthStencilState = DepthStencilState.Default;
            Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, clear, 1.0f, 0);

            var view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
            var projection = Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f);
            var frame = new RenderFrame(view, projection, Vector3.Zero, new Rectangle(0, 0, Size, Size))
            {
                Lighting = new LightingContext { AmbientColor = new Vector3(ambient) },
            };
            frame = frame with { Environment = frame.Environment with { LinearColorActive = linear } };
            submit();
            Renderer.Flush(in frame, new RenderStats());
            afterFlush?.Invoke();

            Device.SetRenderTarget(null);
            if (Target.Format == SurfaceFormat.Color)
            {
                var bytes = new Color[Size * Size];
                Target.GetData(bytes);
                return bytes[(Size / 2) * Size + Size / 2].ToVector4();
            }

            var pixels = new HalfVector4[Size * Size];
            Target.GetData(pixels);
            return pixels[(Size / 2) * Size + Size / 2].ToVector4();
        }

        public static Matrix WorldAt(float distance)
            => Matrix.CreateScale(20.0f) * Matrix.CreateTranslation(0.0f, 0.0f, -distance);
    }
}
