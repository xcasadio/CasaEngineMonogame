using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>One sprite of a lens flare: a texture asset, a rectangle relative to the view, a colour (ADR-0186).</summary>
public readonly struct LensFlareSprite
{
    public LensFlareSprite(Guid textureAssetId, Rectangle rectangle, Color color)
    {
        TextureAssetId = textureAssetId;
        Rectangle = rectangle;
        Color = color;
    }

    /// <summary>Identifier of the <c>Texture</c> asset drawn.</summary>
    public Guid TextureAssetId { get; }

    /// <summary>Rectangle in pixels, relative to the top left corner of the view.</summary>
    public Rectangle Rectangle { get; }

    /// <summary>Tint (RGB) and opacity (A) of the sprite.</summary>
    public Color Color { get; }
}

/// <summary>
/// Pure layout of a lens flare (ADR-0186): where the source falls on the view, then the rectangle and the colour of every
/// element along the line from the source through the centre of the view. The formulas are those of the lens flare of the
/// original RacingGame (<c>LensFlare.Render</c>, <c>BaseGame.Convert3DPointTo2D</c>), with the four differences the ADR
/// lists. No device, no allocation: the caller owns the output list.
/// </summary>
public static class LensFlareLayout
{
    /// <summary>
    /// Projects <paramref name="sourcePosition"/> with <paramref name="viewProjection"/> on a view of the given size.
    /// Returns false when the source is not in front of the camera (clip <c>w</c> zero or negative); otherwise the point,
    /// in pixels relative to the top left corner of the view, rounded as the original does (halves of the view in
    /// integer division).
    /// </summary>
    public static bool TryComputeSourcePoint(Vector3 sourcePosition, Matrix viewProjection, int viewportWidth, int viewportHeight, out Point point)
    {
        Vector4 clip = Vector4.Transform(new Vector4(sourcePosition, 1f), viewProjection);

        if (clip.W <= 0f)
        {
            point = Point.Zero;
            return false;
        }

        float ndcX = clip.X / clip.W;
        float ndcY = clip.Y / clip.W;
        int halfWidth = viewportWidth / 2;
        int halfHeight = viewportHeight / 2;

        point = new Point(
            (int)Math.Round(ndcX * halfWidth) + halfWidth,
            (int)Math.Round(-ndcY * halfHeight) + halfHeight);
        return true;
    }

    /// <summary>
    /// Fills <paramref name="output"/> (cleared first) with the sprites of <paramref name="elements"/>, in their order, for
    /// a source at <paramref name="source"/> on a view of the given size. <paramref name="size"/> is the reference size as
    /// a fraction of the view width; <paramref name="edgeFadeStart"/> the distance from the centre, as a fraction of the
    /// view height, where the fade of the elements that fade starts (0: no fade), their opacity reaching zero at twice
    /// that distance. An element of zero side or zero opacity byte is left out.
    /// </summary>
    public static void Compute(
        Point source,
        int viewportWidth,
        int viewportHeight,
        float size,
        float edgeFadeStart,
        float intensity,
        IReadOnlyList<LensFlareElement> elements,
        List<LensFlareSprite> output)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(output);

        output.Clear();

        if (intensity <= 0f)
        {
            return;
        }

        int reference = (int)(size * viewportWidth);
        var center = new Point(viewportWidth / 2, viewportHeight / 2);
        var relative = new Point(center.X - source.X, center.Y - source.Y);
        float fade = ComputeEdgeFade(relative, viewportHeight, edgeFadeStart);

        for (int i = 0; i < elements.Count; i++)
        {
            LensFlareElement element = elements[i];

            if (element == null)
            {
                continue;
            }

            int side = (int)(reference * element.Scale);

            if (side <= 0)
            {
                continue;
            }

            float opacity = element.Color.A / 255f * element.Intensity * intensity * (element.FadesAtScreenEdge ? fade : 1f);
            opacity = MathHelper.Clamp(opacity, 0f, 1f);
            var alpha = (byte)(opacity * 255f);

            if (alpha == 0)
            {
                continue;
            }

            var rectangle = new Rectangle(
                (int)(center.X - relative.X * element.Position - side / 2),
                (int)(center.Y - relative.Y * element.Position - side / 2),
                side,
                side);

            output.Add(new LensFlareSprite(element.TextureAssetId, rectangle, new Color(element.Color.R, element.Color.G, element.Color.B, alpha)));
        }
    }

    /// <summary>
    /// Fade of the elements that fade at the screen edge: 1 when <paramref name="edgeFadeStart"/> is zero or less, or
    /// within the start distance; then linear down to zero at twice that distance. The distance is the larger of the two
    /// absolute offsets from the centre (the original takes the absolute value of the larger signed offset).
    /// </summary>
    public static float ComputeEdgeFade(Point relative, int viewportHeight, float edgeFadeStart)
    {
        if (edgeFadeStart <= 0f)
        {
            return 1f;
        }

        float start = edgeFadeStart * viewportHeight;
        float distance = Math.Max(Math.Abs(relative.X), Math.Abs(relative.Y));

        if (distance <= start)
        {
            return 1f;
        }

        float fade = 1f - (distance - start) / start;
        return fade > 0f ? fade : 0f;
    }
}
