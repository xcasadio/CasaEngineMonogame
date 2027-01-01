using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The start velocity added per axis (ADR-0356 P4) and the uniform start size (ADR-0356 P6).</summary>
public class ParticleStartVelocityTests
{
    [Fact]
    public void DiscreteVelocityReplacesOnlyTheSelectedAxesAndTurnsWithoutScaleInWorldSpace()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.World, capacity: 1);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(20f, 2f, 30f));
        definition.GetOrAddModule<AddVelocityModule>().XGrid = new DiscreteFloatRange(-0.5f, 0.25f, 1);
        definition.GetOrAddModule<AddVelocityModule>().ZGrid = new DiscreteFloatRange(0.75f, 0.25f, 1);
        Matrix rotation = Matrix.CreateRotationY(0.5f);
        var emitter = new ParticleEmitterRuntime(definition)
        {
            WorldMatrix = Matrix.CreateScale(2f, 3f, 4f) * rotation,
        };

        Assert.Equal(1, emitter.Emit(1));
        Vector3 expected = Vector3.TransformNormal(new Vector3(-0.5f, 2f, 0.75f), rotation);
        AssertClose(expected, emitter.Particles[0].Velocity);
        Assert.Equal(emitter.Particles[0].InitialVelocity, emitter.Particles[0].Velocity);
    }

    [Fact]
    public void ASeparateVelocityFrameKeepsShapePointsMeshOrientationAndTheSeededSequence()
    {
        var definition = CreateDefinition(ParticleSimulationSpace.World, capacity: 4);
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        definition.GetOrAddModule<ShapeModule>().Radius = 2f;
        definition.FindModule<ParticleModule>().Speed = new FloatRange(1f, 4f);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(1, 2, 3), new Vector3(2, 4, 5));
        definition.GetOrAddModule<AddVelocityModule>().ZGrid = new DiscreteFloatRange(0.75f, 0.25f, 3);
        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(-45f, 45f, 3);
        definition.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        var position = new Vector3(7, 9, 11);
        var anchorRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f);
        var aimRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        Matrix matrix = Matrix.CreateScale(2, 3, 4) * Matrix.CreateFromQuaternion(anchorRotation) * Matrix.CreateTranslation(position);
        var legacy = new ParticleEmitterRuntime(definition, 77u)
        {
            WorldMatrix = matrix,
            WorldEmissionRotation = anchorRotation,
        };
        var aimed = new ParticleEmitterRuntime(definition, 77u)
        {
            WorldMatrix = matrix,
            WorldEmissionRotation = anchorRotation,
            WorldInitialVelocityRotation = aimRotation,
        };

        Assert.Equal(4, legacy.Emit(4));
        Assert.Equal(4, aimed.Emit(4));
        Assert.Equal(legacy.RandomState, aimed.RandomState);
        for (int index = 0; index < 4; index++)
        {
            Particle baseline = legacy.Particles[index];
            Particle particle = aimed.Particles[index];
            Assert.NotEqual(position, particle.Position);
            Assert.Equal(baseline.Position, particle.Position);
            Assert.Equal(baseline.WorldMeshOrientation, particle.WorldMeshOrientation);
            Vector3 localVelocity = Vector3.Transform(baseline.InitialVelocity, Quaternion.Inverse(anchorRotation));
            AssertClose(Vector3.Transform(localVelocity, aimRotation), particle.InitialVelocity);
            Assert.Equal(particle.InitialVelocity, particle.Velocity);
        }
    }

    [Fact]
    public void ContinuousVelocityAxisStillDrawsAfterADiscreteAxis()
    {
        const uint seed = 4071982377u;
        var xGrid = new DiscreteFloatRange(-0.75f, 0.25f, 7);
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, capacity: 4);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(0f, 2f, 0f), new Vector3(0f, 5f, 0f));
        definition.GetOrAddModule<AddVelocityModule>().XGrid = xGrid;
        var emitter = new ParticleEmitterRuntime(definition, seed);
        var replay = new ParticleRandom(seed);

        Assert.Equal(4, emitter.Emit(4));
        for (int slot = 0; slot < 4; slot++)
        {
            float expectedX = xGrid.Sample(ref replay);
            float expectedY = replay.NextFloat(2f, 5f);
            Assert.Equal(new Vector3(expectedX, expectedY, 0f), emitter.Particles[slot].InitialVelocity);
        }

        Assert.Equal(replay.State, emitter.RandomState);
    }

    [Fact]
    public void MeshYawIsSeededWithoutReplacingBillboardRotationAndResetsWhenTheSlotIsReused()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, capacity: 2);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(30f);
        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(-45f, 45f, 3);
        definition.GetOrAddModule<AddVelocityModule>().YGrid = new DiscreteFloatRange(0.25f, 0.25f, 3);
        var playback = new ParticleEmitterRuntime(definition, 4071982377u);
        var replay = new ParticleEmitterRuntime(definition, 4071982377u);

        Assert.Equal(2, playback.Emit(2));
        Assert.Equal(2, replay.Emit(2));
        Assert.Equal(0.25f, playback.Particles[0].Velocity.Y);
        Assert.Equal(45f, playback.Particles[0].MeshYawDegrees);
        for (int slot = 0; slot < 2; slot++)
        {
            Particle particle = playback.Particles[slot];
            Assert.Equal(replay.Particles[slot].Velocity, particle.Velocity);
            Assert.Equal(replay.Particles[slot].MeshYawDegrees, particle.MeshYawDegrees);
            Assert.Equal(MathHelper.ToRadians(30f), particle.Rotation);
        }

        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = null;
        definition.GetOrAddModule<AddVelocityModule>().YGrid = null;
        playback.Clear();
        Assert.Equal(2, playback.Emit(2));
        Assert.All(playback.Particles, particle =>
        {
            Assert.Equal(0f, particle.MeshYawDegrees);
            Assert.Equal(Vector3.Zero, particle.Velocity);
        });
    }

    [Fact]
    public void SteppingAndRecyclingParticlesWithDiscreteOverridesAllocatesNothing()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, capacity: 2);
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1f / 60f);
        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(-45f, 15f, 7);
        definition.GetOrAddModule<AddVelocityModule>().YGrid = new DiscreteFloatRange(0.25f, 0.25f, 3);
        definition.GetOrAddModule<RateModule>().Rate = 60f;
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        for (int step = 0; step < 60; step++)
        {
            emitter.Step(60);
        }

        int born = 0;
        long before = AllocationWindow.Start();
        for (int step = 0; step < 120; step++)
        {
            born += emitter.Step(60);
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, bytes);
        Assert.Equal(120, born);
    }

    [Fact]
    public void VelocityAdd_StaysInsideTheBoundsOfEachAxis()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, capacity: 10000);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(-1.0f, 2.0f, 0.5f), new Vector3(1.0f, 5.0f, 0.5f));
        var emitter = new ParticleEmitterRuntime(definition, 5u);

        Assert.Equal(10000, emitter.Emit(10000));

        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int index = 0; index < 10000; index++)
        {
            Vector3 velocity = emitter.Particles[index].InitialVelocity;
            Assert.InRange(velocity.X, -1.0f, 1.0f);
            Assert.InRange(velocity.Y, 2.0f, 5.0f);
            Assert.Equal(0.5f, velocity.Z);
            Assert.Equal(velocity, emitter.Particles[index].Velocity);
            minX = MathF.Min(minX, velocity.X);
            maxX = MathF.Max(maxX, velocity.X);
            minY = MathF.Min(minY, velocity.Y);
            maxY = MathF.Max(maxY, velocity.Y);
        }

        // The whole range is used, not a corner of it.
        Assert.InRange(minX, -1.0f, -0.99f);
        Assert.InRange(maxX, 0.99f, 1.0f);
        Assert.InRange(minY, 2.0f, 2.03f);
        Assert.InRange(maxY, 4.97f, 5.0f);
    }

    [Fact]
    public void VelocityAdd_IsAddedToTheDirectionTimesTheSpeed()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.Local, capacity: 4);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(3.0f);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1.0f, -0.5f, 2.0f));
        var emitter = new ParticleEmitterRuntime(definition);

        emitter.Emit(1);

        Assert.Equal(new Vector3(1.0f, 2.5f, 2.0f), emitter.Particles[0].InitialVelocity);
        Assert.Equal(new Vector3(1.0f, 2.5f, 2.0f), emitter.Particles[0].Velocity);
    }

    [Fact]
    public void VelocityAdd_ZeroRange_DrawsNoRandomNumber()
    {
        ParticleEmitterDefinition definition = CreateDefinition(ParticleSimulationSpace.World, capacity: 100);
        definition.FindModule<ParticleModule>().Lifetime = new FloatRange(1.0f, 2.0f);
        definition.FindModule<ParticleModule>().Speed = new FloatRange(1.0f, 3.0f);
        definition.FindModule<ParticleModule>().Rotation = new FloatRange(0.0f, 360.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = new FloatRange(-90.0f, 90.0f);
        var emitter = new ParticleEmitterRuntime(definition, 77u)
        {
            WorldMatrix = Matrix.CreateScale(2.5f) * Matrix.CreateRotationY(0.5f),
        };

        emitter.Emit(100);

        // A point shape and a constant size draw nothing: a particle draws its life, its speed, its rotation and its angular speed.
        var replay = new ParticleRandom(77u);
        for (int draw = 0; draw < 100 * 4; draw++)
        {
            replay.NextUInt();
        }

        Assert.Equal(replay.State, emitter.RandomState);
    }

    [Fact]
    public void VelocityAdd_NotZero_IsDrawnLast_SoTheFirstParticleKeepsItsOtherValues()
    {
        ParticleEmitterDefinition without = CreateDefinition(ParticleSimulationSpace.Local, capacity: 50);
        ParticleEmitterDefinition with = CreateDefinition(ParticleSimulationSpace.Local, capacity: 50);
        foreach (ParticleEmitterDefinition definition in new[] { without, with })
        {
            definition.FindModule<ParticleModule>().Lifetime = new FloatRange(1.0f, 2.0f);
            definition.FindModule<ParticleModule>().Speed = new FloatRange(1.0f, 3.0f);
            definition.FindModule<ParticleModule>().Rotation = new FloatRange(0.0f, 360.0f);
        }

        with.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(-1.0f, 0.0f, -1.0f), new Vector3(1.0f, 2.0f, 1.0f));
        var a = new ParticleEmitterRuntime(without, 9u);
        var b = new ParticleEmitterRuntime(with, 9u);
        a.Emit(50);
        b.Emit(50);

        // The added velocity is drawn after every other value of a particle: only the first particle is certain to be unchanged,
        // the draws that follow it start from a different state.
        Assert.Equal(a.Particles[0].Lifetime, b.Particles[0].Lifetime);
        Assert.Equal(a.Particles[0].Rotation, b.Particles[0].Rotation);
        Assert.Equal(a.Particles[0].StartSize, b.Particles[0].StartSize);
        Assert.InRange(b.Particles[0].InitialVelocity.Y - a.Particles[0].InitialVelocity.Y, -1e-5f, 2.0f + 1e-5f);
    }

    [Fact]
    public void VelocityAdd_InWorldSpace_IsTurnedByTheRotationOfTheEntity_AndNotScaled()
    {
        Matrix rotation = Matrix.CreateFromYawPitchRoll(0.9f, -0.4f, 0.3f);
        Vector3 added = new(2.0f, 1.0f, -0.5f);

        Vector3 unscaled = InitialVelocity(rotation, added, ParticleSimulationSpace.World);
        Vector3 scaled = InitialVelocity(Matrix.CreateScale(3.0f, 0.5f, 7.0f) * rotation * Matrix.CreateTranslation(4.0f, 5.0f, 6.0f), added, ParticleSimulationSpace.World);

        AssertClose(Vector3.TransformNormal(added, rotation), unscaled);
        AssertClose(unscaled, scaled);
        Assert.Equal(added.Length(), scaled.Length(), 4);
    }

    [Fact]
    public void VelocityAdd_InLocalSpace_IsNotTurned()
    {
        Matrix entity = Matrix.CreateScale(2.0f) * Matrix.CreateRotationY(1.2f);
        Vector3 added = new(2.0f, 1.0f, -0.5f);

        Assert.Equal(added, InitialVelocity(entity, added, ParticleSimulationSpace.Local));
    }

    [Fact]
    public void VelocityAdd_Serialization_IsWrittenOnlyWhenNotZero_AndRoundTrips()
    {
        var plain = new ParticleEffectAsset();
        plain.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var plainNode = new JObject();
        ParticleEffectAssetJsonWriter.Save(plain, plainNode);
        Assert.Null(plainNode["emitters"]![0]!["initial"]!["velocity_add"]);

        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(-1.0f, 0.5f, 0.0f), new Vector3(1.0f, 2.5f, 0.25f));
        asset.Emitters.Add(emitter);
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);
        Assert.Equal(emitter.GetOrAddModule<AddVelocityModule>().Velocity, loaded.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);
        Assert.True(JToken.DeepEquals(node, again));
    }

    [Fact]
    public void Vector3Range_NormalizesEachAxis_AndRejectsNonFiniteValues()
    {
        var range = new Vector3Range(new Vector3(4.0f, -2.0f, 0.0f), new Vector3(1.0f, 3.0f, 0.0f));

        Assert.Equal(new Vector3(1.0f, -2.0f, 0.0f), range.Min);
        Assert.Equal(new Vector3(4.0f, 3.0f, 0.0f), range.Max);
        Assert.False(range.IsZero);
        Assert.True(default(Vector3Range).IsZero);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Vector3Range(new Vector3(float.NaN, 0.0f, 0.0f), Vector3.Zero));
    }

    [Fact]
    public void UniformSize_SquareRange_GivesExactSquares_ProportionalRangeKeepsItsProportion()
    {
        ParticleEmitterDefinition square = CreateDefinition(ParticleSimulationSpace.Local, capacity: 10000);
        square.FindModule<ParticleModule>().UniformSize = true;
        square.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.2f, 0.2f), new Vector2(0.9f, 0.9f));
        ParticleEmitterDefinition proportional = CreateDefinition(ParticleSimulationSpace.Local, capacity: 10000);
        proportional.FindModule<ParticleModule>().UniformSize = true;
        proportional.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.2f, 0.1f), new Vector2(1.0f, 0.5f));
        var squareEmitter = new ParticleEmitterRuntime(square, 3u);
        var proportionalEmitter = new ParticleEmitterRuntime(proportional, 3u);
        squareEmitter.Emit(10000);
        proportionalEmitter.Emit(10000);

        float smallest = float.MaxValue;
        float largest = float.MinValue;
        for (int index = 0; index < 10000; index++)
        {
            Vector2 size = squareEmitter.Particles[index].StartSize;
            Assert.Equal(size.X, size.Y);
            Assert.InRange(size.X, 0.2f, 0.9f);
            smallest = MathF.Min(smallest, size.X);
            largest = MathF.Max(largest, size.X);

            Vector2 stretched = proportionalEmitter.Particles[index].StartSize;
            Assert.Equal(2.0f, stretched.X / stretched.Y, 3);
            Assert.InRange(stretched.X, 0.2f - 1e-6f, 1.0f);
        }

        Assert.InRange(smallest, 0.2f, 0.21f);
        Assert.InRange(largest, 0.89f, 0.9f);
    }

    [Fact]
    public void UniformSize_DrawsOneNumberPerParticle_AndFalseKeepsTheRandomSequence()
    {
        ParticleEmitterDefinition uniform = CreateDefinition(ParticleSimulationSpace.Local, capacity: 20);
        uniform.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.2f, 0.1f), new Vector2(1.0f, 0.5f));
        uniform.FindModule<ParticleModule>().UniformSize = true;
        ParticleEmitterDefinition separate = CreateDefinition(ParticleSimulationSpace.Local, capacity: 20);
        separate.FindModule<ParticleModule>().Size = uniform.FindModule<ParticleModule>().Size;
        var a = new ParticleEmitterRuntime(uniform, 8u);
        var b = new ParticleEmitterRuntime(separate, 8u);
        a.Emit(20);
        b.Emit(20);

        // Two draws a particle (x then y) become one, and nothing else of the draws moves: replay the draws by hand.
        var replayUniform = new ParticleRandom(8u);
        var replaySeparate = new ParticleRandom(8u);
        for (int draw = 0; draw < 20; draw++)
        {
            replayUniform.NextUInt();
            replaySeparate.NextUInt();
            replaySeparate.NextUInt();
        }

        Assert.Equal(replayUniform.State, a.RandomState);
        Assert.Equal(replaySeparate.State, b.RandomState);
        Assert.NotEqual(b.Particles[0].StartSize.X / b.Particles[0].StartSize.Y, 2.0f);
    }

    [Fact]
    public void UniformSize_Serialization_IsWrittenOnlyWhenTrue_AndRoundTrips()
    {
        var plain = new ParticleEffectAsset();
        plain.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var plainNode = new JObject();
        ParticleEffectAssetJsonWriter.Save(plain, plainNode);
        Assert.Null(plainNode["emitters"]![0]!["initial"]!["uniform_size"]);

        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.FindModule<ParticleModule>().UniformSize = true;
        asset.Emitters.Add(emitter);
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);
        Assert.True(loaded.Emitters[0].FindModule<ParticleModule>().UniformSize);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);
        Assert.True(JToken.DeepEquals(node, again));
    }

    private static Vector3 InitialVelocity(Matrix entity, Vector3 added, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = CreateDefinition(space, capacity: 2);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(added);
        var emitter = new ParticleEmitterRuntime(definition) { WorldMatrix = entity };
        emitter.Emit(1);
        return emitter.Particles[0].InitialVelocity;
    }

    private static ParticleEmitterDefinition CreateDefinition(ParticleSimulationSpace space, int capacity)
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            MaxParticles = capacity,
            Looping = false,
        };
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.SimulationSpace = space;
        return definition;
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
    }
}
