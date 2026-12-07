using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.Framework.Configuration.Project;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>ADR-0277: the frame and the design scale of the screen preview.</summary>
public class UIScreenPreviewLayoutTests
{
    private static VirtualResolutionSettings Design(int width, int height, bool scaleUI = true)
        => new() { Width = width, Height = height, ScaleUI = scaleUI };

    [Theory]
    [InlineData(1920, 1080, 4)]
    [InlineData(1280, 720, 3)]
    [InlineData(768, 1024, 2)]
    [InlineData(375, 667, 1)]
    [InlineData(364, 240, 1)]
    [InlineData(200, 100, 1)]
    public void Compute_WithScaleUI_UsesTheWholeFactorOfTheRuntime(int width, int height, int expectedScale)
    {
        var layout = UIScreenPreviewLayout.Compute(width, height, 1f, Design(364, 240));

        Assert.Equal(expectedScale, layout.DesignScale);
        Assert.Equal(width, layout.FrameWidth);
        Assert.Equal(height, layout.FrameHeight);
        Assert.Equal((width + expectedScale - 1) / expectedScale, layout.ScreenWidth);
        Assert.Equal((height + expectedScale - 1) / expectedScale, layout.ScreenHeight);
    }

    [Fact]
    public void Compute_1920x1080_GivesAScreenOf480x270DesignPixels()
    {
        var layout = UIScreenPreviewLayout.Compute(1920, 1080, 1f, Design(364, 240));

        Assert.Equal(480, layout.ScreenWidth);
        Assert.Equal(270, layout.ScreenHeight);
        Assert.Equal(4f, layout.DrawScale);
    }

    [Fact]
    public void Compute_WithoutScaleUI_KeepsScaleOne()
    {
        var layout = UIScreenPreviewLayout.Compute(1920, 1080, 1f, Design(364, 240, scaleUI: false));

        Assert.Equal(1, layout.DesignScale);
        Assert.Equal(1920, layout.ScreenWidth);
        Assert.Equal(1080, layout.ScreenHeight);
    }

    [Fact]
    public void Compute_WithoutVirtualResolution_KeepsScaleOne()
    {
        var layout = UIScreenPreviewLayout.Compute(1280, 720, 1f, null);

        Assert.Equal(1, layout.DesignScale);
        Assert.Equal(1f, layout.DrawScale);
        Assert.Equal(1280, layout.FrameWidth);
    }

    [Theory]
    [InlineData(0.5f, 960, 540, 2f)]
    [InlineData(2f, 3840, 2160, 8f)]
    [InlineData(0.25f, 480, 270, 1f)]
    public void Compute_Zoom_ScalesTheFrameAndTheDrawScale(float zoom, int frameWidth, int frameHeight, float drawScale)
    {
        var layout = UIScreenPreviewLayout.Compute(1920, 1080, zoom, Design(364, 240));

        Assert.Equal(frameWidth, layout.FrameWidth);
        Assert.Equal(frameHeight, layout.FrameHeight);
        Assert.Equal(drawScale, layout.DrawScale);
        Assert.Equal(480, layout.ScreenWidth);
    }

    [Theory]
    [InlineData(0, 100, 1f)]
    [InlineData(100, -1, 1f)]
    [InlineData(100, 100, 0f)]
    [InlineData(100, 100, -1f)]
    [InlineData(100, 100, float.NaN)]
    [InlineData(100, 100, float.PositiveInfinity)]
    public void Compute_InvalidArguments_Throw(int width, int height, float zoom)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UIScreenPreviewLayout.Compute(width, height, zoom, null));
    }

    [Fact]
    public void DesignResolutionOf_RequiresScaleUIAndPositiveSize()
    {
        Assert.Equal(new Point(364, 240), UIScreenPreviewLayout.DesignResolutionOf(Design(364, 240)));
        Assert.Null(UIScreenPreviewLayout.DesignResolutionOf(Design(364, 240, scaleUI: false)));
        Assert.Null(UIScreenPreviewLayout.DesignResolutionOf(Design(0, 240)));
        Assert.Null(UIScreenPreviewLayout.DesignResolutionOf(null));
    }

    [Fact]
    public void ToScreen_ScalesAroundThePivot()
    {
        var layout = UIScreenPreviewLayout.Compute(1920, 1080, 1f, Design(364, 240));
        var pivot = new Point(100, 50);

        var mapped = layout.ToScreen(new Rectangle(110, 60, 20, 5), pivot);

        Assert.Equal(new Rectangle(140, 90, 80, 20), mapped);
    }

    [Fact]
    public void ToScreen_AtScaleOne_IsTheIdentity()
    {
        var layout = UIScreenPreviewLayout.Compute(375, 667, 1f, Design(364, 240));
        var rect = new Rectangle(12, 34, 56, 78);

        Assert.Equal(rect, layout.ToScreen(rect, new Point(5, 6)));
    }

    [Fact]
    public void ToScreen_FractionalScale_CoversEveryTouchedPixel()
    {
        var layout = UIScreenPreviewLayout.Compute(1280, 720, 0.75f, null);

        var mapped = layout.ToScreen(new Rectangle(1, 1, 1, 1), Point.Zero);

        Assert.Equal(new Rectangle(0, 0, 2, 2), mapped);
    }

    [Theory]
    [InlineData(4f, 8, 2)]
    [InlineData(4f, 6, 2)]
    [InlineData(4f, 5, 1)]
    [InlineData(4f, -6, -2)]
    [InlineData(1f, 7, 7)]
    public void ToDesignDelta_DividesByTheDrawScale(float zoom, int screenDelta, int expected)
    {
        var layout = UIScreenPreviewLayout.Compute(1280, 720, zoom, null);

        Assert.Equal(expected, layout.ToDesignDelta(screenDelta));
    }
}
