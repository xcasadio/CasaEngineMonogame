using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// A CPU-only skinned mesh (as in <c>PlaySoundAtEntityCutsceneActionTests</c>) with two joints, "Root" and "Hand" under it,
/// both on the root at bind. Its clip "Reach" moves the hand from the root to (4, 0, 0) and turns it from no rotation to a
/// quarter turn about Y, in one second; with a hand scale, it also takes the hand from the scale one to that scale.
/// </summary>
internal static class BoneAttachmentTestRig
{
    public const string ClipName = "Reach";
    public const string HandBone = "Hand";

    public static readonly Vector3 Reach = new(4f, 0f, 0f);

    public static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

    public static SkinnedMesh CreateSkinnedMesh(Vector3? handScale = null)
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
                new SkeletonJointDefinition(HandBone, 0, BoneTransform.Identity, Matrix.Identity, 1),
            });

        // One node per joint, same names and order, as RiggedModel.OverrideRuntimeAnimationAssets requires.
        var riggedModel = new RiggedModel();
        RiggedModel.RiggedModelNode parent = null;
        foreach (string nodeName in new[] { "Root", HandBone })
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = nodeName,
                IsTheRootNode = parent == null,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = riggedModel.FlatListToAllNodes.Count,
                BindLocalTransformMg = Matrix.Identity,
                LocalTransformMg = Matrix.Identity,
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
            };
            parent?.Children.Add(node);
            riggedModel.FlatListToAllNodes.Add(node);
            riggedModel.FlatListToBoneNodes.Add(node);
            if (parent == null)
            {
                riggedModel.RootNodeOfTree = node;
                riggedModel.FirstRealBoneInTree = node;
            }

            parent = node;
        }

        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                new AnimationClip(
                    ClipName,
                    skeleton,
                    new[]
                    {
                        new JointAnimationTrack(
                            1,
                            new Vector3AnimationTrack(
                                new[]
                                {
                                    new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                                    new AnimationKeyframe<Vector3>(1f, Reach),
                                }),
                            new QuaternionAnimationTrack(
                                new[]
                                {
                                    new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                                    new AnimationKeyframe<Quaternion>(1f, QuarterTurn),
                                }),
                            handScale is { } scale
                                ? new Vector3AnimationTrack(
                                    new[]
                                    {
                                        new AnimationKeyframe<Vector3>(0f, Vector3.One),
                                        new AnimationKeyframe<Vector3>(1f, scale),
                                    })
                                : null),
                    },
                    1f),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    /// <summary>The world position of the hand as the sound of a cutscene computes it (ADR-0317).</summary>
    public static Vector3 HandWorldPosition(SkinnedMeshComponent mesh)
    {
        var pose = mesh.CurrentModelPose;
        Assert.True(pose.Skeleton.TryGetJointIndex(HandBone, out int joint));
        return Vector3.Transform(pose.GetTransform(joint).Translation, mesh.WorldMatrixWithScale);
    }

    public static Matrix HandModelTransform(SkinnedMeshComponent mesh)
    {
        var pose = mesh.CurrentModelPose;
        Assert.True(pose.Skeleton.TryGetJointIndex(HandBone, out int joint));
        return pose.GetTransform(joint);
    }

    public sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
