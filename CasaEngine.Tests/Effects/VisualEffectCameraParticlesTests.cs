using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The particles of an element anchored in the frame of the camera (ADR-0412).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static ParticleEmitterDefinition LocalEmitter()
    {
        ParticleEmitterDefinition emitter = Emitter(Rate);
        emitter.Name = "Dust";
        emitter.Simulation.SimulationSpace = ParticleSimulationSpace.Local;
        return emitter;
    }

    private static VisualEffectParticlesElement CameraParticles(Fixture fixture, ParticleEmitterDefinition emitter)
    {
        VisualEffectParticlesElement particles = fixture.Particles(emitter);
        particles.Anchor = new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 6f }, Offset = new Vector3(0f, 1f, 0f) };
        return particles;
    }

    [Fact]
    public void TwoViews_EachDrawTheParticlesInTheirFrame_AndTheSimulationDoesNotKnowIt()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, CameraParticles(fixture, LocalEmitter()))) > 0, director.LastEffectFailure);
        for (int step = 0; step < 5; step++)
        {
            director.Step();
        }

        var component = Assert.IsType<ParticleSystemComponent>(Assert.Single(fixture.Elements()).RootComponent);
        Matrix logic = component.RuntimeInstance!.WorldMatrix;
        Assert.Equal(new Vector3(0f, 1f, 0f), logic.Translation);
        ReadOnlySpan<int> alive = component.RuntimeInstance.Emitters[0].AliveParticleIndices;
        Assert.NotEqual(0, alive.Length);

        foreach (RenderFrame frame in new[]
        {
            ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up),
            ViewFrom(new Vector3(-80f, 12f, 3f), new Vector3(1f, 2f, 3f), Vector3.Up),
        })
        {
            component.ExtractPackets(in frame);

            Assert.Equal(component.RuntimeInstance.Emitters[0].AliveParticleIndices.Length, component.RenderPackets.Count);
            foreach (ParticleRenderPacket packet in component.RenderPackets)
            {
                Vector3 local = component.RuntimeInstance.Emitters[0].Particles[packet.ParticleIndex].Position;
                AssertNear(local + new Vector3(0f, 1f, -6f), Vector3.Transform(packet.Position, frame.View), 1e-3f);
                Assert.Equal(Vector3.DistanceSquared(packet.Position, frame.CameraPosition), packet.DistanceToCameraSquared, 3);
            }

            Assert.Equal(logic, component.RuntimeInstance.WorldMatrix);
        }
    }

    [Fact]
    public void WithoutACameraAnchor_TheParticlesAreDrawnWhereTheyWere()
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(LocalEmitter());
        particles.Anchor = new EffectAnchorData { Position = new Vector3(3f, 4f, 5f) };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, particles)) > 0, director.LastEffectFailure);
        director.Step();
        var component = Assert.IsType<ParticleSystemComponent>(Assert.Single(fixture.Elements()).RootComponent);
        Assert.Null(component.ViewPlacement);
        RenderFrame frame = ViewFrom(new Vector3(-80f, 12f, 3f), new Vector3(1f, 2f, 3f), Vector3.Up);

        component.ExtractPackets(in frame);

        var expected = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(component.RuntimeInstance!, frame.CameraPosition, Microsoft.Xna.Framework.Color.White, expected);
        Assert.NotEmpty(expected);
        Assert.Equal(expected.Select(packet => packet.Position), component.RenderPackets.Select(packet => packet.Position));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEmitterThatLivesInTheWorld_KeepsTheEffectFromStarting(bool collides)
    {
        var fixture = new Fixture();
        ParticleEmitterDefinition emitter = LocalEmitter();
        emitter.Simulation.SimulationSpace = ParticleSimulationSpace.World;
        if (collides)
        {
            emitter.Collision = new ParticleGroundCollisionModule();
        }

        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(Effect(10.0, CameraParticles(fixture, emitter))));

        Assert.Contains("needs emitters in Local simulation", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("('Dust')", director.LastEffectFailure, StringComparison.Ordinal);
    }

    [Fact]
    public void ACameraAnchorOfTheActionInAnotherUnit_KeepsTheParticlesFromStarting()
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(LocalEmitter());
        particles.Anchor = null;
        CutsceneDirector director = fixture.Director();
        var anchor = new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 6f, Unit = EffectCameraUnit.View } };

        Assert.Equal(0, director.PlayEffect(Effect(10.0, particles), anchor));

        Assert.Contains("anchor.camera.unit must be meters", director.LastEffectFailure, StringComparison.Ordinal);
    }
}

/// <summary>The particles of a camera anchor on a render clock: those of the drawn step, in the frame of the view (ADR-0412, ADR-0378).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectCameraParticlesRenderClockTests
{
    [Fact]
    public void TheParticlesOfTheDrawnStep_AreInTheFrameOfTheView()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectParticlesElement particles = scene.Particles(
            new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 6f } }, ParticleSimulationSpace.Local);
        var component = Assert.IsType<ParticleSystemComponent>(scene.PlayOne(particles).RootComponent);
        for (int step = 0; step < 6; step++)
        {
            scene.Frame();
        }

        var eye = new Vector3(9f, 5f, 2f);
        var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up), Matrix.CreatePerspectiveFieldOfView(1f, 1.5f, 0.1f, 100f), eye, new Rectangle(0, 0, 300, 200));
        Matrix logic = component.RuntimeInstance!.WorldMatrix;

        scene.Drawn(() =>
        {
            Assert.True(component.EffectRenderState!.TryGetDrawnParticles(out ParticleRenderSnapshot snapshot, out _));
            component.ExtractPackets(in frame);
            Assert.NotEmpty(component.RenderPackets);
            foreach (ParticleRenderPacket packet in component.RenderPackets)
            {
                Vector3 expected = snapshot.Particles(0)[packet.ParticleIndex].Position - new Vector3(0f, 0f, 6f);
                Assert.True(Vector3.Distance(expected, Vector3.Transform(packet.Position, frame.View)) < 1e-3f);
            }
        });
        Assert.Equal(logic, component.RuntimeInstance.WorldMatrix);
    }
}
