using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The overdraw, lighting and no-texture views (ADR-0509) through the whole pipeline, on a static square on the left and a
/// skinned one on the right. A white texture changes what a surface looks like, never which pixels of it are cut out, and
/// nothing stays on the graphics card once the view is off. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderDebugTexturesGpuTests
{
    private const int Size = 128;
    private static readonly Color Painted = new(200, 80, 40);

    [GpuFact]
    public void NoTexture_DrawsAsWithAWhiteTexture_AndWritesNoMaterial()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var white = new Scene(texel: Color.White);
            Color[] expected = white.Draw();

            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.NoTexture };
            Color[] without = scene.Draw();

            Assert.Equal(expected, without);
            Assert.Same(scene.Texture, scene.StaticMaterial.BasColor);
            Assert.Same(scene.Texture, scene.SkinnedMaterial.BasColor);
            Assert.Equal(Painted, scene.StaticMaterial.DiffuseColor);
            scene.View.DebugState.Clear();
            scene.View.DebugState = null;
            Assert.NotEqual(expected, scene.Draw());
        });
    }

    [GpuFact]
    public void LightingOnly_DrawsAsWithAWhiteTextureAndAWhiteColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            using var white = new Scene(texel: Color.White, colour: Color.White);
            Color[] expected = white.Draw();
            Color[] ordinary = scene.Draw();

            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.LightingOnly };

            Assert.Equal(expected, scene.Draw());
            Assert.NotEqual(expected, ordinary);
            scene.View.DebugState.Clear();
        });
    }

    // Near, level 0 is read; far, a level of the mipmap chain.
    [GpuTheory]
    [InlineData(3f)]
    [InlineData(24f)]
    public void ACutOutTexture_IsCutAtTheSamePixels_WithItsWhiteCopy(float distance)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(cutOut: true, distance: distance);
            Color[] ordinary = scene.Draw();
            var state = new RenderDebugState { Mode = DebugRenderMode.NoTexture };
            scene.View.DebugState = state;

            // The first render asks for the copies: the meshes keep their materials and are counted.
            Assert.Equal(ordinary, scene.Draw());
            Assert.Equal(2, state.SkippedItems);
            Color[] copied = scene.Draw();

            Assert.Equal(0, state.SkippedItems);
            Assert.NotEqual(ordinary, copied);
            bool[] expected = ordinary.Select(pixel => pixel != ordinary[0]).ToArray();
            Assert.Contains(true, expected);
            Assert.Contains(false, expected.Skip(Size / 2 * Size).Take(Size));
            Assert.Equal(expected, copied.Select(pixel => pixel != ordinary[0]).ToArray());
            state.Clear();
        });
    }

    // AlphaBlend, the default of a transparent material, adds the colour as it is: an empty texel must stay black in the copy.
    [GpuTheory]
    [InlineData((int)DebugRenderMode.NoTexture)]
    [InlineData((int)DebugRenderMode.LightingOnly)]
    public void APremultipliedTexture_StaysEmptyWhereItIsEmpty(int mode)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(cutOut: true, premultiplied: true);
            Color[] ordinary = scene.Draw();
            var state = new RenderDebugState { Mode = (DebugRenderMode)mode };
            scene.View.DebugState = state;
            scene.Draw();
            Color[] copied = scene.Draw();

            Assert.Equal(0, state.SkippedItems);
            Assert.NotEqual(ordinary, copied);
            // What was empty stays empty; a pixel at the edge of a hole may round either way, so the drawn ones are only counted.
            var spilled = Enumerable.Range(0, ordinary.Length)
                .Where(index => ordinary[index] == ordinary[0] && copied[index] != ordinary[0]).ToList();
            Assert.Empty(spilled);
            Assert.Contains(ordinary[0], ordinary.Skip(Size / 2 * Size).Take(Size).Skip(20).Take(30));
            Assert.True(copied.Count(pixel => pixel != ordinary[0]) > ordinary.Count(pixel => pixel != ordinary[0]) * 9 / 10);
            state.Clear();
        });
    }

    [GpuFact]
    public void LightingOnly_KeepsAnInvisiblePremultipliedColourInvisible()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(colour: Color.Transparent, premultiplied: true, textured: false);
            Color[] ordinary = scene.Draw();
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.LightingOnly };

            Assert.Equal(ordinary, scene.Draw());
            scene.View.DebugState.Clear();
        });
    }

    // Every shader family with every blend: a half transparent surface must look as with a white texel, or a white colour, in the
    // convention its own draw reads. Only the unmultiplied shaders of the static meshes read a premultiplied colour, under AlphaBlend.
    [GpuTheory]
    [InlineData("LitForward", "Opaque")]
    [InlineData("LitForward", "AlphaBlend")]
    [InlineData("LitForward", "NonPremultiplied")]
    [InlineData("LitForward", "Additive")]
    [InlineData("LitPbr", "Opaque")]
    [InlineData("LitPbr", "AlphaBlend")]
    [InlineData("LitPbr", "NonPremultiplied")]
    [InlineData("LitPbr", "Additive")]
    [InlineData("Unlit", "Opaque")]
    [InlineData("Unlit", "AlphaBlend")]
    [InlineData("Unlit", "NonPremultiplied")]
    [InlineData("Unlit", "Additive")]
    public void AHalfTransparentSurface_LooksAsWithAWhiteOne(string family, string blend)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            byte alpha = blend == "Opaque" ? byte.MaxValue : (byte)128;
            var halfTexel = new Color((byte)90, (byte)160, (byte)220, alpha);
            var halfColour = new Color(Painted.R, Painted.G, Painted.B, alpha);

            AssertViewAsWhite(family, blend, DebugRenderMode.NoTexture, halfTexel, Painted);
            AssertViewAsWhite(family, blend, DebugRenderMode.LightingOnly, halfTexel, Painted);
            AssertViewAsWhite(family, blend, DebugRenderMode.LightingOnly, new Color(90, 160, 220), halfColour);
        });
    }

    private static void AssertViewAsWhite(string family, string blend, DebugRenderMode mode, Color texel, Color colour)
    {
        // The skinned mesh takes no unlit material: that family is looked at on the static square only.
        bool skinned = family != "Unlit";
        // The static LitForward and UnlitTexture shaders write the colour as they read it, so their white is a premultiplied one
        // under AlphaBlend. LitPbr and the skinning effect multiply by the alpha themselves.
        bool staticPremultiplied = blend == "AlphaBlend" && family != "LitPbr";
        foreach (bool right in skinned ? new[] { false, true } : new[] { false })
        {
            bool premultiplied = !right && staticPremultiplied;
            Color White(Color source, bool isWhite)
                => !isWhite ? source
                    : premultiplied ? new Color(source.A, source.A, source.A, source.A) : new Color((byte)255, (byte)255, (byte)255, source.A);

            using var white = new Scene(texel: White(texel, true), surface: Surface(family, blend),
                colour: White(colour, mode == DebugRenderMode.LightingOnly));
            Color[] expected = white.Draw();
            using var scene = new Scene(texel: texel, surface: Surface(family, blend), colour: colour);
            scene.View.DebugState = new RenderDebugState { Mode = mode };
            scene.Draw();
            Color[] actual = scene.Draw();
            Assert.Equal(0, scene.View.DebugState.SkippedItems);

            int pixel = Size / 2 * Size + (right ? 89 : 38);
            Color want = expected[pixel], got = actual[pixel];
            Assert.NotEqual(expected[0], want);
            Assert.True(Math.Abs(want.R - got.R) <= 2 && Math.Abs(want.G - got.G) <= 2 && Math.Abs(want.B - got.B) <= 2,
                $"{(right ? "skinned" : "static")} {mode}, texel {texel}, colour {colour}: {got} instead of {want}");
            scene.View.DebugState.Clear();
        }
    }

    // Unlit, normals and depth replace the shader, not the shape of a surface: what is empty stays empty, the background shows
    // through a half transparent one in Unlit, and normals and depth, which are values, are written without blending.
    [GpuTheory]
    [InlineData("LitForward", "AlphaTest")]
    [InlineData("LitForward", "AlphaBlend")]
    [InlineData("LitForward", "NonPremultiplied")]
    [InlineData("LitPbr", "AlphaTest")]
    [InlineData("LitPbr", "AlphaBlend")]
    [InlineData("LitPbr", "NonPremultiplied")]
    [InlineData("Unlit", "AlphaTest")]
    [InlineData("Unlit", "AlphaBlend")]
    [InlineData("Unlit", "NonPremultiplied")]
    public void AReplacedView_KeepsTheShapeOfASurface(string family, string blend)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // The skinned mesh takes no unlit material: that family is looked at on the static square only.
            var sides = family == "Unlit" ? new[] { false } : new[] { false, true };
            foreach (var mode in new[] { DebugRenderMode.Unlit, DebugRenderMode.Normals, DebugRenderMode.Depth })
            {
                using var holed = new Scene(cutOut: true, premultiplied: blend == "AlphaBlend", surface: Surface(family, blend));
                Color[] ordinary = holed.Draw();
                holed.View.DebugState = new RenderDebugState { Mode = mode, DepthRange = 10f };
                Color[] view = holed.Draw();

                Assert.Equal(0, holed.View.DebugState.SkippedItems);
                var spilled = Enumerable.Range(0, ordinary.Length)
                    .Count(index => ordinary[index] == ordinary[0] && view[index] != view[0]);
                Assert.True(spilled == 0, $"{mode}: {spilled} empty pixels painted");
                foreach (bool right in sides)
                {
                    Assert.Contains(view[0], view.Skip(Size / 2 * Size + (right ? Size / 2 : 0)).Take(Size / 2).Skip(10).Take(44));
                }

                holed.View.DebugState.Clear();
                if (blend == "AlphaTest")
                {
                    continue;
                }

                Color[] solid = Render(family, "Opaque", mode, byte.MaxValue);
                Color[] half = Render(family, blend, mode, 128);
                foreach (bool right in sides)
                {
                    int pixel = Size / 2 * Size + (right ? 89 : 38);
                    Vector3 want = solid[pixel].ToVector3();
                    if (mode == DebugRenderMode.Unlit)
                    {
                        // Only the static LitForward and UnlitTexture shaders read a premultiplied colour under AlphaBlend.
                        bool asRead = !right && blend == "AlphaBlend" && family != "LitPbr";
                        float alpha = 128 / 255f;
                        want = Vector3.Clamp(want * (asRead ? 1f : alpha) + half[0].ToVector3() * (1f - alpha), Vector3.Zero, Vector3.One);
                    }

                    var expected = new Color(want);
                    Color got = half[pixel];
                    Assert.True(Math.Abs(expected.R - got.R) <= 3 && Math.Abs(expected.G - got.G) <= 3 && Math.Abs(expected.B - got.B) <= 3,
                        $"{(right ? "skinned" : "static")} {mode}: {got} instead of {expected}");
                }
            }
        });
    }

    private static Color[] Render(string family, string blend, DebugRenderMode mode, byte alpha)
    {
        using var scene = new Scene(texel: new Color((byte)90, (byte)160, (byte)220, alpha), colour: Color.White,
            surface: Surface(family, blend));
        scene.View.DebugState = new RenderDebugState { Mode = mode, DepthRange = 10f };
        Color[] pixels = scene.Draw();
        scene.View.DebugState.Clear();
        return pixels;
    }

    private static Func<Texture2D, Color, MaterialBase> Surface(string family, string blend)
        => (texture, tint) =>
        {
            MaterialBase material = family switch
            {
                "LitPbr" => new LitPbrMaterial { BaseColor = tint, BaseColorTexture = texture },
                "Unlit" => new UnlitTextureMaterial { Tint = tint, BasColor = texture },
                _ => new LitDiffuseMaterial { DiffuseColor = tint, AmbientColor = Vector3.One, BasColor = texture },
            };
            material.Queue = blend switch
            {
                "Opaque" => RenderQueue.Opaque,
                "AlphaTest" => RenderQueue.AlphaTest,
                _ => RenderQueue.Transparent,
            };
            material.BlendState = blend switch
            {
                "AlphaBlend" => BlendState.AlphaBlend,
                "NonPremultiplied" => BlendState.NonPremultiplied,
                "Additive" => BlendState.Additive,
                _ => BlendState.Opaque,
            };
            material.AlphaCutoff = 0.5f;
            material.RasterizerState = RasterizerState.CullNone;
            return material;
        };

    [GpuFact]
    public void MakingACopy_LeavesTheStateOfTheDeviceAsItWas()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(cutOut: true);
            var state = new RenderDebugState { Mode = DebugRenderMode.NoTexture };
            scene.View.DebugState = state;
            scene.Draw();
            scene.View.DebugState = null;
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var target = new RenderTarget2D(device, 16, 16);
            device.SetRenderTarget(target);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            var viewport = device.Viewport;

            state.WhiteCopies.Make(device, state.ViewShader, 2);

            Assert.Equal(1, state.WhiteCopies.TextureCount);
            Assert.Same(target, device.GetRenderTargets().Single().RenderTarget);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.LinearWrap, device.SamplerStates[0]);
            Assert.Equal(viewport.Bounds, device.Viewport.Bounds);
            device.SetRenderTarget(null);
            state.Clear();
        });
    }

    // A depth written by the nearer layer would reject the farther one.
    [GpuFact]
    public void Overdraw_CountsTheLayersBehind()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Overdraw };

            Color[] one = scene.Draw();
            Color[] two = scene.Draw(2, depthStep: 0.3f);

            int left = Size / 2 * Size + 38;
            int right = Size / 2 * Size + 89;
            Assert.True(two[left].R > one[left].R + 20, $"static: {two[left].R} after {one[left].R}");
            Assert.True(two[right].R > one[right].R + 20, $"skinned: {two[right].R} after {one[right].R}");
        });
    }

    [GpuFact]
    public void ChangingTheViewWithTheTool_ReleasesTheCopies()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
            var tools = new DebugToolRegistry();
            var render = new RenderDebugTools(rig.Game);
            render.Register(tools);
            Assert.True(tools.TryFind("render.view", out var view));
            Assert.True(tools.TrySet(view, DebugToolValue.Choice((int)DebugRenderMode.NoTexture)).Succeeded);
            var copies = render.State.WhiteCopies;
            copies.White(GpuDeviceHost.Instance.Game.GraphicsDevice);
            Assert.Equal(1, copies.TextureCount);

            Assert.True(tools.TrySet(view, DebugToolValue.Choice((int)DebugRenderMode.Normal)).Succeeded);

            Assert.Equal(0, copies.TextureCount);
        });
    }

    [GpuFact]
    public void TheCopies_AreReleasedWithTheViewAndWithTheirTexture()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(cutOut: true);
            var state = new RenderDebugState { Mode = DebugRenderMode.NoTexture };
            scene.View.DebugState = state;
            scene.Draw();
            scene.Draw();
            Assert.Equal(1, state.WhiteCopies.TextureCount);
            scene.Draw();
            Assert.Equal(1, state.WhiteCopies.TextureCount);

            state.Clear();
            Assert.Equal(0, state.WhiteCopies.TextureCount);

            state.Mode = DebugRenderMode.NoTexture;
            scene.Draw();
            scene.Draw();
            Assert.Equal(1, state.WhiteCopies.TextureCount);
            scene.Texture.Dispose();
            scene.DrawNothing();
            Assert.Equal(0, state.WhiteCopies.TextureCount);
        });
    }

    // A material whose texture was swapped leaves the old one alive: its copy goes once no draw has asked for it for a while.
    // A render target changes by itself, so it is not copied.
    [GpuFact]
    public void ACopyNoLongerAskedFor_IsReleased_AndARenderTargetIsNotCopied()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(cutOut: true);
            var state = new RenderDebugState { Mode = DebugRenderMode.NoTexture };
            scene.View.DebugState = state;
            scene.Draw();
            scene.Draw();
            Assert.Equal(1, state.WhiteCopies.TextureCount);
            for (int i = 0; i <= DebugWhiteCopies.UnusedRendersBeforeRelease; i++)
            {
                scene.DrawNothing();
            }

            Assert.Equal(0, state.WhiteCopies.TextureCount);

            using var target = new RenderTarget2D(GpuDeviceHost.Instance.Game.GraphicsDevice, 8, 8);
            scene.StaticMaterial.BasColor = target;
            scene.SkinnedMaterial.BasColor = target;
            scene.Draw();
            scene.Draw();

            Assert.Equal(0, state.WhiteCopies.TextureCount);
            Assert.Equal(2, state.SkippedItems);
            state.Clear();
        });
    }

    [GpuFact]
    public void Overdraw_IsBrighterWithEachLayer()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.View.DebugState = new RenderDebugState { Mode = DebugRenderMode.Overdraw };

            int previous = 0;
            for (int layers = 1; layers <= 3; layers++)
            {
                Color[] pixels = scene.Draw(layers);
                int left = pixels[Size / 2 * Size + 38].R;
                int right = pixels[Size / 2 * Size + 89].R;

                Assert.True(left > previous + 20, $"{layers} static layers: {left} after {previous}");
                Assert.Equal(left, right);
                previous = left;
            }
        });
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly SpriteBatch _spriteBatch;
        private readonly RenderPipeline _pipeline;
        private readonly StaticMeshRendererComponent _static;
        private readonly SkinnedMeshRendererComponent _skinned;
        private readonly StaticModelMesh _quad;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0f);
        private readonly RenderTargetSurface _surface;
        private readonly MaterialBase? _surfaceMaterial;

        public Scene(Color? texel = null, Color? colour = null, bool cutOut = false, float distance = 5f, bool premultiplied = false,
            bool textured = true, Func<Texture2D, Color, MaterialBase>? surface = null)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;
            _static = new StaticMeshRendererComponent(_game);
            _static.Initialize();
            _skinned = new SkinnedMeshRendererComponent(_game);
            _skinned.Initialize();

            // A cut-out texture has discs of holes of uneven sizes, and a mipmap chain like a loaded one.
            int side = cutOut ? 64 : 4;
            var texels = new Color[side * side];
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    Color value = texel ?? new Color(90, 160, 220);
                    bool hole = cutOut && ((x - 16) * (x - 16) + (y - 20) * (y - 20) < 150 || (x - 44) * (x - 44) + (y - 40) * (y - 40) < 260);
                    texels[y * side + x] = hole ? premultiplied ? Color.Transparent : new Color(value.R, value.G, value.B, (byte)0) : value;
                }
            }

            Texture = new Texture2D(device, side, side, true, SurfaceFormat.Color);
            MipmapChain.UploadChain(Texture, texels);

            StaticMaterial = Material(colour ?? Painted, cutOut && !premultiplied);
            SkinnedMaterial = Material(colour ?? Painted, cutOut && !premultiplied);
            foreach (var material in new[] { StaticMaterial, SkinnedMaterial })
            {
                material.BasColor = textured ? Texture : null;
                if (premultiplied)
                {
                    material.Queue = RenderQueue.Transparent;
                    material.BlendState = BlendState.AlphaBlend;
                }
            }
            _surfaceMaterial = surface?.Invoke(Texture, colour ?? Painted);
            _quad = new StaticModelMesh { Name = "Quad", Material = _surfaceMaterial ?? StaticMaterial };
            _quad.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-0.8f, -0.8f, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-0.8f, 0.8f, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(0.8f, 0.8f, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(0.8f, -0.8f, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            _quad.Initialize(device);
            _skinnedQuad = SkinnedGpuScene.Quad(device, 0.8f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };

            _spriteBatch = new SpriteBatch(device);
            _pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _static, _skinned }, _spriteBatch);

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0f, 0f, distance), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            camera.FarPlane = 100f;
            camera.NearPlane = 0.5f;

            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, _pool);
            var world = new World();
            world.EnvironmentSettings.AmbientColor = Vector3.One;
            world.EnvironmentSettings.MarkDirty();
            View = new RenderView(world, camera, _surface);
        }

        public RenderView View { get; }

        public Texture2D Texture { get; }

        public LitDiffuseMaterial StaticMaterial { get; }

        public LitDiffuseMaterial SkinnedMaterial { get; }

        public Color[] Draw(int layers = 1, float depthStep = 0f)
        {
            for (int i = 0; i < layers; i++)
            {
                _static.AddMesh(_quad, Matrix.CreateTranslation(-1.1f, 0f, -i * depthStep), Matrix.Identity);
                _skinned.AddMesh(_rig, Matrix.CreateTranslation(1.1f, 0f, -i * depthStep), _pose, SkinningModeSelection.LinearBlend, false,
                    false, _surfaceMaterial as LitDiffuseMaterial ?? SkinnedMaterial, _surfaceMaterial as LitPbrMaterial);
            }

            return DrawNothing();
        }

        public Color[] DrawNothing()
        {
            _pipeline.Render(new[] { View });
            _game.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _game.GraphicsDevice.SetRenderTarget(null);
            View.DebugState?.Clear();
            _pipeline.Dispose();
            _surface.Dispose();
            _spriteBatch.Dispose();
            _quad.VertexBuffer.Dispose();
            _quad.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            Texture.Dispose();
            _game.Components.Remove(_static);
            _game.Components.Remove(_skinned);
            _static.Dispose();
            _skinned.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }

        private LitDiffuseMaterial Material(Color colour, bool cutOut)
            => new()
            {
                DiffuseColor = colour,
                AmbientColor = Vector3.One,
                BasColor = Texture,
                Queue = cutOut ? RenderQueue.AlphaTest : RenderQueue.Opaque,
                AlphaCutoff = 0.5f,
                RasterizerState = RasterizerState.CullNone,
            };
    }
}
