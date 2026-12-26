using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;
using static CasaEngine.Tests.Particles.ParticleRenderClockBaselineTests;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// ADR-0378: the particles of an effect element drawn at the render time of a clock are those of the drawn step, placed by the
/// drawn root. The scene is the one of <see cref="ParticleRenderClockBaselineTests"/>: a source that touches the ground and
/// gives children at its contacts and its deaths, and a Local emitter; its packets out of a clock are the frozen reference.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleRenderClockTests
{
    private const int LocalEmitter = 2;

    [Fact]
    public void TheParticlesOfAStep_ChildrenOfContactsAndDeathsIncluded_AreDrawnFromTheNextCommit()
    {
        var scene = new TrackedParticles();
        scene.HalfStep();
        Assert.Empty(scene.DrawWorldLines());
        scene.HalfStep();
        Assert.Equal(WorldLines(ReferenceStep(0)), scene.DrawWorldLines());
        bool childrenDrawn = false;
        for (int step = 1; step <= 9; step++)
        {
            scene.Step(step);
            scene.HalfStep();
            // Alpha 0.5: the step before, without the particles born at this step.
            Assert.Equal(WorldLines(ReferenceStep(step - 1)), scene.DrawWorldLines());
            scene.HalfStep();
            List<string> drawn = scene.DrawWorldLines();
            Assert.Equal(WorldLines(ReferenceStep(step)), drawn);
            childrenDrawn |= drawn.Exists(line => line.StartsWith("em=1 ", StringComparison.Ordinal));
        }

        Assert.True(childrenDrawn, "the scene must draw children of contacts or deaths");
    }

    [Fact]
    public void ALocalEmitter_IsPlacedByTheDrawnRoot_AndTheInstanceKeepsTheLogicMatrix()
    {
        var scene = new TrackedParticles();
        scene.HalfStep();
        scene.HalfStep();
        bool localDrawn = false;
        for (int step = 1; step <= 9; step++)
        {
            ParticleEmitterRuntime emitter = scene.Component().RuntimeInstance!.Emitters[LocalEmitter];
            int[] indices = emitter.AliveParticleIndices.ToArray();
            var positions = new Vector3[indices.Length];
            for (int index = 0; index < indices.Length; index++)
            {
                positions[index] = emitter.Particles[indices[index]].Position;
            }

            scene.Step(step);
            scene.HalfStep();
            ParticleSystemComponent component = scene.Component();
            Matrix logic = component.WorldMatrixWithScale;
            Matrix drawn = default;
            scene.Drawn(() =>
            {
                drawn = component.WorldMatrixWithScale;
                component.Draw(0f);
            });
            Assert.NotEqual(logic, drawn);
            Assert.Equal(logic, component.RuntimeInstance!.WorldMatrix);
            List<ParticleRenderPacket> packets = scene.Scene.Packets();
            int local = 0;
            for (int index = 0; index < component.LastExtractedPacketCount; index++)
            {
                if (packets[index].EmitterIndex != LocalEmitter)
                {
                    continue;
                }

                Assert.Equal(indices[local], packets[index].ParticleIndex);
                Assert.Equal(Bits(Vector3.Transform(positions[local], drawn)), Bits(packets[index].Position));
                local++;
            }

            Assert.Equal(indices.Length, local);
            localDrawn |= local > 0;
            scene.Scene.ClearRenderer();
            scene.HalfStep();
        }

        Assert.True(localDrawn, "the scene must draw particles of the Local emitter");
    }

    [Fact]
    public void OutOfTheRenderScope_TheLogicParticlesAreDrawnAsBefore()
    {
        var scene = new TrackedParticles();
        scene.HalfStep();
        scene.HalfStep();
        for (int step = 1; step <= 9; step++)
        {
            scene.Step(step);
            scene.HalfStep();
            var lines = new List<string>();
            scene.Scene.Record(lines, step, clock: null);
            Assert.Equal(ReferenceStep(step), lines.GetRange(1, lines.Count - 1));
            scene.HalfStep();
        }
    }

    [Fact]
    public void TheSimulation_ItsBirthsContactsAndEvents_IsTheSameWithAndWithoutAClock()
    {
        var tracked = new TrackedParticles();
        var plain = new ParticleScene();
        CutsceneDirector director = plain.Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        Assert.True(director.PlayEffect(plain.Effect()) > 0, director.LastEffectFailure);
        tracked.HalfStep();
        tracked.HalfStep();
        Assert.Equal(Simulation(plain.Component()), Simulation(tracked.Component()));
        for (int step = 1; step <= 9; step++)
        {
            tracked.Step(step);
            MoveBody(plain.Body, step);
            director.Step();
            tracked.HalfStep();
            tracked.DrawWorldLines();
            plain.Record(new List<string>(), step, clock: null);
            Assert.Equal(Simulation(plain.Component()), Simulation(tracked.Component()));
            tracked.HalfStep();
        }
    }

    [Fact]
    public void ACommitAndADrawOfTrackedParticles_AllocateNothing()
    {
        var scene = new TrackedParticles();
        ParticleSystemComponent component = scene.Component();
        for (int step = 1; step <= 9; step++)
        {
            Run(step);
        }

        long before = AllocationWindow.Start();
        for (int step = 10; step <= 16; step++)
        {
            Run(step);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);

        void Run(int step)
        {
            scene.Step(step);
            scene.HalfStep();
            scene.Clock.OpenRenderScope();
            try
            {
                component.Draw(0f);
            }
            finally
            {
                scene.Clock.CloseRenderScope();
            }

            scene.Scene.ClearRenderer();
            scene.HalfStep();
        }
    }

    /// <summary>
    /// ADR-0409: the ribbons of the particles are drawn at the step of the particles. The rings of their points are not copied, so
    /// each step is drawn twice: when it is the last one, then under the next one, while particles die and are born in their places.
    /// </summary>
    [Fact]
    public void TheRibbonsOfAStep_AreDrawnWithItsParticles_AndAReplayGivesTheSame()
    {
        List<List<string>> first = Play();
        Assert.Contains(first, step => step.Count > 20);
        Assert.Equal(first, Play());

        static List<List<string>> Play()
        {
            var scene = new TrackedParticles(static asset =>
            {
                for (int index = 0; index < LocalEmitter; index++)
                {
                    asset.Emitters[index].Trail = new ParticleTrailModule
                    {
                        LifetimeSeconds = 0.15f, MaxPoints = 4, MinVertexDistance = 0f, Jitter = 0.05f, JitterIntervalSeconds = 0.05f, DieWithParticle = index == 0,
                    };
                }
            });
            var steps = new List<List<string>>();
            scene.HalfStep();
            scene.HalfStep();
            List<string> last = Ribbons(scene);
            for (int step = 1; step <= 16; step++)
            {
                scene.Step(step);
                scene.HalfStep();
                Assert.Equal(last, Ribbons(scene));
                scene.HalfStep();
                last = Ribbons(scene);
                steps.Add(last);
            }

            return steps;
        }

        static List<string> Ribbons(TrackedParticles scene)
        {
            var lines = new List<string>();
            scene.Drawn(() => scene.Component().Draw(0f));
            foreach (ParticleRenderPacket packet in scene.Scene.Packets())
            {
                for (int quad = 0; packet.ExplicitQuadIndex >= 0 && quad < packet.QuadCount; quad++)
                {
                    lines.Add($"em={packet.EmitterIndex} q={quad} " + string.Join(" ", scene.Scene.Renderer.ExplicitQuads.Get(packet.ExplicitQuadIndex + quad).ToArray().Select(corner => corner.ToString())));
                }
            }

            scene.Scene.ClearRenderer();
            scene.Scene.Renderer.ExplicitQuads.Clear();
            return lines;
        }
    }

    private static List<string> ReferenceStep(int step)
    {
        string header = string.Create(CultureInfo.InvariantCulture, $"s{step} n=");
        int start = Array.FindIndex(WithoutClockReference, line => line.StartsWith(header, StringComparison.Ordinal));
        Assert.True(start >= 0, header);
        var lines = new List<string>();
        for (int index = start + 1; index < WithoutClockReference.Length && !WithoutClockReference[index].StartsWith('s'); index++)
        {
            lines.Add(WithoutClockReference[index]);
        }

        return lines;
    }

    // The packets of the World emitters: their positions do not depend on the matrix of the root.
    private static List<string> WorldLines(List<string> lines)
        => lines.FindAll(line => !line.StartsWith("em=2 ", StringComparison.Ordinal));

    private static List<string> Simulation(ParticleSystemComponent component)
    {
        ParticleRuntimeInstance instance = component.RuntimeInstance!;
        var lines = new List<string> { string.Create(CultureInfo.InvariantCulture, $"emitted={component.LastEmittedCount} rejected={instance.RejectedSubEmitterBirthCount}") };
        for (int emitterIndex = 0; emitterIndex < instance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = instance.Emitters[emitterIndex];
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"em={emitterIndex} born={emitter.LastEmittedCount} killed={emitter.LastKilledCount} alive={emitter.AliveCount}"));
            ReadOnlySpan<int> alive = emitter.AliveParticleIndices;
            for (int index = 0; index < alive.Length; index++)
            {
                Particle particle = emitter.Particles[alive[index]];
                lines.Add(string.Create(CultureInfo.InvariantCulture,
                    $"pi={alive[index]} p={Bits(particle.Position)} v={Bits(particle.Velocity)} contacts={particle.GroundContactCount} age={particle.AgeSteps}"));
            }
        }

        return lines;
    }

    /// <summary>
    /// The scene of the baseline with its body on a clock the game advances by half steps, and a director the game steps: its
    /// particles element is drawn on the clock of the body. The effect is played and its first step committed.
    /// </summary>
    private sealed class TrackedParticles
    {
        public TrackedParticles(Action<ParticleEffectAsset> configure = null)
        {
            Scene = new ParticleScene();
            Clock = Scene.Fixture.World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
            Clock.AdvancesWithWorld = false;
            Scene.Body.AttachRenderInterpolation(Clock);
            Director = Scene.Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            Clock.Commit();
            Assert.True(Director.PlayEffect(Scene.Effect(configure)) > 0, Director.LastEffectFailure);
            Assert.Same(Clock, Component().RenderInterpolationClock);
            Clock.Advance(StepSeconds);
            Clock.Commit();
        }

        public ParticleScene Scene { get; }

        public RenderInterpolationClock Clock { get; }

        public CutsceneDirector Director { get; }

        public ParticleSystemComponent Component() => Scene.Component();

        /// <summary>Moves the body, steps the director and commits, at the time the drawing reached the step before.</summary>
        public void Step(int step)
        {
            MoveBody(Scene.Body, step);
            Director.Step();
            Clock.Commit();
        }

        public void HalfStep() => Clock.Advance(StepSeconds / 2d);

        public void Drawn(Action read)
        {
            Clock.OpenRenderScope();
            try
            {
                read();
            }
            finally
            {
                Clock.CloseRenderScope();
            }
        }

        /// <summary>Draws in the render scope and returns the packets of the World emitters, described as in the reference.</summary>
        public List<string> DrawWorldLines()
        {
            ParticleSystemComponent component = Component();
            Drawn(() => component.Draw(0f));
            List<ParticleRenderPacket> packets = Scene.Packets();
            var lines = new List<string>();
            for (int index = 0; index < component.LastExtractedPacketCount; index++)
            {
                if (packets[index].EmitterIndex != LocalEmitter)
                {
                    lines.Add(Describe(packets[index]));
                }
            }

            Scene.ClearRenderer();
            return lines;
        }
    }
}
