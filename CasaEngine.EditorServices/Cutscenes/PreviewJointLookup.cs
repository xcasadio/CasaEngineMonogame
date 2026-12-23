#nullable enable

using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// A joint an editor list offers for a <c>bone</c> field (ADR-0381 D5): its name, its index in the skeleton, and whether it is a
/// skeleton bone (<see cref="SkeletonJointDefinition.IsSkeletonBone"/>) or a point: a node without skin, such as an empty attach
/// node of the glTF, or a joint of the skin declared an attach point (ADR-0395).
/// </summary>
public readonly record struct PreviewJoint(string Name, int Index, bool IsSkinBone)
{
    /// <summary>The text of the list: the name of a bone, <c>name (point)</c> for a point. The value written is <see cref="Name"/>.</summary>
    public string Label => IsSkinBone ? Name : Name + " (point)";
}

/// <summary>
/// Finds the joints a <c>bone</c> of an entity can name, the ones the runtime would resolve (ADR-0381 D7): the skeleton of the
/// logical pose of the mesh a PlayClip action would animate (<see cref="PreviewClipLookup.FindSkinnedMesh"/>), in skeleton order.
/// Without a pose there is nothing, as the runtime fails without one.
/// </summary>
public static class PreviewJointLookup
{
    /// <summary>
    /// Adds the joints of <paramref name="entity"/>, or of its descendant at <paramref name="childPath"/> found as an effect
    /// anchor finds it (<c>EffectChildPath</c>), to <paramref name="joints"/>. Adds nothing when the entity, the child, the
    /// skinned mesh or its pose is missing. <paramref name="joints"/> is not cleared.
    /// </summary>
    public static void Collect(Entity? entity, string? childPath, List<PreviewJoint> joints)
    {
        ArgumentNullException.ThrowIfNull(joints);
        SkeletonPoseModel? pose = FindMesh(entity, childPath)?.CurrentModelPose;
        if (pose == null)
        {
            return;
        }

        IReadOnlyList<SkeletonJointDefinition> definitions = pose.Skeleton.Joints;
        for (int index = 0; index < definitions.Count; index++)
        {
            SkeletonJointDefinition joint = definitions[index];
            if (!string.IsNullOrEmpty(joint.Name))
            {
                joints.Add(new PreviewJoint(joint.Name, index, joint.IsSkeletonBone));
            }
        }
    }

    /// <summary>
    /// Finds the joint <paramref name="name"/> of <paramref name="entity"/>, or of its descendant at <paramref name="childPath"/>,
    /// in the skeleton <see cref="Collect"/> lists: the mesh that holds it and its index. False when the name is empty or not in
    /// that skeleton, or when the entity, the child, the mesh or its pose is missing.
    /// </summary>
    public static bool TryFind(Entity? entity, string? childPath, string? name, out SkinnedMeshComponent? mesh, out int index)
    {
        index = -1;
        mesh = string.IsNullOrEmpty(name) ? null : FindMesh(entity, childPath);
        if (mesh?.CurrentModelPose is { } pose && pose.Skeleton.TryGetJointIndex(name!, out index))
        {
            return true;
        }

        mesh = null;
        index = -1;
        return false;
    }

    private static SkinnedMeshComponent? FindMesh(Entity? entity, string? childPath)
    {
        if (entity == null)
        {
            return null;
        }

        if (childPath != null && !EffectChildPath.TryResolve(entity, entity.Name, childPath, out entity, out _))
        {
            return null;
        }

        return PreviewClipLookup.FindSkinnedMesh(entity);
    }
}
