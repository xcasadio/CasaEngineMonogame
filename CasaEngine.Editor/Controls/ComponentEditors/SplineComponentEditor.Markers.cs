#nullable enable
using System;
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.ComponentEditors;

// The markers: named positions with a value, attached to no point, in an order the game may read.
public sealed partial class SplineComponentEditor
{
    internal const string MarkerCategory = "Markers";

    /// <summary>
    /// Adds a marker after the others, at the first point of the curve: one history entry. "Insert After" of the viewport adds one
    /// between two others.
    /// </summary>
    internal bool AddMarker() => RunEdit(
        "add marker",
        spline => spline.AddMarker(new SplineMarker("marker", spline.PointCount > 0 ? spline.GetPoint(0).Position : Vector3.Zero, 0f)));

    internal bool RemoveMarker(int index) => RunEdit("remove marker", spline => spline.RemoveMarkerAt(index));

    private void AddMarkerSection(InspectorBuilder builder, Spline spline)
    {
        InspectorNodeBuilder category = builder.Category(MarkerCategory);
        for (int markerIndex = 0; markerIndex < spline.MarkerCount; markerIndex++)
        {
            int marker = markerIndex;
            InspectorNodeBuilder group = category.Group($"marker{marker}", $"{marker}: {spline.GetMarker(marker).Name}", isExpandedByDefault: false);
            group.Property("Name", CreateMarkerProperty(marker, "Name", item => item.Name, (item, value) => item with { Name = value }));
            group.Property(
                "Position",
                CreateMarkerProperty(marker, "Position", item => item.Position, (item, value) => item with { Position = value }),
                toolTip: "In the space of the component.");
            group.Property("Value", CreateMarkerProperty(marker, "Value", item => item.Value, (item, value) => item with { Value = value }));
            AddButtonRow(group, "Remove", "Remove Marker", () => RemoveMarker(marker));
        }

        AddButtonRow(category, "Add", "Add Marker", () => AddMarker());
    }

    private InspectorProperty<T> CreateMarkerProperty<T>(int index, string subject, Func<SplineMarker, T> read, Func<SplineMarker, T, SplineMarker> change)
        => CreateSplineProperty(
            $"Marker {index} {subject}",
            spline => read(spline.GetMarker(index)),
            (spline, value) => spline.SetMarker(index, change(spline.GetMarker(index), value)));
}
