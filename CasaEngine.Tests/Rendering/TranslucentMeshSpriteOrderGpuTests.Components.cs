using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

// The components that draw with the particle renderer, and the views that look at the same effects (ADR-0590).
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    public enum Drawer
    {
        System,
        Trail,
        Beam,
    }

    // Each component hands its own draw order to the renderer: the picture tells, not the value it keeps.
    [GpuTheory]
    [InlineData(Drawer.System)]
    [InlineData(Drawer.Trail)]
    [InlineData(Drawer.Beam)]
    public void TheDrawOrderOfAComponent_PlacesItsPictureAmongTheTranslucentMeshes(Drawer kind)
    {
        Run(rig =>
        {
            rig.Scene.World.SetCurrentRenderFrame(CaptureTestScene.Frame());
            Color alone = Draw(0, 0f, mesh: false);
            Color covered = Over(Mesh.StaticAlpha, alone);
            Assert.True(Math.Abs(alone.R - Background.R) > 40, $"The {kind} is not seen: {alone}.");
            Assert.True(Math.Abs(alone.R - covered.R) > 40, $"The mesh does not show over the {kind}: {alone}, {covered}.");

            AssertNear(covered, Draw(0, Behind, mesh: true), "0, behind");
            AssertNear(alone, Draw(0, InFront, mesh: true), "0, in front");
            AssertNear(alone, Draw(1, Behind, mesh: true), "1, behind");
            AssertNear(covered, Draw(-1, InFront, mesh: true), "-1, in front");

            Color Draw(int drawOrder, float z, bool mesh)
            {
                SceneComponent component = Create(kind, drawOrder, z);
                rig.Scene.Harness.AddToWorld(new Entity { Name = kind.ToString(), RootComponent = component });
                if (component is ParticleSystemComponent system)
                {
                    Assert.Equal(1, system.Emit(1));
                }

                component.Draw(0f);
                if (mesh)
                {
                    rig.Mesh(Mesh.StaticAlpha, 0f);
                }

                return rig.Center(rig.Render());
            }
        });
    }

    // The order belongs to a view: what is behind for one is in front for the other, whichever is drawn first.
    [GpuFact]
    public void TwoOpposedViews_EachSortTheSameEffectsFromTheirOwnSide()
    {
        Run(rig =>
        {
            GraphicsDevice device = rig.Scene.Device;
            using var batch = new SpriteBatch(device);
            using var pipeline = new RenderPipeline(device, rig.Renderers, batch);
            using var frontSurface = new RenderTargetSurface(device, CaptureTestScene.Size, CaptureTestScene.Size, depthFormat: DepthFormat.Depth24Stencil8);
            using var backSurface = new RenderTargetSurface(device, CaptureTestScene.Size, CaptureTestScene.Size, depthFormat: DepthFormat.Depth24Stencil8);
            var front = new RenderView(rig.Scene.World, CreateCamera(), frontSurface) { ClearColor = Background };
            var back = new RenderView(rig.Scene.World, CreateCamera(-10f), backSurface) { ClearColor = Background };

            for (int round = 0; round < 4; round++)
            {
                RenderView[] views = round % 2 == 0 ? [front, back] : [back, front];
                pipeline.BeforeViewRender = _ =>
                {
                    Submit(rig, 0, Quad(SmokeColor, -1f));
                    Submit(rig, 0, Quad(SparkColor, 1f));
                };
                pipeline.Render(views);
                AssertNear(SparkColor, Center(frontSurface), $"two systems from the front, round {round}");
                AssertNear(SmokeColor, Center(backSurface), $"two systems from the back, round {round}");

                pipeline.BeforeViewRender = _ =>
                {
                    Submit(rig, 0, Quad(SmokeColor, Behind));
                    rig.Mesh(Mesh.StaticAlpha, 0f);
                };
                pipeline.Render(views);
                AssertNear(Over(Mesh.StaticAlpha, SmokeColor), Center(frontSurface), $"a system and a mesh from the front, round {round}");
                AssertNear(SmokeColor, Center(backSurface), $"a system and a mesh from the back, round {round}");
            }

            Color Center(RenderTargetSurface surface) => rig.Center(rig.Scene.Read(surface.RenderTarget));
        });
    }

    /// <summary>A component that covers the middle of the view at <paramref name="z"/>, without a texture.</summary>
    private static SceneComponent Create(Drawer kind, int drawOrder, float z)
    {
        switch (kind)
        {
            case Drawer.System:
                var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Puff", Duration = 100f, MaxParticles = 1 };
                emitter.GetOrAddModule<RateModule>().Rate = 0f;
                emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(50f);
                emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
                emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(6f));
                var asset = new ParticleEffectAsset();
                asset.Emitters.Add(emitter);
                var system = new ParticleSystemComponent { OwnerDriven = true, DrawOrder = drawOrder, LocalPosition = new Vector3(0f, 0f, z) };
                system.SetParticleEffectAsset(asset);
                return system;
            case Drawer.Trail:
                var trail = new VisualEffectTrailElement { Tip = new Vector3(0f, 6f, 0f), SegmentLifetimeSeconds = 1.0, MaxSamples = 4 };
                var samples = new EffectTrailSamples(trail.MaxSamples, trail.SegmentLifetimeSeconds);
                samples.Add(new Vector3(-3f, -3f, z), new Vector3(-3f, 3f, z), 0.0);
                samples.Add(new Vector3(3f, -3f, z), new Vector3(3f, 3f, z), 0.1);
                return new EffectTrailComponent(trail, samples) { LogicTime = 0.1, DrawOrder = drawOrder };
            default:
                return new EffectBeamComponent(new VisualEffectBeamElement { Segments = 1, Width = 6f }, 1u, Vector3.Up)
                {
                    LocalPosition = new Vector3(-3f, 0f, z),
                    Span = new Vector3(6f, 0f, 0f),
                    DrawOrder = drawOrder,
                };
        }
    }
}
