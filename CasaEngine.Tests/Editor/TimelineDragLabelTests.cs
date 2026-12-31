using CasaEngine.Editor.Controls.Timeline.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The time label of a drag in a timeline: its text, its place near the cursor and what it allocates.</summary>
public sealed class TimelineDragLabelTests
{
    private static readonly Point Size = new(100, 14);
    private static readonly Rectangle View = new(0, 0, 400, 60);

    [Fact]
    public void TextGivesTheTimeAndTheImageNumber()
    {
        Assert.Equal("0.500 s  (frame 30)", new TimelineDragLabel().Get(0.5f, 60f));
    }

    [Fact]
    public void TextFollowsTheValue()
    {
        var label = new TimelineDragLabel();
        label.Get(0.5f, 60f);

        Assert.Equal("1.000 s  (frame 30)", label.Get(1f, 30f));
    }

    [Fact]
    public void LabelSitsAboveAndRightOfTheCursor()
    {
        Rectangle box = TimelineDragLabel.Place(new Point(100, 40), Size, View);

        Assert.True(box.Left > 100);
        Assert.True(box.Bottom < 40);
    }

    [Theory]
    [InlineData(399, 40)]
    [InlineData(1, 2)]
    [InlineData(200, 59)]
    public void LabelStaysInsideTheViewAtItsEdges(int x, int y)
    {
        Rectangle box = TimelineDragLabel.Place(new Point(x, y), Size, View);

        Assert.True(View.Contains(box), box.ToString());
    }

    [Fact]
    public void SameValueAllocatesNothing()
    {
        var label = new TimelineDragLabel();
        string first = label.Get(0.5f, 60f);

        long before = AllocationWindow.Start();
        string last = first;
        for (int index = 0; index < 1000; index++)
        {
            last = label.Get(0.5f, 60f);
            TimelineDragLabel.Place(new Point(index, 30), Size, View);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Same(first, last);
        Assert.Equal(0, allocated);
    }
}
