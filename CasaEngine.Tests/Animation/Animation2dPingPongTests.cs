using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// A PingPong 2D animation plays forward then backward without end (ADR-0580). The animation lasts 1 s, with one image per
/// eighth of a second, and one event at 0 s, one at 0.3 s and one at its duration.
/// </summary>
public class Animation2dPingPongTests
{
    private const string Start = "start";
    private const string Middle = "middle";
    private const string Turn = "turn";

    private static Animation2dData Data()
    {
        var data = new Animation2dData { Name = "pingpong", AnimationType = AnimationType.PingPong };
        data.Parts.Add(new Animation2dPartData { Id = "a" });
        var track = new Animation2dTrackData { TargetPartId = "a", Property = Animation2dTrackProperty.Position };
        for (var image = 0; image <= 8; image++)
        {
            track.PositionKeyframes.Add(new Animation2dVector2KeyframeData(image / 8f, new Vector2(image, 0f)));
        }

        data.Tracks.Add(track);
        data.Events.Add(new AnimationEventAsset(0f, Start, Guid.Empty, "a"));
        data.Events.Add(new AnimationEventAsset(0.3f, Middle, Guid.Empty, "a"));
        data.Events.Add(new AnimationEventAsset(1f, Turn, Guid.Empty, "a"));
        return data;
    }

    private static Animation2dCompositionSampler Sampler(List<string> log)
    {
        var sampler = new Animation2dCompositionSampler(Animation2dCompositionAdapter.Create(Data()));
        sampler.AnimationEventTriggered += animationEvent => log.Add(animationEvent.EventName);
        return sampler;
    }

    private static float Image(Animation2dCompositionSampler sampler)
    {
        Assert.True(sampler.RuntimeState.TryGetPart("a", out var part));
        return part.Position.X;
    }

    [Theory]
    [InlineData(0.5f, 0.5f, 4f)]
    [InlineData(1f, 1f, 8f)]
    [InlineData(1.25f, 0.75f, 6f)]
    [InlineData(1.875f, 0.125f, 1f)]
    [InlineData(2.25f, 0.25f, 2f)]
    [InlineData(5.25f, 0.75f, 6f)]
    public void TheClip_GoesForthAndBack_AndNeverFinishes(float elapsed, float time, float image)
    {
        var sampler = Sampler(new List<string>());

        Assert.False(sampler.Update(elapsed));

        Assert.False(sampler.IsFinished);
        Assert.Equal(time, sampler.CurrentTime, 4);
        Assert.Equal(image, Image(sampler));
    }

    [Theory]
    [InlineData(0.25f, 1)]
    [InlineData(2.25f, 1)]
    public void ASeek_PlacesTheElapsedTime_WithoutAnyEvent(float seek, int turnsAfterTwoSeconds)
    {
        var log = new List<string>();
        var sampler = Sampler(log);

        sampler.Seek(seek);

        Assert.Empty(log);
        Assert.False(sampler.IsFinished);
        Assert.Equal(0.25f, sampler.CurrentTime, 4);

        sampler.Update(2f);

        Assert.Equal(turnsAfterTwoSeconds, sampler.LastUpdateLoopTurns);
        Assert.Equal(0.25f, sampler.CurrentTime, 4);
    }

    [Fact]
    public void AnEvent_FiresOnTheWayForthAndOnTheWayBack()
    {
        var log = new List<string>();
        var times = new List<float>();
        var sampler = Sampler(log);
        var elapsed = 0f;
        sampler.AnimationEventTriggered += _ => times.Add(elapsed);

        // One period and a half: 0 s and the duration are turn points, each raised once per passage.
        for (var update = 1; update <= 305; update++)
        {
            elapsed = update / 100f;
            sampler.Update(0.01f);
        }

        Assert.Equal([Start, Middle, Turn, Middle, Start, Middle, Turn], log);
        float[] expected = [0.01f, 0.3f, 1f, 1.7f, 2f, 2.3f, 3f];
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.InRange(times[index], expected[index] - 0.011f, expected[index] + 0.011f);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(273)]
    public void TheSameTime_GivesTheSameImageAndEvents_AtEveryRate(int updates)
    {
        var log = new List<string>();
        var sampler = Sampler(log);
        var turns = 0;

        for (var update = 0; update < updates; update++)
        {
            sampler.Update(5.3f / updates);
            turns += sampler.LastUpdateLoopTurns;
        }

        string[] period = [Middle, Turn, Middle, Start];
        Assert.Equal([Start, .. period, .. period, Middle, Turn], log);
        Assert.Equal(2, turns);
        Assert.Equal(5f, Image(sampler));
    }

    private static AnimatedSpriteComponent Component(out List<string> log)
    {
        var component = AnimatedSpriteClockTestHost.Create(out _, out _);
        component.AddAnimation(new Animation2d(Data()));
        var events = new List<string>();
        component.AnimationFinished += (_, _) => events.Add("finished");
        component.AnimationLooped += (_, _) => events.Add("looped");
        log = events;
        return component;
    }

    [Fact]
    public void TheComponent_RaisesTheLoop_AtTheEndOfEachPeriod()
    {
        var component = Component(out var log);
        component.SetCurrentAnimation(0, true);

        component.Update(1.5f);
        Assert.Empty(log);

        component.Update(0.5f);
        component.Update(2f);

        Assert.Equal(["looped", "looped"], log);
    }

    [Fact]
    public void TheLogicalClock_CountsAWholePeriod_ForOneLoop()
    {
        var component = Component(out var log);
        component.SetLogicalTickRate(60);
        component.SetCurrentAnimation(0, true);

        Assert.Equal(120, component.LogicalDurationTicks);

        component.AdvanceLogicalTicks(119);
        Assert.Empty(log);

        component.AdvanceLogicalTicks(1);
        Assert.Equal(["looped"], log);
        Assert.Equal(0, component.LogicalTick);
    }
}
