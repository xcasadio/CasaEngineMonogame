using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// The reasons a voice is paused (ADR-0419): its owner holds it (O), the service paused everything (S), the game paused it (C).
/// It plays only when none is left, whatever the order. A <c>Resume</c> of the game wins over the pause of the service, as before.
/// </summary>
public class AudioServiceHeldVoiceTests
{
    [Theory]
    [InlineData("OS", "OS")]
    [InlineData("OS", "SO")]
    [InlineData("SO", "OS")]
    [InlineData("SO", "SO")]
    [InlineData("OC", "OC")]
    [InlineData("OC", "CO")]
    [InlineData("CO", "OC")]
    [InlineData("CO", "CO")]
    [InlineData("COS", "OSC")]
    [InlineData("SOC", "OSC")]
    public void AVoice_PlaysAgainOnlyWhenNoReasonIsLeft(string starts, string ends)
    {
        var service = new AudioService(new FakeAudioBackend());
        var voice = service.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);

        foreach (var reason in starts)
        {
            Set(service, voice, reason, true);
            Assert.False(service.IsPlaying(voice));
        }

        for (var index = 0; index < ends.Length; index++)
        {
            Assert.False(service.IsPlaying(voice), $"playing again before {ends[index]} ended");
            Set(service, voice, ends[index], false);
        }

        Assert.True(service.IsPlaying(voice));
    }

    [Fact]
    public void HoldingAndLettingGo_CanBeRepeated()
    {
        var service = new AudioService(new FakeAudioBackend());
        var voice = service.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);

        service.SetHeldByOwner(voice, false);
        Assert.True(service.IsPlaying(voice));
        service.SetHeldByOwner(voice, true);
        service.SetHeldByOwner(voice, true);
        Assert.False(service.IsPlaying(voice));
        service.SetHeldByOwner(voice, false);
        service.SetHeldByOwner(voice, false);
        Assert.True(service.IsPlaying(voice));
    }

    [Fact]
    public void LettingGo_DoesNotResumeAVoiceTheGamePaused()
    {
        var service = new AudioService(new FakeAudioBackend());
        var voice = service.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        service.Pause(voice);

        service.SetHeldByOwner(voice, false);

        Assert.False(service.IsPlaying(voice));
    }

    [Fact]
    public void TheNextVoiceOfTheSlot_IsNotHeld()
    {
        var service = new AudioService(new FakeAudioBackend());
        var first = service.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        service.SetHeldByOwner(first, true);
        service.Stop(first);

        var second = service.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        service.SetHeldByOwner(first, true);

        Assert.Equal(first.Index, second.Index);
        Assert.True(service.IsPlaying(second));
        service.PauseAllExceptBus(null);
        service.ResumeAllExceptBus(null);
        Assert.True(service.IsPlaying(second));
    }

    [Fact]
    public void AStreamPausedBeforeItStarts_IsResumedWithTheOthers()
    {
        var service = new AudioService(new FakeAudioBackend());
        var voice = service.PlayStream(48000, 2, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.Pause(voice);
        service.StartVoice(voice);
        Assert.True(service.IsPlaying(voice));

        service.PauseAllExceptBus(null);
        service.ResumeAllExceptBus(null);

        Assert.True(service.IsPlaying(voice));
    }

    private static void Set(AudioService service, AudioVoiceHandle voice, char reason, bool isPaused)
    {
        switch (reason)
        {
            case 'O':
                service.SetHeldByOwner(voice, isPaused);
                break;

            case 'S' when isPaused:
                service.PauseAllExceptBus(AudioBusNames.Editor);
                break;

            case 'S':
                service.ResumeAllExceptBus(AudioBusNames.Editor);
                break;

            case 'C' when isPaused:
                service.Pause(voice);
                break;

            default:
                service.Resume(voice);
                break;
        }
    }
}
