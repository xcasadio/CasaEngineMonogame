using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The sound of an animation event chosen by the surface tag of the ground under the entity (ADR-0418, ADR-0419). The rig
/// and the audio are the ones of <see cref="AnimationEventSoundPlaybackTests"/>: the actor stands at (0, 0, -4). The ground
/// is a Y-up square from (-10, -10) to (10, 10) in (x, z) split along the line z = x: the actor is on triangle 0 (z below x),
/// <see cref="OtherTrianglePosition"/> on triangle 1. Each sound plays a fake clip named after it.
/// </summary>
public sealed class AnimationEventSurfaceSoundPlaybackTests
{
    private const string ClipName = "Reach";
    private static readonly Vector3 OtherTrianglePosition = new(-4f, 0f, 0f);

    private static AudioVoiceHandle FirstVoice => new(0, 0);

    private static CountingField Ground(string actorTriangleTag, string otherTriangleTag = "grass")
    {
        var vertices = new[] { new Vector3(-10f, 0f, -10f), new Vector3(10f, 0f, -10f), new Vector3(10f, 0f, 10f), new Vector3(-10f, 0f, 10f) };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, surfaceTag: actorTriangleTag),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1, surfaceTag: otherTriangleTag),
        };

        return new CountingField(new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitY)));
    }

    private static AnimationEventSound StepWithSurfaces(AnimationEventSoundPlaybackTests.Fixture fixture, string group = "")
    {
        var defaultSound = fixture.CreateSoundAsset("step");
        var wood = fixture.CreateSoundAsset("wood");
        var grass = fixture.CreateSoundAsset("grass");
        return new AnimationEventSound(defaultSound.Id, Group: group)
        {
            SoundAsset = defaultSound,
            Surfaces = new[]
            {
                new AnimationEventSurfaceSound("wood", wood.Id) { SoundAsset = wood },
                new AnimationEventSurfaceSound("grass", grass.Id) { SoundAsset = grass },
            },
        };
    }

    private static AnimationEventKeyframe Event(float timeSeconds, AnimationEventSound sound)
        => new(timeSeconds, "Footstep") { Sound = sound };

    private static string PlayedClip(AnimationEventSoundPlaybackTests.Fixture fixture, AudioVoiceHandle voice)
        => Assert.IsType<FakeAudioClip>(fixture.Backend.GetClip(voice)).Name;

    //  The clips of the voices still alive on the fake backend (its first slots and generations are enough here).
    private static List<string> AliveClips(AnimationEventSoundPlaybackTests.Fixture fixture)
    {
        var names = new List<string>();
        for (var slot = 0; slot < 4; slot++)
        {
            for (var generation = 0; generation < 4; generation++)
            {
                var voice = new AudioVoiceHandle(slot, generation);
                if (fixture.Backend.IsVoiceAlive(voice))
                {
                    names.Add(PlayedClip(fixture, voice));
                }
            }
        }

        return names;
    }

    [Fact]
    public void OnATaggedGround_TheSoundOfThatSurfacePlays()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("wood");
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.Equal("wood", PlayedClip(fixture, FirstVoice));
    }

    [Fact]
    public void TheSurfaceIsComparedWithoutCase()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("GRASS");
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal("grass", PlayedClip(fixture, FirstVoice));
    }

    [Theory]
    [InlineData("stone")]
    [InlineData(null)]
    public void OnAGroundWithAnotherTagOrNone_TheDefaultSoundPlays(string tag)
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground(tag);
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal("step", PlayedClip(fixture, FirstVoice));
    }

    [Fact]
    public void WithoutGround_TheDefaultSoundPlays()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal("step", PlayedClip(fixture, FirstVoice));
    }

    [Fact]
    public void AControllerThatIsNotGrounded_PlaysTheDefaultSound_AndTheFieldIsNotSampled()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        var ground = Ground("wood");
        fixture.World.CollisionField = ground;
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        mesh.Owner!.AddComponent(new CharacterControllerComponent());
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal("step", PlayedClip(fixture, FirstVoice));
        Assert.Equal(0, ground.SampleCount);
    }

    [Fact]
    public void AnEntryWhoseSoundWasNotLoaded_PlaysNothing_NotTheDefault()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("wood");
        var defaultSound = fixture.CreateSoundAsset("step");
        var sound = new AnimationEventSound(defaultSound.Id)
        {
            SoundAsset = defaultSound,
            Surfaces = new[] { new AnimationEventSurfaceSound("wood", Guid.NewGuid()) },
        };
        var mesh = fixture.AddActor(Event(0.5f, sound));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AGroupStopsThePreviousStep_WhateverTheSurfaceOfEach()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("wood", "grass");
        var mesh = fixture.AddActor(Event(0.25f, StepWithSurfaces(fixture, "feet")), Event(0.75f, StepWithSurfaces(fixture, "feet")));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.3f);
        Assert.Equal("wood", PlayedClip(fixture, FirstVoice));

        mesh.LocalPosition = OtherTrianglePosition;
        mesh.Update(0.5f);

        Assert.Equal(2, fixture.Backend.PlayCount);
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);
        Assert.Equal(new[] { "grass" }, AliveClips(fixture));
    }

    [Fact]
    public void TheGroundIsReadOncePerUpdate_ForAllTheSoundsOfThatUpdate()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        var ground = Ground("wood");
        fixture.World.CollisionField = ground;
        var mesh = fixture.AddActor(Event(0.25f, StepWithSurfaces(fixture)), Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(2, fixture.Backend.PlayCount);
        Assert.Equal(1, ground.SampleCount);
    }

    [Fact]
    public void AnUpdateOverSeveralLoopTurns_PlaysTheEventOnce()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("wood");
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, true));

        mesh.Update(3.5f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.Equal("wood", PlayedClip(fixture, FirstVoice));
    }

    [Fact]
    public void InAnEditorPreviewWorld_NothingPlays_AndTheGroundIsNotRead()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture(GameplayExecutionPolicies.EditorPreview);
        var ground = Ground("wood");
        fixture.World.CollisionField = ground;
        var mesh = fixture.AddActor(Event(0.5f, StepWithSurfaces(fixture)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(0, fixture.Backend.PlayCount);
        Assert.Equal(0, ground.SampleCount);
    }

    [Fact]
    public void ASoundWithoutSurfaces_DoesNotReadTheGround()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        var ground = Ground("wood");
        fixture.World.CollisionField = ground;
        var mesh = fixture.AddActor(Event(0.5f, fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.Equal(0, ground.SampleCount);
    }

    [Fact]
    public void ThePlayer_PreloadsTheSoundsOfTheSurfaces()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        var sound = StepWithSurfaces(fixture);
        var clips = AnimationEventSoundPlaybackTests.CreateSkinnedMesh(new[] { Event(0.5f, sound) }).RiggedModel.AnimationClips;
        var provider = new RecordingProvider();
        var service = new AudioService(new FakeAudioBackend()) { ClipProvider = provider };

        new AnimationEventSoundPlayer(clips).Preload(service);

        Assert.Contains(sound.SoundAsset.AudioFileAssetId, provider.Requested);
        Assert.Contains(sound.Surfaces[0].SoundAsset.AudioFileAssetId, provider.Requested);
        Assert.Contains(sound.Surfaces[1].SoundAsset.AudioFileAssetId, provider.Requested);
    }

    [Fact]
    public void PlayingSurfaceSounds_AllocatesNothing()
    {
        var fixture = new AnimationEventSoundPlaybackTests.Fixture();
        fixture.World.CollisionField = Ground("wood");
        var mesh = fixture.AddActor(Event(0.05f, StepWithSurfaces(fixture, "feet")), Event(0.55f, StepWithSurfaces(fixture, "feet")));
        Assert.True(mesh.PlayAnimation(ClipName, true));
        for (var index = 0; index < 20; index++)
        {
            mesh.Update(0.1f);
        }

        var before = AllocationWindow.Start();
        for (var index = 0; index < 40; index++)
        {
            mesh.Update(0.1f);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(fixture.Backend.PlayCount > 2);
        Assert.Equal(0, allocated);
    }

    /// <summary>A collision field that counts the samples it is asked for.</summary>
    private sealed class CountingField : ICollisionField
    {
        private readonly ICollisionField _inner;

        public CountingField(ICollisionField inner) => _inner = inner;

        public int SampleCount { get; private set; }

        public bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample)
        {
            SampleCount++;
            return _inner.TrySampleGround(worldPosition, maxDropDistance, out sample);
        }
    }

    /// <summary>A clip provider that records the files it is asked for.</summary>
    private sealed class RecordingProvider : IAudioClipProvider
    {
        public List<Guid> Requested { get; } = new();

        public IAudioClip GetClip(Guid audioFileAssetId)
        {
            Requested.Add(audioFileAssetId);
            return new FakeAudioClip();
        }

        public Stream OpenStream(Guid audioFileAssetId) => null;
    }
}
