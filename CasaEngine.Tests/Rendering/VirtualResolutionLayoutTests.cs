using Microsoft.Xna.Framework;
using CasaEngine.Framework.Rendering;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Pins the pure integer-fit layout of a virtual resolution (ADR-0048, E19.s S-R3):
/// <c>k = max(1, floor(min(L / w, H / h)))</c>, image <c>w·k × h·k</c> centered with floored offsets, cropped by the window.
/// </summary>
public class VirtualResolutionLayoutTests
{
    // ADR-0087: where a buffered mode shows its target, not cropped by the window.
    [Theory]
    [InlineData(1200, 720, 400, 240, 0, 0, 1200, 720)]
    [InlineData(1200, 720, 640, 480, 280, 120, 640, 480)]
    [InlineData(1200, 720, 320, 240, 120, 0, 960, 720)]
    [InlineData(1280, 720, 320, 180, 0, 0, 1280, 720)]
    [InlineData(500, 300, 640, 480, -70, -90, 640, 480)]
    public void ComputePresentation_BufferedIntegerFit_UsesTheIntegerFactor(
        int windowWidth, int windowHeight, int virtualWidth, int virtualHeight, int x, int y, int width, int height)
    {
        var rect = VirtualResolutionLayout.ComputePresentation(
            windowWidth, windowHeight, virtualWidth, virtualHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.BufferedIntegerFit);

        Assert.Equal(new Rectangle(x, y, width, height), rect);
    }

    // ADR-0333 D3: the layered mode shows its image where BufferedIntegerFit does (factors 1, 2, 4 and a window too small).
    [Theory]
    [InlineData(320, 224, 320, 224)]
    [InlineData(700, 500, 320, 224)]
    [InlineData(1280, 896, 320, 224)]
    [InlineData(1919, 1080, 320, 224)]
    [InlineData(200, 100, 320, 224)]
    public void ComputePresentation_LayeredIntegerFit_IsTheImageOfBufferedIntegerFit(
        int windowWidth, int windowHeight, int virtualWidth, int virtualHeight)
    {
        Assert.Equal(
            VirtualResolutionLayout.ComputePresentation(
                windowWidth, windowHeight, virtualWidth, virtualHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.BufferedIntegerFit),
            VirtualResolutionLayout.ComputePresentation(
                windowWidth, windowHeight, virtualWidth, virtualHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.LayeredIntegerFit));
    }

    [Theory]
    [InlineData(1200, 720, 640, 480, 120, 0, 960, 720)]
    [InlineData(1200, 720, 320, 240, 120, 0, 960, 720)]
    [InlineData(1000, 600, 360, 240, 50, 0, 900, 600)]
    [InlineData(1001, 751, 320, 240, 0, 0, 1001, 750)]
    [InlineData(500, 300, 640, 480, 50, 0, 400, 300)]
    public void ComputePresentation_BufferedFit_FillsTheLimitingSideAndFloorsTheSize(
        int windowWidth, int windowHeight, int virtualWidth, int virtualHeight, int x, int y, int width, int height)
    {
        var rect = VirtualResolutionLayout.ComputePresentation(
            windowWidth, windowHeight, virtualWidth, virtualHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.BufferedFit);

        Assert.Equal(new Rectangle(x, y, width, height), rect);
    }

    [Fact]
    public void ComputePresentation_BufferedFit_InAnEmptyWindow_KeepsOnePixel()
    {
        var rect = VirtualResolutionLayout.ComputePresentation(
            0, 0, 320, 240, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.BufferedFit);

        Assert.Equal(1, rect.Width);
        Assert.Equal(1, rect.Height);
    }

    [Fact]
    public void ComputePresentation_RefusesTheDirectMode()
    {
        Assert.Throws<ArgumentException>(() => VirtualResolutionLayout.ComputePresentation(
            1200, 720, 400, 240, CasaEngine.Framework.Configuration.Project.VirtualResolutionMode.IntegerFit));
    }

    [Theory]
    [InlineData(1280, 960, 4, 0, 0, 1280, 960)]
    [InlineData(1280, 944, 3, 160, 112, 960, 720)]
    [InlineData(1920, 1080, 4, 320, 60, 1280, 960)]
    [InlineData(2560, 1440, 6, 320, 0, 1920, 1440)]
    [InlineData(800, 600, 2, 80, 60, 640, 480)]
    [InlineData(640, 480, 2, 0, 0, 640, 480)]
    [InlineData(1281, 961, 4, 0, 0, 1280, 960)]
    [InlineData(300, 200, 1, 0, 0, 300, 200)]
    [InlineData(400, 200, 1, 40, 0, 320, 200)]
    public void Compute_For320x240_GivesTheTableOfTheAlundraPlan(
        int windowWidth, int windowHeight, int scale, int x, int y, int width, int height)
    {
        var fit = VirtualResolutionLayout.Compute(windowWidth, windowHeight, 320, 240);

        Assert.Equal(scale, fit.Scale);
        Assert.Equal(new Rectangle(x, y, width, height), fit.ImageRect);
    }

    [Theory]
    [InlineData(1280, 960, true)]
    [InlineData(1281, 961, false)]
    [InlineData(1920, 1080, false)]
    [InlineData(300, 200, true)]
    [InlineData(400, 200, false)]
    public void Compute_CoversWindow_IsTrueOnlyWhenTheImageIsTheWholeWindow(int windowWidth, int windowHeight, bool covers)
    {
        var fit = VirtualResolutionLayout.Compute(windowWidth, windowHeight, 320, 240);

        Assert.Equal(covers, fit.CoversWindow);
    }

    [Fact]
    public void Compute_UsesTheDeclaredVirtualSize_NotAFixed320x240()
    {
        var fit = VirtualResolutionLayout.Compute(1000, 700, 256, 224);

        Assert.Equal(3, fit.Scale);
        Assert.Equal(new Rectangle(116, 14, 768, 672), fit.ImageRect);
    }

    [Fact]
    public void Compute_TinyWindowBelowTheVirtualSize_KeepsScaleOneAndShowsTheCenter()
    {
        var fit = VirtualResolutionLayout.Compute(100, 101, 320, 240);

        Assert.Equal(1, fit.Scale);
        Assert.Equal(new Rectangle(0, 0, 100, 101), fit.ImageRect);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 480)]
    [InlineData(640, 0)]
    public void Compute_WithAnEmptyWindow_GivesAnEmptyRectangleAndScaleOne(int windowWidth, int windowHeight)
    {
        var fit = VirtualResolutionLayout.Compute(windowWidth, windowHeight, 320, 240);

        Assert.Equal(1, fit.Scale);
        Assert.True(fit.ImageRect.Width == 0 || fit.ImageRect.Height == 0);
    }

    [Theory]
    [InlineData(0, 240)]
    [InlineData(320, 0)]
    [InlineData(-1, 240)]
    public void Compute_RejectsAVirtualSizeThatIsNotPositive(int virtualWidth, int virtualHeight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => VirtualResolutionLayout.Compute(640, 480, virtualWidth, virtualHeight));
    }

    // ADR-0278: a screen that fills the view, in design pixels at the whole factor k.
    [Theory]
    [InlineData(960, 540, 3, 0, 0, 320, 180)]   // an exact multiple: no remainder
    [InlineData(1280, 540, 3, 1, 0, 426, 180)]  // 1280 = 426 * 3 + 2: one column on each side
    [InlineData(1000, 600, 3, 0, 0, 333, 200)]  // 1000 = 333 * 3 + 1: the single column goes right
    [InlineData(1001, 602, 3, 1, 1, 333, 200)]  // 2 left over on each axis: one on each side
    [InlineData(800, 600, 1, 0, 0, 800, 600)]   // k = 1 takes the whole view
    [InlineData(5000, 3000, 1, 0, 0, 5000, 3000)]
    [InlineData(0, 0, 2, 0, 0, 0, 0)]           // a minimized view
    public void ComputeFill_GivesTheDesignSizeAndSharesTheRemainder(
        int viewWidth, int viewHeight, int scale, int originX, int originY, int designWidth, int designHeight)
    {
        var fill = VirtualResolutionLayout.ComputeFill(viewWidth, viewHeight, scale);

        Assert.Equal(scale, fill.Scale);
        Assert.Equal(new Point(originX, originY), fill.Origin);
        Assert.Equal(new Point(designWidth, designHeight), fill.DesignSize);
    }

    [Fact]
    public void ComputeFill_WithTheFactorOfCompute_HoldsTheDesignResolution()
    {
        var fit = VirtualResolutionLayout.Compute(1000, 600, 320, 180);
        var fill = VirtualResolutionLayout.ComputeFill(1000, 600, fit.Scale);

        Assert.True(fill.DesignSize.X >= 320 && fill.DesignSize.Y >= 180);
        Assert.True(fill.DesignSize.X * fill.Scale <= 1000 && fill.DesignSize.Y * fill.Scale <= 600);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void ComputeFill_RejectsAScaleThatIsNotPositive(int scale)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualResolutionLayout.ComputeFill(640, 480, scale));
    }
}
