using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The three field move modes of <see cref="CharacterControllerComponent"/> on one asset (ADR-0283): the same Z-up rectangle
/// [0, 20] x [0, 10] (<see cref="TriangleMeshTestData.RectangleZUp"/>) is walked by the glide (<see cref="CharacterFieldMoveMode.TriangleMover"/>)
/// and by the heading mode (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>), and the same floors one above the other
/// (<see cref="TriangleMeshTestData.StackedFloors"/>) are walked by both. The pawn has a radius of 1 (0.35 on the small floors); in the heading mode it has a speed of 2
/// and a step of 0.5 s, so a step is 1 unit long, and a deflect step of 11.25 degrees (pi / 16).
/// </summary>
public sealed class CharacterFieldMoveModeTests
{
    private const float Tolerance = 1e-4f;
    private const float Tick = 1f / 50f;
    private const float Step = 0.5f;

    private static (Entity Entity, CharacterControllerComponent Controller) CreatePawn(
        CollisionTriangleMesh mesh, CharacterFieldMoveMode mode, Vector3 position, bool withField = true, float radius = 1f)
    {
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var world = new World();
        typeof(World)
            .GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        if (withField)
        {
            world.CollisionField = new TriangleMeshCollisionField(mesh);
        }

        typeof(Entity)
            .GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entity, world);

        //  The glide and the footprint modes move the collision shape of the entity; the heading mode does not use it.
        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(2f * radius, 2f * radius, 2f) })
        {
            LocalPosition = new Vector3(0f, 0f, 1f),
        });
        entity.AddComponent(collisionComponent);
        collisionComponent.Parent = entity.RootComponent;
        entity.RootComponent!.Children.Add(collisionComponent);

        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Radius = radius;
        settings.Height = 2f;
        settings.StepHeight = 0.3f;
        settings.GroundSnapDistance = 0.3f;
        settings.SkinWidth = 0.01f;
        settings.Gravity = 20f;
        settings.MaxFallSpeed = 20f;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.ProbeAngle = MathF.PI / 2f;
        settings.DeflectStep = MathF.PI / 16f;
        settings.FieldMoveMode = mode;
        entity.AddComponent(controller);
        entity.RootComponent!.Position = position;
        return (entity, controller);
    }

    // One asset, two modes

    [Fact]
    public void Glide_AgainstAWallStraightAhead_StopsOneRadiusInsideIt_WithoutTurningItsHeading()
    {
        var (entity, controller) = CreatePawn(TriangleMeshTestData.RectangleZUp(0f, 0f, 20f, 10f), CharacterFieldMoveMode.TriangleMover, new Vector3(18.5f, 5f, 0f));

        controller.Move(new Vector3(1f, 0f, 0f));

        Assert.Equal(19f, entity.RootComponent!.Position.X, 1e-3f);
        Assert.Equal(5f, entity.RootComponent.Position.Y, 1e-3f);
        Assert.True(controller.LastContact.H1Curtailed);
        Assert.True(controller.FieldTriangle >= 0);
        Assert.Equal(-1, controller.CurrentTriangleId);
        Assert.Equal(0f, controller.CurrentHeading);
    }

    [Fact]
    public void HeadingDeflect_AgainstAWallStraightAhead_TurnsItsHeadingUntilTheStepIsFree_OnTheSameAsset()
    {
        var (entity, controller) = CreatePawn(TriangleMeshTestData.RectangleZUp(0f, 0f, 20f, 10f), CharacterFieldMoveMode.HeadingDeflect, new Vector3(18.5f, 5f, 0f));
        controller.SetMoveIntent(new Vector2(1f, 0f));

        controller.Update(Step);

        //  The front probe at x = 18.5 + 2 cos h is outside the wall x = 20 until cos h <= 0.75: the heading turns by pi/16 at each
        //  pass, away from the wall along its edge, and the first free one is pi/4 (4 passes). The step is walked in that direction.
        Assert.Equal(-MathF.PI / 4f, controller.CurrentHeading, Tolerance);
        Assert.Equal(18.5f + MathF.Cos(MathF.PI / 4f), entity.RootComponent!.Position.X, Tolerance);
        Assert.Equal(5f + MathF.Sin(MathF.PI / 4f), entity.RootComponent.Position.Y, Tolerance);
        Assert.Equal(0, controller.CurrentTriangleId);
        Assert.Equal(-1, controller.FieldTriangle);
    }

    // Floors one above the other, in each mode

    [Fact]
    public void Glide_OnStackedFloors_StandsOnTheFloorUnderTheCharacter()
    {
        var upper = CreatePawn(TriangleMeshTestData.StackedFloors(), CharacterFieldMoveMode.TriangleMover, new Vector3(1.0f, 0.5f, 3f), radius: 0.35f);
        upper.Controller.Move(new Vector3(0.4f, 0f, 0f));
        upper.Controller.Update(Tick);

        Assert.Equal(2, upper.Controller.FieldTriangle);
        Assert.Equal(3f, upper.Entity.RootComponent!.Position.Z, 1e-3f);
        Assert.True(upper.Controller.IsGrounded);

        var lower = CreatePawn(TriangleMeshTestData.StackedFloors(), CharacterFieldMoveMode.TriangleMover, new Vector3(1.0f, 0.5f, 0f), radius: 0.35f);
        lower.Controller.Move(new Vector3(0.4f, 0f, 0f));
        lower.Controller.Update(Tick);

        Assert.Equal(0, lower.Controller.FieldTriangle);
        Assert.Equal(0f, lower.Entity.RootComponent!.Position.Z, 1e-3f);
        Assert.True(lower.Controller.IsGrounded);
    }

    [Fact]
    public void Glide_TeleportedWithATriangleIndex_ToTheFloorBelow_ForgetsTheFloorItStoodOn()
    {
        var pawn = CreatePawn(TriangleMeshTestData.StackedFloors(), CharacterFieldMoveMode.TriangleMover, new Vector3(1.0f, 0.5f, 3f), radius: 0.35f);
        pawn.Controller.Move(new Vector3(0.4f, 0f, 0f));
        pawn.Controller.Update(Tick);
        Assert.Equal(2, pawn.Controller.FieldTriangle);

        pawn.Controller.Teleport(new Vector3(1.0f, 0.5f, 0f), -1);

        Assert.Equal(-1, pawn.Controller.FieldTriangle);
        pawn.Controller.Move(new Vector3(0.4f, 0f, 0f));
        pawn.Controller.Update(Tick);
        Assert.Equal(0, pawn.Controller.FieldTriangle);
        Assert.Equal(0f, pawn.Entity.RootComponent!.Position.Z, 1e-3f);
    }

    [Fact]
    public void HeadingDeflect_OnStackedFloors_StandsOnTheFloorUnderTheCharacter_AndNeverChangesFloorWithoutASharedEdge()
    {
        var upper = CreatePawn(TriangleMeshTestData.StackedFloors(), CharacterFieldMoveMode.HeadingDeflect, new Vector3(1.5f, 1.0f, 3.2f), radius: 0.35f);
        upper.Controller.Update(Step);
        Assert.Equal(2, upper.Controller.CurrentTriangleId);
        Assert.Equal(3f, upper.Entity.RootComponent!.Position.Z, Tolerance);

        //  Walking west from (1.5, 1) to (0.5, 1) crosses the diagonal between triangles 2 and 3 on the upper floor, and stays there.
        upper.Controller.SetMoveIntent(new Vector2(-1f, 0f));
        upper.Controller.Update(Step);
        Assert.Equal(3, upper.Controller.CurrentTriangleId);
        Assert.Equal(3f, upper.Entity.RootComponent.Position.Z, Tolerance);

        var lower = CreatePawn(TriangleMeshTestData.StackedFloors(), CharacterFieldMoveMode.HeadingDeflect, new Vector3(1.5f, 1.0f, 2.9f), radius: 0.35f);
        lower.Controller.Update(Step);
        Assert.Equal(0, lower.Controller.CurrentTriangleId);
        Assert.Equal(0f, lower.Entity.RootComponent!.Position.Z, Tolerance);
    }

    // The setting

    [Fact]
    public void HeadingDeflect_WithoutATriangleField_RunsTheFootprintPath()
    {
        var (entity, controller) = CreatePawn(null, CharacterFieldMoveMode.HeadingDeflect, new Vector3(5f, 5f, 0f), withField: false);
        controller.Settings.Gravity = 0f;
        controller.SetMoveIntent(new Vector2(1f, 0f));

        controller.Update(Step);

        //  Footprint path: the velocity of the intent applies (speed 2 for 0.5 s), no heading, no triangle.
        Assert.Equal(6f, entity.RootComponent!.Position.X, 1e-3f);
        Assert.Equal(-1, controller.CurrentTriangleId);
        Assert.Equal(0f, controller.CurrentHeading);
        Assert.Throws<InvalidOperationException>(() => controller.BeginExternalMove(new JumpMove(Vector3.Zero, Vector3.One, 0, 2, 0f)));
    }

    [Fact]
    public void ATriangleField_IsWalkedByTheFootprintModeToo_AndTheSettingRoundTripsThroughJson()
    {
        var (entity, controller) = CreatePawn(TriangleMeshTestData.RectangleZUp(0f, 0f, 20f, 10f), CharacterFieldMoveMode.Footprint, new Vector3(5f, 5f, 0f));
        controller.Settings.Gravity = 0f;
        controller.SetMoveIntent(new Vector2(1f, 0f));

        controller.Update(Step);

        Assert.Equal(6f, entity.RootComponent!.Position.X, 1e-3f);
        Assert.Equal(-1, controller.CurrentTriangleId);
        Assert.Equal(-1, controller.FieldTriangle);

        var settings = new CharacterControllerSettings();
        settings.Load(new JObject { ["field_move_mode"] = "HeadingDeflect" });
        Assert.Equal(CharacterFieldMoveMode.HeadingDeflect, settings.FieldMoveMode);
        Assert.Equal(CharacterFieldMoveMode.HeadingDeflect, settings.Clone().FieldMoveMode);
        Assert.Throws<InvalidOperationException>(() => new CharacterControllerSettings().Load(new JObject { ["field_move_mode"] = "2" }));
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
