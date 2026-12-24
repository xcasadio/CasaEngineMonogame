using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>The one rounding of a display colour to the 8-bit colour of a static vertex (ADR-0299, ADR-0410).</summary>
internal static class VertexColorBytes
{
    /// <summary>The nearest 8-bit colour: <c>Color(Vector4)</c> truncates, so byte / 255 could come back one lower.</summary>
    public static Color Round(Vector4 color) => new(Round(color.X), Round(color.Y), Round(color.Z), Round(color.W));

    private static byte Round(float value) => (byte)Math.Clamp(MathF.Round(value * 255.0f), 0.0f, 255.0f);
}
