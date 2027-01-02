using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleSubEmitterTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BirthAndBothContactsSpawnAtTheEventPointWithoutAdvancingNewChildren(bool stepped, bool targetFirst)
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 2);
        AddGround(source, limit: 2);
        source.SubEmitters.Add(new(ParticleEventKind.Contact, target.EmitterId, 1));
        source.SubEmitters.Add(new(ParticleEventKind.Death, target.EmitterId, 1));
        source.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst());
        target.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Box;
        target.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(3, 0, 0));
        if (targetFirst)
        {
            asset.Emitters.Reverse();
        }

        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0, 1, 0) };
        var parent = instance.Emitters[targetFirst ? 1 : 0];
        var children = instance.Emitters[targetFirst ? 0 : 1];
        int Advance() => stepped ? instance.Step(2) : instance.Update(0.5f);
        instance.Play();

        Assert.Equal(stepped ? 3 : 4, Advance());
        Assert.Equal(1, parent.AliveCount);
        AssertChild(children, 0, Vector3.UnitY, new Vector3(3, 0, 0));
        AssertChild(children, 1, Vector3.UnitY, new Vector3(3, 0, 0));
        if (stepped)
        {
            Assert.Equal(1, Advance());
            Assert.Equal(0.5f, Child(children, 0).Age);
        }
        Assert.Equal(3, children.AliveCount);
        AssertChild(children, 2, Vector3.UnitX, new Vector3(3, 0, 0));
        Assert.Equal(1, Child(parent, 0).GroundContactCount);

        Assert.Equal(0, Advance());
        Assert.Equal(0, Advance());
        Assert.Equal(2, Advance());
        Assert.Equal(0, parent.AliveCount);
        Assert.Equal(1, parent.LastKilledCount);
        Assert.Equal(5, children.AliveCount);
        AssertChild(children, 3, new Vector3(4, 0, 0), new Vector3(3, 0, 0));
        AssertChild(children, 4, new Vector3(4, 0, 0), new Vector3(3, 0, 0));
        Assert.Equal(2, children.LastEmittedCount);
        Assert.True(children.HasBounds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContactChildrenUseTheIntersectionNotTheParentsReboundEndpoint(bool stepped)
    {
        var (asset, source, _) = CreateEffect(ParticleEventKind.Contact, 1);
        AddGround(source, limit: 0);
        source.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1, -2, 0));
        source.FindModule<GroundModule>().Restitution = 0.5f;
        source.FindModule<GroundModule>().TangentialRetention = 0.5f;
        var runtime = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0, 0.75f, 0) };

        Assert.Equal(1, runtime.Emit(1));
        Assert.Equal(1, stepped ? runtime.Step(2) : runtime.Update(0.5f));
        Assert.Equal(new Vector3(0.375f, 0.1875f, 0), Child(runtime.Emitters[0], 0).Position);
        AssertChild(runtime.Emitters[1], 0, new Vector3(0.25f, 0, 0), Vector3.Zero);
    }

    [Theory]
    [InlineData(false, 0.4375f, 0.266369f)]
    [InlineData(true, 0.4375f, 0.266369f)]
    [InlineData(false, 0.0625f, 0.171875f)]
    [InlineData(true, 0.0625f, 0.171875f)]
    public void ExplicitGroundRest_WeakBounceSpawnsChildrenAtBothContacts(bool stepped, float height, float secondX)
    {
        var (asset, source, _) = CreateEffect(ParticleEventKind.Contact, 1);
        AddGround(source, limit: 2);
        source.FindModule<GroundModule>().RestSpeed = 0.25f;
        source.FindModule<GroundModule>().Restitution = 0.25f;
        new ParticleEmitterSettings(source).Gravity = new Vector3(0, -4, 0);
        source.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1, -1, 0));
        var runtime = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(0, height, 0) };
        var parent = runtime.Emitters[0];
        var children = runtime.Emitters[1];
        int Advance() => stepped ? runtime.Step(4) : runtime.Update(0.25f);

        Assert.Equal(1, runtime.Emit(1));
        Assert.Equal(1, Advance());
        AssertChild(children, 0, new Vector3(height / 2, 0, 0), Vector3.Zero);
        Assert.Equal(1, Child(parent, 0).GroundContactCount);

        Assert.Equal(1, Advance());
        Assert.Equal(0, parent.AliveCount);
        Assert.Equal(1, parent.LastKilledCount);
        Assert.Equal(secondX, Child(children, 1).Position.X, 5);
        AssertChild(children, 1, new Vector3(Child(children, 1).Position.X, 0, 0), Vector3.Zero);
        Assert.Equal(0, Advance());
    }

    [Fact]
    public void ExplicitGroundRest_ExpiryDiscardsThePendingReturnBeforeTheSlotIsReused()
    {
        var (_, source, _) = CreateEffect(ParticleEventKind.Contact, 1);
        AddGround(source, limit: 2);
        source.MaxParticles = 1;
        source.FindModule<GroundModule>().RestSpeed = 0.25f;
        source.FindModule<GroundModule>().Restitution = 0.25f;
        new ParticleEmitterSettings(source).Gravity = new Vector3(0, -4, 0);
        source.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1, -1, 0));
        source.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.5f);
        var captured = new ParticleEventBuffer(1);
        var emitter = new ParticleEmitterRuntime(source)
        {
            WorldMatrix = Matrix.CreateTranslation(0, 0.0625f, 0),
            CapturedEvents = captured,
        };

        Assert.Equal(1, emitter.Emit(1));
        emitter.Step(4);
        Assert.Equal(1, captured.Events[^1].ContactOrdinal);
        Assert.NotNull(Child(emitter, 0).PendingGroundImpactVelocity);
        captured.Clear();
        emitter.Step(4);
        Assert.Equal(new ParticleEvent(ParticleEventKind.Death, new Vector3(0.171875f, 0, 0), DeathCause: ParticleDeathCause.Lifetime),
            Assert.Single(captured.Events.ToArray()));
        Assert.Equal(1, emitter.Emit(1));
        Assert.Null(Child(emitter, 0).PendingGroundImpactVelocity);
    }

    [Fact]
    public void BirthFromALocalSourceUsesItsWorldPosition()
    {
        var (asset, source, _) = CreateEffect(ParticleEventKind.Birth, 1);
        source.SimulationSpace = ParticleSimulationSpace.Local;
        var runtime = new ParticleRuntimeInstance(asset)
        {
            WorldMatrix = Matrix.CreateScale(2f) * Matrix.CreateTranslation(5, 1, 3),
        };

        Assert.Equal(2, runtime.Emit(1));
        Assert.Equal(Vector3.Zero, Child(runtime.Emitters[0], 0).Position);
        AssertChild(runtime.Emitters[1], 0, new Vector3(5, 1, 3), Vector3.Zero);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayingTargetDoesNotEmitItsAuthoredRateOrBurstDuringElapsedPlayback(bool emissionOnly)
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 3);
        source.GetOrAddModule<RateModule>().Rate = 8f;
        target.GetOrAddModule<RateModule>().Rate = 80f;
        target.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { CountMin = 5, CountMax = 5 });
        var runtime = new ParticleRuntimeInstance(asset);
        runtime.Play();
        var children = runtime.Emitters[1];

        int born = emissionOnly ? runtime.UpdateEmission(0.25f) : runtime.Update(0.25f);

        Assert.Equal(8, born);
        Assert.Equal(6, children.AliveCount);
        Assert.Equal(0f, children.PlaybackTime);
        AssertChild(children, 5, Vector3.Zero, Vector3.Zero);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NaturalDeathUsesTheLastPositionInWorldAndClearingDoesNotDispatchDeath(bool stepped)
    {
        var (asset, source, _) = CreateEffect(ParticleEventKind.Death, 1);
        source.SimulationSpace = ParticleSimulationSpace.Local;
        source.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.75f);
        source.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(2, 0, 0));
        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(10, 2, 3) };
        int Advance() => stepped ? instance.Step(4) : instance.Update(0.25f);

        Assert.Equal(1, instance.Emit(1));
        Assert.Equal(0, Advance());
        Assert.Equal(0, Advance());
        instance.WorldMatrix = Matrix.CreateTranslation(20, 2, 3);
        Assert.Equal(1, Advance());
        Assert.Equal(0, instance.Emitters[0].AliveCount);
        AssertChild(instance.Emitters[1], 0, new Vector3(21, 2, 3), Vector3.Zero);
        Assert.True(instance.IsAlive);

        Assert.Equal(1, instance.Emit(1));
        instance.Stop(clearParticles: true);
        Assert.Equal(0, Advance());
        Assert.Equal(0, instance.AliveCount);
        Assert.False(instance.IsAlive);
        Assert.Equal(1, instance.Emit(1));
        instance.Clear();
        Assert.Equal(0, Advance());
        Assert.Equal(0, instance.AliveCount);
    }

    [Fact]
    public void EventRecordsKeepTheirOrdinalAndCauseBeforeARecycledSlotIsReused()
    {
        var (_, source, _) = CreateEffect(ParticleEventKind.Death, 1);
        AddGround(source, limit: 1);
        var captured = new ParticleEventBuffer(1);
        source.MaxParticles = 1;
        var emitter = new ParticleEmitterRuntime(source)
        {
            WorldMatrix = Matrix.CreateTranslation(0, 1, 0),
            CapturedEvents = captured,
        };
        Assert.Equal(1, emitter.Emit(1));
        Assert.Equal(0, emitter.Update(0.5f));
        ParticleEvent[] terminal = captured.Events.ToArray();
        Assert.Equal(new ParticleEvent(ParticleEventKind.Birth, Vector3.UnitY), terminal[0]);
        Assert.Equal(new ParticleEvent(ParticleEventKind.Contact, Vector3.UnitX, 1), terminal[1]);
        Assert.Equal(new ParticleEvent(ParticleEventKind.Death, Vector3.UnitX, DeathCause: ParticleDeathCause.Contact), terminal[2]);
        Assert.Equal(3, terminal.Length);

        captured.Clear();
        source.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.25f);
        emitter.WorldMatrix = Matrix.CreateTranslation(7, 9, 0);
        Assert.Equal(1, emitter.Emit(1));
        Assert.Equal(0, emitter.Step(4));
        Assert.Equal(new ParticleEvent(ParticleEventKind.Death, new Vector3(7, 9, 0), DeathCause: ParticleDeathCause.Lifetime),
            captured.Events[1]);
        Assert.Equal(2, captured.Events.Length);
        Assert.Equal(Vector3.UnitX, terminal[1].Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmissionOnlyCallsDrainBirthsButNeverRunTargetRatesBurstsOrClocks(bool updateEmission)
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 2);
        source.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.5f });
        target.GetOrAddModule<RateModule>().Rate = 50f;
        target.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.5f, CountMin = 4, CountMax = 4 });
        var instance = new ParticleRuntimeInstance(asset) { WorldMatrix = Matrix.CreateTranslation(1, 2, 3) };
        instance.Play();
        instance.AdvancePlayback(0.25f);
        Assert.Equal(0, instance.AliveCount);
        Assert.Equal(0.25f, instance.Emitters[0].PlaybackTime);
        Assert.Equal(0f, instance.Emitters[1].PlaybackTime);

        Assert.Equal(3, updateEmission ? instance.UpdateEmission(0.25f) : instance.Emit(1));
        Assert.Equal(1, instance.Emitters[0].AliveCount);
        Assert.Equal(0f, Child(instance.Emitters[0], 0).Age);
        Assert.Equal(2, instance.Emitters[1].AliveCount);
        AssertChild(instance.Emitters[1], 0, new Vector3(1, 2, 3), Vector3.Zero);
        AssertChild(instance.Emitters[1], 1, new Vector3(1, 2, 3), Vector3.Zero);
        Assert.True(instance.HasBounds);

        instance.AdvancePlayback(1f);
        Assert.Equal(3, instance.AliveCount);
        Assert.Equal(0, instance.UpdateEmission(0.125f));
        Assert.Equal(0, instance.Update(0.125f));
        Assert.Equal(2, instance.Emitters[1].AliveCount);
        Assert.Equal(0f, instance.Emitters[1].PlaybackTime);
    }

    [Fact]
    public void FullTargetKeepsEarlierBirthsInSourceOrderAndCountsAllRefusalsWithoutAllocating()
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Death, 2);
        var second = CreateEmitter();
        second.SubEmitters.Add(new(ParticleEventKind.Death, target.EmitterId, int.MaxValue));
        asset.Emitters.Insert(1, second);
        source.FindModule<ParticleModule>().Lifetime = second.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.25f);
        target.MaxParticles = 3;
        var instance = new ParticleRuntimeInstance(asset);
        var children = instance.Emitters[2];

        void Playback()
        {
            instance.Emit(1);
            Child(instance.Emitters[0], 0).Position = new Vector3(1, 0, 0);
            Child(instance.Emitters[1], 0).Position = new Vector3(2, 0, 0);
            instance.Step(4);
        }
        Playback();
        Assert.Equal(3, children.AliveCount);
        Assert.Equal(1f, Child(children, 0).Position.X);
        Assert.Equal(1f, Child(children, 1).Position.X);
        Assert.Equal(2f, Child(children, 2).Position.X);
        Assert.Equal(int.MaxValue - 1L, instance.RejectedSubEmitterBirthCount);
        Playback();
        Assert.Equal(3, children.AliveCount);
        Assert.Equal(0.25f, Child(children, 0).Age);
        Assert.Equal(2f, Child(children, 2).Position.X);
        Assert.Equal(2L * int.MaxValue + 1L, instance.RejectedSubEmitterBirthCount);
        instance.Restart();
        Assert.Equal(0, instance.RejectedSubEmitterBirthCount);
        Playback();
        Assert.Equal(2f, Child(children, 2).Position.X);
        Assert.Equal(int.MaxValue - 1L, instance.RejectedSubEmitterBirthCount);

        for (int index = 0; index < 64; index++)
        {
            instance.Restart();
            Playback();
        }
        long before = AllocationWindow.Start();
        for (int index = 0; index < 256; index++)
        {
            instance.Restart();
            Playback();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void RestartAndReplayRecreateTheSameEventChildrenEvenAfterTheSourceStops()
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 1);
        source.Looping = false;
        source.Duration = 0.25f;
        source.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.25f);
        source.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst());
        target.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.25f);
        target.GetOrAddModule<AddVelocityModule>().XGrid = new DiscreteFloatRange(-2, 0.5f, 9);
        var instance = new ParticleRuntimeInstance(asset, 109u);
        instance.Play();
        Assert.Equal(2, instance.Step(4));
        Vector3 birthVelocity = Child(instance.Emitters[1], 0).Velocity;
        Assert.Equal(0, instance.Step(4));
        Assert.Equal(ParticlePlaybackState.Stopped, instance.PlaybackState);
        Assert.Equal(0, instance.Emitters[0].AliveCount);
        Assert.True(instance.IsAlive);
        Assert.Equal(0.25f, Child(instance.Emitters[1], 0).Age);
        Vector3 afterOneStep = Child(instance.Emitters[1], 0).Position;
        for (int step = 0; step < 4; step++)
        {
            Assert.Equal(0, instance.Step(4));
        }
        Assert.False(instance.IsAlive);
        instance.Restart();
        Assert.Equal(2, instance.Step(4));
        Assert.Equal(birthVelocity, Child(instance.Emitters[1], 0).Velocity);
        Assert.Equal(0, instance.Step(4));
        Assert.Equal(afterOneStep, Child(instance.Emitters[1], 0).Position);
        Assert.Equal(0.25f, Child(instance.Emitters[1], 0).Age);
    }

    [Fact]
    public void SubEmissionIsWrittenAndReferencesSurviveRenamingAndReordering()
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 2);
        var unrelated = CreateEmitter();
        asset.Emitters.Add(unrelated);
        source.Name = "Renamed";
        asset.Emitters.Reverse();
        JObject document = Save(asset);
        Assert.Equal(ParticleEffectAsset.ModuleStackVersion, (int)document["version"]!);
        Assert.Equal(ParticleEffectAsset.ModuleStackVersion, (int)document["schema_version"]!);
        Assert.Null(document["emitters"]![0]!["emitter_id"]);
        Assert.Equal(target.EmitterId.ToString(), (string)document["emitters"]![1]!["emitter_id"]);
        Assert.Equal(source.EmitterId.ToString(), (string)document["emitters"]![2]!["emitter_id"]);
        Assert.Equal(target.EmitterId.ToString(), (string)document["emitters"]![2]!["subemitters"]![0]!["target_emitter_id"]);

        var loaded = new ParticleEffectAsset();
        loaded.Load(document);
        Assert.True(JToken.DeepEquals(document, Save(loaded)));
        var instance = new ParticleRuntimeInstance(loaded);
        Assert.Equal(4, instance.Emit(1));
        Assert.Equal(2, instance.Emitters[1].AliveCount);

        var older = new JObject();
        FixedGroupParticleDocument.Save(loaded, older);
        older["version"] = 2;
        Assert.Contains("sub-emission requires particle version 3",
            Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(older)).Message);

        loaded.Emitters[2].SubEmitters.Clear();
        Assert.All(Save(loaded)["emitters"]!, emitter =>
        {
            Assert.Null(emitter["emitter_id"]);
            Assert.Null(emitter["subemitters"]);
        });
    }

    [Theory]
    [InlineData("missing", "unknown emitter identifier")]
    [InlineData("self", "cannot target itself")]
    [InlineData("chain", "cannot also be a sub-emitter source")]
    [InlineData("local", "requires World simulation space")]
    [InlineData("id", "requires a non-empty identifier")]
    [InlineData("duplicate", "duplicate emitter identifier")]
    [InlineData("count", ".count")]
    [InlineData("event", ".event")]
    public void InvalidRoutesAreRejectedAtValidationLoadAndRuntime(string invalid, string diagnostic)
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 2);
        var original = source.SubEmitters[0];
        switch (invalid)
        {
            case "missing": source.SubEmitters[0] = original with { TargetEmitterId = Guid.NewGuid() }; break;
            case "self": source.SubEmitters[0] = original with { TargetEmitterId = source.EmitterId }; break;
            case "chain":
                var third = CreateEmitter();
                target.SubEmitters.Add(new(ParticleEventKind.Death, third.EmitterId, 1));
                asset.Emitters.Add(third);
                break;
            case "local": target.SimulationSpace = ParticleSimulationSpace.Local; break;
            case "id": source.EmitterId = Guid.Empty; break;
            case "duplicate": source.EmitterId = target.EmitterId; break;
            case "count": source.SubEmitters[0] = original with { Count = 0 }; break;
            case "event": source.SubEmitters[0] = original with { Event = (ParticleEventKind)99 }; break;
        }
        Assert.Contains(diagnostic, Assert.Single(asset.Validate()));
        Assert.Contains(diagnostic, Assert.Throws<ArgumentException>(() => new ParticleRuntimeInstance(asset)).Message);
        Assert.Contains(diagnostic, Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(Save(asset))).Message);
    }

    [Fact]
    public void ADisabledTargetEmitsNothingWhenCalled_AndRefusesNoBirth()
    {
        var (asset, source, target) = CreateEffect(ParticleEventKind.Birth, 2);
        target.Enabled = false;
        var instance = new ParticleRuntimeInstance(asset);

        instance.Play();
        int emittedCount = instance.Emit(1);

        Assert.Equal(1, emittedCount);
        Assert.Equal(0, instance.Emitters[1].AliveCount);
        Assert.Equal(0, instance.RejectedSubEmitterBirthCount);
    }

    private static (ParticleEffectAsset Asset, ParticleEmitterDefinition Source, ParticleEmitterDefinition Target) CreateEffect(
        ParticleEventKind kind, int count)
    {
        var source = CreateEmitter();
        var target = CreateEmitter();
        source.SubEmitters.Add(new(kind, target.EmitterId, count));
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(source);
        asset.Emitters.Add(target);
        return (asset, source, target);
    }

    private static ParticleEmitterDefinition CreateEmitter()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = Guid.NewGuid(), MaxParticles = 16 };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(20f);
        return emitter;
    }

    private static void AddGround(ParticleEmitterDefinition source, int limit)
    {
        source.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(2, -1, 0));
        source.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -2, 0) * 1;
        source.Modules.Add(new GroundModule { Restitution = 1, ContactLimit = limit });
    }

    private static ref Particle Child(ParticleEmitterRuntime emitter, int slot)
        => ref emitter.GetParticle(emitter.AliveParticleIndices[slot]);

    private static void AssertChild(ParticleEmitterRuntime emitter, int slot, Vector3 position, Vector3 velocity)
    {
        Particle particle = Child(emitter, slot);
        Assert.Equal(position, particle.Position);
        Assert.Equal(velocity, particle.Velocity);
        Assert.Equal(0f, particle.Age);
        Assert.Equal(0, particle.AgeSteps);
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, document);
        return document;
    }
}
