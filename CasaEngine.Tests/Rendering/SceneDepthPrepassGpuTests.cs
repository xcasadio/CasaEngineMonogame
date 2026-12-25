using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The scene depth pre-pass on a real device (plan T3.2, ADR-0116): the static pass and the skinned draw (both skinning modes) write
/// the view depth of a plane at a known distance within 1 %, a cut-out leaves the background constant in its holes, the pass draws
/// exactly what the opaque pass draws (not the shadow casters), the device is given back as found, and the pipeline activates the
/// pre-pass for a view only when its four conditions hold (SSAO on, HDR view, perspective projection, scene and interface separated)
/// with its target evicted after a size change. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public partial class SceneDepthPrepassGpuTests
{
    private const int Size = 64;
    private const float Background = SceneDepthPrepass.BackgroundDepth;

    private readonly ITestOutputHelper _output;

    public SceneDepthPrepassGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // ---- The static pass ----

    [GpuFact]
    public void AStaticPlane_WritesItsViewDepthWithinOnePercent_AndTheRestOfTheTargetKeepsTheBackgroundConstant()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };

            foreach (float distance in new[] { 10.0f, 50.0f, 500.0f })
            {
                rig.Begin();
                var items = new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: true), material, distance) };
                rig.RunStaticPass(items);

                var depth = rig.ReadDepth();
                float worst = 0.0f;
                int covered = 0;
                int untouched = 0;
                for (int y = 4; y < Size - 4; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float value = depth[y * Size + x];
                        if (x < Size / 2 - 2)
                        {
                            worst = MathF.Max(worst, MathF.Abs(value - distance) / distance);
                            covered++;
                        }
                        else if (x > Size / 2 + 2)
                        {
                            Assert.Equal(Background, value);
                            untouched++;
                        }
                    }
                }

                _output.WriteLine($"Plane at {distance}: {covered} covered pixels, worst error {worst * 100.0f:F4} %, {untouched} background pixels.");
                Assert.True(worst <= 0.01f, $"a plane at {distance} units reads back with {worst * 100.0f:F3} % error");
                Assert.Equal(1, rig.Stats.SceneDepthStaticDraws);
            }
        });
    }

    [GpuFact]
    public void ACutOut_LeavesTheBackgroundConstantInItsHoles_AndDrawsTheRestAtItsDepth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            // Left texel opaque, right texel transparent: the right half of a full-screen plane is cut out. Point sampling, clamp.
            using var texture = new Texture2D(rig.Device, 2, 1);
            texture.SetData(new[] { new Color(255, 255, 255, 255), new Color(255, 255, 255, 0) });
            var material = new LitDiffuseMaterial
            {
                Queue = RenderQueue.AlphaTest,
                AlphaCutoff = 0.5f,
                BasColor = texture,
                RasterizerState = RasterizerState.CullNone,
                SamplerState = SamplerState.PointClamp,
            };
            Assert.Same(texture, material.ShadowMaskTexture);

            rig.Begin();
            rig.RunStaticPass(new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: false), material, 20.0f) });

            var depth = rig.ReadDepth();
            int cutOut = 0;
            int drawn = 0;
            for (int y = 4; y < Size - 4; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float value = depth[y * Size + x];
                    if (x < Size / 2 - 3)
                    {
                        Assert.True(MathF.Abs(value - 20.0f) <= 0.2f, $"({x},{y}) outside the hole reads {value}");
                        drawn++;
                    }
                    else if (x > Size / 2 + 3)
                    {
                        Assert.Equal(Background, value);
                        cutOut++;
                    }
                }
            }

            _output.WriteLine($"Cut-out: {drawn} pixels at 20 units, {cutOut} pixels of the hole at the background constant {Background}.");
            Assert.True(drawn > 500 && cutOut > 500);
        });
    }

    [GpuFact]
    public void TheStaticDrawCount_EqualsTheOpaqueItemsOfTheOpaquePass_AndIsNotTheShadowCasterCount()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var device = rig.Device;

            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Color.White });

            LitDiffuseMaterial Opaque() => new() { RasterizerState = RasterizerState.CullNone };
            var alphaTest = new LitDiffuseMaterial
            {
                Queue = RenderQueue.AlphaTest, BasColor = texture, RasterizerState = RasterizerState.CullNone,
            };
            var transparent = new LitDiffuseMaterial { Queue = RenderQueue.Transparent, RasterizerState = RasterizerState.CullNone };
            var noShadowMaterial = new LitDiffuseMaterial { CastShadows = false, RasterizerState = RasterizerState.CullNone };

            var quad = rig.Quad(Opaque(), left: true);
            var bufferless = new StaticModelMesh();

            var items = new List<RenderItem>();
            var plain = rig.StaticItem(quad, Opaque(), 10.0f);
            var componentNoShadow = rig.StaticItem(quad, Opaque(), 11.0f);
            componentNoShadow.ComponentCastShadows = false;
            var materialNoShadow = rig.StaticItem(quad, noShadowMaterial, 12.0f);
            var cutOut = rig.StaticItem(quad, alphaTest, 13.0f);
            var transparentItem = rig.StaticItem(quad, transparent, 14.0f);
            var withoutBuffers = rig.StaticItem(quad, Opaque(), 15.0f);
            withoutBuffers.Mesh = bufferless;
            var instanced = rig.StaticItem(quad, Opaque(), 16.0f);
            instanced.Features = ShaderFeature.Instanced;
            items.AddRange(new[] { plain, componentNoShadow, materialNoShadow, cutOut, transparentItem, withoutBuffers, instanced });
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                item.SortKey = SortKeyGenerator.Generate(item.Queue, 0, item.Material.Id.GetHashCode(), i, 0.0f);
                item.SubmissionIndex = i;
                items[i] = item;
            }

            items.Sort(RenderItemOrder.Comparison);

            // The shadow pass would keep only what casts a shadow and is below the transparent queue.
            int shadowCasters = 0;
            foreach (var item in items)
            {
                if (item.EffectiveCastShadows && item.Queue < RenderQueue.Transparent && item.Mesh.VertexBuffer is not null)
                {
                    shadowCasters++;
                }
            }

            // The real opaque pass, with the legacy lit effect as the only shader.
            var litForward = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitForwardContentName));
            var opaqueStats = new RenderStats();
            rig.Begin();
            var opaqueContext = rig.Context(opaqueStats);
            opaqueContext.Lighting = new LightingContext();
            opaqueContext.SceneDepth = null;
            new OpaquePass().Execute(opaqueContext, items, new RenderStateCache(), new ShaderBindCache(), new RenderShaderSelector(litForward));

            rig.RunStaticPass(items);

            _output.WriteLine($"Opaque pass items {opaqueStats.OpaqueItems}, pre-pass static draws {rig.Stats.SceneDepthStaticDraws}, shadow casters {shadowCasters}.");
            Assert.Equal(4, opaqueStats.OpaqueItems);
            Assert.Equal(opaqueStats.OpaqueItems, rig.Stats.SceneDepthStaticDraws);

            // An object that casts no shadow still occludes: the shadow filter would have given a smaller count.
            Assert.True(shadowCasters < rig.Stats.SceneDepthStaticDraws, $"shadow casters {shadowCasters}");
        });
    }

    [GpuFact]
    public void WithoutAnActivePrepass_ThePassDrawsNothingAndTouchesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var items = new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: true), material, 10.0f) };

            // Bound scene target, never activated: the pre-pass is inactive.
            rig.Device.SetRenderTarget(rig.Hdr);
            rig.Device.Viewport = new Viewport(0, 0, Size, Size);
            Assert.False(rig.Prepass.IsActive);

            rig.RunStaticPass(items);
            Assert.Equal(0, rig.Stats.SceneDepthStaticDraws);
            Assert.Equal(0, rig.Stats.DrawCalls);
            Assert.Same(rig.Hdr, rig.Device.GetRenderTargets()[0].RenderTarget);

            // Activated but without the effect: nothing either.
            rig.Begin();
            rig.Pass.SceneDepthShader = null;
            rig.RunStaticPass(items);
            Assert.Equal(0, rig.Stats.SceneDepthStaticDraws);
            Assert.All(rig.ReadDepth(), value => Assert.Equal(Background, value));
        });
    }

    [GpuFact]
    public void TheDraw_PutsTheTargetTheViewportTheScissorAndTheStatesBack_AndTheSceneTargetIsUntouched()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var device = rig.Device;
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullClockwise, SamplerState = SamplerState.LinearWrap };
            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Color.White });
            material.BasColor = texture;
            material.Queue = RenderQueue.AlphaTest;
            var items = new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: true), material, 10.0f) };

            rig.Begin();
            var viewport = new Viewport(3, 4, 50, 40);
            var scissor = new Rectangle(1, 2, 30, 20);
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.PointWrap;

            rig.RunStaticPass(items);

            Assert.Equal(1, rig.Stats.SceneDepthStaticDraws);
            Assert.Equal(1, device.RenderTargetCount);
            Assert.Same(rig.Hdr, device.GetRenderTargets()[0].RenderTarget);
            Assert.Equal(viewport.Bounds, device.Viewport.Bounds);
            Assert.Equal(scissor, device.ScissorRectangle);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.None, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);

            // The scene target keeps its clear colour everywhere: the depth went to the pre-pass target only.
            device.SetRenderTarget(null);
            var scene = new HalfVector4[Size * Size];
            rig.Hdr.GetData(scene);
            foreach (var texel in scene)
            {
                var v = texel.ToVector4();
                Assert.True(MathF.Abs(v.X - 0.25f) < 0.01f && MathF.Abs(v.Y - 0.5f) < 0.01f && MathF.Abs(v.Z - 0.75f) < 0.01f);
            }
        });
    }

    // ---- The skinned draw ----

    [GpuFact]
    public void ASkinnedPlane_WritesItsViewDepthWithinOnePercent_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            Assert.NotNull(effect.Techniques[SceneDepthPrepass.SkinnedTechniqueName]);
            Assert.NotNull(effect.Techniques[SceneDepthPrepass.SkinnedDualQuaternionTechniqueName]);

            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });

            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                foreach (float distance in new[] { 10.0f, 80.0f })
                {
                    var mesh = SkinnedQuad(rig.Device, texture, left: true);
                    var pose = new TestPose(distance);

                    rig.Begin();
                    rig.RunSkinned(shader, mesh, pose, mode, texture, alphaCutoff: 0.0f);

                    var depth = rig.ReadDepth();
                    float worst = 0.0f;
                    for (int y = 4; y < Size - 4; y++)
                    {
                        for (int x = 0; x < Size; x++)
                        {
                            float value = depth[y * Size + x];
                            if (x < Size / 2 - 2)
                            {
                                worst = MathF.Max(worst, MathF.Abs(value - distance) / distance);
                            }
                            else if (x > Size / 2 + 2)
                            {
                                Assert.Equal(Background, value);
                            }
                        }
                    }

                    _output.WriteLine($"Skinned {mode} plane at {distance}: worst error {worst * 100.0f:F4} %.");
                    Assert.True(worst <= 0.01f, $"{mode}: a plane at {distance} units reads back with {worst * 100.0f:F3} % error");
                    Assert.Equal(1, rig.Stats.SceneDepthSkinnedDraws);
                }
            }
        });
    }

    [GpuFact]
    public void ASkinnedCutOut_LeavesTheBackgroundConstantInItsHoles_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var shader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName));
            using var texture = new Texture2D(rig.Device, 2, 1);
            texture.SetData(new[] { new Color(255, 255, 255, 255), new Color(255, 255, 255, 0) });

            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                var mesh = SkinnedQuad(rig.Device, texture, left: false);

                rig.Begin();
                rig.RunSkinned(shader, mesh, new TestPose(30.0f), mode, texture, alphaCutoff: 0.5f, samplerState: SamplerState.PointClamp);

                var depth = rig.ReadDepth();
                int holes = 0;
                for (int y = 4; y < Size - 4; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float value = depth[y * Size + x];
                        if (x < Size / 2 - 3)
                        {
                            Assert.True(MathF.Abs(value - 30.0f) <= 0.3f, $"{mode} ({x},{y}) reads {value}");
                        }
                        else if (x > Size / 2 + 3)
                        {
                            Assert.Equal(Background, value);
                            holes++;
                        }
                    }
                }

                Assert.True(holes > 500);
            }
        });
    }

    [GpuFact]
    public void TheStaticAndSkinnedDepths_ShareOneDepthBuffer_SoTheNearerSurfaceWins()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var shader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName));
            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };

            // A static plane at 20 over the whole width, then a skinned plane at 40 behind it over the left half: the pre-pass of the
            // skinned renderer comes after the static one in the same flush, and must lose the depth test where the static is nearer.
            rig.Begin();
            rig.RunStaticPass(new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: false), material, 20.0f) });
            rig.RunSkinned(shader, SkinnedQuad(rig.Device, texture, left: true), new TestPose(40.0f), SkinningMode.LinearBlend, texture, 0.0f);

            var depth = rig.ReadDepth();
            Assert.True(MathF.Abs(depth[(Size / 2) * Size + 8] - 20.0f) <= 0.2f, "the static plane stays in front of the farther skinned one");

            // Reversed: the skinned plane at 10 is nearer than the static one at 20 and wins on the left half only.
            rig.Begin();
            rig.RunStaticPass(new List<RenderItem> { rig.StaticItem(rig.Quad(material, left: false), material, 20.0f) });
            rig.RunSkinned(shader, SkinnedQuad(rig.Device, texture, left: true), new TestPose(10.0f), SkinningMode.LinearBlend, texture, 0.0f);

            depth = rig.ReadDepth();
            Assert.True(MathF.Abs(depth[(Size / 2) * Size + 8] - 10.0f) <= 0.1f, "the nearer skinned plane wins on the left half");
            Assert.True(MathF.Abs(depth[(Size / 2) * Size + 56] - 20.0f) <= 0.2f, "the static plane stays on the right half");
        });
    }

    // ---- The pipeline ----

    [GpuFact]
    public void ThePipeline_ActivatesThePrepassForAPerspectiveSceneView_AndTheRendererDrawsItsDepthWithinOnePercent()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var view = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true);
            scope.Pipeline.Render(new[] { view });

            Assert.True(scope.Recorder.Seen, "the renderer sees an active pre-pass");
            Assert.Equal(0.0f, scope.Recorder.ProjectionM44);
            Assert.Equal(1, view.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(1, scope.Pipeline.SceneDepthPrepassCount);
            Assert.Equal(1, scope.Pipeline.SceneDepthTargetCreationCount);

            float center = scope.Recorder.CenterDepth;
            _output.WriteLine($"Pipeline view: centre depth {center} for a plane at {DepthRecorder.Distance}.");
            Assert.True(MathF.Abs(center - DepthRecorder.Distance) / DepthRecorder.Distance <= 0.01f);

            // The state does not leak into the next view: SSAO off, the renderer sees an inactive pre-pass and nothing is acquired.
            var next = scope.AddView(48, 32, pipeline: null, ssao: false, perspective: true);
            scope.Pipeline.Render(new[] { next });
            Assert.False(scope.Recorder.Seen);
            Assert.Equal(0, next.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(1, scope.Pipeline.SceneDepthPrepassCount);
        });
    }

    [GpuFact]
    public void WithSsaoOff_NoPrepassTargetIsAcquiredAndNothingIsDrawn()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var view = scope.AddView(48, 32, pipeline: null, ssao: false, perspective: true);
            scope.Pipeline.Render(new[] { view });

            Assert.False(scope.Recorder.Seen);
            Assert.Equal(0, view.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(0, view.RenderStats.SceneDepthSkinnedDraws);
            Assert.Equal(0, scope.Pipeline.SceneDepthPrepassCount);
            Assert.Equal(0, scope.Pipeline.SceneDepthTargetCreationCount);
            Assert.Equal(0, scope.Pool.TrimFree(48, 32, SurfaceFormat.Single, DepthFormat.Depth24));
        });
    }

    [GpuFact]
    public void AnOrthographicView_WithSsaoOn_DoesNotActivateThePrepass()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var view = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: false);
            scope.Pipeline.Render(new[] { view });

            Assert.True(scope.Recorder.Flushed, "the scene was rendered");
            Assert.Equal(1.0f, scope.Recorder.ProjectionM44);
            Assert.False(scope.Recorder.Seen);
            Assert.Equal(0, view.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(0, scope.Pipeline.SceneDepthPrepassCount);
            Assert.Equal(0, scope.Pipeline.SceneDepthTargetCreationCount);
        });
    }

    [GpuFact]
    public void AViewThatRendersSceneAndInterfaceInOneGo_WithSsaoOn_DoesNotActivateThePrepass()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();

            // The control: the same view with a scene pipeline does activate it.
            var sceneView = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true);
            scope.Pipeline.Render(new[] { sceneView });
            Assert.True(scope.Recorder.Seen);
            Assert.Equal(1, scope.Pipeline.SceneDepthTargetCreationCount);

            // A pipeline that is not an IScenePhaseViewPipeline (the editor's OverlayViewPipeline is one) flushes the renderers and
            // draws the interface in the same call: its interface lives in the HDR target, which SSAO would darken.
            var wholeView = scope.AddView(48, 32, new FlushingWholeViewPipeline(), ssao: true, perspective: true);
            scope.Pipeline.Render(new[] { wholeView });

            Assert.True(scope.Recorder.Flushed, "the renderers were flushed in that view");
            Assert.False(scope.Recorder.Seen, "but the pre-pass was not active");
            Assert.Equal(0, wholeView.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(0, wholeView.RenderStats.SceneDepthSkinnedDraws);
            Assert.Equal(1, scope.Pipeline.SceneDepthPrepassCount);
            Assert.Equal(1, scope.Pipeline.SceneDepthTargetCreationCount);
            Assert.Equal(0, scope.Pipeline.SceneDepthTargetDisposalCount);
        });
    }

    [GpuFact]
    public void ALegacyView_WithSsaoOn_DoesNotActivateThePrepass()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var view = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true, mode: ColorPipelineMode.Legacy);
            scope.Pipeline.Render(new[] { view });

            Assert.True(scope.Recorder.Flushed);
            Assert.False(scope.Recorder.Seen);
            Assert.Equal(0, scope.Pipeline.SceneDepthPrepassCount);
            Assert.Equal(0, scope.Pipeline.SceneDepthTargetCreationCount);
        });
    }

    [GpuFact]
    public void TwoViewsRenderedInTheSameFrame_EachGetTheirOwnPrepassAndCounts_ReusingOneTarget()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var left = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true);
            var right = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true);
            scope.Pipeline.Render(new[] { left, right });

            Assert.Equal(1, left.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(1, right.RenderStats.SceneDepthStaticDraws);
            Assert.Equal(2, scope.Pipeline.SceneDepthPrepassCount);

            // The first view released its target before the second one asked: one target serves both.
            Assert.Equal(1, scope.Pipeline.SceneDepthTargetCreationCount);
        });
    }

    [GpuFact]
    public void TheSceneDepthTarget_IsReleasedAfterTheSizeChanges_AndTheBloomAndFxaaCountersDoNotMove()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var viewA = scope.AddView(48, 32, pipeline: null, ssao: true, perspective: true);
            scope.Pipeline.Render(new[] { viewA });

            Assert.Equal(1, scope.Pipeline.SceneDepthTargetCreationCount);
            Assert.Equal(1, scope.Pipeline.SceneDepthPrepassCount);

            // The view at size A is no longer rendered; a view of another size renders more often than the eviction delay.
            var viewB = scope.AddView(40, 30, pipeline: null, ssao: false, perspective: true);
            for (int render = 0; render < HdrTargetEviction.MaxIdleRenders + 2; render++)
            {
                scope.Pipeline.Render(new[] { viewB });
            }

            // Nothing free of the pre-pass key (A, Single, Depth24) is left in the shared pool: the sweep disposed it.
            Assert.Equal(0, scope.Pool.TrimFree(48, 32, SurfaceFormat.Single, DepthFormat.Depth24));
            Assert.Equal(1, scope.Pipeline.SceneDepthTargetDisposalCount);
            Assert.Equal(0, scope.Pipeline.BloomTargetCreationCount);
            Assert.Equal(0, scope.Pipeline.BloomTargetDisposalCount);
            Assert.Equal(0, scope.Pipeline.FxaaTargetCreationCount);
            Assert.Equal(0, scope.Pipeline.FxaaTargetDisposalCount);
        });
    }

    // ---- Meshes without a texture ----

    [Fact]
    public void ResolveMeshTexture_ReturnsNull_WithoutAMeshTextureAndWithoutAFallback()
    {
        var mesh = new RiggedModel.RiggedModelMesh();

        Assert.Null(RiggedModel.ResolveMeshTexture(mesh, null, null));
    }

    [GpuFact]
    public void ResolveMeshTexture_TakesTheMeshTexture_ThenAUsableFallback_ThenNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var own = new Texture2D(device, 1, 1);
            var fallback = new Texture2D(device, 1, 1);
            var textured = new RiggedModel.RiggedModelMesh { Texture = own };
            var bare = new RiggedModel.RiggedModelMesh();

            Assert.Same(own, RiggedModel.ResolveMeshTexture(textured, fallback, device));
            Assert.Same(own, RiggedModel.ResolveMeshTexture(textured, null, device));
            Assert.Same(fallback, RiggedModel.ResolveMeshTexture(bare, fallback, device));
            Assert.Null(RiggedModel.ResolveMeshTexture(bare, null, device));

            fallback.Dispose();
            Assert.Null(RiggedModel.ResolveMeshTexture(bare, fallback, device));
            Assert.Same(own, RiggedModel.ResolveMeshTexture(textured, fallback, device));
        });
    }

    [GpuFact]
    public void TheRenderer_DrawsASkinnedMeshWithoutATexture_InTheDepthPassAndTheColourPass_ForALitDiffuseAndALitPbrMaterial()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const float distance = 10.0f;
            var game = GpuDeviceHost.Instance.Game;
            using var rig = new Rig();
            using var scope = new RendererScope(game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());

            // The quad is wound the other way round to the culled side: double sided, so that both passes draw it with no culling.
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            Assert.Null(mesh.Texture);
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var pose = new TestPose(distance);
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = Vector3.One },
            };

            foreach (bool pbr in new[] { false, true })
            {
                var pbrMaterial = pbr ? new LitPbrMaterial() : null;
                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, true, true, null, pbrMaterial);
                renderer.Flush(in frame, rig.Stats);

                var depth = rig.ReadDepth();
                var scene = new HalfVector4[Size * Size];
                rig.Hdr.GetData(scene);

                int coveredDepth = 0;
                int coveredColour = 0;
                for (int y = 4; y < Size - 4; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var colour = scene[y * Size + x].ToVector4();
                        bool isClear = MathF.Abs(colour.X - 0.25f) < 0.01f && MathF.Abs(colour.Y - 0.5f) < 0.01f && MathF.Abs(colour.Z - 0.75f) < 0.01f;
                        if (x < Size / 2 - 2)
                        {
                            Assert.True(MathF.Abs(depth[y * Size + x] - distance) / distance <= 0.01f, $"pbr {pbr}: ({x},{y}) depth {depth[y * Size + x]}");
                            Assert.False(isClear, $"pbr {pbr}: ({x},{y}) colour {colour} is the clear colour");
                            coveredDepth++;
                            coveredColour++;
                        }
                        else if (x > Size / 2 + 2)
                        {
                            Assert.Equal(Background, depth[y * Size + x]);
                            Assert.True(isClear, $"pbr {pbr}: ({x},{y}) colour {colour} is not the clear colour");
                        }
                    }
                }

                Assert.True(coveredDepth > 500 && coveredColour > 500);
                Assert.Equal(1, rig.Stats.SceneDepthSkinnedDraws);
                Assert.Equal(2, rig.Stats.DrawCalls);
                Assert.Null(pbrMaterial?.BaseColorTexture);
            }
        });
    }

    [GpuFact]
    public void TheRenderer_OwnsItsWhiteTexture_AndDisposesItWithItself()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var previous = RiggedModel.DefaultTexture;
            RiggedModel.DefaultTexture = null;
            try
            {
                var scope = new RendererScope(game);

                var white = RiggedModel.DefaultTexture;
                Assert.NotNull(white);
                Assert.False(white.IsDisposed);
                Assert.Same(GpuDeviceHost.Instance.GraphicsDevice, white.GraphicsDevice);
                var texel = new Color[1];
                white.GetData(texel);
                Assert.Equal(Color.White, texel[0]);

                scope.Dispose();

                Assert.True(white.IsDisposed);
                Assert.Null(RiggedModel.DefaultTexture);
            }
            finally
            {
                RiggedModel.DefaultTexture = previous;
            }
        });
    }

    [GpuFact]
    public void AVertexColouredQuad_IsDrawnInItsVertexColour_InBothSkinningModes_BothMaterials_BothColourPipelines()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const float distance = 10.0f;
            var game = GpuDeviceHost.Instance.Game;
            using var rig = new Rig();
            using var scope = new RendererScope(game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var pose = new TestPose(distance);

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            {
                foreach (bool pbr in new[] { false, true })
                {
                    foreach (bool linear in new[] { false, true })
                    {
                        var frame = rig.Context(rig.Stats).Frame with
                        {
                            SceneDepth = rig.Prepass,
                            Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
                            Environment = new ResolvedEnvironmentSettings { LinearColorActive = linear },
                        };

                        // A red vertex colour on a white (fallback) texture: the pixel is red whichever technique draws it.
                        var red = DrawQuadAndReadPixel(rig, renderer, frame, pose, mode, pbr, new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
                        var white = DrawQuadAndReadPixel(rig, renderer, frame, pose, mode, pbr, Vector4.One);
                        string label = $"{mode} pbr {pbr} linear {linear}";
                        _output.WriteLine($"{label}: red quad {red}, white quad {white}");

                        Assert.True(red.X > 0.1f, $"{label}: red channel {red}");
                        Assert.True(red.Y < 0.005f && red.Z < 0.005f, $"{label}: green and blue channels {red}");

                        // A quad without vertex colour (white vertices) keeps the colour it had before the vertex colour was read: the
                        // ambient 0.5 times a white albedo, measured on the code of that time (0.5 in the four techniques and both pipelines).
                        // The red quad's red channel is the same: the red vertex colour has a red channel of 1.
                        AssertNear(new Vector4(0.5f, 0.5f, 0.5f, 1.0f), white, $"{label}: white quad");
                        Assert.True(MathF.Abs(white.X - red.X) < 0.005f, $"{label}: the red quad's red {red.X} differs from the white quad's {white.X}");
                    }
                }
            }
        });
    }

    [GpuFact]
    public void AVertexColourAlphaBelowTheCutoff_WritesNoSceneDepth_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var shader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName));
            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });

            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                // The texture is opaque: only the alpha of the vertex colour can cut the quad.
                var transparent = SkinnedQuad(rig.Device, texture, left: true, new Vector4(1.0f, 0.0f, 0.0f, 0.2f));
                rig.Begin();
                rig.RunSkinned(shader, transparent, new TestPose(30.0f), mode, texture, alphaCutoff: 0.5f);
                Assert.All(rig.ReadDepth(), value => Assert.Equal(Background, value));

                var opaque = SkinnedQuad(rig.Device, texture, left: true, new Vector4(1.0f, 0.0f, 0.0f, 0.8f));
                rig.Begin();
                rig.RunSkinned(shader, opaque, new TestPose(30.0f), mode, texture, alphaCutoff: 0.5f);
                var depth = rig.ReadDepth();
                float centre = depth[(Size / 2) * Size + Size / 4];
                Assert.True(MathF.Abs(centre - 30.0f) <= 0.3f, $"{mode}: the quad above the cutoff reads {centre}");
            }
        });
    }

    [GpuFact]
    public void ImportedBlend_ComposesAllLitColourAndNeverWritesSceneDepth_InBothSkinningModesAndMaterials()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };
            var background = new Vector3(0.25f, 0.5f, 0.75f);

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (float alpha in new[] { 0.0f, 0.5f, 1.0f })
            foreach (float backgroundAlpha in new[] { 0.25f, 1.0f })
            {
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = RiggedMaterialAlphaMode.Blend,
                    BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, alpha),
                };
                rig.Begin();
                rig.Device.Clear(ClearOptions.Target, new Vector4(background, backgroundAlpha), 1.0f, 0);
                var previousBlend = rig.Device.BlendState;
                var previousDepth = rig.Device.DepthStencilState;
                var previousSampler = rig.Device.SamplerStates[1];
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, null,
                    pbr ? new LitPbrMaterial { BlendState = BlendState.Opaque, DepthStencilState = DepthStencilState.Default } : null);
                renderer.Flush(in frame, rig.Stats);

                Assert.Same(previousBlend, rig.Device.BlendState);
                Assert.Same(previousDepth, rig.Device.DepthStencilState);
                Assert.Same(previousSampler, rig.Device.SamplerStates[1]);
                Assert.Equal(0, rig.Stats.SceneDepthSkinnedDraws);
                Assert.All(rig.ReadDepth(), value => Assert.Equal(Background, value));
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                var actual = pixels[(Size / 2) * Size + Size / 4].ToVector4();
                var expected = new Vector3(0.5f) * alpha + background * (1.0f - alpha);
                AssertRgbNear(expected, actual, $"{mode}, pbr={pbr}, alpha={alpha}");
                float expectedAlpha = alpha + backgroundAlpha * (1.0f - alpha);
                Assert.True(MathF.Abs(expectedAlpha - actual.W) <= 2.0f / 255.0f,
                    $"{mode}, pbr={pbr}, alpha={alpha}, backgroundAlpha={backgroundAlpha}: output alpha {actual.W}");
            }
        });
    }

    [GpuFact]
    public void ImportedOpaque_IgnoresMaterialAndVertexAlpha_InBothSkinningModesAndMaterials()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
            mesh.IsDoubleSided = true;
            mesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Opaque,
                BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.0f),
            };
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            {
                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, null,
                    pbr ? new LitPbrMaterial { BlendState = BlendState.Opaque, DepthStencilState = DepthStencilState.Default } : null);
                renderer.Flush(in frame, rig.Stats);
                var depth = rig.ReadDepth();
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                int centre = (Size / 2) * Size + Size / 4;
                AssertRgbNear(new Vector3(0.5f), pixels[centre].ToVector4(), $"{mode}, pbr={pbr}");
                Assert.True(MathF.Abs(depth[centre] - 10.0f) <= 0.1f);
            }
        });
    }

    [GpuFact]
    public void ImportedMask_UsesInclusiveCutoffInColourDepthAndShadow_InBothSkinningModesAndMaterials()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection,
                new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (var (alpha, cutoff, visible) in new[] { (0.49f, 0.5f, false), (0.5f, 0.5f, true), (0.0f, 0.0f, true) })
            {
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = RiggedMaterialAlphaMode.Mask,
                    AlphaCutoff = cutoff,
                    BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, alpha),
                };
                rig.Begin();
                rig.Device.SetRenderTarget(atlas);
                rig.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                rig.Device.SetRenderTarget(rig.Hdr);
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, null, pbr ? new LitPbrMaterial() : null);
                var shadowContext = rig.Context(rig.Stats);
                shadowContext.Shadows = shadows;
                renderer.DrawShadowCasters(in shadowContext);
                renderer.Flush(in frame, rig.Stats);

                var depth = rig.ReadDepth();
                var pixels = new HalfVector4[Size * Size];
                var shadow = new float[Size * Size];
                rig.Hdr.GetData(pixels);
                atlas.GetData(shadow);
                int centre = (Size / 2) * Size + Size / 4;
                var actual = pixels[centre].ToVector4();
                string label = $"{mode}, pbr={pbr}, alpha={alpha}, cutoff={cutoff}";
                AssertRgbNear(visible ? new Vector3(0.5f) : new Vector3(0.25f, 0.5f, 0.75f), actual, label);
                Assert.Equal(visible, depth[centre] != Background);
                Assert.True(visible == (shadow[centre] < 0.999f), $"{label}: shadow depth {shadow[centre]}");
            }
        });
    }

    [GpuFact]
    public void BlendWithOverride_MultipliesFactorsAndDistinctTexturesButNotTheSameTextureTwice()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            using var seed = new Texture2D(rig.Device, 1, 1);
            seed.SetData(new[] { new Color(255, 255, 255, 128) });
            using var stream = new MemoryStream();
            seed.SaveAsPng(stream, 1, 1);
            using var image = new RiggedMaterialImage(stream.ToArray(), "coverage-test", 0);
            image.UseLegacyTexture(rig.Device);
            var mesh = SkinnedQuad(rig.Device, image.LegacyTexture, left: true);
            mesh.IsDoubleSided = true;
            mesh.UseNearestFiltering = true;
            mesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.5f),
                BaseColorTexture = new RiggedMaterialTexture { Image = image },
            };
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };
            var background = new Vector3(0.25f, 0.5f, 0.75f);
            float texelAlpha = 128.0f / 255.0f;

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (bool shared in new[] { true, false })
            {
                var texture = shared ? image.Texture : seed;
                var diffuse = pbr ? null : new LitDiffuseMaterial
                {
                    DiffuseColor = new Color(255, 255, 255, 128),
                    AmbientColor = Vector3.One,
                    BasColor = texture,
                };
                var pbrMaterial = pbr ? new LitPbrMaterial
                {
                    BaseColor = new Color(255, 255, 255, 128),
                    BaseColorTexture = texture,
                } : null;

                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, diffuse, pbrMaterial);
                renderer.Flush(in frame, rig.Stats);
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                var actual = pixels[(Size / 2) * Size + Size / 4].ToVector4();
                float coverage = 0.5f * texelAlpha * texelAlpha * (shared ? 1.0f : texelAlpha);
                var expected = new Vector3(0.5f) * coverage + background * (1.0f - coverage);
                AssertRgbNear(expected, actual, $"{mode}, pbr={pbr}, shared={shared}");
            }
        });
    }

    [GpuFact]
    public void ImportedBlend_FiltersStraightColourWithoutDarkFringes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            using var seed = new Texture2D(rig.Device, 2, 1);
            seed.SetData(new[] { Color.White, new Color(255, 255, 255, 0) });
            using var stream = new MemoryStream();
            seed.SaveAsPng(stream, 2, 1);
            using var image = new RiggedMaterialImage(stream.ToArray(), "blend-filter-test", 0);
            image.UseLegacyTexture(rig.Device);
            var rawPixels = new Color[2];
            image.Texture.GetData(rawPixels);
            Assert.Equal(new Color(255, 255, 255, 0), rawPixels[1]);

            var mesh = SkinnedQuad(rig.Device, image.LegacyTexture, left: true);
            for (int i = 0; i < mesh.Vertices.Length; i++)
            {
                mesh.Vertices[i].TextureCoordinate = new Vector2(0.5f);
            }

            mesh.VertexBuffer.SetData(mesh.Vertices);
            mesh.IsDoubleSided = true;
            mesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorTexture = new RiggedMaterialTexture { Image = image },
            };
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var expected = new Vector3(0.5f) * 0.5f + new Vector3(0.25f, 0.5f, 0.75f) * 0.5f;

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (bool explicitSharedTexture in new[] { false, true })
            {
                var diffuse = pbr ? null : new LitDiffuseMaterial
                {
                    AmbientColor = Vector3.One,
                    SamplerState = SamplerState.LinearClamp,
                    BasColor = explicitSharedTexture ? image.LegacyTexture : null,
                };
                var pbrMaterial = pbr ? new LitPbrMaterial
                {
                    SamplerState = SamplerState.LinearClamp,
                    BaseColorTexture = explicitSharedTexture ? image.LegacyTexture : null,
                } : null;

                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, diffuse, pbrMaterial);
                renderer.Flush(in frame, rig.Stats);
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(),
                    $"{mode}, pbr={pbr}, explicitSharedTexture={explicitSharedTexture}");
                Assert.Same(explicitSharedTexture ? image.LegacyTexture : null, pbr ? pbrMaterial.BaseColorTexture : diffuse.BasColor);
            }

            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            var context = rig.Context(rig.Stats);
            context.Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);
            model.Effect = effect;
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -10.0f);
            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                model.SkinningMode = mode;
                rig.Begin();
                rig.Device.Clear(ClearOptions.Target, new Vector4(0.25f, 0.5f, 0.75f, 0.25f), 1.0f, 0);
                rig.Device.SamplerStates[0] = SamplerState.LinearClamp;
                effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput]!.SetValue(1.0f);
                model.Draw(rig.Device, Matrix.Identity, context.Frame.ViewProjection);
                Assert.Equal(1.0f, effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput]!.GetValueSingle());
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                var actual = pixels[(Size / 2) * Size + Size / 4].ToVector4();
                AssertRgbNear(expected, actual, $"immediate {mode}");
                Assert.True(MathF.Abs(0.625f - actual.W) <= 2.0f / 255.0f, $"immediate {mode}: output alpha {actual.W}");
            }
        });
    }

    [GpuFact]
    public void ImportedBlend_ComposesSpecularAndEmissiveContributions()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var lighting = new LightingContext { AmbientColor = Vector3.Zero };
            lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(
                -Vector3.UnitZ, Vector3.Zero, new Vector3(0.5f)));
            var frame = rig.Context(rig.Stats).Frame with { Lighting = lighting };
            var background = new Vector3(0.25f, 0.5f, 0.75f);

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            {
                var diffuse = pbr ? null : new LitDiffuseMaterial { EmissiveColor = new Vector3(0.3f, 0.2f, 0.1f) };
                var pbrMaterial = pbr ? new LitPbrMaterial { EmissiveColor = new Vector3(0.3f, 0.2f, 0.1f) } : null;
                var outputs = new Vector4[2];
                for (int i = 0; i < outputs.Length; i++)
                {
                    mesh.ImportedMaterial = new RiggedModelMaterial
                    {
                        AlphaMode = i == 0 ? RiggedMaterialAlphaMode.Opaque : RiggedMaterialAlphaMode.Blend,
                        BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.5f),
                    };
                    rig.Begin();
                    renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, diffuse, pbrMaterial);
                    renderer.Flush(in frame, rig.Stats);
                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    outputs[i] = pixels[(Size / 2) * Size + Size / 4].ToVector4();
                }

                Assert.True(outputs[0].X > 0.25f && outputs[0].Y > 0.15f, $"{mode}, pbr={pbr}: {outputs[0]}");
                var opaqueColour = new Vector3(outputs[0].X, outputs[0].Y, outputs[0].Z);
                AssertRgbNear(opaqueColour * 0.5f + background * 0.5f, outputs[1], $"{mode}, pbr={pbr}");
            }
        });
    }

    [GpuFact]
    public void TransparentOverrides_PreserveAdditiveAndPremultipliedBlendExceptForImportedBlend()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var background = new Vector3(0.25f, 0.5f, 0.75f);
            float overrideAlpha = 128.0f / 255.0f;

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (int source in new[] { 0, 1, 2 })
            foreach (var blend in new[] { BlendState.Additive, BlendState.AlphaBlend, BlendState.NonPremultiplied })
            {
                mesh.ImportedMaterial = source == 0 ? null : new RiggedModelMaterial
                {
                    AlphaMode = source == 1 ? RiggedMaterialAlphaMode.Opaque : RiggedMaterialAlphaMode.Blend,
                    BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.5f),
                };
                var diffuse = pbr ? null : new LitDiffuseMaterial
                {
                    DiffuseColor = new Color(255, 255, 255, 128),
                    AmbientColor = Vector3.One,
                    BlendState = blend,
                };
                var pbrMaterial = pbr ? new LitPbrMaterial
                {
                    BaseColor = new Color(255, 255, 255, 128),
                    BlendState = blend,
                } : null;

                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, diffuse, pbrMaterial);
                renderer.Flush(in frame, rig.Stats);
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                float coverage = source == 2 ? 0.5f * overrideAlpha : overrideAlpha;
                var expected = new Vector3(0.5f) * coverage
                    + background * (source != 2 && ReferenceEquals(blend, BlendState.Additive) ? 1.0f : 1.0f - coverage);
                var actual = pixels[(Size / 2) * Size + Size / 4].ToVector4();
                AssertRgbNear(expected, actual,
                    $"{mode}, pbr={pbr}, source={source}, blend={blend}");
                if (source == 2 || !ReferenceEquals(blend, BlendState.Additive))
                {
                    Assert.True(MathF.Abs(1.0f - actual.W) <= 2.0f / 255.0f,
                        $"{mode}, pbr={pbr}, source={source}, blend={blend}: output alpha {actual.W}");
                }
            }
        });
    }

    [GpuFact]
    public void Mask_CombinesImportedAndOverrideTextureCutsWithVertexAlpha_InAllPasses()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            using var source = new Texture2D(rig.Device, 2, 1);
            source.SetData(new[] { Color.White, new Color(255, 255, 255, 0) });
            using var stream = new MemoryStream();
            source.SaveAsPng(stream, 2, 1);
            using var image = new RiggedMaterialImage(stream.ToArray(), "mask-test", 0);
            image.UseLegacyTexture(rig.Device);
            using var overrideTexture = new Texture2D(rig.Device, 2, 1);
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var mesh = SkinnedQuad(rig.Device, image.LegacyTexture, left: false, new Vector4(1.0f, 1.0f, 1.0f, 0.5f));
            mesh.IsDoubleSided = true;
            mesh.UseNearestFiltering = true;
            mesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Mask,
                AlphaCutoff = 0.5f,
                BaseColorTexture = new RiggedMaterialTexture { Image = image },
            };
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame with
            {
                SceneDepth = rig.Prepass,
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection,
                new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            foreach (bool disjoint in new[] { false, true })
            {
                overrideTexture.SetData(disjoint
                    ? new[] { new Color(255, 255, 255, 0), Color.White }
                    : new[] { Color.White, Color.White });
                var diffuse = pbr ? null : new LitDiffuseMaterial
                {
                    Queue = RenderQueue.AlphaTest, AlphaCutoff = 0.5f,
                    BasColor = overrideTexture, AmbientColor = Vector3.One,
                };
                var pbrMaterial = pbr ? new LitPbrMaterial
                {
                    Queue = RenderQueue.AlphaTest, AlphaCutoff = 0.5f, BaseColorTexture = overrideTexture,
                } : null;

                rig.Begin();
                rig.Device.SetRenderTarget(atlas);
                rig.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                rig.Device.SetRenderTarget(rig.Hdr);
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode, true, true, diffuse, pbrMaterial);
                var shadowContext = rig.Context(rig.Stats);
                shadowContext.Shadows = shadows;
                renderer.DrawShadowCasters(in shadowContext);
                renderer.Flush(in frame, rig.Stats);

                var depth = rig.ReadDepth();
                var pixels = new HalfVector4[Size * Size];
                var shadow = new float[Size * Size];
                rig.Hdr.GetData(pixels);
                atlas.GetData(shadow);
                int left = (Size / 2) * Size + Size / 4;
                int right = (Size / 2) * Size + 3 * Size / 4;
                string label = $"{mode}, pbr={pbr}, disjoint={disjoint}";
                AssertRgbNear(disjoint ? new Vector3(0.25f, 0.5f, 0.75f) : new Vector3(0.5f), pixels[left].ToVector4(), label);
                AssertRgbNear(new Vector3(0.25f, 0.5f, 0.75f), pixels[right].ToVector4(), label);
                Assert.Equal(!disjoint, depth[left] != Background);
                Assert.Equal(Background, depth[right]);
                Assert.True((shadow[left] < 0.999f) == !disjoint, $"{label}: left shadow {shadow[left]}");
                Assert.Equal(1.0f, shadow[right]);
            }
        });
    }

    [GpuFact]
    public void BlendAtFullOpacity_DoesNotCastAShadow_InEitherSkinningMode()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            mesh.ImportedMaterial = new RiggedModelMaterial { AlphaMode = RiggedMaterialAlphaMode.Blend };
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var frame = rig.Context(rig.Stats).Frame;
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection,
                new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            {
                rig.Begin();
                rig.Device.SetRenderTarget(atlas);
                rig.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                rig.Device.SetRenderTarget(rig.Hdr);
                renderer.AddMesh(model, Matrix.Identity, new TestPose(10.0f), mode);
                var context = rig.Context(rig.Stats);
                context.Shadows = shadows;
                renderer.DrawShadowCasters(in context);
                renderer.Flush(in frame, rig.Stats);
                rig.Device.SetRenderTarget(null);
                var shadow = new float[Size * Size];
                atlas.GetData(shadow);
                Assert.All(shadow, value => Assert.Equal(1.0f, value));
            }
        });
    }

    [GpuFact]
    public void DoubleSidedMeshes_FlipTheBackFaceNormal_InBothSkinningModesAndMaterials()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var quad = SkinnedQuad(rig.Device, texture: null, left: true);
            quad.IsDoubleSided = true;
            quad.ImportedMaterial = new RiggedModelMaterial { AlphaMode = RiggedMaterialAlphaMode.Opaque };
            // The same square turned half a turn about its centre: the camera sees it from behind, on the right of the view.
            Matrix turned = Matrix.CreateTranslation(0.0f, 0.0f, 10.0f) * Matrix.CreateRotationY(MathHelper.Pi)
                * Matrix.CreateTranslation(0.0f, 0.0f, -10.0f);

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool pbr in new[] { false, true })
            {
                float Level(Matrix world, int column, Vector3 lightDirection)
                {
                    var lighting = new LightingContext { AmbientColor = Vector3.Zero };
                    lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(lightDirection, new Vector3(0.5f), Vector3.Zero));
                    var frame = rig.Context(rig.Stats).Frame with { Lighting = lighting };
                    rig.Begin();
                    var model = new RiggedModel { Meshes = new[] { quad } };
                    renderer.AddMesh(model, world, new TestPose(10.0f), mode, true, true, null, pbr ? new LitPbrMaterial() : null);
                    renderer.Flush(in frame, rig.Stats);
                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    return pixels[(Size / 2) * Size + column].ToVector4().X;
                }

                // The light travels toward -Z, so it lights the side of the square that faces the camera, front or back.
                float front = Level(Matrix.Identity, Size / 4, -Vector3.UnitZ);
                float back = Level(turned, 3 * Size / 4, -Vector3.UnitZ);
                float frontUnlit = Level(Matrix.Identity, Size / 4, Vector3.UnitZ);
                float backUnlit = Level(turned, 3 * Size / 4, Vector3.UnitZ);

                Assert.True(front > 0.1f && back > 0.1f && frontUnlit < 0.01f && backUnlit < 0.01f,
                    $"{mode}, pbr={pbr}: front {front}/{frontUnlit}, back {back}/{backUnlit}");
            }
        });
    }

    [GpuFact]
    public void ImmediateDraw_SortsItsTransparentSubmeshesAndRestoresDeviceStates()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var near = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0.0f, 1.0f, 0.0f, 1.0f));
            var far = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
            foreach (var (mesh, distance) in new[] { (near, 10.0f), (far, 20.0f) })
            {
                for (int i = 0; i < mesh.Vertices.Length; i++)
                {
                    mesh.Vertices[i].Position.Z = -distance;
                }

                mesh.VertexBuffer.SetData(mesh.Vertices);
                mesh.Centroid = new Vector3(0.0f, 0.0f, -distance);
                mesh.IsDoubleSided = true;
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = RiggedMaterialAlphaMode.Blend,
                    BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.5f),
                };
            }

            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            var context = rig.Context(rig.Stats);
            context.Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);
            var model = new RiggedModel { Effect = effect, Meshes = new[] { near, far } };
            rig.Begin();
            var previousBlend = rig.Device.BlendState;
            var previousDepth = rig.Device.DepthStencilState;
            var previousRasterizer = rig.Device.RasterizerState;
            var previousSampler = rig.Device.SamplerStates[1];
            model.Draw(rig.Device, Matrix.Identity, context.Frame.ViewProjection);

            Assert.Same(previousBlend, rig.Device.BlendState);
            Assert.Same(previousDepth, rig.Device.DepthStencilState);
            Assert.Same(previousRasterizer, rig.Device.RasterizerState);
            Assert.Same(previousSampler, rig.Device.SamplerStates[1]);
            var pixels = new HalfVector4[Size * Size];
            rig.Hdr.GetData(pixels);
            var expected = new Vector3(0.25f, 0.5f, 0.75f) * 0.25f
                + new Vector3(0.5f, 0.0f, 0.0f) * 0.25f
                + new Vector3(0.0f, 0.5f, 0.0f) * 0.5f;
            AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(), "immediate transparent order");
        });
    }

    [GpuFact]
    public void ImmediateDraw_LeavesCustomEffectsWithoutCoverageOnTheHistoricalPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            using var effect = new BasicEffect(rig.Device)
            {
                TextureEnabled = true,
                Texture = texture,
                World = Matrix.CreateTranslation(0.0f, 0.0f, -10.0f),
                View = rig.Context(rig.Stats).Frame.View,
                Projection = rig.Context(rig.Stats).Frame.Projection,
            };
            var mesh = SkinnedQuad(rig.Device, texture, left: true);
            mesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.0f),
            };
            var model = new RiggedModel { Effect = effect, Meshes = new[] { mesh } };
            rig.Begin();
            rig.Device.RasterizerState = RasterizerState.CullNone;
            var blend = rig.Device.BlendState;
            var depth = rig.Device.DepthStencilState;
            model.Draw(rig.Device, effect.World, rig.Context(rig.Stats).Frame.ViewProjection);

            var pixels = new HalfVector4[Size * Size];
            rig.Hdr.GetData(pixels);
            AssertRgbNear(Vector3.One, pixels[(Size / 2) * Size + Size / 4].ToVector4(), "custom effect");
            Assert.Same(blend, rig.Device.BlendState);
            Assert.Same(depth, rig.Device.DepthStencilState);
        });
    }

    [GpuFact]
    public void Renderer_DrawsOpaqueBeforeSortedTransparentSubmeshes_RegardlessOfSubmissionOrder()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            renderer.MountShaders(new AssetContentManager());
            var near = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0.0f, 1.0f, 0.0f, 1.0f));
            var far = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
            var opaque = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0.0f, 0.0f, 1.0f, 1.0f));
            foreach (var (mesh, distance) in new[] { (near, 10.0f), (far, 20.0f), (opaque, 30.0f) })
            {
                for (int i = 0; i < mesh.Vertices.Length; i++)
                {
                    mesh.Vertices[i].Position.Z = -distance;
                }

                mesh.VertexBuffer.SetData(mesh.Vertices);
                mesh.Centroid = new Vector3(0.0f, 0.0f, -distance);
                mesh.IsDoubleSided = true;
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = ReferenceEquals(mesh, opaque) ? RiggedMaterialAlphaMode.Opaque : RiggedMaterialAlphaMode.Blend,
                    BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, 0.5f),
                };
            }

            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var pose = new TestPose(0.0f);
            var expected = new Vector3(0.5f, 0.0f, 0.0f) * 0.25f
                + new Vector3(0.0f, 0.5f, 0.0f) * 0.5f
                + new Vector3(0.0f, 0.0f, 0.5f) * 0.25f;

            foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
            foreach (bool reversed in new[] { false, true })
            {
                var model = new RiggedModel { Meshes = reversed ? new[] { far, opaque, near } : new[] { near, opaque, far } };
                rig.Begin();
                renderer.AddMesh(model, Matrix.Identity, pose, mode);
                renderer.Flush(in frame, rig.Stats);
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(), $"{mode}, reversed={reversed}");
            }

            var allocationModel = new RiggedModel { Meshes = new[] { near, far } };
            long MeasureAllocations()
            {
                for (int i = 0; i < 32; i++)
                {
                    renderer.AddMesh(allocationModel, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                    renderer.Flush(in frame, rig.Stats);
                }

                long allocated = 0;
                for (int i = 0; i < 64; i++)
                {
                    renderer.AddMesh(allocationModel, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                    long before = AllocationWindow.Start();
                    renderer.Flush(in frame, rig.Stats);
                    allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                }

                return allocated;
            }

            long transparentAllocations = MeasureAllocations();
            near.ImportedMaterial.AlphaMode = RiggedMaterialAlphaMode.Opaque;
            far.ImportedMaterial.AlphaMode = RiggedMaterialAlphaMode.Opaque;
            long opaqueAllocations = MeasureAllocations();
            Assert.True(transparentAllocations <= opaqueAllocations,
                $"Transparent: {transparentAllocations} bytes; opaque: {opaqueAllocations} bytes.");
        });
    }

    [GpuFact]
    public void ViewFlush_SortsStaticAndSkinnedTransparencyBeyondTheOldDistanceLimit()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var staticMaterial = new UnlitTextureMaterial
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            };
            var staticMesh = rig.Quad(staticMaterial, left: true);
            var skinnedMesh = SkinnedQuad(rig.Device, texture: null, left: true);
            skinnedMesh.IsDoubleSided = true;
            skinnedMesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
            };
            var model = new RiggedModel { Meshes = new[] { skinnedMesh } };
            var pose = new TestPose(0.0f);
            var view = new RenderView(null, null, null);
            var oppositeView = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            Vector3 oppositePosition = new(0, 0, -1900);
            Matrix oppositeMatrix = Matrix.CreateLookAt(oppositePosition, Vector3.Zero, Vector3.Up);
            var oppositeFrame = frame with
            {
                View = oppositeMatrix,
                ViewProjection = oppositeMatrix * frame.Projection,
                CameraPosition = oppositePosition,
            };

            try
            {
                foreach (bool skinnedNear in new[] { false, true })
                foreach (bool reversedSubmission in new[] { false, true })
                foreach (bool reversedRenderers in new[] { false, true })
                foreach (bool oppositeCamera in new[] { false, true })
                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                {
                    float staticDepth = skinnedNear ? 1000.0f : 900.0f;
                    float skinnedDepth = skinnedNear ? 900.0f : 1000.0f;
                    staticMaterial.Tint = skinnedNear ? Color.Red : Color.Lime;
                    Vector4 skinnedColor = skinnedNear ? new Vector4(0, 1, 0, 1) : new Vector4(1, 0, 0, 1);
                    for (int i = 0; i < skinnedMesh.Vertices.Length; i++)
                    {
                        var vertex = skinnedMesh.Vertices[i];
                        vertex.Position = new Vector3(vertex.Position.X, vertex.Position.Y, -skinnedDepth);
                        vertex.Color = skinnedColor;
                        skinnedMesh.Vertices[i] = vertex;
                    }
                    skinnedMesh.VertexBuffer.SetData(skinnedMesh.Vertices);
                    skinnedMesh.Centroid = new Vector3(0, 0, -skinnedDepth);

                    Matrix staticWorld = Matrix.CreateScale(2000.0f) * Matrix.CreateTranslation(0, 0, -staticDepth);
                    void SubmitStatic() => staticRenderer.AddMesh(staticMesh, staticWorld, Matrix.Identity);
                    void SubmitSkinned() => skinnedRenderer.AddMesh(model, Matrix.Identity, pose, mode);

                    rig.Begin();
                    if (reversedSubmission)
                    {
                        SubmitSkinned();
                        SubmitStatic();
                    }
                    else
                    {
                        SubmitStatic();
                        SubmitSkinned();
                    }

                    IViewFlushableRenderer[] renderers = reversedRenderers
                        ? new IViewFlushableRenderer[] { skinnedRenderer, staticRenderer }
                        : new IViewFlushableRenderer[] { staticRenderer, skinnedRenderer };
                    var activeFrame = oppositeCamera ? oppositeFrame : frame;
                    DefaultViewPipeline.FlushRenderers(rig.Device, oppositeCamera ? oppositeView : view, in activeFrame, renderers);

                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    Vector3 background = new(0.25f, 0.5f, 0.75f);
                    Vector3 staticColor = skinnedNear ? Vector3.UnitX : Vector3.UnitY;
                    Vector3 skinColor = (skinnedNear ? Vector3.UnitY : Vector3.UnitX) * 0.5f;
                    bool skinIsNear = skinnedNear != oppositeCamera;
                    Vector3 far = skinIsNear ? staticColor : skinColor;
                    Vector3 near = skinIsNear ? skinColor : staticColor;
                    Vector3 expected = background * 0.25f + far * 0.25f + near * 0.5f;
                    int x = Size / 2 + (oppositeCamera ? 2 : -2);
                    AssertRgbNear(expected, pixels[(Size / 2) * Size + x].ToVector4(),
                        $"skinnedNear={skinnedNear}, reversedSubmission={reversedSubmission}, reversedRenderers={reversedRenderers}, oppositeCamera={oppositeCamera}, {mode}");
                }

                rig.Begin();
                staticRenderer.AddMesh(staticMesh, Matrix.CreateScale(2000.0f) * Matrix.CreateTranslation(0, 0, -1000), Matrix.Identity);
                skinnedRenderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                var queue = new ViewTransparentQueue();
                staticRenderer.FlushForView(in frame, rig.Stats, queue);
                skinnedRenderer.FlushForView(in frame, rig.Stats, queue);
                rig.Device.BlendState = BlendState.Additive;
                rig.Device.DepthStencilState = DepthStencilState.None;
                rig.Device.RasterizerState = RasterizerState.CullClockwise;
                rig.Device.SamplerStates[0] = SamplerState.PointWrap;
                rig.Device.SamplerStates[1] = SamplerState.LinearWrap;
                queue.Draw(rig.Device, in frame, rig.Stats);
                Assert.Same(BlendState.Additive, rig.Device.BlendState);
                Assert.Same(DepthStencilState.None, rig.Device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, rig.Device.RasterizerState);
                Assert.Same(SamplerState.PointWrap, rig.Device.SamplerStates[0]);
                Assert.Same(SamplerState.LinearWrap, rig.Device.SamplerStates[1]);
                var restoredPixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(restoredPixels);
                Vector3 restoredExpected = new Vector3(0.25f, 0.5f, 0.75f) * 0.25f
                    + Vector3.UnitX * 0.25f
                    + Vector3.UnitY * 0.5f * 0.5f;
                AssertRgbNear(restoredExpected, restoredPixels[(Size / 2) * Size + Size / 2 - 2].ToVector4(),
                    "transparent state-cache invalidation");
            }
            finally
            {
                model.Dispose();
                staticMesh.VertexBuffer.Dispose();
                staticMesh.IndexBuffer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewFlush_EqualDepthKeepsCrossRendererSubmissionOrder()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var staticMaterial = new UnlitTextureMaterial
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                Tint = Color.Red,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            };
            var staticMesh = rig.Quad(staticMaterial, left: true);
            var skinnedMesh = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0, 1, 0, 1));
            skinnedMesh.IsDoubleSided = true;
            skinnedMesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
            };
            for (int i = 0; i < skinnedMesh.Vertices.Length; i++)
            {
                skinnedMesh.Vertices[i].Position.Z = -900.0f;
            }
            skinnedMesh.VertexBuffer.SetData(skinnedMesh.Vertices);
            skinnedMesh.Centroid = new Vector3(0, 0, -900);
            var model = new RiggedModel { Meshes = new[] { skinnedMesh } };
            var pose = new TestPose(0.0f);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            Matrix staticWorld = Matrix.CreateScale(2000.0f) * Matrix.CreateTranslation(0, 0, -900);

            try
            {
                foreach (bool skinnedFirst in new[] { false, true })
                foreach (bool reversedRenderers in new[] { false, true })
                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                {
                    rig.Begin();
                    if (skinnedFirst)
                    {
                        skinnedRenderer.AddMesh(model, Matrix.Identity, pose, mode);
                        staticRenderer.AddMesh(staticMesh, staticWorld, Matrix.Identity);
                    }
                    else
                    {
                        staticRenderer.AddMesh(staticMesh, staticWorld, Matrix.Identity);
                        skinnedRenderer.AddMesh(model, Matrix.Identity, pose, mode);
                    }

                    IViewFlushableRenderer[] renderers = reversedRenderers
                        ? new IViewFlushableRenderer[] { skinnedRenderer, staticRenderer }
                        : new IViewFlushableRenderer[] { staticRenderer, skinnedRenderer };
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame, renderers);

                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    Vector3 first = skinnedFirst ? Vector3.UnitY * 0.5f : Vector3.UnitX;
                    Vector3 second = skinnedFirst ? Vector3.UnitX : Vector3.UnitY * 0.5f;
                    Vector3 expected = new Vector3(0.25f, 0.5f, 0.75f) * 0.25f + first * 0.25f + second * 0.5f;
                    AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 2 - 2].ToVector4(),
                        $"skinnedFirst={skinnedFirst}, reversedRenderers={reversedRenderers}, {mode}");
                }
            }
            finally
            {
                model.Dispose();
                staticMesh.VertexBuffer.Dispose();
                staticMesh.IndexBuffer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewFlush_RetainsSkinnedShadowCastersUntilTheStaticShadowCallback()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var pose = new TestPose(10.0f);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
            shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, frame.ViewProjection,
                new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));
            staticRenderer.RegisterPostShadowCallback(context =>
            {
                context.Shadows = shadows;
                skinnedRenderer.DrawShadowCasters(in context);
            });

            void ClearAtlas()
            {
                rig.Device.SetRenderTarget(atlas);
                rig.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                rig.Device.SetRenderTarget(rig.Hdr);
            }

            try
            {
                foreach (bool skinnedFirst in new[] { false, true })
                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (var alphaMode in new[] { RiggedMaterialAlphaMode.Opaque, RiggedMaterialAlphaMode.Blend })
                {
                    mesh.ImportedMaterial = new RiggedModelMaterial
                    {
                        AlphaMode = alphaMode,
                        BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
                    };
                    rig.Begin();
                    ClearAtlas();
                    skinnedRenderer.AddMesh(model, Matrix.Identity, pose, mode);
                    IViewFlushableRenderer[] renderers = skinnedFirst
                        ? new IViewFlushableRenderer[] { skinnedRenderer, staticRenderer }
                        : new IViewFlushableRenderer[] { staticRenderer, skinnedRenderer };
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame, renderers);

                    var values = new float[Size * Size];
                    atlas.GetData(values);
                    int centre = (Size / 2) * Size + Size / 4;
                    Assert.True((alphaMode == RiggedMaterialAlphaMode.Opaque) == (values[centre] < 0.999f),
                        $"skinnedFirst={skinnedFirst}, {mode}, {alphaMode}: shadow depth {values[centre]}");
                    var color = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(color);
                    Vector3 expected = alphaMode == RiggedMaterialAlphaMode.Opaque
                        ? new Vector3(0.5f)
                        : new Vector3(0.5f) * 0.5f + new Vector3(0.25f, 0.5f, 0.75f) * 0.5f;
                    AssertRgbNear(expected, color[centre].ToVector4(), $"skinnedFirst={skinnedFirst}, {mode}, {alphaMode}");

                    ClearAtlas();
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame, renderers);
                    atlas.GetData(values);
                    Assert.Equal(1.0f, values[centre]);
                }
            }
            finally
            {
                model.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewFlush_UsesInterfaceImplementationsOfDerivedRenderers()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            Game game = GpuDeviceHost.Instance.Game;
            var events = new List<string>();
            using var staticRenderer = new DerivedStaticRenderer(game, events);
            using var skinnedRenderer = new DerivedSkinnedRenderer(game, events);
            staticRenderer.Initialize();
            skinnedRenderer.Initialize();
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame;

            try
            {
                rig.Begin();
                DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame,
                    new IViewFlushableRenderer[] { staticRenderer, skinnedRenderer });
                Assert.Equal(new[] { "static", "skinned" }, events);
            }
            finally
            {
                game.Components.Remove(staticRenderer);
                game.Components.Remove(skinnedRenderer);
            }
        });
    }

    [GpuFact]
    public void ViewFlush_RepeatedStaticRendererRetainsPreviouslyQueuedItems()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            UnlitTextureMaterial Transparent(Color color) => new()
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                Tint = color,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            };
            var farMesh = rig.Quad(Transparent(Color.Red), left: true);
            var nearMesh = rig.Quad(Transparent(Color.Lime), left: true);
            Matrix farWorld = Matrix.CreateScale(100.0f) * Matrix.CreateTranslation(0, 0, -40);
            Matrix nearWorld = Matrix.CreateScale(100.0f) * Matrix.CreateTranslation(0, 0, -10);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame;

            try
            {
                foreach (bool addNear in new[] { false, true })
                {
                    rig.Begin();
                    view.RenderStats.Reset();
                    renderer.AddMesh(farMesh, farWorld, Matrix.Identity);
                    var between = new RecordingRenderer(() =>
                    {
                        if (addNear)
                        {
                            renderer.AddMesh(nearMesh, nearWorld, Matrix.Identity);
                        }
                    });
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame,
                        new IViewFlushableRenderer[] { renderer, between, renderer });

                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    Vector3 background = new(0.25f, 0.5f, 0.75f);
                    Vector3 expected = addNear
                        ? background * 0.25f + Vector3.UnitX * 0.25f + Vector3.UnitY * 0.5f
                        : background * 0.5f + Vector3.UnitX * 0.5f;
                    AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(), $"addNear={addNear}");
                    Assert.Equal(addNear ? 2 : 1, view.RenderStats.TransparentItems);
                }
            }
            finally
            {
                farMesh.VertexBuffer.Dispose();
                farMesh.IndexBuffer.Dispose();
                nearMesh.VertexBuffer.Dispose();
                nearMesh.IndexBuffer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewFlush_RepeatedSkinnedRendererDoesNotDuplicateQueuedItems()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            var renderer = scope.Renderer;
            var farMesh = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0, 0, 1, 1));
            var nearMesh = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(1, 1, 0, 1));
            foreach (var mesh in new[] { farMesh, nearMesh })
            {
                mesh.IsDoubleSided = true;
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = RiggedMaterialAlphaMode.Blend,
                    BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
                };
            }

            var farModel = new RiggedModel { Meshes = new[] { farMesh } };
            var nearModel = new RiggedModel { Meshes = new[] { nearMesh } };
            var pose = new TestPose(0.0f);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };

            try
            {
                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                {
                    rig.Begin();
                    view.RenderStats.Reset();
                    renderer.AddMesh(farModel, Matrix.CreateTranslation(0, 0, -30), pose, mode);
                    var between = new RecordingRenderer(
                        () => renderer.AddMesh(nearModel, Matrix.CreateTranslation(0, 0, -20), pose, mode));
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame,
                        new IViewFlushableRenderer[] { renderer, between, renderer });

                    var pixels = new HalfVector4[Size * Size];
                    rig.Hdr.GetData(pixels);
                    Vector3 expected = new Vector3(0.25f, 0.5f, 0.75f) * 0.25f
                        + Vector3.UnitZ * 0.5f * 0.25f
                        + new Vector3(1, 1, 0) * 0.5f * 0.5f;
                    AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(), mode.ToString());
                    Assert.Equal(2, view.RenderStats.DrawCalls);
                }
            }
            finally
            {
                farModel.Dispose();
                nearModel.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewFlush_InterleavedRendererComposesBehindAllSharedTransparency()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var staticMesh = rig.Quad(new UnlitTextureMaterial
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                Tint = Color.Red,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            }, left: true);
            var skinnedMesh = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0, 1, 0, 1));
            skinnedMesh.IsDoubleSided = true;
            skinnedMesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
            };
            var model = new RiggedModel { Meshes = new[] { skinnedMesh } };
            var pose = new TestPose(0.0f);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var between = new RecordingRenderer(() =>
                rig.Device.Clear(ClearOptions.Target, new Vector4(0, 0, 1, 1), 1.0f, 0));

            try
            {
                rig.Begin();
                staticRenderer.AddMesh(staticMesh,
                    Matrix.CreateScale(100.0f) * Matrix.CreateTranslation(0, 0, -30), Matrix.Identity);
                skinnedRenderer.AddMesh(model, Matrix.CreateTranslation(0, 0, -10), pose, SkinningModeSelection.LinearBlend);
                DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame,
                    new IViewFlushableRenderer[] { staticRenderer, between, skinnedRenderer });

                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                Vector3 expected = Vector3.UnitZ * 0.25f + Vector3.UnitX * 0.25f + Vector3.UnitY * 0.5f * 0.5f;
                AssertRgbNear(expected, pixels[(Size / 2) * Size + Size / 4].ToVector4(), "interleaved renderer");
            }
            finally
            {
                model.Dispose();
                staticMesh.VertexBuffer.Dispose();
                staticMesh.IndexBuffer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ViewPipelines_InterleaveStaticSubmeshesAndSkinnedMeshesBeforeOverlays()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var events = new List<string>();
            staticRenderer.RegisterPostShadowCallback(_ => events.Add("shadow"));

            UnlitTextureMaterial Transparent(Color color) => new()
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                Tint = color,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            };

            VertexPositionNormalTexture Vertex(float x, float y, float z)
                => new(new Vector3(x, y, z), Vector3.UnitZ, Vector2.Zero);

            var staticMesh = new StaticModelMesh();
            staticMesh.SetData(
                new[]
                {
                    Vertex(-100, -100, -10), Vertex(-100, 100, -10), Vertex(0, 100, -10), Vertex(0, -100, -10),
                    Vertex(-100, -100, -30), Vertex(-100, 100, -30), Vertex(0, 100, -30), Vertex(0, -100, -30),
                },
                new uint[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 });
            staticMesh.SubMeshes.Add(new SubMesh { IndexStart = 0, PrimitiveCount = 2, Material = Transparent(Color.Lime) });
            staticMesh.SubMeshes.Add(new SubMesh { IndexStart = 6, PrimitiveCount = 2, Material = Transparent(Color.Red) });
            InitializeWithShortIndices(staticMesh, rig.Device);

            var middle = SkinnedQuad(rig.Device, texture: null, left: true, new Vector4(0, 0, 1, 1));
            var opaque = SkinnedQuad(rig.Device, texture: null, left: true, Vector4.One);
            foreach (var (mesh, distance, alphaMode) in new[]
            {
                (middle, 20.0f, RiggedMaterialAlphaMode.Blend),
                (opaque, 40.0f, RiggedMaterialAlphaMode.Opaque),
            })
            {
                for (int i = 0; i < mesh.Vertices.Length; i++)
                {
                    mesh.Vertices[i].Position.Z = -distance;
                }
                mesh.VertexBuffer.SetData(mesh.Vertices);
                mesh.Centroid = new Vector3(0, 0, -distance);
                mesh.IsDoubleSided = true;
                mesh.ImportedMaterial = new RiggedModelMaterial
                {
                    AlphaMode = alphaMode,
                    BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
                };
            }

            var model = new RiggedModel { Meshes = new[] { middle, opaque } };
            var pose = new TestPose(0.0f);
            var frame = rig.Context(rig.Stats).Frame with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) } };
            var view = new RenderView(new World(), null, null);
            Vector4 beforeStatic = default;
            var before = new RecordingRenderer(() => beforeStatic = ReadPixel());
            var between = new RecordingRenderer(() =>
            {
                AssertRgbNear(new Vector3(beforeStatic.X, beforeStatic.Y, beforeStatic.Z), ReadPixel(), "interleaved renderer before transparency");
                events.Add("between");
            });
            var recorder = new RecordingRenderer(() => events.Add("renderer"));
            IViewFlushableRenderer[] renderers = { before, staticRenderer, between, skinnedRenderer, recorder };
            var expected = new Vector3(0.5f) * 0.125f
                + Vector3.UnitX * 0.125f
                + Vector3.UnitZ * 0.5f * 0.25f
                + Vector3.UnitY * 0.5f;

            Vector4 ReadPixel()
            {
                var pixels = new HalfVector4[Size * Size];
                rig.Hdr.GetData(pixels);
                return pixels[(Size / 2) * Size + Size / 4].ToVector4();
            }

            var editorPipeline = new OverlayViewPipeline
            {
                RenderGridAction = (_, _, _) =>
                {
                    AssertRgbNear(expected, ReadPixel(), "editor before grid");
                    events.Add("grid");
                },
                RenderGizmosAction = (_, _, _) => events.Add("gizmos"),
                RenderUIOverlayAction = (_, _, _) => events.Add("ui"),
            };

            try
            {
                foreach (var (name, pipeline) in new (string, IViewRenderPipeline)[]
                {
                    ("default", DefaultViewPipeline.Instance),
                    ("sky", new SkyBackgroundViewPipeline(new SkySettings())),
                    ("editor", editorPipeline),
                })
                {
                    rig.Begin();
                    events.Clear();
                    staticRenderer.AddMesh(staticMesh, Matrix.Identity, Matrix.Identity);
                    skinnedRenderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                    pipeline.RenderView(rig.Device, view, in frame, renderers);

                    AssertRgbNear(expected, ReadPixel(), name);
                    if (name == "editor")
                    {
                        Assert.Equal(new[] { "shadow", "between", "renderer", "grid", "gizmos", "ui" }, events);
                    }
                    else
                    {
                        Assert.Equal(new[] { "shadow", "between", "renderer" }, events);
                    }
                }
            }
            finally
            {
                model.Dispose();
                staticMesh.VertexBuffer.Dispose();
                staticMesh.IndexBuffer.Dispose();
            }
        });
    }

    [GpuFact]
    public void SharedTransparentQueue_DoesNotAllocateMoreThanIndependentFlushesAfterWarmup()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var staticScope = new StaticRendererScope(GpuDeviceHost.Instance.Game);
            using var skinnedScope = new RendererScope(GpuDeviceHost.Instance.Game);
            var staticRenderer = staticScope.Renderer;
            var skinnedRenderer = skinnedScope.Renderer;
            var material = new UnlitTextureMaterial
            {
                Queue = RenderQueue.Transparent,
                Alpha = 0.5f,
                BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead,
                RasterizerState = RasterizerState.CullNone,
            };
            var staticMesh = rig.Quad(material, left: true);
            var skinnedMesh = SkinnedQuad(rig.Device, texture: null, left: true);
            skinnedMesh.IsDoubleSided = true;
            skinnedMesh.Centroid = new Vector3(0, 0, -10);
            for (int i = 0; i < skinnedMesh.Vertices.Length; i++)
            {
                skinnedMesh.Vertices[i].Position.Z = -10;
            }
            skinnedMesh.VertexBuffer.SetData(skinnedMesh.Vertices);
            skinnedMesh.ImportedMaterial = new RiggedModelMaterial
            {
                AlphaMode = RiggedMaterialAlphaMode.Blend,
                BaseColorFactor = new Vector4(1, 1, 1, 0.5f),
            };
            var model = new RiggedModel { Meshes = new[] { skinnedMesh } };
            var pose = new TestPose(0.0f);
            var view = new RenderView(null, null, null);
            var frame = rig.Context(rig.Stats).Frame;
            IViewFlushableRenderer[] renderers = { staticRenderer, skinnedRenderer };
            Matrix staticWorld = Matrix.CreateScale(40.0f) * Matrix.CreateTranslation(0, 0, -20);

            void Draw(bool shared)
            {
                staticRenderer.AddMesh(staticMesh, staticWorld, Matrix.Identity);
                skinnedRenderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                if (shared)
                {
                    DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame, renderers);
                }
                else
                {
                    staticRenderer.Flush(in frame, rig.Stats);
                    skinnedRenderer.Flush(in frame, rig.Stats);
                }
            }

            long Measure(bool shared)
            {
                for (int i = 0; i < 32; i++)
                {
                    Draw(shared);
                }

                (shared ? view.RenderStats : rig.Stats).Reset();
                long total = 0;
                for (int i = 0; i < 64; i++)
                {
                    staticRenderer.AddMesh(staticMesh, staticWorld, Matrix.Identity);
                    skinnedRenderer.AddMesh(model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend);
                    long before = AllocationWindow.Start();
                    if (shared)
                    {
                        DefaultViewPipeline.FlushRenderers(rig.Device, view, in frame, renderers);
                    }
                    else
                    {
                        staticRenderer.Flush(in frame, rig.Stats);
                        skinnedRenderer.Flush(in frame, rig.Stats);
                    }
                    total += GC.GetAllocatedBytesForCurrentThread() - before;
                }
                return total;
            }

            try
            {
                rig.Begin();
                long independent = Measure(shared: false);
                int independentDrawCalls = rig.Stats.DrawCalls;
                int independentStateChanges = rig.Stats.StateChanges;
                long shared = Measure(shared: true);
                _output.WriteLine($"64 flushes after warmup: independent={independent} bytes; shared={shared} bytes.");
                _output.WriteLine($"Draw calls: independent={independentDrawCalls}; shared={view.RenderStats.DrawCalls}. "
                    + $"State changes: independent={independentStateChanges}; shared={view.RenderStats.StateChanges}.");
                Assert.True(shared <= independent, $"Independent: {independent} bytes; shared: {shared} bytes.");
                Assert.Equal(independentDrawCalls, view.RenderStats.DrawCalls);
            }
            finally
            {
                model.Dispose();
                staticMesh.VertexBuffer.Dispose();
                staticMesh.IndexBuffer.Dispose();
            }
        });
    }

    // ---- Helpers ----

    private static void AssertRgbNear(Vector3 expected, Vector4 actual, string label)
    {
        const float tolerance = 2.0f / 255.0f;
        Assert.True(MathF.Abs(expected.X - actual.X) <= tolerance
            && MathF.Abs(expected.Y - actual.Y) <= tolerance
            && MathF.Abs(expected.Z - actual.Z) <= tolerance,
            $"{label}: expected RGB {expected} but was {actual}");
    }

    private static void AssertNear(Vector4 expected, Vector4 actual, string label)
    {
        Assert.True((expected - actual).Length() < 0.01f, $"{label}: expected {expected} but was {actual}");
    }

    /// <summary>Draws a double-sided textureless quad of the given vertex colour through the renderer and reads one pixel of its covered half.</summary>
    private static Vector4 DrawQuadAndReadPixel(
        Rig rig, SkinnedMeshRendererComponent renderer, in RenderFrame frame, TestPose pose, SkinningModeSelection mode, bool pbr, Vector4 vertexColor)
    {
        var mesh = SkinnedQuad(rig.Device, texture: null, left: true, vertexColor);
        mesh.IsDoubleSided = true;
        var model = new RiggedModel { Meshes = new[] { mesh } };
        var pbrMaterial = pbr ? new LitPbrMaterial() : null;

        rig.Begin();
        renderer.AddMesh(model, Matrix.Identity, pose, mode, true, true, null, pbrMaterial);
        renderer.Flush(in frame, rig.Stats);

        var scene = new HalfVector4[Size * Size];
        rig.Hdr.GetData(scene);
        return scene[(Size / 2) * Size + Size / 4].ToVector4();
    }

    /// <summary>A skinned mesh renderer added to the shared test game, taken out of it again when disposed.</summary>
    private sealed class RendererScope : IDisposable
    {
        private readonly Game _game;

        public RendererScope(Game game)
        {
            _game = game;
            Renderer = new SkinnedMeshRendererComponent(game);
            Renderer.Initialize();
        }

        public SkinnedMeshRendererComponent Renderer { get; }

        public void Dispose()
        {
            _game.Components.Remove(Renderer);
            Renderer.Dispose();
        }
    }

    private sealed class StaticRendererScope : IDisposable
    {
        private readonly Game _game;

        public StaticRendererScope(Game game)
        {
            _game = game;
            Renderer = new StaticMeshRendererComponent(game);
            Renderer.Initialize();
        }

        public StaticMeshRendererComponent Renderer { get; }

        public void Dispose()
        {
            _game.Components.Remove(Renderer);
            Renderer.Dispose();
        }
    }

    private sealed class RecordingRenderer : IViewFlushableRenderer
    {
        private readonly Action _onFlush;

        public RecordingRenderer(Action onFlush) => _onFlush = onFlush;

        public void Flush(in RenderFrame frame, RenderStats stats = null) => _onFlush();
    }

    private sealed class DerivedStaticRenderer : StaticMeshRendererComponent, IViewFlushableRenderer
    {
        private readonly List<string> _events;

        public DerivedStaticRenderer(Game game, List<string> events) : base(game) => _events = events;

        void IViewFlushableRenderer.Flush(in RenderFrame frame, RenderStats stats)
        {
            _events.Add("static");
            base.Flush(in frame, stats);
        }
    }

    private sealed class DerivedSkinnedRenderer : SkinnedMeshRendererComponent, IViewFlushableRenderer
    {
        private readonly List<string> _events;

        public DerivedSkinnedRenderer(Game game, List<string> events) : base(game) => _events = events;

        void IViewFlushableRenderer.Flush(in RenderFrame frame, RenderStats stats)
        {
            _events.Add("skinned");
            base.Flush(in frame, stats);
        }
    }

    // The test device had the Reach profile, which has no 32-bit indices (StaticModelMesh.Initialize makes them); it is HiDef since
    // the lens flare occlusion. The buffers are built here with 16-bit indices and handed to the mesh, whose buffer properties have a private setter.
    private static void InitializeWithShortIndices(StaticModelMesh mesh, GraphicsDevice device)
    {
        var vertices = mesh.GetVertices().ToArray();
        var indices = mesh.GetIndices();
        var vertexBuffer = new VertexBuffer(device, typeof(VertexPositionNormalTexture), vertices.Length, BufferUsage.None);
        vertexBuffer.SetData(vertices);
        var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.None);
        indexBuffer.SetData(indices.Select(static index => (ushort)index).ToArray());
        SetPrivateProperty(mesh, "VertexBuffer", vertexBuffer);
        SetPrivateProperty(mesh, "IndexBuffer", indexBuffer);
    }

    private static void SetPrivateProperty(object target, string name, object value)
    {
        target.GetType().GetProperty(name)!.GetSetMethod(nonPublic: true)!.Invoke(target, new[] { value });
    }

    private static RiggedModel.RiggedModelMesh SkinnedQuad(GraphicsDevice device, Texture2D texture, bool left, Vector4? vertexColor = null)
    {
        float x0 = -100.0f;
        float x1 = left ? 0.0f : 100.0f;
        VertexPositionTextureNormalTangentWeights Vertex(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x, y, 0.0f),
            Color = vertexColor ?? Vector4.One,
            Normal = Vector3.UnitZ,
            TextureCoordinate = new Vector2(u, v),
            Tangent = Vector3.UnitX,
            BiTangent = Vector3.UnitY,
            BlendIndices = Vector4.Zero,
            BlendWeights = new Vector4(1.0f, 0.0f, 0.0f, 0.0f),
        };

        var mesh = new RiggedModel.RiggedModelMesh
        {
            Texture = texture,
            Vertices = new[]
            {
                Vertex(x0, -100.0f, 0.0f, 1.0f), Vertex(x0, 100.0f, 0.0f, 0.0f),
                Vertex(x1, 100.0f, 1.0f, 0.0f), Vertex(x1, -100.0f, 1.0f, 1.0f),
            },
            Indices = new[] { 0, 1, 2, 0, 2, 3 },
        };

        // The test device had the Reach profile (HiDef since the lens flare occlusion), which has no 32-bit indices: the buffers are
        // made here with 16-bit ones, and the
        // mesh keeps them (its Initialize returns early when valid buffers of the same device are there).
        var vertexBuffer = new VertexBuffer(device, VertexPositionTextureNormalTangentWeights.VertexDeclaration, mesh.Vertices.Length, BufferUsage.None);
        vertexBuffer.SetData(mesh.Vertices);
        var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, mesh.Indices.Length, BufferUsage.None);
        indexBuffer.SetData(Array.ConvertAll(mesh.Indices, static index => (ushort)index));
        SetPrivateProperty(mesh, "VertexBuffer", vertexBuffer);
        SetPrivateProperty(mesh, "IndexBuffer", indexBuffer);
        return mesh;
    }

    /// <summary>A skinned pose that puts bone 0 at (0, 0, -distance) in both skinning modes, with a rigid palette elsewhere.</summary>
    private sealed class TestPose : ISkinnedMeshPoseProvider
    {
        public TestPose(float distance)
        {
            SkinningPalette = new Matrix[128];
            for (int i = 0; i < SkinningPalette.Length; i++)
            {
                SkinningPalette[i] = Matrix.Identity;
            }

            SkinningPalette[0] = Matrix.CreateTranslation(0.0f, 0.0f, -distance);

            DualQuaternionSkinningPalette = new Vector4[256];
            for (int i = 0; i < 128; i++)
            {
                DualQuaternionSkinningPalette[i * 2] = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
                DualQuaternionSkinningPalette[i * 2 + 1] = Vector4.Zero;
            }

            // A translation t is the dual part (t / 2, 0) of a unit real part (0, 0, 0, 1).
            DualQuaternionSkinningPalette[1] = new Vector4(0.0f, 0.0f, -distance * 0.5f, 0.0f);
        }

        public Matrix[] SkinningPalette { get; }

        public Vector4[] DualQuaternionSkinningPalette { get; }

        public bool CanUseDualQuaternionSkinning => true;

        public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration) => null;

        public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh) => Matrix.Identity;
    }

    /// <summary>
    /// A device-level rig: a scene target (HalfVector4, Depth24Stencil8, as the HDR target of a view), a pre-pass target (Single,
    /// Depth24), a perspective camera of 60 degrees looking down -Z from the origin, and the static pass with its effect.
    /// </summary>
    private sealed class Rig : IDisposable
    {
        private readonly Matrix _view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
        private readonly Matrix _projection = Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 5000.0f);

        public Rig()
        {
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            Hdr = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            Depth = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            Pass = new SceneDepthPass
            {
                SceneDepthShader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName)),
            };
        }

        public GraphicsDevice Device { get; }

        public RenderTarget2D Hdr { get; }

        public RenderTarget2D Depth { get; }

        public SceneDepthPrepass Prepass { get; } = new();

        public SceneDepthPass Pass { get; }

        public RenderStats Stats { get; } = new();

        /// <summary>Binds the scene target, clears it, resets the counters and activates the pre-pass on its target.</summary>
        public void Begin()
        {
            Prepass.Deactivate();
            Stats.Reset();
            Device.SetRenderTarget(Hdr);
            Device.Viewport = new Viewport(0, 0, Size, Size);
            Device.BlendState = BlendState.Opaque;
            Device.DepthStencilState = DepthStencilState.Default;
            Device.RasterizerState = RasterizerState.CullCounterClockwise;
            Device.ScissorRectangle = new Rectangle(0, 0, Size, Size);
            Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, new Vector4(0.25f, 0.5f, 0.75f, 1.0f), 1.0f, 0);
            Assert.True(Prepass.Activate(Device, Depth));
            Assert.Same(Hdr, Device.GetRenderTargets()[0].RenderTarget);
        }

        public RenderContext Context(RenderStats stats) => new()
        {
            Device = Device,
            Frame = new RenderFrame(_view, _projection, Vector3.Zero, new Rectangle(0, 0, Size, Size)),
            SceneDepth = Prepass,
            Stats = stats,
        };

        public StaticModelMesh Quad(MaterialBase material, bool left)
        {
            float x1 = left ? 0.0f : 1.0f;
            var mesh = new StaticModelMesh { Material = material };
            mesh.SetData(
                new[]
                {
                    new VertexPositionNormalTexture(new Vector3(-1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f)),
                    new VertexPositionNormalTexture(new Vector3(-1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f)),
                    new VertexPositionNormalTexture(new Vector3(x1, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f)),
                    new VertexPositionNormalTexture(new Vector3(x1, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f)),
                },
                new uint[] { 0, 1, 2, 0, 2, 3 });
            InitializeWithShortIndices(mesh, Device);
            return mesh;
        }

        /// <summary>A quad item at <paramref name="distance"/> in front of the camera, large enough to cover the whole view when full.</summary>
        public RenderItem StaticItem(StaticModelMesh mesh, MaterialBase material, float distance)
        {
            // The quad is 2 units wide: scale it so that it spans well over the field of view at that distance.
            float scale = distance * 2.0f;
            return new RenderItem
            {
                Mesh = mesh,
                Material = material,
                ComponentCastShadows = true,
                ComponentReceiveShadows = true,
                World = Matrix.CreateScale(scale) * Matrix.CreateTranslation(0.0f, 0.0f, -distance),
                WorldInverseTranspose = Matrix.Identity,
            };
        }

        public void RunStaticPass(List<RenderItem> items)
        {
            Pass.Execute(Context(Stats), items, new RenderStateCache(), new ShaderBindCache(), null!);
        }

        public void RunSkinned(
            ShaderWrapper shader,
            RiggedModel.RiggedModelMesh mesh,
            ISkinnedMeshPoseProvider pose,
            SkinningMode mode,
            Texture2D texture,
            float alphaCutoff,
            SamplerState? samplerState = null)
        {
            Assert.True(Prepass.BeginDraw(Device));
            try
            {
                var context = Context(Stats);
                SkinnedMeshRendererComponent.DrawSceneDepthMesh(
                    shader, mesh, Matrix.Identity, pose, mode, texture, alphaCutoff,
                    RasterizerState.CullNone, samplerState ?? SamplerState.PointClamp, in context);
            }
            finally
            {
                Prepass.EndDraw(Device);
            }
        }

        public float[] ReadDepth()
        {
            Device.SetRenderTarget(null);
            var values = new float[Size * Size];
            Depth.GetData(values);
            return values;
        }

        public void Dispose()
        {
            Prepass.Deactivate();
            Device.SetRenderTarget(null);
            Hdr.Dispose();
            Depth.Dispose();
        }
    }

    /// <summary>
    /// A renderer that does what the static renderer does for the pre-pass: when the frame carries an active pre-pass it runs the
    /// static pass on one plane at <see cref="Distance"/> in front of the camera, and it reads the centre of the pre-pass target back.
    /// </summary>
    private sealed class DepthRecorder : IViewFlushableRenderer
    {
        public const float Distance = 25.0f;

        private readonly GraphicsDevice _device;
        private readonly SceneDepthPass _pass;
        private readonly LitDiffuseMaterial _material = new() { RasterizerState = RasterizerState.CullNone };
        private readonly StaticModelMesh _mesh = new();

        public DepthRecorder(GraphicsDevice device)
        {
            _device = device;
            _pass = new SceneDepthPass
            {
                SceneDepthShader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName)),
            };
            _mesh.Material = _material;
            _mesh.SetData(
                new[]
                {
                    new VertexPositionNormalTexture(new Vector3(-1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f)),
                    new VertexPositionNormalTexture(new Vector3(-1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f)),
                    new VertexPositionNormalTexture(new Vector3(1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f)),
                    new VertexPositionNormalTexture(new Vector3(1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f)),
                },
                new uint[] { 0, 1, 2, 0, 2, 3 });
            InitializeWithShortIndices(_mesh, device);
        }

        public bool Flushed { get; private set; }

        public bool Seen { get; private set; }

        public float ProjectionM44 { get; private set; }

        public float CenterDepth { get; private set; }

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            Flushed = true;
            ProjectionM44 = frame.Projection.M44;
            var prepass = frame.SceneDepth;
            Seen = prepass is { IsActive: true };
            if (!Seen)
            {
                return;
            }

            // The plane sits Distance in front of the camera whatever the camera is: world = T(0, 0, -d) * inverse(view).
            var item = new RenderItem
            {
                Mesh = _mesh,
                Material = _material,
                ComponentCastShadows = true,
                World = Matrix.CreateScale(Distance * 3.0f) * Matrix.CreateTranslation(0.0f, 0.0f, -Distance) * Matrix.Invert(frame.View),
            };
            var context = new RenderContext { Device = _device, Frame = frame, SceneDepth = prepass, Stats = stats };
            _pass.Execute(context, new List<RenderItem> { item }, new RenderStateCache(), new ShaderBindCache(), null!);

            var target = prepass.Target;
            var values = new float[target.Width * target.Height];
            target.GetData(values);
            CenterDepth = values[(target.Height / 2) * target.Width + target.Width / 2];
        }
    }

    /// <summary>A pipeline that renders the whole view at once (the editor's OverlayViewPipeline is one): not an <see cref="IScenePhaseViewPipeline"/>.</summary>
    private sealed class FlushingWholeViewPipeline : IViewRenderPipeline
    {
        public void RenderView(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame, IReadOnlyList<IViewFlushableRenderer> renderers)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                renderers[i].Flush(in frame, view.RenderStats);
            }
        }
    }

    /// <summary>A render pipeline with the tonemap effect and a recording renderer, on a private pool installed as the shared one.</summary>
    private sealed class PipelineScope : IDisposable
    {
        private readonly RenderTargetPool _previousShared;
        private readonly SpriteBatch _spriteBatch;
        private readonly List<IDisposable> _surfaces = new();

        public PipelineScope()
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            _previousShared = RenderTargetPool.Shared;
            Pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = Pool;

            Recorder = new DepthRecorder(device);
            _spriteBatch = new SpriteBatch(device);
            Pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { Recorder }, _spriteBatch);
            Pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
        }

        public RenderTargetPool Pool { get; }

        public RenderPipeline Pipeline { get; }

        public DepthRecorder Recorder { get; }

        public RenderView AddView(
            int width,
            int height,
            IViewRenderPipeline? pipeline,
            bool ssao,
            bool perspective,
            ColorPipelineMode mode = ColorPipelineMode.LinearHdr)
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var surface = new RenderTargetSurface(device, width, height, SurfaceFormat.Color, DepthFormat.Depth24, Pool);
            _surfaces.Add(surface);

            var world = new World();
            world.EnvironmentSettings.ColorPipeline.Mode = mode;
            world.EnvironmentSettings.ColorPipeline.SsaoEnabled = ssao;
            world.EnvironmentSettings.MarkDirty();

            CameraComponent camera;
            if (perspective)
            {
                var perspectiveCamera = new PerspectiveCameraComponent();
                perspectiveCamera.SetPositionAndTarget(new Vector3(0.0f, 0.0f, -5.0f), Vector3.Zero);
                perspectiveCamera.OnScreenResized(width, height);
                camera = perspectiveCamera;
            }
            else
            {
                var orthographic = new Camera2dComponent();
                orthographic.OnScreenResized(width, height);
                camera = orthographic;
            }

            camera.FarPlane = 1000.0f;
            camera.NearPlane = 1.0f;

            var view = new RenderView(world, camera, surface);
            if (pipeline != null)
            {
                view.Pipeline = pipeline;
            }

            return view;
        }

        public void Dispose()
        {
            foreach (var surface in _surfaces)
            {
                surface.Dispose();
            }

            Pipeline.Dispose();
            _spriteBatch.Dispose();
            RenderTargetPool.Shared = _previousShared;
            Pool.Dispose();
        }
    }
}
