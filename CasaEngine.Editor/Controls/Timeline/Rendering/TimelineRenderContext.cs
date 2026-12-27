#nullable enable

using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;

namespace CasaEngine.Editor.Controls.Timeline.Rendering;

/// <summary>What an item renderer needs to draw. The viewport reuses one instance from a draw to the next: a renderer
/// reads it during the call and does not keep it.</summary>
public sealed class TimelineRenderContext
{
    public required TimelineModel Model { get; set; }

    public required TimelineViewTransform Transform { get; set; }

    public float CurrentTime { get; set; }

    public ITextMeasurementEngine? TextEngine { get; set; }

    public ResolvedFont Font { get; set; }

    public float FontScale { get; set; } = 1f;

    /// <summary>Fills <paramref name="cached"/> with the values of this draw, creating it on the first one.</summary>
    internal static TimelineRenderContext Refresh(TimelineRenderContext? cached, TimelineModel model,
        TimelineViewTransform transform, float currentTime, ITextMeasurementEngine? textEngine, ResolvedFont font,
        float fontScale)
    {
        cached ??= new TimelineRenderContext { Model = model, Transform = transform };
        cached.Model = model;
        cached.Transform = transform;
        cached.CurrentTime = currentTime;
        cached.TextEngine = textEngine;
        cached.Font = font;
        cached.FontScale = fontScale;
        return cached;
    }
}
