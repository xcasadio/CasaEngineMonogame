using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Xunit;
using TestSceneComponent = CasaEngine.Tests.Animation.BoneAttachmentTestRig.TestSceneComponent;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0358: the world orientation of a scene component is its local orientation, exactly, without a parent; under a parent,
/// or in a child entity, it is the rotation of its world matrix without scale, and writing it sets the local orientation so
/// that it reads back. Forward and Up follow it, and reading or writing it allocates nothing.
/// </summary>
public class SceneComponentWorldOrientationTests
{
    // Q3 of the change: 1e-5 per component, Q and -Q being the same rotation.
    private const float Tolerance = 1e-5f;

    private static readonly Quaternion QuarterTurnAboutY = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
    private static readonly Quaternion TiltAboutX = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f);
    private static readonly Quaternion Written = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.4f, -0.9f, 1.3f));

    [Fact]
    public void TheRootOfAnEntityWithoutParent_ReadsAndWritesItsLocalOrientationExactly()
    {
        var root = new TestSceneComponent();
        _ = new Entity { Name = "Alone", RootComponent = root };
        // Not normalized on purpose: the path without parent keeps the value bit for bit.
        var value = new Quaternion(0.1f, 0.2f, 0.3f, 0.9f);

        root.Orientation = value;

        Assert.Equal(value, root.LocalOrientation);
        Assert.Equal(value, root.Orientation);
    }

    [Fact]
    public void UnderAParentTurnedAQuarterTurn_TheOrientationIsTheQuarterTurn()
    {
        var (_, child) = ParentAndChild(QuarterTurnAboutY, Quaternion.Identity);

        AssertSameRotation(QuarterTurnAboutY, child.Orientation);
        AssertUnit(child.Orientation);
    }

    [Fact]
    public void RotationsThatDoNotCommute_TransformEachAxisAsTheWorldMatrixWithoutScale()
    {
        var (_, child) = ParentAndChild(QuarterTurnAboutY, TiltAboutX);

        AssertAxesMatchMatrix(child.WorldMatrixNoScale, child.Orientation);
        AssertUnit(child.Orientation);
    }

    [Fact]
    public void TheRootOfAChildEntity_ComposesTheParentSpaceAndItsOwnRotation()
    {
        var parentRoot = new TestSceneComponent { LocalOrientation = QuarterTurnAboutY, LocalPosition = new Vector3(3f, 0f, 1f) };
        var parent = new Entity { Name = "Parent", RootComponent = parentRoot };
        var childRoot = new TestSceneComponent { LocalOrientation = TiltAboutX };
        var childEntity = new Entity { Name = "Child", RootComponent = childRoot };
        parent.AddChild(childEntity);

        var composed = Matrix.CreateFromQuaternion(TiltAboutX) * Matrix.CreateFromQuaternion(QuarterTurnAboutY);
        AssertAxesMatchMatrix(composed, childRoot.Orientation);
        AssertAxesMatchMatrix(childRoot.WorldMatrixNoScale, childRoot.Orientation);
        AssertUnit(childRoot.Orientation);
    }

    [Fact]
    public void WritingThenReading_UnderATurnedParent_GivesTheWrittenRotation()
    {
        var (_, child) = ParentAndChild(Quaternion.Normalize(QuarterTurnAboutY * TiltAboutX), TiltAboutX);

        child.Orientation = Written;

        AssertSameRotation(Written, child.Orientation);
    }

    [Fact]
    public void WritingThenReading_TheRootOfAChildEntity_GivesTheWrittenRotation()
    {
        var parent = new Entity { Name = "Parent", RootComponent = new TestSceneComponent { LocalOrientation = QuarterTurnAboutY } };
        var childRoot = new TestSceneComponent();
        var childEntity = new Entity { Name = "Child", RootComponent = childRoot };
        parent.AddChild(childEntity);

        childRoot.Orientation = Written;

        AssertSameRotation(Written, childRoot.Orientation);
    }

    [Fact]
    public void AfterWriting_TheWorldMatrixWithoutScaleTurnsByTheWrittenRotation_AndThePositionAndScaleAreKept()
    {
        var (_, child) = ParentAndChild(Quaternion.Normalize(QuarterTurnAboutY * TiltAboutX), Quaternion.Identity);
        child.LocalPosition = new Vector3(1f, 2f, 3f);
        child.LocalScale = new Vector3(2f, 3f, 4f);

        child.Orientation = Written;

        AssertSameRotation(Written, Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(child.WorldMatrixNoScale)));
        AssertAxesMatchMatrix(child.WorldMatrixNoScale, Written);
        Assert.Equal(new Vector3(1f, 2f, 3f), child.LocalPosition);
        Assert.Equal(new Vector3(2f, 3f, 4f), child.LocalScale);
    }

    [Fact]
    public void ForwardUnderAParentTurnedAQuarterTurn_IsTheTurnedForwardAxis()
    {
        var (_, child) = ParentAndChild(QuarterTurnAboutY, Quaternion.Identity);

        var expected = Vector3.Transform(Vector3.Forward, QuarterTurnAboutY);
        AssertNear(expected, child.Forward);
        Assert.Equal(1f, child.Forward.Length(), 5);
        AssertNear(Vector3.Up, child.Up);
    }

    [Fact]
    public void TheOrientationOfABoneAttachment_IsTheRotationOfItsWorldMatrixWithoutScale()
    {
        var mesh = new SkinnedMeshComponent
        {
            SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(),
            LocalOrientation = TiltAboutX,
        };
        var attachment = new BoneAttachmentComponent { BoneName = BoneAttachmentTestRig.HandBone };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };
        Assert.True(mesh.PlayAnimation(BoneAttachmentTestRig.ClipName, false));
        mesh.Update(1f);

        AssertAxesMatchMatrix(attachment.WorldMatrixNoScale, attachment.Orientation);
        AssertUnit(attachment.Orientation);

        attachment.Orientation = Written;

        AssertSameRotation(Written, attachment.Orientation);
        AssertAxesMatchMatrix(attachment.WorldMatrixNoScale, Written);
    }

    [Fact]
    public void ReadingAndWritingUnderAParent_AllocatesNothing()
    {
        var (_, child) = ParentAndChild(QuarterTurnAboutY, TiltAboutX);
        var parent = new Entity { Name = "Parent", RootComponent = new TestSceneComponent { LocalOrientation = TiltAboutX } };
        var childRoot = new TestSceneComponent();
        var childEntity = new Entity { Name = "Child", RootComponent = childRoot };
        parent.AddChild(childEntity);

        ReadAndWrite(child, childRoot, 4);
        long before = GC.GetAllocatedBytesForCurrentThread();
        ReadAndWrite(child, childRoot, 100);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private static void ReadAndWrite(SceneComponent child, SceneComponent childRoot, int count)
    {
        for (int index = 0; index < count; index++)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.Up, index * 0.01f);
            child.Orientation = Quaternion.Concatenate(child.Orientation, turn);
            childRoot.Orientation = Quaternion.Concatenate(childRoot.Orientation, turn);
            _ = child.Forward;
            _ = childRoot.Up;
        }
    }

    private static (TestSceneComponent Parent, TestSceneComponent Child) ParentAndChild(Quaternion parentOrientation, Quaternion childOrientation)
    {
        var parent = new TestSceneComponent { LocalOrientation = parentOrientation, LocalPosition = new Vector3(5f, -2f, 7f) };
        var child = new TestSceneComponent { LocalOrientation = childOrientation, LocalPosition = new Vector3(0f, 1f, 0f) };
        parent.AddChildComponent(child);
        _ = new Entity { Name = "Holder", RootComponent = parent };
        return (parent, child);
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        if (Quaternion.Dot(expected, actual) < 0f)
        {
            actual = -actual;
        }

        Assert.True(
            MathF.Abs(expected.X - actual.X) <= Tolerance
            && MathF.Abs(expected.Y - actual.Y) <= Tolerance
            && MathF.Abs(expected.Z - actual.Z) <= Tolerance
            && MathF.Abs(expected.W - actual.W) <= Tolerance,
            $"expected {expected} (or its opposite), got {actual}");
    }

    private static void AssertUnit(Quaternion value)
        => Assert.True(MathF.Abs(value.Length() - 1f) <= Tolerance, $"expected a unit quaternion, got {value} of length {value.Length()}");

    private static void AssertAxesMatchMatrix(Matrix rotation, Quaternion orientation)
    {
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            AssertNear(Vector3.TransformNormal(axis, rotation), Vector3.Transform(axis, orientation));
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) <= Tolerance, $"expected {expected}, got {actual}");
}
