using CasaEngine.Framework.Audio;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary><see cref="AudioService.PreloadSound"/> (ADR-0362): the audio files of a sound are loaded before its first play.</summary>
public sealed class AudioServicePreloadSoundTests
{
    [Fact]
    public void PreloadSound_LoadsTheMainFileAndTheVariations_ThroughTheProvider()
    {
        var provider = new RecordingProvider();
        var mainId = provider.Register();
        var variationId = provider.Register();
        var service = new AudioService(new FakeAudioBackend()) { ClipProvider = provider };
        var asset = new SoundAsset { AudioFileAssetId = mainId };
        asset.VariationAudioFileAssetIds.Add(variationId);
        asset.VariationAudioFileAssetIds.Add(Guid.Empty);

        var loadedCount = service.PreloadSound(asset);

        Assert.Equal(2, loadedCount);
        Assert.Equal(new[] { mainId, variationId }, provider.RequestedIds);
    }

    [Fact]
    public void PreloadSound_CountsOnlyTheFilesThatLoad()
    {
        var provider = new RecordingProvider();
        var service = new AudioService(new FakeAudioBackend()) { ClipProvider = provider };
        var asset = new SoundAsset { AudioFileAssetId = provider.Register() };
        asset.VariationAudioFileAssetIds.Add(Guid.NewGuid());

        Assert.Equal(1, service.PreloadSound(asset));
    }

    [Fact]
    public void PreloadSound_WithoutProvider_OrForAStreamedSound_LoadsNothing()
    {
        var provider = new RecordingProvider();
        var asset = new SoundAsset { AudioFileAssetId = provider.Register() };

        Assert.Equal(0, new AudioService(new FakeAudioBackend()).PreloadSound(asset));

        var service = new AudioService(new FakeAudioBackend()) { ClipProvider = provider };
        asset.IsStreaming = true;
        Assert.Equal(0, service.PreloadSound(asset));
        Assert.Empty(provider.RequestedIds);
    }

    private sealed class RecordingProvider : IAudioClipProvider
    {
        private readonly Dictionary<Guid, IAudioClip> _clips = new();

        public List<Guid> RequestedIds { get; } = new();

        public Guid Register()
        {
            var id = Guid.NewGuid();
            _clips.Add(id, new FakeAudioClip("clip"));
            return id;
        }

        public IAudioClip GetClip(Guid audioFileAssetId)
        {
            RequestedIds.Add(audioFileAssetId);
            return _clips.GetValueOrDefault(audioFileAssetId);
        }

        public Stream OpenStream(Guid audioFileAssetId) => null;
    }
}
