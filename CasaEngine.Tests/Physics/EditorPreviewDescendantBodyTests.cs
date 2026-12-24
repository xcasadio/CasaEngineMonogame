using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// In the editor preview, where nothing updates the physics components, the bodies and the boxes of the descendants of a
/// component follow every change of its transform (ADR-0442).
/// </summary>
public sealed class EditorPreviewDescendantBodyTests
{
    private sealed class Scene : IDisposable
    {
        private readonly PhysicsWorld _physics = new(useExternalViewManagement: true);

        public Scene(GameplayExecutionPolicy policy)
        {
            World = EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = policy;
            typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
                .SetValue(World, _physics);

            // A body on a child component, on a child entity, on a component of that child and on a grandchild entity.
            Root = new TransformComponent { LocalPosition = new Vector3(1f, 0f, 0f) };
            var parent = new Entity { Name = "parent", RootComponent = Root };
            var component = CreateBody(new Vector3(0f, 2f, 0f));
            Root.AddChildComponent(component);

            var childRoot = CreateBody(new Vector3(2f, 0f, 0f));
            var child = new Entity { Name = "child", RootComponent = childRoot };
            parent.AddChild(child);
            var childComponent = CreateBody(new Vector3(0f, 0f, 3f));
            childRoot.AddChildComponent(childComponent);

            var grandchildRoot = CreateBody(new Vector3(0f, 4f, 0f));
            child.AddChild(new Entity { Name = "grandchild", RootComponent = grandchildRoot });

            World.AddEntity(parent);
            World.Update(1f / 60f);
            Bodies = [component, childRoot, childComponent, grandchildRoot];
            foreach (var body in Bodies)
            {
                Assert.Single(body.Bodies);
                // The box is cached from here.
                body.GetBoundingBox();
            }
        }

        public World World { get; }

        public SceneComponent Root { get; }

        public CollisionComponent[] Bodies { get; }

        public void Dispose() => _physics.Dispose();

        private static CollisionComponent CreateBody(Vector3 position)
        {
            var body = new CollisionComponent { LocalPosition = position };
            body.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
            body.PhysicsDefinition.PhysicsType = PhysicsType.Static;
            body.PhysicsDefinition.Mass = 0f;
            return body;
        }
    }

    public enum Change
    {
        Position,
        Orientation,
        Scale,
    }

    private static void Apply(SceneComponent component, Change change)
    {
        switch (change)
        {
            case Change.Position:
                component.LocalPosition += new Vector3(5f, -3f, 2f);
                break;
            case Change.Orientation:
                component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f);
                break;
            default:
                component.LocalScale = new Vector3(3f);
                break;
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"Expected {expected}, got {actual}.");

    [Theory]
    [InlineData(Change.Position)]
    [InlineData(Change.Orientation)]
    [InlineData(Change.Scale)]
    public void TheBodiesAndBoxesOfTheDescendants_FollowAtOnce(Change change)
    {
        using var scene = new Scene(GameplayExecutionPolicies.EditorPreview);
        var before = Array.ConvertAll(scene.Bodies, body => body.Bodies[0].WorldTransform.Translation);

        Apply(scene.Root, change);

        for (int index = 0; index < scene.Bodies.Length; index++)
        {
            var body = scene.Bodies[index];
            var drawn = body.WorldMatrixWithScale.Translation;
            Assert.NotEqual(before[index], drawn);
            AssertNear(drawn, body.Bodies[0].WorldTransform.Translation);
            var box = body.BoundingBox;
            AssertNear(drawn, (box.Min + box.Max) / 2f);
        }
    }

    [Fact]
    public void ADraggedParent_AllocatesNothing()
    {
        using var scene = new Scene(GameplayExecutionPolicies.EditorPreview);
        for (int step = 0; step < 10; step++)
        {
            scene.Root.LocalPosition += Vector3.UnitX;
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 100; step++)
        {
            scene.Root.LocalPosition += Vector3.UnitX;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void WhereThePhysicsComponentsAreUpdated_TheParentDoesNotWriteTheBodies()
    {
        using var scene = new Scene(GameplayExecutionPolicies.Runtime);
        var before = scene.Bodies[1].Bodies[0].WorldTransform.Translation;

        Apply(scene.Root, Change.Position);

        Assert.Equal(before, scene.Bodies[1].Bodies[0].WorldTransform.Translation);
    }
}
