using System;
using System.Collections.Generic;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// ADR-0657: warns about a <c>SetParticleParameter</c> that nothing waits for and that is still changing when the play ends, so
/// that its value jumps there. It does not warn when the end cannot be known before playing: an endless Repeat, a random
/// draw, or an action of unknown length that is not over when the change starts.
/// </summary>
internal static class CutsceneParticleOverrunCheck
{
    private const double Tolerance = 1e-4;

    public static void Check(CutsceneActionData root, CutsceneValidationResult result)
    {
        if (!Contains(root) || CutsceneRandomDraws.ContainsRandom(root) || HasEndlessRepeat(root))
        {
            return;
        }

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(root);
        var items = new Dictionary<CutsceneActionData, CutsceneTimelineItem>(ReferenceEqualityComparer.Instance);
        var unknown = new HashSet<CutsceneActionData>(ReferenceEqualityComparer.Instance);
        foreach (CutsceneTimelineItem item in layout.Items)
        {
            items.TryAdd(item.Action, item);
            if (item.IsEstimated)
            {
                unknown.Add(item.Action);
            }
        }

        var changes = new List<ParticleChange>();
        Collect(root, "root_action", new List<(CutsceneActionData, int)>(), 0, layout, items, unknown, changes);

        for (int index = 0; index < changes.Count; index++)
        {
            ParticleChange change = changes[index];
            SetParticleParameterCutsceneActionData particle = change.Action;
            if (!particle.Wait && particle.Duration > 0f && !change.EndIsUnknown
                && change.LastStart + particle.Duration > layout.FlowSeconds + Tolerance
                && !IsTakenOver(changes, index, layout.FlowSeconds))
            {
                result.AddWarning(change.Path, $"SetParticleParameter: the change of '{particle.Parameter}' on '{particle.EntityName}' is not waited for and lasts past the end of the cutscene: the value jumps to its final value there.");
            }
        }
    }

    // LastStart: when its last run starts, in the Repeats that hold it. EndIsUnknown: an action of unknown length may
    // still end the cutscene later than drawn.
    private sealed record ParticleChange(SetParticleParameterCutsceneActionData Action, string Path, double LastStart, bool EndIsUnknown);

    // ancestors: the containers that hold the action, each with the place of the child that leads to it.
    private static void Collect(CutsceneActionData action, string path, List<(CutsceneActionData Container, int Child)> ancestors,
        double laterLaps, CutsceneTimelineLayout layout, Dictionary<CutsceneActionData, CutsceneTimelineItem> items,
        HashSet<CutsceneActionData> unknown, List<ParticleChange> changes)
    {
        if (action is SetParticleParameterCutsceneActionData particle)
        {
            if (items.TryGetValue(particle, out CutsceneTimelineItem? own))
            {
                changes.Add(new ParticleChange(particle, path, own.StartSeconds + laterLaps, !AllBefore(unknown, ancestors)));
            }

            return;
        }

        if (action is RepeatCutsceneActionData { Count: > 1 } repeat)
        {
            foreach (CutsceneTimelineItem item in layout.Items)
            {
                if (item.Role == CutsceneTimelineItemRole.RepeatLap && ReferenceEquals(item.Action, repeat))
                {
                    laterLaps += item.DurationSeconds * (repeat.Count.Value - 1);
                    break;
                }
            }
        }

        var children = CutsceneActionCatalog.GetChildren(action);
        for (int index = 0; index < children.Count; index++)
        {
            ancestors.Add((action, index));
            Collect(children[index], $"{path}.actions[{index}]", ancestors, laterLaps, layout, items, unknown, changes);
            ancestors.RemoveAt(ancestors.Count - 1);
        }
    }

    // True when every action of unknown length is over before the change starts: it stands earlier in a list that holds
    // both. One that runs beside the change, or after it, leaves the end of the cutscene unknown.
    private static bool AllBefore(HashSet<CutsceneActionData> unknown, List<(CutsceneActionData Container, int Child)> ancestors)
    {
        int before = 0;
        foreach ((CutsceneActionData container, int child) in ancestors)
        {
            if (container is ParallelCutsceneActionData)
            {
                continue;
            }

            var children = CutsceneActionCatalog.GetChildren(container);
            for (int index = 0; index < child; index++)
            {
                before += CountOf(children[index], unknown);
            }
        }

        return before == unknown.Count;
    }

    private static int CountOf(CutsceneActionData action, HashSet<CutsceneActionData> unknown)
    {
        int count = unknown.Contains(action) ? 1 : 0;
        foreach (CutsceneActionData child in CutsceneActionCatalog.GetChildren(action))
        {
            count += CountOf(child, unknown);
        }

        return count;
    }

    // A later action on the same parameter of the same entity takes the value over, so the first change never jumps.
    private static bool IsTakenOver(List<ParticleChange> changes, int index, double end)
    {
        ParticleChange change = changes[index];
        for (int other = 0; other < changes.Count; other++)
        {
            ParticleChange next = changes[other];
            if (other != index
                && string.Equals(next.Action.EntityName, change.Action.EntityName, StringComparison.Ordinal)
                && string.Equals(next.Action.Parameter, change.Action.Parameter, StringComparison.Ordinal)
                && next.LastStart <= end + Tolerance
                && (next.LastStart > change.LastStart + Tolerance
                    || (other > index && next.LastStart > change.LastStart - Tolerance)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(CutsceneActionData action)
    {
        if (action is SetParticleParameterCutsceneActionData { Wait: false })
        {
            return true;
        }

        foreach (CutsceneActionData child in CutsceneActionCatalog.GetChildren(action))
        {
            if (Contains(child))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasEndlessRepeat(CutsceneActionData action)
    {
        if (action is RepeatCutsceneActionData { Count: 0 })
        {
            return true;
        }

        foreach (CutsceneActionData child in CutsceneActionCatalog.GetChildren(action))
        {
            if (HasEndlessRepeat(child))
            {
                return true;
            }
        }

        return false;
    }
}
