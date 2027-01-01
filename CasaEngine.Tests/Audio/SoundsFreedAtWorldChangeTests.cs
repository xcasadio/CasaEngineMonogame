using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// ADR-0634: at the start of a world change the sounds not asked for since the previous change are freed, except those
/// a voice still plays. Each <see cref="Fixture.ChangeWorld"/> is what <see cref="GameManager"/> does at that moment,
/// with the real clip provider and asset manager. No sound device and no file of the repository.
/// </summary>
public class SoundsFreedAtWorldChangeTests
{
    private sealed class CountingClipLoader : IAssetLoader
    {
        public List<IAudioClip> Loaded { get; } = [];

        public int Loads => Loaded.Count;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var clip = new PcmAudioClip(new short[48000], 48000, 1);
            Loaded.Add(clip);
            return clip;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly GameManager _gameManager;

        public Fixture(IAudioBackend backend = null)
        {
            Backend = backend ?? new FakeAudioBackend();
            Assets = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id)),
            };
            Loader = new CountingClipLoader();
            Assets.RegisterAssetLoader(typeof(IAudioClip), Loader);
            Service = new AudioService(Backend) { ClipProvider = new AssetContentManagerAudioClipProvider(Assets) };

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);
            _gameManager = new GameManager(game, Assets);
        }

        public IAudioBackend Backend { get; }

        public AssetContentManager Assets { get; }

        public CountingClipLoader Loader { get; }

        public AudioService Service { get; }

        public SoundAsset Sound(bool isLooped = false)
        {
            var id = Guid.NewGuid();
            _infos[id] = new AssetInfo(id) { Name = "clip", FileName = "clip.wav" };
            return new SoundAsset { Name = "sound", AudioFileAssetId = id, IsLooped = isLooped };
        }

        public void Register(Guid id, string fileName) => _infos[id] = new AssetInfo(id) { Name = fileName, FileName = fileName };

        public void ChangeWorld() => _gameManager.FreeUnusedAssets();

        public void Dispose() => Service.Dispose();

        private static void SetBackingField(object target, string property, object value)
        {
            var type = target.GetType();
            FieldInfo field = null;
            while (field == null && type != null)
            {
                field = type.GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                type = type.BaseType;
            }

            field!.SetValue(target, value);
        }
    }

    // Plays then stops, so that no voice holds the sound: only "asked for" is left.
    private static void Use(Fixture fixture, SoundAsset sound)
    {
        var voice = fixture.Service.PlaySound(sound);
        Assert.True(voice.IsValid);
        fixture.Service.Stop(voice);
        fixture.Service.Update(1f / 60f);
    }

    [Fact]
    public void ASoundTheLastWorldDidNotUse_IsFreed_AndReadAgainWhenAskedFor()
    {
        using var fixture = new Fixture();
        var sound = fixture.Sound();
        Use(fixture, sound);

        fixture.ChangeWorld(); // A to B: used in A
        Assert.False(fixture.Loader.Loaded[0].IsDisposed);
        fixture.ChangeWorld(); // B to C: not used in B

        Assert.True(fixture.Loader.Loaded[0].IsDisposed);
        Use(fixture, sound);
        Assert.Equal(2, fixture.Loader.Loads);
    }

    [Fact]
    public void ASoundTwoWorldsUse_IsReadOnce()
    {
        using var fixture = new Fixture();
        var sound = fixture.Sound();

        Use(fixture, sound);
        fixture.ChangeWorld();
        Use(fixture, sound);
        fixture.ChangeWorld();
        Use(fixture, sound);

        Assert.Equal(1, fixture.Loader.Loads);
        Assert.False(fixture.Loader.Loaded[0].IsDisposed);
    }

    [Fact]
    public void APreparedSound_CountsAsAskedFor_AndIsReadAgainAfterAWorldWithoutIt()
    {
        using var fixture = new Fixture();
        var sound = fixture.Sound();
        fixture.Service.PreloadSound(sound);

        fixture.ChangeWorld();
        Assert.False(fixture.Loader.Loaded[0].IsDisposed);
        fixture.ChangeWorld();

        Assert.True(fixture.Loader.Loaded[0].IsDisposed);
        Use(fixture, sound); // a world that slept and resumes: read at first use
        Assert.Equal(2, fixture.Loader.Loads);
    }

    [Theory]
    [InlineData("playing")]
    [InlineData("paused")]
    [InlineData("held by its owner")]
    public void ASoundAVoiceStillPlays_IsNeverFreed_AndGoesAfterTheVoiceEnded(string state)
    {
        using var fixture = new Fixture();
        var owner = new object();
        var voice = fixture.Service.PlaySound(fixture.Sound(isLooped: true), owner);
        if (state == "paused")
        {
            fixture.Service.Pause(voice);
        }
        else if (state == "held by its owner")
        {
            fixture.Service.SetHeldByOwner(voice, true);
        }

        for (var change = 0; change < 3; change++)
        {
            fixture.ChangeWorld();
            fixture.Service.Update(1f / 60f);
        }

        Assert.False(fixture.Loader.Loaded[0].IsDisposed);
        Assert.NotEqual(AudioVoiceState.Stopped, fixture.Backend.GetState(voice));

        fixture.Service.Stop(voice);
        fixture.Service.Update(1f / 60f);
        fixture.ChangeWorld();

        Assert.True(fixture.Loader.Loaded[0].IsDisposed);
    }

    [Fact]
    public void ASoftwareStereoVoice_ProtectsItsSound()
    {
        using var fixture = new Fixture();
        var sound = fixture.Sound();
        var clip = fixture.Service.ClipProvider.GetClip(sound.AudioFileAssetId);
        var voice = fixture.Service.PlayClipStereo(clip, sound.BusName, new AudioVoiceParameters(1f, 0f, 0f, true), 1f, 1f);
        Assert.True(voice.IsValid);

        fixture.ChangeWorld();
        fixture.ChangeWorld();

        Assert.False(clip.IsDisposed);
    }

    [Fact]
    public void OnTheSoftwareBackend_AVoiceSurvivesTheChanges_AndTheSoundPlaysAgainAfterBeingFreed()
    {
        var output = new OfflineAudioOutput();
        var backend = new SoftwareAudioBackend(output, 4);
        using var fixture = new Fixture(backend);
        var sound = fixture.Sound(isLooped: true);
        var voice = fixture.Service.PlaySound(sound);

        fixture.ChangeWorld();
        fixture.ChangeWorld();
        output.Pump(480);

        Assert.False(fixture.Loader.Loaded[0].IsDisposed);
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));

        fixture.Service.Stop(voice);
        output.Pump(480);
        fixture.Service.Update(1f / 60f);
        fixture.ChangeWorld();

        Assert.True(fixture.Loader.Loaded[0].IsDisposed);
        Assert.True(fixture.Service.PlaySound(sound).IsValid);
        Assert.Equal(2, fixture.Loader.Loads);
    }

    [Fact]
    public void OnTheMonoGameBackend_AnUnusedSoundIsFreed()
    {
        // Prepared only: creating a MonoGame SoundEffect needs a sound device.
        using var fixture = new Fixture(new MonoGameAudioBackend(voiceCapacity: 1));
        fixture.Service.PreloadSound(fixture.Sound());

        fixture.ChangeWorld();
        fixture.ChangeWorld();

        Assert.True(fixture.Loader.Loaded[0].IsDisposed);
    }

    [Fact]
    public void AStreamedMusic_KeepsPlayingAcrossWorldChanges()
    {
        var path = Path.Combine(Path.GetTempPath(), $"world-change-music-{Guid.NewGuid():N}.wav");
        File.WriteAllBytes(path, WavBuilder.CreatePcm16(48000, 1, 48000));
        try
        {
            using var fixture = new Fixture();
            var id = Guid.NewGuid();
            fixture.Register(id, Path.GetFileName(path));
            var music = new SoundAsset { Name = "music", AudioFileAssetId = id, IsStreaming = true, IsLooped = true };
            var track = fixture.Service.Music.Play(music);
            Assert.True(fixture.Service.Music.IsPlaying(track));

            fixture.ChangeWorld();
            fixture.Service.Update(1f / 60f);
            fixture.ChangeWorld();
            fixture.Service.Update(1f / 60f);

            Assert.True(fixture.Service.Music.IsPlaying(track));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
