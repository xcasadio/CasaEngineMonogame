using CasaEngine.EditorServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0448 for a collision component: its own scale sizes its bodies without its sign, a negative axis mirrors the pose of
/// its fixtures, and a scale of zero on an axis gives no body until the axis has a size again.
/// </summary>
public class ScaledCollisionComponentTests
{
    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = Application.EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
            typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(World, Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }

        public CollisionComponent Enter(PhysicsType type, Vector3 scale, Vector3 offset, float degrees)
        {
            var component = new CollisionComponent { LocalScale = scale };
            component.PhysicsDefinition.PhysicsType = type;
            component.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(4f, 2f, 1f) })
            {
                LocalPosition = offset,
                LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees)),
            });
            var entity = new Entity { Name = "body", RootComponent = component };
            EditorWorldEditingService.AddEntityReference(World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
            return component;
        }

        public void Dispose() => Physics.Dispose();
    }

    [Theory]
    [InlineData(PhysicsType.Static)]
    [InlineData(PhysicsType.Kinetic)]
    [InlineData(PhysicsType.Dynamic)]
    public void AMirroredComponent_HasTheBodyOfItsMirroredFixture(PhysicsType type)
    {
        foreach (var (x, y) in new[] { (-2f, 3f), (2f, -3f), (-2f, -3f) })
        {
            using var rig = new Rig();
            var component = rig.Enter(type, new Vector3(x, y, 1f), new Vector3(10f, 5f, 0f), 30f);
            using var referenceRig = new Rig();
            var reference = referenceRig.Enter(type, new Vector3(2f, 3f, 1f),
                new Vector3(10f * MathF.Sign(x), 5f * MathF.Sign(y), 0f), 30f * MathF.Sign(x) * MathF.Sign(y));

            var expected = Assert.Single(reference.Bodies).GetFixtureLocalTransform(0);
            var actual = Assert.Single(component.Bodies).GetFixtureLocalTransform(0);

            Assert.Equal(expected.Translation, actual.Translation);
            Assert.True(Vector3.Distance(expected.Right, actual.Right) < 1e-4f, $"{x} {y}: {expected.Right} / {actual.Right}");
            Assert.True(Vector3.Distance(expected.Up, actual.Up) < 1e-4f, $"{x} {y}: {expected.Up} / {actual.Up}");
        }
    }

    [Theory]
    [InlineData(PhysicsType.Static)]
    [InlineData(PhysicsType.Kinetic)]
    [InlineData(PhysicsType.Dynamic)]
    public void AComponentOfNoSize_HasNoBodyUntilItHasASize(PhysicsType type)
    {
        using var rig = new Rig();
        var component = rig.Enter(type, new Vector3(0f, 1f, 1f), Vector3.Zero, 0f);

        component.Update(1f / 60f);

        Assert.Empty(component.Bodies);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        component.LocalScale = Vector3.One;
        component.Update(1f / 60f);
        component.Update(1f / 60f);

        Assert.Single(component.Bodies);
    }

    [Fact]
    public void ADisabledComponentOfNoSize_GetsNoBody()
    {
        using var rig = new Rig();
        var component = rig.Enter(PhysicsType.Static, new Vector3(1f, 0f, 1f), Vector3.Zero, 0f);
        component.Owner.IsEnabled = false;

        component.LocalScale = Vector3.One;
        component.Update(1f / 60f);

        Assert.Empty(component.Bodies);
    }

    // ADR-0448: a mirror S turns a pose R into S R S, whatever the axis the fixture is turned around.
    [Fact]
    public void AMirroredFixture_HasTheMirrorOfItsOffsetAndOfItsTurnAroundAnyAxis()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 2f, 3f)), MathHelper.ToRadians(40f));
        var offset = new Vector3(10f, 5f, 2f);
        var fixture = new ColliderFixture(new Box()) { LocalPosition = offset, LocalRotation = turn };

        foreach (var x in new[] { 1f, -1f })
        foreach (var y in new[] { 1f, -1f })
        foreach (var z in new[] { 1f, -1f })
        {
            var mirrored = fixture.Mirrored(x, y, z);

            var mirror = Matrix.CreateScale(x, y, z);
            var expected = mirror * Matrix.CreateFromQuaternion(turn) * mirror;
            var actual = Matrix.CreateFromQuaternion(mirrored.LocalRotation);
            Assert.Equal(offset * new Vector3(x, y, z), mirrored.LocalPosition);
            Assert.True(Vector3.Distance(expected.Right, actual.Right) < 1e-5f, $"{x} {y} {z}: {expected.Right} / {actual.Right}");
            Assert.True(Vector3.Distance(expected.Up, actual.Up) < 1e-5f, $"{x} {y} {z}: {expected.Up} / {actual.Up}");
            Assert.True(Vector3.Distance(expected.Backward, actual.Backward) < 1e-5f,
                $"{x} {y} {z}: {expected.Backward} / {actual.Backward}");
        }
    }
}
