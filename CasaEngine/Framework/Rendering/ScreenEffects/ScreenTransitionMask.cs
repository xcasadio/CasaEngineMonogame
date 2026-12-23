using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.ScreenEffects;

/// <summary>
/// A greyscale picture that orders how a screen transition covers the view (ADR-0343): the overlay of
/// <see cref="ScreenEffectService"/> covers the darker pixels of the mask first as its <see cref="ScreenEffectService.Coverage"/>
/// grows from 0 to 1. The mask is stretched over the whole view. Only the red channel of the texture is read.
/// </summary>
/// <remarks>
/// The mask does not own <see cref="Texture"/>: whoever created the texture keeps it alive while the mask is in use and
/// disposes of it. A mask without a texture is allowed, so that the ramp of the service can be tested without a graphics
/// device; nothing draws such a mask.
/// </remarks>
public sealed class ScreenTransitionMask
{
    /// <summary>The smallest soft edge, one grey level: it keeps <see cref="Cover"/> defined when the softness is 0.</summary>
    public const float MinimumSoftness = 1f / 255f;

    /// <summary>A mask that reads <paramref name="source"/> of <paramref name="texture"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The texture is given and <paramref name="source"/> is empty.</exception>
    public ScreenTransitionMask(Texture2D texture, Rectangle source)
    {
        if (texture != null && (source.Width <= 0 || source.Height <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "The source of a mask is not empty.");
        }

        Texture = texture;
        Source = source;
    }

    /// <summary>A mask that reads the whole of <paramref name="texture"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="texture"/> is null.</exception>
    public ScreenTransitionMask(Texture2D texture)
        : this(texture ?? throw new ArgumentNullException(nameof(texture)), new Rectangle(0, 0, texture.Width, texture.Height))
    {
    }

    /// <summary>The picture of the mask, or null for a mask that nothing draws.</summary>
    public Texture2D Texture { get; }

    /// <summary>The rectangle of <see cref="Texture"/> stretched over the view, in texels.</summary>
    public Rectangle Source { get; }

    /// <summary>
    /// How much of the overlay alpha a pixel shows, from 0 to 1 (ADR-0343): with <c>m</c> the grey level of the pixel
    /// (<c>1 - grey</c> when <paramref name="invert"/>), <c>w = max(softness, 1/255) / 2</c> and
    /// <c>x = saturate((coverage * (1 + 2w) - m) / (2w))</c>, the result is <c>x * x * (3 - 2x)</c>. At a coverage of 0
    /// nothing is covered and at 1 everything is, whatever the softness. The shader <c>ScreenTransitionMask.fx</c> computes
    /// the same value.
    /// </summary>
    public static float Cover(float grey, float coverage, float softness, bool invert)
    {
        float m = invert ? 1f - grey : grey;
        float halfWidth = MathF.Max(softness, MinimumSoftness) * 0.5f;
        float x = Math.Clamp(((coverage * (1f + (2f * halfWidth))) - m) / (2f * halfWidth), 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>True when <paramref name="softness"/> is a soft edge width: a number from 0 to 1 inclusive.</summary>
    public static bool IsValidSoftness(float softness)
    {
        return softness >= 0f && softness <= 1f;
    }
}
