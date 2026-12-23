using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The synthetic mask of Projects/TimedScreenSample (ADR-0343): a grey diagonal gradient, dark at the top left and light at
/// the bottom right, with a fine integer noise on top, so that a transition through it opens from a corner with a grainy
/// edge. Every number is an integer, so the pixels are the same on every machine; a data test decodes the committed PNG
/// file and compares its pixels with this output.
/// </summary>
internal static class TimedScreenSampleImages
{
    /// <summary>Width and height of the mask, in pixels.</summary>
    public const int MaskSize = 256;

    /// <summary>The largest grey of the gradient alone; the noise adds up to <see cref="NoiseMask"/> on top.</summary>
    public const int GradientMaximum = 191;

    /// <summary>The noise is the low six bits of a hash of the pixel: 0 to 63.</summary>
    public const int NoiseMask = 63;

    /// <summary>The grey of a pixel: the diagonal gradient plus the noise, from 0 to 254.</summary>
    public static int Grey(int x, int y) => (x + y) * GradientMaximum / (2 * (MaskSize - 1)) + Noise(x, y);

    /// <summary>An opaque grey pixel; the transition reads the red channel.</summary>
    public static Color MaskPixel(int x, int y)
    {
        var grey = Grey(x, y);
        return new Color(grey, grey, grey, 255);
    }

    public static byte[] BuildMaskPng() => Cutscenes.SpriteCutsceneSampleImages.WritePng(MaskSize, MaskSize, MaskPixel);

    // A 32 bit integer hash of the pixel, wrapping on overflow.
    private static int Noise(int x, int y)
    {
        unchecked
        {
            var hash = (uint)x * 374761393u + (uint)y * 668265263u;
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (int)(hash & NoiseMask);
        }
    }
}
