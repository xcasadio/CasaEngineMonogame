using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>Finds the action that moves an entity at a time of the timeline (ADR-0638).</summary>
public static class CutsceneMovementSearch
{
    /// <summary>
    /// The movement of the entity at <paramref name="seconds"/>, else the last one that ended before, else the first one that
    /// starts after; null when no action moves it. <paramref name="isEntity"/> tells whether the entity text of an action, a
    /// name or a role reference, names the entity.
    /// </summary>
    public static CutsceneActionData? Find(CutsceneTimelineLayout layout, double seconds, Func<string, bool> isEntity)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(isEntity);

        CutsceneTimelineItem? current = null;
        CutsceneTimelineItem? before = null;
        CutsceneTimelineItem? after = null;
        var items = layout.Items;
        for (int index = 0; index < items.Count; index++)
        {
            CutsceneTimelineItem item = items[index];
            if (!item.IsPrimary || GetMovedEntity(item.Action) is not { } entity || !isEntity(entity))
            {
                continue;
            }

            if (item.StartSeconds > seconds)
            {
                if (after == null || item.StartSeconds < after.StartSeconds)
                {
                    after = item;
                }
            }
            else if (seconds <= item.EndSeconds)
            {
                if (current == null || item.StartSeconds >= current.StartSeconds)
                {
                    current = item;
                }
            }
            else if (before == null || item.EndSeconds >= before.EndSeconds)
            {
                before = item;
            }
        }

        return (current ?? before ?? after)?.Action;
    }

    // The entity an action moves, or null for an action that moves none. An AnimateTransform moves with a position track.
    private static string? GetMovedEntity(CutsceneActionData action) => action switch
    {
        MoveToCutsceneActionData move => move.EntityName,
        MoveByCutsceneActionData move => move.EntityName,
        MoveRelativeCutsceneActionData move => move.EntityName,
        MoveSpriteCutsceneActionData move => move.EntityName,
        FollowPathCutsceneActionData path => path.EntityName,
        AnimateTransformCutsceneActionData animate when animate.FindTrack(VisualEffectProperty.Position) != null => animate.EntityName,
        _ => null,
    };
}
