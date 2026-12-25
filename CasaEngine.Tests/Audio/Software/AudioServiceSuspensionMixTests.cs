using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Psx;
using Xunit;

namespace CasaEngine.Tests.Audio.Software;

/// <summary>
/// The suspension of a game audio, heard: the software mixer is rendered offline, one tick being one game frame of
/// 10 ms and one audio block of 480 frames.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AudioServiceSuspensionMixTests
{
    private const int Block = 480;
    private const float Frame = 0.01f;

    private sealed class Rig : IDisposable
    {
        private readonly OfflineAudioOutput _output = new();

        public Rig()
        {
            Backend = new SoftwareAudioBackend(_output, 16);
            Service = new AudioService(Backend) { ClipProvider = new FakeAudioClipProvider() };
        }

        public SoftwareAudioBackend Backend { get; }

        public AudioService Service { get; }

        /// <summary>Ticks and returns the loudest sample of all the blocks.</summary>
        public float Tick(int count = 1)
        {
            var peak = 0f;

            for (var i = 0; i < count; i++)
            {
                Service.Update(Frame);
                peak = Math.Max(peak, _output.Pump(Block));
            }

            return peak;
        }

        public float RenderedLevel() => _output.LastBlock[^2];

        public void Suspend() => Service.SetSuspended(true, AudioBusNames.Editor);

        public void Resume() => Service.SetSuspended(false, AudioBusNames.Editor);

        public void Dispose() => Service.Dispose();
    }

    private static PcmAudioClip ConstantHalf()
    {
        var samples = new short[2 * 400000];
        Array.Fill(samples, (short)16384);
        return new PcmAudioClip(samples, 48000, 2);
    }

    private static AudioVoiceHandle Play(Rig rig, string bus = AudioBusNames.Sfx)
    {
        return rig.Service.PlayClip(ConstantHalf(), bus, AudioVoiceParameters.Default);
    }

    [Fact]
    public void ARunningVoice_IsSilentWhileSuspended_AndSoundsAgainAfter()
    {
        using var rig = new Rig();
        Play(rig);
        Assert.True(rig.Tick(3) > 0.4f);

        rig.Suspend();
        Assert.Equal(0f, rig.Tick(5));

        rig.Resume();
        Assert.True(rig.Tick(3) > 0.4f);
    }

    [Fact]
    public void AVoiceStartedDuringTheSuspension_RendersNotOneSample()
    {
        using var rig = new Rig();
        rig.Suspend();
        rig.Tick();

        Play(rig);
        var mono = new short[4000];
        Array.Fill(mono, (short)16384);
        rig.Service.PlayClipStereo(new PcmAudioClip(mono, 48000, 1), AudioBusNames.Sfx, AudioVoiceParameters.Default, 1f, 1f);
        var stream = rig.Service.PlayStream(48000, 2, AudioBusNames.Music, AudioVoiceParameters.Default);
        var buffer = new byte[Block * 16];
        Array.Fill(buffer, (byte)0x40);
        rig.Service.SubmitStreamBuffer(stream, buffer, 0, buffer.Length);
        rig.Service.StartVoice(stream);

        Assert.Equal(0f, rig.Tick(5));

        rig.Resume();
        Assert.True(rig.Tick(2) > 0.4f);
    }

    [Fact]
    public void AVoiceFadeOfTheAudioThread_IsFrozen_ThenContinuesForItsRemainingTime()
    {
        using var rig = new Rig();
        var voice = Play(rig);
        rig.Tick(2);
        rig.Service.FadeVoice(voice, 0f, 2f);
        rig.Tick(100);
        Assert.Equal(0.25f, rig.RenderedLevel(), 0.006f);

        rig.Suspend();
        Assert.Equal(0f, rig.Tick(1000));
        Assert.Equal(0.5f, rig.Service.GetVoiceVolume(voice), 0.006f);

        rig.Resume();
        rig.Tick();
        Assert.Equal(0.25f, rig.RenderedLevel(), 0.01f);
        rig.Tick(49);
        Assert.Equal(0.125f, rig.RenderedLevel(), 0.006f);
        rig.Tick(55);
        Assert.Equal(0f, rig.RenderedLevel(), 0.001f);
        Assert.False(rig.Service.IsFading(voice));
    }

    [Fact]
    public void ABusFadeOfTheAudioThread_IsFrozen_ThenContinuesForItsRemainingTime()
    {
        using var rig = new Rig();
        Play(rig);
        rig.Tick(2);
        rig.Service.FadeBus(AudioBusNames.Sfx, 0f, 2f);
        rig.Tick(100);

        rig.Suspend();
        rig.Tick(1000);
        Assert.Equal(0.5f, rig.Service.Mixer.GetBus(AudioBusNames.Sfx).Volume, 0.006f);

        rig.Resume();
        rig.Tick();
        Assert.Equal(0.25f, rig.RenderedLevel(), 0.01f);
        rig.Tick(49);
        Assert.Equal(0.125f, rig.RenderedLevel(), 0.006f);
        rig.Tick(55);
        Assert.Equal(0f, rig.RenderedLevel(), 0.001f);
    }

    [Fact]
    public void ThePlayStationSpu_IsSilentWhileSuspended_AndGoesOnAfter()
    {
        using var rig = new Rig();
        Assert.True(rig.Service.TryCreatePsxSpu(
            new PsxSpuHardwareTables(new int[5], new int[5]), AudioBusNames.Sfx, out var port));

        var loop = new byte[16];
        loop[1] = 7;
        Array.Fill(loop, (byte)0x44, 2, 14);
        Assert.True(port.TryUpload(0x1000, loop));
        Assert.True(port.TrySetStartAddress(0, 0x1000 / 8));
        Assert.True(port.TrySetPitch(0, 0x1000));
        Assert.True(port.TrySetAdsr(0, 0x1FC0000F));
        Assert.True(port.TrySetVolume(0, false, 0x3FFF));
        Assert.True(port.TrySetVolume(0, true, 0x3FFF));
        Assert.True(port.TryKeyOn(1));
        rig.Tick();
        Assert.True(rig.Tick(3) > 0.1f);

        rig.Suspend();
        rig.Tick();
        Assert.Equal(0f, rig.Tick(5));

        rig.Resume();
        Assert.True(rig.Tick(3) > 0.1f);
    }
}
