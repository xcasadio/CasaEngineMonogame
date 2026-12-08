using CasaEngine.EditorServices;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Audio.Spatial;

/// <summary>
/// The audio of a shifted group (<c>World.ShiftEntities</c>, ADR-0290, decision D10): the listener and the spatial voices of the
/// shifted entities keep a continuous velocity (the jump of the origin is not a speed, so no Doppler spike), the sources that are
/// not shifted measure their speed relative to the listener without that jump, and the attenuation stays the one of the distance.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AudioServiceEntityShiftTests
{
    private const float SpeedOfSound = 343.3f;
    private const float Speed = 34.33f;
    private const float Approach = SpeedOfSound / (SpeedOfSound - Speed);
    private const float ListenerApproach = 1f + (Speed / SpeedOfSound);

    private static readonly NumericsVector3 Far = new(0f, 0f, -100f);

    /// <summary>The offset of the shifts: along Z, so that the direction between the listener and a source stays the same.</summary>
    private static readonly Vector3 AlongZ = new(0f, 0f, -30f);

    private static SoundAsset CreateDopplerAsset(SpatialRig rig, AudioDistanceModel model = AudioDistanceModel.None, float dopplerFactor = 1f)
    {
        var asset = rig.CreateAsset(AudioSpatialMode.Spatial3D, model);
        asset.DopplerFactor = dopplerFactor;
        return asset;
    }

    private static World Enter(params Entity[] entities)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();

        foreach (var entity in entities)
        {
            EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        }

        return world;
    }

    private static (AudioListenerComponent Listener, Entity Entity) CreateListener(SpatialRig rig, Vector3 position)
    {
        var listener = new AudioListenerComponent { LocalPosition = position };
        var entity = new Entity { Name = "Listener", RootComponent = listener };
        listener.BindServiceForTests(rig.Service);
        return (listener, entity);
    }

    private static (SoundEmitterComponent Emitter, Entity Entity) CreateEmitter(SpatialRig rig, SoundAsset asset, Vector3 position)
    {
        var emitter = new SoundEmitterComponent { LocalPosition = position };
        var entity = new Entity { Name = "Emitter", RootComponent = emitter };
        emitter.BindServicesForTests(rig.Service, asset);
        return (emitter, entity);
    }

    /// <summary>One frame: the world updates (the components push their poses), then the audio advances.</summary>
    private static void Frame(SpatialRig rig, World world)
    {
        world.Update(SpatialRig.Frame);
        rig.Tick();
    }

    /// <summary>The speed ratio the backend got: the rate (capability) or the folded pitch offset (fallback).</summary>
    private static void AssertRatio(SpatialRig rig, AudioVoiceHandle voice, float expected)
    {
        if (rig.Kind == SpatialBackendKind.Capability)
        {
            Assert.Equal(expected, rig.Capability.GetModulation(voice).Rate, 0.002f);
        }
        else
        {
            Assert.Equal(MathF.Log2(expected), rig.Fake.GetParameters(voice).Pitch, 0.001f);
        }
    }

    // ---- the service ----------------------------------------------------------------------------------------

    [Fact]
    public void ShiftVoice_MovesThePositionTheGainIsComputedFrom()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        rig.SetListener(NumericsVector3.Zero);
        var voice = rig.PlayAt(rig.CreateAsset(), new NumericsVector3(0f, 0f, -2f));
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 0f);

        rig.Service.ShiftVoice(voice, new NumericsVector3(0f, 0f, -2f));
        rig.Tick(2);

        rig.Verify(voice, 0.25f, 0f);
    }

    [Fact]
    public void ShiftListener_MovesThePoseTheGainIsComputedFrom_WithoutAnotherPush()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        rig.SetListener(NumericsVector3.Zero);
        var voice = rig.PlayAt(rig.CreateAsset(), new NumericsVector3(0f, 0f, -4f));
        rig.Tick(2);
        rig.Verify(voice, 0.25f, 0f);

        rig.Service.ShiftListener(rig.ListenerSource, new NumericsVector3(0f, 0f, -2f));
        rig.Tick(2);

        rig.Verify(voice, 0.5f, 0f);
    }

    [Fact]
    public void AStaleVoiceAVoiceWithoutAPositionAndAnUnknownListener_AreIgnored()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        rig.SetListener(NumericsVector3.Zero);
        var stale = rig.PlayAt(rig.CreateAsset(), new NumericsVector3(0f, 0f, -2f));
        rig.Service.Stop(stale);
        var plain = rig.PlayPlain();
        var spatialWithoutPosition = rig.Service.PlaySound(rig.CreateAsset(), SoundPlaybackOverrides.None);

        var exception = Record.Exception(() =>
        {
            rig.Service.ShiftVoice(stale, new NumericsVector3(1f, 2f, 3f));
            rig.Service.ShiftVoice(AudioVoiceHandle.None, new NumericsVector3(1f, 2f, 3f));
            rig.Service.ShiftVoice(plain, new NumericsVector3(1f, 2f, 3f));
            rig.Service.ShiftVoice(spatialWithoutPosition, new NumericsVector3(1f, 2f, 3f));
            rig.Service.ShiftListener(new object(), new NumericsVector3(1f, 2f, 3f));
        });

        Assert.Null(exception);
        Assert.Throws<ArgumentNullException>(() => rig.Service.ShiftListener(null!, NumericsVector3.One));
        rig.Tick(2);
        rig.Verify(spatialWithoutPosition, 1f, float.NaN);
    }

    // ---- the components, in a world ---------------------------------------------------------------------------

    [Theory]
    [InlineData(SpatialBackendKind.Fallback)]
    [InlineData(SpatialBackendKind.Capability)]
    public void AStillListenerAndAStillSourceShiftedTogether_KeepTheNeutralRatioAndTheAttenuation(SpatialBackendKind kind)
    {
        using var rig = new SpatialRig(kind);
        rig.Service.SpeedOfSound = SpeedOfSound;
        var (_, listenerEntity) = CreateListener(rig, Vector3.Zero);
        var (emitter, emitterEntity) = CreateEmitter(rig, CreateDopplerAsset(rig, AudioDistanceModel.InverseDistanceClamped), new Vector3(0f, 0f, -4f));
        var world = Enter(listenerEntity, emitterEntity);
        emitter.Play();

        for (var frame = 0; frame < 5; frame++)
        {
            Frame(rig, world);
        }

        var voice = emitter.VoiceForTests;
        rig.Verify(voice, 0.25f, 0f);
        AssertRatio(rig, voice, 1f);
        var sent = kind == SpatialBackendKind.Capability ? rig.Capability.VoiceSetCount : rig.Fake.SetParametersCount;

        world.ShiftEntities([listenerEntity, emitterEntity], new Vector3(400f, 0f, 250f));

        for (var frame = 0; frame < 5; frame++)
        {
            Frame(rig, world);
        }

        // The same distance, so the same gain, and nothing was moving: a neutral ratio, and nothing sent to the backend.
        rig.Verify(voice, 0.25f, 0f);
        AssertRatio(rig, voice, 1f);
        Assert.Equal(sent, kind == SpatialBackendKind.Capability ? rig.Capability.VoiceSetCount : rig.Fake.SetParametersCount);
    }

    [Theory]
    [InlineData(SpatialBackendKind.Fallback)]
    [InlineData(SpatialBackendKind.Capability)]
    public void AShiftedListenerMovingTowardAStillSource_KeepsItsRatioInTheFrameOfTheShift(SpatialBackendKind kind)
    {
        using var rig = new SpatialRig(kind);
        rig.Service.SpeedOfSound = SpeedOfSound;
        var (listener, listenerEntity) = CreateListener(rig, Vector3.Zero);
        var (emitter, emitterEntity) = CreateEmitter(rig, CreateDopplerAsset(rig), new Vector3(Far.X, Far.Y, Far.Z));
        var world = Enter(listenerEntity, emitterEntity);
        emitter.Play();

        var shifted = Vector3.Zero;

        for (var frame = 1; frame <= 10; frame++)
        {
            listener.LocalPosition = new Vector3(0f, 0f, -Speed * frame * SpatialRig.Frame);
            Frame(rig, world);
        }

        var voice = emitter.VoiceForTests;
        AssertRatio(rig, voice, ListenerApproach);

        // Only the listener is in the group: the source stays where it is, and the listener jumps 30 units toward it.
        world.ShiftEntities([listenerEntity], AlongZ);
        shifted += AlongZ;

        for (var frame = 11; frame <= 14; frame++)
        {
            listener.LocalPosition = shifted + new Vector3(0f, 0f, -Speed * frame * SpatialRig.Frame);
            Frame(rig, world);

            // From the first frame after the shift on: the jump of 30 units in one frame is not a speed.
            AssertRatio(rig, voice, ListenerApproach);
        }
    }

    [Theory]
    [InlineData(SpatialBackendKind.Fallback)]
    [InlineData(SpatialBackendKind.Capability)]
    public void AShiftedSourceMovingTowardAStillListener_KeepsItsRatioInTheFrameOfTheShift(SpatialBackendKind kind)
    {
        using var rig = new SpatialRig(kind);
        rig.Service.SpeedOfSound = SpeedOfSound;
        var (_, listenerEntity) = CreateListener(rig, Vector3.Zero);
        var (emitter, emitterEntity) = CreateEmitter(rig, CreateDopplerAsset(rig), new Vector3(Far.X, Far.Y, Far.Z));
        var world = Enter(listenerEntity, emitterEntity);
        emitter.Play();

        var shifted = Vector3.Zero;

        for (var frame = 1; frame <= 10; frame++)
        {
            emitter.LocalPosition = new Vector3(Far.X, Far.Y, Far.Z + (Speed * frame * SpatialRig.Frame));
            Frame(rig, world);
        }

        var voice = emitter.VoiceForTests;
        AssertRatio(rig, voice, Approach);

        // Only the source is in the group: the listener stays where it is, and the source jumps 30 units away from it.
        world.ShiftEntities([emitterEntity], AlongZ);
        shifted += AlongZ;

        for (var frame = 11; frame <= 14; frame++)
        {
            emitter.LocalPosition = shifted + new Vector3(Far.X, Far.Y, Far.Z + (Speed * frame * SpatialRig.Frame));
            Frame(rig, world);

            AssertRatio(rig, voice, Approach);
        }
    }

    [Fact]
    public void ASoundWithoutASpatialMode_IsNotAffectedByAShift()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var (emitter, emitterEntity) = CreateEmitter(rig, rig.CreateAsset(AudioSpatialMode.None), Vector3.Zero);
        var world = Enter(emitterEntity);
        emitter.Play();
        rig.Tick(2);
        Assert.True(emitter.IsPlaying);

        world.ShiftEntities([emitterEntity], new Vector3(100f, 0f, 0f));
        world.Update(SpatialRig.Frame);
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
    }
}
