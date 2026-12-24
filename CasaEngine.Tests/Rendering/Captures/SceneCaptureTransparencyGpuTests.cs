using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// The coverage of a capture with a transparent background (ADR-0413): measured on the colours, so the alpha the materials write does
/// not count. The camera looks down from y = 10, one pixel is one unit, x goes right and -z goes to the top of the image.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class SceneCaptureTransparencyGpuTests
{
    private const int Size = 32;
    private static readonly Quaternion LookDown = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);

    private static readonly BlendState Subtractive = new()
    {
        ColorSourceBlend = Blend.SourceAlpha, ColorDestinationBlend = Blend.One, ColorBlendFunction = BlendFunction.ReverseSubtract,
        AlphaSourceBlend = Blend.SourceAlpha, AlphaDestinationBlend = Blend.One, AlphaBlendFunction = BlendFunction.ReverseSubtract,
    };

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpaqueMaterialCoversFully_WhateverTheAlphaOfItsTexture(bool linear)
    {
        Run(rig =>
        {
            rig.World.EnvironmentSettings.AmbientColor = Vector3.One;
            rig.World.EnvironmentSettings.AmbientIntensity = linear ? 4f : 1f;
            rig.World.EnvironmentSettings.MarkDirty();
            Entity solid = rig.Add(rig.Lit(new Color(200, 100, 50, 255)), new Vector3(-8f, 0f, 0f));
            Entity halfAlpha = rig.Add(rig.Lit(new Color(200, 100, 50, 128)), new Vector3(8f, 0f, 0f));

            Vector4[] image = rig.Capture(linear, solid, halfAlpha);
            Vector4[] opaque = rig.CaptureOpaque(linear, Color.Black, solid, halfAlpha);

            Assert.Equal(1f, At(image, 8f, 0f).W);
            Assert.Equal(At(image, -8f, 0f), At(image, 8f, 0f));
            Assert.Equal(At(opaque, 8f, 0f), At(image, 8f, 0f));
            Assert.Equal(Vector4.Zero, At(image, 0f, 12f));
            if (linear)
            {
                Assert.True(At(image, 8f, 0f).X > 1f, $"the light above 1 was cut: {At(image, 8f, 0f)}");
            }
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlendedSurfaceCoversItsShare_AndADecalOnAnOpaqueSurfaceCoversFully(bool linear)
    {
        Run(rig =>
        {
            Entity ground = rig.Add(rig.Unlit(Color.Lime), new Vector3(-8f, 0f, 0f), side: 10f);
            Entity decal = rig.Add(rig.Blended(Color.Blue, 0.5f, BlendState.NonPremultiplied), new Vector3(-8f, 1f, 0f));
            Entity glass = rig.Add(rig.Blended(Color.White, 0.25f, BlendState.NonPremultiplied), new Vector3(8f, 0f, 0f));

            Vector4[] image = rig.Capture(linear, ground, decal, glass);

            Assert.Equal(1f, At(image, -8f, 0f).W);
            AssertClose(new Vector4(0f, 0.5f, 0.5f, 1f), At(image, -8f, 0f));
            AssertClose(new Vector4(0.25f), At(image, 8f, 0f));
        });
    }

    [GpuFact]
    public void ACutOutSurface_HasHoles()
    {
        Run(rig =>
        {
            Texture2D texture = rig.Scene.Own(new Texture2D(rig.Scene.Device, 2, 1));
            texture.SetData([Color.White, new Color(255, 255, 255, 0)]);
            var fence = new UnlitTextureMaterial
            {
                BasColor = texture, Tint = Color.Red, Queue = RenderQueue.AlphaTest, RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp,
            };
            Entity entity = rig.Add(fence, Vector3.Zero, side: 16f);

            Vector4[] image = rig.Capture(false, entity);

            Assert.Equal(new Vector4(1f, 0f, 0f, 1f), At(image, -4f, 0f));
            Assert.Equal(Vector4.Zero, At(image, 4f, 0f));
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LaidOverAnyBackground_TheImageGivesTheEntitiesDrawnOverIt(bool linear)
    {
        Run(rig =>
        {
            Entity[] entities =
            [
                rig.Add(rig.Unlit(new Color(200, 100, 50)), new Vector3(-8f, 0f, 0f), side: 10f),
                rig.Add(rig.Blended(new Color(30, 200, 90), 0.4f, BlendState.NonPremultiplied), new Vector3(-3f, 1f, 0f), side: 8f),
                rig.Add(rig.Blended(new Color(60, 40, 20), 1f, BlendState.Additive), new Vector3(-9f, 2f, 2f)),
                rig.Add(rig.Blended(new Color(20, 40, 60), 1f, Subtractive), new Vector3(-9f, 2f, -2f)),
                rig.Add(rig.Blended(new Color(250, 250, 40), 0.7f, BlendState.NonPremultiplied), new Vector3(9f, 1f, 4f), side: 9f),
            ];
            var background = new Color(90, 140, 210);
            Vector4 behind = linear ? ColorSpace.Decode(background) : background.ToVector4();

            Vector4[] image = rig.Capture(linear, entities);
            Vector4[] expected = rig.CaptureOpaque(linear, background, entities);

            for (int i = 0; i < image.Length; i++)
            {
                Vector4 laid = image[i] + behind * (1f - image[i].W);
                AssertClose(expected[i], laid with { W = 1f });
            }

            Assert.Contains(image, pixel => pixel.W is > 0.3f and < 0.5f);
        });
    }

    [GpuFact]
    public void AGlowOutOfTheSilhouette_IsKeptInLinearLight_AndBecomesABlendInDisplayColours()
    {
        Run(rig =>
        {
            Entity glow = rig.Add(rig.Blended(Color.Gray, 1f, BlendState.Additive), new Vector3(-8f, 0f, 0f));
            Entity shade = rig.Add(rig.Blended(Color.Gray, 1f, Subtractive), new Vector3(8f, 0f, 0f));
            float light = ColorSpace.Decode(Color.Gray).X;
            float display = Color.Gray.ToVector4().X;

            Vector4[] linear = rig.Capture(true, glow, shade);
            Vector4[] colors = rig.Capture(false, glow, shade);

            AssertClose(new Vector4(light, light, light, 0f), At(linear, -8f, 0f));
            AssertClose(new Vector4(-light, -light, -light, 0f), At(linear, 8f, 0f));
            AssertClose(new Vector4(display), At(colors, -8f, 0f));
            AssertClose(new Vector4(0f, 0f, 0f, display), At(colors, 8f, 0f));
        });
    }

    [GpuFact]
    public void TheDeviceComesBackAsItWas_AndWithoutItsShaderNothingIsDrawn()
    {
        Run(rig =>
        {
            Entity ground = rig.Add(rig.Unlit(Color.Lime), Vector3.Zero);
            GraphicsDevice device = rig.Scene.Device;
            rig.Scene.BindTarget(Color.Black);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.SamplerStates[1] = SamplerState.AnisotropicWrap;
            device.Viewport = new Viewport(1, 2, 20, 21);
            Texture bound = device.GetRenderTargets()[0].RenderTarget;

            rig.CaptureOnly(ground);

            Assert.Same(bound, Assert.Single(device.GetRenderTargets()).RenderTarget);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(SamplerState.AnisotropicWrap, device.SamplerStates[1]);
            Assert.Equal(new Rectangle(1, 2, 20, 21), device.Viewport.Bounds);
            Assert.Null(rig.World.CurrentRenderFrame);
            Assert.Throws<InvalidOperationException>(() => rig.CaptureOnly(rig.NewPass(), ground));
        });
    }

    private static void Run(Action<Rig> test) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var rig = new Rig();
        test(rig);
    });

    private static Vector4 At(Vector4[] pixels, float x, float z)
        => pixels[(Size / 2 + (int)MathF.Floor(z)) * Size + Size / 2 + (int)MathF.Floor(x)];

    private static void AssertClose(Vector4 expected, Vector4 actual)
        => Assert.True(Vector4.Distance(expected, actual) < 0.016f, $"expected {expected}, got {actual}");

    private sealed class Rig : IDisposable
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly SceneCapturePass _pass;
        private readonly RenderView _view;

        public Rig()
        {
            Scene = new CaptureTestScene();
            _spriteBatch = new SpriteBatch(Scene.Device);
            _pass = NewPass();
            _pass.SetCoverageEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.CaptureCoverageContentName));
            _view = new RenderView(World, null, null);
        }

        public CaptureTestScene Scene { get; }

        public CasaEngine.Framework.Scene.World.World World => Scene.World;

        public SceneCapturePass NewPass() => new(Scene.Device, [Scene.Static], _spriteBatch, Scene.Texture(Color.White));

        public LitDiffuseMaterial Lit(Color texture)
            => new() { BasColor = Scene.Texture(texture), AmbientColor = Vector3.One, SpecularColor = Vector3.Zero, RasterizerState = RasterizerState.CullNone };

        public UnlitTextureMaterial Unlit(Color color) => new() { Tint = color, RasterizerState = RasterizerState.CullNone };

        public UnlitTextureMaterial Blended(Color color, float alpha, BlendState blend) => new()
        {
            Tint = color, Alpha = alpha, Queue = RenderQueue.Transparent, IsTransparent = true, BlendState = blend, RasterizerState = RasterizerState.CullNone,
        };

        public Entity Add(MaterialBase material, Vector3 position, float side = 4f)
        {
            var entity = new Entity { Name = "Entity", RootComponent = new StaticModelSubMeshComponent { ModelMesh = Scene.Quad(side, material) } };
            entity.RootComponent.LocalPosition = position;
            entity.RootComponent.LocalOrientation = LookDown;
            Scene.Harness.AddToWorld(entity);
            return entity;
        }

        public Vector4[] Capture(bool linear, params Entity[] entities)
        {
            SurfaceFormat format = Format(linear);
            using RenderTarget2D onBlack = NewTarget(format, DepthFormat.Depth24);
            using RenderTarget2D onWhite = NewTarget(format, DepthFormat.Depth24);
            using RenderTarget2D target = NewTarget(format, DepthFormat.None);
            SceneCaptureDescription description = Describe(null, entities, out SceneCaptureShot shot);
            _pass.RenderTransparent(description, in shot, EnvironmentResolver.Resolve(_view), onBlack, onWhite, target, linear, null);
            return Read(target);
        }

        public Vector4[] CaptureOpaque(bool linear, Color background, params Entity[] entities)
        {
            using RenderTarget2D target = NewTarget(Format(linear), DepthFormat.Depth24);
            SceneCaptureDescription description = Describe(background, entities, out SceneCaptureShot shot);
            _pass.Render(description, in shot, EnvironmentResolver.Resolve(_view), target, linear, null);
            return Read(target);
        }

        /// <summary>Leaves the device alone afterwards: nothing is read.</summary>
        public void CaptureOnly(params Entity[] entities) => CaptureOnly(_pass, entities);

        public void CaptureOnly(SceneCapturePass pass, params Entity[] entities)
        {
            using RenderTarget2D onBlack = NewTarget(SurfaceFormat.Color, DepthFormat.Depth24);
            using RenderTarget2D onWhite = NewTarget(SurfaceFormat.Color, DepthFormat.Depth24);
            using RenderTarget2D target = NewTarget(SurfaceFormat.Color, DepthFormat.None);
            SceneCaptureDescription description = Describe(null, entities, out SceneCaptureShot shot);
            pass.RenderTransparent(description, in shot, EnvironmentResolver.Resolve(_view), onBlack, onWhite, target, false, null);
        }

        public void Dispose()
        {
            _spriteBatch.Dispose();
            Scene.Dispose();
        }

        private static SurfaceFormat Format(bool linear) => linear ? SurfaceFormat.HalfVector4 : SurfaceFormat.Color;

        private SceneCaptureDescription Describe(Color? background, Entity[] entities, out SceneCaptureShot shot)
        {
            var camera = new SceneCaptureCamera(new Vector3(0f, 10f, 0f), LookDown, Size, Size, 0.1f, 50f);
            Assert.True(camera.TryCreateShot(default, out shot));
            return new SceneCaptureDescription("Capture", World, entities, in camera, Size, Size, background);
        }

        private RenderTarget2D NewTarget(SurfaceFormat format, DepthFormat depth)
            => new(Scene.Device, Size, Size, false, format, depth, 0, RenderTargetUsage.PreserveContents);

        private Vector4[] Read(RenderTarget2D target)
        {
            if (target.Format == SurfaceFormat.Color)
            {
                return Scene.Read(target).Select(pixel => pixel.ToVector4()).ToArray();
            }

            Scene.Device.SetRenderTarget(null);
            var pixels = new HalfVector4[Size * Size];
            target.GetData(pixels);
            return pixels.Select(pixel => pixel.ToVector4()).ToArray();
        }
    }
}
