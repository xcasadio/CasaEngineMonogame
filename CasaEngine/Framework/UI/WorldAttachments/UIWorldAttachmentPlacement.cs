using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The window an attached element is drawn in, as it is placed on the surface of its view. The game reads it from the MGUI
/// window; the preview of the screen editor gives the place the window has in the game.
/// </summary>
/// <param name="Origin">Top-left corner of the window on the surface, in surface pixels.</param>
/// <param name="Size">Size of the window, in design pixels.</param>
/// <param name="Scale">Surface pixels per design pixel, from <paramref name="Origin"/>. Positive.</param>
public readonly record struct UIWorldAttachmentWindow(Vector2 Origin, Vector2 Size, float Scale);

/// <summary>
/// Where an element attached to the world is drawn (ADR-0399). Pure: no device, no MGUI, no state, no allocation. Shared by the
/// game, which projects a point of the world, and by the preview of the screen editor, which has a normalized point only.
/// </summary>
public static class UIWorldAttachmentPlacement
{
    /// <summary>
    /// Projects a point of the world on a view: (0, 0) is the top-left corner of the view and (1, 1) its bottom-right one, so
    /// the result does not depend on the size the scene is rendered at. A point beside the view gives a value out of that range.
    /// </summary>
    /// <returns>False for a point behind the camera, in front of its near plane or beyond its far plane.</returns>
    public static bool TryProject(in Matrix viewProjection, Vector3 worldPoint, out Vector2 normalizedPoint)
    {
        var clip = Vector4.Transform(new Vector4(worldPoint, 1f), viewProjection);

        // Written so that a NaN is refused too.
        if (!(clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W))
        {
            normalizedPoint = default;
            return false;
        }

        normalizedPoint = new Vector2((clip.X / clip.W + 1f) * 0.5f, (1f - clip.Y / clip.W) * 0.5f);
        return true;
    }

    /// <summary>
    /// The translation that puts the pivot of an element on a point of the view. The top-left corner of the element is rounded to
    /// a pixel of the surface, not to a design pixel, so the text stays sharp and the motion stays fine; the pivot is then within
    /// half a surface pixel of its point.
    /// </summary>
    /// <param name="normalizedPoint">The point on the view, as <see cref="TryProject"/> gives it.</param>
    /// <param name="surface">The whole surface of the view, in surface pixels.</param>
    /// <param name="window">The window of the element on that surface.</param>
    /// <param name="elementBounds">
    /// Where the layout puts the element, in the space of the window before its scale: the origin of the window, then design pixels.
    /// </param>
    /// <param name="settings">How the element is placed on its point.</param>
    /// <param name="translation">What to add to the place of the element, in design pixels.</param>
    /// <returns>False when the bounds hide the element.</returns>
    public static bool TryPlace(
        Vector2 normalizedPoint,
        Rectangle surface,
        in UIWorldAttachmentWindow window,
        Rectangle elementBounds,
        in UIWorldAttachmentSettings settings,
        out Vector2 translation)
    {
        translation = default;

        // In design pixels, from the origin of the window.
        float x = (surface.X + normalizedPoint.X * surface.Width - window.Origin.X) / window.Scale + settings.Offset.X;
        float y = (surface.Y + normalizedPoint.Y * surface.Height - window.Origin.Y) / window.Scale + settings.Offset.Y;

        if (settings.BoundsMode != UIWorldAttachmentBoundsMode.None
            && (!TryBound(ref x, settings.Margins.Left, window.Size.X - settings.Margins.Right, window.Size.X, settings.BoundsMode)
                || !TryBound(ref y, settings.Margins.Top, window.Size.Y - settings.Margins.Bottom, window.Size.Y, settings.BoundsMode)))
        {
            return false;
        }

        float left = RoundToSurface(x - settings.Pivot.X * elementBounds.Width, window.Origin.X, window.Scale);
        float top = RoundToSurface(y - settings.Pivot.Y * elementBounds.Height, window.Origin.Y, window.Scale);
        translation = new Vector2(left - (elementBounds.X - window.Origin.X), top - (elementBounds.Y - window.Origin.Y));
        return true;
    }

    /// <summary>One axis of the bounds. Margins that leave no room put a held point in the middle of the window.</summary>
    private static bool TryBound(ref float value, float minimum, float maximum, float size, UIWorldAttachmentBoundsMode mode)
    {
        bool hasRoom = minimum <= maximum;
        if (mode == UIWorldAttachmentBoundsMode.Hide)
        {
            return hasRoom && value >= minimum && value <= maximum;
        }

        value = hasRoom ? Math.Clamp(value, minimum, maximum) : size * 0.5f;
        return true;
    }

    // Floor(x + 0.5) and not Round, whose ties go to the even pixel: a steady motion would then step unevenly.
    private static float RoundToSurface(float value, float origin, float scale)
        => (MathF.Floor(origin + value * scale + 0.5f) - origin) / scale;
}
