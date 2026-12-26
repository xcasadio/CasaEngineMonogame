using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0413: inside the render scope of the clock of its mesh, a <see cref="BoneAttachmentComponent"/> follows the bone of the
/// drawn pose (the one the palette is skinned from), so what it holds is drawn on the drawn hand; outside the scope it follows
/// the logic pose as before.
/// </summary>
public class BoneAttachmentRenderInterpolationTests
{
    private const float Step = 0.25f;
    private const float Tolerance = 1e-4f;

    private static readonly Vector3 MeshStart = new(1f, 2f, -4f);
    private static readonly Vector3 MeshEnd = new(3f, 2f, -4f);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InsideTheScope_TheAttachmentIsOnTheDrawnBone_NotOnTheLogicBone(bool synchronous)
    {
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous, moveRoot: false);

        clock.OpenRenderScope();
        try
        {
            Assert.Equal(0.25f, clock.Alpha);
            var drawnHand = DrawnHandWorld(mesh);

            // The hand goes from the root to Reach between the two steps: a quarter of the way at alpha 0.25.
            AssertNear(MeshStart + Reach * 0.25f, drawnHand.Translation);
            AssertNear(drawnHand.Translation, attachment.WorldMatrixWithScale.Translation);
            AssertNear(drawnHand.Translation, attachment.WorldMatrixNoScale.Translation);
            AssertNear(drawnHand.Translation, attachment.Position);
            Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void InsideTheScope_TheAttachmentUsesTheDrawnRootAndTheDrawnBoneTogether()
    {
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous: true, moveRoot: true);

        clock.OpenRenderScope();
        try
        {
            var drawnHand = DrawnHandWorld(mesh);
            AssertNear(Vector3.Lerp(MeshStart, MeshEnd, 0.25f) + Reach * 0.25f, drawnHand.Translation);
            AssertNear(drawnHand.Translation, attachment.Position);
            AssertRotationNear(drawnHand, attachment.WorldMatrixNoScale);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void InsideTheScope_APositionOnlyAttachment_TakesThePositionOfTheDrawnBone_AndTheRotationOfTheMesh()
    {
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous: true, moveRoot: false);
        attachment.FollowRotation = false;
        attachment.FollowScale = false;

        clock.OpenRenderScope();
        try
        {
            AssertNear(DrawnHandWorld(mesh).Translation, attachment.Position);
            AssertRotationNear(mesh.WorldMatrixNoScale, attachment.WorldMatrixNoScale);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void InsideTheScope_AComponentUnderTheAttachment_IsOnTheDrawnBone()
    {
        // A sprite under the attachment is submitted with its WorldMatrixWithScale (StaticSpriteComponent.Submit).
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous: true, moveRoot: false);
        var child = new TestSceneComponent { LocalPosition = new Vector3(0f, 1f, 0f) };
        attachment.AddChildComponent(child);

        clock.OpenRenderScope();
        try
        {
            var expected = Vector3.Transform(new Vector3(0f, 1f, 0f), DrawnHandWorld(mesh));
            AssertNear(expected, child.WorldMatrixWithScale.Translation);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void InsideTheScope_AWorldSpaceAttachment_TakesThePositionOfTheDrawnBone_AndKeepsItsLocalRotation()
    {
        var (mesh, attachment, clock) = TwoStepsAtAQuarter(synchronous: true, moveRoot: false);
        var rotation = Quaternion.CreateFromYawPitchRoll(0.4f, 0.1f, -0.3f);
        attachment.AbsoluteRotation = true;
        attachment.AbsoluteScale = true;
        attachment.LocalOrientation = rotation;

        clock.OpenRenderScope();
        try
        {
            AssertNear(DrawnHandWorld(mesh).Translation, attachment.WorldMatrixWithScale.Translation);
            AssertRotationNear(Matrix.CreateFromQuaternion(rotation), attachment.WorldMatrixNoScale);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    // ADR-0544: the hand grows from the scale 1 to 3 between the two steps, so it is drawn at 1.5 at alpha 0.25.
    [Fact]
    public void TheScaleOfWhatTheHandHolds_IsThatOfTheDrawnBoneInsideTheScope_AndOfTheLogicBoneOutside()
    {
        var (_, attachment, clock) = TwoStepsAtAQuarter(synchronous: true, moveRoot: false, handScale: new Vector3(3f));
        var child = new TestSceneComponent();
        attachment.AddChildComponent(child);

        clock.OpenRenderScope();
        try
        {
            AssertNear(new Vector3(1.5f), attachment.Scale);
            AssertNear(new Vector3(1.5f), child.Scale);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        AssertNear(new Vector3(3f), attachment.Scale);
        AssertNear(new Vector3(3f), child.Scale);
    }

    [Fact]
    public void InsideTheScope_AChildEntityNamingTheAttachment_IsPlacedOnTheDrawnBone()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = MeshStart };
        mesh.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone });
        var parent = new Entity { Name = "Actor", RootComponent = mesh };
        var child = new Entity { Name = "Sword", RootComponent = new TestSceneComponent { LocalPosition = new Vector3(0f, 0.5f, 0f) }, ParentAttachmentName = "Grip" };
        parent.AddChild(child);
        world.AddEntity(parent);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(ClipName, false));
        world.Update(0f);

        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        mesh.AttachRenderInterpolation(clock);
        clock.Commit();
        clock.Advance(Step);
        world.Update(1f);
        clock.Commit();
        clock.Advance(Step / 4f);

        clock.OpenRenderScope();
        try
        {
            var expected = Vector3.Transform(new Vector3(0f, 0.5f, 0f), DrawnHandWorld(mesh));
            AssertNear(MeshStart + Reach * 0.25f + new Vector3(0f, 0.5f, 0f), expected);
            AssertNear(expected, child.RootComponent.WorldMatrixWithScale.Translation);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    /// <summary>
    /// A mesh at <see cref="MeshStart"/> with its hand at the root, committed; then the hand at <see cref="Reach"/> (and the
    /// root at <see cref="MeshEnd"/> when <paramref name="moveRoot"/>), committed one step later; the clock a quarter step on.
    /// </summary>
    internal static (SkinnedMeshComponent Mesh, BoneAttachmentComponent Attachment, RenderInterpolationClock Clock) TwoStepsAtAQuarter(
        bool synchronous, bool moveRoot, Vector3? handScale = null)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(handScale), LocalPosition = MeshStart };
        var attachment = new BoneAttachmentComponent { BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };
        Assert.True(mesh.PlayAnimation(ClipName, false));
        mesh.Update(0f);

        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: synchronous);
        mesh.AttachRenderInterpolation(clock);
        mesh.Update(0f);
        clock.Commit();
        if (!synchronous)
        {
            // A drawing after the commit: the deferred capture takes the pose of this step before the next update.
            Draw(clock, attachment);
        }

        clock.Advance(Step);
        if (moveRoot)
        {
            mesh.LocalPosition = MeshEnd;
        }

        mesh.Update(1f);
        clock.Commit();
        clock.Advance(Step / 4f);

        // The logic pose is the last step: the hand is at Reach.
        AssertNear((moveRoot ? MeshEnd : MeshStart) + Reach, HandWorldPosition(mesh));
        return (mesh, attachment, clock);
    }

    internal static void Draw(RenderInterpolationClock clock, BoneAttachmentComponent attachment)
    {
        clock.OpenRenderScope();
        try
        {
            _ = attachment.WorldMatrixWithScale;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    /// <summary>The drawn hand in world space, as a draw-time marker composes it (render-interpolation.md).</summary>
    internal static Matrix DrawnHandWorld(SkinnedMeshComponent mesh)
    {
        Assert.True(mesh.SkeletonDefinition.TryGetJointIndex(HandBone, out int joint));
        Assert.True(mesh.TryGetDrawnJoint(joint, out var drawn));
        return drawn * mesh.WorldMatrixWithScale;
    }

    internal static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}");
    }

    internal static void AssertRotationNear(Matrix expected, Matrix actual)
    {
        var a = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(expected));
        var b = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(actual));
        Assert.True(MathF.Abs(Quaternion.Dot(a, b)) > 1f - Tolerance, $"expected {a}, got {b}");
    }
}
