using System.Globalization;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Moving and removing several selected actions of the timeline together (ADR-0314, P8), each as one history entry.
/// </summary>
public static class CutsceneGroupEdit
{
    // Half a snapping step of 1/60 s: a start that the snapping leaves within it is the start that was asked for.
    private const double StartTolerance = 0.5 / CutscenePlacement.FramesPerSecond;

    /// <summary>
    /// Creates the command that moves every action of <paramref name="actions"/> in time by <paramref name="offsetSeconds"/>,
    /// snapped to steps of 1/60 s, as one history entry. The targets are computed on one projection taken before the move; the command is
    /// then tried on the live tree (executed, projected again by <paramref name="project"/> with the same measures, undone) and kept
    /// only if every final start is the start before plus the offset. Refused, with a message that names the action: an action that
    /// contains another selected one, an action that no drag places, two actions placed by the same At or node, a placement refused,
    /// and a start that another moved action changes (a dependency, direct or through an ancestor). After a refusal the tree is as it was.
    /// </summary>
    /// <param name="project">Projects the tree as it is, with the measures of the timeline.</param>
    public static IEditorCommand? TryCreateMove(
        CutsceneEditSession session,
        IReadOnlyList<CutsceneActionData> actions,
        double offsetSeconds,
        Func<CutsceneTimelineLayout> project,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(project);

        error = string.Empty;
        var root = session.Asset.RootAction;
        var moved = Distinct(actions);
        if (root == null || moved.Count == 0)
        {
            error = "No action is selected.";
            return null;
        }

        if (!double.IsFinite(offsetSeconds))
        {
            error = "The offset must be a number of seconds.";
            return null;
        }

        double offset = Math.Round(offsetSeconds * CutscenePlacement.FramesPerSecond) / CutscenePlacement.FramesPerSecond;
        if (offset == 0d)
        {
            error = "The actions are already at this time.";
            return null;
        }

        error = GetContainmentRefusal(root, moved) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        var before = project();
        var starts = new double[moved.Count];
        var placedBy = new HashSet<CutsceneActionData>(ReferenceEqualityComparer.Instance);
        var commands = new List<IEditorCommand>(moved.Count);
        for (int index = 0; index < moved.Count; index++)
        {
            var action = moved[index];
            var item = FindPrimaryItem(before, action);
            var rule = CutscenePlacement.Resolve(root, action);
            if (item == null || !rule.CanDrag)
            {
                error = $"'{Name(action)}' cannot be placed in time: only the first action of a group can be moved.";
                return null;
            }

            if (!placedBy.Add(rule.Kind == CutscenePlacementKind.ChangeAt ? rule.At! : rule.Node!))
            {
                error = $"'{Name(action)}' is placed by the same group as another selected action: select only one of them.";
                return null;
            }

            starts[index] = item.StartSeconds;
            double current = rule.Kind == CutscenePlacementKind.ChangeAt ? rule.At!.Seconds : 0d;
            double seconds = CutscenePlacement.ConvertDrop(current, item.StartSeconds, item.StartSeconds + offset);
            var command = CutscenePlacement.TryCreatePlace(session, action, seconds, out string placeError);
            if (command == null)
            {
                error = $"'{Name(action)}': {placeError}";
                return null;
            }

            commands.Add(command);
        }

        string description = string.Create(CultureInfo.InvariantCulture, $"Move {moved.Count} actions by {offset:0.###} s");
        var composite = new EditorCompositeCommand(description, commands);

        // The trial: on the live tree, outside the history (the commands target the live instances, and the measures are kept by
        // instance, so the projection after it reads the same measures).
        composite.Execute();
        try
        {
            var after = project();
            for (int index = 0; index < moved.Count; index++)
            {
                var item = FindPrimaryItem(after, moved[index]);
                double expected = starts[index] + offset;
                if (item == null || Math.Abs(item.StartSeconds - expected) > StartTolerance)
                {
                    double actual = item?.StartSeconds ?? double.NaN;
                    error = string.Create(
                        CultureInfo.InvariantCulture,
                        $"'{Name(moved[index])}' would start at {actual:0.###} s, not {expected:0.###} s: another selected action changes its start.");
                    return null;
                }
            }
        }
        finally
        {
            composite.Undo();
        }

        return composite;
    }

    /// <summary>
    /// Creates the command that removes every action of <paramref name="actions"/>, as one history entry; an action inside another
    /// selected one goes with it and is not removed twice. Refused, with the reason, when one of them cannot be removed (the root).
    /// </summary>
    public static IEditorCommand? TryCreateRemove(CutsceneEditSession session, IReadOnlyList<CutsceneActionData> actions, out string error)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(actions);

        error = string.Empty;
        var root = session.Asset.RootAction;
        var selected = Distinct(actions);
        if (root == null || selected.Count == 0)
        {
            error = "No action is selected.";
            return null;
        }

        var removed = new List<CutsceneActionData>(selected.Count);
        foreach (var action in selected)
        {
            if (!selected.Any(other => !ReferenceEquals(other, action) && CutsceneActionTree.Contains(other, action)))
            {
                removed.Add(action);
            }
        }

        foreach (var action in removed)
        {
            string? refusal = RemoveCutsceneActionCommand.GetRefusal(session, action);
            if (refusal != null)
            {
                error = $"'{Name(action)}': {refusal}";
                return null;
            }
        }

        // Later actions of the tree first: a removal never shifts the index of an action removed after it, and the undo puts them
        // back from the first.
        var order = Preorder(root);
        removed.Sort((left, right) => order[right].CompareTo(order[left]));
        var commands = removed.Select(action => (IEditorCommand)new RemoveCutsceneActionCommand(session, action)).ToList();
        return new EditorCompositeCommand($"Remove {removed.Count} actions", commands);
    }

    private static string? GetContainmentRefusal(CutsceneActionData root, List<CutsceneActionData> actions)
    {
        foreach (var action in actions)
        {
            if (!CutsceneActionTree.Contains(root, action))
            {
                return "An action is not in the cutscene.";
            }
        }

        foreach (var outer in actions)
        {
            foreach (var inner in actions)
            {
                if (!ReferenceEquals(outer, inner) && CutsceneActionTree.Contains(outer, inner))
                {
                    return $"'{Name(outer)}' contains '{Name(inner)}': select one or the other to move them.";
                }
            }
        }

        return null;
    }

    private static List<CutsceneActionData> Distinct(IReadOnlyList<CutsceneActionData> actions)
    {
        var seen = new HashSet<CutsceneActionData>(ReferenceEqualityComparer.Instance);
        var result = new List<CutsceneActionData>(actions.Count);
        foreach (var action in actions)
        {
            if (action != null && seen.Add(action))
            {
                result.Add(action);
            }
        }

        return result;
    }

    private static Dictionary<CutsceneActionData, int> Preorder(CutsceneActionData root)
    {
        var order = new Dictionary<CutsceneActionData, int>(ReferenceEqualityComparer.Instance);
        void Visit(CutsceneActionData action)
        {
            order[action] = order.Count;
            foreach (var child in CutsceneActionCatalog.GetChildren(action))
            {
                Visit(child);
            }
        }

        Visit(root);
        return order;
    }

    private static CutsceneTimelineItem? FindPrimaryItem(CutsceneTimelineLayout layout, CutsceneActionData action)
    {
        foreach (var item in layout.Items)
        {
            if (ReferenceEquals(item.Action, action) && item.IsPrimary)
            {
                return item;
            }
        }

        return null;
    }

    private static string Name(CutsceneActionData action) => CutsceneActionSummary.Describe(action);
}
