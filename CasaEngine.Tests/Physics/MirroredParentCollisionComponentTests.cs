using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Under a mirroring parent, the body of a collision component is where its drawn matrix puts its fixtures: their offset and
/// their turn are mirrored by the parents too, and the body does not turn the other way (ADR-0461).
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
        => AssertOnTheDrawnMatrix(component, Offset);

    private static void AssertOnTheDrawnMatrix(CollisionComponent component, Vector3 offset)
        => AssertOnTheDrawnMatrix(component, offset, FixtureTurn);

    private static void AssertOnTheDrawnMatrix(CollisionComponent component, Vector3 offset, Quaternion fixtureTurn)
    {
        var body = component.Bodies[0];
        var fixture = body.GetFixtureLocalTransform(0) * body.WorldTransform;
        var drawn = component.WorldMatrixWithScale;

        var centre = Vector3.Transform(offset, drawn);
        Assert.True(Vector3.Distance(centre, fixture.Translation) < 1e-3f, $"Centre {fixture.Translation}, drawn {centre}.");
        var authored = Matrix.CreateFromQuaternion(fixtureTurn);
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

    [Theory]
    [InlineData(PhysicsType.Static)]
    [InlineData(PhysicsType.Kinetic)]
    public void AParentMirroredInPlay_TakesTheBodyWithTheImage_AndSettingItBackToo(PhysicsType type)
    {
        using var rig = new Rig();
        var placed = Enter(rig, type, Vector3.One, 0f);

        foreach (var scale in new[] { new Vector3(-1f, 1f, 1f), Vector3.One, new Vector3(1f, -1f, 1f) })
        {
            placed.Parent.RootComponent!.LocalScale = scale;
            placed.Component.Update(Step);

            Assert.Single(placed.Component.Bodies);
            AssertOnTheDrawnMatrix(placed.Component);
        }
    }

    // A body at rest is written back the pose it was built from, under parents scaled unevenly too: rebuilding it does not
    // turn its entity.
    [Theory]
    [InlineData(-3f, 1f, 0f, 0f)]
    [InlineData(-1f, 2f, 0f, 0f)]
    [InlineData(-3f, 1f, 0.3f, 0.2f)]
    [InlineData(2f, -1f, 0.3f, 0.2f)]
    public void ADynamicBodyUnderAnUnevenMirroringParent_RebuiltManyTimes_DoesNotTurnItsEntity(float x, float y,
        float parentTurn, float rootTurn)
    {
        using var rig = new Rig();
        var placed = Enter(rig, PhysicsType.Dynamic, new Vector3(x, y, 1f), parentTurn);
        var authored = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rootTurn);
        placed.Root.LocalOrientation = authored;
        var position = placed.Root.LocalPosition;

        for (var i = 0; i < 4; i++)
        {
            placed.Component.Owner.IsEnabled = false;
            rig.World.Update(Step);
            placed.Component.Owner.IsEnabled = true;
            rig.World.Update(Step);
            rig.Physics.Update(Step);
            rig.World.Update(Step);
        }

        AssertSameTurn(authored, placed.Root.LocalOrientation);
        Assert.True(Vector3.Distance(position, placed.Root.LocalPosition) < 1e-3f, $"Position {placed.Root.LocalPosition}.");
    }

    private static void AssertSameTurn(Quaternion expected, Quaternion actual)
        => Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 0.99999f, $"Turn {actual}, expected {expected}.");

    private static readonly Vector3 HandOffset = new(1f, 2f, 3f);

    // An entity under the hand of a skinned actor whose mesh is mirrored; its root holds the collision component.
    private static Placed EnterUnderTheHand(Rig rig, PhysicsType type, Vector3 meshScale, bool absoluteScale, bool absoluteRotation)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(), LocalScale = meshScale };
        mesh.AddChildComponent(new BoneAttachmentComponent
        {
            Name = "Grip",
            BoneName = BoneAttachmentTestRig.HandBone,
            AbsoluteScale = absoluteScale,
            AbsoluteRotation = absoluteRotation,
        });
        var component = new CollisionComponent { LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f) };
        component.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(8f, 2f, 1f) })
        {
            LocalPosition = HandOffset,
            LocalRotation = FixtureTurn,
        });
        component.PhysicsDefinition.PhysicsType = type;
        component.PhysicsDefinition.Mass = 1f;
        component.PhysicsDefinition.ApplyGravity = false;
        var root = new TransformComponent { LocalPosition = new Vector3(3f, 2f, 0f) };
        root.AddChildComponent(component);
        var actor = new Entity { Name = "actor", RootComponent = mesh };
        actor.AddChild(new Entity { Name = "held", RootComponent = root, ParentAttachmentName = "Grip" });
        rig.World.AddEntity(actor);
        rig.World.Update(Step);
        rig.World.Update(Step);
        Assert.Single(component.Bodies);
        return new Placed(actor, root, component);
    }

    [Theory]
    // Type, scales of the mesh, absolute scale and absolute rotation of the attachment.
    [InlineData(PhysicsType.Kinetic, -1f, 1f, false, false)]
    [InlineData(PhysicsType.Kinetic, -1f, 1f, true, false)]
    [InlineData(PhysicsType.Kinetic, -1f, 1f, false, true)]
    [InlineData(PhysicsType.Kinetic, -1f, 1f, true, true)]
    [InlineData(PhysicsType.Dynamic, -1f, 1f, false, false)]
    [InlineData(PhysicsType.Dynamic, -1f, 1f, true, false)]
    [InlineData(PhysicsType.Dynamic, -1f, 1f, false, true)]
    [InlineData(PhysicsType.Dynamic, -3f, 1f, false, false)]
    public void UnderABoneAttachmentOfAMirroredMesh_TheBodyIsOnTheDrawnMatrix_AndStays(PhysicsType type, float x, float y,
        bool absoluteScale, bool absoluteRotation)
    {
        using var rig = new Rig();
        var placed = EnterUnderTheHand(rig, type, new Vector3(x, y, 1f), absoluteScale, absoluteRotation);
        for (var i = 0; i < 4; i++)
        {
            placed.Component.Owner.IsEnabled = false;
            rig.World.Update(Step);
            placed.Component.Owner.IsEnabled = true;
            rig.World.Update(Step);
        }

        AssertSameTurn(Quaternion.Identity, placed.Root.LocalOrientation);
        // Uneven scales shear the image: there is no exact box then.
        if (MathF.Abs(x) == 1f)
        {
            AssertOnTheDrawnMatrix(placed.Component, HandOffset);
        }

        if (type == PhysicsType.Dynamic && MathF.Abs(x) == 1f)
        {
            var body = placed.Component.Bodies[0];
            var pose = body.WorldTransform;
            var position = pose.Translation;
            pose.Translation = Vector3.Zero;
            pose *= Matrix.CreateRotationZ(0.2f);
            pose.Translation = position;
            body.WorldTransform = pose;
            placed.Component.Update(Step);

            AssertOnTheDrawnMatrix(placed.Component, HandOffset);
        }
    }

    [Theory]
    [InlineData(PhysicsType.Static)]
    [InlineData(PhysicsType.Kinetic)]
    public void TheUpdateOfAComponentUnderAMirroringParent_AllocatesNothing(PhysicsType type)
    {
        using var rig = new Rig();
        var placed = Enter(rig, type, new Vector3(-1f, 1f, 1f), 0.3f);
        placed.Component.Update(Step);

        long before = AllocationWindow.Start();
        for (var i = 0; i < 100; i++)
        {
            placed.Component.Update(Step);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // Turns about three axes: the write-back reads a quaternion from a matrix at each rebuild, and its error must not grow.
    [Theory]
    [InlineData(-1f, 1f, 1f)]
    [InlineData(1f, -1f, 1f)]
    [InlineData(-3f, 1f, 1f)]
    [InlineData(-1f, 2f, 0.5f)]
    [InlineData(2f, 2f, 2f)]
    public void ADynamicBodyTurnedIn3D_RebuiltFortyTimes_DoesNotTurnItsEntity(float x, float y, float z)
    {
        var random = new Random(20261225);
        Quaternion Turn() => Quaternion.CreateFromYawPitchRoll(Angle(), Angle(), Angle());
        float Angle() => (float)(random.NextDouble() * MathHelper.TwoPi - MathHelper.Pi);

        for (var draw = 0; draw < 40; draw++)
        {
            using var rig = new Rig();
            var placed = Enter(rig, PhysicsType.Dynamic, new Vector3(x, y, z), 0f);
            placed.Component.Owner.IsEnabled = false;
            placed.Parent.RootComponent!.LocalOrientation = Turn();
            placed.Component.LocalOrientation = Turn();
            var authored = Turn();
            placed.Root.LocalOrientation = authored;

            for (var i = 0; i < 50; i++)
            {
                placed.Component.Owner.IsEnabled = false;
                rig.World.Update(Step);
                placed.Component.Owner.IsEnabled = true;
                rig.World.Update(Step);
            }

            var turn = placed.Root.LocalOrientation;
            var dot = MathF.Min(1f, MathF.Abs(Quaternion.Dot(authored, Quaternion.Normalize(turn))));
            var degrees = MathHelper.ToDegrees(2f * MathF.Acos(dot));
            Assert.True(degrees < 0.2f && MathF.Abs(turn.Length() - 1f) < 1e-5f,
                $"Draw {draw}: turned by {degrees} degrees, length {turn.Length()}.");
        }
    }

    private sealed class HitScript : GameplayProxy
    {
        public int Hits;
        public int HitsEnded;
        public Action Ended = () => { };

        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void Draw() { }
        public override void OnHit(Collision collision) => Hits++;

        public override void OnHitEnded(Collision collision)
        {
            HitsEnded++;
            Ended();
        }

        public override void OnBeginPlay(World world) { }
        public override void OnEndPlay(World world) { }
        public override IGameplayProxy Clone() => throw new NotSupportedException();
    }

    // A kinetic component under a mirroring-capable parent, touching another one; its entity records the contacts.
    private static (Placed Placed, HitScript Script) EnterTouching(Rig rig, Vector3 fixturePosition)
    {
        var placed = Enter(rig, PhysicsType.Kinetic, Vector3.One, 0f, turn: 0f);
        placed.Component.DisablePhysics();
        placed.Component.Fixtures[0] = new ColliderFixture(new Box { Size = new Vector3(8f, 8f, 8f) })
        {
            LocalPosition = fixturePosition,
        };
        placed.Component.Owner.IsEnabled = false;
        rig.World.Update(Step);
        placed.Component.Owner.IsEnabled = true;
        var script = new HitScript();
        typeof(Entity).GetProperty(nameof(Entity.GameplayProxy))!.SetValue(placed.Component.Owner, script);

        var other = new CollisionComponent { LocalPosition = new Vector3(3f, 2f, 0f) };
        other.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(30f, 8f, 8f) }));
        other.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        rig.World.AddEntity(new Entity { Name = "other", RootComponent = other });
        for (var i = 0; i < 3; i++)
        {
            rig.World.Update(Step);
            rig.Physics.Update(Step);
        }

        Assert.Equal(1, script.Hits);
        return (placed, script);
    }

    private static void Flip(Rig rig, Placed placed, float x)
    {
        placed.Parent.RootComponent!.LocalScale = new Vector3(x, 1f, 1f);
        rig.World.Update(Step);
        rig.Physics.Update(Step);
    }

    [Fact]
    public void AMirrorThatMovesNoFixture_KeepsTheBodyAndItsContacts()
    {
        using var rig = new Rig();
        var (placed, script) = EnterTouching(rig, Vector3.Zero);
        var body = placed.Component.Bodies[0];

        for (var i = 0; i < 4; i++)
        {
            Flip(rig, placed, i % 2 == 0 ? -1f : 1f);
        }

        Assert.Same(body, placed.Component.Bodies[0]);
        Assert.Equal(1, script.Hits);
        Assert.Equal(0, script.HitsEnded);
    }

    [Fact]
    public void AComponentRemovedByTheEndOfAContactOfItsRebuild_EndsItsUpdate()
    {
        using var rig = new Rig();
        var (placed, script) = EnterTouching(rig, new Vector3(1f, 0f, 0f));
        script.Ended = () =>
        {
            script.Ended = () => { };
            placed.Root.RemoveChildComponent(placed.Component);
        };

        placed.Parent.RootComponent!.LocalScale = new Vector3(-1f, 1f, 1f);
        placed.Component.Update(Step);

        Assert.Equal(1, script.HitsEnded);
        Assert.Empty(placed.Component.Bodies);
    }

    [Fact]
    public void PhysicsDisabledByTheEndOfAContactOfItsRebuild_StaysDisabled()
    {
        using var rig = new Rig();
        var (placed, script) = EnterTouching(rig, new Vector3(1f, 0f, 0f));
        script.Ended = () => placed.Component.DisablePhysics();

        Flip(rig, placed, -1f);
        rig.World.Update(Step);

        Assert.Equal(1, script.HitsEnded);
        Assert.Empty(placed.Component.Bodies);
    }

    [Fact]
    public void ARebuildWhoseContactEndThrows_RethrowsIt_AndLaterMirrorsAreStillFollowed()
    {
        using var rig = new Rig();
        var (placed, script) = EnterTouching(rig, new Vector3(1f, 0f, 0f));
        script.Ended = () =>
        {
            script.Ended = () => { };
            throw new InvalidOperationException("script");
        };
        placed.Parent.RootComponent!.LocalScale = new Vector3(-1f, 1f, 1f);

        Assert.Equal("script", Assert.Throws<InvalidOperationException>(() => placed.Component.Update(Step)).Message);

        Assert.Single(placed.Component.Bodies);
        AssertOnTheDrawnMatrix(placed.Component, new Vector3(1f, 0f, 0f), Quaternion.Identity);
        Flip(rig, placed, 1f);
        AssertOnTheDrawnMatrix(placed.Component, new Vector3(1f, 0f, 0f), Quaternion.Identity);
    }

    [Fact]
    public void ASteeringWallOfATurnedCollisionRootUnderAMirroringParent_IsWhereItsBodyIs()
    {
        using var rig = new Rig();
        var component = new CollisionComponent { LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f) };
        component.Fixtures.Add(new ColliderFixture(new Box()));
        component.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var child = new Entity { RootComponent = component };
        var wall = new SteeringWallComponent { LocalStart = new Vector2(10f, 5f), LocalEnd = new Vector2(10f, -5f) };
        child.AddComponent(wall);
        var parent = new Entity { RootComponent = new TransformComponent { LocalScale = new Vector3(-1f, 1f, 1f) } };
        parent.AddChild(child);
        rig.World.AddEntity(parent);
        rig.World.Update(Step);

        ISteeringWallProvider provider = wall;

        var expected = Vector3.Transform(new Vector3(10f, 5f, 0f), component.WorldMatrixWithScale);
        Assert.Equal(expected.X, provider.SteeringWallStart.X, 3);
        Assert.Equal(expected.Y, provider.SteeringWallStart.Y, 3);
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
