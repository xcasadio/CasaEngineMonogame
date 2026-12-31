using System.Reflection;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The opaque surface of an effect mesh (ADR-0568): the colours of a blended one, the queue, the depth, the depth warp and the fog of
/// the scenery, and the same cut in the colour and in the scene depth passes.
/// </summary>
public partial class StaticModelEffectGpuTests
{
    private const float NoDepth = SceneDepthPrepass.BackgroundDepth;

    // One image of the frame of Scene.Submit, with the scene depth pass of the view.
    private static (Vector4[] Colors, float[] Depths) Shoot(Scene scene, Action submit, ResolvedEnvironmentSettings? environment = null)
    {
        GraphicsDevice device = scene.Device;
        using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
        var prepass = new SceneDepthPrepass();
        device.SetRenderTarget(scene.Target);
        device.Viewport = new Viewport(0, 0, Size, Size);
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1f, 0);
        Assert.True(prepass.Activate(device, depth));
        var frame = new RenderFrame(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3f, 1f, 0.5f, 100f),
            Vector3.Zero,
            new Rectangle(0, 0, Size, Size))
        {
            Lighting = new LightingContext { AmbientColor = Vector3.One },
            SceneDepth = prepass,
        };
        if (environment is { } settings)
        {
            frame = frame with { Environment = settings };
        }

        submit();
        scene.Renderer.Flush(in frame, new RenderStats());
        prepass.Deactivate();
        device.SetRenderTarget(null);
        var colors = new HalfVector4[Size * Size];
        scene.Target.GetData(colors);
        var depths = new float[Size * Size];
        depth.GetData(depths);
        return (colors.Select(color => color.ToVector4()).ToArray(), depths);
    }

    private static void Add(Scene scene, StaticModelMesh mesh, Matrix world, StaticModelEffectDraw? effect = null)
        => scene.Renderer.AddMesh(mesh, world, Matrix.Identity, null, null, null, true, true, effect);

    private static int Pixel(int x, int y) => y * Size + x;

    // Leans the quad back: the top of the image is farther than the bottom.
    private static Matrix Ground(float scale, float distance)
        => Matrix.CreateScale(scale) * Matrix.CreateRotationX(MathHelper.ToRadians(-60f)) * Matrix.CreateTranslation(0f, 0f, -distance);

    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnOpaqueSurface_HasTheColoursOfABlendedOne_WhateverItsAlphas(bool textured, bool vertexColors)
    {
        Run(scene =>
        {
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { new Color(204, 102, 51) });
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, BasColor = textured ? texture : null };
            var effect = new StaticModelEffectDraw
            {
                ColorMultiplier = new Vector3(3f, 0.5f, 1f), BaseTintColor = new Vector3(0f, 1f, 0.5f), BaseTintAmount = 0.25f,
            };
            foreach (bool linear in new[] { false, true })
            {
                effect.IsOpaque = false;
                Vector4 blended = scene.Draw(material, effect, vertexColors ? new Color(255, 128, 64) : null, linear: linear);

                // Neither the opacity, nor the blend mode, nor the alpha of the colours is read.
                effect.IsOpaque = true;
                effect.Opacity = 0.2f;
                effect.BlendMode = RiggedMaterialBlendMode.Subtractive;
                material.DiffuseColor = new Color(255, 255, 255, 40);
                Vector4 opaque = scene.Draw(material, effect, vertexColors ? new Color(255, 128, 64, 30) : null, clear: new Vector4(0.5f), linear: linear);
                AssertColor(new Vector3(blended.X, blended.Y, blended.Z), opaque, $"linear {linear}");
                Assert.Equal(1f, opaque.W);

                effect.Opacity = 1f;
                effect.BlendMode = RiggedMaterialBlendMode.Alpha;
                material.DiffuseColor = Color.White;
            }

            StaticEffectMaterial resolved = effect.Resolve(material);
            Assert.False(resolved.CastShadows || resolved.ReceiveShadows);

            // The same draw goes back to the blended state it had.
            effect.IsOpaque = false;
            resolved = effect.Resolve(material);
            Assert.Equal((RenderQueue.Transparent, true), (resolved.Queue, resolved.IsTransparent));
            Assert.Same(DepthStencilState.DepthRead, resolved.DepthStencilState);
            Assert.Null(resolved.ShadowMaskTexture);
        });
    }

    [GpuFact]
    public void AnOpaqueGround_DoesNotCoverAFlameInFrontOfIt_FartherThanItsCentre()
    {
        Run(scene =>
        {
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            using QuadMesh ground = scene.CreateQuad(material, Color.Red);
            using QuadMesh flame = scene.CreateQuad(material, null);
            var groundDraw = new StaticModelEffectDraw();
            var flameDraw = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive, ColorMultiplier = Vector3.UnitY };

            // The ground is 10 units away at its centre and farther at the top of the image, where the flame is at 11.
            Vector4 Top(bool opaque)
            {
                groundDraw.IsOpaque = opaque;
                return Shoot(scene, () =>
                {
                    Add(scene, flame.Mesh, Matrix.CreateTranslation(0f, 4f, -11f), flameDraw);
                    Add(scene, ground.Mesh, Ground(20f, 10f), groundDraw);
                }).Colors[Pixel(Size / 2, 6)];
            }

            AssertColor(new Vector3(1f, 0f, 0f), Top(opaque: false), "a blended ground is sorted by its centre and covers the flame");
            AssertColor(new Vector3(1f, 1f, 0f), Top(opaque: true), "an opaque ground is drawn first");
        });
    }

    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void APartThatOverhangsAnother_HidesIt_WhateverTheOrderOfTheTriangles(bool nearFirst, bool textured)
    {
        Run(scene =>
        {
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, BasColor = textured ? texture : null };

            // A red sheet, and a green one half as wide, in front of it.
            var mesh = new StaticModelMesh { Name = "Overhang", Material = material };
            var vertices = new List<VertexPositionNormalTexture>();
            foreach ((float half, float z) in new[] { (1f, 0f), (0.5f, 0.2f) })
            {
                vertices.AddRange(new[] { new Vector3(-half, -half, z), new Vector3(-half, half, z), new Vector3(half, half, z), new Vector3(half, -half, z) }
                    .Select(position => new VertexPositionNormalTexture(position, Vector3.UnitZ, Vector2.Zero)));
            }

            uint[] far = [0, 1, 2, 0, 2, 3];
            uint[] near = [4, 5, 6, 4, 6, 7];
            mesh.SetData(vertices.ToArray(), nearFirst ? [.. near, .. far] : [.. far, .. near]);
            mesh.SetColors([.. Enumerable.Repeat(Color.Red, 4), .. Enumerable.Repeat(Color.Lime, 4)]);
            mesh.Initialize(scene.Device);
            using var owner = new QuadMesh { Mesh = mesh };

            (Vector4[] colors, float[] depths) = Shoot(scene, () => Add(scene, mesh, Matrix.CreateScale(5f) * Matrix.CreateTranslation(0f, 0f, -10f), new StaticModelEffectDraw { IsOpaque = true }));

            AssertColor(Lime, colors[Pixel(Size / 2, Size / 2)], "the near part");
            AssertColor(new Vector3(1f, 0f, 0f), colors[Pixel(4, Size / 2)], "the far part");
            Assert.Equal(9f, depths[Pixel(Size / 2, Size / 2)], 3);
            Assert.Equal(10f, depths[Pixel(4, Size / 2)], 3);
        });
    }

    /// <summary>The stand-in of a ground is drawn as the ground: same pixels, same depth, with the warp and the fog of the view.</summary>
    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpaqueSurface_FollowsTheDepthWarpAndTheFog_AsTheScenery(bool linear)
    {
        Run(scene =>
        {
            using Texture2D texture = Checker(scene.Device);
            var ground = new UnlitTextureMaterial
            {
                RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointWrap, BasColor = texture, Queue = RenderQueue.AlphaTest,
                Tint = new Color(200, 150, 100),
            };
            using QuadMesh quad = scene.CreateQuad(ground, null);
            ResolvedEnvironmentSettings plain = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.One) with { LinearColorActive = linear };
            ResolvedEnvironmentSettings view = plain with
            {
                FogMode = FogMode.Linear, FogColor = new Vector3(0.2f, 0.4f, 0.8f), FogStart = 2f, FogEnd = 30f, FogMaxOpacity = 1f,
                DepthWarpEnabled = true, DepthWarpPivotHeight = -2f, DepthWarpStrength = 0.04f,
            };

            var scenery = Shoot(scene, () => Add(scene, quad.Mesh, Ground(4f, 10f)), view);
            var standIn = Shoot(scene, () => Add(scene, quad.Mesh, Ground(4f, 10f), new StaticModelEffectDraw { IsOpaque = true }), view);
            var without = Shoot(scene, () => Add(scene, quad.Mesh, Ground(4f, 10f)), plain);

            Assert.Equal(scenery.Depths, standIn.Depths);
            for (int index = 0; index < scenery.Colors.Length; index++)
            {
                Assert.Equal(scenery.Depths[index] == NoDepth, standIn.Colors[index] == Vector4.Zero);
                AssertColor(new Vector3(scenery.Colors[index].X, scenery.Colors[index].Y, scenery.Colors[index].Z), standIn.Colors[index], $"pixel {index}");
            }

            // The proof discriminates: the warp moves the ground.
            Assert.NotEqual(without.Depths, scenery.Depths);
        });
    }

    // Four cells of two alphas, just under and just above the cut, repeated by the sampler.
    private static Texture2D Checker(GraphicsDevice device)
    {
        var texture = new Texture2D(device, 4, 4);
        texture.SetData(Enumerable.Range(0, 16).Select(cell => new Color(255 - cell * 10, 255, 128 + cell * 8, (cell + cell / 4) % 2 == 0 ? 127 : 128)).ToArray());
        return texture;
    }

    [GpuTheory]
    [InlineData(1f, 1f, 0f, 0f)]
    [InlineData(0.5f, 0.25f, 0.5f, 0.75f)]
    [InlineData(1f, 1f, 0.3f, -0.6f)]
    public void TheCut_IsTheSameInTheColourAndInTheDepth(float scaleX, float scaleY, float offsetX, float offsetY)
    {
        Run(scene =>
        {
            using Texture2D texture = Checker(scene.Device);
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointWrap, BasColor = texture };
            using QuadMesh quad = scene.CreateQuad(material, Color.White);
            var effect = new StaticModelEffectDraw { IsOpaque = true, UvTransform = new Vector4(scaleX, scaleY, offsetX, offsetY) };
            ResolvedEnvironmentSettings view = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.One) with { DepthWarpEnabled = true, DepthWarpPivotHeight = 0f, DepthWarpStrength = 0.03f };

            (Vector4[] colors, float[] depths) = Shoot(scene, () => Add(scene, quad.Mesh, Ground(8f, 10f), effect), view);

            Assert.Equal(colors.Select(color => color.W == 1f), depths.Select(depth => depth != NoDepth));
            Assert.InRange(depths.Count(depth => depth == NoDepth), Size * Size / 8, Size * Size * 7 / 8);
        });
    }

    /// <summary>
    /// An opaque shape hands over to an additive one that goes on with the clip where it is left, on the same step: at 60 images for 15
    /// steps per second, each image shows one of them, and the shape goes on without a jump.
    /// </summary>
    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnOpaqueMorph_HandsOverToAnAdditiveOne_OnTheSameImage(bool textured, bool interpolated)
    {
        Run(scene =>
        {
            const int handOver = 6;
            const double speed = 0.25;
            using var texture = new Texture2D(scene.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            var tracked = new VisualEffectRenderClockTests.TrackedScene(attachBody: interpolated, directorHasClock: interpolated);
            StaticModel model = MorphModels.Create(scene.Device, Color.Lime);
            ((LitDiffuseMaterial)model.Meshes[0].Material).BasColor = textured ? texture : null;
            Guid modelId = tracked.Fixture.Add(model, "slider");

            VisualEffectMeshElement Shape(int start, int? end)
            {
                VisualEffectMeshElement mesh = tracked.Mesh(start, end, new EffectAnchorData { Position = new Vector3(-3f, 0f, -10f) });
                mesh.ModelAssetId = modelId;
                mesh.Morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide, Speed = speed, StartSeconds = start * speed / 15.0 };
                return mesh;
            }

            VisualEffectMeshElement solid = Shape(0, handOver);
            solid.Surface = VisualEffectMeshSurface.Opaque;
            VisualEffectMeshElement glow = Shape(handOver, null);
            glow.Blend = RiggedMaterialBlendMode.Additive;
            tracked.Play(solid, glow);
            foreach (StaticModelSubMeshComponent sub in tracked.Fixture.Elements().SelectMany(SubMeshes))
            {
                typeof(StaticModelSubMeshComponent).GetField("_meshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sub, scene.Renderer);
            }

            tracked.Clock.Commit();
            float previous = float.NaN;
            int solidImages = 0;
            int glowImages = 0;

            // On an interpolated clock, what a step makes is drawn from the end of the interval that leads to it.
            const int firstImage = 4;
            for (int image = 1; image <= 48; image++)
            {
                if (image % 4 == 0)
                {
                    tracked.Frame(1d / 60d);
                }
                else
                {
                    tracked.Clock.Advance(1d / 60d);
                }

                (Vector4[] Colors, float[] Depths) shot = default;
                tracked.Drawn(() => shot = Shoot(scene, () =>
                {
                    foreach (Entity element in tracked.Fixture.Elements().Where(element => !element.ToBeRemoved))
                    {
                        element.Draw(0f);
                    }
                }));

                int[] covered = Enumerable.Range(0, Size * Size).Where(index => shot.Colors[index].Y > 0f).ToArray();
                if (interpolated && image < firstImage)
                {
                    Assert.Empty(covered);
                    continue;
                }

                // One shape: neither an empty image nor the light of both.
                Assert.True(covered.Length is >= 30 and <= 42, $"image {image}: {covered.Length} pixels");
                Assert.All(covered, index => AssertColor(Lime, shot.Colors[index], $"image {image}"));

                bool isSolid = shot.Depths.Any(depth => depth != NoDepth);
                Assert.True(!isSolid || glowImages == 0, $"image {image}: the opaque shape came back");
                if (isSolid)
                {
                    solidImages++;
                    Assert.Equal(covered, Enumerable.Range(0, Size * Size).Where(index => shot.Depths[index] != NoDepth));
                }
                else
                {
                    glowImages++;
                }

                // 2.5 units a second at 10 units of the eye: about 0.12 pixel an image when interpolated, 0.46 a step otherwise.
                float x = covered.Average(index => (float)(index % Size));
                Assert.True(float.IsNaN(previous) || (x >= previous && x - previous <= 1f), $"image {image}: from {previous} to {x}");
                previous = x;
            }

            // The hand-over is on the image of its step, one step later on an interpolated clock as the start is.
            Assert.Equal(interpolated ? 48 - firstImage + 1 : 48, solidImages + glowImages);
            Assert.Equal(interpolated ? handOver * 4 : handOver * 4 - 1, solidImages);
            DisposeBuffers(model);
        });
    }
}
