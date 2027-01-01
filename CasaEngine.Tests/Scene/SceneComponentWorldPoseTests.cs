using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The world pose of a scene component goes through one spatial parent: its parent component, else the root of the parent
/// entity (ADR-0432).
/// </summary>
public class SceneComponentWorldPoseTests
{
    private sealed record Rig(SceneComponent ParentRoot, SceneComponent ChildRoot, SceneComponent Leaf, SceneComponent[] Chain);

    // A child entity under a parent entity; the leaf stands one or two component levels under the child root.
    private static Rig CreateRig(int levels)
    {
        var parentRoot = new TransformComponent
        {
            LocalPosition = new Vector3(10f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2),
            LocalScale = new Vector3(2f, 2f, 2f),
        };
        var childRoot = new TransformComponent { LocalPosition = new Vector3(0f, 5f, 0f), LocalScale = new Vector3(3f, 3f, 3f) };
        var parentEntity = new Entity { RootComponent = parentRoot };
        var childEntity = new Entity { RootComponent = childRoot };
        parentEntity.AddChild(childEntity);

        SceneComponent leaf = childRoot;
        var chain = new List<SceneComponent> { parentRoot, childRoot };
        for (int i = 0; i < levels; i++)
        {
            var next = new TransformComponent { LocalPosition = new Vector3(1f, 0f, i), LocalScale = new Vector3(1f, 4f, 1f) };
            leaf.AddChildComponent(next);
            leaf = next;
            chain.Add(next);
        }

        chain.Reverse();
        return new Rig(parentRoot, childRoot, leaf, chain.ToArray());
    }

    private static Matrix Compose(SceneComponent[] chain, Func<SceneComponent, Matrix> local)
    {
        var world = Matrix.Identity;
        foreach (var component in chain)
        {
            world *= local(component);
        }

        return world;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheWorldMatrices_ApplyTheParentEntityOnce(int levels)
    {
        var rig = CreateRig(levels);

        AssertClose(Compose(rig.Chain, c => c.LocalTransform.LocalMatrixWithScale), rig.Leaf.WorldMatrixWithScale);
        AssertClose(Compose(rig.Chain, c => c.LocalTransform.LocalMatrixNoScale), rig.Leaf.WorldMatrixNoScale);
        AssertClose(
            Compose(rig.Chain, c => c == rig.Leaf ? c.LocalTransform.LocalMatrixWithScale : c.LocalTransform.LocalMatrixNoScale),
            rig.Leaf.WorldMatrixNoParentScale);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheOrientation_AppliesTheParentEntityOnce_UnderAParentComponent(int levels)
    {
        var rig = CreateRig(levels);
        rig.ChildRoot.LocalOrientation = AroundX;
        rig.Leaf.LocalOrientation = AroundY;

        AssertClose(Matrix.CreateFromQuaternion(rig.Leaf.Orientation),
            Compose(rig.Chain, c => Matrix.CreateFromQuaternion(c.LocalOrientation)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void PositionAndScale_ApplyTheParentEntityOnce(int levels)
    {
        var rig = CreateRig(levels);
        var scale = Vector3.One;
        foreach (var component in rig.Chain)
        {
            scale *= component.LocalScale;
        }

        AssertClose(Compose(rig.Chain, c => c.LocalTransform.LocalMatrixWithScale).Translation, rig.Leaf.Position);
        // Without a turned child under an uneven parent, the stretch of each axis is the product of the scales.
        AssertClose(scale, rig.Leaf.Scale);
    }

    private static readonly Quaternion AroundZ = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);

    private static (TransformComponent Parent, TransformComponent Child) CreatePlaced(Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var parent = new TransformComponent { LocalPosition = position, LocalOrientation = rotation, LocalScale = scale };
        var child = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) };
        _ = new Entity { RootComponent = parent };
        parent.AddChildComponent(child);
        return (parent, child);
    }

    [Fact]
    public void APositionUnderATurnedParent_IsTurned()
    {
        var (_, child) = CreatePlaced(new Vector3(100f, 0f, 0f), AroundZ, Vector3.One);

        AssertClose(new Vector3(100f, 10f, 0f), child.Position);
    }

    [Fact]
    public void APositionUnderAScaledParent_IsWhereTheChildIsDrawn()
    {
        var (_, child) = CreatePlaced(Vector3.Zero, Quaternion.Identity, new Vector3(3f));

        AssertClose(new Vector3(30f, 0f, 0f), child.Position);
        AssertClose(child.WorldMatrixWithScale.Translation, child.Position);
    }

    [Fact]
    public void APositionWrittenUnderATurnedAndScaledParent_IsReadBack()
    {
        var (_, child) = CreatePlaced(new Vector3(1f, 2f, 3f), AroundX * AroundZ, new Vector3(3f, 1f, 0.5f));
        var written = new Vector3(-4f, 7f, 2f);

        child.Position = written;

        AssertClose(written, child.Position);
    }

    [Fact]
    public void APositionWrittenUnderAParentOfZeroScale_ChangesNothing()
    {
        var (_, child) = CreatePlaced(new Vector3(1f, 2f, 3f), AroundZ, Vector3.Zero);

        child.Position = new Vector3(5f, 5f, 5f);

        Assert.Equal(new Vector3(10f, 0f, 0f), child.LocalPosition);
    }

    [Fact]
    public void ThePosition_IsTheSameInAndOutOfTheRenderInterpolationScope()
    {
        var (parent, child) = CreatePlaced(new Vector3(1f, 2f, 3f), AroundZ, new Vector3(3f));
        var clock = new RenderInterpolationClock(1f / 60f);
        parent.AttachRenderInterpolation(clock);
        var logical = child.Position;
        var drawn = Vector3.Zero;

        clock.Commit();
        clock.OpenRenderScope();
        try
        {
            drawn = child.Position;
        }
        finally
        {
            clock.CloseRenderScope();
        }

        AssertClose(logical, drawn);
    }

    [Fact]
    public void ReadingAndWritingAPositionUnderAParent_AllocatesNothing()
    {
        var (_, child) = CreatePlaced(new Vector3(1f, 2f, 3f), AroundZ, new Vector3(3f));
        child.Position += Vector3.Zero;

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            child.Position = child.Position;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void APositionAndAScaleThatAreWritten_AreReadBack(int levels)
    {
        var rig = CreateRig(levels);

        rig.Leaf.Position = new Vector3(3f, -2f, 7f);
        rig.Leaf.Scale = new Vector3(12f, 6f, 24f);

        AssertClose(new Vector3(3f, -2f, 7f), rig.Leaf.Position);
        AssertClose(new Vector3(12f, 6f, 24f), rig.Leaf.Scale);
    }

    [Fact]
    public void WithoutAParent_TheWorldPoseIsTheLocalPose_ToTheBit()
    {
        var component = new TransformComponent
        {
            LocalPosition = new Vector3(0.1f, 0.2f, 0.3f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, 0.5f, 0.7f),
            LocalScale = new Vector3(1.1f, 2.2f, 3.3f),
        };
        _ = new Entity { RootComponent = component };

        Assert.Equal(component.LocalPosition, component.Position);
        Assert.Equal(component.LocalOrientation, component.Orientation);
        Assert.Equal(component.LocalScale, component.Scale);
        Assert.Equal(component.LocalTransform.LocalMatrixWithScale, component.WorldMatrixWithScale);
        Assert.Equal(component.LocalTransform.LocalMatrixNoScale, component.WorldMatrixNoScale);
        Assert.Equal(component.LocalTransform.LocalMatrixWithScale, component.WorldMatrixNoParentScale);
    }

    public enum ParentKind { Component, Entity }

    // A leaf under a turned parent, either a parent component or the root of a parent entity.
    private static (SceneComponent Parent, T Child) CreateTurnedPair<T>(ParentKind kind, Quaternion parentRotation, Quaternion childRotation)
        where T : SceneComponent, new()
    {
        var parent = new TransformComponent { LocalOrientation = parentRotation };
        var child = new T { LocalOrientation = childRotation };
        var parentEntity = new Entity { RootComponent = parent };
        if (kind == ParentKind.Component)
        {
            parent.AddChildComponent(child);
        }
        else
        {
            parentEntity.AddChild(new Entity { RootComponent = child });
        }

        return (parent, child);
    }

    private static readonly Quaternion AroundX = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f);
    private static readonly Quaternion AroundY = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);

    [Theory]
    [InlineData(ParentKind.Component)]
    [InlineData(ParentKind.Entity)]
    public void TheOrientationOfATurnedChildOfAParentThatIsNotTurned_IsItsOwn(ParentKind kind)
    {
        var (_, child) = CreateTurnedPair<TransformComponent>(kind, Quaternion.Identity, AroundY);

        AssertSameRotation(AroundY, child.Orientation);
    }

    [Theory]
    [InlineData(ParentKind.Component)]
    [InlineData(ParentKind.Entity)]
    public void TheOrientation_IsTheRotationOfTheWorldMatrix(ParentKind kind)
    {
        var (_, child) = CreateTurnedPair<TransformComponent>(kind, AroundX, AroundY);
        var world = child.WorldMatrixNoScale;

        var orientation = child.Orientation;

        Assert.Equal(1f, orientation.Length(), 3);
        AssertClose(world, Matrix.CreateFromQuaternion(orientation));
        AssertClose(world.Forward, child.Forward);
        AssertClose(world.Up, child.Up);
    }

    [Theory]
    [InlineData(ParentKind.Component)]
    [InlineData(ParentKind.Entity)]
    public void AnOrientationThatIsWritten_IsReadBack(ParentKind kind)
    {
        var (_, child) = CreateTurnedPair<TransformComponent>(kind, AroundX, AroundY);
        var written = Quaternion.CreateFromYawPitchRoll(0.3f, -0.4f, 1.1f);

        child.Orientation = written;

        AssertSameRotation(written, child.Orientation);
        Assert.Equal(1f, child.LocalOrientation.Length(), 3);
        AssertClose(Matrix.CreateFromQuaternion(written), child.WorldMatrixNoScale);
    }

    [Fact]
    public void TheDirectionOfASpotLightUnderATurnedParent_IsTheForwardOfItsWorldMatrix()
    {
        var (_, light) = CreateTurnedPair<LightComponent>(ParentKind.Entity, AroundX, AroundY);
        light.Type = LightType.Spot;

        AssertClose(light.WorldMatrixNoScale.Forward, light.Direction);
    }

    [Theory]
    [InlineData(ParentKind.Component)]
    [InlineData(ParentKind.Entity)]
    public void RestoringWhatTheGizmoCaptured_LeavesTheLocalRotation(ParentKind kind)
    {
        var (_, child) = CreateTurnedPair<TransformComponent>(kind, AroundX, AroundY);
        ITransformableObject adapter = child;
        var captured = adapter.Orientation;

        adapter.Orientation = captured;

        AssertSameRotation(AroundY, child.LocalOrientation);
        AssertClose(Matrix.CreateFromQuaternion(AroundY) * Matrix.CreateFromQuaternion(AroundX), Matrix.CreateFromQuaternion(captured));
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
        => AssertClose(Matrix.CreateFromQuaternion(expected), Matrix.CreateFromQuaternion(actual));

    private static void AssertClose(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"Expected {expected}, got {actual}.");

    private static void AssertClose(Matrix expected, Matrix actual)
    {
        Matrix difference = expected - actual;
        float largest = 0f;
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                largest = MathF.Max(largest, MathF.Abs(difference[row, column]));
            }
        }

        Assert.True(largest < 1e-3f, $"Expected {expected}, got {actual}.");
    }
}
