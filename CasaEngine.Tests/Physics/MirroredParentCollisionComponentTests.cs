using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Under a mirroring parent, the body of a collision component is where its drawn matrix puts its fixtures: their offset and
/// their turn are mirrored by the parents too, and the body does not turn the other way (ADR-0460).
/// </summary>
public sealed class MirroredParentCollisionComponentTests
{
    private const float Step = 1f / 60f;
    private static readonly Vector3 Offset = new(10f, 5f, 2f);
    private static readonly Quaternion FixtureTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(30f));

    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
            typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
                .SetValue(World, Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }

        public void Dispose() => Physics.Dispose();
    }

    private sealed record Placed(Entity Parent, SceneComponent Root, CollisionComponent Component);

    // A parent entity, under it an entity whose root holds the collision component.
    private static Placed Enter(Rig rig, PhysicsType type, Vector3 parentScale, float parentTurn, Vector3? ownScale = null,
        float turn = 0.5f)
    {
        var component = new CollisionComponent
        {
            LocalScale = ownScale ?? Vector3.One,
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn),
        };
        component.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(8f, 2f, 1f) })
        {
            LocalPosition = Offset,
            LocalRotation = FixtureTurn,
        });
        component.PhysicsDefinition.PhysicsType = type;
        component.PhysicsDefinition.Mass = 1f;
        component.PhysicsDefinition.ApplyGravity = false;
        var root = new TransformComponent { LocalPosition = new Vector3(3f, 2f, 0f) };
        root.AddChildComponent(component);
        var parent = new Entity
        {
            Name = "parent",
            RootComponent = new TransformComponent
            {
                LocalScale = parentScale,
                LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, parentTurn),
            },
        };
        parent.AddChild(new Entity { Name = "body", RootComponent = root });
        rig.World.AddEntity(parent);
        rig.World.Update(Step);
        Assert.Single(component.Bodies);
        return new Placed(parent, root, component);
    }

    // The fixture of the body is where the drawn matrix of the component puts the authored one, along the same lines. The
    // offset is scaled by the component alone, as the size is.
    private static void AssertOnTheDrawnMatrix(CollisionComponent component)
    {
        var body = component.Bodies[0];
        var fixture = body.GetFixtureLocalTransform(0) * body.WorldTransform;
        var drawn = component.WorldMatrixWithScale;

        var centre = Vector3.Transform(Offset, drawn);
        Assert.True(Vector3.Distance(centre, fixture.Translation) < 1e-3f, $"Centre {fixture.Translation}, drawn {centre}.");
        var authored = Matrix.CreateFromQuaternion(FixtureTurn);
        AssertParallel(Vector3.TransformNormal(authored.Right, drawn), fixture.Right);
        AssertParallel(Vector3.TransformNormal(authored.Up, drawn), fixture.Up);
        AssertParallel(Vector3.TransformNormal(authored.Backward, drawn), fixture.Backward);
    }

    private static void AssertParallel(Vector3 expected, Vector3 actual)
        => Assert.Equal(1f, MathF.Abs(Vector3.Dot(Vector3.Normalize(expected), Vector3.Normalize(actual))), 4);

    public static TheoryData<PhysicsType, float, float, float> Mirrors
    {
        get
        {
            var data = new TheoryData<PhysicsType, float, float, float>();
            foreach (var type in new[] { PhysicsType.Static, PhysicsType.Kinetic, PhysicsType.Dynamic })
            {
                data.Add(type, -1f, 1f, 1f);
                data.Add(type, 1f, -1f, 1f);
                data.Add(type, -1f, -1f, 1f);
                data.Add(type, 1f, 1f, -1f);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Mirrors))]
    public void UnderAMirroringParent_TheBodyIsOnTheDrawnMatrix(PhysicsType type, float x, float y, float z)
    {
        foreach (var parentTurn in new[] { 0f, 0.3f })
        foreach (var ownScale in new[] { Vector3.One, new Vector3(-1f, 1f, 1f) })
        {
            using var rig = new Rig();
            var placed = Enter(rig, type, new Vector3(x, y, z), parentTurn, ownScale);

            AssertOnTheDrawnMatrix(placed.Component);
        }
    }

    [Fact]
    public void AParentMirroredInPlay_TakesTheKinematicBodyWithTheImage()
    {
        using var rig = new Rig();
        var placed = Enter(rig, PhysicsType.Kinetic, Vector3.One, 0f);

        placed.Parent.RootComponent!.LocalScale = new Vector3(-1f, 1f, 1f);
        placed.Component.Update(Step);

        var body = placed.Component.Bodies[0];
        var centre = (body.GetFixtureLocalTransform(0) * body.WorldTransform).Translation;
        var drawn = Vector3.Transform(Offset, placed.Component.WorldMatrixWithScale);
        Assert.Equal(drawn.X, centre.X, 3);
        Assert.Equal(drawn.Y, centre.Y, 3);
    }

    [Theory]
    [InlineData(-1f, 1f, 0f)]
    [InlineData(-1f, 1f, 0.3f)]
    [InlineData(1f, -1f, 0.3f)]
    public void ADynamicBodyTurnedByTheSimulation_TakesItsComponentWithIt(float x, float y, float parentTurn)
    {
        using var rig = new Rig();
        var placed = Enter(rig, PhysicsType.Dynamic, new Vector3(x, y, 1f), parentTurn);
        var body = placed.Component.Bodies[0];
        var pose = body.WorldTransform;
        var position = pose.Translation;
        pose.Translation = Vector3.Zero;
        pose *= Matrix.CreateRotationZ(0.2f);
        pose.Translation = position + new Vector3(1f, 2f, 0f);
        body.WorldTransform = pose;

        placed.Component.Update(Step);

        AssertOnTheDrawnMatrix(placed.Component);
    }

    [Fact]
    public void ADynamicBodyAtRestUnderAMirroringParent_DoesNotDrift_AndItsWriteBackAllocatesNothing()
    {
        using var rig = new Rig();
        var placed = Enter(rig, PhysicsType.Dynamic, new Vector3(-1f, 1f, 1f), 0.3f);
        var start = placed.Component.Bodies[0].WorldTransform;
        for (var i = 0; i < 300; i++)
        {
            rig.Physics.Update(Step);
            rig.World.Update(Step);
        }

        Assert.True(Vector3.Distance(start.Translation, placed.Component.Bodies[0].WorldTransform.Translation) < 1e-3f);
        AssertOnTheDrawnMatrix(placed.Component);

        placed.Component.Update(Step);
        long before = AllocationWindow.Start();
        for (var i = 0; i < 100; i++)
        {
            placed.Component.Update(Step);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
