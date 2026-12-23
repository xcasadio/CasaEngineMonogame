using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0399: a <see cref="BoneAttachmentComponent"/> under a skinned mesh follows a bone in the current pose, its local offset
/// is in the frame of the bone, what is under it follows it, its channels can be reduced to the position, an unknown bone and
/// a mesh without pose leave it on the mesh, and reading its matrices allocates nothing.
/// </summary>
public class BoneAttachmentComponentTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void TheAttachment_FollowsTheAnimatedBone_AsTheSoundOfACutsceneDoes()
    {
        var (mesh, attachment) = Rig(new Vector3(1f, 2f, -4f));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        foreach (float step in new[] { 0f, 0.25f, 0.25f, 0.5f })
        {
            mesh.Update(step);

            AssertNear(HandWorldPosition(mesh), attachment.WorldMatrixWithScale.Translation);
            AssertNear(HandWorldPosition(mesh), attachment.Position);
            Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        }

        AssertNear(new Vector3(1f, 2f, -4f) + Reach, attachment.Position);
    }

    [Fact]
    public void TheLocalOffset_IsInTheFrameOfTheBone()
    {
        var (mesh, attachment) = Rig(Vector3.Zero);
        attachment.LocalPosition = new Vector3(1f, 0f, 0f);
        mesh.PlayAnimation(ClipName, false);
        mesh.Update(1f);

        // The hand turned a quarter turn about Y: its +X is the world -Z.
        AssertNear(Reach + new Vector3(0f, 0f, -1f), attachment.WorldMatrixWithScale.Translation);
        AssertNear(Vector3.Transform(new Vector3(1f, 0f, 0f), HandModelTransform(mesh) * mesh.WorldMatrixWithScale), attachment.Position);
    }

    [Fact]
    public void AComponentUnderTheAttachment_FollowsTheBone()
    {
        var (mesh, attachment) = Rig(new Vector3(0f, 0f, -4f));
        var child = new TestSceneComponent { LocalPosition = new Vector3(0f, 1f, 0f) };
        attachment.AddChildComponent(child);
        mesh.PlayAnimation(ClipName, false);
        mesh.Update(0.5f);

        AssertNear(Vector3.Transform(new Vector3(0f, 1f, 0f), attachment.WorldMatrixWithScale), child.WorldMatrixWithScale.Translation);
        // The sprites place themselves with Position: the attachment's is the bone's.
        AssertNear(HandWorldPosition(mesh) + new Vector3(0f, 1f, 0f), child.Position);
    }

    [Fact]
    public void DrawingTheSkinnedMesh_DrawsTheComponentsUnderItsAttachments()
    {
        var (mesh, attachment) = Rig(Vector3.Zero);
        var child = new DrawCountingComponent();
        attachment.AddChildComponent(child);

        // No renderer in this rig: the mesh itself draws nothing, its children still draw.
        mesh.Draw(0f);
        mesh.Draw(0f);

        Assert.Equal(2, child.DrawCount);
    }

    private sealed class DrawCountingComponent : SceneComponent
    {
        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override EntityComponent Clone() => new DrawCountingComponent();
    }

    [Fact]
    public void PositionOnly_FollowsTheBonePosition_AndKeepsTheOrientationOfTheMesh()
    {
        var (mesh, attachment) = Rig(new Vector3(0f, 0f, -4f));
        mesh.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f);
        attachment.FollowRotation = false;
        attachment.FollowScale = false;
        attachment.LocalPosition = new Vector3(1f, 0f, 0f);
        mesh.PlayAnimation(ClipName, false);
        mesh.Update(1f);

        var expected = Vector3.Transform(new Vector3(1f, 0f, 0f), mesh.WorldMatrixNoScale) - mesh.WorldMatrixNoScale.Translation + HandWorldPosition(mesh);
        AssertNear(expected, attachment.WorldMatrixWithScale.Translation);
        attachment.WorldMatrixNoScale.Decompose(out _, out var attachmentRotation, out _);
        mesh.WorldMatrixNoScale.Decompose(out _, out var meshRotation, out _);
        Assert.True(MathF.Abs(Quaternion.Dot(attachmentRotation, meshRotation)) > 1f - Tolerance);
    }

    [Fact]
    public void AnUnknownBone_LeavesTheAttachmentOnTheMesh()
    {
        var (mesh, attachment) = Rig(new Vector3(3f, 0f, 0f));
        attachment.BoneName = "Tail";
        mesh.PlayAnimation(ClipName, false);
        mesh.Update(1f);

        AssertNear(new Vector3(3f, 0f, 0f), attachment.WorldMatrixWithScale.Translation);
        Assert.Equal(BoneAttachmentStatus.UnknownBone, attachment.Status);

        attachment.BoneName = HandBone;
        AssertNear(HandWorldPosition(mesh), attachment.WorldMatrixWithScale.Translation);
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
    }

    [Fact]
    public void AMeshWithoutPose_LeavesTheAttachmentOnTheMesh()
    {
        var mesh = new SkinnedMeshComponent { LocalPosition = new Vector3(0f, 5f, 0f) };
        var attachment = new BoneAttachmentComponent { BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };

        Assert.Null(mesh.CurrentModelPose);
        AssertNear(new Vector3(0f, 5f, 0f), attachment.WorldMatrixWithScale.Translation);
        AssertNear(new Vector3(0f, 5f, 0f), attachment.WorldMatrixWithScale.Translation);
        Assert.Equal(BoneAttachmentStatus.NoPose, attachment.Status);
    }

    [Fact]
    public void AnAttachmentNotUnderASkinnedMesh_FailsItsInitialization_NamingTheEntityAndTheComponent()
    {
        var root = new TestSceneComponent();
        var attachment = new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone };
        root.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = root };

        var exception = Assert.Throws<InvalidOperationException>(() => attachment.InitializeWithWorld(null));

        Assert.Contains("'Grip'", exception.Message);
        Assert.Contains("'Actor'", exception.Message);
    }

    [Fact]
    public void ReadingTheMatrices_AllocatesNothing()
    {
        var (mesh, attachment) = Rig(new Vector3(0f, 0f, -4f));
        attachment.AddChildComponent(new TestSceneComponent());
        mesh.PlayAnimation(ClipName, true);
        mesh.Update(0.3f);
        var child = attachment.Children[0];
        _ = attachment.WorldMatrixWithScale;
        attachment.FollowRotation = false;
        _ = attachment.WorldMatrixNoScale;

        long before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            _ = attachment.WorldMatrixWithScale;
            _ = attachment.WorldMatrixNoParentScale;
            _ = attachment.WorldMatrixNoScale;
            _ = attachment.Position;
            _ = child.WorldMatrixWithScale;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void TheEditor_WritesTheThreeKeys_AndTheRuntimeReadsThemBack()
    {
        var (mesh, attachment) = Rig(Vector3.Zero);
        attachment.Name = "Grip";
        attachment.FollowRotation = false;
        attachment.LocalPosition = new Vector3(0.5f, 0f, 0f);
        var entityNode = new JObject();
        EditorEntityJsonSerializer.SaveEntity(mesh.Owner, entityNode);

        var attachmentNode = (JObject)entityNode["root_component"]!["children_component"]![0]!;
        Assert.Equal(HandBone, attachmentNode["bone_name"]!.Value<string>());
        Assert.False(attachmentNode["follow_rotation"]!.Value<bool>());
        Assert.True(attachmentNode["follow_scale"]!.Value<bool>());

        var loaded = new Entity();
        loaded.Load(entityNode);
        var loadedAttachment = Assert.IsType<BoneAttachmentComponent>(Assert.Single(loaded.RootComponent.Children));
        Assert.Equal(HandBone, loadedAttachment.BoneName);
        Assert.False(loadedAttachment.FollowRotation);
        Assert.True(loadedAttachment.FollowScale);
        Assert.Equal(new Vector3(0.5f, 0f, 0f), loadedAttachment.LocalPosition);

        var copy = (BoneAttachmentComponent)loadedAttachment.Clone();
        Assert.Equal(HandBone, copy.BoneName);
        Assert.False(copy.FollowRotation);
    }

    private static (SkinnedMeshComponent Mesh, BoneAttachmentComponent Attachment) Rig(Vector3 position)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = position };
        var attachment = new BoneAttachmentComponent { BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };
        return (mesh, attachment);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}");
    }
}
