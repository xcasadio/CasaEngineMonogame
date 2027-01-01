using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleSimulationTests
{
    [Fact]
    public void Emit_InitializesParticleFromAuthoringModules()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(3.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(2.0f, 4.0f));
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(90.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(45.0f);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.Red);
        var runtime = new ParticleEmitterRuntime(definition);

        Assert.Equal(1, runtime.Emit(1));
        Particle particle = runtime.GetParticle(0);

        Assert.Equal(2.0f, particle.Lifetime);
        Assert.Equal(new Vector3(0.0f, 3.0f, 0.0f), particle.Velocity);
        Assert.Equal(new Vector2(2.0f, 4.0f), particle.Size);
        Assert.Equal(MathHelper.PiOver2, particle.Rotation, 5);
        Assert.Equal(MathHelper.PiOver4, particle.AngularVelocity, 5);
        Assert.Equal(Color.Red, particle.Color);
        Assert.Equal(1.0f, particle.Alpha);
    }

    [Fact]
    public void Update_AdvancesMotionAndRotation()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(90.0f);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(0.5f);
        Particle particle = runtime.GetParticle(0);

        Assert.Equal(0.5f, particle.Age);
        Assert.Equal(new Vector3(0.0f, 1.0f, 0.0f), particle.Position);
        Assert.Equal(MathHelper.PiOver4, particle.Rotation, 5);
    }

    [Fact]
    public void Update_AppliesGravityAndDrag()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0.0f, 4.0f, 0.0f);
        definition.GetOrAddModule<DragModule>().Drag = 0.5f;
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(0.5f);
        Particle particle = runtime.GetParticle(0);

        Assert.Equal(new Vector3(0.0f, 1.5f, 0.0f), particle.Velocity);
        Assert.Equal(new Vector3(0.0f, 0.75f, 0.0f), particle.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GroundContact_ConsumesTheRemainingTimeOnEitherClock(bool stepped)
    {
        var definition = GroundDefinition(2f);
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.FindModule<GroundModule>().TangentialRetention = 0.5f;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 3, 0), new Vector3(2, -4, 0));
        var random = new ParticleRandom(1);

        bool alive = stepped
            ? modules.UpdateStep(ref particle, 2, ref random, out var contact)
            : modules.Update(ref particle, 0.5f, ref random, out contact);

        Assert.True(alive);
        Assert.Equal(new ParticleGroundContact(new Vector3(0.5f, 2, 0), 1), contact);
        Assert.Equal(new Vector3(0.75f, 2.5f, 0), particle.Position);
        Assert.Equal(new Vector3(1, 2, 0), particle.Velocity);
    }

    [Fact]
    public void GroundContact_UsesGravityDragAndVelocityCurveBeforeContact_AndDampingAfterMotion()
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.FindModule<GroundModule>().TangentialRetention = 0.5f;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -4, 0);
        definition.GetOrAddModule<DragModule>().Drag = 0.5f;
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(2, 0, 0.5f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(2f);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 3, 0), new Vector3(4, -6, 8));
        var random = new ParticleRandom(1);

        Assert.True(modules.Update(ref particle, 0.5f, ref random, out var contact));

        Assert.Equal(new ParticleGroundContact(new Vector3(1.5f, 0, 3), 1), contact);
        Assert.Equal(new Vector3(2.25f, 0.75f, 4.5f), particle.Position);
        Assert.Equal(1.5f * MathF.Exp(-1f), particle.Velocity.X, 5);
        Assert.Equal(1.5f, particle.Velocity.Y);
        Assert.Equal(3f * MathF.Exp(-0.25f), particle.Velocity.Z, 5);
    }

    [Theory]
    [InlineData(3, -1_000_000, 1, 0)]
    [InlineData(2, -4, 1, 0)]
    [InlineData(1, -4, 1, 0)]
    [InlineData(1, 4, 0, 2)]
    [InlineData(2, 4, 0, 2)]
    [InlineData(1, 0, 0, 0)]
    [InlineData(4, -4, 1, 0)]
    public void GroundContact_DetectsOnlyEnteringMotion_AndClampsStartsBelowThePlane(
        float y, float verticalSpeed, int hits, float heightAbovePlane)
    {
        var modules = new ParticleEmitterProgram(GroundDefinition(2f));
        var particle = GroundParticle(new Vector3(0, y, 0), new Vector3(2, verticalSpeed, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.Update(ref particle, 0.5f, ref random, out var contact));
        Assert.Equal(hits, contact.Ordinal);
        if (hits != 0)
        {
            Assert.Equal(2f, contact.Position.Y);
        }
        Assert.Equal(new Vector3(1, 2 + heightAbovePlane, 0), particle.Position);
    }

    [Fact]
    public void GroundSupport_DoesNotRepeatUnderGravity_AndASeparatedParticleCanHitAgain()
    {
        var definition = GroundDefinition();
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -4, 0) * 1;
        var modules = new ParticleEmitterProgram(definition);
        var random = new ParticleRandom(1);
        var particle = GroundParticle(Vector3.Zero, new Vector3(2, -1, 0));
        Assert.True(modules.Update(ref particle, 0.5f, ref random, out var first));
        Assert.Equal(new ParticleGroundContact(Vector3.Zero, 1), first);
        for (int step = 0; step < 4; step++)
        {
            Assert.True(modules.Update(ref particle, 0.5f, ref random, out var resting));
            Assert.Equal(0, resting.Ordinal);
            Assert.Equal(0, particle.Velocity.Y);
        }
        Assert.Equal(new Vector3(5, 0, 0), particle.Position);

        particle.Velocity.Y = 4;
        Assert.True(modules.Update(ref particle, 0.5f, ref random, out var leaving));
        Assert.Equal(0, leaving.Ordinal);
        Assert.Equal(1, particle.Position.Y);
        Assert.True(modules.Update(ref particle, 1f, ref random, out var second));
        Assert.Equal(new ParticleGroundContact(new Vector3(7, 0, 0), 2), second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GroundContact_WithRestitutionUnderGravity_EventuallyStaysAtRest(bool stepped)
    {
        const int stepsPerSecond = 60;
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -9.8f, 0);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(Vector3.UnitY, Vector3.Zero);
        particle.Lifetime = 12f;
        var random = new ParticleRandom(1);

        bool rebounded = false;
        int restStep = -1;
        for (int step = 0; step < 10 * stepsPerSecond; step++)
        {
            bool alive = stepped
                ? modules.UpdateStep(ref particle, stepsPerSecond, ref random, out var contact)
                : modules.Update(ref particle, 1f / stepsPerSecond, ref random, out contact);
            Assert.True(alive);

            rebounded |= contact.Ordinal > 0 && particle.Velocity.Y > 0f;
            if (restStep < 0 && particle.Grounded)
            {
                Assert.True(contact.Ordinal > 1);
                restStep = step;
            }
            else if (restStep >= 0)
            {
                Assert.Equal(0, contact.Ordinal);
            }

            if (restStep >= 0)
            {
                Assert.True(particle.Grounded);
                Assert.Equal(0f, particle.Position.Y);
                Assert.Equal(0f, particle.Velocity.Y);
            }
        }

        Assert.True(rebounded);
        Assert.True(restStep >= 0 && restStep < 8 * stepsPerSecond,
            $"No sustained rest in the first eight seconds: {particle.GroundContactCount} contacts in ten seconds.");
    }

    public static TheoryData<float, int, bool> GroundBounceClocks
    {
        get
        {
            var cases = new TheoryData<float, int, bool>();
            foreach (float restitution in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.8f, 0.95f })
            {
                foreach (int cadence in new[] { 30, 60, 144 })
                {
                    cases.Add(restitution, cadence, true);
                    cases.Add(restitution, cadence, false);
                }
                cases.Add(restitution, 0, false);
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(GroundBounceClocks))]
    public void GroundBounces_DoNotGainHeightAndSettleUnderGravity(float restitution, int cadence, bool stepped)
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().Restitution = restitution;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -9.8f, 0);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(Vector3.UnitY, Vector3.Zero);
        particle.Lifetime = 35f;
        var random = new ParticleRandom(1);
        float[] variableSteps = [1f / 30, 1f / 120, 1f / 60, 1f / 144];

        float previousPeak = 1f;
        float peak = 0f;
        float? restTime = null;
        int contacts = 0;
        float time = 0f;
        for (int step = 0; time < 30f; step++)
        {
            float dt = cadence == 0 ? variableSteps[step % variableSteps.Length] : 1f / cadence;
            time += dt;
            bool alive = stepped
                ? modules.UpdateStep(ref particle, cadence, ref random, out var contact)
                : modules.Update(ref particle, dt, ref random, out contact);
            Assert.True(alive);

            if (restTime.HasValue)
            {
                Assert.Equal(0, contact.Ordinal);
                Assert.True(particle.Grounded);
                Assert.Equal(0f, particle.Position.Y);
                Assert.Equal(0f, particle.Velocity.Y);
            }
            else if (contact.Ordinal != 0)
            {
                if (contacts > 0)
                {
                    Assert.True(peak <= previousPeak + 1e-6f,
                        $"Rebound {contacts} rose to {peak:R}, above the previous peak {previousPeak:R}.");
                    previousPeak = peak;
                }
                Assert.Equal(++contacts, contact.Ordinal);
                peak = 0f;
                if (particle.Grounded)
                {
                    Assert.Equal(0f, particle.Position.Y);
                    Assert.Equal(0f, particle.Velocity.Y);
                    restTime = time;
                }
            }
            Assert.True(particle.Position.Y >= 0f);
            peak = MathF.Max(peak, particle.Position.Y);
        }

        Assert.True(contacts > 1);
        Assert.True(restTime is <= 25f, $"No sustained rest by 25 seconds ({contacts} contacts by {time:F2} s).");
    }

    [Theory]
    [InlineData(-4f, 0.3125f, -1.5f, 0f)]
    [InlineData(4f, 0.125f, -2f, 0.25f)]
    public void GroundContact_UsesTheMagnitudeOfGravityForTheRestThreshold(
        float gravityY, float initialHeight, float initialVelocityY, float nextHeight)
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, gravityY, 0);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, initialHeight, 0), new Vector3(0, initialVelocityY, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var contact));
        Assert.Equal(1, contact.Ordinal);
        Assert.True(particle.Grounded);
        Assert.Equal(0f, particle.Position.Y);
        Assert.Equal(0f, particle.Velocity.Y);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out contact));
        Assert.Equal(0, contact.Ordinal);
        Assert.Equal(nextHeight == 0f, particle.Grounded);
        Assert.Equal(nextHeight, particle.Position.Y);
    }

    [Theory]
    [InlineData(0.3125f, -1.5f, true, 0f, 0f)]
    [InlineData(0.375f, -2f, false, 0.75f, 0.09375f)]
    public void GroundContact_RestsOnlyAtOrBelowTheVerticalGravitySpeedForTheAdvance(
        float initialHeight, float initialVelocityY, bool grounded, float expectedVelocityY, float expectedHeight)
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(8, -8, 0) * 0.5f;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, initialHeight, 0), new Vector3(0, initialVelocityY, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var contact));

        Assert.Equal(1, contact.Ordinal);
        Assert.Equal(grounded, particle.Grounded);
        Assert.Equal(new Vector3(1, expectedVelocityY, 0), particle.Velocity);
        Assert.Equal(0.25f, particle.Position.X, 5);
        Assert.Equal(expectedHeight, particle.Position.Y, 5);
    }

    [Theory]
    [InlineData(0.46875f, 1f, 0f, true)]
    [InlineData(0f, 1f, 0.0107421875f, false)]
    [InlineData(0.25f, 0.5f, 0.00537109375f, false)]
    public void ExplicitGroundRest_ComparesStoredOutgoingSpeed(float threshold, float scale, float expectedY, bool grounded)
    {
        var definition = WeakBounceDefinition(threshold);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(scale);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 0.4375f * scale, 0), new Vector3(1, -1, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var first));
        Assert.Equal(1, first.Ordinal);
        Assert.Equal(grounded, particle.Grounded);
        Assert.Equal(expectedY, particle.Position.Y);
        Assert.Null(particle.PendingGroundImpactVelocity);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var second));
        Assert.Equal(grounded ? 0 : 2, second.Ordinal);
    }

    [Theory]
    [InlineData(0.0625f, 0.171875f, 0f, true)]
    [InlineData(0.1875f, 0.25f, 0.0048828125f, false)]
    public void ExplicitGroundRest_UsesAnAnalyticalFlightOnlyWhenDiscreteMotionLosesSeparation(
        float height, float expectedX, float expectedY, bool pending)
    {
        var definition = WeakBounceDefinition(0.25f);
        definition.FindModule<GroundModule>().ContactLimit = 2;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, height, 0), new Vector3(1, -1, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var first));
        Assert.Equal(new ParticleGroundContact(new Vector3(height / 2, 0, 0), 1), first);
        Assert.False(particle.Grounded);
        Assert.Equal(new Vector3(expectedX, expectedY, 0), particle.Position);
        Assert.Equal(pending, particle.PendingGroundImpactVelocity.HasValue);
        Assert.False(modules.UpdateStep(ref particle, 4, ref random, out var second));
        Assert.Equal(2, second.Ordinal);
        Assert.Equal(0f, second.Position.Y);
        if (pending)
        {
            Assert.Equal(new Vector3(expectedX, 0, 0), second.Position);
            Assert.Equal(new Vector3(1, -0.28125f, 0), particle.Velocity);
        }
    }

    [Theory]
    [InlineData(-4f, 0f)]
    [InlineData(0f, 0.125f)]
    [InlineData(4f, 0.375f)]
    public void ExplicitGroundRest_TakeoffAtTheStepBoundaryHasNoContactUntilItReturns(float gravityY, float expectedHeight)
    {
        var definition = WeakBounceDefinition(0);
        new ParticleEmitterSettings(definition).Gravity = new Vector3(0, gravityY, 0);
        definition.FindModule<GroundModule>().ContactLimit = 2;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 0.5f, 0), new Vector3(1, -2f - gravityY / 4f, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var first));
        Assert.Equal(new ParticleGroundContact(new Vector3(0.25f, 0, 0), 1), first);
        Assert.Null(particle.PendingGroundImpactVelocity);
        Assert.False(particle.Grounded);
        Assert.Equal(expectedHeight > 0f, modules.UpdateStep(ref particle, 4, ref random, out var second));
        Assert.Equal(expectedHeight, particle.Position.Y);
        Assert.Equal(gravityY < 0f ? new ParticleGroundContact(new Vector3(0.5f, 0, 0), 2) : default, second);
    }

    [Fact]
    public void ExplicitGroundRest_ZeroDisplacementAtTakeoffDoesNotCreateAnImpact()
    {
        var definition = WeakBounceDefinition(0f);
        var curve = new FloatCurve();
        curve.AddKey(0f, 1f);
        curve.AddKey(0.025f, 1f);
        curve.AddKey(0.05f, 0f);
        curve.AddKey(0.075f, 1f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = curve;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 0.5f, 0), new Vector3(1, -1, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var first));
        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var held));
        Assert.Equal(default, held);
        Assert.False(particle.Grounded);
        Assert.Equal(first.Position, particle.Position);
        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out var second));
        Assert.Equal(new ParticleGroundContact(new Vector3(0.5f, 0, 0), 2), second);
    }

    [Fact]
    public void ExplicitGroundRest_DampingAndNextStepDragCannotChangeARetainedImpact()
    {
        var definition = WeakBounceDefinition(0.1f);
        definition.GetOrAddModule<DragModule>().Drag = 0.5f;
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(1, 2, 0);
        definition.FindModule<GroundModule>().ContactLimit = 2;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(new Vector3(0, 0.0625f, 0), new Vector3(1, -1, 0));
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 4, ref random, out _));
        var retainedVelocity = Assert.IsType<Vector3>(particle.PendingGroundImpactVelocity);
        Assert.Equal(0.875f, retainedVelocity.X);
        Assert.Equal(-0.2232143f, retainedVelocity.Y, 6);
        Assert.NotEqual(retainedVelocity.Y, particle.Velocity.Y);
        Vector3 retainedPoint = particle.Position;

        definition.GetOrAddModule<DragModule>().Drag = 4f;
        Assert.False(modules.UpdateStep(ref particle, 4, ref random, out var terminal));
        Assert.Equal(new ParticleGroundContact(retainedPoint, 2), terminal);
        Assert.Equal(retainedVelocity, particle.Velocity);
        Assert.Null(particle.PendingGroundImpactVelocity);
    }

    [Fact]
    public void ExplicitGroundRest_DeferredContactAllocatesNothing()
    {
        var definition = WeakBounceDefinition(0.25f);
        definition.FindModule<GroundModule>().ContactLimit = 2;
        var modules = new ParticleEmitterProgram(definition);
        var random = new ParticleRandom(1);
        Assert.Equal(2, Rebound());
        long before = AllocationWindow.Start();
        int contacts = 0;
        for (int i = 0; i < 100; i++)
        {
            contacts += Rebound();
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0, after - before);
        Assert.Equal(200, contacts);

        int Rebound()
        {
            var particle = GroundParticle(new Vector3(0, 0.0625f, 0), new Vector3(1, -1, 0));
            modules.UpdateStep(ref particle, 4, ref random, out _);
            modules.UpdateStep(ref particle, 4, ref random, out var terminal);
            return terminal.Ordinal;
        }
    }

    private static ParticleEmitterDefinition WeakBounceDefinition(float threshold)
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().RestSpeed = threshold;
        definition.FindModule<GroundModule>().Restitution = 0.25f;
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -4, 0);
        return definition;
    }

    [Fact]
    public void GroundContact_WithAZeroVelocityCurve_WaitsForActualDisplacement()
    {
        var definition = GroundDefinition();
        var curve = new FloatCurve();
        curve.AddKey(0, 0);
        curve.AddKey(0.05f, 0);
        curve.AddKey(0.1f, 1);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = curve;
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(Vector3.Zero, -Vector3.UnitY);
        var random = new ParticleRandom(1);

        Assert.True(modules.UpdateStep(ref particle, 2, ref random, out var stopped));
        Assert.Equal(0, stopped.Ordinal);
        Assert.True(modules.UpdateStep(ref particle, 2, ref random, out var crossing));
        Assert.Equal(new ParticleGroundContact(Vector3.Zero, 1), crossing);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void GroundContactLimit_ReportsTheTerminalPointBeforeDeath_WithoutDrawingJitter(int limit)
    {
        var definition = GroundDefinition();
        definition.FindModule<GroundModule>().ContactLimit = limit;
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.FindModule<GroundModule>().JitterX = new DiscreteFloatRange(-1f, 0.5f, 5);
        definition.FindModule<GroundModule>().JitterY = new DiscreteFloatRange(-4f, 0.5f, 5);
        definition.FindModule<GroundModule>().JitterZ = new DiscreteFloatRange(1f, 0.5f, 5);
        var modules = new ParticleEmitterProgram(definition);
        var particle = GroundParticle(Vector3.UnitY, new Vector3(2, -4, 0));
        var random = new ParticleRandom(42);
        var expectedRandom = random;

        if (limit == 2)
        {
            float x = definition.FindModule<GroundModule>().JitterX.Sample(ref expectedRandom);
            float y = definition.FindModule<GroundModule>().JitterY.Sample(ref expectedRandom);
            float z = definition.FindModule<GroundModule>().JitterZ.Sample(ref expectedRandom);
            Assert.True(modules.Update(ref particle, 0.5f, ref random, out var first));
            Assert.Equal(1, first.Ordinal);
            Assert.Equal(new Vector3(2 + x, MathF.Max(0, 2 + y), z), particle.Velocity);
            Assert.Equal(0f, particle.Velocity.Y);

            particle.Position = Vector3.UnitY;
            particle.Velocity = new Vector3(2, -4, 0);
        }

        Assert.False(modules.Update(ref particle, 0.5f, ref random, out var terminal));
        Assert.Equal(new ParticleGroundContact(new Vector3(0.5f, 0, 0), limit), terminal);
        Assert.Equal(terminal.Position, particle.Position);
        Assert.Equal(expectedRandom.NextFloat01(), random.NextFloat01());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GroundContact_RespectsNaturalExpiry_AndClearsStateWhenTheEmitterReusesASlot(bool stepped)
    {
        var definition = GroundDefinition();
        definition.MaxParticles = 1;
        definition.FindModule<GroundModule>().ContactLimit = 1;
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0, -4, 0));
        var runtime = new ParticleEmitterRuntime(definition)
        {
            WorldMatrix = Matrix.CreateTranslation(0, 0.5f, 0),
        };
        for (int transition = 0; transition < 2; transition++)
        {
            Assert.Equal(1, runtime.Emit(1));
            Assert.Equal(0, runtime.GetParticle(0).GroundContactCount);
            Assert.False(runtime.GetParticle(0).Grounded);
            if (stepped)
            {
                runtime.Step(2);
            }
            else
            {
                runtime.Update(0.5f);
            }
            Assert.Equal(0, runtime.AliveCount);
            Assert.Equal(1, runtime.LastKilledCount);
        }

        var particle = GroundParticle(Vector3.UnitY, new Vector3(0, -4, 0));
        particle.Lifetime = 0.5f;
        var random = new ParticleRandom(1);
        var modules = new ParticleEmitterProgram(definition);
        bool alive = stepped
            ? modules.UpdateStep(ref particle, 2, ref random, out var contact)
            : modules.Update(ref particle, 0.5f, ref random, out contact);
        Assert.False(alive);
        Assert.Equal(0, contact.Ordinal);
        Assert.Equal(Vector3.UnitY, particle.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GroundContact_AfterALongWorldEmissionDelay_UsesTheCurrentWorldPosition(bool stepped)
    {
        var definition = GroundDefinition(2f);
        definition.StartDelay = 30f;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0, CountMin = 1, CountMax = 1 });
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(2, -4, 0));
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.FindModule<GroundModule>().TangentialRetention = 0.5f;
        var runtime = new ParticleEmitterRuntime(definition) { WorldMatrix = Matrix.CreateTranslation(100, 99, 0) };
        runtime.Play();
        int advancesBeforeBirth = stepped ? 60 : 59;
        for (int step = 0; step < advancesBeforeBirth; step++)
        {
            Assert.Equal(0, stepped ? runtime.Step(2) : runtime.Update(0.5f));
        }
        runtime.WorldMatrix = Matrix.CreateTranslation(10, 3, -7);

        Assert.Equal(1, stepped ? runtime.Step(2) : runtime.Update(0.5f));
        if (stepped)
        {
            Assert.Equal(new Vector3(10, 3, -7), runtime.GetParticle(0).Position);
            runtime.WorldMatrix = Matrix.CreateTranslation(-10, 99, 7);
            Assert.Equal(0, runtime.Step(2));
        }
        Assert.Equal(new Vector3(10.75f, 2.5f, -7), runtime.GetParticle(0).Position);
    }

    [Fact]
    public void GroundCollisionWithoutACrossing_MatchesLegacyMotionAndDoesNotConsumeRandomness()
    {
        var baseline = CreateDefinition();
        var candidate = GroundDefinition(-100);
        baseline.SimulationSpace = ParticleSimulationSpace.World;
        foreach (var definition in new[] { baseline, candidate })
        {
            definition.FindModule<ParticleModule>().Speed = new FloatRange(1, 2);
            definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(1, -8, 4) * 1;
            definition.GetOrAddModule<DragModule>().Drag = 0.15f;
            definition.GetOrAddModule<DampingModule>().Damping = new Vector3(2, 0.5f, 1);
        }
        candidate.FindModule<GroundModule>().JitterX = new DiscreteFloatRange(-2, 1, 5);
        var oldRuntime = new ParticleEmitterRuntime(baseline, 79);
        var newRuntime = new ParticleEmitterRuntime(candidate, 79);
        for (int step = 0; step < 4; step++)
        {
            oldRuntime.Emit(1);
            newRuntime.Emit(1);
            oldRuntime.Update(0.25f);
            newRuntime.Update(0.25f);
            Assert.Equal(oldRuntime.Particles, newRuntime.Particles);
        }
    }

    [Fact]
    public void GroundCollision_SamplingAndRecyclingDoNotAllocateDuringPlayback()
    {
        var definition = GroundDefinition();
        definition.MaxParticles = 16;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.125f);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0, -4, 0));
        definition.FindModule<GroundModule>().JitterX = new DiscreteFloatRange(-1, 0.5f, 5);
        var runtime = new ParticleEmitterRuntime(definition) { WorldMatrix = Matrix.CreateTranslation(0, 0.1f, 0) };
        void Playback(int steps)
        {
            for (int step = 0; step < steps; step++)
            {
                runtime.Emit(1);
                runtime.Step(16);
            }
        }

        Playback(64);
        long before = AllocationWindow.Start();
        Playback(256);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1, runtime.AliveCount);
        Assert.Equal(1, runtime.GetParticle(runtime.AliveParticleIndices[0]).GroundContactCount);
    }

    [Fact]
    public void GroundCollisionAlone_UsesVersionThree_AndReturnsToVersionTwoWhenRemoved()
    {
        var asset = new ParticleEffectAsset();
        var definition = GroundDefinition();
        asset.Emitters.Add(definition);
        JObject Save(ParticleEffectAsset value)
        {
            var node = new JObject();
            ParticleEffectAssetJsonWriter.Save(value, node);
            return node;
        }

        var minimal = Save(asset);
        Assert.Equal(3, (int)minimal["version"]!);
        Assert.Equal(3, (int)minimal["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"ground_height":0.0}"""), minimal["emitters"]![0]!["collision"]));
        definition.FindModule<GroundModule>().Restitution = 0.5f;
        definition.FindModule<GroundModule>().TangentialRetention = 0.75f;
        definition.FindModule<GroundModule>().ContactLimit = 2;
        definition.FindModule<GroundModule>().JitterZ = new DiscreteFloatRange(-1, 0.25f, 9);
        var document = Save(asset);
        var loaded = new ParticleEffectAsset();
        loaded.Load(document);
        var collision = Assert.Single(loaded.Emitters).FindModule<GroundModule>();
        Assert.Equal(definition.FindModule<GroundModule>().JitterZ, collision.JitterZ);
        Assert.True(JToken.DeepEquals(document, Save(loaded)));

        document["version"] = 2;
        Assert.Contains("emitters[0].collision", Assert.Throws<Newtonsoft.Json.JsonSerializationException>(
            () => new ParticleEffectAsset().Load(document)).Message);

        loaded.Emitters[0].Modules.RemoveAll(module => module is GroundModule);
        var legacy = Save(loaded);
        Assert.Equal(2, (int)legacy["version"]!);
        Assert.Equal(2, (int)legacy["schema_version"]!);
        Assert.Null(legacy["emitters"]![0]!["collision"]);
        loaded.Load(legacy);
        Assert.Null(Assert.Single(loaded.Emitters).FindModule<GroundModule>());
    }

    [Theory]
    [InlineData("Local", "World simulation space")]
    [InlineData("height", "ground_height")]
    [InlineData("restitution", "restitution")]
    [InlineData("retention", "tangential_retention")]
    [InlineData("limit", "contact_limit")]
    [InlineData("curve", "velocity_over_lifetime")]
    public void InvalidGroundCollision_IsRejectedAtValidationLoadAndRuntimeCreation(string field, string diagnostic)
    {
        var definition = GroundDefinition();
        switch (field)
        {
            case "Local": definition.SimulationSpace = ParticleSimulationSpace.Local; break;
            case "height": definition.FindModule<GroundModule>().GroundHeight = float.PositiveInfinity; break;
            case "restitution": definition.FindModule<GroundModule>().Restitution = -0.1f; break;
            case "retention": definition.FindModule<GroundModule>().TangentialRetention = 1.1f; break;
            case "limit": definition.FindModule<GroundModule>().ContactLimit = -1; break;
            default: definition.GetOrAddModule<SpeedOverLifeModule>().Curve.AddKey(0.5f, -1f); break;
        }
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        Assert.Contains(diagnostic, Assert.Single(asset.Validate()));
        Assert.Contains(diagnostic, Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(definition)).Message);
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        var error = Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => new ParticleEffectAsset().Load(node));
        Assert.Contains("emitters[0].collision", error.Message);
        Assert.Contains(diagnostic, error.Message);
    }

    private static ParticleEmitterDefinition GroundDefinition(float height = 0f)
    {
        var definition = CreateDefinition();
        definition.SimulationSpace = ParticleSimulationSpace.World;
        definition.Modules.Add(new GroundModule { GroundHeight = height });
        return definition;
    }

    private static Particle GroundParticle(Vector3 position, Vector3 velocity)
        => new() { Position = position, Velocity = velocity, Lifetime = 10f };

    [Fact]
    public void Update_Damping_IsAppliedAfterTheMoveOnEachAxis()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(4.0f, 4.0f, 4.0f));
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(2.0f, 0.0f, 0.5f);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(0.5f);
        Particle particle = runtime.GetParticle(0);

        // The move used the speed the particle was born with; only then was the speed damped.
        Assert.Equal(new Vector3(2.0f, 2.0f, 2.0f), particle.Position);
        Assert.Equal(4.0f * MathF.Exp(-1.0f), particle.Velocity.X, 5);
        Assert.Equal(4.0f, particle.Velocity.Y);
        Assert.Equal(4.0f * MathF.Exp(-0.25f), particle.Velocity.Z, 5);
    }

    [Fact]
    public void Damping_IsValidated()
    {
        foreach (Vector3 damping in new[] { new Vector3(-1.0f, 0.0f, 0.0f), new Vector3(0.0f, float.NaN, 0.0f), new Vector3(0.0f, 0.0f, float.PositiveInfinity) })
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(new ParticleEmitterDefinition { Name = "E", Modules = { new RateModule(), new DampingModule { Damping = damping } } });

            Assert.Contains("Emitter 'E' damping must be finite and non-negative on every axis.", asset.Validate());
        }

        var valid = new ParticleEffectAsset();
        valid.Emitters.Add(new ParticleEmitterDefinition { Name = "E", Modules = { new RateModule(), new DampingModule { Damping = new Vector3(2.0f, 0.0f, 0.5f) } } });
        Assert.Empty(valid.Validate());
    }

    [Fact]
    public void Damping_Serialization_IsWrittenOnlyWhenNotZero_AndRoundTrips()
    {
        var plain = new ParticleEffectAsset();
        plain.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var plainNode = new JObject();
        ParticleEffectAssetJsonWriter.Save(plain, plainNode);
        Assert.Null(plainNode["emitters"]![0]!["simulation"]!["damping"]);

        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<DampingModule>().Damping = new Vector3(2.0f, 0.0f, 0.5f);
        asset.Emitters.Add(emitter);
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);

        var loaded = new ParticleEffectAsset();
        loaded.Load(node);
        Assert.Equal(new Vector3(2.0f, 0.0f, 0.5f), loaded.Emitters[0].GetOrAddModule<DampingModule>().Damping);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);
        Assert.True(JToken.DeepEquals(node, again));
    }

    [Fact]
    public void Update_AppliesLifetimeCurvesAndGradient()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(4.0f, 6.0f));
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.FadeOut();
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.Blue);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(1.0f);
        Particle particle = runtime.GetParticle(0);

        Assert.Equal(new Vector2(2.0f, 3.0f), particle.Size);
        Assert.Equal(Color.Blue, particle.Color);
        Assert.Equal(0.5f, particle.Alpha, 5);
    }

    [Fact]
    public void Update_KillsParticlesAtLifetimeEnd()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(0.5f);
        Assert.Equal(1, runtime.AliveCount);

        runtime.Update(0.5f);
        Assert.Equal(0, runtime.AliveCount);
    }

    [Fact]
    public void RuntimeMetrics_TracksEmittedKilledDeadAndMaxAliveCounts()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.MaxParticles = 4;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.5f);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        var runtime = new ParticleRuntimeInstance(asset);

        runtime.Emit(2);

        Assert.Equal(4, runtime.Metrics.Capacity);
        Assert.Equal(2, runtime.Metrics.AliveCount);
        Assert.Equal(2, runtime.Metrics.DeadCount);
        Assert.Equal(2, runtime.Metrics.LastEmittedCount);
        Assert.Equal(0, runtime.Metrics.LastKilledCount);
        Assert.Equal(2, runtime.Metrics.MaxAliveCountReached);
        Assert.False(runtime.Metrics.MaxReached);

        runtime.Update(0.5f);

        Assert.Equal(0, runtime.Metrics.AliveCount);
        Assert.Equal(4, runtime.Metrics.DeadCount);
        Assert.Equal(0, runtime.Metrics.LastEmittedCount);
        Assert.Equal(2, runtime.Metrics.LastKilledCount);
        Assert.Equal(2, runtime.Metrics.MaxAliveCountReached);
        Assert.True(runtime.Metrics.SimulationCpuMilliseconds >= 0.0);
    }

    [Fact]
    public void RuntimeMetrics_ReportsMaxReachedWhenEmitterIsAtCapacity()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.MaxParticles = 2;
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        var runtime = new ParticleRuntimeInstance(asset);

        runtime.Emit(3);

        Assert.Equal(2, runtime.Metrics.AliveCount);
        Assert.Equal(0, runtime.Metrics.DeadCount);
        Assert.Equal(2, runtime.Metrics.LastEmittedCount);
        Assert.True(runtime.Metrics.MaxReached);
    }

    [Fact]
    public void Update_DoesNotSimulateWhilePaused()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2.0f);
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);
        runtime.Play();
        runtime.Pause();

        runtime.Update(1.0f);

        Assert.Equal(0.0f, runtime.GetParticle(0).Age);
        Assert.Equal(Vector3.Zero, runtime.GetParticle(0).Position);
    }

    private static ParticleEmitterDefinition CreateDefinition()
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 8,
        };

        definition.GetOrAddModule<RateModule>().Rate = 0.0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        return definition;
    }
}

/// <summary>One particle through the passes of an emitter, as a step of the runtime runs it over all of them.</summary>
internal static class ParticleEmitterProgramTestExtensions
{
    [ThreadStatic]
    private static Particle[] _particles;

    private static readonly int[] FirstSlot = [0];

    public static bool Update(this ParticleEmitterProgram program, ref Particle particle, float elapsedSeconds, ref ParticleRandom random,
        out ParticleGroundContact contact)
        => Run(program, ref particle, elapsedSeconds, 0, ref random, out contact);

    public static bool UpdateStep(this ParticleEmitterProgram program, ref Particle particle, int stepsPerSecond, ref ParticleRandom random,
        out ParticleGroundContact contact)
        => Run(program, ref particle, 1.0f / stepsPerSecond, stepsPerSecond, ref random, out contact);

    private static bool Run(ParticleEmitterProgram program, ref Particle particle, float elapsedSeconds, int stepsPerSecond,
        ref ParticleRandom random, out ParticleGroundContact contact)
    {
        // Kept, so that the allocation tests measure the runtime only.
        Particle[] particles = _particles ??= new Particle[1];
        particles[0] = particle;
        ReadOnlySpan<int> indices = FirstSlot;
        program.Accumulate(particles, indices, elapsedSeconds, stepsPerSecond);
        bool alive = stepsPerSecond > 0
            ? program.AdvanceStep(ref particles[0], 0, stepsPerSecond, ref random, out contact)
            : program.Advance(ref particles[0], 0, elapsedSeconds, ref random, out contact);
        if (alive)
        {
            program.Finish(particles, indices, elapsedSeconds, stepsPerSecond);
        }

        particle = particles[0];
        return alive;
    }
}
