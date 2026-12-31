using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Cutscenes;
using Xunit;
using static CasaEngine.Tests.Cutscenes.HeldSoundFixture;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0304 P2: on a director the game advances, a <c>FadeMusic</c> lasts the whole steps of its duration.</summary>
public sealed class ManualClockMusicFadeTests
{
    private const int Rate = 15;

    private static (CutsceneDirector Director, AudioBus Music) Play(HeldSoundFixture fixture, float seconds)
    {
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(Asset(new FadeMusicCutsceneActionData { TargetVolume = 0f, DurationSeconds = seconds }));
        return (director, fixture.Service.Mixer.GetBus(AudioBusNames.Music));
    }

    private static int StepsUntilTheEnd(CutsceneDirector director, int limit)
    {
        for (int step = 1; step <= limit; step++)
        {
            director.Step();
            if (director.GetDebugSnapshot().State != CutsceneRuntimeState.Playing)
            {
                return step;
            }
        }

        return -1;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(59)]
    [InlineData(100)]
    [InlineData(400)]
    public void AFadeOfNSteps_EndsOnTheStepAWaitOfTheSameDurationEndsOn(int steps)
    {
        float seconds = (float)steps / Rate;

        CutsceneDirector waiting = new HeldSoundFixture().World.RuntimeSystems.CreateCutsceneDirector(Rate);
        waiting.Play(Asset(Wait(seconds)));
        (CutsceneDirector fading, AudioBus music) = Play(new HeldSoundFixture(), seconds);

        Assert.Equal(StepsUntilTheEnd(waiting, steps + 3), StepsUntilTheEnd(fading, steps + 3));
        Assert.Equal(0f, music.Volume);
    }

    [Fact]
    public void AFade_RampsTheVolumeStepByStep()
    {
        (CutsceneDirector director, AudioBus music) = Play(new HeldSoundFixture(), 4f / Rate);
        float start = music.Volume;

        // The first step starts the action, which lets no time pass.
        director.Step();
        for (int step = 1; step <= 3; step++)
        {
            director.Step();
            Assert.Equal(start * (1f - step / 4f), music.Volume, 4);
        }
    }

    [Fact]
    public void AFadeOfANonWholeNumberOfSteps_RampsOverTheWholeStepsOfItsDuration()
    {
        // 4.5 steps last 5 (ADR-0304 P2): each step moves by one fifth, as the gestures do.
        (CutsceneDirector director, AudioBus music) = Play(new HeldSoundFixture(), 4.5f / Rate);
        float start = music.Volume;

        director.Step();
        for (int step = 1; step <= 5; step++)
        {
            director.Step();
            Assert.Equal(start * (1f - step / 5f), music.Volume, 4);
        }
    }
}
