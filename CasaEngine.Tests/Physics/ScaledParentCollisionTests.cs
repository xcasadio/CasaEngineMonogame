using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Regions;
using CasaEngine.Framework.Scene.Solids;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Under a scaled or turned parent, everything physical is where the object is drawn, at the size set on it (ADR-0432).
/// </summary>
public sealed class ScaledParentCollisionTests
{
    private static readonly Vector3 Local = new(10f, 0f, 0f);
    private static readonly Vector3 Drawn = new(30f, 0f, 0f);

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

        public void Enter(Entity entity)
        {
            World.AddEntity(entity);
            World.Update(1f / 60f);
        }
    }

    private static (Entity Parent, Entity Child) CreatePair(Quaternion? parentRotation = null)
    {
        var parent = new Entity
        {
            Name = "parent",
            RootComponent = new TransformComponent
            {
                LocalScale = new Vector3(3f),
                LocalOrientation = parentRotation ?? Quaternion.Identity,
            },
        };
        var child = new Entity { Name = "child", RootComponent = new TransformComponent { LocalPosition = Local } };
        parent.AddChild(child);
        return (parent, child);
    }

    private static CollisionComponent CreateBody(PhysicsType type)
    {
        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        body.PhysicsDefinition.PhysicsType = type;
        body.PhysicsDefinition.Mass = type == PhysicsType.Dynamic ? 1f : 0f;
        body.PhysicsDefinition.ApplyGravity = false;
        return body;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"Expected {expected}, got {actual}.");

    [Theory]
    [InlineData(PhysicsType.Static)]
    [InlineData(PhysicsType.Kinetic)]
    public void TheBodyOfAChildEntity_IsWhereItIsDrawn_AtItsOwnSize(PhysicsType type)
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        var body = CreateBody(type);
        child.RootComponent.AddChildComponent(body);

        rig.Enter(parent);

        AssertNear(Drawn, body.WorldMatrixWithScale.Translation);
        AssertNear(Drawn, body.Bodies[0].WorldTransform.Translation);

        // The box is one unit wide: a ball of radius 0.1 swept along x from 10 before its centre stops 0.6 short of it.
        // Scaled by the parent, the box would stop it 1.6 short.
        body.Bodies[0].RefreshAabb();
        using var ball = rig.Physics.CreateQueryShape(new Sphere { Radius = 0.1f }, Vector3.One);
        Assert.True(rig.Physics.ShapeSweep(ball, Matrix.CreateTranslation(Drawn - new Vector3(10f, 0f, 0f)),
            Matrix.CreateTranslation(Drawn + new Vector3(10f, 0f, 0f)), out var hit, hitTriggers: true));
        Assert.InRange(hit.HitFraction, 0.46f, 0.48f);
    }

    [Fact]
    public void TheBodyOfATurnedChildOfAStretchedParent_KeepsItsOwnSize()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        parent.RootComponent.LocalScale = new Vector3(3f, 1f, 1f);
        child.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        var body = CreateBody(PhysicsType.Static);
        child.RootComponent.AddChildComponent(body);

        rig.Enter(parent);

        // The body is drawn three times longer along its own y axis, and stays one unit wide.
        AssertNear(new Vector3(1f, 3f, 1f), body.Scale);
        body.Bodies[0].RefreshAabb();
        using var ball = rig.Physics.CreateQueryShape(new Sphere { Radius = 0.1f }, Vector3.One);
        Assert.True(rig.Physics.ShapeSweep(ball, Matrix.CreateTranslation(Drawn - new Vector3(10f, 0f, 0f)),
            Matrix.CreateTranslation(Drawn + new Vector3(10f, 0f, 0f)), out var alongX, hitTriggers: true));
        Assert.InRange(alongX.HitFraction, 0.46f, 0.48f);
        Assert.True(rig.Physics.ShapeSweep(ball, Matrix.CreateTranslation(Drawn - new Vector3(0f, 10f, 0f)),
            Matrix.CreateTranslation(Drawn + new Vector3(0f, 10f, 0f)), out var alongY, hitTriggers: true));
        Assert.InRange(alongY.HitFraction, 0.46f, 0.48f);
    }

    [Fact]
    public void ACharacterOfAChildEntity_MovesWithItsBody_FromWhereItIsDrawn()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        var body = CreateBody(PhysicsType.Kinetic);
        child.RootComponent.AddChildComponent(body);
        var controller = new CharacterControllerComponent();
        controller.Settings.Gravity = 0f;
        child.AddComponent(controller);
        rig.Enter(parent);
        var step = new Vector3(6f, 0f, 0f);

        controller.Move(step);
        rig.World.Update(1f / 60f);

        AssertNear(Drawn + step, child.RootComponent.Position);
        AssertNear(Drawn + step, body.Bodies[0].WorldTransform.Translation);
        AssertNear(Local + step / 3f, child.RootComponent.LocalPosition);
    }

    [Fact]
    public void AGroundRegion_IsEnteredWhereTheCharacterOfAChildEntityIsDrawn()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        var controller = new CharacterControllerComponent();
        controller.Settings.RaisesRegionEvents = true;
        child.AddComponent(controller);
        rig.Enter(parent);
        rig.World.GroundRegions.Add(1, SquareAround(Drawn), Vector3.UnitZ);
        rig.World.GroundRegions.Add(2, SquareAround(Local), Vector3.UnitZ);
        var entered = new List<int>();
        rig.World.GroundRegions.EventRaised += e =>
        {
            if (e.Kind == GroundRegionEventKind.Entered)
            {
                entered.Add(e.Region.Id);
            }
        };

        rig.World.GroundRegions.Evaluate([controller]);

        Assert.Equal([1], entered);
    }

    private static Vector3[] SquareAround(Vector3 centre) =>
    [
        centre + new Vector3(-1f, -1f, 0f), centre + new Vector3(1f, -1f, 0f),
        centre + new Vector3(1f, 1f, 0f), centre + new Vector3(-1f, 1f, 0f),
    ];

    [Fact]
    public void TheBodyOfAComponentUnderAScaledRoot_IsWhereItIsDrawn()
    {
        using var rig = new Rig();
        var root = new TransformComponent { LocalScale = new Vector3(3f) };
        var body = CreateBody(PhysicsType.Kinetic);
        body.LocalPosition = Local;
        root.AddChildComponent(body);

        rig.Enter(new Entity { RootComponent = root });
        rig.World.Update(1f / 60f);

        AssertNear(Drawn, body.Bodies[0].WorldTransform.Translation);
    }

    [Fact]
    public void TheCharacterAndTheBodyOfItsCollisionComponent_Coincide_AndTheCharacterDoesNotJump()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        var body = CreateBody(PhysicsType.Kinetic);
        child.RootComponent.AddChildComponent(body);
        var controller = new CharacterControllerComponent();
        controller.Settings.Gravity = 0f;
        child.AddComponent(controller);

        rig.Enter(parent);
        rig.World.Update(1f / 60f);

        AssertNear(Drawn, child.RootComponent.Position);
        AssertNear(child.RootComponent.Position, body.Bodies[0].WorldTransform.Translation);
        AssertNear(Local, child.RootComponent.LocalPosition);
    }

    [Fact]
    public void ASolidOfAChildEntity_IsWhereItIsDrawn()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair();
        var solid = new SolidCylinderComponent { Radius = 1f, HalfHeight = 1f };
        child.AddComponent(solid);
        rig.Enter(parent);
        var mover = new Entity();

        Assert.True(rig.World.Solids.Touches(mover, Drawn, 0.5f, 1, null));
        Assert.False(rig.World.Solids.Touches(mover, Local, 0.5f, 1, null));
    }

    [Fact]
    public void AShiftOfAChildEntityAlone_MovesItAndItsBodyByTheSameWorldVector()
    {
        using var rig = new Rig();
        var (parent, child) = CreatePair(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2));
        var body = CreateBody(PhysicsType.Static);
        child.RootComponent.AddChildComponent(body);
        rig.Enter(parent);
        var before = child.RootComponent.WorldMatrixWithScale.Translation;
        var offset = new Vector3(5f, 0f, -2f);

        rig.World.ShiftEntities([child], offset);

        AssertNear(before + offset, child.RootComponent.WorldMatrixWithScale.Translation);
        AssertNear(before + offset, body.Bodies[0].WorldTransform.Translation);
    }

    [Fact]
    public void TheReflectionProbeOfAView_IsChosenAtTheEyeOfItsCamera()
    {
        using var rig = new Rig();
        var camera = new PerspectiveCameraComponent { LocalPosition = Local };
        var parent = new TransformComponent { LocalScale = new Vector3(3f) };
        _ = new Entity { RootComponent = parent };
        parent.AddChildComponent(camera);
        var atTheEye = CreateProbe(Local);
        rig.World.ReflectionProbes.Add(CreateProbe(Drawn));
        rig.World.ReflectionProbes.Add(atTheEye);

        var blend = ReflectionProbeResolver.Resolve(new RenderView(rig.World, camera, null!));

        Assert.Equal(atTheEye.Id, blend.PrimaryProbeId);
        Assert.Equal(Guid.Empty, blend.SecondaryProbeId);
    }

    // The resolver only hands the cube on: one that was never created is enough, and needs no graphics device.
    private static ReflectionProbe CreateProbe(Vector3 position) => new()
    {
        Position = position,
        InfluenceRadius = 5f,
        SpecularCubemap = (TextureCube)RuntimeHelpers.GetUninitializedObject(typeof(TextureCube)),
    };

    [Fact]
    public void TheCameraPositionOfAFrame_IsTheEyeOfItsViewMatrix()
    {
        var camera = new PerspectiveCameraComponent { LocalPosition = Local };
        var parent = new TransformComponent { LocalScale = new Vector3(3f) };
        _ = new Entity { RootComponent = parent };
        parent.AddChildComponent(camera);
        camera.NearPlane = 1f;
        camera.FarPlane = 100f;
        camera.OnScreenResized(64, 64);

        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64));

        AssertNear(Matrix.Invert(frame.View).Translation, frame.CameraPosition);
    }
}
