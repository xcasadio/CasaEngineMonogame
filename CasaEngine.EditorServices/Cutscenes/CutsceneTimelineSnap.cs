using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>The edge of a timeline item that a drag moves.</summary>
public enum CutsceneSnapEdge
{
    /// <summary>A move: the start of the item follows the cursor, and its end follows its start.</summary>
    Start,

    /// <summary>A resize: only the end of the item follows the cursor.</summary>
    End,
}

/// <summary>
/// Snapping a dragged edge of the cutscene timeline to its neighbours (ADR-0280, P6 to P8): the choice of the time, and the
/// list of the times it may snap to. Both are meant for the mouse-move path of a drag: they allocate nothing when the
/// caller reuses its list, and use no LINQ and no closure.
/// </summary>
public static class CutsceneTimelineSnap
{
    /// <summary>
    /// The time of the dragged edge, snapped then aligned. The candidate nearest to the edge, if it is within
    /// <paramref name="thresholdSeconds"/> (the limit included), wins; for a move
    /// (<see cref="CutsceneSnapEdge.Start"/>) the end of the item is compared too, and when it is the nearer one the item
    /// is placed so that its end falls on the candidate. Two candidates at the same distance: the earlier wins. The snapped
    /// time is then aligned on the frame, so the written value stays a multiple of a frame, and finally raised to
    /// <paramref name="lowestInstantSeconds"/>. With no candidate in reach the result is the raw time aligned.
    /// </summary>
    /// <param name="rawSeconds">The time of the dragged edge as the cursor gives it, before any snapping.</param>
    /// <param name="durationSeconds">The duration of the item; read for a move only.</param>
    /// <param name="edge">The edge that moves.</param>
    /// <param name="candidates">The times the edge may snap to; not modified.</param>
    /// <param name="thresholdSeconds">How far a candidate may be, in seconds (the pixel threshold converted by the caller).</param>
    /// <param name="framesPerSecond">The frame rate the result is aligned on; not above 0 means no alignment.</param>
    /// <param name="lowestInstantSeconds">The time the result never goes below.</param>
    public static double Snap(
        double rawSeconds,
        double durationSeconds,
        CutsceneSnapEdge edge,
        IReadOnlyList<double> candidates,
        double thresholdSeconds,
        double framesPerSecond,
        double lowestInstantSeconds)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        if (!double.IsFinite(rawSeconds))
        {
            return lowestInstantSeconds;
        }

        double duration = edge == CutsceneSnapEdge.Start && double.IsFinite(durationSeconds) && durationSeconds > 0 ? durationSeconds : 0;
        double snapped = rawSeconds;
        bool found = false;
        double bestDistance = 0;
        double bestCandidate = 0;

        for (int index = 0; index < candidates.Count; index++)
        {
            double candidate = candidates[index];
            if (!double.IsFinite(candidate))
            {
                continue;
            }

            double distance = Math.Abs(candidate - rawSeconds);
            if (IsBetter(distance, candidate, thresholdSeconds, found, bestDistance, bestCandidate))
            {
                found = true;
                bestDistance = distance;
                bestCandidate = candidate;
                snapped = candidate;
            }

            if (duration > 0)
            {
                double endDistance = Math.Abs(candidate - (rawSeconds + duration));
                if (IsBetter(endDistance, candidate, thresholdSeconds, found, bestDistance, bestCandidate))
                {
                    found = true;
                    bestDistance = endDistance;
                    bestCandidate = candidate;
                    snapped = candidate - duration;
                }
            }
        }

        double aligned = framesPerSecond > 0 ? Math.Round(snapped * framesPerSecond) / framesPerSecond : snapped;
        return Math.Max(aligned, lowestInstantSeconds);
    }

    /// <summary>
    /// Fills <paramref name="candidates"/> (cleared first) with the times a dragged edge may snap to: the start and the end
    /// of the items of the layout, and the playhead when one is given. An item without duration gives its start only.
    /// Never candidates: the items of a branch that the shown draws do not pick (ADR-0544), the dragged item and the actions that move with it (for a move, the subtree of the At that is
    /// changed or of the node that is wrapped in a new At; for a resize, the subtree of the action), and the end of a bar
    /// whose duration only a play can measure and that has no measure yet. For a resize
    /// (<see cref="CutsceneSnapEdge.End"/>) the items that follow the action in a Sequence, a Repeat or an At, at any
    /// level, the ranges of the Repeat actions that hold it and the open bar are left out too, since the new end moves them.
    /// </summary>
    /// <param name="root">The root action of the cutscene.</param>
    /// <param name="layout">The projection of the cutscene, with the measures of the last play if there are some.</param>
    /// <param name="action">The action that is moved or resized.</param>
    /// <param name="edge">The edge that moves: a move for <see cref="CutsceneSnapEdge.Start"/>, a resize for <see cref="CutsceneSnapEdge.End"/>.</param>
    /// <param name="playheadSeconds">The playhead, given only when it may be a target (the preview is not playing).</param>
    /// <param name="candidates">The list to fill; the caller keeps it between calls so that nothing is allocated.</param>
    public static void CollectCandidates(
        CutsceneActionData root,
        CutsceneTimelineLayout layout,
        CutsceneActionData action,
        CutsceneSnapEdge edge,
        double? playheadSeconds,
        List<double> candidates)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(candidates);

        candidates.Clear();

        var moving = edge == CutsceneSnapEdge.End ? action : GetMovingSubtree(root, action);
        var items = layout.Items;
        for (int index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!item.IsPicked || CutsceneActionTree.Contains(moving, item.Action))
            {
                continue;
            }

            if (edge == CutsceneSnapEdge.End && FollowsTheNewEnd(root, action, item))
            {
                continue;
            }

            candidates.Add(item.StartSeconds);
            if (item.DurationSeconds > 0 && !HasNoMeasureYet(item))
            {
                candidates.Add(item.EndSeconds);
            }
        }

        if (playheadSeconds is { } playhead && double.IsFinite(playhead))
        {
            candidates.Add(playhead);
        }
    }

    private static bool IsBetter(double distance, double candidate, double threshold, bool found, double bestDistance, double bestCandidate)
    {
        if (!(distance <= threshold))
        {
            return false;
        }

        return !found || distance < bestDistance || (distance == bestDistance && candidate < bestCandidate);
    }

    // The part of the tree that a drag of the action moves: what the placement rule changes or wraps.
    private static CutsceneActionData GetMovingSubtree(CutsceneActionData root, CutsceneActionData action)
    {
        var rule = CutscenePlacement.Resolve(root, action);
        return rule.Kind switch
        {
            CutscenePlacementKind.ChangeAt => rule.At!,
            CutscenePlacementKind.WrapInAt => rule.Node!,
            _ => action,
        };
    }

    // A bar that a play measures and that has not been measured: its end is a guess, not a place to snap to.
    private static bool HasNoMeasureYet(CutsceneTimelineItem item)
        => item.Role == CutsceneTimelineItemRole.Action && !item.IsMeasured && CutsceneTimelineProjection.UsesMeasuredDuration(item.Action);

    private static bool FollowsTheNewEnd(CutsceneActionData root, CutsceneActionData action, CutsceneTimelineItem item)
    {
        if (item.Shape == CutsceneTimelineItemShape.OpenBar)
        {
            return true;
        }

        if (item.Shape == CutsceneTimelineItemShape.Range && CutsceneActionTree.Contains(item.Action, action))
        {
            return true;
        }

        return IsAfter(root, action, item.Action);
    }

    // True when the other action is placed after the action in a Sequence, a Repeat or an At that holds it, at any level
    // of the chain of its ancestors. A Parallel starts its children together, so its other children are not after it.
    private static bool IsAfter(CutsceneActionData root, CutsceneActionData action, CutsceneActionData other)
    {
        var node = action;
        while (CutsceneActionTree.TryFindParent(root, node, out var parent, out int index))
        {
            if (parent is SequenceCutsceneActionData or RepeatCutsceneActionData or AtCutsceneActionData)
            {
                var siblings = CutsceneActionCatalog.GetChildren(parent);
                for (int next = index + 1; next < siblings.Count; next++)
                {
                    if (CutsceneActionTree.Contains(siblings[next], other))
                    {
                        return true;
                    }
                }
            }

            node = parent;
        }

        return false;
    }
}
