using CasaEngine.Core.Time;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Cutscenes;
using Xunit;
using static CasaEngine.Tests.Cutscenes.HeldSoundFixture;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0419: the named sounds of a play are silent while its time is stopped, and go on where they were afterwards.</summary>
public sealed class HeldCutsceneSoundPauseTests
{
    [Fact]
    public void ATimeScaleOfZero_PausesTheNamedSoundOnly_AndOneResumesIt()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Sound(), Wait(100f));

        fixture.Tick(timeScale: 0f);
        fixture.Tick(timeScale: 0f);
        Assert.False(fixture.Service.IsPlaying(FirstVoice));
        Assert.True(fixture.Service.IsAlive(FirstVoice));
        Assert.True(fixture.Service.IsPlaying(SecondVoice));

        fixture.Tick(timeScale: 1f);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
        Assert.Equal(2, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ASlowTimeScale_LeavesTheSoundAlone()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.Tick(timeScale: 0.01f);

        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AnUpdateOfNoTimeAtFullScale_IsNotAPause()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.Tick(0f);

        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ASoundStartedWhileTheTimeIsStopped_StartsSilent()
    {
        var fixture = new HeldSoundFixture();
        fixture.Director.Play(Asset(Sound("charge"), Wait(100f)));

        fixture.Tick(timeScale: 0f);
        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.True(fixture.Service.IsAlive(FirstVoice));
        Assert.False(fixture.Service.IsPlaying(FirstVoice));

        fixture.Tick();
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ASoundStartedWhileTheTimeIsStopped_IsSilentFromItsStart_NotFromTheEndOfTheUpdate()
    {
        var fixture = new HeldSoundFixture();
        fixture.Director.Play(Asset(Sound("charge"), Wait(100f)));

        // The coroutines only: the audio thread may render a block before the end of the update of the world.
        fixture.World.RuntimeSystems.Update(new FrameTime(0f, 0.25f, 0f, 0f, 0f, 1));

        Assert.True(fixture.Service.IsAlive(FirstVoice));
        Assert.False(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ASleepingWorld_PausesTheNamedSoundsOfAllItsDirectors()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector manual = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        fixture.Play(Sound("charge"), Wait(100f));
        manual.Play(Asset(Sound("hum"), Wait(100f)));
        manual.Step();
        fixture.Director.Play(Asset(Sound("charge"), Sound(), Wait(100f)));
        fixture.Tick(0f);
        fixture.Service.Update(1f);
        Assert.Equal(3, fixture.Service.ActiveVoiceCount);

        fixture.World.Sleep();
        Assert.Equal(1, PlayingCount(fixture));

        fixture.World.Wake();
        Assert.Equal(1, PlayingCount(fixture));
        fixture.Tick();
        Assert.Equal(3, PlayingCount(fixture));
    }

    [Fact]
    public void AWorldThatWakesWhileTheTimeIsStopped_KeepsTheSoundSilent()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.World.Sleep();
        fixture.World.Wake();
        fixture.Tick(timeScale: 0f);
        Assert.False(fixture.Service.IsPlaying(FirstVoice));

        fixture.Tick();
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ASoundStartedByAStepOfASleepingWorld_StartsSilent()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector manual = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        manual.Play(Asset(Sound("hum"), Wait(100f)));
        fixture.World.Sleep();

        manual.Step();
        Assert.True(fixture.Service.IsAlive(FirstVoice));
        Assert.False(fixture.Service.IsPlaying(FirstVoice));

        fixture.World.Wake();
        manual.Step();
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AGameDrivenClock_IgnoresTheTimeScale_AndIsPausedByTheService()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector manual = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        manual.Play(Asset(Sound("hum"), Wait(100f)));
        manual.Step();

        fixture.Tick(timeScale: 0f);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));

        fixture.Service.PauseAllExceptBus(AudioBusNames.Editor);
        fixture.Tick();
        manual.Step();
        Assert.False(fixture.Service.IsPlaying(FirstVoice));

        fixture.Service.ResumeAllExceptBus(AudioBusNames.Editor);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ThePauseOfTheServiceAndTheStoppedTime_AddUp()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.Tick(timeScale: 0f);
        fixture.Service.PauseAllExceptBus(AudioBusNames.Editor);
        fixture.Tick();
        Assert.False(fixture.Service.IsPlaying(FirstVoice));
        fixture.Service.ResumeAllExceptBus(AudioBusNames.Editor);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));

        fixture.Service.PauseAllExceptBus(AudioBusNames.Editor);
        fixture.Tick(timeScale: 0f);
        fixture.Service.ResumeAllExceptBus(AudioBusNames.Editor);
        Assert.False(fixture.Service.IsPlaying(FirstVoice));
        fixture.Tick();
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void ASoundTheGamePaused_StaysPausedWhenTheTimeGoesOn()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));
        fixture.Service.Pause(FirstVoice);

        fixture.Tick(timeScale: 0f);
        fixture.Tick();
        Assert.False(fixture.Service.IsPlaying(FirstVoice));

        fixture.Service.Resume(FirstVoice);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AStopWhileTheTimeIsStopped_IsImmediate()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));
        fixture.Tick(timeScale: 0f);

        fixture.Director.Stop();

        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }

    private static int PlayingCount(HeldSoundFixture fixture)
    {
        int count = 0;
        for (int index = 0; index < 4; index++)
        {
            for (int generation = 0; generation < 3; generation++)
            {
                count += fixture.Service.IsPlaying(new(index, generation)) ? 1 : 0;
            }
        }

        return count;
    }
}
