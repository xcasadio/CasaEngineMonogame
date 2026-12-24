using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The world pose of a scene component goes through one spatial parent: its parent component, else the root of the parent
/// entity (ADR-0430).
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
    public void PositionAndScale_ApplyTheParentEntityOnce(int levels)
    {
        var rig = CreateRig(levels);
        var position = Vector3.Zero;
        var scale = Vector3.One;
        foreach (var component in rig.Chain)
        {
            position += component.LocalPosition;
            scale *= component.LocalScale;
        }

        Assert.Equal(position, rig.Leaf.Position);
        Assert.Equal(scale, rig.Leaf.Scale);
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
