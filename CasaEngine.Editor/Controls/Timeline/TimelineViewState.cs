using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.Controls.Timeline;

internal sealed class TimelineViewState
{
    public float PixelsPerSecond { get; set; } = 96f;

    public float ScrollX { get; set; }

    public Guid? SelectedItemId { get; set; }

    /// <summary>The other selected items, when the control allows several (<see cref="TimelineControl.MultiSelectEnabled"/>); never holds <see cref="SelectedItemId"/>.</summary>
    public List<Guid> ExtraSelectedItemIds { get; } = new();

    public Guid? SelectedTrackId { get; set; }
}