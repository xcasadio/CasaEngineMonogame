using System.ComponentModel;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Put on the entity of a camera: names the point the camera aims at for the camera occluders (ADR-0394 D4). The point is
/// the origin of <see cref="Bone"/> in the pose of the entity's mesh, or the world position of the entity's root, plus
/// <see cref="Offset"/> in world axes. It comes before the kept target of the camera; an entity or a bone that cannot be
/// found gives one warning and no point. It does not move or turn the camera.
/// <para/>
/// The root is read as drawn; a bone is read in the pose of the last update (the logic pose), placed by the drawn transform
/// of its mesh, as a cutscene sound on a bone is (ADR-0317).
/// </summary>
[DisplayName("Camera Occlusion Target")]
public class CameraOcclusionTargetComponent : EntityComponent
{
    private const string CategoryName = "Camera Occlusion";

    private Vector3 _offset;
    private bool _offsetReported;
    private string _pendingWarning;

    // The entity found under TargetEntityName, and the failure last reported (one warning per failure, until it changes).
    private Entity _entity;
    private TargetFailure _reportedFailure;
    private string _reportedName;
    private string _reportedBone;

    private enum TargetFailure
    {
        None,
        EntityMissing,
        NoRoot,
        NoSkinnedMesh,
        NoPose,
        NoBone,
    }

    public CameraOcclusionTargetComponent()
    {
    }

    public CameraOcclusionTargetComponent(CameraOcclusionTargetComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override CameraOcclusionTargetComponent Clone() => new(this);

    /// <summary>Name of the entity of the world the camera aims at; blank means no point.</summary>
    [SerializedProperty("target_entity_name"), Category(CategoryName), DisplayName("Target Entity"), DefaultValue("")]
    [Description("Name of the entity the camera aims at, for the camera occluders.")]
    public string TargetEntityName { get; set; } = string.Empty;

    /// <summary>Optional bone of the target's mesh; blank means the root of the entity.</summary>
    [SerializedProperty("bone"), Category(CategoryName), DisplayName("Bone"), DefaultValue("")]
    [Description("Optional bone of the target's mesh. Blank: the world position of the target's root.")]
    public string Bone { get; set; } = string.Empty;

    /// <summary>Added to the point, in world axes (to aim at the chest rather than at the feet, for example).</summary>
    [SerializedProperty("offset"), Category(CategoryName), DisplayName("Offset")]
    [Description("World units added to the point, in world axes.")]
    public Vector3 Offset
    {
        get => _offset;
        set
        {
            if (float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z))
            {
                _offset = value;
                return;
            }

            _offset = Vector3.Zero;
            ReportInvalidOffset(value);
        }
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        if (_pendingWarning != null && Owner != null)
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {_pendingWarning}");
            _pendingWarning = null;
        }
    }

    /// <summary>
    /// The point named by this component in <paramref name="world"/> (ADR-0394 D4): false with a blank name, or with one
    /// warning when the entity, its root, its skinned mesh, its pose or the bone cannot be found. Allocates nothing once
    /// the failure, if any, is reported.
    /// </summary>
    internal bool TryGetAimedPoint(CasaEngine.Framework.Scene.World.World world, out Vector3 point)
    {
        point = default;
        string name = TargetEntityName;
        if (world == null || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        Entity entity = ResolveEntity(world, name);
        if (entity == null)
        {
            return Fail(TargetFailure.EntityMissing);
        }

        string bone = Bone;
        if (string.IsNullOrWhiteSpace(bone))
        {
            SceneComponent root = entity.RootComponent;
            if (root == null)
            {
                return Fail(TargetFailure.NoRoot);
            }

            point = root.WorldMatrixWithScale.Translation + Offset;
            return Succeed();
        }

        // The mesh a cutscene reads a bone from (ADR-0317 P2): the root when it is skinned, else the first skinned mesh.
        SkinnedMeshComponent mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            return Fail(TargetFailure.NoSkinnedMesh);
        }

        SkeletonPoseModel pose = mesh.CurrentModelPose;
        if (pose == null)
        {
            return Fail(TargetFailure.NoPose);
        }

        if (!pose.Skeleton.TryGetJointIndex(bone, out int joint))
        {
            return Fail(TargetFailure.NoBone);
        }

        point = Vector3.Transform(pose.GetTransform(joint).Translation, mesh.WorldMatrixWithScale) + Offset;
        return Succeed();
    }

    private Entity ResolveEntity(CasaEngine.Framework.Scene.World.World world, string name)
    {
        Entity cached = _entity;
        if (cached != null && !cached.ToBeRemoved && ReferenceEquals(cached.World, world) && string.Equals(cached.Name, name, StringComparison.Ordinal))
        {
            return cached;
        }

        _entity = null;
        IList<Entity> entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            Entity entity = entities[index];
            if (entity != null && !entity.ToBeRemoved && string.Equals(entity.Name, name, StringComparison.Ordinal))
            {
                _entity = entity;
                break;
            }
        }

        return _entity;
    }

    private bool Succeed()
    {
        _reportedFailure = TargetFailure.None;
        return true;
    }

    private bool Fail(TargetFailure failure)
    {
        if (failure == _reportedFailure && ReferenceEquals(_reportedName, TargetEntityName) && ReferenceEquals(_reportedBone, Bone))
        {
            return false;
        }

        _reportedFailure = failure;
        _reportedName = TargetEntityName;
        _reportedBone = Bone;
        string reason = failure switch
        {
            TargetFailure.EntityMissing => $"target entity '{TargetEntityName}' is not in the world",
            TargetFailure.NoRoot => $"target entity '{TargetEntityName}' has no root component",
            TargetFailure.NoSkinnedMesh => $"target entity '{TargetEntityName}' has no SkinnedMeshComponent to find bone '{Bone}'",
            TargetFailure.NoPose => $"target entity '{TargetEntityName}' has no animated pose to find bone '{Bone}'",
            _ => $"bone '{Bone}' was not found in the skeleton of target entity '{TargetEntityName}'",
        };
        Logs.WriteWarning($"Entity '{Owner?.Name}', {nameof(CameraOcclusionTargetComponent)} '{Name}': {reason}; the camera has no aimed point (ADR-0394).");
        return false;
    }

    private void ReportInvalidOffset(Vector3 value)
    {
        if (_offsetReported)
        {
            return;
        }

        _offsetReported = true;
        string message = string.Format(
            CultureInfo.InvariantCulture,
            "{0} '{1}': offset = ({2}, {3}, {4}) is not valid; the default (0, 0, 0) is used (ADR-0394).",
            nameof(CameraOcclusionTargetComponent),
            Name,
            value.X,
            value.Y,
            value.Z);
        if (Owner == null)
        {
            _pendingWarning = message;
        }
        else
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {message}");
        }
    }
}
