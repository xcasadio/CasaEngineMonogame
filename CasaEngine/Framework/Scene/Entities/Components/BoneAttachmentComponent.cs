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
/// <c>BoneAttachment3D</c> (ADR-0426): its world matrix is its local matrix, times the bone transform reduced to the followed
/// channels, times the world matrix of the mesh. What is under it follows it. The position of the bone is always followed;
/// rotation and scale when <see cref="FollowRotation"/> and <see cref="FollowScale"/> are true (the default), otherwise the
/// mesh's are kept. With <see cref="AbsoluteRotation"/> or <see cref="AbsoluteScale"/> (ADR-0402), like Unreal's
/// <c>bAbsoluteRotation</c> and <c>bAbsoluteScale</c>, the rotation or the scale of the attachment is its local one taken in
/// world space, while its position stays the one of the bone. Inside the render scope of the clock of the mesh's entity the
/// bone is the one of the drawn pose, outside it the one of the logic pose (ADR-0413). The matrices are computed when read and
/// allocate nothing: a
/// reader in an update that runs before the update of the mesh reads the pose of the previous frame.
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
        AbsoluteRotation = other.AbsoluteRotation;
        AbsoluteScale = other.AbsoluteScale;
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

    /// <summary>
    /// False (default): the world rotation of the attachment comes from the chain (bone, mesh, parents). True (ADR-0402): it
    /// is <see cref="SceneComponent.LocalOrientation"/> taken in world space; neither the bone, the mesh nor any parent
    /// turns it. The position is not changed, and <see cref="FollowRotation"/> keeps setting the frame of the local offset.
    /// </summary>
    [SerializedProperty("absolute_rotation")]
    public bool AbsoluteRotation { get; set; }

    /// <summary>
    /// False (default): the world scale of the attachment comes from the chain (bone, mesh, parents). True (ADR-0402): it is
    /// <see cref="SceneComponent.LocalScale"/> taken in world space; neither the bone, the mesh nor any parent scales it.
    /// The position is not changed, and <see cref="FollowScale"/> keeps setting the frame of the local offset.
    /// </summary>
    [SerializedProperty("absolute_scale")]
    public bool AbsoluteScale { get; set; }

    /// <summary>What the attachment followed at its last matrix read.</summary>
    [Browsable(false)]
    public BoneAttachmentStatus Status { get; private set; }

    internal override bool DrawsContent => false;

    public override Matrix WorldMatrixWithScale
    {
        get
        {
            var chain = ChainWithScale();
            if (!AbsoluteRotation && !AbsoluteScale)
            {
                return chain;
            }

            Vector3 scale;
            if (AbsoluteScale)
            {
                scale = LocalScale;
            }
            else
            {
                chain.Decompose(out scale, out _, out _);
            }

            return Compose(scale, WorldRotation(), chain.Translation);
        }
    }

    public override Matrix WorldMatrixNoParentScale
    {
        get
        {
            if (!AbsoluteRotation && !AbsoluteScale)
            {
                return ComposeWorldMatrixNoScale(LocalTransform.LocalMatrixWithScale * GetBoneMatrix(withScale: false));
            }

            return Compose(LocalScale, WorldRotation(), ChainWithScale().Translation);
        }
    }

    public override Matrix WorldMatrixNoScale
    {
        get
        {
            if (!AbsoluteRotation && !AbsoluteScale)
            {
                return ChainNoScale();
            }

            return Compose(Vector3.One, WorldRotation(), ChainWithScale().Translation);
        }
    }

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

    /// <summary>The rotation the followed bone gives the attachment in the space of the mesh.</summary>
    internal Matrix FollowedBoneRotation
    {
        get
        {
            var bone = GetBoneMatrix(withScale: false);
            bone.Translation = Vector3.Zero;
            return bone;
        }
    }

    // A world rule keeps the place of the chain (ADR-0402), so a position is written through the same frame with it.
    private protected override Matrix ParentFrameWithScale
        => GetBoneMatrix(withScale: true) * SpatialParent.WorldMatrixWithScale;

    /// <summary>The world matrix without the world rule: local, times the reduced bone, times the mesh and the parent space.</summary>
    private Matrix ChainWithScale()
        => ComposeWorldMatrixWithScale(LocalTransform.LocalMatrixWithScale * GetBoneMatrix(withScale: true));

    /// <summary>The same chain with the matrices without scale of the local transform, the bone and the parents.</summary>
    private Matrix ChainNoScale()
        => ComposeWorldMatrixNoScale(LocalTransform.LocalMatrixNoScale * GetBoneMatrix(withScale: false));

    /// <summary>
    /// The world rotation under the world rule (ADR-0402): the local one in world space, or the rotation of the chain without
    /// scale, a pure rotation whose decomposition is exact.
    /// </summary>
    private Quaternion WorldRotation()
    {
        if (AbsoluteRotation)
        {
            return LocalOrientation;
        }

        ChainNoScale().Decompose(out _, out var rotation, out _);
        return rotation;
    }

    private static Matrix Compose(Vector3 scale, Quaternion rotation, Vector3 translation)
    {
        var result = Matrix.CreateScale(scale) * Matrix.CreateFromQuaternion(rotation);
        result.Translation = translation;
        return result;
    }

    /// <summary>
    /// The transform of the bone in the space of the mesh, in the current pose, reduced to the followed channels; the identity
    /// when the mesh has no pose, the bone is unknown, or the parent is not a skinned mesh.
    /// </summary>
    internal Matrix GetBoneMatrix(bool withScale)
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

        // Inside the render scope of the mesh's clock, the bone of the drawn pose, the one its palette is skinned from
        // (ADR-0413); outside it, or when no drawn joint can be read, the bone of the logic pose.
        Matrix bone;
        if (mesh.Owner?.RootComponent?.RenderInterpolationClock?.IsRenderScopeOpen != true
            || !mesh.TryGetDrawnJoint(_jointIndex, out bone))
        {
            bone = pose.GetTransform(_jointIndex);
        }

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
