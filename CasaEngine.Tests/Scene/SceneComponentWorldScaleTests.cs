using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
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
            var adapter = new GizmoTransformableAdapter(child);

            adapter.Scale = adapter.Scale;

            AssertClose(new Vector3(4f, 5f, 6f), child.LocalScale);
        }
    }

    [Fact]
    public void GrowingAnAxisByTheGizmo_GrowsItsDrawnSizeByThatMuch()
    {
        var child = Chain(Part(new Vector3(2f, 1f, 1f)), Part(Vector3.One, 90f));
        var adapter = new GizmoTransformableAdapter(child);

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

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, got {actual}.");
}
