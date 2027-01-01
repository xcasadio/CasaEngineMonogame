using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using DirectionalLight = CasaEngine.Framework.Rendering.DirectionalLight;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0607 on a real device: a part of a skinned model whose imported material is marked unlit has the colour
/// <c>texel * vertex colour * baseColorFactor</c>, whatever the lights, the ambient and the shadow it receives, in both skinning modes and
/// both colour pipelines; the tints, the dissolve and the fog of the component still apply. The expected values are computed here,
/// without any light. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshUnlitGpuTests
{
    private const int Size = SkinnedGpuScene.Size;
    private const float Alpha = 0.5f;

    private static readonly Color TexelBytes = new(128, 204, 102, 255);
    private static readonly Vector3 Texel = new(128 / 255.0f, 204 / 255.0f, 102 / 255.0f);

    /// <summary>The linear colour factor of the file: not white, so that it is told from a factor left out or sent without its encoding.</summary>
    private static readonly Vector3 LinearFactor = new(0.25f, 0.5f, 0.75f);

    private static readonly Vector3 BaseTarget = new(1.5f, 0.1f, 0.9f);
    private static readonly Vector3 FinalTarget = new(0.1f, 0.9f, 0.5f);
    private static readonly Vector3 FogColor = new(0.2f, 0.3f, 0.9f);

    private static readonly SkinningModeSelection[] Modes = { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion };
    private static readonly bool[] Booleans = { false, true };

    private static Vector3 Modulation => Encode(LinearFactor) * SkinnedGpuScene.MeshColor;

    public enum Light
    {
        None,
        WhiteAmbient,
        Strong,
        Shadowed,

        /// <summary>A light of each type, and an environment map with its ambient and its reflections.</summary>
        Everything,
    }

    private static readonly Light[] Lights = Enum.GetValues<Light>();

    [GpuFact]
    public void AMarkedPart_HasItsBaseColour_WhateverTheLight()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool blend in Booleans)
            foreach (bool viewQueue in Booleans)
            foreach (bool linear in Booleans)
            foreach (var light in Lights)
            {
                Color actual = rig.Draw(Marked(blend), new Options(mode, light, linear, viewQueue));
                AssertPixel(Decoded(Texel * Modulation, linear), blend, actual, $"{mode}, blend={blend}, viewQueue={viewQueue}, linear={linear}, {light}");
            }
        });
    }

    /// <summary>The control of the test above: the same lights do change a part without the mark.</summary>
    [GpuFact]
    public void APartWithoutTheMark_StillFollowsTheLight()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            {
                Color[] pixels = Array.ConvertAll(Lights, light => rig.Draw(Marked(false, unlit: false), new Options(mode, light)));
                Assert.Equal(new Color(0, 0, 0, 255), pixels[(int)Light.None]);
                Assert.True(pixels[(int)Light.Strong].G > pixels[(int)Light.Shadowed].G + 50, $"{mode}: {string.Join(" ", pixels)}");
                Assert.NotEqual(pixels[(int)Light.Strong], pixels[(int)Light.Everything]);
                Assert.True(pixels[(int)Light.WhiteAmbient].G > 50, $"{mode}: {string.Join(" ", pixels)}");
            }
        });
    }

    [GpuFact]
    public void TheBaseTint_ReplacesTheFactorAndTheVertexColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool linear in Booleans)
            foreach (var light in new[] { Light.None, Light.Strong })
            foreach (float amount in new[] { 0.0f, 0.5f, 1.0f })
            {
                Color actual = rig.Draw(Marked(false), new Options(mode, light, linear, BaseTint: BaseTarget, BaseAmount: amount));
                AssertPixel(Decoded(Texel * Vector3.Lerp(Modulation, BaseTarget, amount), linear), false, actual,
                    $"{mode}, linear={linear}, {light}, amount={amount}");
            }
        });
    }

    [GpuFact]
    public void TheFinalTint_ThenTheFog_ApplyToTheUnlitColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool blend in Booleans)
            foreach (bool linear in Booleans)
            foreach (var light in new[] { Light.None, Light.Strong })
            foreach (bool fog in Booleans)
            foreach (float amount in new[] { 0.0f, 0.5f, 1.0f })
            {
                Vector3 expected = Vector3.Lerp(Decoded(Texel * Modulation, linear), Decoded(FinalTarget, linear), amount);
                if (fog)
                {
                    expected = Vector3.Lerp(expected, Decoded(FogColor, linear), 0.5f);
                }

                Color actual = rig.Draw(Marked(blend), new Options(mode, light, linear, Tint: FinalTarget, Amount: amount, Fog: fog));
                AssertPixel(expected, blend, actual, $"{mode}, blend={blend}, linear={linear}, {light}, fog={fog}, amount={amount}");
            }
        });
    }

    [GpuFact]
    public void TheDissolve_KeepsTheUnlitBody_AndPaintsItsEdge()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var edge = new Vector3(1.0f, 0.43f, 0.2f);
            foreach (var mode in Modes)
            foreach (var light in new[] { Light.None, Light.Strong })
            {
                rig.Draw(Marked(false), new Options(mode, light, Dissolve: new SkinnedDissolve(0.5f, edge, 0.1f, 400.0f, 0u)));
                int body = 0, border = 0, rejected = 0;
                foreach (Color pixel in rig.Pixels())
                {
                    if (pixel == SkinnedGpuScene.BackgroundBytes)
                    {
                        rejected++;
                    }
                    else if (Near(edge, pixel))
                    {
                        border++;
                    }
                    else
                    {
                        AssertPixel(Texel * Modulation, false, pixel, $"{mode}, {light}: neither the edge nor the unlit body");
                        body++;
                    }
                }

                Assert.True(body > 0 && border > 0 && rejected > 0, $"{mode}, {light}: {body} body, {border} edge, {rejected} rejected pixels");
            }
        });
    }

    [GpuFact]
    public void OnlyTheMarkedPartOfAModel_IsUnlit_WhateverTheOrder()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool unlitFirst in Booleans)
            {
                var (left, right) = rig.DrawPair(mode, unlitFirst);
                AssertPixel(Texel * Modulation, false, unlitFirst ? left : right, $"{mode}, unlitFirst={unlitFirst}: marked part");
                Assert.Equal(new Color(0, 0, 0, 255), unlitFirst ? right : left);
            }
        });
    }

    [GpuFact]
    public void TheImmediateDraw_ChoosesTheTechniqueOfEachPart_AndPutsTheEffectBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var skinning in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            foreach (bool unlitFirst in Booleans)
            foreach (bool blend in Booleans)
            {
                string label = $"{skinning}, unlitFirst={unlitFirst}, blend={blend}";
                var (left, right, technique) = rig.DrawImmediatePair(skinning, unlitFirst, blend);
                AssertPixel(Texel * Modulation, blend, unlitFirst ? left : right, $"{label}: marked part");
                AssertPixel(Vector3.Zero, blend, unlitFirst ? right : left, $"{label}: lit part");
                Assert.Equal(skinning == SkinningMode.DualQuaternion ? "RiggedModelDrawDualQuaternion" : "RiggedModelDraw", technique);
            }
        });
    }

    /// <summary>The "Lighting only" view shows white where nothing is lit, as it does for a static <c>unlit-texture</c>.</summary>
    [GpuFact]
    public void TheLightingOnlyView_ShowsAMarkedPartWhite()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (var light in new[] { Light.None, Light.Strong })
            {
                var options = new Options(mode, light, Tint: FinalTarget, Amount: 0.5f, BaseTint: BaseTarget, BaseAmount: 0.5f);
                Assert.Equal(Color.White, rig.Draw(Marked(false), options, DebugRenderMode.LightingOnly));
                // The view leaves nothing behind.
                AssertPixel(Texel * Modulation, false, rig.Draw(Marked(false), new Options(mode, light)), $"{mode}, {light}: after the view");
            }
        });
    }

    private static RiggedModelMaterial Marked(bool blend, bool unlit = true) => new()
    {
        Unlit = unlit,
        AlphaMode = blend ? RiggedMaterialAlphaMode.Blend : RiggedMaterialAlphaMode.Opaque,
        BaseColorFactor = new Vector4(LinearFactor, blend ? Alpha : 1.0f),
        EmissiveFactor = new Vector3(0.3f, 0.2f, 0.1f),
    };

    private static Vector3 Encode(Vector3 value) => new(MathF.Pow(value.X, 1 / 2.2f), MathF.Pow(value.Y, 1 / 2.2f), MathF.Pow(value.Z, 1 / 2.2f));

    private static Vector3 Decoded(Vector3 value, bool linear)
        => linear ? new Vector3(MathF.Pow(value.X, 2.2f), MathF.Pow(value.Y, 2.2f), MathF.Pow(value.Z, 2.2f)) : value;

    private static bool Near(Vector3 expected, Color actual)
    {
        Vector3 value = actual.ToVector3();
        return SkinnedGpuScene.Near(expected.X, value.X) && SkinnedGpuScene.Near(expected.Y, value.Y) && SkinnedGpuScene.Near(expected.Z, value.Z);
    }

    private static void AssertPixel(Vector3 colour, bool blend, Color actual, string label)
    {
        Vector3 expected = blend ? Vector3.Lerp(SkinnedGpuScene.BackgroundBytes.ToVector3(), colour, Alpha) : colour;
        Assert.True(Near(expected, actual), $"{label}: expected RGB {expected * 255.0f} but was {actual}");
    }

    private sealed record Options(
        SkinningModeSelection Mode,
        Light Light,
        bool Linear = false,
        bool ViewQueue = false,
        Vector3? Tint = null,
        float Amount = 0.0f,
        Vector3? BaseTint = null,
        float BaseAmount = 0.0f,
        bool Fog = false,
        SkinnedDissolve Dissolve = default);

    private sealed class Rig : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly RenderTarget2D _target;
        private readonly RenderTarget2D _atlas;
        private readonly Texture2D _texture;
        private readonly TextureCube _cube;
        private readonly SkinnedMeshRendererComponent _renderer;
        private readonly StaticMeshRendererComponent _shadowOwner;
        private readonly RiggedModel.RiggedModelMesh _mesh;
        private readonly RiggedModel _model;

        public Rig()
        {
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _atlas = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            _texture = new Texture2D(_device, 1, 1);
            _texture.SetData(new[] { TexelBytes });
            _cube = new TextureCube(_device, 1, false, SurfaceFormat.Color);
            foreach (CubeMapFace face in Enum.GetValues<CubeMapFace>())
            {
                _cube.SetData(face, new[] { new Color(250, 90, 20) });
            }

            _renderer = new SkinnedMeshRendererComponent(_game);
            _renderer.Initialize();
            _renderer.MountShaders(new AssetContentManager());
            // In a game the skinned renderer reads the shadow resources of the static one.
            _shadowOwner = new StaticMeshRendererComponent(_game);
            typeof(SkinnedMeshRendererComponent).GetField("_staticMeshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(_renderer, _shadowOwner);
            _mesh = Mesh(100.0f);
            _model = new RiggedModel { Meshes = new[] { _mesh } };
        }

        public Color Draw(RiggedModelMaterial material, Options options, DebugRenderMode? view = null)
        {
            if (view is not { } mode)
            {
                return Draw(material, options, (RenderDebugState)null);
            }

            // As the render pipeline does it: the white copy the first draw asks for is made before the next one.
            var state = new RenderDebugState { Mode = mode };
            Draw(material, options, state);
            state.WhiteCopies.Make(_device, new ShaderWrapper(_game.Content.Load<Effect>(BuiltInShaderCatalog.DebugViewContentName)), 1);
            Color pixel = Draw(material, options, state);
            state.WhiteCopies.Release();
            return pixel;
        }

        private Color Draw(RiggedModelMaterial material, Options options, RenderDebugState state)
        {
            _mesh.ImportedMaterial = material;
            var frame = Frame(options) with { DebugState = state };
            SkinnedGpuScene.Begin(_device, _target);
            _renderer.AddMesh(_model, Matrix.Identity, new SkinnedGpuScene.Pose(), options.Mode, false, true, null, null,
                options.Tint ?? Vector3.One, options.Amount, null, 1.0f, options.BaseTint ?? Vector3.One, options.BaseAmount,
                SkinnedBlendLayering.AllLayers, options.Dissolve);
            Submit(in frame, options.ViewQueue);
            return SkinnedGpuScene.ReadPixel(_device, _target, Size / 2, Size / 2);
        }

        public Color[] Pixels()
        {
            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }

        /// <summary>Two parts of one model side by side, one marked and one not, without any light.</summary>
        public (Color Left, Color Right) DrawPair(SkinningModeSelection mode, bool unlitFirst)
        {
            var model = Pair(unlitFirst);
            var frame = Frame(new Options(mode, Light.None));
            SkinnedGpuScene.Begin(_device, _target);
            _renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, false, true, null, null);
            Submit(in frame, false);
            return (SkinnedGpuScene.ReadPixel(_device, _target, 8, Size / 2), SkinnedGpuScene.ReadPixel(_device, _target, 24, Size / 2));
        }

        public (Color Left, Color Right, string Technique) DrawImmediatePair(SkinningMode skinning, bool unlitFirst, bool blend)
        {
            using var effect = _game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName).Clone();
            var shader = new ShaderWrapper(effect);
            var frame = Frame(new Options(SkinningModeSelection.LinearBlend, Light.None));
            var context = new RenderContext { Device = _device, Frame = frame, Lighting = frame.Lighting, Stats = new RenderStats() };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);

            var model = Pair(unlitFirst, blend);
            model.Effect = effect;
            model.SkinningMode = skinning;
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -SkinnedGpuScene.Distance);
            SkinnedGpuScene.Begin(_device, _target);
            model.Draw(_device, Matrix.Identity, frame.ViewProjection);
            return (SkinnedGpuScene.ReadPixel(_device, _target, 8, Size / 2), SkinnedGpuScene.ReadPixel(_device, _target, 24, Size / 2),
                effect.CurrentTechnique.Name);
        }

        public void Dispose()
        {
            _device.SetRenderTarget(null);
            _game.Components.Remove(_renderer);
            _game.Components.Remove(_shadowOwner);
            _renderer.Dispose();
            _shadowOwner.Dispose();
            _texture.Dispose();
            _cube.Dispose();
            _target.Dispose();
            _atlas.Dispose();
        }

        private RiggedModel Pair(bool unlitFirst, bool blend = false)
        {
            var left = Mesh(2.0f, -3.0f);
            var right = Mesh(2.0f, 3.0f);
            left.ImportedMaterial = Marked(blend, unlitFirst);
            right.ImportedMaterial = Marked(blend, !unlitFirst);
            return new RiggedModel { Meshes = new[] { left, right } };
        }

        private RiggedModel.RiggedModelMesh Mesh(float half, float x = 0.0f)
        {
            var mesh = SkinnedGpuScene.Quad(_device, half);
            for (int i = 0; i < mesh.Vertices.Length; i++)
            {
                mesh.Vertices[i].Position.X += x;
            }

            mesh.VertexBuffer.SetData(mesh.Vertices);
            mesh.Texture = _texture;
            return mesh;
        }

        private RenderFrame Frame(Options options)
        {
            var lighting = new LightingContext { AmbientColor = options.Light == Light.WhiteAmbient ? Vector3.One : Vector3.Zero };
            var shadows = _shadowOwner.ShadowResources;
            shadows.Clear();
            if (options.Light is Light.Strong or Light.Shadowed or Light.Everything)
            {
                lighting.AddDirectionalLight(new DirectionalLight(-Vector3.UnitZ, new Vector3(2.0f), Vector3.One, castShadows: true));
            }

            if (options.Light == Light.Everything)
            {
                var near = new Vector3(0.0f, 0.0f, 2.0f - SkinnedGpuScene.Distance);
                lighting.AmbientColor = new Vector3(0.4f);
                lighting.AddPointLight(new PointLight(near, new Vector3(0.9f, 0.1f, 0.1f), Vector3.One, 20.0f));
                lighting.AddSpotLight(new SpotLight(near, -Vector3.UnitZ, new Vector3(0.1f, 0.1f, 0.9f), Vector3.One, 20.0f, 0.5f, 0.9f));
            }

            var frame = SkinnedGpuScene.Frame() with { Lighting = lighting };
            if (options.Light == Light.Shadowed)
            {
                // A map whose every texel is at the light: all that the light sees is in the shadow.
                _device.SetRenderTarget(_atlas);
                _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.Zero, 1.0f, 0);
                shadows.ShadowMapAtlas = _atlas;
                shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection, new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));
            }

            var environment = frame.Environment with { LinearColorActive = options.Linear };
            if (options.Light == Light.Everything)
            {
                environment = environment with
                {
                    AmbientColor = new Vector3(0.4f),
                    AmbientIntensity = 1.0f,
                    SpecularIntensity = 1.0f,
                    SpecularEnvironmentCubemap = _cube,
                };
            }

            if (options.Fog)
            {
                // A linear fog far past its end everywhere: its maximum opacity.
                environment = environment with { FogMode = FogMode.Linear, FogColor = FogColor, FogStart = 0.0f, FogEnd = 1.0f, FogMaxOpacity = 0.5f };
            }

            return frame with { Environment = environment };
        }

        private void Submit(in RenderFrame frame, bool viewQueue)
        {
            if (!viewQueue)
            {
                _renderer.Flush(in frame, new RenderStats());
                return;
            }

            var queue = new ViewTransparentQueue();
            _renderer.FlushForView(in frame, new RenderStats(), queue);
            queue.Draw(_device, in frame, new RenderStats());
            queue.Clear();
        }
    }
}
