using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The edits of the role list of a cutscene (ADR-0302): add, rename and remove, each as one undoable command, and the
/// <c>$role</c> values the entity choice offers. A name is trimmed, then must be a valid role name that no other role of the
/// cutscene has. A rename rewrites the <c>$</c> references of the actions, in <c>entity</c>, <c>toward</c>, <c>follow</c> and <c>relative_to</c>, and in the
/// <c>target</c> and <c>targets</c> of the eye and the focus of a camera shot. A
/// role cannot be removed while an action targets it by any of these fields.
/// </summary>
public static class CutsceneRoleEditing
{
    /// <summary>The key of the property that holds an entity name or a <c>$role</c> reference.</summary>
    internal const string EntityKey = "entity";

    /// <summary>The key of the second property that holds an entity name or a <c>$role</c> reference (FaceEntity, MoveRelative).</summary>
    internal const string TowardKey = "toward";

    /// <summary>The key of the third property that holds an entity name or a <c>$role</c> reference (PlayCameraTrack, ADR-0347).</summary>
    internal const string FollowKey = "follow";

    /// <summary>The key of the reference entity of a transform track, an entity name or a <c>$role</c> reference (PlayTransformTrack, ADR-0424).</summary>
    internal const string RelativeToKey = "relative_to";

    /// <summary>
    /// The values to offer where an action picks an entity: a <c>$role</c> for each declared role that is a valid name
    /// (once), then the entity names. The result is a new list.
    /// </summary>
    public static List<string> GetEntityChoices(CutsceneAsset asset, IEnumerable<string> entityNames)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(entityNames);

        var choices = new List<string>();
        for (int index = 0; index < asset.Roles.Count; index++)
        {
            string reference = CutsceneRoles.IsValidName(asset.Roles[index]) ? CutsceneRoles.ToReference(asset.Roles[index]) : string.Empty;
            if (reference.Length > 0 && !choices.Contains(reference))
            {
                choices.Add(reference);
            }
        }

        choices.AddRange(entityNames);
        return choices;
    }

    /// <summary>
    /// The actions of the cutscene whose <c>entity</c>, <c>toward</c>, <c>follow</c> or <c>relative_to</c> is <c>$roleName</c>, in the order of the tree. An
    /// action that targets the role by several fields is listed once.
    /// </summary>
    public static IReadOnlyList<CutsceneActionData> FindUsers(CutsceneAsset asset, string roleName)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(roleName);

        var users = new List<CutsceneActionData>();
        if (asset.RootAction != null)
        {
            Collect(asset.RootAction, CutsceneRoles.ToReference(roleName), users, null);
        }

        return users;
    }

    /// <summary>The fields of the actions that hold <c>$roleName</c>: each action with the key of the field, in the order of the tree.</summary>
    internal static IReadOnlyList<(CutsceneActionData Action, string Key)> FindReferences(CutsceneAsset asset, string roleName)
    {
        var references = new List<(CutsceneActionData Action, string Key)>();
        if (asset.RootAction != null)
        {
            Collect(asset.RootAction, CutsceneRoles.ToReference(roleName), null, references);
        }

        return references;
    }

    /// <summary>The reason a role cannot be added, or null when it can.</summary>
    public static string? GetAddRefusal(CutsceneEditSession session, string roleName)
    {
        ArgumentNullException.ThrowIfNull(session);
        return GetNameRefusal(session, roleName?.Trim() ?? string.Empty, -1);
    }

    /// <summary>The reason a role cannot be renamed, or null when it can.</summary>
    public static string? GetRenameRefusal(CutsceneEditSession session, int index, string newName)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!IsDeclared(session, index))
        {
            return "The role is not in the cutscene.";
        }

        string name = newName?.Trim() ?? string.Empty;
        return string.Equals(session.Asset.Roles[index], name, StringComparison.Ordinal)
            ? "The role already has this name."
            : GetNameRefusal(session, name, index);
    }

    /// <summary>The reason a role cannot be removed (an action still targets it), or null when it can.</summary>
    public static string? GetRemoveRefusal(CutsceneEditSession session, int index)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!IsDeclared(session, index))
        {
            return "The role is not in the cutscene.";
        }

        string role = session.Asset.Roles[index];
        if (IsDeclaredElsewhere(session, role, index))
        {
            return null;
        }

        var users = FindUsers(session.Asset, role);
        if (users.Count == 0)
        {
            return null;
        }

        string where = CutsceneActionTree.GetPath(session.Asset.RootAction!, users[0]) ?? users[0].Type;
        return $"Role '{role}' is used by {users.Count} action(s), the first at {where}: target another entity first.";
    }

    /// <summary>The command that adds a role at the end of the list, or null with the reason.</summary>
    public static IEditorCommand? TryCreateAdd(CutsceneEditSession session, string roleName, out string error)
    {
        error = GetAddRefusal(session, roleName) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        string name = roleName.Trim();
        var roles = new List<string>(session.Asset.Roles) { name };
        return new SetCutsceneRolesCommand(session, $"Add role {name}", roles);
    }

    /// <summary>The command that renames a role and rewrites the references of the actions, or null with the reason.</summary>
    public static IEditorCommand? TryCreateRename(CutsceneEditSession session, int index, string newName, out string error)
    {
        error = GetRenameRefusal(session, index, newName) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        string oldName = session.Asset.Roles[index];
        string name = newName.Trim();
        var roles = new List<string>(session.Asset.Roles) { [index] = name };
        string description = $"Rename role {oldName} to {name}";
        string? renamedFrom = IsDeclaredElsewhere(session, oldName, index) ? null : oldName;
        return new SetCutsceneRolesCommand(session, description, roles, renamedFrom, name);
    }

    /// <summary>The command that removes a role, or null with the reason.</summary>
    public static IEditorCommand? TryCreateRemove(CutsceneEditSession session, int index, out string error)
    {
        error = GetRemoveRefusal(session, index) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        string role = session.Asset.Roles[index];
        var roles = new List<string>(session.Asset.Roles);
        roles.RemoveAt(index);
        return new SetCutsceneRolesCommand(session, $"Remove role {role}", roles);
    }

    private static string? GetNameRefusal(CutsceneEditSession session, string name, int ownIndex)
    {
        if (name.Length == 0)
        {
            return "A role name must not be empty.";
        }

        if (!CutsceneRoles.IsValidName(name))
        {
            return $"Role name '{name}' is not an identifier: use ASCII letters, digits, '-' and '_'.";
        }

        return IsDeclaredElsewhere(session, name, ownIndex) ? $"Role '{name}' is already declared." : null;
    }

    private static bool IsDeclared(CutsceneEditSession session, int index) => index >= 0 && index < session.Asset.Roles.Count;

    private static bool IsDeclaredElsewhere(CutsceneEditSession session, string name, int ownIndex)
    {
        var roles = session.Asset.Roles;
        for (int index = 0; index < roles.Count; index++)
        {
            if (index != ownIndex && string.Equals(roles[index], name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void Collect(CutsceneActionData action, string reference, List<CutsceneActionData>? users, List<(CutsceneActionData Action, string Key)>? references)
    {
        bool byEntity = string.Equals(CutsceneRoles.GetEntityReference(action), reference, StringComparison.Ordinal);
        bool byToward = string.Equals(CutsceneRoles.GetTowardReference(action), reference, StringComparison.Ordinal);
        bool byFollow = string.Equals(CutsceneRoles.GetFollowReference(action), reference, StringComparison.Ordinal);
        bool byRelativeTo = string.Equals(CutsceneRoles.GetRelativeToReference(action), reference, StringComparison.Ordinal);
        bool counted = byEntity || byToward || byFollow || byRelativeTo;
        if (counted)
        {
            users?.Add(action);
        }

        if (byEntity)
        {
            references?.Add((action, EntityKey));
        }

        if (byToward)
        {
            references?.Add((action, TowardKey));
        }

        if (byFollow)
        {
            references?.Add((action, FollowKey));
        }

        if (byRelativeTo)
        {
            references?.Add((action, RelativeToKey));
        }

        if (action is CameraShotCutsceneActionData cameraShot)
        {
            CollectCameraShotPoint(cameraShot, cameraShot.Eye, "eye", reference, users, references, ref counted);
            CollectCameraShotPoint(cameraShot, cameraShot.Focus, "focus", reference, users, references, ref counted);
        }

        var children = CutsceneLoadFidelity.GetChildren(action);
        for (int index = 0; children != null && index < children.Count; index++)
        {
            Collect(children[index], reference, users, references);
        }
    }

    /// <summary>
    /// The <c>target</c> and <c>targets</c> fields of a point of a camera shot that hold the role (ADR-0355). The action is listed
    /// once as a user, however many fields hold the role.
    /// </summary>
    private static void CollectCameraShotPoint(
        CameraShotCutsceneActionData action,
        CameraShotPointData? point,
        string name,
        string reference,
        List<CutsceneActionData>? users,
        List<(CutsceneActionData Action, string Key)>? references,
        ref bool counted)
    {
        if (point == null)
        {
            return;
        }

        bool byTarget = string.Equals(point.Target, reference, StringComparison.Ordinal);
        bool byTargets = point.Targets.Contains(reference);
        if ((byTarget || byTargets) && !counted)
        {
            users?.Add(action);
            counted = true;
        }

        if (byTarget)
        {
            references?.Add((action, $"{name}.target"));
        }

        if (byTargets)
        {
            references?.Add((action, $"{name}.targets"));
        }
    }
}
