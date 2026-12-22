using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// The mask transition of <see cref="ScreenEffectService"/> and the cover function of <see cref="ScreenTransitionMask"/>
/// (ADR-0343), with a mask that has no texture.
/// </summary>
public class ScreenTransitionMaskTests
{
    private static readonly ScreenTransitionMask NoTextureMask = new(null, Rectangle.Empty);

    private static void StartMask(ScreenEffectService service, float duration, float from = 0f, float to = 1f, float softness = 0.1f, bool invert = false)
    {
        service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, duration, SpriteBlendMode.AlphaBlend, NoTextureMask, from, to, softness, invert);
    }

    // ---- Cover ----

    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void Cover_AtZero_CoversNothing_AndAtOne_CoversEverything_WhateverTheSoftness(float softness)
    {
        for (int level = 0; level <= 255; level++)
        {
            float grey = level / 255f;
            Assert.Equal(0f, ScreenTransitionMask.Cover(grey, 0f, softness, false));
            Assert.Equal(0f, ScreenTransitionMask.Cover(grey, 0f, softness, true));
            Assert.Equal(1f, ScreenTransitionMask.Cover(grey, 1f, softness, false));
            Assert.Equal(1f, ScreenTransitionMask.Cover(grey, 1f, softness, true));
        }
    }

    [Fact]
    public void Cover_CoversTheDarkerPixelsFirst_AndInvertCoversTheLighterFirst()
    {
        Assert.True(ScreenTransitionMask.Cover(0.2f, 0.5f, 0.1f, false) > ScreenTransitionMask.Cover(0.8f, 0.5f, 0.1f, false));
        Assert.Equal(1f, ScreenTransitionMask.Cover(0.2f, 0.5f, 0.1f, false));
        Assert.Equal(0f, ScreenTransitionMask.Cover(0.8f, 0.5f, 0.1f, false));
        Assert.Equal(0f, ScreenTransitionMask.Cover(0.2f, 0.5f, 0.1f, true));
        Assert.Equal(1f, ScreenTransitionMask.Cover(0.8f, 0.5f, 0.1f, true));
    }

    [Fact]
    public void Cover_GrowsWithTheCoverage_AndStaysWithinZeroToOne()
    {
        float previous = 0f;
        for (int step = 0; step <= 100; step++)
        {
            float value = ScreenTransitionMask.Cover(0.4f, step / 100f, 0.3f, false);
            Assert.InRange(value, 0f, 1f);
            Assert.True(value >= previous);
            previous = value;
        }
    }

    [Fact]
    public void Cover_WithASoftEdge_GivesAPartialValueAtTheEdge()
    {
        // m = 0.5, s = 0.2: w = 0.1, the edge passes over the pixel for c from 0.5 / 1.2 to 0.7 / 1.2; half way, x = 0.5.
        Assert.Equal(0.5f, ScreenTransitionMask.Cover(0.5f, 0.6f / 1.2f, 0.2f, false), 4);
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void IsValidSoftness_RefusesAValueOutsideZeroToOne(float softness)
    {
        Assert.False(ScreenTransitionMask.IsValidSoftness(softness));
    }

    [Fact]
    public void TheMask_KeepsItsTextureAndSource_AndRefusesAnEmptySourceForATexture()
    {
        Assert.Null(NoTextureMask.Texture);
        Assert.Equal(Rectangle.Empty, NoTextureMask.Source);
        Assert.Throws<ArgumentNullException>(() => new ScreenTransitionMask(null!));
    }

    // ---- Service ramp ----

    [Fact]
    public void AMaskRamp_AdvancesTheCoverageInSeconds_AndArrivesExactly()
    {
        var service = new ScreenEffectService();

        StartMask(service, 1f, 0.2f, 0.8f, 0.25f, true);

        Assert.True(service.Active);
        Assert.True(service.IsFading);
        Assert.Same(NoTextureMask, service.Mask);
        Assert.Equal(0.25f, service.MaskSoftness);
        Assert.True(service.MaskInvert);
        Assert.Equal(0.2f, service.Coverage, 5);

        service.Update(0.5f);
        Assert.Equal(0.5f, service.Coverage, 5);
        Assert.True(service.IsFading);

        service.Update(0.7f);
        Assert.Equal(0.8f, service.Coverage);
        Assert.False(service.IsFading);
        Assert.Same(NoTextureMask, service.Mask);
    }

    [Fact]
    public void AMaskRamp_OfZeroDuration_AppliesTheTargetAtOnce()
    {
        var service = new ScreenEffectService();

        StartMask(service, 0f, 1f, 0.4f);

        Assert.False(service.IsFading);
        Assert.Equal(0.4f, service.Coverage);
        Assert.Same(NoTextureMask, service.Mask);
    }

    [Fact]
    public void AMaskRamp_ThatArrivesAtFullCoverage_RemovesTheMask_AndKeepsTheWholeViewCovered()
    {
        var service = new ScreenEffectService();
        StartMask(service, 1f, 0f, 1f);
        int serial = service.RampSerial;

        service.Update(0.5f);
        Assert.Same(NoTextureMask, service.Mask);

        service.Update(0.6f);
        Assert.Null(service.Mask);
        Assert.Equal(1f, service.Coverage);
        Assert.True(service.Active);
        Assert.False(service.IsFading);
        Assert.Equal(serial, service.RampSerial);

        StartMask(service, 0f, 0f, 1f);
        Assert.Null(service.Mask);
        Assert.Equal(1f, service.Coverage);
    }

    [Fact]
    public void AMaskRamp_ThatArrivesAtZeroCoverage_KeepsTheMask_AndCoversNothing()
    {
        var service = new ScreenEffectService();
        StartMask(service, 1f, 1f, 0f);

        service.Update(1f);

        Assert.Same(NoTextureMask, service.Mask);
        Assert.Equal(0f, service.Coverage);
    }

    [Fact]
    public void WithAMask_TheCoveredAreaIsTheWholeView()
    {
        var service = new ScreenEffectService();
        StartMask(service, 1f, 0.25f, 1f);

        Assert.True(service.GetCoveredArea(320, 240, out int x, out int y, out int width, out int height));
        Assert.Equal((0, 0, 320, 240), (x, y, width, height));
    }

    [Fact]
    public void AMaskRamp_ChangesTheRampSerial()
    {
        var service = new ScreenEffectService();
        int serial = service.RampSerial;

        StartMask(service, 1f);

        Assert.NotEqual(serial, service.RampSerial);
    }

    [Fact]
    public void SetOverlay_RemovesTheMask()
    {
        var service = new ScreenEffectService();
        StartMask(service, 1f, softness: 0.4f, invert: true);

        service.SetOverlay(0, 0, 0, 255, SpriteBlendMode.AlphaBlend);

        Assert.Null(service.Mask);
        Assert.Equal(0f, service.MaskSoftness);
        Assert.False(service.MaskInvert);
        Assert.Equal(1f, service.Coverage);
    }

    [Fact]
    public void Clear_RemovesTheMask()
    {
        var service = new ScreenEffectService();
        StartMask(service, 1f);

        service.Clear();

        Assert.Null(service.Mask);
        Assert.False(service.IsFading);
    }

    [Fact]
    public void EveryOtherRamp_RemovesTheMask()
    {
        var service = new ScreenEffectService();

        StartMask(service, 1f);
        service.StartFade(0, 0, 0, 0, 0, 0, 1f, SpriteBlendMode.Additive);
        Assert.Null(service.Mask);

        StartMask(service, 1f);
        service.StartFade(0, 0, 0, 0, 0, 0, 0, 255, 1f, SpriteBlendMode.AlphaBlend, ScreenWipeEdge.Left, 0f, 1f);
        Assert.Null(service.Mask);

#pragma warning disable CS0618 // The frame ramps are deprecated (ADR-0341) and still remove the mask.
        StartMask(service, 1f);
        service.StartFadeFrames(0, 0, 0, 0, 0, 0, 0, 255, 10, SpriteBlendMode.AlphaBlend);
        Assert.Null(service.Mask);

        StartMask(service, 1f);
        service.StartFadeFrames(0, 0, 0, 0, 0, 0, 0, 255, 10, SpriteBlendMode.AlphaBlend, ScreenWipeEdge.Top, 0f, 1f);
        Assert.Null(service.Mask);
#pragma warning restore CS0618
    }

    [Fact]
    public void AMaskRamp_RefusesANullMask()
    {
        var service = new ScreenEffectService();

        Assert.Throws<ArgumentNullException>(() =>
            service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 1f, SpriteBlendMode.AlphaBlend, null!, 0f, 1f, 0.1f, false));
    }

    [Theory]
    [InlineData(-0.1f, 1f, 0.1f)]
    [InlineData(0f, 1.1f, 0.1f)]
    [InlineData(float.NaN, 1f, 0.1f)]
    [InlineData(0f, 1f, -0.1f)]
    [InlineData(0f, 1f, 1.5f)]
    [InlineData(0f, 1f, float.NaN)]
    public void AMaskRamp_RefusesAValueOutsideZeroToOne(float from, float to, float softness)
    {
        var service = new ScreenEffectService();

        Assert.Throws<ArgumentOutOfRangeException>(() => StartMask(service, 1f, from, to, softness));
        Assert.Null(service.Mask);
        Assert.False(service.Active);
    }
}
