using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Reflection;
using Xunit;

namespace CasaEngine.Tests.Rendering;

// The particle effects of a view, each sorted as one object (ADR-0590).
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    // Without green: a packet without a texture is drawn with a white and magenta placeholder.
    private static readonly Color SmokeColor = new(250, 0, 120);
    private static readonly Color SparkColor = new(30, 0, 250);

    // ---- Effects among themselves ----

    [GpuFact]
    public void TheNearerSystem_IsDrawnOverTheOther_WhateverTheQueuesAndLayersOfTheirEmitters()
    {
        Run(rig =>
        {
            foreach ((int queue, int layer) in new[] { (3000, 0), (3100, 0), (3000, 5) })
            {
                Submit(rig, 0, Quad(SparkColor, 1f));
                Submit(rig, 0, Quad(SmokeColor, -1f, queue, layer));
                AssertNear(SparkColor, rig.Center(rig.Render()), $"far system of queue {queue}, layer {layer}");
            }
        });
    }

    [GpuFact]
    public void InsideASystem_TheQueueAndTheLayerStillComeBeforeTheDistance()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SparkColor, -1f, queue: 3100), Quad(SmokeColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "queue");

            Submit(rig, 0, Quad(SparkColor, -1f, layer: 1), Quad(SmokeColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "layer");

            Submit(rig, 0, Quad(SparkColor, 1f), Quad(SmokeColor, -1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "distance");
        });
    }

    // The centres are at z = -1 and z = 1, and the nearest quad of all belongs to the farther system.
    [GpuFact]
    public void TwoSystemsThatCross_AreNotInterleaved()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SmokeColor, 4f), Quad(SmokeColor, -6f));
            Submit(rig, 0, Quad(SparkColor, 0f), Quad(SparkColor, 2f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "the nearer system is drawn whole after the other");
        });
    }

    [GpuFact]
    public void TheDrawOrder_ComesBeforeTheDistance()
    {
        Run(rig =>
        {
            Submit(rig, 1, Quad(SmokeColor, -1f));
            Submit(rig, 0, Quad(SparkColor, 1f));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "draw order 1 behind");

            Submit(rig, 0, Quad(SmokeColor, -1f));
            Submit(rig, -1, Quad(SparkColor, 1f));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "draw order -1 in front");
        });
    }

    [GpuFact]
    public void APublicCall_IsOneObject()
    {
        Run(rig =>
        {
            // One call: the queue orders its packets. One call each: the nearer is over the other.
            rig.Scene.Particles.Submit([Quad(SmokeColor, -1f, queue: 3100), Quad(SparkColor, 1f)]);
            AssertNear(SmokeColor, rig.Center(rig.Render()), "one call");

            rig.Scene.Particles.Submit(Quad(SmokeColor, -1f, queue: 3100));
            rig.Scene.Particles.Submit(Quad(SparkColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "two calls");
        });
    }

    [GpuFact]
    public void AnEffectWithACentreThatIsNotFinite_IsDrawnFirst_AndTheOthersKeepTheirOrder()
    {
        Run(rig =>
        {
            ParticleRenderPacket lost = Quad(SmokeColor, 3f);
            lost.Position.X = float.NaN;
            Submit(rig, 0, Quad(SmokeColor, 3f), lost);
            Submit(rig, 0, Quad(SparkColor, -1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "the quads that have a place are under the others");
        });
    }

    [GpuFact]
    public void AGroupOpenedTwice_IsRefused_AndAnEmptyOneDrawsNothing()
    {
        Run(rig =>
        {
            ParticleRendererComponent particles = rig.Scene.Particles;
            Submit(rig, 0);
            using (particles.OpenGroup(0))
            {
                Assert.Throws<InvalidOperationException>(() =>
                {
                    using var second = particles.OpenGroup(0);
                });
            }

            AssertNear(Background, rig.Center(rig.Render()), "nothing");
        });
    }

    // The effects waiting to be drawn are set aside while an off-screen image is taken (ADR-0568), with the objects they make.
    [GpuFact]
    public void TheEffectsSetAside_KeepTheirOrder()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SparkColor, 1f));
            Submit(rig, 0, Quad(SmokeColor, -1f, queue: 3100));
            IIsolatedSubmissions isolated = rig.Scene.Particles;
            isolated.BeginIsolatedSubmissions();
            Submit(rig, 5, Quad(FilmColor, 0f));
            AssertNear(FilmColor, rig.Center(rig.Render()), "the image");
            isolated.EndIsolatedSubmissions();
            AssertNear(SparkColor, rig.Center(rig.Render()), "the view");
        });
    }

    // ---- Effects among the meshes and the sprites ----

    [GpuFact]
    public void ASystem_AndATranslucentSprite_AreDrawnFromTheFarthest()
    {
        Run(rig =>
        {
            // At the same depth the effect is last.
            foreach (float z in new[] { Behind, 0f, InFront })
            {
                Glass(rig, 0f);
                Submit(rig, 0, Quad(SmokeColor, z));
                AssertNear(z < 0f ? Glass(SmokeColor) : SmokeColor, rig.Center(rig.Render()), $"system at z = {z}");
            }
        });
    }

    [GpuTheory]
    [InlineData(Mesh.StaticAlpha)]
    [InlineData(Mesh.StaticAdditive)]
    [InlineData(Mesh.SkinnedAlpha)]
    [InlineData(Mesh.SkinnedAdditive)]
    public void ASystem_AndATranslucentMesh_AreDrawnFromTheFarthest(Mesh kind)
    {
        Run(rig =>
        {
            foreach (float z in new[] { Behind, 0f, InFront })
            {
                rig.Mesh(kind, 0f);
                Submit(rig, 0, Quad(SmokeColor, z));
                AssertNear(z < 0f ? Over(kind, SmokeColor) : SmokeColor, rig.Center(rig.Render()), $"system at z = {z}");
            }
        });
    }

    // The centre decides for the whole system, the particles nearer than the mesh included.
    [GpuFact]
    public void ASystemOnBothSidesOfAMesh_IsCoveredWhole_WhenItsCentreIsBehind()
    {
        Run(rig =>
        {
            rig.Mesh(Mesh.StaticAlpha, 0f);
            Submit(rig, 0, Quad(SparkColor, -4f), Quad(SmokeColor, 2f));
            AssertNear(Over(Mesh.StaticAlpha, SmokeColor), rig.Center(rig.Render()), "centre behind");

            rig.Mesh(Mesh.StaticAlpha, 0f);
            Submit(rig, 0, Quad(SparkColor, -2f), Quad(SmokeColor, 4f));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "centre in front");
        });
    }

    [GpuFact]
    public void TheDrawOrderOfASystem_ComesBeforeTheDistance_AmongMeshesAndSprites()
    {
        Run(rig =>
        {
            rig.Mesh(Mesh.StaticAlpha, 0f);
            Submit(rig, 1, Quad(SmokeColor, Behind));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "1, behind the mesh");

            rig.Mesh(Mesh.StaticAlpha, 0f);
            Submit(rig, -1, Quad(SmokeColor, InFront));
            AssertNear(Over(Mesh.StaticAlpha, SmokeColor), rig.Center(rig.Render()), "-1, in front of the mesh");

            foreach (int drawOrder in new[] { 1, 2, 3 })
            {
                Glass(rig, 0f, drawOrder: 2);
                Submit(rig, drawOrder, Quad(SmokeColor, Behind));
                AssertNear(drawOrder <= 2 ? Glass(SmokeColor) : SmokeColor, rig.Center(rig.Render()), $"{drawOrder}, behind a sprite of draw order 2");
            }
        });
    }

    // An aura around an animated translucent model: the centre of the model comes and goes, the draw order holds the aura over it.
    [GpuFact]
    public void AnAuraOfDrawOrderOne_StaysOverAnAnimatedTranslucentModel_AtEachImage()
    {
        Run(rig =>
        {
            int covered = 0;
            for (int image = 0; image < 12; image++)
            {
                float z = 0.5f * MathF.Sin(image * 1.7f);
                foreach (int drawOrder in new[] { 0, 1 })
                {
                    rig.Mesh(Mesh.SkinnedAlpha, z);
                    Submit(rig, drawOrder, Quad(SmokeColor, -0.2f), Quad(SmokeColor, 0.2f));
                    Color aura = rig.Center(rig.Render());
                    if (drawOrder == 1)
                    {
                        AssertNear(SmokeColor, aura, $"image {image}");
                    }
                    else if (aura != SmokeColor)
                    {
                        covered++;
                    }
                }
            }

            Assert.InRange(covered, 1, 11);
        });
    }

    // The three kinds alternate: each object is drawn once, and the effects that follow each other take one call.
    [GpuFact]
    public void SystemsMeshesAndSprites_ThatAlternate_AreAllDrawnOnce_InTheOrderOfTheirDepths()
    {
        Run(rig =>
        {
            Color expected = Background;
            for (int i = 0; i < 15; i++)
            {
                float z = -7f + i;
                switch (i % 5)
                {
                    case 0:
                        Glass(rig, z);
                        expected = Glass(expected);
                        break;
                    case 1 or 2:
                        Submit(rig, 0, Veil(z));
                        expected = OverVeil(expected);
                        break;
                    default:
                        Mesh kind = i % 5 == 3 ? Mesh.StaticAlpha : Mesh.SkinnedAlpha;
                        rig.Mesh(kind, z);
                        expected = Over(kind, expected);
                        break;
                }
            }

            long before = rig.Scene.Device.Metrics.DrawCount;
            AssertNear(expected, rig.Center(rig.Render()), "fifteen layers");
            Assert.Equal(12, rig.Scene.Device.Metrics.DrawCount - before);
            Assert.Empty(rig.Scene.Harness.Queue);
        });
    }

    [GpuFact]
    public void AMeshOfTheOverlayQueue_IsDrawnAfterEveryEffect()
    {
        Run(rig =>
        {
            rig.OverlayMesh(Behind);
            Submit(rig, 3, Quad(SmokeColor, -4f));
            AssertNear(Over(Mesh.StaticAlpha, SmokeColor), rig.Center(rig.Render()), "overlay mesh");
        });
    }

    // A film and a veil cover what is drawn before them: an effect that is last of all is drawn after them, at its former place.
    [GpuFact]
    public void ASystem_IsDrawnAfterAFilmAndAVeil_WhenNoTranslucentObjectIsNearer()
    {
        Run(rig =>
        {
            foreach (bool keyed in new[] { false, true })
            {
                foreach (bool mesh in new[] { false, true })
                {
                    rig.WithoutDepth(rig.Solid(FilmColor), 0f, keyed ? Key(RenderPass2D.Foreground) : null);
                    if (mesh)
                    {
                        rig.Mesh(Mesh.StaticAlpha, Behind);
                    }

                    Submit(rig, 0, Quad(SmokeColor, 1f));
                    AssertNear(SmokeColor, rig.Center(rig.Render()), $"keyed: {keyed}, mesh behind: {mesh}");
                }
            }

            // The limit of ADR-0590: a translucent object nearer than the effect takes the effect before the film.
            rig.WithoutDepth(rig.Solid(FilmColor), 0f, null);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            Submit(rig, 0, Quad(SmokeColor, 1f));
            AssertNear(FilmColor, rig.Center(rig.Render()), "mesh in front: the limit");
        });
    }

    [GpuFact]
    public void ASystemWithACentreThatIsNotFinite_LeavesTheMeshesAndTheSpritesInTheirOrder()
    {
        Run(rig =>
        {
            ParticleRenderPacket lost = Quad(SmokeColor, 5f);
            lost.Position.Z = float.NaN;
            Submit(rig, 0, Quad(SmokeColor, 5f), lost);
            Glass(rig, 1f);
            rig.Mesh(Mesh.StaticAlpha, 2f);
            Glass(rig, 3f);
            AssertNear(Glass(Over(Mesh.StaticAlpha, Glass(SmokeColor))), rig.Center(rig.Render()), "the system is under the three");
        });
    }

    // The opaque objects still hide the effect behind them, and are seen behind it.
    [GpuFact]
    public void AnOpaqueSprite_HidesTheSystemBehindIt_AndIsCoveredByTheOneInFront()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(SpriteColor));
            Submit(rig, 0, Quad(SmokeColor, Behind));
            Glass(rig, 3f);
            AssertNear(Glass(SpriteColor), rig.Center(rig.Render()), "behind");

            rig.Sprite(rig.Solid(SpriteColor));
            Submit(rig, 0, Quad(SmokeColor, InFront));
            Glass(rig, 3f);
            AssertNear(Glass(SmokeColor), rig.Center(rig.Render()), "in front");
        });
    }

    [GpuFact]
    public void HidingTheMeshes_KeepsTheEffectsInOrder_AndHidingTheParticlesKeepsTheRest()
    {
        Run(rig =>
        {
            Fill();
            AssertNear(Glass(SmokeColor), rig.Center(rig.Render(() => HideMeshes(rig))), "without the meshes");

            Fill();
            Color[] pixels = rig.Render(() => Flush(rig, new RenderDebugState { HideParticles = true }));
            AssertNear(Over(Mesh.StaticAlpha, Glass(Background)), rig.Center(pixels), "without the particles");

            AssertNear(Background, rig.Center(rig.Render()), "nothing is left for the next view");

            void Fill()
            {
                Submit(rig, 0, Quad(SmokeColor, Behind));
                Glass(rig, 0f);
                rig.Mesh(Mesh.StaticAlpha, InFront);
            }
        });
    }

    // Without a mesh or a sprite renderer before the particles, the effects keep their place and their own order.
    [GpuFact]
    public void AViewWithoutASharedPass_DrawsTheEffectsAtTheirPlace_InTheirOrder()
    {
        Run(rig =>
        {
            foreach (IViewFlushableRenderer[] renderers in new IViewFlushableRenderer[][]
            {
                [rig.Scene.Particles],
                [rig.Scene.Sprites, rig.Scene.Particles],
                [rig.Scene.Static, rig.Scene.Particles],
                [rig.Scene.Particles, rig.Scene.Static, rig.Scene.Sprites],
            })
            {
                rig.Renderers = renderers;
                Submit(rig, 0, Quad(SparkColor, 1f));
                Submit(rig, 0, Quad(SmokeColor, -1f, queue: 3100));
                AssertNear(SparkColor, rig.Center(rig.Render()), string.Join(", ", renderers.Select(renderer => renderer.GetType().Name)));
            }
        });
    }

    [GpuFact]
    public void AViewInTwoResolutions_SortsTheEffectsWithTheRest()
    {
        Run(rig =>
        {
            const int size = CaptureTestScene.Size;
            GraphicsDevice device = rig.Scene.Device;
            using var native = new RenderTargetSurface(device, size, size, depthFormat: DepthFormat.Depth24Stencil8);
            using var presenter = new VirtualResolutionPresenter(native, VirtualResolutionMode.LayeredIntegerFit, size / 2, size / 2, size, size,
                new LayeredViewTargets(device, size / 2, size / 2));
            var pipeline = new LayeredViewPipeline
            {
                CompositeEffect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(LayeredViewPipeline.CompositeContentName),
            };
            var view = new RenderView(rig.Scene.World, CreateCamera(), native) { Presenter = presenter, Pipeline = pipeline, ClearColor = Background };

            foreach (float z in new[] { Behind, 1f, InFront + 1f })
            {
                rig.Sprite(rig.Solid(SpriteColor), z: -4f);
                Submit(rig, 0, Quad(SmokeColor, z));
                Glass(rig, 0f);
                rig.Mesh(Mesh.StaticAlpha, InFront);
                Color expected = z < 0f ? Over(Mesh.StaticAlpha, Glass(SmokeColor)) : z < InFront ? Over(Mesh.StaticAlpha, SmokeColor) : SmokeColor;
                native.Apply(device);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Background, 1f, 0);
                RenderFrame frame = RenderFrameFactory.From(view.Camera, native.ViewportRect);
                pipeline.RenderView(device, view, in frame, rig.Renderers);
                AssertNear(expected, rig.Center(rig.Scene.Read(native.RenderTarget)), $"system at z = {z}");
            }
        });
    }

    [GpuFact]
    public void ALinearHdrView_SortsTheEffectsWithTheRest()
    {
        Run(rig =>
        {
            GraphicsDevice device = rig.Scene.Device;
            RenderTargetPool previous = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            try
            {
                using var batch = new SpriteBatch(device);
                using var surface = new RenderTargetSurface(device, CaptureTestScene.Size, CaptureTestScene.Size, depthFormat: DepthFormat.Depth24Stencil8);
                using var pipeline = new RenderPipeline(device, rig.Renderers, batch);
                pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                var environment = new WorldEnvironmentSettings();
                environment.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
                var view = new RenderView(rig.Scene.World, CreateCamera(), surface) { EnvironmentOverride = environment };

                Color smoke = Draw(false, null);
                foreach (bool mesh in new[] { false, true })
                {
                    AssertNear(smoke, Draw(mesh, InFront), $"system in front, mesh: {mesh}");
                    Color behind = Draw(mesh, Behind);
                    Assert.True(behind.R < smoke.R - 20, $"mesh: {mesh}, alone {smoke}, behind {behind}");
                }

                Color Draw(bool mesh, float? z)
                {
                    pipeline.BeforeViewRender = _ =>
                    {
                        Submit(rig, 0, Quad(SmokeColor, z ?? 0f));
                        if (z == null)
                        {
                            return;
                        }

                        if (mesh)
                        {
                            rig.Mesh(Mesh.StaticAlpha, 0f);
                        }
                        else
                        {
                            Glass(rig, 0f);
                        }
                    };
                    pipeline.Render([view]);
                    return rig.Center(rig.Scene.Read(surface.RenderTarget));
                }
            }
            finally
            {
                RenderTargetPool.Shared = previous;
            }
        });
    }

    // The image of an effect sorts its own particles, and leaves those of the view for the view.
    [GpuFact]
    public void AnImageTakenByAnEffect_SortsTheEffectsItShows_AndLeavesThoseOfTheView()
    {
        Run(rig =>
        {
            const int size = CaptureTestScene.Size;
            using var batch = new SpriteBatch(rig.Scene.Device);
            var pass = new SceneCapturePass(rig.Scene.Device, rig.Renderers, batch, rig.Solid(Color.White));
            var submitter = new SubmittingComponent
            {
                OnDraw = () =>
                {
                    Glass(rig, 0f);
                    Submit(rig, 0, Quad(SmokeColor, Behind));
                    rig.Mesh(Mesh.StaticAlpha, InFront);
                },
            };
            var entity = new Entity { Name = "Set", RootComponent = submitter };
            rig.Scene.Harness.AddToWorld(entity);
            var camera = new SceneCaptureCamera(new Vector3(0f, 0f, 10f), Quaternion.Identity, size, size, 0.1f, 50f);
            var description = new SceneCaptureDescription("Capture", rig.Scene.World, [entity], in camera, size, size, Background);
            using var target = new RenderTarget2D(rig.Scene.Device, size, size, false, SurfaceFormat.Color, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            Assert.True(description.Camera.TryCreateShot(default, out SceneCaptureShot shot));

            Submit(rig, 0, Quad(SparkColor, 1f));
            Submit(rig, 0, Quad(SmokeColor, 0f, queue: 3100));
            pass.Render(description, in shot, EnvironmentResolver.Resolve(rig.View), target, linear: false, null);

            AssertNear(Over(Mesh.StaticAlpha, Glass(SmokeColor)), rig.Center(rig.Scene.Read(target)), "image of the effect");
            AssertNear(SparkColor, rig.Center(rig.Render()), "the view");
        });
    }

    // A failed view leaves nothing to the next one.
    [GpuFact]
    public void AViewThatFails_LeavesNoEffectToTheNextOne()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SmokeColor, 0f));
            rig.Renderers = [rig.Scene.Static, rig.Scene.Sprites, new FailingRenderer(), rig.Scene.Particles];
            Assert.Throws<InvalidOperationException>(() => rig.Render());
            rig.Renderers = [rig.Scene.Static, rig.Scene.Sprites, rig.Scene.Particles];
            AssertNear(Background, rig.Center(rig.Render()), "the next view");
        });
    }

    // The worst case of the merge: each system between two meshes. One call for each object, and no more allocation than the
    // meshes alone.
    [GpuFact]
    public void HundredSystemsAlternatingWithMeshes_AllocateNoMoreThanTheMeshesAlone()
    {
        Run(rig =>
        {
            (long meshDraws, long meshBytes) = Measure(systems: false);
            (long draws, long bytes) = Measure(systems: true);
            Assert.Equal(100, meshDraws);
            Assert.Equal(200, draws);
            Assert.True(bytes <= meshBytes, $"{bytes} bytes with the systems, {meshBytes} without.");

            (long Draws, long Bytes) Measure(bool systems)
            {
                for (int i = 0; i < 3; i++)
                {
                    Fill(systems);
                    rig.Render();
                }

                Fill(systems);
                rig.Scene.BindTarget(Background);
                RenderFrame frame = CaptureTestScene.Frame();
                long draws = rig.Scene.Device.Metrics.DrawCount;
                long bytes = AllocationWindow.Start();
                DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, rig.Renderers);
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                return (rig.Scene.Device.Metrics.DrawCount - draws, bytes);
            }

            void Fill(bool systems)
            {
                for (int i = 0; i < 100; i++)
                {
                    float z = -4f + i * 0.02f;
                    if (systems)
                    {
                        Submit(rig, 0, Quad(SmokeColor, z), Quad(SmokeColor, z));
                    }

                    rig.Mesh(Mesh.StaticAlpha, z + 0.01f);
                }
            }
        });
    }

    private static void Glass(Rig rig, float z, int drawOrder = 0)
        => rig.Sprite(rig.Solid(GlassColor), z: z, blendMode: SpriteBlendMode.AlphaBlend, translucent: true, drawOrder: drawOrder);

    private static void HideMeshes(Rig rig) => Flush(rig, new RenderDebugState { HideTransparent = true });

    private static void Flush(Rig rig, RenderDebugState debugState)
    {
        RenderFrame frame = CaptureTestScene.Frame() with { DebugState = debugState };
        DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, rig.Renderers);
    }

    /// <summary>A particle that adds some red to what is below it.</summary>
    private static ParticleRenderPacket Veil(float z)
    {
        ParticleRenderPacket packet = Quad(new Color(40, 0, 0), z);
        packet.BlendMode = ParticleBlendMode.Additive;
        return packet;
    }

    private static Color OverVeil(Color below) => new(Math.Min(255, below.R + 40), below.G, below.B);

    private sealed class FailingRenderer : IViewFlushableRenderer
    {
        public void Flush(in RenderFrame frame, RenderStats stats = null) => throw new InvalidOperationException("Failing renderer.");
    }

    private static void Submit(Rig rig, int drawOrder, params ParticleRenderPacket[] packets)
    {
        using (rig.Scene.Particles.OpenGroup(drawOrder))
        {
            foreach (ParticleRenderPacket packet in packets)
            {
                rig.Scene.Particles.Submit(in packet);
            }
        }
    }

    /// <summary>An opaque-looking particle of 6 units centred on the view, that tests depth and writes none.</summary>
    private static ParticleRenderPacket Quad(Color color, float z, int queue = 3000, int layer = 0)
    {
        var position = new Vector3(0f, 0f, z);
        return new ParticleRenderPacket
        {
            Position = position,
            Size = new Vector2(6f),
            Color = color,
            Alpha = 1f,
            BlendMode = ParticleBlendMode.Alpha,
            SortMode = ParticleSortMode.Distance,
            FlipbookColumns = 1,
            FlipbookRows = 1,
            DepthTest = true,
            RenderQueue = queue,
            Layer = layer,
            DistanceToCameraSquared = Vector3.DistanceSquared(position, new Vector3(0f, 0f, 10f)),
        };
    }
}
