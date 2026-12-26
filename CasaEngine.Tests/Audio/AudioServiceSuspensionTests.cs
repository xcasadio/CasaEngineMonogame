using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// The suspension of a game audio by a debug tool: a fourth reason of silence, apart from the pauses of the game.
/// </summary>
public class AudioServiceSuspensionTests
{
    private const float Precision = 0.0001f;

    private static (AudioService Service, FakeAudioBackend Backend) CreateService()
    {
        var backend = new FakeAudioBackend();
        var service = new AudioService(backend) { ClipProvider = new FakeAudioClipProvider() };
        return (service, backend);
    }

    private static AudioVoiceHandle Play(AudioService service, string bus = AudioBusNames.Sfx, object owner = null)
    {
        return service.PlayClip(new FakeAudioClip(), bus, AudioVoiceParameters.Default, owner);
    }

    private static void Suspend(AudioService service) => service.SetSuspended(true, AudioBusNames.Editor);

    private static void Resume(AudioService service) => service.SetSuspended(false, AudioBusNames.Editor);

    [Fact]
    public void APlayingVoice_IsSilencedAndResumed()
    {
        var (service, backend) = CreateService();
        var voice = Play(service);

        Suspend(service);
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(voice));

        Resume(service);
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
    }

    [Fact]
    public void AVoiceStartedDuringTheSuspension_IsSilencedUntilTheResume()
    {
        var (service, backend) = CreateService();
        Suspend(service);

        var clip = Play(service);
        var stream = service.PlayStream(48000, 2, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.StartVoice(stream);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(clip));
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(stream));

        Resume(service);

        Assert.Equal(AudioVoiceState.Playing, backend.GetState(clip));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(stream));
    }

    [Fact]
    public void AVoiceTheGamePaused_StaysPaused()
    {
        var (service, backend) = CreateService();
        var before = Play(service);
        var during = Play(service);
        service.Pause(before);

        Suspend(service);
        service.Pause(during);
        Resume(service);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(before));
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(during));
    }

    [Fact]
    public void AGameResume_DuringTheSuspension_IsHeardAtTheResumeOnly()
    {
        var (service, backend) = CreateService();
        var voice = Play(service);
        service.Pause(voice);
        Suspend(service);

        service.Resume(voice);
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(voice));

        Resume(service);
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
    }

    [Fact]
    public void PauseAllExceptBus_MadeBeforeOrDuringTheSuspension_StillHoldsTheVoices()
    {
        var (service, backend) = CreateService();
        var before = Play(service);
        service.PauseAllExceptBus(AudioBusNames.Editor);
        Suspend(service);
        Resume(service);
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(before));

        service.ResumeAllExceptBus(AudioBusNames.Editor);
        Suspend(service);
        var during = Play(service);
        service.PauseAllExceptBus(AudioBusNames.Editor);
        Resume(service);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(before));
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(during));

        service.ResumeAllExceptBus(AudioBusNames.Editor);
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(before));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(during));
    }

    [Fact]
    public void AVoiceItsOwnerHolds_StaysHeld_AndOneLetGoDuringTheSuspensionWaitsForTheResume()
    {
        var (service, backend) = CreateService();
        var held = Play(service);
        var letGo = Play(service);
        service.SetHeldByOwner(held, true);
        service.SetHeldByOwner(letGo, true);
        Suspend(service);

        service.SetHeldByOwner(letGo, false);
        Assert.Equal(AudioVoiceState.Paused, backend.GetState(letGo));

        Resume(service);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(held));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(letGo));
    }

    [Fact]
    public void ThePreservedBus_KeepsPlaying()
    {
        var (service, backend) = CreateService();
        var before = Play(service, AudioBusNames.Editor);
        Suspend(service);
        var during = Play(service, AudioBusNames.Editor);

        Assert.Equal(AudioVoiceState.Playing, backend.GetState(before));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(during));
    }

    [Fact]
    public void WithoutAPreservedBus_EverythingIsSilenced()
    {
        var (service, backend) = CreateService();
        var voice = Play(service, AudioBusNames.Editor);

        service.SetSuspended(true, null);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(voice));
    }

    [Fact]
    public void TheGame_SeesAVoiceSilencedByTheSuspensionAsPlaying()
    {
        var (service, _) = CreateService();
        var voice = Play(service);
        var paused = Play(service);
        service.Pause(paused);
        Suspend(service);
        var during = Play(service);

        Assert.True(service.IsPlaying(voice));
        Assert.True(service.IsPlaying(during));
        Assert.False(service.IsPlaying(paused));
    }

    [Fact]
    public void AVoiceFade_DoesNotAdvance_AndContinuesForItsRemainingTime()
    {
        var (service, _) = CreateService();
        var voice = Play(service);
        service.FadeVoice(voice, 0f, 2f);
        service.Update(1f);
        Assert.Equal(0.5f, service.GetVoiceVolume(voice), Precision);

        Suspend(service);
        service.Update(10f);
        Assert.Equal(0.5f, service.GetVoiceVolume(voice), Precision);

        Resume(service);
        service.Update(0.5f);
        Assert.Equal(0.25f, service.GetVoiceVolume(voice), Precision);
    }

    [Fact]
    public void AFadeAskedDuringTheSuspension_WaitsForTheResume_AndAFadeOnThePreservedBusRuns()
    {
        var (service, _) = CreateService();
        var voice = Play(service);
        var preview = Play(service, AudioBusNames.Editor);
        Suspend(service);
        service.FadeVoice(voice, 0f, 2f);
        service.FadeVoice(preview, 0f, 2f);

        service.Update(1f);

        Assert.Equal(1f, service.GetVoiceVolume(voice), Precision);
        Assert.Equal(0.5f, service.GetVoiceVolume(preview), Precision);
    }

    [Fact]
    public void ABusFade_DoesNotAdvance()
    {
        var (service, _) = CreateService();
        var sfx = service.Mixer.GetBus(AudioBusNames.Sfx);
        service.FadeBus(AudioBusNames.Sfx, 0f, 2f);
        service.Update(1f);

        Suspend(service);
        service.Update(10f);
        Assert.Equal(0.5f, sfx.Volume, Precision);

        Resume(service);
        service.Update(0.5f);
        Assert.Equal(0.25f, sfx.Volume, Precision);
    }
}
