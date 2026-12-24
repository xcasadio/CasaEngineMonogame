using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The own rotation of mesh particles (ADR-0408).</summary>
public sealed class ParticleMeshRotationTests
{
    internal static ParticleEmitterDefinition Definition(ParticleSimulationSpace space = ParticleSimulationSpace.World, int capacity = 8)
    {
        var definition = new ParticleEmitterDefinition { Name = "Debris", Duration = 100f, MaxParticles = capacity };
        definition.Emission.RateOverTime = 0f;
        definition.Initial.Lifetime = FloatRange.Constant(2f);
        definition.Initial.Speed = FloatRange.Constant(0f);
        definition.Simulation.SimulationSpace = space;
        definition.Simulation.Gravity = Vector3.Zero;
        definition.Renderer.RenderMode = ParticleRenderMode.Mesh;
        definition.Renderer.ModelAssetId = new Guid("9362ae40-4662-4088-b112-b986ad9fa1d0");
        return definition;
    }

    private static Vector3Range Constant(float x, float y, float z) => Vector3Range.Constant(new Vector3(x, y, z));

    private static ParticleEmitterRuntime Born(ParticleEmitterDefinition definition, Matrix? world = null)
    {
        var runtime = new ParticleEmitterRuntime(definition, 5u) { WorldMatrix = world ?? Matrix.Identity };
        Assert.Equal(1, runtime.Emit(1));
        return runtime;
    }

    private static void Advance(ParticleEmitterRuntime runtime, int cadence, bool stepped)
    {
        if (stepped)
        {
            runtime.Step(cadence);
        }
        else
        {
            runtime.Update(1f / cadence);
        }
    }

    /// <summary>The orientation the particle is drawn with, as the extraction composes it.</summary>
    internal static Quaternion Drawn(ParticleEmitterRuntime runtime, int index = 0)
    {
        bool local = runtime.Definition.Simulation.SimulationSpace == ParticleSimulationSpace.Local;
        return ParticleMeshMotion.GetOrientation(in runtime.MeshStates[index], in runtime.GetParticle(index), local, ParticleMeshResources.EmitterOrientation(runtime.WorldMatrix));
    }

    internal static void Same(Quaternion expected, Quaternion actual, float tolerance = 1e-4f)
        => Assert.True(1f - MathF.Abs(Quaternion.Dot(expected, actual)) < tolerance * tolerance + 1e-6f, $"expected {expected}, got {actual}");

    private static Quaternion Around(Vector3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, MathHelper.ToRadians(degrees));

    [Theory]
    [CombinatorialCadences]
    public void AConstantRate_TurnsByTheSameAngle_AtAnyCadence(int cadence, bool stepped, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Definition(space);
        definition.Initial.MeshAngularVelocity = Constant(90, 0, 0);
        ParticleEmitterRuntime runtime = Born(definition);
        for (int step = 0; step < cadence; step++)
        {
            Advance(runtime, cadence, stepped);
        }

        Same(Around(Vector3.UnitX, 90f), Drawn(runtime));
    }

    [Theory]
    [CombinatorialCadences]
    public void ATiltedAxis_IsOneVector_AndTheCurveScalesTheRate(int cadence, bool stepped, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Definition(space);
        definition.Initial.MeshAngularVelocity = Constant(0, 108, 144);
        definition.Simulation.MeshAngularVelocityOverLifetime = FloatCurve.FadeOut();
        ParticleEmitterRuntime runtime = Born(definition);
        for (int step = 0; step < cadence; step++)
        {
            Advance(runtime, cadence, stepped);
        }

        // Half of a 2 s life at 180 degrees/s with a curve from 1 to 0: 180 * 0.75, about the axis (0, 0.6, 0.8).
        Same(Around(new Vector3(0, 0.6f, 0.8f), 135f), Drawn(runtime));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    public void OverAWholeLife_TheFallingCurveTendsTo180Degrees(int cadence)
    {
        ParticleEmitterDefinition definition = Definition();
        // 2.01 s is not a whole number of steps: the curve is read over the life rounded to whole steps.
        definition.Initial.Lifetime = FloatRange.Constant(2.01f);
        definition.Initial.MeshAngularVelocity = Constant(0, 0, 180);
        definition.Simulation.MeshAngularVelocityOverLifetime = FloatCurve.FadeOut();
        ParticleEmitterRuntime runtime = Born(definition);
        for (int step = 1; step < cadence * 2; step++)
        {
            runtime.Step(cadence);
        }

        Same(Around(Vector3.UnitZ, 180f), Drawn(runtime), 0.02f);
    }

    [Fact]
    public void TheDamping_ScalesTheRate_AfterEachTurn()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.Initial.MeshAngularVelocity = Constant(0, 100, 0);
        definition.Simulation.MeshAngularDamping = 2f;
        ParticleEmitterRuntime runtime = Born(definition);
        runtime.Step(10);
        Same(Around(Vector3.UnitY, 10f), Drawn(runtime));
        for (int step = 1; step < 10; step++)
        {
            runtime.Step(10);
        }

        Assert.Equal(MathHelper.ToRadians(100f) * MathF.Exp(-2f), runtime.MeshStates[0].AngularVelocity.Y, 1e-4f);
    }

    [Fact]
    public void TheStart_IsTheYaw_ThenZXY_ThenTheEmitter()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.Initial.MeshYawDegrees = new DiscreteFloatRange(30f, 1f, 1);
        definition.Initial.MeshRotationDegrees = Constant(20, 40, 60);
        Matrix emitter = Matrix.CreateScale(1, 3, 2) * Matrix.CreateRotationX(0.7f) * Matrix.CreateTranslation(1, 2, 3);
        Quaternion own = Quaternion.Concatenate(Around(Vector3.UnitY, 30f), Quaternion.Concatenate(Around(Vector3.UnitZ, 60f),
            Quaternion.Concatenate(Around(Vector3.UnitX, 20f), Around(Vector3.UnitY, 40f))));
        ParticleEmitterRuntime runtime = Born(definition, emitter);
        Same(Quaternion.Concatenate(own, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f)), Drawn(runtime));

        // A World particle keeps the emitter of its birth, a Local one follows it.
        runtime.WorldMatrix = Matrix.Identity;
        Same(Quaternion.Concatenate(own, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f)), Drawn(runtime));
        definition.Simulation.SimulationSpace = ParticleSimulationSpace.Local;
        runtime = Born(definition, emitter);
        runtime.WorldMatrix = Matrix.Identity;
        Same(own, Drawn(runtime));
    }

    [Fact]
    public void OnlyAnAxisWithARange_DrawsANumber_AfterTheForces()
    {
        ParticleEmitterDefinition plain = Definition();
        plain.Simulation.Forces.Add(new ParticleForce { Strength = new FloatRange(1f, 2f) });
        ParticleEmitterRuntime without = Born(plain);
        Assert.Null(without.MeshStates);
        plain.Initial.MeshAngularVelocity = Constant(10, 20, 30);
        ParticleEmitterRuntime constant = Born(plain);
        Assert.Equal(without.RandomState, constant.RandomState);

        plain.Initial.MeshRotationDegrees = new Vector3Range(new Vector3(0, -5, 0), new Vector3(0, 5, 0));
        ParticleEmitterRuntime drawn = Born(plain);
        Assert.NotEqual(without.RandomState, drawn.RandomState);
        Particle before = without.GetParticle(0);
        Particle after = drawn.GetParticle(0);
        Assert.Equal((before.Position, before.Velocity, before.Lifetime, before.Size), (after.Position, after.Velocity, after.Lifetime, after.Size));
        Assert.Equal(before.Rotation, after.Rotation);
        without.Step(30);
        drawn.Step(30);
        Assert.Equal(without.GetParticle(0).Velocity, drawn.GetParticle(0).Velocity);
    }

    private static ParticleEmitterDefinition Bouncing(float? restSpeed, float restitution)
    {
        ParticleEmitterDefinition definition = Definition();
        definition.Initial.Lifetime = FloatRange.Constant(100f);
        definition.Initial.MeshAngularVelocity = Constant(400, 0, 0);
        definition.Simulation.Gravity = new Vector3(0, -10, 0);
        definition.Simulation.GravityScale = 1f;
        definition.Collision = new ParticleGroundCollisionModule { Restitution = restitution, RestSpeed = restSpeed, AngularRetention = 0.5f };
        return definition;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void EachContact_KeepsAPartOfTheRate_AndTheRestStopsIt(float? restSpeed)
    {
        ParticleEmitterRuntime runtime = Born(Bouncing(restSpeed, 0.5f), Matrix.CreateTranslation(0, 1, 0));
        float full = MathHelper.ToRadians(400f);
        while (!runtime.GetParticle(0).Grounded)
        {
            Assert.Equal(full * MathF.Pow(0.5f, runtime.GetParticle(0).GroundContactCount), runtime.MeshStates[0].AngularVelocity.X, 1e-4f);
            runtime.Step(60);
        }

        Assert.True(runtime.GetParticle(0).GroundContactCount > 2);
        Assert.Equal(Vector3.Zero, runtime.MeshStates[0].AngularVelocity);
        Quaternion resting = Drawn(runtime);
        for (int step = 0; step < 30; step++)
        {
            runtime.Step(60);
            Assert.Equal(resting, Drawn(runtime));
        }
    }

    [Fact]
    public void AContactHeldForTheNextStep_CountsOnce_WhenItIsRegistered()
    {
        ParticleEmitterRuntime runtime = Born(Bouncing(0f, 0.2f), Matrix.CreateTranslation(0, 1, 0));
        bool held = false;
        for (int step = 0; step < 60; step++)
        {
            int contacts = runtime.GetParticle(0).GroundContactCount;
            float rate = runtime.MeshStates[0].AngularVelocity.X;
            runtime.Step(15);
            bool touched = runtime.GetParticle(0).GroundContactCount > contacts;
            held |= runtime.GetParticle(0).PendingGroundImpactVelocity != null;
            if (!runtime.GetParticle(0).Grounded)
            {
                Assert.Equal(touched ? rate * 0.5f : rate, runtime.MeshStates[0].AngularVelocity.X);
            }
        }

        Assert.True(held, "the bounces must hold a contact for the next step");
    }

    [Fact]
    public void TheDefaultRetention_KeepsTheWholeRate_AndTheContactLimitStillEndsTheParticle()
    {
        ParticleEmitterDefinition definition = Bouncing(null, 0.9f);
        definition.Collision.AngularRetention = 1f;
        definition.Collision.ContactLimit = 3;
        ParticleEmitterRuntime runtime = Born(definition, Matrix.CreateTranslation(0, 1, 0));
        int contacts = 0;
        while (runtime.AliveCount == 1)
        {
            contacts = runtime.GetParticle(0).GroundContactCount;
            Assert.Equal(MathHelper.ToRadians(400f), runtime.MeshStates[0].AngularVelocity.X, 1e-4f);
            runtime.Step(60);
        }

        Assert.Equal(2, contacts);
    }

    [Fact]
    public void ASnapshot_KeepsTheRotationOfItsStep()
    {
        ParticleEffectAsset asset = new();
        asset.Emitters.Add(Definition());
        asset.Emitters[0].Initial.MeshAngularVelocity = Constant(90, 0, 0);
        asset.Emitters.Add(new ParticleEmitterDefinition());
        var instance = new ParticleRuntimeInstance(asset);
        instance.Emitters[0].Emit(1);
        instance.Emitters[0].Step(30);
        var snapshot = new ParticleRenderSnapshot(instance);
        snapshot.Capture(instance);
        Quaternion kept = instance.Emitters[0].MeshStates[0].Spin;
        instance.Emitters[0].Step(30);
        Assert.Equal(kept, snapshot.MeshStates(0)[0].Spin);
        Assert.NotEqual(kept, instance.Emitters[0].MeshStates[0].Spin);
        Assert.Null(snapshot.MeshStates(1));
    }

    [Fact]
    public void AStep_AllocatesNothing()
    {
        ParticleEmitterDefinition definition = Definition(capacity: 256);
        definition.Initial.Lifetime = FloatRange.Constant(100f);
        definition.Initial.MeshAngularVelocity = new Vector3Range(new Vector3(-90), new Vector3(90));
        definition.Simulation.MeshAngularDamping = 0.1f;
        definition.Simulation.MeshAngularVelocityOverLifetime = FloatCurve.EaseOut();
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(256);
        runtime.Step(60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 100; step++)
        {
            runtime.Step(60);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [AttributeUsage(AttributeTargets.Method)]
    private sealed class CombinatorialCadencesAttribute : Xunit.Sdk.DataAttribute
    {
        public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo testMethod)
        {
            foreach (int cadence in new[] { 15, 30, 60 })
            {
                foreach (bool stepped in new[] { false, true })
                {
                    yield return [cadence, stepped, ParticleSimulationSpace.Local];
                    yield return [cadence, stepped, ParticleSimulationSpace.World];
                }
            }
        }
    }
}
