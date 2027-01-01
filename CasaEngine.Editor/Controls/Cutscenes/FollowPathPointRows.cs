#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>
/// The rows of the points of a <c>FollowPath</c> in the Inspector (ADR-0638): one group per point with its time, its position and
/// its optional event, then the button that adds a point. Each change is one entry of the history of the document; the reason of a
/// refused value stays under its row, and that of a refused button goes to <paramref name="showMessage"/>.
/// </summary>
internal sealed class FollowPathPointRows(
    MGWindow window,
    CutsceneAssetInspectorPanel document,
    FollowPathCutsceneActionData action,
    Action<string> showMessage,
    Action refresh)
{
    private string? _refusedRow;
    private string? _refusal;

    /// <summary>The id of the group of a point in the tree.</summary>
    public static string GroupId(int index) => "points/point" + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>A path with more points than this starts with its groups folded.</summary>
    public const int MaximumPointsStartingUnfolded = 4;

    public void Build(InspectorNodeBuilder category)
    {
        // Malformed points are not shown as rows: an edit would drop what the file holds.
        if (FollowPathEditing.GetEditRefusal(action) is { } refusal)
        {
            category.Header("refused", "The points cannot be edited: " + refusal);
            return;
        }

        for (int index = 0; index < action.Points.Count; index++)
        {
            BuildPoint(category, index);
        }

        category.CustomRow("add", CreateButton("Add point", Add), spansRow: true);
    }

    private void BuildPoint(InspectorNodeBuilder category, int index)
    {
        FollowPathPoint point = action.Points[index];
        var group = category.Group(
            "point" + index.ToString(CultureInfo.InvariantCulture),
            string.Create(CultureInfo.InvariantCulture, $"Point {index + 1}  at {point.Time.GetValueOrDefault():0.####} s"),
            isExpandedByDefault: action.Points.Count <= MaximumPointsStartingUnfolded);

        group.Property("time", Row(index, "time", p => p.Time.GetValueOrDefault(), 0f, SetTime)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.05 }), "Time (s)");
        group.Property("position", Row(index, "position", p => p.Position.GetValueOrDefault(), Vector3.Zero, SetPosition), "Position");
        group.Property("event", Row(index, "event", p => p.Event?.Name ?? string.Empty, string.Empty, SetEventName),
            "Event", "Raised when the entity reaches this point. Empty: none.");
        group.Property("payload", Row(index, "payload", p => p.Event?.Payload ?? string.Empty, string.Empty, SetEventPayload), "Event payload");
        group.CustomRow("remove", CreateButton("Remove point", () => Remove(index)), spansRow: true);
    }

    private InspectorProperty<T> Row<T>(int index, string field, Func<FollowPathPoint, T> read, T defaultValue, Func<int, T, string?> write)
    {
        string row = GroupId(index) + "/" + field;
        return new InspectorProperty<T>(
                () => index < action.Points.Count ? read(action.Points[index]) : defaultValue,
                value => Accept(row, write(index, value)))
            .WithDefaultValue(defaultValue)
            .WithErrorMessage(() => _refusedRow == row ? _refusal : null);
    }

    private string? SetTime(int index, float time)
    {
        var points = FollowPathEditing.TrySetTime(action.Points, index, MathF.Round(time, 6), out string error);
        return points == null ? error : Apply(points, "Set the time of a point");
    }

    private string? SetPosition(int index, Vector3 position)
    {
        // Only a typed component is rounded: the two others keep the value of the file.
        Vector3 held = action.Points[index].Position.GetValueOrDefault();
        var rounded = new Vector3(
            position.X == held.X ? held.X : MathF.Round(position.X, 4),
            position.Y == held.Y ? held.Y : MathF.Round(position.Y, 4),
            position.Z == held.Z ? held.Z : MathF.Round(position.Z, 4));
        var points = FollowPathEditing.TrySetPosition(action.Points, index, rounded, out string error);
        return points == null ? error : Apply(points, "Set the position of a point");
    }

    // An empty name removes the event, and its payload with it.
    private string? SetEventName(int index, string name)
    {
        var points = FollowPathEditing.Copy(action.Points);
        var source = points[index].Event;
        points[index].Event = string.IsNullOrWhiteSpace(name) ? null : new EventCutsceneActionData { Name = name.Trim(), Payload = source?.Payload };
        return Apply(points, "Set the event of a point");
    }

    private string? SetEventPayload(int index, string payload)
    {
        var points = FollowPathEditing.Copy(action.Points);
        if (points[index].Event is not { } data)
        {
            return string.IsNullOrEmpty(payload) ? null : "Name the event first.";
        }

        data.Payload = string.IsNullOrEmpty(payload) ? null : payload;
        return Apply(points, "Set the event payload of a point");
    }

    private void Add()
    {
        if (Apply(FollowPathEditing.Append(action.Points), "Add a point to FollowPath") is { } refusal)
        {
            showMessage(refusal);
        }
    }

    private void Remove(int index)
    {
        var points = FollowPathEditing.TryRemove(action.Points, index, out string error);
        string? refusal = points == null ? error : Apply(points, "Remove a point of FollowPath");
        if (refusal != null)
        {
            showMessage(refusal);
        }
    }

    // Writes only a list that differs from the one the action holds: no entry for a value that does not change.
    private string? Apply(IReadOnlyList<FollowPathPoint> points, string description)
        => FollowPathEditing.AreSame(action.Points, points) ? null : document.SetFollowPathPoints(action, points, description);

    private bool Accept(string row, string? refusal)
    {
        bool changed = _refusal != refusal || (refusal != null && _refusedRow != row);
        _refusal = refusal;
        _refusedRow = refusal == null ? null : row;
        if (changed)
        {
            refresh();
        }

        return refusal == null;
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(window, _ => onClick());
        button.SetContent(new MGTextBlock(window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }
}
