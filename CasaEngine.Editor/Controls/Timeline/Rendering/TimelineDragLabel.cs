#nullable enable

using System;
using System.Globalization;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.Timeline.Rendering;

/// <summary>The time and image number shown near the cursor while an item of a timeline is dragged.</summary>
internal sealed class TimelineDragLabel
{
    private const int CursorGap = 12;

    private long _milliseconds = long.MinValue;
    private long _frame = long.MinValue;
    private string _text = string.Empty;

    /// <summary>The text of a time; the same instance, without allocation, as long as the shown values do not change.</summary>
    public string Get(float timeSeconds, float frameRate)
    {
        long milliseconds = (long)Math.Round(timeSeconds * 1000d);
        long frame = (long)Math.Round(timeSeconds * (double)(frameRate > 0f ? frameRate : 60f));
        if (milliseconds != _milliseconds || frame != _frame)
        {
            _milliseconds = milliseconds;
            _frame = frame;
            _text = string.Create(CultureInfo.InvariantCulture, $"{milliseconds / 1000d:0.000} s  (frame {frame})");
        }

        return _text;
    }

    /// <summary>Puts a label of <paramref name="size"/> above and to the right of the cursor, on the other side when it would leave
    /// <paramref name="view"/>, and always inside the view when the view is large enough.</summary>
    public static Rectangle Place(Point cursor, Point size, Rectangle view)
    {
        int x = cursor.X + CursorGap;
        if (x + size.X > view.Right)
        {
            x = cursor.X - CursorGap - size.X;
        }

        int y = cursor.Y - CursorGap - size.Y;
        if (y < view.Top)
        {
            y = cursor.Y + CursorGap;
        }

        x = Math.Max(view.Left, Math.Min(x, view.Right - size.X));
        y = Math.Max(view.Top, Math.Min(y, view.Bottom - size.Y));
        return new Rectangle(x, y, size.X, size.Y);
    }
}
