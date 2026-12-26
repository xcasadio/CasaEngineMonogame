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
    public void AVoiceStartedDuringTheSuspension_IsSilentEvenWhenABlockIsRenderedRightAfterItsStart()
    {
        var output = new OfflineAudioOutput();
        var backend = new BlockAfterEveryStartBackend(new SoftwareAudioBackend(output, 16), output);
        using var service = new AudioService(backend);
        service.SetSuspended(true, AudioBusNames.Editor);

        service.PlayClip(ConstantHalf(), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        var mono = new short[4000];
        Array.Fill(mono, (short)16384);
        service.PlayClipStereo(new PcmAudioClip(mono, 48000, 1), AudioBusNames.Sfx, AudioVoiceParameters.Default, 1f, 1f);
        var stream = service.PlayStream(48000, 2, AudioBusNames.Music, AudioVoiceParameters.Default);
        var buffer = new byte[Block * 16];
        Array.Fill(buffer, (byte)0x40);
        service.SubmitStreamBuffer(stream, buffer, 0, buffer.Length);
        service.StartVoice(stream);

        Assert.Equal(3, backend.StartCount);
        Assert.Equal(0f, backend.LoudestSample);

        service.SetSuspended(false, AudioBusNames.Editor);
        Assert.True(output.Pump(Block) > 0.4f);
    }

    /// <summary>
    /// Stands for the audio thread being quicker than the game thread: one block is rendered as soon as a voice is started,
    /// before the service can send anything else.
    /// </summary>
    private sealed class BlockAfterEveryStartBackend : IAudioBackend, IStereoVoiceBackend, IAudioPausedStartBackend
    {
        private readonly SoftwareAudioBackend _inner;
        private readonly OfflineAudioOutput _output;

        public BlockAfterEveryStartBackend(SoftwareAudioBackend inner, OfflineAudioOutput output)
        {
            _inner = inner;
            _output = output;
        }

        public int StartCount { get; private set; }

        public float LoudestSample { get; private set; }

        public bool IsAvailable => _inner.IsAvailable;
        public int VoiceCapacity => _inner.VoiceCapacity;
        public int ActiveVoiceCount => _inner.ActiveVoiceCount;
        public bool SupportsStreaming => _inner.SupportsStreaming;

        public AudioVoiceHandle Play(IAudioClip clip, in AudioVoiceParameters parameters)
            => Rendered(_inner.Play(clip, parameters));

        public AudioVoiceHandle PlayStereo(IAudioClip clip, in AudioVoiceParameters parameters, float leftGain, float rightGain)
            => Rendered(_inner.PlayStereo(clip, parameters, leftGain, rightGain));

        public void Start(AudioVoiceHandle voice)
        {
            _inner.Start(voice);
            Rendered(voice);
        }

        public void SetNextVoicePaused() => ((IAudioPausedStartBackend)_inner).SetNextVoicePaused();

        public void StartPaused(AudioVoiceHandle voice)
        {
            ((IAudioPausedStartBackend)_inner).StartPaused(voice);
            Rendered(voice);
        }

        private AudioVoiceHandle Rendered(AudioVoiceHandle voice)
        {
            StartCount++;
            LoudestSample = Math.Max(LoudestSample, _output.Pump(Block));
            return voice;
        }

        public void SetStereoGains(AudioVoiceHandle voice, float leftGain, float rightGain) => _inner.SetStereoGains(voice, leftGain, rightGain);
        public void SetParameters(AudioVoiceHandle voice, in AudioVoiceParameters parameters) => _inner.SetParameters(voice, parameters);
        public void SetVolume(AudioVoiceHandle voice, float volume) => _inner.SetVolume(voice, volume);
        public AudioVoiceState GetState(AudioVoiceHandle voice) => _inner.GetState(voice);
        public void Pause(AudioVoiceHandle voice) => _inner.Pause(voice);
        public void Resume(AudioVoiceHandle voice) => _inner.Resume(voice);
        public void Stop(AudioVoiceHandle voice) => _inner.Stop(voice);
        public void Release(AudioVoiceHandle voice) => _inner.Release(voice);
        public void StopAll() => _inner.StopAll();
        public AudioVoiceHandle CreateStreamingVoice(int sampleRate, int channelCount, in AudioVoiceParameters parameters)
            => _inner.CreateStreamingVoice(sampleRate, channelCount, parameters);
        public void SubmitBuffer(AudioVoiceHandle voice, byte[] buffer, int offset, int count) => _inner.SubmitBuffer(voice, buffer, offset, count);
        public int GetPendingBufferCount(AudioVoiceHandle voice) => _inner.GetPendingBufferCount(voice);
        public void Dispose() => _inner.Dispose();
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
