using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The own rotation of mesh particles (ADR-0408).</summary>
public sealed class ParticleMeshRotationTests
{
    internal static ParticleEmitterDefinition Definition(ParticleSimulationSpace space = ParticleSimulationSpace.World, int capacity = 8)
    {
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Debris", Duration = 100f, MaxParticles = capacity };
        definition.GetOrAddModule<RateModule>().Rate = 0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        definition.SimulationSpace = space;
        definition.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        definition.FindModule<DrawModule>().ModelAssetId = new Guid("9362ae40-4662-4088-b112-b986ad9fa1d0");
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
    internal static Quaternion Drawn(ParticleEmitterRuntime runtime, int index = 0, Quaternion? camera = null)
    {
        bool local = runtime.Definition.SimulationSpace == ParticleSimulationSpace.Local;
        return ParticleMeshMotion.GetOrientation(in runtime.MeshStates[index], in runtime.GetParticle(index), runtime.Definition.FindModule<DrawModule>().MeshAlignment, local,
            ParticleMeshResources.EmitterOrientation(runtime.WorldMatrix), runtime.Headings?[index].GetWorldDirection(local, runtime.WorldMatrix) ?? default,
            camera ?? Quaternion.Identity);
    }

    internal static void Same(Quaternion expected, Quaternion actual, float tolerance = 1e-4f)
        => Assert.True(1f - MathF.Abs(Quaternion.Dot(expected, actual)) < tolerance * tolerance + 1e-6f, $"expected {expected}, got {actual}");

    private static Quaternion Around(Vector3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, MathHelper.ToRadians(degrees));

    [Theory]
    [CombinatorialCadences]
    public void AConstantRate_TurnsByTheSameAngle_AtAnyCadence(int cadence, bool stepped, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Definition(space);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(90, 0, 0);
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
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(0, 108, 144);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.FadeOut();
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
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2.01f);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(0, 0, 180);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.FadeOut();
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
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(0, 100, 0);
        definition.GetOrAddModule<MeshRotationModule>().AngularDamping = 2f;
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
        definition.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(30f, 1f, 1);
        definition.GetOrAddModule<MeshRotationModule>().RotationDegrees = Constant(20, 40, 60);
        Matrix emitter = Matrix.CreateScale(1, 3, 2) * Matrix.CreateRotationX(0.7f) * Matrix.CreateTranslation(1, 2, 3);
        Quaternion own = Quaternion.Concatenate(Around(Vector3.UnitY, 30f), Quaternion.Concatenate(Around(Vector3.UnitZ, 60f),
            Quaternion.Concatenate(Around(Vector3.UnitX, 20f), Around(Vector3.UnitY, 40f))));
        ParticleEmitterRuntime runtime = Born(definition, emitter);
        Same(Quaternion.Concatenate(own, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f)), Drawn(runtime));

        // A World particle keeps the emitter of its birth, a Local one follows it.
        runtime.WorldMatrix = Matrix.Identity;
        Same(Quaternion.Concatenate(own, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f)), Drawn(runtime));
        definition.SimulationSpace = ParticleSimulationSpace.Local;
        runtime = Born(definition, emitter);
        runtime.WorldMatrix = Matrix.Identity;
        Same(own, Drawn(runtime));
    }

    [Fact]
    public void OnlyAnAxisWithARange_DrawsANumber_AfterTheForces()
    {
        ParticleEmitterDefinition plain = Definition();
        plain.Modules.Add(new AttractionModule { Strength = new FloatRange(1f, 2f) });
        ParticleEmitterRuntime without = Born(plain);
        Assert.Null(without.MeshStates);
        plain.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(10, 20, 30);
        ParticleEmitterRuntime constant = Born(plain);
        Assert.Equal(without.RandomState, constant.RandomState);

        plain.GetOrAddModule<MeshRotationModule>().RotationDegrees = new Vector3Range(new Vector3(0, -5, 0), new Vector3(0, 5, 0));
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
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100f);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(400, 0, 0);
        definition.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -10, 0);
        definition.Modules.Add(new GroundModule { Restitution = restitution, RestSpeed = restSpeed, AngularRetention = 0.5f });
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
        definition.FindModule<GroundModule>().AngularRetention = 1f;
        definition.FindModule<GroundModule>().ContactLimit = 3;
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

    private static Vector3 Front(ParticleEmitterRuntime runtime) => Vector3.Transform(Vector3.Forward, Drawn(runtime));

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-3f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    [Theory]
    [CombinatorialCadences]
    public void AlongTheVelocity_TheFrontIsTangentToAnOrbit_FromTheBirth(int cadence, bool stepped, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Definition(space);
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        definition.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        definition.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90, 0, 0);
        definition.Modules.Add(new OrbitModule { Strength = FloatRange.Constant(200f) });
        var center = new Vector3(5, 1, -2);
        ParticleEmitterRuntime runtime = Born(definition, Matrix.CreateRotationY(1f) * Matrix.CreateTranslation(center));
        for (int step = 0; step <= cadence; step++)
        {
            Vector3 place = runtime.GetParticle(0).Position;
            Vector3 offset = space == ParticleSimulationSpace.Local ? Vector3.TransformNormal(place, runtime.WorldMatrix) : place - center;
            Near(Vector3.Normalize(Vector3.Cross(Vector3.Up, offset)), Front(runtime));
            Near(Vector3.Up, Vector3.Transform(Vector3.Up, Drawn(runtime)));
            Advance(runtime, cadence, stepped);
        }
    }

    [Fact]
    public void AlongTheVelocity_TheRadialForceCounts_AndAStoppedParticleKeepsItsLastDirection()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Constant(0, 0, 3);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.FadeOut();
        ParticleEmitterRuntime runtime = Born(definition);
        Near(Vector3.UnitZ, Front(runtime));
        // The curve is at 0 from the half of the life: the particle stops there.
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = new FloatCurve();
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve.AddKey(0.5f, 0f);
        runtime.Step(10);
        Assert.Equal(Vector3.Zero, runtime.Headings[0].Velocity);
        Near(Vector3.UnitZ, Front(runtime));

        definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.Modules.Add(new RadialModule { Center = new Vector3(-1, 0, 0) });
        runtime = Born(definition);
        Near(Vector3.UnitX, Front(runtime));
        Near(Vector3.UnitX, runtime.Headings[0].Velocity);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AlongTheVelocity_StraightUpOrDown_TheOrientationIsDefined(float side)
    {
        ParticleEmitterDefinition definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Constant(0, side, 0);
        ParticleEmitterRuntime runtime = Born(definition);
        runtime.Step(30);
        Quaternion drawn = Drawn(runtime);
        Assert.Equal(1f, drawn.Length(), 1e-4f);
        Near(new Vector3(0, side, 0), Front(runtime));
        Near(Vector3.UnitX, Vector3.Transform(Vector3.UnitX, drawn));
    }

    [Fact]
    public void WithoutAnySpeed_TheDirectionOfTheEmission_IsUsed()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90, 0, 0);
        Near(Vector3.UnitZ, Front(Born(definition)));
        Near(Vector3.UnitX, Front(Born(definition, Matrix.CreateRotationY(MathHelper.PiOver2))));
    }

    [Fact]
    public void AChildOfAnEvent_MovesFromThePlaceOfTheEvent()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.Modules.Add(new OrbitModule { Strength = FloatRange.Constant(90f) });
        var runtime = new ParticleEmitterRuntime(definition);
        Assert.Equal(1, runtime.EmitAtEvent(new Vector3(2, 0, 0), 1));
        Near(new Vector3(0, 0, -1), Front(runtime));
    }

    [Fact]
    public void TheOwnRotation_IsInTheAxesOfTheAlignment_AndEachViewHasItsCamera()
    {
        ParticleEmitterDefinition definition = Definition();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.CameraPlane;
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(0, 0, 90);
        ParticleEmitterRuntime runtime = Born(definition, Matrix.CreateRotationX(1f));
        for (int step = 0; step < 30; step++)
        {
            runtime.Step(30);
        }

        foreach (Vector3 eye in new[] { new Vector3(0, 0, 5), new Vector3(5, 3, 1) })
        {
            Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);
            Quaternion camera = new RenderFrame(view, Matrix.Identity, eye, default).CameraRotation;
            Quaternion drawn = Drawn(runtime, camera: camera);
            // The back of the model faces the camera; a quarter of a turn about that line puts its top on the left of the view.
            Near(Vector3.UnitZ, Vector3.TransformNormal(Vector3.Transform(Vector3.UnitZ, drawn), view));
            Near(-Vector3.UnitX, Vector3.TransformNormal(Vector3.Transform(Vector3.UnitY, drawn), view));
        }
    }

    [Fact]
    public void ASnapshot_KeepsTheRotationOfItsStep()
    {
        ParticleEffectAsset asset = new();
        asset.Emitters.Add(Definition());
        asset.Emitters[0].GetOrAddModule<MeshRotationModule>().AngularVelocity = Constant(90, 0, 0);
        asset.Emitters[0].FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        asset.Emitters[0].GetOrAddModule<GravityModule>().Acceleration = Vector3.One;
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        var instance = new ParticleRuntimeInstance(asset);
        instance.Emitters[0].Emit(1);
        instance.Emitters[0].Step(30);
        var snapshot = new ParticleRenderSnapshot(instance);
        snapshot.Capture(instance);
        Quaternion kept = instance.Emitters[0].MeshStates[0].Spin;
        Vector3 velocity = instance.Emitters[0].Headings[0].Velocity;
        instance.Emitters[0].Step(30);
        Assert.Equal(kept, snapshot.MeshStates(0)[0].Spin);
        Assert.NotEqual(kept, instance.Emitters[0].MeshStates[0].Spin);
        Assert.Equal(velocity, snapshot.Headings(0)[0].Velocity);
        Assert.NotEqual(velocity, instance.Emitters[0].Headings[0].Velocity);
        Assert.Null(snapshot.MeshStates(1));
        Assert.Null(snapshot.Headings(1));
    }

    [Fact]
    public void AStep_AllocatesNothing()
    {
        ParticleEmitterDefinition definition = Definition(capacity: 256);
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100f);
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocity = new Vector3Range(new Vector3(-90), new Vector3(90));
        definition.GetOrAddModule<MeshRotationModule>().AngularDamping = 0.1f;
        definition.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.EaseOut();
        definition.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        definition.Modules.Add(new OrbitModule { Strength = new FloatRange(10f, 90f) });
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(256);
        runtime.Step(60);
        long before = AllocationWindow.Start();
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
