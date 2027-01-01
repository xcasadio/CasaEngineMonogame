using CasaEngine.Editor.Styling;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The editor UI is blended with premultiplied alpha: a translucent colour must be premultiplied.</summary>
public sealed class EditorThemePaletteTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void DropHighlight_TintsWhatIsUnderItWithoutHidingIt(int under)
    {
        var highlight = EditorThemePalette.DropHighlight;

        // Steel blue (70, 130, 180) at 96 / 255 over the background, as premultiplied blending shows it.
        AssertBlend(70, highlight.R);
        AssertBlend(130, highlight.G);
        AssertBlend(180, highlight.B);

        void AssertBlend(int tint, byte source)
        {
            float shown = MathHelper.Min(255f, source + under * (255 - highlight.A) / 255f);
            Assert.InRange(shown, under + (tint - under) * 96f / 255f - 1f, under + (tint - under) * 96f / 255f + 1f);
        }
    }
}
