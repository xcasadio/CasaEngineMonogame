using System.Reflection;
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
using Xunit;

namespace CasaEngine.Tests.Rendering;

// What stands around the cut of ADR-0570: entries without depth, the known limits, the other renderers and the other views.
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    private static readonly Color FilmColor = new(230, 210, 30);
    private static readonly Color ProbeColor = new(240, 120, 0);

    [GpuFact]
    public void AtTheSameDepth_TheMeshIsDrawnOverTheOpaqueSprite()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, 0f);
            AssertNear(Over(Mesh.StaticAlpha, SpriteColor), rig.Center(rig.Render()), "same depth");
        });
    }

    // ---- Entries that ignore depth ----

    [GpuFact]
    public void AVeil_CoversTheMeshes_AndLeavesTheSpriteSortedAfterItVisible()
    {
        Run(rig =>
        {
            Texture2D black = rig.Solid(Color.Black);
            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.WithoutDepth(black, 0f, Key(RenderPass2D.ScreenEffects));
            AssertNear(Color.Black, rig.Center(rig.Render()), "veil alone");

            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.WithoutDepth(black, 0f, Key(RenderPass2D.Effects));
            rig.Sprite(rig.HalfCut(FilmColor), z: 4f, key: Key(RenderPass2D.ScreenEffects));
            Color[] pixels = rig.Render();
            AssertNear(Color.Black, CaptureTestScene.At(pixels, -2f, 0f), "veil through the hole of the sprite above it");
            AssertNear(FilmColor, CaptureTestScene.At(pixels, 2f, 0f), "sprite above the veil");
        });
    }

    [GpuFact]
    public void AFilmSortedAfterTheOpaqueSprites_CoversTheMeshes_AndLeavesTheOrderRightBesideIt()
    {
        Run(rig =>
        {
            // The film stands on the left half of the view only; a smaller z is sorted later.
            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.WithoutDepth(rig.Solid(FilmColor), -4f, key: null, x: -6f);
            Color[] pixels = rig.Render();
            AssertNear(FilmColor, CaptureTestScene.At(pixels, -2f, 0f), "film over the mesh");
            AssertNear(Over(Mesh.StaticAlpha, SpriteColor), CaptureTestScene.At(pixels, 2f, 0f), "mesh over the sprite, beside the film");
        });
    }

    // Going past the film would let the meshes cover it: the sprites sorted after it keep the order they had.
    [GpuFact]
    public void AFilmSortedFirst_KeepsTheSpritesAfterIt_AndStillCoversTheMeshes()
    {
        Run(rig =>
        {
            rig.WithoutDepth(rig.Solid(FilmColor), 6f, key: null, x: -6f);
            rig.Sprite(rig.HalfCut(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);
            Color[] pixels = rig.Render();
            AssertNear(FilmColor, CaptureTestScene.At(pixels, -2f, 0f), "film over the mesh, through the hole");
            AssertNear(SpriteColor, CaptureTestScene.At(pixels, 2f, 0f), "sprite over the mesh: the limit");
        });
    }

    // ---- Blended sprites drawn before the cut ----

    [GpuFact]
    public void ABlendedSpriteWithoutTheFlag_HidesTheMeshBehindIt_OnlyWhenAnOpaqueSpriteFollowsIt()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Glass(Over(Mesh.StaticAlpha, Background)), rig.Center(rig.Render()), "blended sprite last");

            // The blended sprite writes its depth before the mesh is drawn.
            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.Sprite(rig.Solid(SpriteColor), z: Behind);
            AssertNear(Glass(Background), rig.Center(rig.Render()), "blended sprite before an opaque one");
        });
    }

    // The same scene with a sprite component: its blend mode is enough to make it translucent.
    [GpuFact]
    public void ABlendedSpriteComponent_DoesNotHideTheMeshBehindIt_WhenAnOpaqueSpriteFollowsIt()
    {
        Run(rig =>
        {
            rig.Component(rig.Solid(GlassColor), 4f, SpriteBlendMode.AlphaBlend, translucent: false, keyed: false);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.Sprite(rig.Solid(SpriteColor), z: Behind);
            AssertNear(Glass(Over(Mesh.StaticAlpha, SpriteColor)), rig.Center(rig.Render()), "blended component before an opaque sprite");
        });
    }

    [GpuFact]
    public void ABlendedSpriteComponent_IsDrawnOverAFilm_BehindItOrNearerThanIt()
    {
        Run(rig =>
        {
            foreach (float z in new[] { Behind, 6f })
            {
                rig.Component(rig.Solid(GlassColor), 4f, SpriteBlendMode.AlphaBlend, translucent: false, keyed: false);
                rig.WithoutDepth(rig.Solid(FilmColor), z, key: null);
                AssertNear(Glass(FilmColor), rig.Center(rig.Render()), $"film at z = {z}");
            }
        });
    }

    // The particles are sorted with the blended sprites (ADR-0590). The lines come after them, and a blended sprite writes no depth
    // to hide them (a limit of ADR-0571).
    [GpuFact]
    public void BehindABlendedSpriteComponent_AParticleIsCovered_AndALineIsDrawnOverIt()
    {
        Run(rig =>
        {
            foreach (SpriteBlendMode blendMode in new[] { SpriteBlendMode.Opaque, SpriteBlendMode.AlphaBlend })
            {
                bool blended = blendMode != SpriteBlendMode.Opaque;
                Color sprite = blended ? Glass(Background) : GlassColor;
                rig.Component(rig.Solid(GlassColor), 4f, blendMode, translucent: false, keyed: false);
                var packet = new ParticleRenderPacket
                {
                    Position = new Vector3(1f, 1f, InFront), Size = new Vector2(3f), Color = SmokeColor, BlendMode = ParticleBlendMode.Alpha,
                    FlipbookColumns = 1, FlipbookRows = 1, DepthTest = true, Alpha = 1f,
                };
                rig.Scene.Particles.Submit(in packet);
                rig.Scene.Lines.AddLine(new Vector3(-5f, -4.5f, InFront), new Vector3(5f, -4.5f, InFront), Color.Lime);
                Color[] pixels = rig.Render();
                Color particle = rig.Center(pixels);
                Color line = CaptureTestScene.At(pixels, 1f, -5f);
                AssertNear(blended ? Glass(SmokeColor) : GlassColor, particle, $"{blendMode}: particle");
                Assert.True(blended == (line.G > sprite.G + 30), $"{blendMode}: line {line}, sprite {sprite}");
            }
        });
    }

    [GpuFact]
    public void ASpriteWithASortKey_WritesDepth_UnlessItHasTheFlag()
    {
        Run(rig =>
        {
            foreach (bool translucent in new[] { false, true })
            {
                // A sprite of a larger key, behind the first one, is drawn after it.
                rig.Component(rig.Solid(GlassColor), 4f, SpriteBlendMode.AlphaBlend, translucent, keyed: true);
                rig.Sprite(rig.Solid(SpriteColor), z: 1f, key: Key(RenderPass2D.Foreground));
                AssertNear(translucent ? SpriteColor : Glass(Background), rig.Center(rig.Render()), $"translucent: {translucent}");
            }
        });
    }

    // With the flag, a keyed sprite drawn before an opaque one no longer hides the mesh behind it.
    [GpuFact]
    public void AKeyedSpriteWithTheFlag_DoesNotHideTheMeshBehindIt()
    {
        Run(rig =>
        {
            foreach (bool translucent in new[] { false, true })
            {
                rig.Component(rig.Solid(GlassColor), 4f, SpriteBlendMode.AlphaBlend, translucent, keyed: true);
                rig.Mesh(Mesh.StaticAlpha, InFront);
                rig.Sprite(rig.HalfCut(SpriteColor), z: Behind, key: Key(RenderPass2D.Foreground));
                Color expected = translucent ? Over(Mesh.StaticAlpha, Glass(Background)) : Glass(Background);
                AssertNear(expected, CaptureTestScene.At(rig.Render(), -2f, 0f), $"translucent: {translucent}");
            }
        });
    }

    [GpuFact]
    public void ATranslucentSpriteSortedBeforeAKeyedOpaqueOne_IsCoveredByTheMeshBehindIt()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.Sprite(rig.HalfCut(SpriteColor), z: Behind, key: Key(RenderPass2D.Foreground));
            AssertNear(Over(Mesh.StaticAlpha, Glass(Background)), CaptureTestScene.At(rig.Render(), -2f, 0f), "mesh over the glass: the limit");
        });
    }

    // ---- The other renderers ----

    [GpuFact]
    public void ARendererAddedToTheView_KeepsItsPlace_BeforeOrAfterTheSprites()
    {
        Run(rig =>
        {
            var probe = new ProbeRenderer(rig);
            CaptureTestScene scene = rig.Scene;

            rig.Renderers = [scene.Static, scene.Skinned, probe, scene.Sprites];
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Over(Mesh.StaticAlpha, ProbeColor), rig.Center(rig.Render()), "before the sprites: the mesh is over it");

            rig.Renderers = [scene.Static, scene.Skinned, scene.Sprites, probe];
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(ProbeColor, rig.Center(rig.Render()), "after the sprites");

            // Without sprites after them, the meshes are drawn right after the last mesh renderer.
            rig.Renderers = [scene.Static, scene.Skinned, probe];
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(ProbeColor, rig.Center(rig.Render()), "no sprite renderer");

            rig.Renderers = [scene.Sprites, scene.Static, scene.Skinned, probe];
            rig.Sprite(rig.Solid(SpriteColor), z: 1f);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            probe.Enabled = false;
            AssertNear(Over(Mesh.StaticAlpha, SpriteColor), rig.Center(rig.Render()), "sprites before the meshes");
        });
    }

    // ---- The other views ----

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALinearHdrView_WithSsaoAndBloom_ShowsTheMeshInFrontOfTheSprite(bool translucent)
    {
        Run(rig =>
        {
            GraphicsDevice device = rig.Scene.Device;
            var content = GpuDeviceHost.Instance.Game.Content;
            RenderTargetPool previous = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            try
            {
                using var batch = new SpriteBatch(device);
                using var surface = new RenderTargetSurface(device, CaptureTestScene.Size, CaptureTestScene.Size, depthFormat: DepthFormat.Depth24Stencil8);
                using var pipeline = new RenderPipeline(device, rig.Renderers, batch);
                pipeline.SetTonemapEffect(content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                pipeline.SetSsaoEffect(content.Load<Effect>(BuiltInShaderCatalog.SsaoContentName));
                var environment = new WorldEnvironmentSettings();
                environment.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
                environment.ColorPipeline.SsaoEnabled = true;
                environment.ColorPipeline.BloomEnabled = true;
                var view = new RenderView(rig.Scene.World, CreateCamera(), surface) { EnvironmentOverride = environment };

                Color sprite = Draw(null);
                Color behind = Draw(Behind);
                Color front = Draw(InFront);

                if (translucent)
                {
                    // The mesh has less red than what is behind it, and is bluer than the sprite: the nearer of the two weighs more.
                    Assert.True(behind.R < sprite.R - 10 && front.B > behind.B + 10, $"Alone {sprite}, mesh behind {behind}, mesh in front {front}.");
                    return;
                }

                AssertNear(sprite, behind, "mesh behind the sprite");
                Assert.True(front.B > sprite.B + 30 && front.G > sprite.G + 30, $"The mesh in front is not seen: {front}, sprite alone {sprite}.");

                Color Draw(float? meshZ)
                {
                    pipeline.BeforeViewRender = _ =>
                    {
                        rig.Sprite(rig.Solid(translucent ? GlassColor : SpriteColor), blendMode: translucent ? SpriteBlendMode.AlphaBlend : SpriteBlendMode.Opaque, translucent: translucent);
                        if (meshZ is { } z)
                        {
                            rig.Mesh(Mesh.StaticAlpha, z);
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

    // That view already draws its opaque sprites before the 3D (ADR-0333): only the translucent ones are sorted with the meshes.
    [GpuFact]
    public void AViewInTwoResolutions_FollowsTheSameOrder()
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

            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Over(Mesh.StaticAlpha, SpriteColor), Draw(), "mesh in front of the opaque sprite");

            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, Behind);
            AssertNear(SpriteColor, Draw(), "mesh behind the opaque sprite");

            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Glass(Over(Mesh.StaticAlpha, Background)), Draw(), "glass over the mesh");

            rig.Sprite(rig.Solid(SpriteColor));
            rig.Sprite(rig.Solid(GlassColor), z: 1f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Over(Mesh.StaticAlpha, Glass(SpriteColor)), Draw(), "mesh over the glass, over the opaque sprite");

            // The opaque sprite is in the other resolution: it no longer separates the glass from the mesh.
            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            rig.Sprite(rig.Solid(SpriteColor), z: Behind, key: Key(RenderPass2D.Foreground));
            AssertNear(Glass(Over(Mesh.StaticAlpha, SpriteColor)), Draw(), "an opaque sprite of a larger key");

            Color Draw()
            {
                native.Apply(device);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Background, 1f, 0);
                RenderFrame frame = RenderFrameFactory.From(view.Camera, native.ViewportRect);
                pipeline.RenderView(device, view, in frame, rig.Renderers);
                return rig.Center(rig.Scene.Read(native.RenderTarget));
            }
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEditorView_DrawsItsGroundGridBeforeTheSprites_AndFollowsTheSameOrder(bool translucent)
    {
        Run(rig =>
        {
            int pendingSprites = -1;
            int pendingMeshes = -1;
            var pipeline = new OverlayViewPipeline
            {
                RenderGroundGridAction = (_, view, _) =>
                {
                    pendingSprites = rig.Scene.Harness.Queue.Count;
                    pendingMeshes = view.TransparentQueue.Count;
                },
            };
            rig.Sprite(rig.Solid(translucent ? GlassColor : SpriteColor), blendMode: translucent ? SpriteBlendMode.AlphaBlend : SpriteBlendMode.Opaque, translucent: translucent);
            rig.Mesh(Mesh.StaticAlpha, InFront);

            Color[] pixels = rig.Render(() =>
            {
                RenderFrame frame = CaptureTestScene.Frame();
                pipeline.RenderView(rig.Scene.Device, rig.View, in frame, rig.Renderers);
            });

            AssertNear(Over(Mesh.StaticAlpha, translucent ? Glass(Background) : SpriteColor), rig.Center(pixels), "mesh in front of the sprite");
            Assert.Equal(1, pendingSprites);
            Assert.Equal(1, pendingMeshes);
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnImageTakenByAnEffect_ShowsTheMeshInFrontOfTheSprite(bool translucent)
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
                    rig.Sprite(rig.Solid(translucent ? GlassColor : SpriteColor), blendMode: translucent ? SpriteBlendMode.AlphaBlend : SpriteBlendMode.Opaque, translucent: translucent);
                    rig.Mesh(Mesh.StaticAlpha, InFront);
                },
            };
            var entity = new Entity { Name = "Set", RootComponent = submitter };
            rig.Scene.Harness.AddToWorld(entity);
            var camera = new SceneCaptureCamera(new Vector3(0f, 0f, 10f), Quaternion.Identity, size, size, 0.1f, 50f);
            var description = new SceneCaptureDescription("Capture", rig.Scene.World, [entity], in camera, size, size, Background);
            using var target = new RenderTarget2D(rig.Scene.Device, size, size, false, SurfaceFormat.Color, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            Assert.True(description.Camera.TryCreateShot(default, out SceneCaptureShot shot));

            pass.Render(description, in shot, EnvironmentResolver.Resolve(rig.View), target, linear: false, null);

            AssertNear(Over(Mesh.StaticAlpha, translucent ? Glass(Background) : SpriteColor), rig.Center(rig.Scene.Read(target)), "image of the effect");
        });
    }

    private static RenderSortKey2D Key(RenderPass2D pass) => new((int)pass, 0, 0, 0, 0, 0, 0);

    private static void SetField(object instance, string name, object value)
        => instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

    private static PerspectiveCameraComponent CreateCamera(float z = 10f)
    {
        var camera = new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f, FieldOfView = MathHelper.PiOver4 };
        camera.SetPositionAndTarget(new Vector3(0f, 0f, z), Vector3.Zero);
        camera.OnScreenResized(CaptureTestScene.Size, CaptureTestScene.Size);
        return camera;
    }

    private sealed class SubmittingComponent : PrimitiveComponent
    {
        public Action OnDraw { get; init; }

        public override void Draw(float elapsedTime) => OnDraw();

        public override EntityComponent Clone() => throw new NotSupportedException();
    }

    /// <summary>A renderer a view could add: an opaque square at z = 0 that tests and writes depth.</summary>
    private sealed class ProbeRenderer(Rig rig) : IViewFlushableRenderer
    {
        private readonly BasicEffect _effect = rig.Scene.Own(new BasicEffect(rig.Scene.Device) { DiffuseColor = ProbeColor.ToVector3() });
        private readonly VertexPosition[] _vertices =
        [
            new(new Vector3(-6f, -6f, 0f)), new(new Vector3(-6f, 6f, 0f)), new(new Vector3(6f, -6f, 0f)), new(new Vector3(6f, 6f, 0f)),
        ];

        public bool Enabled { get; set; } = true;

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            if (!Enabled)
            {
                return;
            }

            GraphicsDevice device = rig.Scene.Device;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.View = frame.View;
            _effect.Projection = frame.Projection;
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _vertices, 0, 2);
        }
    }
}
