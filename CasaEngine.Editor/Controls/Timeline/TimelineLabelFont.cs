using MGUI.Core.UI;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;

namespace CasaEngine.Editor.Controls.Timeline;

/// <summary>The font of the texts a timeline draws: ruler ticks, track names and item labels.</summary>
internal static class TimelineLabelFont
{
    public static bool TryResolve(MGElement element, out ITextMeasurementEngine textEngine, out ResolvedFont font, out float scale)
    {
        textEngine = element.GetTextEngine();
        font = textEngine.ResolveFont(new FontSpec(element.ParentWindow.Desktop.DefaultFontFamily, TimelineControlMetrics.LabelFontSize, CustomFontStyles.Normal));
        scale = font.ExactScale;
        return font.IsAvailable;
    }
}
