using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.Audio;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0161: the lifetime of a cutscene PlaySound or PlayMusic decides whether <c>World.Clear</c> stops its voice.</summary>
public class CutsceneAudioLifetimeRuntimeTests
{
    private static readonly Guid SoundAssetId = Guid.Parse("88888888-8888-8888-8888-888888888888");

    private sealed class FixedAssetLoader : IAssetLoader
    {
        private readonly SoundAsset _asset;

        public FixedAssetLoader(SoundAsset asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset;

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class Fixture
    {
        public FakeAudioBackend Backend { get; } = new();

        public FakeAudioClipProvider Provider { get; } = new();

        public AudioService Service { get; }

        public World World { get; } = new();

        public Fixture(Func<FakeAudioClipProvider, SoundAsset> build)
        {
            Service = new AudioService(Backend) { ClipProvider = Provider };
            var asset = build(Provider);

            var infos = new Dictionary<Guid, AssetInfo>
            {
                [SoundAssetId] = new AssetInfo(SoundAssetId) { Name = "sound", FileName = "sound.sound" },
            };
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
            };
            manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(asset));

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);

            // World.Clear releases the physics context of the world through the game.
            var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent)
                .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
            SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
            SetBackingField(World, nameof(World.Game), game);
        }
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static SoundAsset ClipAsset(FakeAudioClipProvider provider) => new()
    {
        Name = "clip",
        AudioFileAssetId = provider.Register(new FakeAudioClip("clip")),
    };

    private static SoundAsset StreamAsset(FakeAudioClipProvider provider) => new()
    {
        Name = "theme",
        AudioFileAssetId = provider.RegisterStream(WavBuilder.CreatePcm16(sampleRate: 22050, channelCount: 2, sampleCount: 106496, formatChunkSize: 18)),
        BusName = AudioBusNames.Music,
        IsStreaming = true,
    };

    private static SoundAsset OggStreamAsset(FakeAudioClipProvider provider) => new()
    {
        Name = "ogg theme",
        AudioFileAssetId = provider.RegisterStream(Audio.AudioFixtures.ReadBytes(Audio.AudioFixtures.MonoOgg22050)),
        BusName = AudioBusNames.Music,
        IsStreaming = true,
        IsLooped = true,
    };

    [Fact]
    public void PlayMusic_StartsAStreamedOgg()
    {
        var fixture = new Fixture(OggStreamAsset);

        InvokeFactory("PlayMusic", new PlayMusicCutsceneActionData { SoundAssetId = SoundAssetId }, fixture.World, fixture.Service);

        Assert.Equal(1, fixture.Service.Music.ActiveTrackCount);
        Assert.Equal(1, fixture.Backend.StreamingVoiceCount);
    }

    private static void InvokeFactory(string name, object action, World world, AudioService service)
    {
        var method = typeof(CutsceneActionCoroutineFactory).GetMethod(
            name, BindingFlags.NonPublic | BindingFlags.Static, null, [action.GetType(), typeof(World), typeof(AudioService)], null);
        Assert.NotNull(method);
        method!.Invoke(null, [action, world, service]);
    }

    [Theory]
    [InlineData(CutsceneAudioLifetime.World, 0)]
    [InlineData(CutsceneAudioLifetime.Game, 1)]
    public void ASound_IsStoppedByTheClearOfItsWorldOnlyWhenBoundToIt(CutsceneAudioLifetime lifetime, int expectedActiveVoices)
    {
        var fixture = new Fixture(ClipAsset);
        InvokeFactory("PlaySound", new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, Lifetime = lifetime }, fixture.World, fixture.Service);
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);

        fixture.World.Clear();

        Assert.Equal(expectedActiveVoices, fixture.Service.ActiveVoiceCount);
    }

    [Theory]
    [InlineData(CutsceneAudioLifetime.World, 0, 0)]
    [InlineData(CutsceneAudioLifetime.Game, 1, 1)]
    public void AMusicTrack_IsStoppedByTheClearOfItsWorldOnlyWhenBoundToIt(CutsceneAudioLifetime lifetime, int expectedTracks, int expectedVoices)
    {
        var fixture = new Fixture(StreamAsset);
        InvokeFactory("PlayMusic", new PlayMusicCutsceneActionData { SoundAssetId = SoundAssetId, Lifetime = lifetime }, fixture.World, fixture.Service);
        Assert.Equal(1, fixture.Service.Music.ActiveTrackCount);

        fixture.World.Clear();
        fixture.Service.Update(0.016f);

        Assert.Equal(expectedVoices, fixture.Service.ActiveVoiceCount);
        Assert.Equal(expectedTracks, fixture.Service.Music.ActiveTrackCount);
    }

    [Fact]
    public void AGameTrack_IsStillStoppedByStopMusicAfterTheClear()
    {
        var fixture = new Fixture(StreamAsset);
        InvokeFactory("PlayMusic", new PlayMusicCutsceneActionData { SoundAssetId = SoundAssetId, Lifetime = CutsceneAudioLifetime.Game }, fixture.World, fixture.Service);
        fixture.World.Clear();

        fixture.Service.Music.StopAll();
        fixture.Service.Update(0.016f);

        Assert.Equal(0, fixture.Service.Music.ActiveTrackCount);
        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }
}
