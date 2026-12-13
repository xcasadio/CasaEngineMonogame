using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Changing the entity an action targets from the timeline (ADR-0314, P6): an action whose <c>entity</c> field means an entity,
/// dropped on a role row or a named entity row, gets <c>$role</c> or the entity name, and its time placed by the same drop, as one
/// history entry. Nothing else changes (<c>toward</c> included).
/// </summary>
public static class CutsceneRetarget
{
    private const string EntityKey = "entity";

    /// <summary>The <c>entity</c> field of an action when it means an entity, or null when the action has none.</summary>
    public static CutsceneActionProperty? FindEntityProperty(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var property = CutsceneActionPropertyEditor.FindProperty(action, EntityKey);
        return property is { Semantic: CutsceneActionPropertySemantic.Entity } ? property : null;
    }

    /// <summary>
    /// The reason <paramref name="action"/> cannot target <paramref name="entity"/>, or null when it can: an action that is not in
    /// the cutscene, an action without an <c>entity</c> field, an empty entity.
    /// </summary>
    public static string? GetRefusal(CutsceneEditSession session, CutsceneActionData action, string entity)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);

        var root = session.Asset.RootAction;
        if (root == null || !CutsceneActionTree.Contains(root, action))
        {
            return "The action is not in the cutscene.";
        }

        if (FindEntityProperty(action) == null)
        {
            return $"A {action.Type} has no entity: it cannot change row.";
        }

        if (string.IsNullOrWhiteSpace(entity))
        {
            return "The row has no entity to give to the action.";
        }

        return null;
    }

    /// <summary>
    /// Creates the command that sets the <c>entity</c> of <paramref name="action"/> and, when <paramref name="seconds"/> is given and
    /// differs from the current placement, places it in time (<see cref="CutscenePlacement.TryCreatePlace"/>), as one history entry.
    /// Returns null, with the reason, when it is refused: <see cref="GetRefusal"/>, a placement refused for another reason than an
    /// unchanged time, or nothing to change (same entity, same time).
    /// </summary>
    /// <param name="seconds">The new <c>seconds</c> of the At, already converted from the drop (<see cref="CutscenePlacement.ConvertDrop"/>), or null to keep the time.</param>
    public static IEditorCommand? TryCreate(CutsceneEditSession session, CutsceneActionData action, string entity, double? seconds, out string error)
    {
        error = GetRefusal(session, action, entity) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        var commands = new List<IEditorCommand>(2);
        var property = FindEntityProperty(action)!;
        bool sameEntity = string.Equals(property.GetValue(action) as string, entity, StringComparison.Ordinal);
        if (!sameEntity)
        {
            commands.Add(new SetCutsceneActionPropertyCommand(session, action, property, entity));
        }

        if (seconds is { } placeSeconds)
        {
            string? placeRefusal = CutscenePlacement.GetPlaceRefusal(session, action, placeSeconds);
            if (placeRefusal == null)
            {
                commands.Add(CutscenePlacement.TryCreatePlace(session, action, placeSeconds, out error)!);
            }
            else if (!IsUnchangedTime(session, action, placeSeconds))
            {
                error = placeRefusal;
                return null;
            }
        }

        if (commands.Count == 0)
        {
            error = $"The {action.Type} already targets '{entity}' at this time.";
            return null;
        }

        return new EditorCompositeCommand($"Retarget {action.Type} to {entity}", commands);
    }

    // The placement refuses a time that is already the one of the At: here it only means that the drop kept the time.
    private static bool IsUnchangedTime(CutsceneEditSession session, CutsceneActionData action, double seconds)
    {
        var rule = CutscenePlacement.Resolve(session.Asset.RootAction!, action);
        return rule.Kind == CutscenePlacementKind.ChangeAt && (float)seconds == rule.At!.Seconds;
    }
}
