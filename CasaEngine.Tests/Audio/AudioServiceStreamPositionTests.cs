using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>Played position of a streaming voice, derived from the buffers the backend reports as consumed (ADR-0162).</summary>
public class AudioServiceStreamPositionTests
{
    private const int StereoFrameBytes = 4;

    private static AudioService CreateService(out FakeAudioBackend backend)
    {
        backend = new FakeAudioBackend();
        return new AudioService(backend);
    }

    private static AudioVoiceHandle OpenStereoStream(AudioService service)
        => service.PlayStream(22050, 2, AudioBusNames.Sfx, AudioVoiceParameters.Default);

    [Fact]
    public void BeforeAnyBufferIsConsumed_TheDefaultIsZero()
    {
        var service = CreateService(out _);
        var voice = OpenStereoStream(service);

        Assert.Equal(0, service.GetStreamPlayedFrames(voice));

        service.SubmitStreamBuffer(voice, new byte[100 * StereoFrameBytes], 0, 100 * StereoFrameBytes);
        service.StartVoice(voice);

        Assert.Equal(0, service.GetStreamPlayedFrames(voice));
    }

    [Fact]
    public void TheCountFollowsConsumedBuffers_WhateverTheirSizes()
    {
        var service = CreateService(out var backend);
        var voice = OpenStereoStream(service);
        var sizesInFrames = new[] { 100, 40, 250, 7 };
        foreach (var frames in sizesInFrames)
        {
            service.SubmitStreamBuffer(voice, new byte[frames * StereoFrameBytes], 0, frames * StereoFrameBytes);
        }

        var expected = new long[] { 100, 140, 390, 397 };
        for (var i = 0; i < expected.Length; i++)
        {
            backend.ConsumeBuffers(voice, 1);
            Assert.Equal(expected[i], service.GetStreamPlayedFrames(voice));
        }
    }

    [Fact]
    public void TheCountIsMonotoneAndBoundedBySubmittedFrames_ThroughMoreBuffersThanTheHistoryHolds()
    {
        var service = CreateService(out var backend);
        var voice = OpenStereoStream(service);
        var buffer = new byte[10 * StereoFrameBytes];
        var total = AudioService.StreamPositionHistoryCapacity * 3;
        var previous = 0L;
        var submittedFrames = 0L;

        for (var i = 1; i <= total; i++)
        {
            service.SubmitStreamBuffer(voice, buffer, 0, buffer.Length);
            submittedFrames += 10;

            if (i > 4)
            {
                backend.ConsumeBuffers(voice, 1);
            }

            var played = service.GetStreamPlayedFrames(voice);
            Assert.True(played >= previous);
            Assert.True(played <= submittedFrames);
            Assert.Equal(10L * Math.Max(0, i - 4), played);
            previous = played;
        }
    }

    [Fact]
    public void TheCountStaysAtWhatWasSubmitted_WhenTheVoiceStarves()
    {
        var service = CreateService(out var backend);
        var voice = OpenStereoStream(service);
        service.SubmitStreamBuffer(voice, new byte[50 * StereoFrameBytes], 0, 50 * StereoFrameBytes);

        backend.ConsumeBuffers(voice, 5);

        Assert.Equal(50, service.GetStreamPlayedFrames(voice));
    }

    [Fact]
    public void AMonoStream_CountsFramesNotSamples()
    {
        var service = CreateService(out var backend);
        var voice = service.PlayStream(22050, 1, AudioBusNames.Sfx, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(voice, new byte[200], 0, 200);

        backend.ConsumeBuffers(voice);

        Assert.Equal(100, service.GetStreamPlayedFrames(voice));
    }

    [Fact]
    public void AReusedSlot_StartsFromZeroAgain()
    {
        var service = CreateService(out var backend);
        var first = OpenStereoStream(service);
        service.SubmitStreamBuffer(first, new byte[80 * StereoFrameBytes], 0, 80 * StereoFrameBytes);
        backend.ConsumeBuffers(first);
        Assert.Equal(80, service.GetStreamPlayedFrames(first));
        service.Stop(first);

        var second = OpenStereoStream(service);

        Assert.Equal(first.Index, second.Index);
        Assert.Equal(0, service.GetStreamPlayedFrames(second));
        Assert.Equal(0, service.GetStreamPlayedFrames(first));
    }

    [Fact]
    public void AResidentVoice_AStaleHandleAndNone_ReadZero()
    {
        var service = CreateService(out _);
        var provider = new FakeAudioClipProvider();
        service.ClipProvider = provider;
        var resident = service.PlaySound(new SoundAsset { AudioFileAssetId = provider.Register(new FakeAudioClip()) });
        var stale = OpenStereoStream(service);
        service.Stop(stale);

        Assert.Equal(0, service.GetStreamPlayedFrames(resident));
        Assert.Equal(0, service.GetStreamPlayedFrames(stale));
        Assert.Equal(0, service.GetStreamPlayedFrames(AudioVoiceHandle.None));
    }

    [Fact]
    public void OnTheSoftwareBackend_TheCountAdvancesWithTheMixerAndFreezesWhilePaused()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 4);
        var service = new AudioService(backend);
        var voice = service.PlayStream(48000, 1, AudioBusNames.Sfx, AudioVoiceParameters.Default);
        var buffer = new byte[100 * 2];
        for (var i = 0; i < 5; i++)
        {
            service.SubmitStreamBuffer(voice, buffer, 0, buffer.Length);
        }

        output.Pump(300);
        Assert.Equal(0, service.GetStreamPlayedFrames(voice));

        service.StartVoice(voice);
        output.Pump(250);
        var running = service.GetStreamPlayedFrames(voice);
        Assert.InRange(running, 100, 300);
        Assert.Equal(0, running % 100);

        service.Pause(voice);
        output.Pump(1000);
        var frozen = service.GetStreamPlayedFrames(voice);
        output.Pump(1000);
        Assert.Equal(frozen, service.GetStreamPlayedFrames(voice));

        service.Resume(voice);
        output.Pump(1000);
        Assert.Equal(500, service.GetStreamPlayedFrames(voice));
    }
}
