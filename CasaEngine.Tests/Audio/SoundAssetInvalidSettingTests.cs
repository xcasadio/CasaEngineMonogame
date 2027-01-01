using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>One badly written setting of a <c>.sound</c> file takes its default; the rest of the sound is read.</summary>
public sealed class SoundAssetInvalidSettingTests
{
    [Fact]
    public void ABadlyWrittenSetting_TakesItsDefault_AndTheRestIsRead()
    {
        var sound = new SoundAsset();

        sound.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "step",
            ["audio_file_asset_id"] = "not a guid",
            ["volume"] = "loud",
            ["pitch"] = 0.5,
            ["is_looped"] = "yes",
            ["is_streaming"] = "no idea",
            ["bus_name"] = new JObject(),
            ["priority"] = 7,
        });

        Assert.Equal(Guid.Empty, sound.AudioFileAssetId);
        Assert.Equal(1f, sound.Volume);
        Assert.Equal(0.5f, sound.Pitch);
        Assert.False(sound.IsLooped);
        Assert.False(sound.IsStreaming);
        Assert.Equal(AudioBusNames.Sfx, sound.BusName);
        Assert.Equal(7, sound.Priority);
    }
}
