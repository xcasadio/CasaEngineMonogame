using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// An event at 0 s of a 2D animation fires once at the first update of a playback, and once each time a loop returns to its
/// start. The animations last 0.5 s; the event of the part "a" at 0.2 s comes before those at 0 s in the list.
/// </summary>
public class Animation2dStartEventTests
{
    private const string Start = "start";
    private const string Middle = "middle";
    private const string End = "end";

    private static Animation2dData Data(string name, AnimationType type, float duration = 0.5f)
    {
        var data = new Animation2dData { Name = name, AnimationType = type };
        data.Parts.Add(new Animation2dPartData { Id = "a" });
        data.Parts.Add(new Animation2dPartData { Id = "b" });
        var track = new Animation2dTrackData { TargetPartId = "a", Property = Animation2dTrackProperty.Visible };
        track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(0f, true));
        if (duration > 0f)
        {
            track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(duration, true));
            data.Events.Add(new AnimationEventAsset(0.2f, Middle, Guid.Empty, "a"));
            data.Events.Add(new AnimationEventAsset(duration, End, Guid.Empty, "a"));
        }

        data.Tracks.Add(track);
        data.Events.Add(new AnimationEventAsset(0f, Start, Guid.Empty, "b"));
        return data;
    }

    private static Animation2dCompositionSampler Sampler(AnimationType type, List<string> log, float duration = 0.5f)
    {
        var sampler = new Animation2dCompositionSampler(Animation2dCompositionAdapter.Create(Data("sampled", type, duration)));
        sampler.AnimationEventTriggered += animationEvent => log.Add(animationEvent.EventName);
        return sampler;
    }

    private static AnimatedSpriteComponent Component(List<string> log)
    {
        var component = AnimatedSpriteClockTestHost.Create(out _, out _);
        component.AddAnimation(new Animation2d(Data("once", AnimationType.Once)));
        component.AddAnimation(new Animation2d(Data("loop", AnimationType.Loop)));
        component.AnimationEventTriggered += (_, animationEvent) => log.Add(animationEvent.EventName);
        return component;
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AOnceAnimation_FiresItOnce_InTheFirstUpdate(int rate)
    {
        var log = new List<string>();
        var sampler = Sampler(AnimationType.Once, log);

        sampler.Update(1f / rate);
        Assert.Equal([Start], log);

        for (var update = 1; update < rate; update++)
        {
            sampler.Update(1f / rate);
        }

        Assert.True(sampler.IsFinished);
        Assert.Equal([Start, Middle, End], log);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void ALoop_FiresItOnceAtTheStartAndOnceAtEachTurn(int rate)
    {
        var log = new List<string>();
        var sampler = Sampler(AnimationType.Loop, log);
        var turns = 0;

        //1.1 s: two turns, then part of a third.
        for (var update = 0; update < rate * 11 / 10; update++)
        {
            sampler.Update(1f / rate);
            turns += sampler.LastUpdateLoopTurns;
        }

        Assert.Equal(2, turns);
        Assert.Equal([Start, Middle, End, Start, Middle, End, Start], log);
    }

    [Fact]
    public void AStepThatLandsOnTheEndOfTheLoop_FiresItInThatStepOnly()
    {
        var log = new List<string>();
        var sampler = Sampler(AnimationType.Loop, log);
        sampler.Update(0.25f);
        log.Clear();

        sampler.Update(0.25f);
        Assert.Equal(0f, sampler.CurrentTime);
        Assert.Equal([End, Start], log);

        sampler.Update(0f);
        sampler.Update(0.1f);
        Assert.Equal([End, Start], log);
    }

    [Fact]
    public void AStepOfSeveralTurns_FiresItAtEachOne()
    {
        var log = new List<string>();

        Sampler(AnimationType.Loop, log).Update(1.1f);

        Assert.Equal([Start, Middle, End, Start, Middle, End, Start], log);
    }

    [Theory]
    [InlineData(AnimationType.Once)]
    [InlineData(AnimationType.Loop)]
    public void AnAnimationWithoutDuration_FiresItOnce(AnimationType type)
    {
        var log = new List<string>();
        var sampler = Sampler(type, log, duration: 0f);

        sampler.Update(0.1f);
        sampler.Update(0.1f);

        Assert.Equal([Start], log);
    }

    [Fact]
    public void AFirstUpdateOfZeroSecond_FiresIt_AndTheNextOneDoesNot()
    {
        var log = new List<string>();
        var sampler = Sampler(AnimationType.Once, log);

        sampler.Update(0f);
        sampler.Update(0.1f);

        Assert.Equal([Start], log);
    }

    [Theory]
    [InlineData(AnimationType.Once, 0f)]
    [InlineData(AnimationType.Once, 0.1f)]
    [InlineData(AnimationType.Loop, 0f)]
    [InlineData(AnimationType.Loop, 0.1f)]
    public void ASeek_NeverFiresIt_NorDoesTheUpdateThatFollows(AnimationType type, float seconds)
    {
        var log = new List<string>();
        var sampler = Sampler(type, log);

        sampler.Seek(seconds);
        sampler.Update(0.05f);
        sampler.Seek(0f);
        sampler.Update(0.05f);

        Assert.Empty(log);
    }

    [Fact]
    public void AReset_FiresItAgain_EvenFromItsOwnHandler()
    {
        var log = new List<string>();
        var sampler = Sampler(AnimationType.Once, log);
        var resets = 0;
        sampler.AnimationEventTriggered += animationEvent =>
        {
            if (animationEvent.EventName == Start && resets++ == 0)
            {
                sampler.Reset();
            }
        };

        sampler.Update(0.05f);
        sampler.Update(0.05f);
        sampler.Update(0.05f);

        Assert.Equal([Start, Start], log);
    }

    [Fact]
    public void TheComponent_FiresItAtEachLaunch_AndNotWhenTheAnimationGoesOnOrResumes()
    {
        var log = new List<string>();
        var component = Component(log);
        component.SetCurrentAnimation("once", true);
        Assert.Empty(log);
        component.Update(0.05f);
        Assert.Equal([Start], log);

        component.SetCurrentAnimation("once", false);
        component.IsPlaybackPaused = true;
        component.Update(0.05f);
        component.IsPlaybackPaused = false;
        component.Update(0.05f);
        Assert.Equal([Start], log);

        component.SetCurrentAnimation("once", true);
        component.Update(0.05f);
        component.SetCurrentAnimation("loop", false);
        component.Update(0.05f);
        component.SetCurrentAnimation("once", false);
        component.Update(0.05f);
        Assert.Equal([Start, Start, Start, Start], log);
    }

    [Fact]
    public void ALaunchWhilePaused_KeepsItForTheUpdateAfterThePause()
    {
        var log = new List<string>();
        var component = Component(log);
        component.IsPlaybackPaused = true;
        component.SetCurrentAnimation("once", true);
        component.Update(0.05f);
        Assert.Empty(log);

        component.IsPlaybackPaused = false;
        component.Update(0.05f);

        Assert.Equal([Start], log);
    }

    [Theory]
    [InlineData("once")]
    [InlineData("loop")]
    public void APlaybackThatStartsLater_DoesNotFireItAtItsStart(string name)
    {
        var log = new List<string>();
        var component = Component(log);

        component.SetCurrentAnimation(name, true);
        component.SeekCurrentAnimation(0.1f);
        component.Update(0.05f);
        Assert.Empty(log);

        component.SetCurrentAnimation(name, true);
        component.Update(0.05f);
        Assert.Equal([Start], log);
    }

    [Fact]
    public void ALoopThatStartsLater_FiresItWhenItReturnsToItsStart()
    {
        var log = new List<string>();
        var component = Component(log);

        component.SetCurrentAnimation("loop", true);
        component.SeekCurrentAnimation(0.4f);
        component.Update(0.15f);

        Assert.Equal([End, Start], log);
    }

    [Theory]
    [InlineData("once", 30)]
    [InlineData("once", 60)]
    [InlineData("once", 144)]
    [InlineData("loop", 30)]
    [InlineData("loop", 60)]
    [InlineData("loop", 144)]
    public void TheLogicalClock_ChangesNothing(string name, int rate)
    {
        List<string> Play(bool logical)
        {
            var log = new List<string>();
            var component = Component(log);
            if (logical)
            {
                component.SetLogicalTickRate(rate);
            }

            component.SetCurrentAnimation(name, true);
            for (var update = 0; update < rate * 11 / 10; update++)
            {
                component.Update(1f / rate);
                if (logical)
                {
                    component.AdvanceLogicalTicks(1);
                }
            }

            return log;
        }

        var expected = Play(false);

        Assert.Equal(name == "loop" ? 3 : 1, expected.Count(item => item == Start));
        Assert.Equal(expected, Play(true));
    }
}
