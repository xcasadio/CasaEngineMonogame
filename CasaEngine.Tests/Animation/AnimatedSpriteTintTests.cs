using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>The tint of <see cref="AnimatedSpriteComponent"/> (ADR-0423), the same as the one of the static sprite.</summary>
public class AnimatedSpriteTintTests
{
    private static AnimatedSpriteComponent Create(bool withAnimation = true)
    {
        var component = AnimatedSpriteClockTestHost.Create(out _, out _);
        if (withAnimation)
        {
            component.AddAnimation(new Animation2d(AnimatedSpriteDirectionalAnimationTests.Animation("idle")));
            component.SetCurrentAnimation("idle", true);
        }

        return component;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ATint_IsLinear_AndEndsExactlyOnTheTarget(bool withAnimation, bool paused)
    {
        var component = Create(withAnimation);
        component.IsPlaybackPaused = paused;
        component.Color = new Color(0, 0, 0, 0);

        component.StartTint(new Color(200, 100, 50, 255), 1f);

        Assert.True(component.ShouldUpdateWhenConditional(component.Owner));
        component.Update(0.5f);
        Assert.Equal(new Color(100, 50, 25, 128), component.Color);
        Assert.True(component.IsTinting);
        component.Update(0.6f);
        Assert.Equal(new Color(200, 100, 50, 255), component.Color);
        Assert.False(component.IsTinting);
        Assert.Equal(withAnimation, component.ShouldUpdateWhenConditional(component.Owner));
    }

    [Fact]
    public void ADurationOfZero_SetsTheTarget_AndANewTintReplacesTheOldOne()
    {
        var component = Create();
        component.StartTint(Color.Black, 0f);
        Assert.Equal(Color.Black, component.Color);
        Assert.False(component.IsTinting);
        component.StartTint(Color.White, 1f);
        component.Update(0.2f);

        component.StartTint(Color.Black, 0.5f);
        component.Update(0.25f);

        Assert.Equal(new Color(26, 26, 26, 255), component.Color);
        component.StopTint();
        component.Update(1f);
        Assert.Equal(new Color(26, 26, 26, 255), component.Color);
    }

    [Fact]
    public void AnInvalidDuration_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create().StartTint(Color.Black, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create().StartTint(Color.Black, float.NaN));
    }

    [Fact]
    public void ATintInProgress_AllocatesNothing()
    {
        var component = Create();
        component.StartTint(Color.Black, 1000f);
        component.Update(0.01f);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var update = 0; update < 1000; update++)
        {
            component.Update(0.01f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(component.IsTinting);
    }
}
