using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using DirectionalLight = CasaEngine.Framework.Rendering.DirectionalLight;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0608 on a real device: each model is lit by the lights that share a layer with it. The reference is always the same scene without
/// layers, holding only the lights that must reach the model: its half of the image is the same, bit for bit. Skipped where no device
/// can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed partial class LightingLayersGpuTests
{
    private const LightingLayers Layer1 = LightingLayers.Layer1;
    private const LightingLayers Layer2 = LightingLayers.Layer2;
    private const LightingLayers Layer3 = LightingLayers.Layer3;
    private static readonly bool[] Booleans = { false, true };

    public enum Kind
    {
        StaticDiffuse,
        StaticPbr,
        Skinned,
        SkinnedDiffuse,
        SkinnedPbr,
    }

    public static IEnumerable<object[]> Kinds() => Enum.GetValues<Kind>().Select(kind => new object[] { kind });

    [GpuTheory]
    [MemberData(nameof(Kinds))]
    public void EachModel_IsLitByTheLightsOfItsLayersOnly(Kind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var masks = new[] { Layer1, Layer2, Layer1 | Layer2, LightingLayers.All, LightingLayers.None };
            foreach (bool linear in Booleans)
            foreach (bool environment in Booleans)
            {
                scene.UseEnvironment(linear, environment);
                Color[][] references = masks.Select(mask => scene.DrawReference(kind, mask)).ToArray();
                // The layers show: no two masks give the same image, but for the two that hold all the lights.
                Assert.Equal(4, references.Select(image => image[Scene.LeftPixel]).Distinct().Count());

                scene.SetLights(Layered());
                for (int left = 0; left < masks.Length; left++)
                for (int right = 0; right < masks.Length; right++)
                {
                    Color[] image = scene.Draw(new Model(kind, false, masks[left]), new Model(kind, true, masks[right]));
                    string label = $"{kind}, linear={linear}, environment={environment}, {masks[left]} beside {masks[right]}";
                    AssertHalf(references[left], image, rightHalf: false, label);
                    AssertHalf(references[right], image, rightHalf: true, label);
                }
            }
        });
    }

    [GpuFact]
    public void EveryPathOfARenderer_CarriesTheLayers()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            foreach (var path in Enum.GetValues<Path>())
            foreach (var kind in Enum.GetValues<Kind>())
            {
                if (path == Path.NearestLayer && kind is Kind.StaticDiffuse or Kind.StaticPbr)
                {
                    continue;
                }

                foreach (bool sharedQueue in path is Path.Translucent or Path.NearestLayer ? Booleans : new[] { false })
                {
                    scene.SharedQueue = sharedQueue;
                    string label = $"{path}, {kind}, sharedQueue={sharedQueue}";
                    Color[] first = scene.DrawReference(kind, Layer1, path);
                    Color[] second = scene.DrawReference(kind, Layer2, path);
                    Assert.NotEqual(first[Scene.LeftPixel], second[Scene.LeftPixel]);
                    scene.SetLights(Layered());
                    Color[] image = scene.Draw(new Model(kind, false, Layer1, path), new Model(kind, true, Layer2, path));
                    AssertHalf(first, image, rightHalf: false, label);
                    AssertHalf(second, image, rightHalf: true, label);
                }
            }
        });
    }

    /// <summary>The static and the skinned models share the queue of the translucent ones: each renderer keeps its own count of what is bound.</summary>
    [GpuFact]
    public void MasksThatAlternateBetweenTheTwoRenderers_KeepTheirLights()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene { SharedQueue = true };
            scene.UseEnvironment(false, false);
            foreach (var (left, right) in new[] { (Kind.StaticDiffuse, Kind.Skinned), (Kind.SkinnedPbr, Kind.StaticPbr) })
            {
                Color[] first = scene.DrawReference(left, Layer3, Path.Translucent);
                Color[] second = scene.DrawReference(right, Layer2, Path.Translucent);
                scene.SetLights(Layered());
                AssertHalf(first, scene.Draw(new Model(left, false, Layer3, Path.Translucent), new Model(right, true, Layer2, Path.Translucent)), false, $"{left}");
                AssertHalf(second, scene.Draw(new Model(left, false, Layer3, Path.Translucent), new Model(right, true, Layer2, Path.Translucent)), true, $"{right}");
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(Kinds))]
    public void AChangeOfLayers_SendsTheLightsAlone(Kind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, true);
            scene.SetLights(Layered());
            foreach (var (left, right, lightBinds) in new[]
            {
                (Layer1, Layer1, 1), (Layer2, Layer2, 1), (Layer1, Layer2, 2), (Layer2, Layer1, 2), (Layer2, Layer3, 2),
            })
            {
                var stats = new RenderStats();
                scene.Draw(stats, new Model(kind, false, left), new Model(kind, true, right));
                Assert.True(stats.EffectBinds == 1, $"{left}, {right}: {stats.EffectBinds} shader binds");
                Assert.True(stats.LightBinds == lightBinds, $"{left}, {right}: {stats.LightBinds} light binds");
            }
        });
    }

    [GpuFact]
    public void AModelDrawnAfterOneOfAnotherLayer_GetsTheDefaultLightsBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            foreach (var kind in Enum.GetValues<Kind>())
            {
                Color[] reference = scene.DrawReference(kind, Layer1, near: true);
                scene.SetLights(Layered());
                // The third model covers the first one.
                Color[] image = scene.Draw(new Model(kind, false, Layer1), new Model(kind, true, Layer2), new Model(kind, false, Layer1, Near: true));
                AssertHalf(reference, image, rightHalf: false, $"{kind}");
            }
        });
    }

    [GpuFact]
    public void TwoViews_EachChooseTheLightsOfALayer()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            // Twenty lamps in a line, all on the layer 2: each view keeps the eight that are the closest to its camera.
            var lamps = Enumerable.Range(0, 20)
                .Select(i => new PointLight(new Vector3(i * 4.0f - 38.0f, 0.0f, -7.0f), new Vector3((i % 3) * 0.3f, (i % 4) * 0.2f, 0.4f), Vector3.Zero, 12.0f))
                .ToArray();
            LightingContext View(float x, LightingLayers layers)
            {
                var lighting = new LightingContext();
                lighting.BeginCollection(new Vector3(x, 0.0f, 0.0f), Vector3.Zero);
                foreach (var lamp in lamps)
                {
                    lighting.AddPointLight(lamp with { LightingLayers = layers });
                }

                return lighting;
            }

            var layered = new[] { View(-30.0f, Layer2), View(30.0f, Layer2) };
            var plain = new[] { View(-30.0f, Layer1), View(30.0f, Layer1) };
            foreach (var kind in Enum.GetValues<Kind>())
            {
                Color[] Draw(LightingContext lighting, LightingLayers layers)
                {
                    scene.Lighting = lighting;
                    return scene.Draw(new Model(kind, false, layers), new Model(kind, true, layers));
                }

                Color[][] expected = { Draw(plain[0], Layer1), Draw(plain[1], Layer1) };
                Assert.NotEqual(expected[0], expected[1]);
                Assert.Equal(expected[0], Draw(layered[0], Layer2));
                Assert.Equal(expected[1], Draw(layered[1], Layer2));
                Assert.Equal(expected[0], Draw(layered[0], Layer2));
            }
        });
    }

    /// <summary>Lights written by hand in the context of a frame, kept from one frame to the next: a change is seen by every mask.</summary>
    [GpuFact]
    public void LightsWrittenByHand_AreReadAgainAtEachFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            foreach (var kind in Enum.GetValues<Kind>())
            {
                var lighting = new LightingContext { ActiveDirectionalLightCount = 1 };
                scene.Lighting = lighting;
                lighting.DirectionalLights[0] = Sun(0.0f, Color.Red, Layer2);
                Color red = scene.Draw(new Model(kind, false, Layer2))[Scene.LeftPixel];
                lighting.DirectionalLights[0] = Sun(0.0f, Color.Blue, Layer2);
                Color blue = scene.Draw(new Model(kind, false, Layer2))[Scene.LeftPixel];
                Assert.True(red.R > 2 * red.B && blue.B > 2 * blue.R, $"{kind}: {red} then {blue}");
            }
        });
    }

    [GpuTheory]
    [InlineData(ShadowMode.OccludeDirectLight)]
    [InlineData(ShadowMode.MultiplyLitColor)]
    public void AModelOutOfTheLayersOfTheSun_ReceivesNoShadow_AndCastsItsOwn(ShadowMode mode)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            scene.Shadows = new ShadowSettings { Enabled = true, Resolution = 256, MaxDistance = 20.0f, Mode = mode, ShadowColor = new Vector3(0.2f) };
            var sun = Sun(0.0f, Color.White, Layer1, castShadows: true);
            var lamp = Sun(0.2f, Color.Gray, Layer2);
            foreach (var kind in new[] { Kind.StaticDiffuse, Kind.StaticPbr })
            {
                // The wall fills the view; the caster is between it and the sun, behind the camera.
                Color[] Draw(DirectionalLight[] lights, LightingLayers wall, LightingLayers? caster)
                {
                    scene.SetLights(lights);
                    return caster is { } layers
                        ? scene.Draw(new Model(kind, false, wall, IsWall: true), new Model(Kind.Skinned, false, layers, IsCaster: true))
                        : scene.Draw(new Model(kind, false, wall, IsWall: true));
                }

                var both = new[] { sun, lamp };
                Color[] shadowed = Draw(both, Layer1, Layer1);
                Color[] lit = Draw(both, Layer1, null);
                Assert.NotEqual(lit, shadowed);

                // The layer of the caster changes nothing to the shadow it casts.
                Assert.Equal(shadowed, Draw(both, Layer1, Layer2));
                Assert.Equal(shadowed, Draw(both, Layer1, LightingLayers.None));

                // A wall that the sun does not reach shows neither its light nor its shadow.
                Color[] lampOnly = Draw(new[] { lamp with { LightingLayers = Layer1 } }, Layer1, null);
                Assert.Equal(lampOnly, Draw(both, Layer2, Layer1));

                // A wall on both layers receives the shadow in the light of the sun only, at the rank the sun has for it.
                Color[] twoLights = Draw(new[] { lamp with { LightingLayers = Layer1 }, sun }, Layer1, Layer1);
                Assert.Equal(twoLights, Draw(new[] { lamp, sun }, Layer1 | Layer2, Layer1));
                Assert.Equal(shadowed, Draw(new[] { lamp, sun }, Layer1, Layer1));
            }
        });
    }

    [GpuFact]
    public void ASunPastTheCapOfTheDefaultLayer_CastsItsShadowOnTheModelsItReaches()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            scene.Shadows = new ShadowSettings { Enabled = true, Resolution = 256, MaxDistance = 20.0f };
            var eight = Enumerable.Range(0, 8).Select(i => Sun(i * 0.05f, new Color(20, 20, 20), Layer1)).ToArray();
            var sun = Sun(0.0f, Color.White, Layer2, castShadows: true);
            var wall = new Model(Kind.StaticDiffuse, false, Layer1, IsWall: true);
            var caster = new Model(Kind.Skinned, false, Layer1, IsCaster: true);

            scene.SetLights(new[] { sun with { LightingLayers = Layer1 } });
            Color[] shadowed = scene.Draw(wall, caster);
            scene.SetLights(eight);
            Color[] plain = scene.Draw(wall, caster);

            scene.SetLights(eight.Append(sun).ToArray());
            Assert.Equal(shadowed, scene.Draw(wall with { Layers = Layer2 }, caster));
            Assert.Equal(plain, scene.Draw(wall, caster));

            // Also when the light is on the default layer, where it is past the cap: as before the layers, it does not show.
            scene.SetLights(eight.Append(sun with { LightingLayers = Layer1 }).ToArray());
            Assert.Equal(plain, scene.Draw(wall, caster));
        });
    }

    [GpuFact]
    public void AlternatingMasks_AllocateNothingOnceMet()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, false);
            scene.SetLights(Layered());
            foreach (var kind in new[] { Kind.StaticDiffuse, Kind.Skinned })
            foreach (var path in new[] { Path.Opaque, Path.Translucent })
            {
                long plain = scene.MeasureFlushes(new Model(kind, false, Layer1, path), new Model(kind, true, Layer1, path));
                long masked = scene.MeasureFlushes(new Model(kind, false, Layer3, path), new Model(kind, true, Layer2, path));
                Assert.True(plain == masked, $"{kind}, {path}: {masked} bytes with layers, {plain} without");
            }
        });
    }

    private static DirectionalLight Sun(float x, Color color, LightingLayers layers, bool castShadows = false)
        => new(new Vector3(x, 0.0f, -1.0f), color.ToVector3(), Vector3.Zero, 1.0f, castShadows) { LightingLayers = layers };

    // One light of each type on each layer, in different colours, and a sun on both.
    private static object[] Layered() => new object[]
    {
        Sun(0.3f, new Color(90, 10, 10), Layer1),
        Sun(-0.4f, new Color(10, 90, 20), Layer2),
        Sun(0.1f, new Color(20, 20, 60), Layer1 | Layer2),
        new PointLight(new Vector3(0.0f, 2.0f, -6.0f), new Vector3(0.3f, 0.2f, 0.0f), Vector3.Zero, 15.0f) { LightingLayers = Layer1 },
        new PointLight(new Vector3(0.0f, -2.0f, -6.0f), new Vector3(0.0f, 0.3f, 0.3f), Vector3.Zero, 15.0f) { LightingLayers = Layer2 },
        new SpotLight(new Vector3(0.0f, 0.0f, 0.0f), -Vector3.UnitZ, new Vector3(0.2f, 0.0f, 0.2f), Vector3.Zero, 30.0f, 0.5f, 0.9f) { LightingLayers = Layer1 },
        new SpotLight(new Vector3(0.0f, 1.0f, 0.0f), -Vector3.UnitZ, new Vector3(0.0f, 0.2f, 0.1f), Vector3.Zero, 30.0f, 0.5f, 0.9f) { LightingLayers = Layer2 },
    };

    private static void AssertHalf(Color[] expected, Color[] actual, bool rightHalf, string label)
    {
        int drawn = 0;
        for (int y = 0; y < Scene.Size; y++)
        for (int x = rightHalf ? Scene.Size / 2 : 0; x < (rightHalf ? Scene.Size : Scene.Size / 2); x++)
        {
            // The references draw their model in both halves.
            Color reference = expected[y * Scene.Size + x];
            Color pixel = actual[y * Scene.Size + x];
            Assert.True(reference == pixel, $"{label}: pixel {x}, {y} is {pixel}, expected {reference}");
            drawn += pixel != SkinnedGpuScene.BackgroundBytes ? 1 : 0;
        }

        Assert.True(drawn > 50, $"{label}: {drawn} pixels drawn");
    }

    public enum Path
    {
        Opaque,
        Translucent,
        NearestLayer,
        Background,
    }

    private sealed record Model(Kind Kind, bool Right, LightingLayers Layers, Path Path = Path.Opaque, bool Near = false, bool IsWall = false, bool IsCaster = false)
    {
        public Color? Ambient { get; init; }
    }

    private sealed class Scene : IDisposable
    {
        public const int Size = SkinnedGpuScene.Size;
        public const int LeftPixel = Size / 2 * Size + 8;

        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly StaticMeshRendererComponent _static;
        private readonly SkinnedMeshRendererComponent _skinned;
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly RenderTargetSurface _surface;
        private readonly TextureCube _cube;
        private readonly Texture2D _texture;
        private readonly SkinnedGpuScene.Pose _pose = new(0);
        private readonly RiggedModel _rig;
        private readonly Dictionary<(Kind, bool), StaticModelMesh> _meshes = new();
        private readonly LitDiffuseMaterial _skinnedDiffuse = new() { DiffuseColor = new Color(200, 180, 220), AmbientColor = Vector3.One, RasterizerState = RasterizerState.CullNone };
        private readonly LitPbrMaterial _skinnedPbr = new() { BaseColor = new Color(200, 180, 220), Roughness = 0.7f, RasterizerState = RasterizerState.CullNone };
        private readonly ViewTransparentQueue _queue = new();
        private ResolvedEnvironmentSettings _environment;

        public Scene()
        {
            _pool = new RenderTargetPool(_device);
            RenderTargetPool.Shared = _pool;
            _static = new StaticMeshRendererComponent(_game);
            _skinned = new SkinnedMeshRendererComponent(_game);
            _static.Initialize();
            _skinned.Initialize();
            _skinned.MountShaders(new AssetContentManager());
            _static.RegisterPostShadowCallback(context => _skinned.DrawShadowCasters(in context));
            _surface = new RenderTargetSurface(_device, Size, Size, depthFormat: DepthFormat.Depth24Stencil8);
            _texture = new Texture2D(_device, 1, 1);
            _texture.SetData(new[] { Color.White });
            _cube = new TextureCube(_device, 1, false, SurfaceFormat.Color);
            foreach (CubeMapFace face in Enum.GetValues<CubeMapFace>())
            {
                _cube.SetData(face, new[] { new Color(60, 90, 120) });
            }

            var quad = SkinnedGpuScene.Quad(_device, 2.0f);
            quad.Texture = _texture;
            _rig = new RiggedModel { Meshes = new[] { quad } };
        }

        public LightingContext Lighting { get; set; }

        public ShadowSettings Shadows { get; set; }

        public bool SharedQueue { get; set; }

        /// <param name="flatAmbient">Replaces the ambient of the world, and the diffuse light of the cube with it.</param>
        public void UseEnvironment(bool linear, bool cube, Color? flatAmbient = null)
        {
            _environment = new ResolvedEnvironmentSettings
            {
                LinearColorActive = linear,
                AmbientColor = flatAmbient?.ToVector3() ?? (cube ? Vector3.One : new Vector3(0.1f, 0.12f, 0.15f)),
                AmbientSource = flatAmbient.HasValue ? AmbientSource.Flat : default,
                AmbientIntensity = 1.0f,
                SpecularIntensity = 0.5f,
                SpecularEnvironmentCubemap = cube ? _cube : null,
            };
        }

        public void SetLights(DirectionalLight[] lights) => SetLights(lights.Cast<object>().ToArray());

        public void SetLights(object[] lights)
        {
            Lighting = new LightingContext();
            Lighting.BeginCollection(Vector3.Zero, _environment.EffectiveAmbientColor);
            foreach (var light in lights)
            {
                switch (light)
                {
                    case DirectionalLight directional: Lighting.AddDirectionalLight(directional); break;
                    case PointLight point: Lighting.AddPointLight(point); break;
                    case SpotLight spot: Lighting.AddSpotLight(spot); break;
                }
            }
        }

        /// <summary>The image of two models that set no layer, in a world that holds only the lights that reach <paramref name="layers"/>.</summary>
        public Color[] DrawReference(Kind kind, LightingLayers layers, Path path = Path.Opaque, bool near = false)
        {
            SetLights(Layered()
                .Where(light => (LayersOf(light) & layers) != 0)
                .Select(light => light switch
                {
                    DirectionalLight directional => directional with { LightingLayers = LightingLayers.Default },
                    PointLight point => point with { LightingLayers = LightingLayers.Default },
                    _ => (object)((SpotLight)light with { LightingLayers = LightingLayers.Default }),
                })
                .ToArray());
            return Draw(new Model(kind, false, LightingLayers.Default, path, near), new Model(kind, true, LightingLayers.Default, path, near));
        }

        private static LightingLayers LayersOf(object light) => light switch
        {
            DirectionalLight directional => directional.LightingLayers,
            PointLight point => point.LightingLayers,
            _ => ((SpotLight)light).LightingLayers,
        };

        public Color[] Draw(params Model[] models) => Draw(new RenderStats(), models);

        public Color[] Draw(RenderStats stats, params Model[] models)
        {
            SkinnedGpuScene.Begin(_device, _surface.RenderTarget);
            _device.ScissorRectangle = _device.Viewport.Bounds;
            foreach (var model in models)
            {
                Submit(model);
            }

            Flush(stats);
            _device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        /// <summary>The bytes allocated by 50 warm frames of the two models.</summary>
        public long MeasureFlushes(Model first, Model second)
        {
            var stats = new RenderStats();
            SkinnedGpuScene.Begin(_device, _surface.RenderTarget);
            _device.ScissorRectangle = _device.Viewport.Bounds;
            long before = 0;
            for (int i = 0; i < 100; i++)
            {
                if (i == 50)
                {
                    before = AllocationWindow.Start();
                }

                Submit(first);
                Submit(second);
                Flush(stats);
            }

            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            _device.SetRenderTarget(null);
            return bytes;
        }

        private void Flush(RenderStats stats)
        {
            var frame = SkinnedGpuScene.Frame() with { Lighting = Lighting, Environment = _environment, Shadows = Shadows };
            if (SharedQueue)
            {
                _static.FlushForView(in frame, stats, _queue);
                _skinned.FlushForView(in frame, stats, _queue);
                _queue.Draw(_device, in frame, stats);
                _queue.Clear();
                return;
            }

            _static.Flush(in frame, stats);
            _skinned.Flush(in frame, stats);
        }

        private void Submit(Model model)
        {
            var layer = model.Path == Path.Background ? MeshRenderLayer.Background : MeshRenderLayer.Default;
            var lighting = new ModelLighting(model.Layers, model.Ambient);
            var world = model.IsCaster
                ? Matrix.CreateTranslation(0.0f, 0.0f, 2.0f)
                : Matrix.CreateScale(model.IsWall ? 2.5f : 1.0f)
                    * Matrix.CreateTranslation(model.IsWall ? 0.0f : model.Right ? 2.6f : -2.6f, 0.0f, model.Near ? -9.0f : -10.0f);
            if (model.Kind is Kind.StaticDiffuse or Kind.StaticPbr)
            {
                bool translucent = model.Path == Path.Translucent;
                _static.AddMesh(GetMesh(model.Kind, translucent), world, Matrix.Identity, null, null, null, !model.IsWall, true, null,
                    layer, 0, lighting: lighting);
                return;
            }

            bool blended = model.Path is Path.Translucent or Path.NearestLayer;
            _skinned.AddMesh(_rig, world, _pose, SkinningModeSelection.LinearBlend, true, true,
                model.Kind == Kind.SkinnedDiffuse ? _skinnedDiffuse : null, model.Kind == Kind.SkinnedPbr ? _skinnedPbr : null,
                Vector3.One, 0.0f, blended ? RiggedMaterialBlendMode.Alpha : null, blended ? 0.6f : 1.0f, Vector3.One, 0.0f,
                model.Path == Path.NearestLayer ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers, false,
                layer, 0, SkinnedDissolve.None, lighting: lighting);
        }

        private StaticModelMesh GetMesh(Kind kind, bool translucent)
        {
            if (_meshes.TryGetValue((kind, translucent), out var mesh))
            {
                return mesh;
            }

            MaterialBase material = kind == Kind.StaticPbr
                ? new LitPbrMaterial { BaseColor = new Color(200, 180, 220, 150), Roughness = 0.7f }
                : new LitDiffuseMaterial { DiffuseColor = new Color(200, 180, 220, 150), AmbientColor = Vector3.One, SpecularColor = Vector3.Zero };
            material.RasterizerState = RasterizerState.CullNone;
            if (translucent)
            {
                material.Queue = RenderQueue.Transparent;
                material.BlendState = BlendState.AlphaBlend;
                material.DepthStencilState = DepthStencilState.DepthRead;
            }

            const float half = 2.0f;
            mesh = new StaticModelMesh { Name = "Quad", Material = material };
            mesh.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-half, -half, 0.0f), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-half, half, 0.0f), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(half, half, 0.0f), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(half, -half, 0.0f), Vector3.UnitZ, Vector2.One),
                },
                new uint[] { 0, 1, 2, 0, 2, 3 });
            mesh.Initialize(_device);
            _meshes.Add((kind, translucent), mesh);
            return mesh;
        }

        public void Dispose()
        {
            _device.SetRenderTarget(null);
            foreach (var mesh in _meshes.Values)
            {
                mesh.VertexBuffer.Dispose();
                mesh.IndexBuffer.Dispose();
            }

            _surface.Dispose();
            _texture.Dispose();
            _cube.Dispose();
            _game.Components.Remove(_static);
            _game.Components.Remove(_skinned);
            _static.Dispose();
            _skinned.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }
    }
}
