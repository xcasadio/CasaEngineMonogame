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
        Visit(root, "root_action", 0, layout, result);
    }

    private static void Visit(CutsceneActionData action, string path, double laterLaps, CutsceneTimelineLayout layout,
        CutsceneValidationResult result)
    {
        if (action is SetParticleParameterCutsceneActionData particle)
        {
            if (!particle.Wait && particle.Duration > 0f && Overruns(particle, laterLaps, layout))
            {
                result.AddWarning(path, $"SetParticleParameter: the change of '{particle.Parameter}' on '{particle.EntityName}' is not waited for and lasts past the end of the cutscene: the value jumps to its final value there.");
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
            Visit(children[index], $"{path}.actions[{index}]", laterLaps, layout, result);
        }
    }

    // laterLaps: how much later than drawn the last run of the action starts, in the Repeats that hold it.
    private static bool Overruns(SetParticleParameterCutsceneActionData particle, double laterLaps, CutsceneTimelineLayout layout)
    {
        CutsceneTimelineItem? own = null;
        foreach (CutsceneTimelineItem item in layout.Items)
        {
            if (ReferenceEquals(item.Action, particle))
            {
                own = item;
                break;
            }
        }

        if (own == null || own.StartSeconds + laterLaps + particle.Duration <= layout.FlowSeconds + Tolerance)
        {
            return false;
        }

        foreach (CutsceneTimelineItem item in layout.Items)
        {
            if (item.IsEstimated && item.StartSeconds + item.DurationSeconds > own.StartSeconds + Tolerance)
            {
                return false;
            }
        }

        return true;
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
