#nullable enable

using System;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Effects;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The picture of an image of a visual effect as the preview took it (ADR-0568), over a checkerboard where it can be transparent. It
/// reads the picture again at each frame: the picture belongs to the effect that plays, and is gone when it ends.
/// </summary>
internal sealed class VisualEffectCaptureThumbnail : MGElement
{
    public const int PictureHeight = 120;

    private const int PreferredPictureWidth = 240;
    private const int CheckSize = 12;

    private static readonly Color DarkCheck = new(88, 88, 88);
    private static readonly Color LightCheck = new(136, 136, 136);

    private readonly Func<VisualEffectCapture?> _capture;
    private readonly Func<string, Texture2D?> _readPicture;

    public VisualEffectCaptureThumbnail(MGWindow window, Func<VisualEffectCapture?> capture, Func<string, Texture2D?> readPicture)
        : base(window, MGElementType.Misc)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _readPicture = readPicture ?? throw new ArgumentNullException(nameof(readPicture));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        IsHitTestVisible = false;
    }

    /// <summary>The picture it shows now, or null.</summary>
    public Texture2D? Picture => _capture() is { } capture ? _readPicture(capture.Name) : null;

    /// <summary>The largest rectangle of the proportions of a picture inside <paramref name="bounds"/>, in the middle.</summary>
    public static Rectangle Fit(Rectangle bounds, int width, int height)
    {
        float scale = Math.Min(bounds.Width / (float)width, bounds.Height / (float)height);
        var size = new Point(Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        return new Rectangle(bounds.X + (bounds.Width - size.X) / 2, bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y);
    }

    public override Thickness MeasureSelfOverride(Size availableSize, out Thickness sharedSize)
    {
        sharedSize = new Thickness(0);
        return new Thickness(Math.Min(PreferredPictureWidth, availableSize.Width), PictureHeight, 0, 0);
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        if (layoutBounds.Width <= 0 || layoutBounds.Height <= 0)
        {
            return;
        }

        Vector2 origin = DA.Offset.ToVector2();
        DA.Context.FillRectangle(origin, new RectangleF(layoutBounds.X, layoutBounds.Y, layoutBounds.Width, layoutBounds.Height), EditorThemePalette.PreviewSurfaceBackground * DA.Opacity);
        if (_capture() is not { } capture || _readPicture(capture.Name) is not { } picture)
        {
            return;
        }

        Rectangle destination = Fit(layoutBounds, picture.Width, picture.Height);
        if (capture.Transparent)
        {
            DrawChecks(DA, origin, destination);
        }

        DA.Context.DrawTextureTo(EditorIcons.AsImage(picture)!, null, new Rectangle(destination.Location + DA.Offset, destination.Size), Color.White * DA.Opacity);
    }

    private static void DrawChecks(ElementDrawArgs DA, Vector2 origin, Rectangle bounds)
    {
        DA.Context.FillRectangle(origin, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), DarkCheck * DA.Opacity);
        for (int y = 0; y < bounds.Height; y += CheckSize)
        {
            for (int x = y / CheckSize % 2 * CheckSize; x < bounds.Width; x += 2 * CheckSize)
            {
                DA.Context.FillRectangle(
                    origin,
                    new RectangleF(bounds.X + x, bounds.Y + y, Math.Min(CheckSize, bounds.Width - x), Math.Min(CheckSize, bounds.Height - y)),
                    LightCheck * DA.Opacity);
            }
        }
    }
}
