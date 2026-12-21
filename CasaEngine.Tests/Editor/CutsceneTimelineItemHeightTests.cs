using CasaEngine.Editor.Controls.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The height of a bar of the cutscene timeline: tall enough for its label line, never out of its row.</summary>
public class CutsceneTimelineItemHeightTests
{
    [Fact]
    public void BarKeepsItsInset_WhenTheLabelFits()
    {
        CutsceneTimelineItemRenderer.GetVerticalExtent(100f, 134f, 5f, 15f, out float top, out float bottom);

        Assert.Equal(105f, top);
        Assert.Equal(129f, bottom);
    }

    [Fact]
    public void BarGrowsEvenly_UntilTheLabelLineFits()
    {
        // A compact row of 23 px leaves 13 px to a bar: a 15 px line and 1 px above and below need 17.
        CutsceneTimelineItemRenderer.GetVerticalExtent(100f, 123f, 5f, 15f, out float top, out float bottom);

        Assert.Equal(103f, top);
        Assert.Equal(120f, bottom);
    }

    [Fact]
    public void BarNeverLeavesItsRow()
    {
        CutsceneTimelineItemRenderer.GetVerticalExtent(100f, 123f, 5f, 40f, out float top, out float bottom);

        Assert.Equal(100f, top);
        Assert.Equal(123f, bottom);
    }

    [Fact]
    public void BarKeepsItsInset_WithoutAFont()
    {
        CutsceneTimelineItemRenderer.GetVerticalExtent(100f, 123f, 5f, 0f, out float top, out float bottom);

        Assert.Equal(105f, top);
        Assert.Equal(118f, bottom);
    }
}
