using System.Reflection;
using CasaEngine.Editor.Styling;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The editor UI is blended with premultiplied alpha: a translucent colour must be premultiplied.</summary>
public sealed class EditorThemePaletteTests
{
    [Theory]
    [InlineData(nameof(EditorThemePalette.AccentSelection), 58, 110, 182, 185)]
    [InlineData(nameof(EditorThemePalette.GridItemSelectedBackground), 52, 96, 156, 180)]
    [InlineData(nameof(EditorThemePalette.GridItemHoverBackground), 50, 50, 58, 180)]
    public void ATranslucentColour_IsThePremultipliedFormOfItsTint(string name, int red, int green, int blue, int alpha)
    {
        var colour = (Color)typeof(EditorThemePalette).GetField(name, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;

        Assert.Equal(Color.FromNonPremultiplied(red, green, blue, alpha), colour);
    }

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
