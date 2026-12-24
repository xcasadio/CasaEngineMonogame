using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// <see cref="AnimatedSpriteComponent.PlayAnimation"/>: the loop, the speed and the start of one playback (ADR-0423). The
/// images are at 0, 0.25, 0.5 and 0.75 s, and a last key closes the animation at 1 s.
/// </summary>
public class AnimatedSpritePlaybackOptionsTests
{
    private static readonly Guid[] Images =
    {
        new("30000000-0000-0000-0000-000000000000"),
        new("30000000-0000-0000-0000-000000000001"),
        new("30000000-0000-0000-0000-000000000002"),
        new("30000000-0000-0000-0000-000000000003"),
        new("30000000-0000-0000-0000-000000000004"),
    };

    private static Animation2dData Data(string name, AnimationType type)
    {
        var data = new Animation2dData { Name = name, AnimationType = type };
        data.Parts.Add(new Animation2dPartData { Id = "sprite", DefaultSpriteId = Images[0] });
        var track = new Animation2dTrackData { TargetPartId = "sprite", Property = Animation2dTrackProperty.Sprite };
        for (var index = 0; index < Images.Length; index++)
        {
            track.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(index * 0.25f, Images[index]));
        }

        data.Tracks.Add(track);
        return data;
    }

    private static AnimatedSpriteComponent Create()
    {
        var component = AnimatedSpriteClockTestHost.Create(out _, out _);
        component.AddAnimation(new Animation2d(Data("once", AnimationType.Once)));
        component.AddAnimation(new Animation2d(Data("loop", AnimationType.Loop)));
        component.SetCurrentAnimation("once", true);
        return component;
    }

    private static int Image(AnimatedSpriteComponent component)
    {
        Assert.True(component.CurrentCompositionState.TryGetPart("sprite", out var part));
        return Array.IndexOf(Images, part.SpriteId);
    }

    [Fact]
    public void WithoutOptions_FollowsTheAsset()
    {
        var component = Create();

        Assert.True(component.PlayAnimation("loop"));

        Assert.True(component.IsCurrentAnimationLooping);
        component.Update(1.3f);
        Assert.Equal(0.3f, component.CurrentAnimationTimeSeconds, 4);
        Assert.True(component.PlayAnimation("once"));
        Assert.False(component.IsCurrentAnimationLooping);
        component.Update(1.3f);
        Assert.True(component.IsCurrentAnimationFinished);
        Assert.Equal(4, Image(component));
    }

    [Fact]
    public void AnUnknownName_ReturnsFalse_AndChangesNothing()
    {
        var component = Create();
        component.PlayAnimation("loop", speed: 2f);
        component.Update(0.2f);
        var generation = component.AnimationPlayGeneration;

        Assert.False(component.PlayAnimation("missing", false, 3f, 0.5f));

        Assert.Equal("loop", component.CurrentAnimation.Animation2dData.Name);
        Assert.Equal(0.4f, component.CurrentAnimationTimeSeconds, 4);
        Assert.Equal(2f, component.PlaybackSpeed);
        Assert.Equal(generation, component.AnimationPlayGeneration);
    }

    [Fact]
    public void ALoopPlayedOnce_HoldsItsLastShownImage_AndFinishesOnce()
    {
        var component = Create();
        var finished = 0;
        var looped = 0;
        component.AnimationFinished += (_, _) => finished++;
        component.AnimationLooped += (_, _) => looped++;
        component.PlayAnimation("loop", loop: false);

        for (var update = 0; update < 10; update++)
        {
            component.Update(0.3f);
        }

        Assert.True(component.IsCurrentAnimationFinished);
        Assert.Equal(3, Image(component));
        Assert.Equal(1, finished);
        Assert.Equal(0, looped);
    }

    [Fact]
    public void AOncePlayedInALoop_Turns()
    {
        var component = Create();
        var finished = 0;
        var looped = 0;
        component.AnimationFinished += (_, _) => finished++;
        component.AnimationLooped += (_, _) => looped++;
        component.PlayAnimation("once", loop: true);

        component.Update(2.6f);

        Assert.Equal(2, looped);
        Assert.Equal(0, finished);
        Assert.Equal(2, Image(component));
    }

    [Fact]
    public void TheStartAndTheSpeed_GiveTheTimeOfTheAnimation()
    {
        var component = Create();

        component.PlayAnimation("once", speed: 2f, startSeconds: 0.25f);

        Assert.Equal(1, Image(component));
        component.Update(0.15f);
        Assert.Equal(0.55f, component.CurrentAnimationTimeSeconds, 4);
        Assert.Equal(2, Image(component));
    }

    [Theory]
    [InlineData("loop", null, 2.25f, 0.25f, false)]
    [InlineData("loop", null, 1f, 0f, false)]
    [InlineData("once", null, 5f, 1f, true)]
    [InlineData("loop", false, 5f, 1f, true)]
    public void AStartPastTheEnd_WrapsOrStaysAtTheEnd(string name, bool? loop, float start, float expected, bool finished)
    {
        var component = Create();

        component.PlayAnimation(name, loop, 1f, start);

        Assert.Equal(expected, component.CurrentAnimationTimeSeconds, 4);
        Assert.Equal(finished, component.IsCurrentAnimationFinished);
    }

    [Fact]
    public void PlayingTheCurrentAnimation_RestartsIt_AndResumesAPause()
    {
        var component = Create();
        component.PlayAnimation("once");
        component.Update(0.6f);
        component.IsPlaybackPaused = true;

        component.PlayAnimation("once");

        Assert.False(component.IsPlaybackPaused);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);
    }

    [Theory]
    [InlineData("once")]
    [InlineData("loop")]
    public void TheOptions_EndWithTheirPlayback(string next)
    {
        var component = Create();
        component.PlayAnimation("loop", false, 3f, 0.5f);

        component.SetCurrentAnimation(next, true);

        Assert.Equal(1f, component.PlaybackSpeed);
        Assert.Equal(next == "loop", component.IsCurrentAnimationLooping);
        component.PlayAnimation("once");
        component.SetCurrentAnimation("loop", false);
        Assert.True(component.IsCurrentAnimationLooping);
    }

    [Fact]
    public void ACallThatChangesNothing_KeepsTheOptionsAndTheGeneration()
    {
        var component = Create();
        component.PlayAnimation("loop", false, 2f);
        var generation = component.AnimationPlayGeneration;

        component.SetCurrentAnimation("loop", false);

        Assert.Equal(2f, component.PlaybackSpeed);
        Assert.False(component.IsCurrentAnimationLooping);
        Assert.Equal(generation, component.AnimationPlayGeneration);
        component.SetCurrentAnimation("loop", true);
        Assert.NotEqual(generation, component.AnimationPlayGeneration);
    }

    [Fact]
    public void ADirectionalAnimation_TakesTheOptions()
    {
        var component = Create();
        component.AddDirectionalAnimation(AnimatedSpriteDirectionalAnimationTests.Set("walk",
            Data("front", AnimationType.Loop), Data("back", AnimationType.Loop)));

        Assert.True(component.PlayAnimation("walk", false, 2f, 0.25f));

        Assert.Equal("walk", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        component.Update(0.1f);
        Assert.Equal(0.45f, component.CurrentAnimationTimeSeconds, 4);
        component.Update(1f);
        Assert.True(component.IsCurrentAnimationFinished);
    }

    [Fact]
    public void WithTheLogicalClock_AnOptionIsRefused_AndAPlainPlayIsNot()
    {
        var component = Create();
        component.SetLogicalTickRate(50);

        Assert.Throws<InvalidOperationException>(() => component.PlayAnimation("loop", loop: false));
        Assert.Throws<InvalidOperationException>(() => component.PlayAnimation("loop", speed: 2f));
        Assert.Throws<InvalidOperationException>(() => component.PlayAnimation("loop", startSeconds: 0.5f));
        Assert.Equal("once", component.CurrentAnimation.Animation2dData.Name);
        Assert.True(component.PlayAnimation("loop"));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(float.NaN, 0f)]
    [InlineData(float.PositiveInfinity, 0f)]
    [InlineData(1f, -0.1f)]
    [InlineData(1f, float.NaN)]
    [InlineData(1f, float.PositiveInfinity)]
    public void AnInvalidSpeedOrStart_IsRefused(float speed, float start)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create().PlayAnimation("once", null, speed, start));
    }

    [Theory]
    [InlineData("once", null)]
    [InlineData("loop", null)]
    [InlineData("loop", false)]
    public void TheImage_IsTheSameAtThirtySixtyAndOneHundredFortyFourUpdatesPerSecond(string name, bool? loop)
    {
        // Compared every sixth of a second, a whole number of updates at the three rates; from 0.06 s at speed 0.9 none of them is on a key.
        var expected = ImagesEverySixth(name, loop, 30);

        Assert.Equal(expected, ImagesEverySixth(name, loop, 60));
        Assert.Equal(expected, ImagesEverySixth(name, loop, 144));
    }

    private static List<int> ImagesEverySixth(string name, bool? loop, int rate)
    {
        var component = Create();
        component.PlayAnimation(name, loop, 0.9f, 0.06f);
        var images = new List<int>();
        for (var update = 1; update <= rate * 3; update++)
        {
            component.Update(1f / rate);
            if (update % (rate / 6) == 0)
            {
                images.Add(Image(component));
            }
        }

        return images;
    }

    [Fact]
    public void AnUpdate_AllocatesNothing()
    {
        var component = Create();
        component.PlayAnimation("loop", null, 1.7f, 0.1f);
        for (var update = 0; update < 200; update++)
        {
            component.Update(1f / 60f);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var update = 0; update < 1000; update++)
        {
            component.Update(1f / 60f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
