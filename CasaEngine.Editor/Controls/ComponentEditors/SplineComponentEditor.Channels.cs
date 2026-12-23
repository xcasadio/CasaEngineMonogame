#nullable enable
using System.Globalization;
using CasaEngine.Framework.Splines;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

// The channels: a named value at each point.
public sealed partial class SplineComponentEditor
{
    internal const string ChannelCategory = "Channels";

    /// <summary>Adds a channel under a free name, 0 at every point: one history entry.</summary>
    internal bool AddChannel() => RunEdit("add channel", spline =>
    {
        string name = "channel";
        for (int number = 2; spline.FindChannel(name) >= 0; number++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"channel {number}");
        }

        spline.AddChannel(name, 0f);
    });

    internal bool RemoveChannel(int index) => RunEdit("remove channel", spline => spline.RemoveChannelAt(index));

    private void AddChannelSection(InspectorBuilder builder, Spline spline)
    {
        InspectorNodeBuilder category = builder.Category(ChannelCategory);
        for (int channelIndex = 0; channelIndex < spline.ChannelCount; channelIndex++)
        {
            int channel = channelIndex;
            string name = spline.GetChannel(channel).Name;
            InspectorNodeBuilder group = category.Group($"channel{channel}", name, isExpandedByDefault: false);
            group.Property("Name", CreateSplineProperty(
                $"Channel {name} Name",
                curve => curve.GetChannel(channel).Name,
                (curve, value) => curve.RenameChannel(channel, value)));
            group.Property("Interpolation", CreateSplineProperty(
                $"Channel {name} Interpolation",
                curve => curve.GetChannel(channel).Interpolation,
                (curve, value) => curve.SetChannelInterpolation(channel, value)));
            for (int pointIndex = 0; pointIndex < spline.PointCount; pointIndex++)
            {
                int point = pointIndex;
                group.Property($"point{point}", CreateSplineProperty(
                    $"Channel {name} Point {point}",
                    curve => curve.GetChannel(channel).GetValue(point),
                    (curve, value) => curve.SetChannelValue(channel, point, value)), $"Point {point}");
            }

            AddButtonRow(group, "Remove", "Remove Channel", () => RemoveChannel(channel));
        }

        AddButtonRow(category, "Add", "Add Channel", () => AddChannel());
    }
}
