#nullable enable
using System;
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

// The ranges: named parts of the curve, both ends included. On a closed curve, an end before the start passes through the junction.
public sealed partial class SplineComponentEditor
{
    internal const string RangeCategory = "Ranges";

    /// <summary>Adds a range over the first segment: one history entry. Refused when the curve has no segment.</summary>
    internal bool AddRange() => RunEdit(
        "add range",
        spline => spline.AddRange(new SplineRange("range", new SplineLocation(0, 0f), new SplineLocation(0, 1f))));

    internal bool RemoveRange(int index) => RunEdit("remove range", spline => spline.RemoveRangeAt(index));

    private void AddRangeSection(InspectorBuilder builder, Spline spline)
    {
        InspectorNodeBuilder category = builder.Category(RangeCategory);
        for (int rangeIndex = 0; rangeIndex < spline.RangeCount; rangeIndex++)
        {
            int range = rangeIndex;
            InspectorNodeBuilder group = category.Group($"range{range}", spline.GetRange(range).Name, isExpandedByDefault: false);
            group.Property("Name", CreateRangeProperty(range, "Name", item => item.Name, (item, value) => item with { Name = value }));
            group.Property("StartSegment", CreateRangeProperty(
                range, "Start Segment", item => item.Start.Segment, (item, value) => item with { Start = item.Start with { Segment = value } }), "Start Segment");
            group.Property("StartT", CreateRangeProperty(
                range, "Start Parameter", item => item.Start.T, (item, value) => item with { Start = item.Start with { T = value } }), "Start Parameter", "From 0 to 1 along the segment.");
            group.Property("EndSegment", CreateRangeProperty(
                range, "End Segment", item => item.End.Segment, (item, value) => item with { End = item.End with { Segment = value } }), "End Segment");
            group.Property("EndT", CreateRangeProperty(
                range, "End Parameter", item => item.End.T, (item, value) => item with { End = item.End with { T = value } }), "End Parameter", "From 0 to 1 along the segment.");
            AddButtonRow(group, "Remove", "Remove Range", () => RemoveRange(range));
        }

        AddButtonRow(category, "Add", "Add Range", () => AddRange());
    }

    private InspectorProperty<T> CreateRangeProperty<T>(int index, string subject, Func<SplineRange, T> read, Func<SplineRange, T, SplineRange> change)
        => CreateSplineProperty(
            $"Range {index} {subject}",
            spline => read(spline.GetRange(index)),
            (spline, value) => spline.SetRange(index, change(spline.GetRange(index), value)));
}
