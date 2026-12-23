using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>What <see cref="UIWorldAnchorReader.Read"/> found.</summary>
internal enum UIWorldAnchorState
{
    /// <summary>The point was read.</summary>
    Ready,

    /// <summary>The target cannot be read yet: it has not entered its world, or its drawn pose is not there. The anchor holds.</summary>
    NotReady,

    /// <summary>The target is gone for good: removed, out of its world since the anchor was bound, or on another skeleton.</summary>
    Lost,

    /// <summary>The entity has entered its world and has no bone of that name.</summary>
    BoneMissing,
}

/// <summary>
/// Reads the point a <see cref="UIWorldAnchor"/> designates (ADR-0399). One instance serves one element for the lifetime of its
/// screen and is bound again on each attachment, so binding and reading allocate nothing. Inside a render scope the entity and
/// the bone are read at the pose they are drawn with (ADR-0350).
/// </summary>
internal sealed class UIWorldAnchorReader
{
    private UIWorldAnchor _anchor;

    // The exits of the entity when the anchor was bound: one more means that it left, even if it came back since.
    private int _worldExitCount;

    // Null until the bone is found, which can wait for the entity to enter: its mesh is loaded then.
    private SkinnedMeshComponent _mesh;
    private SkeletonDefinition _skeleton;
    private int _joint;

    /// <summary>The anchor bound last. Its entity is null after <see cref="Release"/>.</summary>
    public UIWorldAnchor Anchor => _anchor;

    /// <summary>Binds <paramref name="anchor"/>. A bone is looked for now when the skeleton is loaded.</summary>
    /// <exception cref="InvalidOperationException">The skeleton is loaded and has no bone of that name, or the entity has
    /// entered its world without a skinned mesh. The former anchor is kept.</exception>
    public void Bind(in UIWorldAnchor anchor)
    {
        SkinnedMeshComponent mesh = null;
        SkeletonDefinition skeleton = null;
        int joint = -1;

        if (anchor.BoneName != null && FindBone(anchor.Entity, anchor.BoneName, out mesh, out skeleton, out joint) == UIWorldAnchorState.BoneMissing)
        {
            throw new InvalidOperationException(DescribeMissingBone(anchor));
        }

        _anchor = anchor;
        _worldExitCount = anchor.Entity?.WorldExitCount ?? 0;
        _mesh = mesh;
        _skeleton = skeleton;
        _joint = joint;
    }

    /// <summary>Lets go of the entity.</summary>
    public void Release()
    {
        _anchor = default;
        _mesh = null;
        _skeleton = null;
    }

    /// <summary>The point of the anchor now, in the world.</summary>
    public UIWorldAnchorState Read(out Vector3 point)
    {
        point = _anchor.Offset;
        var entity = _anchor.Entity;
        if (entity == null)
        {
            return UIWorldAnchorState.Ready;
        }

        if (entity.ToBeRemoved || entity.WorldExitCount != _worldExitCount)
        {
            return UIWorldAnchorState.Lost;
        }

        if (entity.WorldPhase != EntityWorldPhase.Entered || entity.RootComponent is not { } root)
        {
            return UIWorldAnchorState.NotReady;
        }

        if (_anchor.BoneName == null)
        {
            point += root.WorldMatrixWithScale.Translation;
            return UIWorldAnchorState.Ready;
        }

        if (_mesh == null)
        {
            var found = FindBone(entity, _anchor.BoneName, out _mesh, out _skeleton, out _joint);
            if (found != UIWorldAnchorState.Ready)
            {
                return found;
            }
        }

        if (!ReferenceEquals(_mesh.Owner, entity))
        {
            return UIWorldAnchorState.Lost;
        }

        var pose = _mesh.CurrentModelPose;
        if (pose != null && !ReferenceEquals(pose.Skeleton, _skeleton))
        {
            return UIWorldAnchorState.Lost;
        }

        if (!_mesh.TryGetDrawnJointPosition(_joint, out var bone))
        {
            return UIWorldAnchorState.NotReady;
        }

        point += bone;
        return UIWorldAnchorState.Ready;
    }

    /// <summary>Names the bone and the entity of <paramref name="anchor"/>, for an exception or a warning.</summary>
    public static string DescribeMissingBone(in UIWorldAnchor anchor)
        => $"bone '{anchor.BoneName}' was not found on entity '{anchor.Entity.Name}'.";

    // The mesh a cutscene would animate on the entity (ADR-0303), so the element follows the clip that is played.
    private static UIWorldAnchorState FindBone(Entity entity, string boneName, out SkinnedMeshComponent mesh, out SkeletonDefinition skeleton, out int joint)
    {
        joint = -1;
        mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        skeleton = mesh?.CurrentModelPose?.Skeleton;

        if (skeleton == null)
        {
            // Before the entity has entered, its mesh may still have to come: it is loaded on the way in.
            bool hasNoMesh = mesh == null && entity.WorldPhase == EntityWorldPhase.Entered;
            mesh = null;
            return hasNoMesh ? UIWorldAnchorState.BoneMissing : UIWorldAnchorState.NotReady;
        }

        if (skeleton.TryGetJointIndex(boneName, out joint))
        {
            return UIWorldAnchorState.Ready;
        }

        mesh = null;
        skeleton = null;
        return UIWorldAnchorState.BoneMissing;
    }
}
