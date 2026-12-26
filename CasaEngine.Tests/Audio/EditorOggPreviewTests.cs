using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class EditorOggPreviewTests
{
    [Fact]
    public void ThePreviewOfAnOggFile_StreamsOnTheEditorBusAndStops()
    {
        var backend = new FakeAudioBackend();
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var player = new EditorAudioPreviewPlayer(() => service);
        var owner = new object();
        // What AssetPreviewPanel builds for a raw .ogg file.
        var asset = new SoundAsset
        {
            Name = "music.ogg",
            AudioFileAssetId = provider.RegisterStream(AudioFixtures.ReadBytes(AudioFixtures.MonoOgg22050)),
            IsStreaming = true,
            BusName = AudioBusNames.Editor,
        };

        Assert.True(player.PlayStream(owner, asset, () => { }));
        Assert.Equal(1, service.Music.ActiveTrackCount);

        player.Stop(owner);

        Assert.Equal(0, service.Music.ActiveTrackCount);
    }
}
