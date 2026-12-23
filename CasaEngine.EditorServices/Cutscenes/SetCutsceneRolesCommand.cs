using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Replaces the list of roles of a cutscene (ADR-0302), and, for a rename, the <c>$role</c> references of the actions that
/// target the renamed role, in their <c>entity</c>, <c>toward</c> and <c>follow</c> fields and in the <c>target</c> and <c>targets</c> of a camera shot. It is one history entry. Undoing puts back the old list and the old references, and it clears the
/// format error and the load loss of the list, which undoing restores: whoever rewrites the list has answered them.
/// </summary>
public sealed class SetCutsceneRolesCommand : IEditorCommand
{
    private readonly CutsceneEditSession _session;
    private readonly List<string> _oldRoles;
    private readonly List<string> _newRoles;
    private readonly List<ReferenceChange> _referenceChanges = [];
    private readonly string? _oldFormatError;
    private readonly CutsceneLoadLoss? _oldLoadLoss;

    /// <param name="newRoles">The whole list the asset holds afterwards.</param>
    /// <param name="renamedFrom">The role whose references are rewritten, or null when no role is renamed.</param>
    /// <param name="renamedTo">The role the references of <paramref name="renamedFrom"/> then target.</param>
    public SetCutsceneRolesCommand(CutsceneEditSession session, string description, IReadOnlyList<string> newRoles, string? renamedFrom = null, string? renamedTo = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(newRoles);

        _session = session;
        Description = description;
        _oldRoles = new List<string>(session.Asset.Roles);
        _newRoles = new List<string>(newRoles);
        _oldFormatError = session.Asset.RolesFormatError;
        _oldLoadLoss = session.FindLoadLoss(null, CutsceneLoadFidelity.RolesKey);

        if (renamedFrom != null)
        {
            ArgumentException.ThrowIfNullOrEmpty(renamedTo);
            var references = CutsceneRoleEditing.FindReferences(session.Asset, renamedFrom);
            string oldReference = CutsceneRoles.ToReference(renamedFrom);
            string newReference = CutsceneRoles.ToReference(renamedTo);
            for (int index = 0; index < references.Count; index++)
            {
                var action = references[index].Action;
                var property = CutsceneActionPropertyEditor.FindProperty(action, references[index].Key)!;
                object oldValue = property.GetValue(action)!;
                object newValue = property.Kind == CutsceneActionPropertyKind.StringList
                    ? ((IEnumerable<string>)oldValue).Select(entry => string.Equals(entry, oldReference, StringComparison.Ordinal) ? newReference : entry).ToList()
                    : newReference;
                _referenceChanges.Add(new ReferenceChange(action, property, oldValue, newValue));
            }
        }
    }

    public string Description { get; }

    public void Execute()
    {
        var roles = _session.Asset.Roles;
        roles.Clear();
        roles.AddRange(_newRoles);
        _session.Asset.RolesFormatError = null;
        if (_oldLoadLoss != null)
        {
            _session.RemoveLoadLoss(_oldLoadLoss);
        }

        for (int index = 0; index < _referenceChanges.Count; index++)
        {
            var change = _referenceChanges[index];
            change.Property.SetValue(change.Action, change.New);
        }
    }

    public void Undo()
    {
        var roles = _session.Asset.Roles;
        roles.Clear();
        roles.AddRange(_oldRoles);
        _session.Asset.RolesFormatError = _oldFormatError;
        if (_oldLoadLoss != null && _session.FindLoadLoss(null, CutsceneLoadFidelity.RolesKey) == null)
        {
            _session.AddLoadLoss(_oldLoadLoss);
        }

        for (int index = 0; index < _referenceChanges.Count; index++)
        {
            var change = _referenceChanges[index];
            change.Property.SetValue(change.Action, change.Old);
        }
    }

    private readonly record struct ReferenceChange(CutsceneActionData Action, CutsceneActionProperty Property, object Old, object New);
}
