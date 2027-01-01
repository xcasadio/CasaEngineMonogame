#nullable enable

using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The joints a <see cref="CutsceneActionPropertySemantic.Joint"/> property of a cutscene action can name in the preview
/// (ADR-0381 D3, D7, D9): the joints of the entity its <see cref="CutsceneActionProperty.EntityKey"/> names, resolved as the
/// runtime resolves it when the action starts.
/// </summary>
public static class CutsceneJointChoices
{
    /// <summary>
    /// Adds to <paramref name="joints"/> the joints <paramref name="property"/> of <paramref name="action"/> can name. Adds
    /// nothing when the property is not a joint, when its list of targets is not empty (a bone is never valid there), when
    /// the entity is missing, or when its mesh or pose is (<see cref="PreviewJointLookup.Collect"/>). A <c>$role</c> is the
    /// entity <paramref name="binding"/> binds, kept only when it is a top-level entity of <paramref name="world"/>, compared
    /// by reference, as the runtime keeps it; any other text is the first top-level entity of that exact name.
    /// </summary>
    public static void Collect(
        World? world,
        CutscenePreviewBinding binding,
        CutsceneActionData action,
        CutsceneActionProperty property,
        List<PreviewJoint> joints)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(joints);
        PreviewJointLookup.Collect(FindEntity(world, binding, action, property), null, joints);
    }

    /// <summary>
    /// Finds the joint <paramref name="property"/> of <paramref name="action"/> names in the preview, among the joints
    /// <see cref="Collect"/> offers: the mesh that holds it and its index (ADR-0381, the joints the selection cites). False when
    /// the property is empty, names no joint of that entity, or when <see cref="Collect"/> would offer nothing.
    /// </summary>
    public static bool TryFindCited(
        World? world,
        CutscenePreviewBinding binding,
        CutsceneActionData action,
        CutsceneActionProperty property,
        out SkinnedMeshComponent? mesh,
        out int index)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(property);
        Entity? entity = FindEntity(world, binding, action, property);
        return PreviewJointLookup.TryFind(entity, null, entity == null ? null : property.GetValue(action) as string, out mesh, out index);
    }

    private static Entity? FindEntity(World? world, CutscenePreviewBinding binding, CutsceneActionData action, CutsceneActionProperty property)
    {
        if (world == null || property.Semantic != CutsceneActionPropertySemantic.Joint || property.EntityKey == null)
        {
            return null;
        }

        IReadOnlyList<CutsceneActionProperty> properties = CutsceneActionPropertyEditor.GetProperties(action);
        if (property.TargetsKey != null
            && Find(properties, property.TargetsKey)?.GetValue(action) is IEnumerable<string> targets
            && targets.Any())
        {
            return null;
        }

        string? reference = Find(properties, property.EntityKey)?.GetValue(action) as string;
        return ResolveEntity(world, binding, reference);
    }

    internal static Entity? ResolveEntity(World world, CutscenePreviewBinding binding, string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        if (CutsceneRoles.IsRoleReference(reference))
        {
            return binding.Roles.TryGetValue(CutsceneRoles.GetRoleName(reference), out Entity? bound)
                && CutsceneActionCoroutineFactory.IsEntityInWorld(world, bound)
                ? bound
                : null;
        }

        return CutsceneActionCoroutineFactory.FindEntityByName(world, reference);
    }

    private static CutsceneActionProperty? Find(IReadOnlyList<CutsceneActionProperty> properties, string key)
    {
        for (int index = 0; index < properties.Count; index++)
        {
            if (string.Equals(properties[index].Key, key, StringComparison.Ordinal))
            {
                return properties[index];
            }
        }

        return null;
    }
}
