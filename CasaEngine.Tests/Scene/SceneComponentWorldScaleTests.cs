using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The world scale of a scene component is the size it is drawn with: its local scale times the stretch of its own axes by
/// its parents, with the signs of the local scales of the chain (ADR-0432).
/// </summary>
public class SceneComponentWorldScaleTests
{
    public enum ParentKind { Component, Entity }

    private static Quaternion AroundZ(float degrees)
        => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees));

    private static TransformComponent Part(Vector3 scale, float degrees = 0f)
        => new() { LocalScale = scale, LocalOrientation = AroundZ(degrees) };

    // Each part is placed under the one before it; the last one is returned.
    private static TransformComponent Chain(params TransformComponent[] parts)
    {
        _ = new Entity { RootComponent = parts[0] };
        for (int i = 1; i < parts.Length; i++)
        {
            parts[i - 1].AddChildComponent(parts[i]);
        }

        return parts[^1];
    }

    private static TransformComponent Pair(ParentKind kind, TransformComponent parent, TransformComponent child)
    {
        if (kind == ParentKind.Component)
        {
            return Chain(parent, child);
        }

        var parentEntity = new Entity { RootComponent = parent };
        parentEntity.AddChild(new Entity { RootComponent = child });
        return child;
    }

    private static Vector3 DrawnSize(SceneComponent component)
    {
        var world = component.WorldMatrixWithScale;
        return new Vector3(world.Right.Length(), world.Up.Length(), world.Backward.Length());
    }

    [Theory]
    [InlineData(ParentKind.Component, 0f, 2f, 1f)]
    [InlineData(ParentKind.Component, 45f, 1.5811388f, 1.5811388f)]
    [InlineData(ParentKind.Component, 90f, 1f, 2f)]
    [InlineData(ParentKind.Entity, 0f, 2f, 1f)]
    [InlineData(ParentKind.Entity, 45f, 1.5811388f, 1.5811388f)]
    [InlineData(ParentKind.Entity, 90f, 1f, 2f)]
    public void TheScaleOfAChildOfAStretchedParent_IsItsDrawnSize(ParentKind kind, float degrees, float x, float y)
    {
        var child = Pair(kind, Part(new Vector3(2f, 1f, 1f)), Part(Vector3.One, degrees));

        AssertClose(new Vector3(x, y, 1f), child.Scale);
        AssertClose(DrawnSize(child), child.Scale);
    }

    [Fact]
    public void TheScaleUnderRotationsThatCancel_IsItsDrawnSize()
    {
        var child = Chain(Part(new Vector3(2f, 1f, 1f), 90f), Part(Vector3.One, -90f));

        AssertClose(new Vector3(1f, 2f, 1f), child.Scale);
    }

    [Theory]
    [InlineData(ParentKind.Component, 45f)]
    [InlineData(ParentKind.Component, 90f)]
    [InlineData(ParentKind.Entity, 90f)]
    public void AWrittenScale_IsReadBackAndDrawn(ParentKind kind, float degrees)
    {
        var child = Pair(kind, Part(new Vector3(2f, 1f, 1f)), Part(Vector3.One, degrees));

        child.Scale = new Vector3(4f);

        AssertClose(new Vector3(4f), child.Scale);
        AssertClose(new Vector3(4f), DrawnSize(child));
    }

    [Fact]
    public void ThreeLevels_StretchTheAxesOfTheLeaf()
    {
        var leaf = Chain(Part(new Vector3(2f, 1f, 1f)), Part(new Vector3(1f, 3f, 1f), 90f), Part(Vector3.One));

        AssertClose(new Vector3(1f, 6f, 1f), leaf.Scale);

        leaf.Scale = new Vector3(6f);

        AssertClose(new Vector3(6f), leaf.Scale);
        AssertClose(new Vector3(6f), DrawnSize(leaf));
    }

    [Fact]
    public void ThreeLevels_UnderAMirror_KeepTheSign()
    {
        var leaf = Chain(Part(new Vector3(-2f, 1f, 1f)), Part(new Vector3(1f, 3f, 1f), 90f), Part(Vector3.One));

        AssertClose(new Vector3(-1f, 6f, 1f), leaf.Scale);

        leaf.Scale = new Vector3(5f, -6f, 7f);

        AssertClose(new Vector3(5f, -6f, 7f), leaf.Scale);
        AssertClose(new Vector3(5f, 6f, 7f), DrawnSize(leaf));
    }

    [Fact]
    public void UnderATurnedAndStretchedParent_AChildThatIsNotTurnedKeepsTheProduct()
    {
        var child = Chain(Part(new Vector3(-2f, 3f, 1f), 30f), Part(new Vector3(4f, 5f, 6f)));

        AssertClose(new Vector3(-8f, 15f, 6f), child.Scale);
        AssertClose(new Vector3(8f, 15f, 6f), DrawnSize(child));
    }

    [Theory]
    [InlineData(-1f, 1f, 1f)]
    [InlineData(-1f, -1f, 1f)]
    [InlineData(-1f, -1f, -1f)]
    public void AMirroredParent_KeepsItsSignOnItsAxes(float signX, float signY, float signZ)
    {
        var parentScale = new Vector3(2f * signX, 3f * signY, 4f * signZ);

        foreach (var own in new[] { 1f, -1f })
        {
            var straight = Chain(Part(parentScale), Part(new Vector3(own, 1f, 1f)));
            var turned = Chain(Part(parentScale), Part(new Vector3(own, 1f, 1f), 90f));

            AssertClose(new Vector3(2f * signX * own, 3f * signY, 4f * signZ), straight.Scale);
            // Turned by 90 degrees, the x axis of the child goes along the y axis of the parent: the stretch follows, the
            // sign stays on the axis of the same name.
            AssertClose(new Vector3(3f * signX * own, 2f * signY, 4f * signZ), turned.Scale);

            foreach (var child in new[] { straight, turned })
            {
                child.Scale = new Vector3(5f, -6f, 7f);

                AssertClose(new Vector3(5f, -6f, 7f), child.Scale);
                AssertClose(new Vector3(5f, 6f, 7f), DrawnSize(child));
            }
        }
    }

    [Theory]
    [InlineData(-1f, 1f, 1f)]
    [InlineData(-2f, 1f, 1f)]
    [InlineData(-1f, 2f, 1f)]
    [InlineData(-2f, -1f, 1f)]
    public void TheSigns_DoNotChangeWhenTheChildTurns_AndKeepTheParityOfTheMirrors(float x, float y, float z)
    {
        var child = Chain(Part(new Vector3(x, y, z)), Part(new Vector3(1f, 1f, 1f)));

        for (int degrees = 0; degrees <= 360; degrees += 5)
        {
            child.LocalOrientation = AroundZ(degrees);
            var scale = child.Scale;

            Assert.Equal(MathF.Sign(x), MathF.Sign(scale.X));
            Assert.Equal(MathF.Sign(y), MathF.Sign(scale.Y));
            Assert.Equal(MathF.Sign(z), MathF.Sign(scale.Z));
            Assert.Equal(MathF.Sign(child.WorldMatrixWithScale.Determinant()), MathF.Sign(scale.X * scale.Y * scale.Z));
            AssertClose(DrawnSize(child), new Vector3(MathF.Abs(scale.X), MathF.Abs(scale.Y), MathF.Abs(scale.Z)));

            child.Scale = scale;

            AssertClose(Vector3.One, child.LocalScale);
        }
    }

    [Fact]
    public void AChildThatChangesParent_ReadsTheScaleOfTheNewOne()
    {
        var first = Part(new Vector3(2f, 1f, 1f));
        var second = Part(new Vector3(-1f, 5f, 1f));
        _ = new Entity { RootComponent = first };
        _ = new Entity { RootComponent = second };
        var child = Part(Vector3.One, 90f);
        first.AddChildComponent(child);
        AssertClose(new Vector3(1f, 2f, 1f), child.Scale);

        first.RemoveChildComponent(child);
        second.AddChildComponent(child);

        AssertClose(new Vector3(-5f, 1f, 1f), child.Scale);
    }

    [Fact]
    public void TwoMirrorsOnTheSameAxisOfTurnedParts_GiveAPositiveScale()
    {
        // The chain of a tile map drawn along the world axes: two mirrored parts turned by 90 degrees.
        var map = Chain(Part(new Vector3(-1f, 1f, 1f), 90f), Part(new Vector3(-1f, 1f, 1f), 90f), Part(Vector3.One));

        Assert.True(TileMapComponent.IsAxisAlignedWorldMatrix(map.WorldMatrixWithScale));
        AssertClose(Vector3.One, map.Scale);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(90f)]
    public void UnderAParentOfZeroScaleOnOneAxis_TheCrushedAxisIsLeftAsItIs(float degrees)
    {
        var child = Chain(Part(new Vector3(0f, 1f, 1f)), Part(new Vector3(4f), degrees));
        var crushedX = degrees == 0f;
        AssertClose(crushedX ? new Vector3(0f, 4f, 4f) : new Vector3(4f, 0f, 4f), child.Scale);

        child.Scale = child.Scale;

        AssertClose(new Vector3(4f), child.LocalScale);

        child.Scale = new Vector3(2f);

        AssertClose(crushedX ? new Vector3(4f, 2f, 2f) : new Vector3(2f, 4f, 2f), child.LocalScale);
    }

    [Fact]
    public void UnderAParentOfZeroScale_NothingIsReadOrWrittenButFiniteValues()
    {
        var child = Chain(Part(Vector3.Zero), Part(new Vector3(4f), 45f));

        AssertClose(Vector3.Zero, child.Scale);

        child.Scale = new Vector3(2f);

        Assert.Equal(new Vector3(4f), child.LocalScale);
    }

    [Fact]
    public void UnderAVerySmallParent_TheScaleIsStillWritten()
    {
        var child = Chain(Part(new Vector3(5e-5f, 1e-4f, 5e-5f)), Part(Vector3.One));

        child.Scale = new Vector3(1f, 2f, 3f);

        AssertClose(new Vector3(1f, 2f, 3f), child.Scale);
    }

    [Fact]
    public void RestoringWhatTheGizmoCaptured_LeavesTheLocalScale()
    {
        foreach (var parentScale in new[] { new Vector3(0f, 1f, 1f), new Vector3(-2f, 1f, 1f) })
        {
            var child = Chain(Part(parentScale), Part(new Vector3(4f, 5f, 6f), 30f));
            ITransformableObject adapter = child;

            adapter.Scale = adapter.Scale;

            AssertClose(new Vector3(4f, 5f, 6f), child.LocalScale);
        }
    }

    [Fact]
    public void GrowingAnAxisByTheGizmo_GrowsItsDrawnSizeByThatMuch()
    {
        var child = Chain(Part(new Vector3(2f, 1f, 1f)), Part(Vector3.One, 90f));
        ITransformableObject adapter = child;

        adapter.Scale += new Vector3(1f, 0f, 0f);

        AssertClose(new Vector3(2f, 2f, 1f), DrawnSize(child));
    }

    [Fact]
    public void ReadingAndWritingAScaleUnderParents_AllocatesNothing()
    {
        var leaf = Chain(Part(new Vector3(-2f, 1f, 1f)), Part(new Vector3(1f, 3f, 1f), 90f), Part(Vector3.One, 30f));
        leaf.Scale = leaf.Scale;

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            leaf.Scale = leaf.Scale;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void WithoutAnAttachment_AnUnturnedChainGivesTheExactProduct()
    {
        var child = Chain(Part(new Vector3(-2f, 3f, 0.1f), 30f), Part(new Vector3(0.3f, 5f, 6f)));

        Assert.Equal(new Vector3(0.3f, 5f, 6f) * new Vector3(-2f, 3f, 0.1f), child.Scale);
    }

    // ---- Under a bone attachment (ADR-0547) ------------------------------------------------------------------

    [Theory]
    [InlineData(ParentKind.Component, true, 2f)]
    [InlineData(ParentKind.Component, false, 1f)]
    [InlineData(ParentKind.Entity, true, 2f)]
    [InlineData(ParentKind.Entity, false, 1f)]
    public void TheScaleOfTheBone_CountsWhenItIsFollowed(ParentKind kind, bool followScale, float expected)
    {
        var (_, attachment, child) = Held(kind, Vector3.One, new BoneAttachmentComponent { FollowScale = followScale }, new Vector3(2f));

        AssertClose(new Vector3(expected), attachment.Scale);
        AssertClose(new Vector3(expected), child.Scale);
        AssertClose(DrawnSize(attachment), attachment.Scale);
        AssertClose(DrawnSize(child), child.Scale);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void UnderAnAttachment_TheScaleIsTheDrawnSize_AndAWrittenOneReadsBack(bool absoluteRotation, bool absoluteScale, bool followRotation)
    {
        var (mesh, attachment, child) = Held(ParentKind.Entity, new Vector3(2f, 1f, 0.5f), new BoneAttachmentComponent
        {
            AbsoluteRotation = absoluteRotation, AbsoluteScale = absoluteScale, FollowRotation = followRotation,
            LocalScale = new Vector3(1f, 3f, 1.5f), LocalOrientation = AroundZ(20f),
        }, new Vector3(2f, 1f, 3f));
        mesh.LocalOrientation = AroundZ(40f);
        child.LocalOrientation = AroundZ(70f);

        // The child first: the mirror written into the attachment then changes the sign of the child.
        foreach (var component in new SceneComponent[] { child, attachment })
        {
            AssertClose(DrawnSize(component), component.Scale);

            component.Scale = new Vector3(5f, -6f, 7f);

            AssertClose(new Vector3(5f, -6f, 7f), component.Scale);
            AssertClose(new Vector3(5f, 6f, 7f), DrawnSize(component));
        }
    }

    [Theory]
    [InlineData(ParentKind.Component)]
    [InlineData(ParentKind.Entity)]
    public void AWorldScale_HoldsForTheAttachmentAndForWhatIsUnderIt(ParentKind kind)
    {
        var (mesh, attachment, child) = Held(kind, new Vector3(0.01f), new BoneAttachmentComponent { AbsoluteScale = true }, new Vector3(2f));

        Assert.Equal(Vector3.One, attachment.Scale);
        AssertClose(Vector3.One, child.Scale);

        attachment.Scale = new Vector3(-0.5f, 4f, 1.25f);
        Assert.Equal(new Vector3(-0.5f, 4f, 1.25f), attachment.LocalScale);
        Assert.Equal(new Vector3(-0.5f, 4f, 1.25f), attachment.Scale);
        AssertClose(new Vector3(-0.5f, 4f, 1.25f), child.Scale);

        // The scale above does not enter it, even a zero one.
        mesh.LocalScale = Vector3.Zero;
        attachment.Scale = new Vector3(3f);
        Assert.Equal(new Vector3(3f), attachment.LocalScale);
        AssertClose(new Vector3(3f), child.Scale);
    }

    // The mirrors that reach what is under the attachment are those of its matrix: a world scale or a world rotation cuts those
    // above it, and a world rotation alone drops that of the attachment too.
    [Theory]
    [InlineData(false, false, 1f, -1f, -1f)]
    [InlineData(false, false, -1f, 1f, 1f)]
    [InlineData(true, false, 1f, 1f, 1f)]
    [InlineData(true, false, -1f, -1f, 1f)]
    [InlineData(false, true, 1f, 1f, 1f)]
    [InlineData(false, true, -1f, -1f, -1f)]
    [InlineData(true, true, 1f, 1f, 1f)]
    [InlineData(true, true, -1f, -1f, -1f)]
    public void UnderAMirroredMesh_TheSignIsTheOneTheMatrixCarries(bool absoluteRotation, bool absoluteScale, float own,
        float attachmentSign, float childSign)
    {
        var (_, attachment, child) = Held(ParentKind.Entity, new Vector3(-1f, 1f, 1f), new BoneAttachmentComponent
        {
            AbsoluteRotation = absoluteRotation, AbsoluteScale = absoluteScale, LocalScale = new Vector3(own, 1f, 1f),
        });

        AssertClose(new Vector3(attachmentSign, 1f, 1f), attachment.Scale);
        AssertClose(new Vector3(childSign, 1f, 1f), child.Scale);
        Assert.Equal(MathF.Sign(child.WorldMatrixWithScale.Determinant()), MathF.Sign(childSign));
    }

    [Fact]
    public void ANegativeScaleOfTheBone_CountsForTheSize_NotForTheSign()
    {
        var (_, attachment, child) = Held(ParentKind.Component, Vector3.One, new BoneAttachmentComponent(), new Vector3(-2f, 1f, 1f));

        AssertClose(new Vector3(2f, 1f, 1f), attachment.Scale);
        AssertClose(new Vector3(2f, 1f, 1f), child.Scale);
    }

    [Fact]
    public void UnderAFlatBone_TheCrushedAxisIsLeftAsItIs()
    {
        var (_, _, child) = Held(ParentKind.Component, Vector3.One, new BoneAttachmentComponent(), new Vector3(0f, 1f, 2f));
        child.LocalScale = new Vector3(4f);

        AssertClose(new Vector3(0f, 4f, 8f), child.Scale);

        child.Scale = new Vector3(6f);

        AssertClose(new Vector3(4f, 6f, 3f), child.LocalScale);
    }

    [Fact]
    public void ReadingAndWritingAScaleUnderAnAttachment_AllocatesNothing()
    {
        var (_, attachment, child) = Held(ParentKind.Entity, new Vector3(2f, 1f, 1f), new BoneAttachmentComponent(), new Vector3(2f));
        child.Scale = child.Scale;
        attachment.AbsoluteRotation = true;
        child.Scale = child.Scale;
        attachment.FollowRotation = false;
        child.Scale = child.Scale;

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            attachment.AbsoluteRotation = (i & 1) == 0;
            attachment.AbsoluteScale = (i & 2) == 0;
            attachment.FollowRotation = (i & 4) == 0;
            attachment.Scale = attachment.Scale;
            child.Scale = child.Scale;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>A child of scale one held by the hand of a mesh at the end of its clip: the hand is moved and turned.</summary>
    private static (SkinnedMeshComponent Mesh, BoneAttachmentComponent Attachment, TransformComponent Child) Held(ParentKind kind,
        Vector3 meshScale, BoneAttachmentComponent attachment, Vector3? boneScale = null)
    {
        var world = CasaEngine.Tests.Application.EntityLeavesWorldDetachTests.CreateWorld();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(boneScale), LocalScale = meshScale };
        attachment.Name = "Grip";
        attachment.BoneName = BoneAttachmentTestRig.HandBone;
        mesh.AddChildComponent(attachment);
        var actor = new Entity { Name = "Actor", RootComponent = mesh };
        var child = new TransformComponent();
        if (kind == ParentKind.Component)
        {
            attachment.AddChildComponent(child);
        }
        else
        {
            actor.AddChild(new Entity { Name = "Held", RootComponent = child, ParentAttachmentName = "Grip" });
        }

        world.AddEntity(actor);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(BoneAttachmentTestRig.ClipName, false));
        world.Update(1f);
        _ = attachment.WorldMatrixWithScale;
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        return (mesh, attachment, child);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, got {actual}.");
}
