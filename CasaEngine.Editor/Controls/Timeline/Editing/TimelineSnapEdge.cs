namespace CasaEngine.Editor.Controls.Timeline.Editing;

/// <summary>The edge of an item that the cursor moves while a drag goes on.</summary>
public enum TimelineSnapEdge
{
    /// <summary>The start of the item: a move, or a resize of the left edge.</summary>
    Start,

    /// <summary>The end of the item: a resize of the right edge.</summary>
    End
}
