using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The rows of a particle flipbook (ADR-0384): in <c>single_row</c> a particle plays one row of the atlas, fixed or drawn at
/// its birth after every other draw, and the drawn cell is <c>row × columns + (start frame + advance) mod frame_count</c>.
/// </summary>
public class ParticleFlipbookRowTests
{
    private const int Columns = 4;
    private const int Rows = 3;

    [Fact]
    public void AnEmitterWithoutSingleRow_KeepsTheRandomSequence_AndTheFirstDrawnRowComesAfterEveryOtherDraw()
    {
        ParticleEmitterRuntime wholeSheet = Emitter(ParticleFlipbookAnimation.WholeSheet, ParticleFlipbookRowMode.Fixed, 0, seed: 11u);
        ParticleEmitterRuntime fixedRow = Emitter(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Fixed, 1, seed: 11u);
        ParticleEmitterRuntime randomRow = Emitter(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random, 0, seed: 11u);
        wholeSheet.Emit(8);
        fixedRow.Emit(8);
        randomRow.Emit(1);

        // A fixed row draws nothing: every particle has the values of the whole sheet emitter.
        for (int index = 0; index < 8; index++)
        {
            Assert.Equal(Draws(wholeSheet.GetParticle(index)), Draws(fixedRow.GetParticle(index)));
            Assert.Equal(0, wholeSheet.GetParticle(index).FlipbookRow);
            Assert.Equal(1, fixedRow.GetParticle(index).FlipbookRow);
        }

        // A random row is drawn last: the first particle keeps every value drawn before it.
        Assert.Equal(Draws(wholeSheet.GetParticle(0)), Draws(randomRow.GetParticle(0)));
    }

    [Fact]
    public void TheDrawnRows_AreTheSameForASeed()
    {
        int[] first = DrawnRows(seed: 7u, count: 64);
        int[] second = DrawnRows(seed: 7u, count: 64);
        int[] other = DrawnRows(seed: 8u, count: 64);

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void OverAThousandBirths_EveryRowIsDrawn()
    {
        int[] counts = new int[Rows];
        foreach (int row in DrawnRows(seed: 3u, count: 1000))
        {
            Assert.InRange(row, 0, Rows - 1);
            counts[row]++;
        }

        foreach (int count in counts)
        {
            Assert.InRange(count, 250, 420);
        }
    }

    [Fact]
    public void AtTheFrameRate_TheCellIsTheRowTimesTheColumnsPlusTheFrame_AtEachStep()
    {
        const int stepsPerSecond = 16;
        ParticleEmitterRuntime emitter = Emitter(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Fixed, 2, seed: 1u);
        emitter.Definition.Renderer.Flipbook.FramesPerSecond = 6.0f;
        emitter.Definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        emitter.Emit(1);
        int start = emitter.GetParticle(0).FlipbookStartFrame;
        Assert.Equal(2 * Columns + start, emitter.GetParticle(0).FlipbookFrame);

        for (int ageSteps = 1; ageSteps <= 40; ageSteps++)
        {
            emitter.Step(stepsPerSecond);
            int advance = (int)Math.Floor(ageSteps * 6.0 / stepsPerSecond + 1e-9);
            Assert.Equal(ageSteps, emitter.GetParticle(0).AgeSteps);
            Assert.Equal(2 * Columns + (start + advance) % Columns, emitter.GetParticle(0).FlipbookFrame);
        }
    }

    [Fact]
    public void WithARandomStartFrame_TheFrameWrapsInsideTheRow()
    {
        var flipbook = new ParticleFlipbookModule
        {
            Columns = Columns,
            Rows = Rows,
            FrameCount = Columns,
            FramesPerSecond = 8.0f,
            Animation = ParticleFlipbookAnimation.SingleRow,
        };

        // Start frame 3, 2 frames later: (3 + 2) mod 4 = 1, in row 1.
        Assert.Equal(1 * Columns + 1, ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, 3, 0.25f, 0.0f, 1));
        Assert.Equal(1 * Columns + 1, ParticleEmitterRuntime.ResolveFlipbookFrameStep(flipbook, 3, 4, 16, 0.0f, 1));
    }

    [Fact]
    public void WithTheLifetimeCurve_TheCellStaysInTheRow()
    {
        var flipbook = new ParticleFlipbookModule
        {
            Columns = Columns,
            Rows = Rows,
            FrameCount = Columns,
            FrameOverLifetime = FloatCurve.FadeIn(),
            Animation = ParticleFlipbookAnimation.SingleRow,
        };

        // Half of the life: floor(0.5 × 4) = 2, in row 2.
        Assert.Equal(2 * Columns + 2, ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, 0, 0.0f, 0.5f, 2));
        Assert.Equal(2 * Columns + 3, ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, 0, 0.0f, 1.0f, 2));
    }

    [Fact]
    public void ASingleColumn_ShowsTheCellOfTheRow_AndTheWholeSheetIgnoresTheRow()
    {
        var oneColumn = new ParticleFlipbookModule
        {
            Columns = 1,
            Rows = Rows,
            FrameCount = 1,
            Animation = ParticleFlipbookAnimation.SingleRow,
        };
        var wholeSheet = new ParticleFlipbookModule { Columns = 2, Rows = 2, FrameCount = 4, FramesPerSecond = 8.0f };

        Assert.Equal(2, ParticleEmitterRuntime.ResolveFlipbookFrame(oneColumn, 0, 1.0f, 0.5f, 2));
        Assert.Equal(1, ParticleEmitterRuntime.ResolveFlipbookFrame(wholeSheet, 3, 0.25f, 0.0f, 2));
    }

    [Fact]
    public void TheRenderSnapshot_KeepsTheRowAndTheCellOfTheCommittedStep()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(Definition(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random, 0));
        asset.Emitters[0].Renderer.Flipbook.FramesPerSecond = 6.0f;
        var instance = new ParticleRuntimeInstance(asset, 5u);
        instance.Emitters[0].Emit(6);
        var snapshot = new ParticleRenderSnapshot(instance);
        snapshot.Capture(instance);
        int[] committedCells = Cells(snapshot.Particles(0), snapshot.AliveParticleIndices(0));
        int[] committedRows = RowsOf(snapshot.Particles(0), snapshot.AliveParticleIndices(0));

        // The logic moves on: the snapshot keeps the cells it captured until the next capture.
        instance.Emitters[0].Step(16);
        instance.Emitters[0].Step(16);
        instance.Emitters[0].Step(16);
        Assert.Equal(committedCells, Cells(snapshot.Particles(0), snapshot.AliveParticleIndices(0)));
        Assert.NotEqual(committedCells, Cells(instance.Emitters[0].Particles, instance.Emitters[0].AliveParticleIndices));

        snapshot.Capture(instance);
        Assert.Equal(Cells(instance.Emitters[0].Particles, instance.Emitters[0].AliveParticleIndices),
            Cells(snapshot.Particles(0), snapshot.AliveParticleIndices(0)));
        Assert.Equal(committedRows, RowsOf(snapshot.Particles(0), snapshot.AliveParticleIndices(0)));
    }

    [Fact]
    public void BirthsAndStepsOfRandomRows_AllocateNothing()
    {
        ParticleEmitterRuntime emitter = Emitter(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random, 0, seed: 9u, capacity: 64);
        emitter.Definition.Renderer.Flipbook.FramesPerSecond = 6.0f;
        emitter.Definition.GetOrAddModule<RateModule>().Rate = 30.0f;
        for (int step = 0; step < 20; step++)
        {
            emitter.Step(15);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            emitter.Step(15);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    private static int[] DrawnRows(uint seed, int count)
    {
        ParticleEmitterRuntime emitter = Emitter(ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random, 0, seed, count);
        Assert.Equal(count, emitter.Emit(count));
        int[] rows = new int[count];
        for (int index = 0; index < count; index++)
        {
            rows[index] = emitter.GetParticle(index).FlipbookRow;
            Assert.Equal(rows[index] * Columns + emitter.GetParticle(index).FlipbookStartFrame, emitter.GetParticle(index).FlipbookFrame);
        }

        return rows;
    }

    private static int[] Cells(Particle[] particles, ReadOnlySpan<int> alive)
    {
        int[] cells = new int[alive.Length];
        for (int index = 0; index < alive.Length; index++)
        {
            cells[index] = particles[alive[index]].FlipbookFrame;
        }

        return cells;
    }

    private static int[] RowsOf(Particle[] particles, ReadOnlySpan<int> alive)
    {
        int[] rows = new int[alive.Length];
        for (int index = 0; index < alive.Length; index++)
        {
            rows[index] = particles[alive[index]].FlipbookRow;
        }

        return rows;
    }

    private static (Vector3 Position, Vector3 Velocity, float Rotation, int StartFrame, bool FlipX, bool FlipY, float Yaw) Draws(in Particle particle)
        => (particle.Position, particle.Velocity, particle.Rotation, particle.FlipbookStartFrame, particle.FlipX, particle.FlipY, particle.MeshYawDegrees);

    private static ParticleEmitterRuntime Emitter(
        ParticleFlipbookAnimation animation, ParticleFlipbookRowMode rowMode, int row, uint seed, int capacity = 16)
        => new(Definition(animation, rowMode, row, capacity), seed);

    private static ParticleEmitterDefinition Definition(
        ParticleFlipbookAnimation animation, ParticleFlipbookRowMode rowMode, int row, int capacity = 16)
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 100.0f,
            Looping = true,
            MaxParticles = capacity,
        };

        definition.GetOrAddModule<RateModule>().Rate = 0.0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.0f);
        definition.FindModule<ParticleModule>().Speed = new FloatRange(0.5f, 2.0f);
        definition.FindModule<ParticleModule>().Rotation = new FloatRange(0.0f, 90.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(0.0f, 45.0f, 8);
        definition.Modules.Add(new FlipModule { XProbability = 0.5f, YProbability = 0.5f });
        definition.Renderer.Flipbook = new ParticleFlipbookModule
        {
            Columns = Columns,
            Rows = Rows,
            FrameCount = Columns,
            RandomStartFrame = true,
            Animation = animation,
            RowMode = rowMode,
            Row = row,
        };
        return definition;
    }
}
