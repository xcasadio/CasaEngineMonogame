using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>An animation is chosen by itself, not by its name.</summary>
public class AnimatedSpriteSameNameTests
{
    private static readonly Guid SpriteId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    [Fact]
    public void SetCurrentAnimation_PlaysTheSecondOfTwoAnimationsWithOneName_FromItsStart()
    {
        var first = Make("walk", 1f);
        var second = Make("walk", 2f);
        var component = CreateWith(first, second);
        component.SetCurrentAnimation(first, true);
        component.AdvanceLogicalTicks(10);

        component.SetCurrentAnimation(second, false);

        Assert.Same(second, component.CurrentAnimation);
        Assert.Equal(0, component.LogicalTick);
        Assert.Equal(100, component.LogicalDurationTicks);
    }

    [Fact]
    public void SetCurrentAnimation_LetsTheAnimationThatIsPlayingGoOn()
    {
        var first = Make("walk", 1f);
        var component = CreateWith(first, Make("walk", 2f));
        component.SetCurrentAnimation(first, true);
        component.AdvanceLogicalTicks(10);

        component.SetCurrentAnimation(first, false);

        Assert.Equal(10, component.LogicalTick);
    }

    private static AnimatedSpriteComponent CreateWith(params Animation2d[] animations)
    {
        var component = AnimatedSpriteClockTestHost.Create(out _, out _);
        foreach (var animation in animations)
        {
            component.AddAnimation(animation);
        }

        component.SetLogicalTickRate(50);
        return component;
    }

    private static Animation2d Make(string name, float durationSeconds)
    {
        var data = new Animation2dData { Name = name, AnimationType = AnimationType.Once };
        data.Parts.Add(new Animation2dPartData { Id = "sprite", DefaultSpriteId = SpriteId });
        var track = new Animation2dTrackData { TargetPartId = "sprite", Property = Animation2dTrackProperty.Sprite };
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0f, SpriteId));
        track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(durationSeconds, SpriteId));
        data.Tracks.Add(track);
        return new Animation2d(data);
    }
}
