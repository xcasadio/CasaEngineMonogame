using CasaEngine.Framework.DebugTools.Internal;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

public class ImageComparisonTests
{
    private const int Width = 20;
    private const int Height = 10;

    private static byte[] Picture(Color background)
    {
        var pixels = new byte[Width * Height * 4];
        Fill(pixels, new Rectangle(0, 0, Width, Height), background);
        return pixels;
    }

    private static void Fill(byte[] pixels, Rectangle area, Color color)
    {
        for (var y = area.Top; y < area.Bottom; y++)
        {
            for (var x = area.Left; x < area.Right; x++)
            {
                var offset = (y * Width + x) * 4;
                pixels[offset] = color.R;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.B;
                pixels[offset + 3] = color.A;
            }
        }
    }

    private static Color PixelAt(byte[] pixels, int x, int y)
    {
        var offset = (y * Width + x) * 4;
        return new Color(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]);
    }

    private static ImageComparisonResult Compare(byte[] first, byte[] second, int tolerance = ImageComparison.DefaultTolerance,
        double maximumRatio = ImageComparison.DefaultMaximumDifferentRatio)
        => ImageComparison.Compare(first, Width, Height, second, Width, Height, tolerance, maximumRatio);

    [Fact]
    public void ADifferenceOfAlphaAlone_IsADifference()
    {
        var first = Picture(new Color(10, 20, 30, 255));
        var second = Picture(new Color(10, 20, 30, 255));
        Fill(second, new Rectangle(2, 3, 4, 1), new Color(10, 20, 30, 100));

        var result = Compare(first, second);

        Assert.Equal(4, result.DifferentPixels);
        Assert.Equal(155, result.MaximumDifference);
        Assert.Equal(new Rectangle(2, 3, 4, 1), result.DifferentArea);
    }

    [Fact]
    public void APictureComparedWithItself_HasNoDifferentPixel()
    {
        var picture = Picture(Color.CornflowerBlue);

        var result = Compare(picture, picture);

        Assert.Equal(0, result.DifferentPixels);
        Assert.Equal(0d, result.DifferentRatio);
        Assert.Equal(0, result.MaximumDifference);
        Assert.Equal(Rectangle.Empty, result.DifferentArea);
        Assert.True(result.IsWithinLimit);
    }

    [Theory]
    [InlineData(8, 0, true)]
    [InlineData(9, 1, false)]
    public void ADifference_CountsOnlyAboveTheTolerance(int difference, int differentPixels, bool isWithinLimit)
    {
        var first = Picture(new Color(100, 100, 100));
        var second = Picture(new Color(100, 100, 100));
        Fill(second, new Rectangle(3, 4, 1, 1), new Color(100, 100 - difference, 100));

        var result = Compare(first, second);

        Assert.Equal(differentPixels, result.DifferentPixels);
        Assert.Equal(difference, result.MaximumDifference);
        Assert.Equal(isWithinLimit, result.IsWithinLimit);
    }

    [Fact]
    public void AMovedObject_GivesTheAreaItLeftAndTheOneItReached()
    {
        var first = Picture(Color.Black);
        var second = Picture(Color.Black);
        Fill(first, new Rectangle(2, 3, 4, 2), Color.White);
        Fill(second, new Rectangle(10, 5, 4, 2), Color.White);

        var result = Compare(first, second);

        Assert.Equal(16, result.DifferentPixels);
        Assert.Equal(16d / (Width * Height), result.DifferentRatio);
        Assert.Equal(255, result.MaximumDifference);
        Assert.Equal(new Rectangle(2, 3, 12, 4), result.DifferentArea);
        Assert.False(result.IsWithinLimit);
    }

    [Fact]
    public void TheAllowedRatio_IsInclusive()
    {
        var first = Picture(Color.Black);
        var second = Picture(Color.Black);
        Fill(second, new Rectangle(0, 0, 2, 1), Color.White);

        Assert.True(Compare(first, second, maximumRatio: 2d / (Width * Height)).IsWithinLimit);
        Assert.False(Compare(first, second, maximumRatio: 1d / (Width * Height)).IsWithinLimit);
    }

    [Fact]
    public void TheDifferencePicture_MarksTheDifferentPixelsInRedOverTheFirstPictureDimmed()
    {
        var first = Picture(new Color(200, 200, 200));
        var second = Picture(new Color(200, 200, 200));
        Fill(second, new Rectangle(5, 5, 1, 1), Color.Black);

        var result = Compare(first, second);

        Assert.Equal(Width * Height * 4, result.DifferencePixels.Length);
        Assert.Equal(new Color(255, 0, 0, 255), PixelAt(result.DifferencePixels, 5, 5));
        Assert.Equal(new Color(50, 50, 50, 255), PixelAt(result.DifferencePixels, 0, 0));
    }

    [Fact]
    public void PicturesOfDifferentSizes_AreRefusedWithBothSizes()
    {
        var first = Picture(Color.Black);
        var second = new byte[10 * 10 * 4];

        var error = Assert.Throws<ArgumentException>(() => ImageComparison.Compare(first, Width, Height, second, 10, 10));

        Assert.Contains("20x10", error.Message);
        Assert.Contains("10x10", error.Message);
    }

    [Theory]
    [InlineData(-1, 0.001)]
    [InlineData(256, 0.001)]
    [InlineData(8, -0.1)]
    [InlineData(8, 1.1)]
    [InlineData(8, double.NaN)]
    public void ASettingOutOfItsBounds_IsRefused(int tolerance, double maximumRatio)
    {
        var picture = Picture(Color.Black);

        Assert.Throws<ArgumentOutOfRangeException>(() => Compare(picture, picture, tolerance, maximumRatio));
    }

    [Fact]
    public void PixelsThatDoNotFillTheSize_AreRefused()
    {
        var picture = Picture(Color.Black);

        Assert.Throws<ArgumentException>(() => ImageComparison.Compare(picture, Width, Height + 1, picture, Width, Height + 1));
    }
}
