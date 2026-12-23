using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Tests.Audio.Spatial;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary><see cref="AudioService.OutputMode"/> with and without the backend capability (ADR-0405).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AudioServiceOutputModeTests
{
    private const int Block = 480;

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private static PcmAudioClip LeftOnlyClip()
    {
        var samples = new short[48000 * 2];

        for (var i = 0; i < samples.Length; i += 2)
        {
            samples[i] = 16384;
        }

        return new PcmAudioClip(samples, 48000, 2);
    }

    private static (float Left, float Right) Settle(AudioService service, OfflineAudioOutput output)
    {
        for (var i = 0; i < 4; i++)
        {
            service.Update(0.01f);
            output.Pump(Block);
        }

        return (output.LastBlock[^2], output.LastBlock[^1]);
    }

    [Fact]
    public void TheOutput_IsInStereoByDefault_AndFollowsTheModeWhileAVoicePlays()
    {
        var output = new OfflineAudioOutput();
        using var service = new AudioService(new SoftwareAudioBackend(output, 8));
        var voice = service.PlayClip(LeftOnlyClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);

        Assert.Equal(AudioOutputMode.Stereo, service.OutputMode);
        var stereo = Settle(service, output);
        Assert.Equal(0f, stereo.Right);
        Assert.True(stereo.Left > 0.1f);

        service.OutputMode = AudioOutputMode.Mono;
        var mono = Settle(service, output);
        Assert.Equal(AudioOutputMode.Mono, service.OutputMode);
        Assert.Equal(stereo.Left / 2f, mono.Left, 1e-4f);
        Assert.Equal(mono.Left, mono.Right);
        Assert.True(service.IsAlive(voice));

        service.OutputMode = AudioOutputMode.Stereo;
        Assert.Equal(stereo, Settle(service, output));
    }

    [Fact]
    public void OpeningAProject_GivesTheOutputBackInStereo()
    {
        var output = new OfflineAudioOutput();
        using var service = new AudioService(new SoftwareAudioBackend(output, 8));
        service.PlayClip(LeftOnlyClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        service.OutputMode = AudioOutputMode.Mono;
        Settle(service, output);

        ProjectAudioSettings.Apply(service, new ProjectSettings());

        Assert.Equal(AudioOutputMode.Stereo, service.OutputMode);
        Assert.Equal(0f, Settle(service, output).Right);
    }

    [Fact]
    public void ARefusedCommand_IsSentAgainAtTheNextUpdate_AndOnlyUntilItPasses()
    {
        var backend = new RefusingBackend { Refusals = 2 };
        using var service = new AudioService(backend);

        service.OutputMode = AudioOutputMode.Mono;
        service.Update(0.01f);
        service.Update(0.01f);
        service.Update(0.01f);

        Assert.Equal(new[] { AudioOutputMode.Mono, AudioOutputMode.Mono, AudioOutputMode.Mono }, backend.Received);
    }

    [Fact]
    public void WithoutTheCapability_TheModeIsKept_AndOneLineSaysWhy()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            using var service = new AudioService(new FakeAudioBackend());
            ProjectAudioSettings.Apply(service, new ProjectSettings());
            Assert.DoesNotContain(logger.Warnings, warning => warning.Contains("stereo"));

            service.OutputMode = AudioOutputMode.Mono;
            service.OutputMode = AudioOutputMode.Stereo;
            service.OutputMode = AudioOutputMode.Mono;
            service.Update(0.01f);

            Assert.Equal(AudioOutputMode.Mono, service.OutputMode);
        }
        finally
        {
            Logs.Close();
        }

        Assert.Single(logger.Warnings, warning => warning.Contains("stays in stereo"));
    }

    [Fact]
    public void TheMonoGameBackend_HasNoFinalMix_SoItDoesNotClaimTheCapability()
    {
        Assert.False(typeof(IAudioOutputModeBackend).IsAssignableFrom(typeof(MonoGameAudioBackend)));
        Assert.True(typeof(IAudioOutputModeBackend).IsAssignableFrom(typeof(SoftwareAudioBackend)));
    }

    [Fact]
    public void AnUnknownMode_IsRefused()
    {
        using var service = new AudioService(new FakeAudioBackend());

        Assert.Throws<ArgumentOutOfRangeException>(() => service.OutputMode = (AudioOutputMode)7);
        Assert.Equal(AudioOutputMode.Stereo, service.OutputMode);
    }

    private sealed class RefusingBackend : StartRecordingBackend, IAudioOutputModeBackend
    {
        public int Refusals { get; set; }

        public List<AudioOutputMode> Received { get; } = new();

        public bool TrySetOutputMode(AudioOutputMode mode)
        {
            Received.Add(mode);
            return Refusals-- <= 0;
        }
    }
}
