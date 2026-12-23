using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>What a <see cref="BoneAttachmentComponent"/> follows at its last matrix read.</summary>
public enum BoneAttachmentStatus
{
    /// <summary>No matrix read yet.</summary>
    NotResolved,

    /// <summary>The bone, in the current pose of the mesh.</summary>
    FollowingBone,

    /// <summary>The mesh alone: it has no animated pose (no clip). A warning was written once.</summary>
    NoPose,

    /// <summary>The mesh alone: the bone is not in its skeleton. An error was written once for that skeleton.</summary>
    UnknownBone,

    /// <summary>Its parent alone: the parent is not a <see cref="SkinnedMeshComponent"/>.</summary>
    NotUnderSkinnedMesh,
}

/// <summary>
/// A scene component that follows a bone of its parent <see cref="SkinnedMeshComponent"/> in the current pose, like Godot's
/// <c>BoneAttachment3D</c> (ADR-0399): its world matrix is its local matrix, times the bone transform reduced to the followed
/// channels, times the world matrix of the mesh. What is under it follows it. The position of the bone is always followed;
/// rotation and scale when <see cref="FollowRotation"/> and <see cref="FollowScale"/> are true (the default), otherwise the
/// mesh's are kept. The matrices are computed when read and allocate nothing: a reader in an update that runs before the
/// update of the mesh reads the pose of the previous frame.
/// </summary>
[DisplayName("Bone Attachment")]
public class BoneAttachmentComponent : SceneComponent
{
    private string _boneName = string.Empty;
    private SkeletonDefinition _resolvedSkeleton;
    private int _jointIndex = -1;
    private bool _noPoseWarned;

    public BoneAttachmentComponent()
    {
    }

    public BoneAttachmentComponent(BoneAttachmentComponent other) : base(other)
    {
        _boneName = other._boneName;
        FollowRotation = other.FollowRotation;
        FollowScale = other.FollowScale;
    }

    /// <summary>The name of the followed bone in the skeleton of the parent mesh (ordinal).</summary>
    [SerializedProperty("bone_name")]
    public string BoneName
    {
        get => _boneName;
        set
        {
            _boneName = value ?? string.Empty;
            _resolvedSkeleton = null;
            _jointIndex = -1;
        }
    }

    /// <summary>True (default): the rotation of the bone is followed; false: the rotation of the mesh is kept.</summary>
    [SerializedProperty("follow_rotation")]
    public bool FollowRotation { get; set; } = true;

    /// <summary>True (default): the scale of the bone is followed; false: the scale of the mesh is kept.</summary>
    [SerializedProperty("follow_scale")]
    public bool FollowScale { get; set; } = true;

    /// <summary>What the attachment followed at its last matrix read.</summary>
    [Browsable(false)]
    public BoneAttachmentStatus Status { get; private set; }

    internal override bool DrawsContent => false;

    public override Matrix WorldMatrixWithScale
        => ComposeWorldMatrixWithScale(LocalTransform.LocalMatrixWithScale * GetBoneMatrix(withScale: true));

    public override Matrix WorldMatrixNoParentScale
        => ComposeWorldMatrixNoScale(LocalTransform.LocalMatrixWithScale * GetBoneMatrix(withScale: false));

    public override Matrix WorldMatrixNoScale
        => ComposeWorldMatrixNoScale(LocalTransform.LocalMatrixNoScale * GetBoneMatrix(withScale: false));

    /// <summary>The translation of <see cref="WorldMatrixWithScale"/>, so a sprite under the attachment is drawn at the bone.</summary>
    public override Vector3 Position => WorldMatrixWithScale.Translation;

    public override BoneAttachmentComponent Clone() => new(this);

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        if (Parent is not SkinnedMeshComponent)
        {
            throw new InvalidOperationException(
                $"Bone attachment '{Name}' of entity '{Owner?.Name}' must be a child of a skinned mesh component; its parent is {(Parent == null ? "none" : $"'{Parent.Name}' ({Parent.GetType().Name})")}.");
        }

        base.InitializeWithWorld(world);
    }

    /// <summary>
    /// The transform of the bone in the space of the mesh, in the current pose, reduced to the followed channels; the identity
    /// when the mesh has no pose, the bone is unknown, or the parent is not a skinned mesh.
    /// </summary>
    private Matrix GetBoneMatrix(bool withScale)
    {
        if (Parent is not SkinnedMeshComponent mesh)
        {
            Status = BoneAttachmentStatus.NotUnderSkinnedMesh;
            return Matrix.Identity;
        }

        var pose = mesh.CurrentModelPose;
        if (pose == null)
        {
            Status = BoneAttachmentStatus.NoPose;
            if (!_noPoseWarned)
            {
                _noPoseWarned = true;
                Logs.WriteWarning($"Bone attachment '{Name}' of entity '{Owner?.Name}': skinned mesh '{mesh.Name}' has no animated pose; the attachment follows the mesh without bone '{_boneName}'.");
            }

            return Matrix.Identity;
        }

        if (!ReferenceEquals(pose.Skeleton, _resolvedSkeleton))
        {
            _resolvedSkeleton = pose.Skeleton;
            if (!pose.Skeleton.TryGetJointIndex(_boneName, out _jointIndex))
            {
                _jointIndex = -1;
                Logs.WriteError($"Bone attachment '{Name}' of entity '{Owner?.Name}': bone '{_boneName}' is not in the skeleton of skinned mesh '{mesh.Name}'; the attachment follows the mesh.");
            }
        }

        if (_jointIndex < 0)
        {
            Status = BoneAttachmentStatus.UnknownBone;
            return Matrix.Identity;
        }

        Status = BoneAttachmentStatus.FollowingBone;
        var bone = pose.GetTransform(_jointIndex);
        bool keepScale = withScale && FollowScale;
        if (keepScale && FollowRotation)
        {
            return bone;
        }

        bone.Decompose(out var scale, out var rotation, out var translation);
        var result = FollowRotation ? Matrix.CreateFromQuaternion(rotation) : Matrix.Identity;
        if (keepScale)
        {
            result = Matrix.CreateScale(scale) * result;
        }

        result.Translation = translation;
        return result;
    }
}
