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
/// A dynamic body is written back to the parent of its component so that the component is where the body is, whatever the
/// parents of the entity and the local pose of the component (ADR-0431).
/// </summary>
public sealed class ChildEntityDynamicBodyTests
{
    private const float Step = 1f / 60f;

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

        public void Run(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                Physics.Update(Step);
                World.Update(Step);
            }
        }
    }

    private sealed record Body(Entity Parent, Entity Entity, CollisionComponent Component)
    {
        public SceneComponent Root => Entity.RootComponent!;
        public Matrix Pose => Component.Bodies[0].WorldTransform;
    }

    private static Body AddBody(Rig rig, bool child, Vector3 parentScale, Vector3 offset = default, Quaternion? offsetRotation = null,
        Vector3? bodyScale = null, bool turnedParent = true)
    {
        var component = new CollisionComponent
        {
            LocalPosition = offset,
            LocalOrientation = offsetRotation ?? Quaternion.Identity,
            LocalScale = bodyScale ?? Vector3.One,
        };
        component.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        component.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        component.PhysicsDefinition.Mass = 1f;
        component.PhysicsDefinition.ApplyGravity = false;
        var root = new TransformComponent { LocalPosition = new Vector3(10f, 2f, 0f) };
        root.AddChildComponent(component);
        var entity = new Entity { Name = "body", RootComponent = root };
        Entity parent = null;
        if (child)
        {
            parent = new Entity
            {
                Name = "parent",
                RootComponent = new TransformComponent
                {
                    LocalPosition = new Vector3(100f, 0f, 5f),
                    LocalOrientation = turnedParent ? Quaternion.CreateFromYawPitchRoll(0.4f, 0.3f, 1.2f) : Quaternion.Identity,
                    LocalScale = parentScale,
                },
            };
            parent.AddChild(entity);
        }

        rig.World.AddEntity(parent ?? entity);
        rig.World.Update(Step);
        Assert.Single(component.Bodies);
        return new Body(parent, entity, component);
    }

    private static void AssertSamePose(Matrix body, CollisionComponent component)
    {
        var scene = component.PhysicsWorldMatrix;
        Assert.True(Vector3.Distance(body.Translation, scene.Translation) < 1e-3f, $"Body {body.Translation}, component {scene.Translation}.");
        Assert.True(Vector3.Distance(body.Forward, scene.Forward) < 1e-3f, $"Body {body.Forward}, component {scene.Forward}.");
        Assert.True(Vector3.Distance(body.Up, scene.Up) < 1e-3f, $"Body {body.Up}, component {scene.Up}.");
    }

    public static TheoryData<float, float, float> Scales => new() { { 1f, 1f, 1f }, { 3f, 3f, 3f }, { 3f, 1f, 0.5f } };

    [Theory]
    [MemberData(nameof(Scales))]
    public void AMovingBodyOfAChildEntity_IsWhereItsComponentIs_AndTheParentDoesNotMove(float x, float y, float z)
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, new Vector3(x, y, z), new Vector3(0f, 1f, 0f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f));
        var parentBefore = body.Parent.RootComponent!.WorldMatrixWithScale;
        var start = body.Pose.Translation;
        body.Component.Velocity = new Vector3(3f, 0f, 1f);

        rig.Run(20);

        Assert.True(Vector3.Distance(start, body.Pose.Translation) > 0.5f, "The body moved.");
        AssertSamePose(body.Pose, body.Component);
        Assert.Equal(parentBefore, body.Parent.RootComponent.WorldMatrixWithScale);
    }

    [Theory]
    [MemberData(nameof(Scales))]
    public void ABodyAtRest_DoesNotDrift(float x, float y, float z)
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, new Vector3(x, y, z), new Vector3(0f, 1f, 0f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f));
        var start = body.Pose;
        rig.Run(1);
        var position = body.Root.LocalPosition;

        rig.Run(600);

        Assert.True(Vector3.Distance(position, body.Root.LocalPosition) < 1e-3f, $"From {position} to {body.Root.LocalPosition}.");
        Assert.True(Vector3.Distance(start.Translation, body.Pose.Translation) < 1e-3f);
        AssertSamePose(body.Pose, body.Component);
    }

    [Fact]
    public void AParentMovedDuringTheSimulation_LeavesTheChildWhereTheSimulationPutsIt()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, new Vector3(3f));
        var start = body.Pose.Translation;

        body.Parent.RootComponent!.LocalPosition += new Vector3(50f, 0f, 0f);
        rig.Run(2);

        AssertSamePose(body.Pose, body.Component);
        Assert.True(Vector3.Distance(start, body.Component.Position) < 1e-3f);
    }

    [Fact]
    public void ATopLevelEntityWithoutAnOffset_TakesThePoseOfTheBodyExactly()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: false, Vector3.One);
        body.Component.Velocity = new Vector3(3f, 0f, 1f);

        rig.Run(10);

        Assert.Equal(body.Pose.Translation, body.Root.LocalPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOffsetBody_DoesNotMakeItsRootJump(bool child)
    {
        using var rig = new Rig();
        var body = AddBody(rig, child, Vector3.One, new Vector3(0f, 5f, 0f), turnedParent: false);
        var position = body.Root.LocalPosition;

        rig.Run(10);

        Assert.True(Vector3.Distance(position, body.Root.LocalPosition) < 1e-3f, $"From {position} to {body.Root.LocalPosition}.");
        AssertSamePose(body.Pose, body.Component);
    }

    [Fact]
    public void ABodyComponentScaledLikeInRpgDemo_IsWrittenBackToo()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, Vector3.One, bodyScale: new Vector3(12f));
        body.Component.Velocity = new Vector3(3f, 0f, 1f);

        rig.Run(10);

        AssertSamePose(body.Pose, body.Component);
    }

    [Fact]
    public void ABodyUnderAMirroredParent_IsWrittenBackWhereItIs()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, new Vector3(-2f, 2f, 2f), new Vector3(0f, 1f, 0f));
        var start = body.Pose.Translation;
        body.Component.Velocity = new Vector3(3f, 0f, 1f);

        rig.Run(20);

        Assert.True(Vector3.Distance(start, body.Pose.Translation) > 0.5f, "The body moved.");
        // The body turns as the drawn matrix does (ADR-0460): its lines are those of the drawn box.
        var drawn = body.Component.WorldMatrixWithScale;
        var scene = body.Component.PhysicsWorldMatrix;
        Assert.True(Vector3.Distance(body.Pose.Translation, scene.Translation) < 1e-3f);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(body.Pose.Right, Vector3.Normalize(drawn.Right))), 3);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(body.Pose.Up, Vector3.Normalize(drawn.Up))), 3);
    }

    // A parent of zero scale has no inverse: the position of the child is left as it is, without a value that is not finite.
    [Fact]
    public void ABodyUnderAParentOfZeroScale_LeavesTheLocalPositionAsItIs()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, Vector3.Zero);
        var position = body.Root.LocalPosition;
        body.Component.Velocity = new Vector3(3f, 0f, 1f);

        rig.Run(20);

        Assert.Equal(position, body.Root.LocalPosition);
        Assert.True(float.IsFinite(body.Root.LocalOrientation.LengthSquared()));
        Assert.True(float.IsFinite(body.Pose.Translation.LengthSquared()));
    }

    [Fact]
    public void TheWriteBackOfAChildBody_AllocatesNothing()
    {
        using var rig = new Rig();
        var body = AddBody(rig, child: true, new Vector3(3f), new Vector3(0f, 1f, 0f));
        rig.Run(5);
        body.Component.Update(Step);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            body.Component.Update(Step);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
