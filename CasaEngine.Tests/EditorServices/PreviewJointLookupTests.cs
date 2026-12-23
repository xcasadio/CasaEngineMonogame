using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The joints an editor list offers for a <c>bone</c> (ADR-0381 D5, D7): the skeleton of the logical pose of the mesh PlayClip
/// would animate, in skeleton order, each joint a bone of the skin or a point. The probe is the attach point rig of
/// <see cref="AttachPointJointTests"/>: the skin bones "root" and "arm", the empty node "tip_socket" under "arm", and the node
/// "body" that carries the mesh.
/// </summary>
public sealed class PreviewJointLookupTests
{
    [Fact]
    public void TheJointsOfTheRig_AreInSkeletonOrder_BonesAndPointsApart()
    {
        string path = AttachPointJointTests.CreateAttachPointGltfProbe();
        try
        {
            SkinnedMeshComponent mesh = AttachPointJointTests.CreateRig(path);
            var joints = new List<PreviewJoint>();

            PreviewJointLookup.Collect(new Entity { Name = "Rig", RootComponent = mesh }, null, joints);

            var skeleton = mesh.CurrentModelPose.Skeleton;
            Assert.Equal(skeleton.Count, joints.Count);
            for (int index = 0; index < joints.Count; index++)
            {
                Assert.Equal(index, joints[index].Index);
                Assert.Equal(skeleton.Joints[index].Name, joints[index].Name);
            }

            PreviewJoint arm = Assert.Single(joints, joint => joint.Name == "arm");
            PreviewJoint socket = Assert.Single(joints, joint => joint.Name == "tip_socket");
            PreviewJoint body = Assert.Single(joints, joint => joint.Name == "body");
            Assert.True(arm.IsSkinBone);
            Assert.Equal("arm", arm.Label);
            Assert.False(socket.IsSkinBone);
            Assert.Equal("tip_socket (point)", socket.Label);
            Assert.False(body.IsSkinBone);
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    /// <summary>The probe of <see cref="GltfAttachPointMarkTests"/> has a third joint in its skin, "prop" (ADR-0395).</summary>
    [Theory]
    [InlineData(false, "prop")]
    [InlineData(true, "prop (point)")]
    public void AJointOfTheSkin_IsListedAsAPoint_OnlyWhenItIsDeclaredOne(bool declared, string label)
    {
        string path = GltfAttachPointMarkTests.CreateProbe(declared ? [(GltfAttachPointMarkTests.Prop, true)] : []);
        try
        {
            var joints = new List<PreviewJoint>();

            PreviewJointLookup.Collect(new Entity { Name = "Rig", RootComponent = AttachPointJointTests.CreateRig(path) }, null, joints);

            PreviewJoint prop = Assert.Single(joints, joint => joint.Name == GltfAttachPointMarkTests.Prop);
            Assert.Equal(!declared, prop.IsSkinBone);
            Assert.Equal(label, prop.Label);
            Assert.Equal(declared ? ["arm", "root"] : ["arm", "prop", "root"], joints.Where(joint => joint.IsSkinBone).Select(joint => joint.Name).Order(StringComparer.Ordinal));
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void TheListIsAddedTo_NotCleared()
    {
        var joints = new List<PreviewJoint> { new("kept", 0, true) };
        var entity = new Entity { Name = "Actor", RootComponent = Actor() };

        PreviewJointLookup.Collect(entity, null, joints);

        Assert.Equal(new[] { "kept", "Root", "Hand" }, joints.Select(joint => joint.Name).ToArray());
    }

    [Fact]
    public void NoEntity_NoMesh_OrAMeshWithoutPose_GivesNothing()
    {
        var joints = new List<PreviewJoint>();

        PreviewJointLookup.Collect(null, null, joints);
        PreviewJointLookup.Collect(new Entity { Name = "Bare" }, null, joints);
        PreviewJointLookup.Collect(new Entity { Name = "Unposed", RootComponent = new SkinnedMeshComponent() }, null, joints);

        Assert.Empty(joints);
    }

    [Fact]
    public void AMeshWithASkeletonButNoPose_GivesNothing_WithoutFallingBackOnTheSkeleton()
    {
        string path = AttachPointJointTests.CreateAttachPointGltfProbe();
        try
        {
            // The rigged model reaches the mesh after the component took it: the component knows the skeleton, but builds no
            // pose. The runtime fails there without a pose (ADR-0381 D7), so the list must not fall back on the skeleton.
            RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
            var skinnedMesh = new SkinnedMesh();
            var component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
            skinnedMesh.SetRiggedModel(model);
            Assert.NotNull(component.SkeletonDefinition);
            Assert.True(component.SkeletonDefinition.TryGetJointIndex("tip_socket", out _));
            Assert.Null(component.CurrentModelPose);
            var entity = new Entity { Name = "Rig", RootComponent = component };
            var joints = new List<PreviewJoint>();

            PreviewJointLookup.Collect(entity, null, joints);

            Assert.Empty(joints);
            Assert.False(PreviewJointLookup.TryFind(entity, null, "tip_socket", out SkinnedMeshComponent? mesh, out int index));
            Assert.Null(mesh);
            Assert.Equal(-1, index);
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void AChildPath_GivesTheJointsOfTheChild()
    {
        var parent = new Entity { Name = "Hero", RootComponent = new SkinnedMeshComponent() };
        parent.AddChild(new Entity { Name = "Weapon", RootComponent = Actor() });
        var joints = new List<PreviewJoint>();

        PreviewJointLookup.Collect(parent, "Weapon", joints);

        Assert.Equal(new[] { "Root", "Hand" }, joints.Select(joint => joint.Name).ToArray());
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("Twin")]
    [InlineData("Weapon/")]
    public void AMissingAmbiguousOrInvalidChildPath_GivesNothing(string childPath)
    {
        var parent = new Entity { Name = "Hero", RootComponent = Actor() };
        parent.AddChild(new Entity { Name = "Weapon", RootComponent = Actor() });
        parent.AddChild(new Entity { Name = "Twin", RootComponent = Actor() });
        parent.AddChild(new Entity { Name = "Twin", RootComponent = Actor() });
        var joints = new List<PreviewJoint>();

        PreviewJointLookup.Collect(parent, childPath, joints);

        Assert.Empty(joints);
    }

    [Fact]
    public void TheMeshIsTheOnePlayClipWouldAnimate_TheRootOne()
    {
        string path = AttachPointJointTests.CreateAttachPointGltfProbe();
        try
        {
            // The root mesh is the two-joint actor; the rig is a second component, which PlayClip would not animate.
            var entity = new Entity { Name = "Actor", RootComponent = Actor() };
            entity.AddComponent(AttachPointJointTests.CreateRig(path));
            var joints = new List<PreviewJoint>();

            PreviewJointLookup.Collect(entity, null, joints);

            Assert.Equal(new[] { "Root", "Hand" }, joints.Select(joint => joint.Name).ToArray());
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    /// <summary>The two-joint CPU-only mesh of <see cref="PlaySoundAtEntityCutsceneActionTests"/>: "Root", then "Hand", both skin bones.</summary>
    private static SkinnedMeshComponent Actor() => new() { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
}
