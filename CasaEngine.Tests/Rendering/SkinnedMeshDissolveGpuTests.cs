using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0386 through the skinned renderer on a real device: the dissolve a component gives <see cref="SkinnedMeshRendererComponent.AddMesh(RiggedModel, Matrix, ISkinnedMeshPoseProvider, SkinningModeSelection, bool, bool, LitDiffuseMaterial, LitPbrMaterial, Vector3, float, RiggedMaterialBlendMode?, float, Vector3, float, SkinnedBlendLayering, SkinnedDissolve)"/>
/// reaches the colour pass (renderer list and view queue, opaque and blended, nearest layer included), the shadow pass and the scene depth
/// pre-pass, which reject the same pixels; the constants are neutral after a flush; the immediate draw is never dissolved. The square
/// fills the 32 x 32 target of <see cref="SkinnedGpuScene"/>. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshDissolveGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    /// <summary>The half side of the square: the view half extent at the distance of the scene is about 5.77.</summary>
    private const float Half = 6.0f;

    private static readonly Color BackgroundBytes = SkinnedGpuScene.BackgroundBytes;
    private static readonly Vector3 EdgeColor = new(1.0f, 0.43f, 0.2f);
    private static readonly SkinningModeSelection[] Modes = { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion };
    private static readonly bool[] Booleans = { false, true };

    private enum Kind
    {
        Opaque,
        Alpha,
        AdditiveNearestLayer,
    }

    private static readonly Kind[] Kinds = { Kind.Opaque, Kind.Alpha, Kind.AdditiveNearestLayer };

    [GpuFact]
    public void ANeutralDissolve_GivesTheBytesOfTheOverloadWithoutIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                Color[] without = rig.Draw(mode, kind, viewQueue, null);
                Color[] none = rig.Draw(mode, kind, viewQueue, SkinnedDissolve.None);
                Color[] zero = rig.Draw(mode, kind, viewQueue, new SkinnedDissolve(0.0f, new Vector3(3.0f, 0.0f, 0.0f), 1.0f, 2.0f, 7u));
                Assert.True(without.AsSpan().SequenceEqual(none), $"{mode}, {kind}, viewQueue={viewQueue}: None");
                Assert.True(without.AsSpan().SequenceEqual(zero), $"{mode}, {kind}, viewQueue={viewQueue}: an amount of 0");
            }
        });
    }

    [GpuFact]
    public void AnAmountOfOne_DrawsNothing_OnEveryPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                Color[] pixels = rig.Draw(mode, kind, viewQueue, Dissolve(1.0f));
                Assert.True(Array.TrueForAll(pixels, pixel => pixel == BackgroundBytes), $"{mode}, {kind}, viewQueue={viewQueue}: pixels drawn");
            }
        });
    }

    [GpuFact]
    public void AnAmountOfHalf_RejectsAShare_AndPaintsTheEdge_OnEveryPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                string label = $"{mode}, {kind}, viewQueue={viewQueue}";
                Color[] body = rig.Draw(mode, kind, viewQueue, null);
                Color[] pixels = rig.Draw(mode, kind, viewQueue, Dissolve(0.5f));
                int rejected = 0;
                int edge = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i] == BackgroundBytes)
                    {
                        rejected++;
                    }
                    else if (pixels[i] != body[i])
                    {
                        edge++;
                    }
                }

                float share = (float)rejected / pixels.Length;
                Assert.True(share is > 0.25f and < 0.75f, $"{label}: rejected share {share}");
                Assert.True(edge > 0, $"{label}: no edge pixel");
                if (kind == Kind.Opaque)
                {
                    // An opaque edge pixel is the edge colour itself.
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i] != BackgroundBytes && pixels[i] != body[i])
                        {
                            Vector4 value = pixels[i].ToVector4();
                            Assert.True(SkinnedGpuScene.Near(EdgeColor.X, value.X) && SkinnedGpuScene.Near(EdgeColor.Y, value.Y)
                                && SkinnedGpuScene.Near(EdgeColor.Z, value.Z), $"{label}: edge pixel {i} is {pixels[i]}");
                        }
                    }
                }
            }
        });
    }

    [GpuFact]
    public void TheSeed_ChangesThePattern_AndTheSameSeedGivesTheSameOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Color[] first = rig.Draw(SkinningModeSelection.LinearBlend, Kind.Opaque, false, Dissolve(0.5f, seed: 1u));
            Color[] again = rig.Draw(SkinningModeSelection.LinearBlend, Kind.Opaque, false, Dissolve(0.5f, seed: 1u));
            Color[] other = rig.Draw(SkinningModeSelection.LinearBlend, Kind.Opaque, false, Dissolve(0.5f, seed: 2u));
            Assert.True(first.AsSpan().SequenceEqual(again));
            Assert.False(first.AsSpan().SequenceEqual(other));
        });
    }

    [GpuFact]
    public void TheShadowAndTheSceneDepth_OfAnOpaqueBody_AreEatenLikeItsColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var device = rig.Device;
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            using var atlas = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var frame = rig.Frame;
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            // The light sees what the camera sees: the three passes rasterize the same pixels.
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection, new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

            foreach (var mode in Modes)
            foreach (float amount in new[] { 0.3f, 0.5f, 0.7f })
            {
                string label = $"{mode}, amount={amount}";
                bool[] colour = Kept(rig.Draw(mode, Kind.Opaque, false, Dissolve(amount)), pixel => pixel != BackgroundBytes);

                var prepass = new SceneDepthPrepass();
                SkinnedGpuScene.Begin(device, rig.Target);
                Assert.True(prepass.Activate(device, depth));
                rig.Add(mode, Kind.Opaque, Dissolve(amount));
                rig.Renderer.Flush(frame with { SceneDepth = prepass }, new RenderStats());
                prepass.Deactivate();
                device.SetRenderTarget(null);
                var depthValues = new float[Size * Size];
                depth.GetData(depthValues);
                bool[] sceneDepth = Kept(depthValues, value => value != SceneDepthPrepass.BackgroundDepth);

                SkinnedGpuScene.Begin(device, rig.Target);
                device.SetRenderTarget(atlas);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                device.SetRenderTarget(rig.Target);
                rig.Add(mode, Kind.Opaque, Dissolve(amount));
                var context = new RenderContext { Device = device, Frame = frame, Stats = new RenderStats(), Shadows = shadows };
                rig.Renderer.DrawShadowCasters(in context);
                rig.Renderer.Flush(in frame, new RenderStats());
                device.SetRenderTarget(null);
                var shadowValues = new float[Size * Size];
                atlas.GetData(shadowValues);
                bool[] shadow = Kept(shadowValues, value => value < 0.999f);

                int kept = Count(colour);
                Assert.True(kept > 0 && kept < colour.Length, $"{label}: {kept} pixels kept");
                Assert.True(Differences(colour, sceneDepth) == 0, $"{label}: scene depth differs on {Differences(colour, sceneDepth)} pixels");
                Assert.True(Differences(colour, shadow) == 0, $"{label}: shadow differs on {Differences(colour, shadow)} pixels");
            }
        });
    }

    [GpuFact]
    public void TheAmount_IsNeutral_AfterAFlush_AndAfterClearingTheTransparentMeshes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var shader = (ShaderWrapper)typeof(SkinnedMeshRendererComponent)
                .GetField("_shader", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Renderer)!;
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                rig.Draw(SkinningModeSelection.LinearBlend, kind, viewQueue, Dissolve(0.5f));
                Assert.True(0.0f == shader.GetParameter(ShaderParameterNames.SkinnedDissolveAmount).GetValueSingle(), $"{kind}, viewQueue={viewQueue}");
            }

            shader.SetParameter(ShaderParameterNames.SkinnedDissolveAmount, 0.5f);
            rig.Renderer.ClearTransparentMeshes();
            Assert.True(0.0f == shader.GetParameter(ShaderParameterNames.SkinnedDissolveAmount).GetValueSingle(), "after ClearTransparentMeshes");
        });
    }

    [GpuFact]
    public void ADissolvedComponent_DoesNotDissolveTheNextOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var left = SkinnedGpuScene.Quad(rig.Device, 2.0f);
            var right = SkinnedGpuScene.Quad(rig.Device, 2.0f);
            left.ImportedMaterial = OpaqueMaterial();
            right.ImportedMaterial = OpaqueMaterial();
            var leftModel = new RiggedModel { Meshes = new[] { left } };
            var rightModel = new RiggedModel { Meshes = new[] { right } };
            foreach (var mode in Modes)
            {
                SkinnedGpuScene.Begin(rig.Device, rig.Target);
                rig.Renderer.AddMesh(leftModel, Matrix.CreateTranslation(-3.0f, 0.0f, 0.0f), new SkinnedGpuScene.Pose(), mode, true, true, null, null,
                    Vector3.One, 0.0f, null, 1.0f, Vector3.One, 0.0f, SkinnedBlendLayering.AllLayers, Dissolve(1.0f));
                rig.Renderer.AddMesh(rightModel, Matrix.CreateTranslation(3.0f, 0.0f, 0.0f), new SkinnedGpuScene.Pose(), mode, true, true, null, null);
                rig.Renderer.Flush(rig.Frame, new RenderStats());

                Assert.Equal(BackgroundBytes, SkinnedGpuScene.ReadPixel(rig.Device, rig.Target, 8, Size / 2));
                Assert.NotEqual(BackgroundBytes, SkinnedGpuScene.ReadPixel(rig.Device, rig.Target, 24, Size / 2));
            }
        });
    }

    [GpuFact]
    public void TheImmediateDraw_IsNotDissolved_EvenWhenTheEffectWasLeftDissolved()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName).Clone();
            var shader = new ShaderWrapper(effect);
            var frame = SkinnedGpuScene.Frame();
            var context = new RenderContext { Device = device, Frame = frame, Lighting = new LightingContext { AmbientColor = Vector3.One }, Stats = new RenderStats() };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);
            shader.SetParameter(ShaderParameterNames.SkinnedDissolveAmount, 1.0f);

            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Color.White });
            var mesh = SkinnedGpuScene.Quad(device, 100.0f);
            mesh.Texture = texture;
            mesh.ImportedMaterial = OpaqueMaterial();
            var model = new RiggedModel { Effect = effect, Meshes = new[] { mesh } };
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -SkinnedGpuScene.Distance);
            foreach (var skinning in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                model.SkinningMode = skinning;
                SkinnedGpuScene.Begin(device, target);
                model.Draw(device, Matrix.Identity, frame.ViewProjection);
                Assert.NotEqual(BackgroundBytes, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2));
            }
        });
    }

    /// <summary>
    /// The dissolve allocates nothing: its submission allocates no byte, and on each of the four draw paths (shadow, scene depth,
    /// nearest layer depth, colour) a dissolved draw allocates exactly the bytes of the same draw without dissolve. The draw of this
    /// test allocates a few bytes per frame with or without dissolve (the shadow pass and the flush with a scene depth target): the
    /// renderer allocation tests that measure a whole draw use neither of them.
    /// </summary>
    [GpuFact]
    public void ADissolvedDraw_AllocatesNothingMoreThanTheSameDrawWithoutDissolve()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var device = rig.Device;
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            using var atlas = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, rig.Frame.ViewProjection, new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));
            var prepass = new SceneDepthPrepass();
            var stats = new RenderStats();
            var pose = new SkinnedGpuScene.Pose();
            var queue = new ViewTransparentQueue();
            var neutral = SkinnedDissolve.None;
            var dissolved = Dissolve(0.5f);

            // Bytes of the submission, of the shadow casters and of the flush of one frame.
            (long Add, long Shadow, long Flush) DrawOnce(Kind kind, bool viewQueue, in SkinnedDissolve dissolve)
            {
                SkinnedGpuScene.Begin(device, rig.Target);
                Assert.True(prepass.Activate(device, depth));
                var frame = rig.Frame with { SceneDepth = prepass };
                var context = new RenderContext { Device = device, Frame = frame, Stats = stats, Shadows = shadows };
                long start = AllocationWindow.Start();
                rig.Add(kind, pose, dissolve);
                long add = GC.GetAllocatedBytesForCurrentThread() - start;
                start = AllocationWindow.Start();
                rig.Renderer.DrawShadowCasters(in context);
                long shadow = GC.GetAllocatedBytesForCurrentThread() - start;
                start = AllocationWindow.Start();
                if (viewQueue)
                {
                    rig.Renderer.FlushForView(in frame, stats, queue);
                    queue.Draw(device, in frame, stats);
                    queue.Clear();
                }
                else
                {
                    rig.Renderer.Flush(in frame, stats);
                }

                long flush = GC.GetAllocatedBytesForCurrentThread() - start;
                prepass.Deactivate();
                return (add, shadow, flush);
            }

            (long Add, long Shadow, long Flush) Measure(Kind kind, bool viewQueue, SkinnedDissolve dissolve)
            {
                for (int warm = 0; warm < 32; warm++)
                {
                    DrawOnce(kind, viewQueue, in dissolve);
                }

                (long Add, long Shadow, long Flush) total = default;
                for (int draw = 0; draw < 64; draw++)
                {
                    var bytes = DrawOnce(kind, viewQueue, in dissolve);
                    total = (total.Add + bytes.Add, total.Shadow + bytes.Shadow, total.Flush + bytes.Flush);
                }

                return total;
            }

            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                var without = Measure(kind, viewQueue, neutral);
                var with = Measure(kind, viewQueue, dissolved);
                string label = $"{kind}, viewQueue={viewQueue}";
                Assert.True(with.Add == 0, $"{label}: 64 dissolved submissions allocated {with.Add} bytes");
                Assert.True(with.Shadow == without.Shadow, $"{label}: shadow casters, {with.Shadow} bytes dissolved, {without.Shadow} without");
                Assert.True(with.Flush == without.Flush, $"{label}: flush, {with.Flush} bytes dissolved, {without.Flush} without");
            }

            device.SetRenderTarget(null);
        });
    }

    private static SkinnedDissolve Dissolve(float amount, uint seed = 0u) => new(amount, EdgeColor, 0.1f, SkinnedDissolve.DefaultNoiseCells, seed);

    private static bool[] Kept<T>(T[] values, Predicate<T> kept)
    {
        var result = new bool[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            result[i] = kept(values[i]);
        }

        return result;
    }

    private static int Count(bool[] values) => Array.FindAll(values, value => value).Length;

    private static int Differences(bool[] left, bool[] right)
    {
        int count = 0;
        for (int i = 0; i < left.Length; i++)
        {
            count += left[i] != right[i] ? 1 : 0;
        }

        return count;
    }

    /// <summary>An opaque imported material: the blended kinds come from the blend override of the component.</summary>
    private static RiggedModelMaterial OpaqueMaterial() => new() { AlphaMode = RiggedMaterialAlphaMode.Opaque, BaseColorFactor = Vector4.One };

    /// <summary>The renderer, the 32 x 32 target and a square that fills it.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly Game _game;
        private readonly RenderTarget2D _target;
        private readonly RiggedModel _model;

        public Rig()
        {
            _game = GpuDeviceHost.Instance.Game;
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            _target = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            Renderer = new SkinnedMeshRendererComponent(_game);
            Renderer.Initialize();
            Renderer.MountShaders(new AssetContentManager());
            var mesh = SkinnedGpuScene.Quad(Device, Half);
            mesh.ImportedMaterial = OpaqueMaterial();
            _model = new RiggedModel { Meshes = new[] { mesh } };
            Frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
        }

        public GraphicsDevice Device { get; }

        public SkinnedMeshRendererComponent Renderer { get; }

        public RenderTarget2D Target => _target;

        public RenderFrame Frame { get; }

        /// <summary>Submits the square with a dissolve, a given pose and the linear blend skinning, without allocating.</summary>
        public void Add(Kind kind, SkinnedGpuScene.Pose pose, SkinnedDissolve dissolve)
        {
            Renderer.AddMesh(_model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, true, true, null, null,
                Vector3.One, 0.0f, Blend(kind), kind == Kind.Alpha ? 0.6f : 1.0f, Vector3.One, 0.0f, Layering(kind), dissolve);
        }

        private static RiggedMaterialBlendMode? Blend(Kind kind) => kind switch
        {
            Kind.Alpha => RiggedMaterialBlendMode.Alpha,
            Kind.AdditiveNearestLayer => RiggedMaterialBlendMode.Additive,
            _ => null,
        };

        private static SkinnedBlendLayering Layering(Kind kind)
            => kind == Kind.AdditiveNearestLayer ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers;

        /// <summary>Submits the square; a null dissolve takes the overload without it.</summary>
        public void Add(SkinningModeSelection mode, Kind kind, SkinnedDissolve? dissolve)
        {
            RiggedMaterialBlendMode? blend = kind switch
            {
                Kind.Alpha => RiggedMaterialBlendMode.Alpha,
                Kind.AdditiveNearestLayer => RiggedMaterialBlendMode.Additive,
                _ => null,
            };
            float opacity = kind == Kind.Alpha ? 0.6f : 1.0f;
            var layering = kind == Kind.AdditiveNearestLayer ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers;
            if (dissolve is { } value)
            {
                Renderer.AddMesh(_model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, null,
                    Vector3.One, 0.0f, blend, opacity, Vector3.One, 0.0f, layering, value);
            }
            else
            {
                Renderer.AddMesh(_model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, null,
                    Vector3.One, 0.0f, blend, opacity, Vector3.One, 0.0f, layering);
            }
        }

        public Color[] Draw(SkinningModeSelection mode, Kind kind, bool viewQueue, SkinnedDissolve? dissolve)
        {
            SkinnedGpuScene.Begin(Device, _target);
            Add(mode, kind, dissolve);
            if (viewQueue)
            {
                var queue = new ViewTransparentQueue();
                Renderer.FlushForView(Frame, new RenderStats(), queue);
                queue.Draw(Device, Frame, new RenderStats());
            }
            else
            {
                Renderer.Flush(Frame, new RenderStats());
            }

            Device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _game.Components.Remove(Renderer);
            Renderer.Dispose();
            _target.Dispose();
        }
    }
}
