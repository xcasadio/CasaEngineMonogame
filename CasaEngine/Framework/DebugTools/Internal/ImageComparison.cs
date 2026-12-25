using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>How two pictures of the same size differ.</summary>
/// <param name="DifferentPixels">Pixels with a channel that differs by more than the tolerance.</param>
/// <param name="DifferentRatio"><paramref name="DifferentPixels"/> over the pixels of a picture, 0 to 1.</param>
/// <param name="MaximumDifference">Largest difference of a channel, 0 to 255, tolerated ones included.</param>
/// <param name="DifferentArea">Smallest rectangle around the different pixels, empty without one.</param>
/// <param name="IsWithinLimit">True when <paramref name="DifferentRatio"/> is not above the allowed one.</param>
/// <param name="DifferencePixels">RGBA picture of the same size: the first one in dimmed grey, the different pixels in red.</param>
internal sealed record ImageComparisonResult(int DifferentPixels, double DifferentRatio, int MaximumDifference,
    Rectangle DifferentArea, bool IsWithinLimit, byte[] DifferencePixels);

/// <summary>Compares two pictures given as RGBA bytes, four by pixel, row after row.</summary>
internal static class ImageComparison
{
    public const int DefaultTolerance = 8;
    public const double DefaultMaximumDifferentRatio = 0.001;

    /// <param name="tolerance">Difference of a channel, 0 to 255, that does not count.</param>
    /// <param name="maximumDifferentRatio">Share of different pixels, 0 to 1, that is still accepted.</param>
    /// <exception cref="ArgumentException">The sizes differ, or pixels do not fill their size.</exception>
    public static ImageComparisonResult Compare(ReadOnlySpan<byte> first, int firstWidth, int firstHeight,
        ReadOnlySpan<byte> second, int secondWidth, int secondHeight,
        int tolerance = DefaultTolerance, double maximumDifferentRatio = DefaultMaximumDifferentRatio)
    {
        if (firstWidth != secondWidth || firstHeight != secondHeight)
        {
            throw new ArgumentException($"The pictures have different sizes: {firstWidth}x{firstHeight} and {secondWidth}x{secondHeight}.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(firstWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(firstHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tolerance, 255);
        if (!(maximumDifferentRatio >= 0 && maximumDifferentRatio <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDifferentRatio), maximumDifferentRatio, "The ratio goes from 0 to 1.");
        }

        var length = (long)firstWidth * firstHeight * 4;
        if (first.Length != length || second.Length != length)
        {
            throw new ArgumentException($"A {firstWidth}x{firstHeight} picture has {length} bytes: got {first.Length} and {second.Length}.");
        }

        var differencePixels = new byte[first.Length];
        var differentPixels = 0;
        var maximumDifference = 0;
        int left = firstWidth, top = firstHeight, right = -1, bottom = -1;

        for (var y = 0; y < firstHeight; y++)
        {
            for (var x = 0; x < firstWidth; x++)
            {
                var offset = (y * firstWidth + x) * 4;
                var difference = 0;
                for (var channel = 0; channel < 4; channel++)
                {
                    difference = Math.Max(difference, Math.Abs(first[offset + channel] - second[offset + channel]));
                }

                maximumDifference = Math.Max(maximumDifference, difference);
                if (difference > tolerance)
                {
                    differentPixels++;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                    differencePixels[offset] = 255;
                }
                else
                {
                    var grey = (byte)((first[offset] + first[offset + 1] + first[offset + 2]) / 12);
                    differencePixels[offset] = grey;
                    differencePixels[offset + 1] = grey;
                    differencePixels[offset + 2] = grey;
                }

                differencePixels[offset + 3] = 255;
            }
        }

        var ratio = differentPixels / (double)(firstWidth * firstHeight);
        var area = differentPixels == 0 ? Rectangle.Empty : new Rectangle(left, top, right - left + 1, bottom - top + 1);
        return new ImageComparisonResult(differentPixels, ratio, maximumDifference, area, ratio <= maximumDifferentRatio, differencePixels);
    }
}
