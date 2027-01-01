using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using DirectionalLight = CasaEngine.Framework.Rendering.DirectionalLight;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0607 on a real device: what a skinned mesh component can do to a model works the same on a part marked unlit. The reference is the
/// same model without the mark under a white ambient and no light, where the lit technique gives the texel times the vertex colour: the
/// marked model, under no ambient and a strong light, gives the same image. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshUnlitFeatureGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    private static readonly SkinningModeSelection[] Modes = { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion };
    private static readonly bool[] Booleans = { false, true };

    /// <summary>How the model of two layers, the nearest one at the left, is submitted.</summary>
    private sealed record Case(
        string Name,
        RiggedMaterialAlphaMode AlphaMode = RiggedMaterialAlphaMode.Opaque,
        RiggedMaterialBlendMode BlendMode = RiggedMaterialBlendMode.Alpha,
        RiggedMaterialBlendMode? Override = null,
        float Opacity = 1.0f,
        SkinnedBlendLayering Layering = SkinnedBlendLayering.AllLayers,
        bool DoubleSided = true,
        bool SeenFromBehind = false,
        float Occlusion = 0.0f,
        float Dissolve = 0.0f,
        bool Flipbook = false);

    private static readonly Case Plain = new("plain");

    private static readonly Case[] Cases =
    {
        new("cut-out", RiggedMaterialAlphaMode.Mask),
        new("alpha blend of the file", RiggedMaterialAlphaMode.Blend),
        new("additive blend of the file", RiggedMaterialAlphaMode.Blend, RiggedMaterialBlendMode.Additive),
        new("subtractive blend of the file", RiggedMaterialAlphaMode.Blend, RiggedMaterialBlendMode.Subtractive),
        new("alpha blend of the component", Override: RiggedMaterialBlendMode.Alpha, Opacity: 0.4f),
        new("additive blend of the component", Override: RiggedMaterialBlendMode.Additive, Opacity: 0.4f),
        new("subtractive blend of the component", Override: RiggedMaterialBlendMode.Subtractive, Opacity: 0.4f),
        new("nearest layer", Override: RiggedMaterialBlendMode.Additive, Opacity: 0.4f, Layering: SkinnedBlendLayering.NearestLayer),
        new("single-sided seen from behind", DoubleSided: false, SeenFromBehind: true),
        new("double-sided seen from behind", SeenFromBehind: true),
        new("camera occlusion", Occlusion: 0.5f),
        new("dissolve", Dissolve: 0.5f),
        new("flipbook", Flipbook: true),
    };

    [GpuFact]
    public void EveryFeature_GivesTheImageOfTheLitModelUnderAWhiteAmbient()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool viewQueue in Booleans)
            {
                Color[] plain = rig.Draw(Plain, mode, viewQueue, unlit: true);
                AssertSame(rig.Draw(Plain, mode, viewQueue, unlit: false), plain, $"{mode}, viewQueue={viewQueue}, plain");
                foreach (var item in Cases)
                {
                    string label = $"{mode}, viewQueue={viewQueue}, {item.Name}";
                    Color[] marked = rig.Draw(item, mode, viewQueue, unlit: true);
                    AssertSame(rig.Draw(item, mode, viewQueue, unlit: false), marked, label);
                    // The case shows something: its feature changes the image.
                    Assert.False(plain.AsSpan().SequenceEqual(marked), $"{label}: the image of the plain case");
                }
            }
        });
    }

    [GpuFact]
    public void AMaterialOfTheComponent_WinsOverTheMark()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var diffuse = new LitDiffuseMaterial { DiffuseColor = new Color(200, 120, 90) };
            var pbr = new LitPbrMaterial { BaseColor = new Color(200, 120, 90) };
            foreach (var mode in Modes)
            foreach (bool viewQueue in Booleans)
            foreach (bool usePbr in Booleans)
            {
                Color[] Draw(bool unlit) => rig.Draw(Plain, mode, viewQueue, unlit, strongLight: true, usePbr ? null : diffuse, usePbr ? pbr : null);

                Color[] without = Draw(false);
                Assert.True(without.AsSpan().SequenceEqual(Draw(true)), $"{mode}, viewQueue={viewQueue}, pbr={usePbr}");
                Assert.False(without.AsSpan().SequenceEqual(rig.Draw(Plain, mode, viewQueue, unlit: true)), "the material shows nothing");
            }
        });
    }

    [GpuFact]
    public void AMarkedPart_CastsTheShadowOfALitOne_AndABlendedOneCastsNone()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            {
                float[] lit = rig.DrawShadow(new Case("cut-out", RiggedMaterialAlphaMode.Mask), mode, unlit: false);
                Assert.Contains(lit, depth => depth < 0.999f);
                Assert.Contains(lit, depth => depth == 1.0f);
                Assert.Equal(lit, rig.DrawShadow(new Case("cut-out", RiggedMaterialAlphaMode.Mask), mode, unlit: true));
                Assert.All(rig.DrawShadow(new Case("blend", RiggedMaterialAlphaMode.Blend), mode, unlit: true), depth => Assert.Equal(1.0f, depth));
            }
        });
    }

    [GpuTheory]
    [InlineData(nameof(DebugRenderMode.Unlit))]
    [InlineData(nameof(DebugRenderMode.Normals))]
    [InlineData(nameof(DebugRenderMode.Depth))]
    [InlineData(nameof(DebugRenderMode.Overdraw))]
    public void ADebugViewThatReplacesTheShader_IsTheOneOfALitPart(string view)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var state = new RenderDebugState { Mode = Enum.Parse<DebugRenderMode>(view) };
            foreach (var mode in Modes)
            {
                Color[] lit = rig.Draw(Plain, mode, false, unlit: false, debug: state);
                Assert.Equal(lit, rig.Draw(Plain, mode, false, unlit: true, debug: state));
                Assert.Contains(lit, pixel => pixel != SkinnedGpuScene.BackgroundBytes);
            }

            Assert.Equal(0, state.SkippedItems);
        });
    }

    [GpuFact]
    public void AMarkedModel_AllocatesNothingMoreThanALitOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var item in new[] { Plain, new Case("blend", RiggedMaterialAlphaMode.Blend) })
            {
                long lit = rig.MeasureFlushes(item, unlit: false);
                long unlit = rig.MeasureFlushes(item, unlit: true);
                Assert.True(lit == unlit, $"{item.Name}: {unlit} bytes marked, {lit} without the mark");
            }
        });
    }

    // One quantization step: the lit technique multiplies by white light where the unlit one multiplies by nothing.
    private static void AssertSame(Color[] expected, Color[] actual, string label)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            Color e = expected[i], a = actual[i];
            Assert.True(Math.Abs(e.R - a.R) <= 1 && Math.Abs(e.G - a.G) <= 1 && Math.Abs(e.B - a.B) <= 1 && Math.Abs(e.A - a.A) <= 1,
                $"{label}: pixel {i % Size}, {i / Size} is {a}, expected {e}");
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly RenderTarget2D _target;
        private readonly RenderTarget2D _atlas;
        private readonly Texture2D _texture;
        private readonly SkinnedMeshRendererComponent _renderer;
        private readonly RiggedModel _model;
        private readonly RenderFrame _whiteAmbient;
        private readonly RenderFrame _strongLight;

        public Rig()
        {
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _atlas = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            _texture = new Texture2D(_device, 4, 4);
            // Sixteen colours and alphas; the texel (0, 0) is the region of the flipbook, and the alphas lie on both sides of the cut-off.
            _texture.SetData(Enumerable.Range(0, 16).Select(i => new Color(255 - i * 9, 60 + i * 12, 240 - i * 14, i % 3 == 0 ? 60 : 230)).ToArray());
            _renderer = new SkinnedMeshRendererComponent(_game);
            _renderer.Initialize();
            _renderer.MountShaders(new AssetContentManager());
            _model = new RiggedModel { Meshes = new[] { Mesh(5.0f, 0.0f, 0.0f), Mesh(2.0f, -2.0f, 1.5f) } };
            _whiteAmbient = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
            var light = new LightingContext { AmbientColor = Vector3.Zero };
            light.AddDirectionalLight(new DirectionalLight(Vector3.Normalize(new Vector3(0.3f, -0.2f, -1.0f)), new Vector3(1.5f), Vector3.One));
            _strongLight = _whiteAmbient with { Lighting = light };
        }

        /// <summary>The image of the model: under the strong light when it is marked or asked for, under the white ambient otherwise.</summary>
        public Color[] Draw(Case item, SkinningModeSelection mode, bool viewQueue, bool unlit, bool strongLight = false,
            LitDiffuseMaterial diffuse = null, LitPbrMaterial pbr = null, RenderDebugState debug = null)
        {
            Prepare(item, unlit);
            var frame = (unlit || strongLight ? _strongLight : _whiteAmbient) with { DebugState = debug };
            SkinnedGpuScene.Begin(_device, _target);
            Add(item, mode, new SkinnedGpuScene.Pose(), diffuse, pbr);
            if (viewQueue)
            {
                var queue = new ViewTransparentQueue();
                _renderer.FlushForView(in frame, new RenderStats(), queue);
                queue.Draw(_device, in frame, new RenderStats());
                queue.Clear();
            }
            else
            {
                _renderer.Flush(in frame, new RenderStats());
            }

            _device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }

        public float[] DrawShadow(Case item, SkinningModeSelection mode, bool unlit)
        {
            Prepare(item, unlit);
            var shadows = new ForwardShadowResources { ShadowMapAtlas = _atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, _strongLight.ViewProjection, new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));
            SkinnedGpuScene.Begin(_device, _target);
            _device.SetRenderTarget(_atlas);
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
            _device.SetRenderTarget(_target);
            Add(item, mode, new SkinnedGpuScene.Pose(), null, null);
            var context = new RenderContext { Device = _device, Frame = _strongLight, Stats = new RenderStats(), Shadows = shadows };
            _renderer.DrawShadowCasters(in context);
            _renderer.Flush(in _strongLight, new RenderStats());
            _device.SetRenderTarget(null);
            var depths = new float[Size * Size];
            _atlas.GetData(depths);
            return depths;
        }

        /// <summary>The bytes allocated by 64 warm frames.</summary>
        public long MeasureFlushes(Case item, bool unlit)
        {
            Prepare(item, unlit);
            var pose = new SkinnedGpuScene.Pose();
            var stats = new RenderStats();
            SkinnedGpuScene.Begin(_device, _target);
            for (int i = 0; i < 32; i++)
            {
                Add(item, SkinningModeSelection.LinearBlend, pose, null, null);
                _renderer.Flush(in _strongLight, stats);
            }

            long start = AllocationWindow.Start();
            for (int i = 0; i < 64; i++)
            {
                Add(item, SkinningModeSelection.LinearBlend, pose, null, null);
                _renderer.Flush(in _strongLight, stats);
            }

            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            _device.SetRenderTarget(null);
            return bytes;
        }

        public void Dispose()
        {
            _device.SetRenderTarget(null);
            _game.Components.Remove(_renderer);
            _renderer.Dispose();
            _texture.Dispose();
            _target.Dispose();
            _atlas.Dispose();
        }

        private void Prepare(Case item, bool unlit)
        {
            foreach (var mesh in _model.Meshes)
            {
                mesh.IsDoubleSided = item.DoubleSided;
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    Unlit = unlit,
                    AlphaMode = item.AlphaMode,
                    BlendMode = item.BlendMode,
                    DoubleSided = item.DoubleSided,
                    // No image of its own: its alpha is the one of the texture of the mesh.
                    BaseColorTexture = new RiggedMaterialTexture(),
                };
            }
        }

        private void Add(Case item, SkinningModeSelection mode, SkinnedGpuScene.Pose pose, LitDiffuseMaterial diffuse, LitPbrMaterial pbr)
        {
            // The pose moves the model away from the origin, so the half turn is made around its own centre.
            var world = item.SeenFromBehind
                ? Matrix.CreateTranslation(0.0f, 0.0f, SkinnedGpuScene.Distance) * Matrix.CreateRotationY(MathHelper.Pi)
                    * Matrix.CreateTranslation(0.0f, 0.0f, -SkinnedGpuScene.Distance)
                : Matrix.Identity;
            _renderer.AddMesh(_model, world, pose, mode, true, true, diffuse, pbr, Vector3.One, 0.0f, item.Override, item.Opacity,
                Vector3.One, 0.0f, item.Layering, false, MeshRenderLayer.Default, 0,
                item.Dissolve > 0.0f ? new SkinnedDissolve(item.Dissolve, new Vector3(1.0f, 0.4f, 0.1f), 0.1f, 8.0f, 3u) : SkinnedDissolve.None,
                item.Occlusion, null, item.Flipbook ? Region.Instance : null);
        }

        private RiggedModel.RiggedModelMesh Mesh(float half, float x, float z)
        {
            var mesh = SkinnedGpuScene.Quad(_device, half);
            for (int i = 0; i < mesh.Vertices.Length; i++)
            {
                mesh.Vertices[i].Position += new Vector3(x, 0.0f, z);
            }

            mesh.VertexBuffer.SetData(mesh.Vertices);
            mesh.Texture = _texture;
            mesh.TextureName = "Face";
            mesh.UseNearestFiltering = true;
            return mesh;
        }
    }

    private sealed class Region : ISkinnedMeshTextureRegionSource
    {
        public static readonly Region Instance = new();

        public bool TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin)
        {
            source = new Rectangle(0, 0, 1, 1);
            frameOrigin = new Point(2, 2);
            return true;
        }
    }
}
