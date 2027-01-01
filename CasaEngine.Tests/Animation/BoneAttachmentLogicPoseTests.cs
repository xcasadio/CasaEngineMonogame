using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentRenderInterpolationTests;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0413: what the drawn pose does not change. Outside the render scope, and without a clock, a bone attachment computes
/// what it computed before, from the logic pose; inside the scope, when no drawn joint can be read, it falls back to the logic
/// pose; two clocks are drawn together; reading inside the scope allocates nothing.
/// </summary>
public class BoneAttachmentLogicPoseTests
{
    private const float Step = 0.25f;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OutsideTheScope_TheAttachmentFollowsTheLogicBone(bool synchronous)
    {
        var (mesh, attachment, _) = TwoStepsAtAQuarter(synchronous, moveRoot: true);

        AssertNear(HandWorldPosition(mesh), attachment.Position);
        Assert.Equal(HandModelTransform(mesh) * mesh.WorldMatrixWithScale, attachment.WorldMatrixWithScale);
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
    }

    [Fact]
    public void WithoutAClock_TheMatricesAreTheSame_InsideTheScopeOfAnotherClock()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = new Vector3(1f, 2f, -4f) };
        var attachment = new BoneAttachmentComponent { BoneName = HandBone, LocalPosition = new Vector3(0.5f, 0f, 0f) };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };
        mesh.PlayAnimation(ClipName, false);
        mesh.Update(0.5f);
        Matrix withScale = attachment.WorldMatrixWithScale;
        Matrix noScale = attachment.WorldMatrixNoScale;
        Matrix noParentScale = attachment.WorldMatrixNoParentScale;

        var other = new RenderInterpolationClock(Step);
        other.OpenRenderScope();
        try
        {
            Assert.Equal(withScale, attachment.WorldMatrixWithScale);
            Assert.Equal(noScale, attachment.WorldMatrixNoScale);
            Assert.Equal(noParentScale, attachment.WorldMatrixNoParentScale);
        }
        finally
        {
            other.CloseRenderScope();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InsideTheScope_WhenNoDrawnJointCanBeRead_TheAttachmentFallsBackToTheLogicBone(bool synchronous)
    {
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous, moveRoot: false);
        attachment.Name = $"Fallback-{Guid.NewGuid():N}";
        Matrix logic = attachment.WorldMatrixWithScale;

        // The model of the mesh changes, its animation runtime does not until its next update: no drawn joint is readable.
        mesh.SkinnedMesh.SetRiggedModel(CreateSkinnedMesh().RiggedModel);
        Assert.True(mesh.SkeletonDefinition != null);

        var logger = new AttachmentLogger(attachment.Name);
        Logs.AddLogger(logger);
        clock.OpenRenderScope();
        try
        {
            Assert.True(mesh.CurrentModelPose.Skeleton.TryGetJointIndex(HandBone, out int joint));
            Assert.False(mesh.TryGetDrawnJoint(joint, out _));
            Assert.Equal(logic, attachment.WorldMatrixWithScale);
            Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        }
        finally
        {
            clock.CloseRenderScope();
            Logs.RemoveLogger(logger);
        }

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void SynchronousCapture_BeforeTheFirstRenderPose_TheAttachmentFallsBackToTheLogicBone_WithoutALogEntry()
    {
        // The root of the entity is attached to a synchronous clock first; a synchronous clock creates the render pose of a
        // skinned mesh when the root seeds its snapshots, so a mesh added under the root afterwards has none yet.
        var root = new TestSceneComponent();
        _ = new Entity { Name = "Actor", RootComponent = root };
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        root.AttachRenderInterpolation(clock);

        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = new Vector3(1f, 2f, -4f) };
        var attachment = new BoneAttachmentComponent { Name = $"FirstPose-{Guid.NewGuid():N}", BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        root.AddChildComponent(mesh);
        Assert.True(mesh.PlayAnimation(ClipName, false));
        mesh.Update(1f);
        Matrix logic = attachment.WorldMatrixWithScale;
        AssertNear(HandWorldPosition(mesh), attachment.Position);

        var logger = new AttachmentLogger(attachment.Name);
        Logs.AddLogger(logger);
        clock.OpenRenderScope();
        try
        {
            Assert.True(mesh.CurrentModelPose.Skeleton.TryGetJointIndex(HandBone, out int joint));
            Assert.False(mesh.TryGetDrawnJoint(joint, out _));
            Assert.Equal(logic, attachment.WorldMatrixWithScale);
            Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        }
        finally
        {
            clock.CloseRenderScope();
            Logs.RemoveLogger(logger);
        }

        Assert.Empty(logger.Entries);
    }

    /// <summary>Keeps the warnings and errors that name one attachment; other tests may log at the same time.</summary>
    internal sealed class AttachmentLogger : ILogger
    {
        private readonly string _marker;
        private readonly List<string> _entries = new();

        public AttachmentLogger(string attachmentName)
        {
            _marker = $"Bone attachment '{attachmentName}'";
        }

        public IReadOnlyList<string> Entries
        {
            get
            {
                lock (_entries)
                {
                    return _entries.ToArray();
                }
            }
        }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Keep(msg);
        public void WriteError(string msg) => Keep(msg);

        private void Keep(string msg)
        {
            if (msg != null && msg.Contains(_marker, StringComparison.Ordinal))
            {
                lock (_entries)
                {
                    _entries.Add(msg);
                }
            }
        }
    }

    [Fact]
    public void AMeshAndAChildEntityOnTwoClocks_AreDrawnTogether()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = new Vector3(1f, 2f, -4f) };
        mesh.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone });
        var parent = new Entity { Name = "Actor", RootComponent = mesh };
        var offset = new Vector3(0f, 0.5f, 0f);
        var child = new Entity { Name = "Sword", RootComponent = new TestSceneComponent { LocalPosition = offset }, ParentAttachmentName = "Grip" };
        parent.AddChild(child);
        world.AddEntity(parent);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(ClipName, false));
        world.Update(0f);

        var meshClock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        var childClock = new RenderInterpolationClock(Step);
        mesh.AttachRenderInterpolation(meshClock);
        child.RootComponent.AttachRenderInterpolation(childClock);
        meshClock.Commit();
        childClock.Commit();
        meshClock.Advance(Step);
        world.Update(1f);
        meshClock.Commit();
        meshClock.Advance(Step / 4f);

        meshClock.OpenRenderScope();
        childClock.OpenRenderScope();
        try
        {
            var expected = Vector3.Transform(offset, DrawnHandWorld(mesh));
            AssertNear(expected, child.RootComponent.WorldMatrixWithScale.Translation);
        }
        finally
        {
            childClock.CloseRenderScope();
            meshClock.CloseRenderScope();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadingTheAttachmentInsideTheScope_AllocatesNothing(bool synchronous)
    {
        var (_, attachment, clock) = TwoStepsAtAQuarter(synchronous, moveRoot: true);
        Read(clock, attachment, frames: 8);

        long before = AllocationWindow.Start();
        Read(clock, attachment, frames: 64);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private static void Read(RenderInterpolationClock clock, BoneAttachmentComponent attachment, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            clock.OpenRenderScope();
            try
            {
                _ = attachment.WorldMatrixWithScale;
                _ = attachment.WorldMatrixNoScale;
                _ = attachment.WorldMatrixNoParentScale;
                _ = attachment.Position;
            }
            finally
            {
                clock.CloseRenderScope();
            }

            clock.Advance(Step / 128f);
        }
    }
}
