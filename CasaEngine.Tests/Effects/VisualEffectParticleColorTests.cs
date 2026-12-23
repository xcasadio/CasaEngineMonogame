using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The colour track of a particles element: the HDR factor of its particles, evaluated at the step (ADR-0390).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static EffectTrack ColorRamp(Vector3 from, Vector3 to, double seconds)
    {
        var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, from);
        track.AddVectorKey(seconds, to);
        return track;
    }

    [Fact]
    public void AParticlesColorTrack_SetsTheFactorOfItsParticlesAtEveryStep()
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 12f));
        particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, ColorRamp(new Vector3(1f), new Vector3(1f + Rate, 1f, 0.5f), 1.0)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, particles)) > 0, director.LastEffectFailure);
        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        Assert.Equal(new Vector3(1f, 1f, 1f), component.ColorScale);

        for (int step = 1; step <= 3; step++)
        {
            director.Step();
            Assert.Equal(new Vector3(1f + step, 1f, 1f - 0.5f * step / Rate), component.ColorScale);
        }

        var packets = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(component.RuntimeInstance!, Vector3.Zero, Microsoft.Xna.Framework.Color.White, component.ColorScale, packets);
        Assert.NotEmpty(packets);
        Assert.All(packets, packet => Assert.Equal(component.ColorScale, packet.ColorScale));
    }

    [Fact]
    public void AParticlesElementWithoutColorTrack_KeepsTheFactorOne()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, fixture.Particles(Emitter(rate: 12f)))) > 0, director.LastEffectFailure);
        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        director.Step();
        Assert.Equal(Vector3.One, component.ColorScale);
        Assert.Equal(Vector3.One, new ParticleSystemComponent(component).ColorScale);
    }

    [Fact]
    public void AParticlesColorTrack_AllocatesNothingByStep()
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 12f));
        particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, ColorRamp(new Vector3(1f), new Vector3(4f), 100.0)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, particles)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 40; step++)
        {
            director.Step();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>The colour factor of a particles element drawn at the render time of a clock: a value by step (ADR-0378, ADR-0390).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectParticleColorRenderClockTests
{
    [Fact]
    public void TheFactor_IsThatOfTheDrawnStep()
    {
        const int rate = VisualEffectRenderClockBaselineTests.Rate;
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectParticlesElement particles = scene.Particles(new EffectAnchorData { Position = Vector3.Zero });
        var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, new Vector3(1f));
        track.AddVectorKey(1.0, new Vector3(1f + rate));
        particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, track));
        Entity element = scene.PlayOne(particles);
        var component = (ParticleSystemComponent)element.RootComponent!;

        scene.Frame();
        scene.Frame();
        Assert.Equal(new Vector3(3f), component.ColorScale);

        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        scene.Drawn(() =>
        {
            Assert.True(component.EffectRenderState!.TryGetDrawnParticles(out _, out Vector3 drawn));
            Assert.Equal(new Vector3(2f), drawn);
        });

        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        scene.Drawn(() =>
        {
            Assert.True(component.EffectRenderState!.TryGetDrawnParticles(out _, out Vector3 drawn));
            Assert.Equal(new Vector3(3f), drawn);
        });
    }
}
