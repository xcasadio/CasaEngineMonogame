using System.Reflection;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Walk mesh mode of <see cref="CharacterControllerComponent"/> (P5 and the triangle acquisition of P3). The walk meshes are
/// counter-clockwise Z-up rectangles, so the horizontal axes are a = X and b = Y and a heading h, which grows clockwise seen from +Z (the sense follows the winding: see <see cref="CharacterControllerWalkMeshWindingTests"/>), points to
/// (cos h, -sin h). Every character has a radius of 1, a step of 1 (speed 2 for 0.5 s, infinite acceleration) and, unless
/// said otherwise, a probe angle of 90 degrees and a deflect step of 11.25 degrees (pi / 16): the probes of a step from
/// (5, 5) to the east are then at c + (0, -1) ("plus" probe, h + 90), c + (0, 1) ("minus" probe) and c + (1, 0) (front),
/// with c = (6, 5). The expected values are worked out by hand from the rules of P5.
/// </summary>
public sealed class CharacterControllerWalkMeshTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;
    private const float Deflect = MathF.PI / 16f;

    //  Rectangle [minX, maxX] x [minY, maxY] split into two counter-clockwise triangles (indices 0 and 1), on the plane
    //  z = slopeX * x. Its boundary is made of walls.
    private static TriangleMeshCollisionField Rectangle(float minX, float minY, float maxX, float maxY, float slopeX = 0f)
        => new(TriangleMeshTestData.RectangleZUp(minX, minY, maxX, maxY, slopeX));

    //  Two squares of two triangles each, one at z = 0 (indices 0, 1) and one at z = 3 (indices 2, 3), not connected.
    private static TriangleMeshCollisionField StackedFloors() => new(TriangleMeshTestData.StackedFloors());

    private static Rig CreateRig(
        TriangleMeshCollisionField field, Vector3 position, Action<CharacterControllerSettings> configure = null, IMovementObstacleProbe probe = null)
    {
        var world = new CasaEngine.Framework.Scene.World.World { CollisionField = field, MovementObstacleProbe = probe };
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);

        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Radius = 1f;
        settings.Height = 2f;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.ProbeAngle = MathF.PI / 2f;
        settings.DeflectStep = Deflect;
        settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        configure?.Invoke(settings);
        entity.AddComponent(controller);
        entity.RootComponent!.Position = position;
        return new Rig(entity, controller, world);
    }

    private static void AssertPosition(Rig rig, float x, float y, float z)
    {
        Assert.Equal(x, rig.Root.X, Tolerance);
        Assert.Equal(y, rig.Root.Y, Tolerance);
        Assert.Equal(z, rig.Root.Z, Tolerance);
    }

    //  The move intent that gives the heading h: (cos h, -sin h) is the direction, and the intent maps (x, y) to (x, -y).
    private static Vector2 Intent(float heading) => new(MathF.Cos(heading), MathF.Sin(heading));

    // Walls

    [Fact]
    public void Wall_StraightAheadAndExactlyPerpendicular_TurnsTowardTheEdgeDirection()
    {
        //  East wall at x = 6.5, whose edge runs +Y. Heading 0: only the front probe (7, 5) is outside, side +1 (the
        //  displacement is exactly perpendicular to the edge): one pass turns the heading by -pi/16.
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
    }

    [Fact]
    public void Wall_StraightAhead_IsFollowedPassAfterPassUntilTheFrontProbeIsFree()
    {
        //  Same wall, 16 passes: the heading turns to -pi/4 (front probe at x = 5 + 2 cos h <= 6.5 first holds there, the
        //  pass before it, 33.75 degrees, gives 6.66), and the step is walked in that direction.
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-MathF.PI / 4f, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f + MathF.Cos(MathF.PI / 4f), 5f + MathF.Sin(MathF.PI / 4f), 0f);
        Assert.True(rig.Controller.IsGrounded);
    }

    [Fact]
    public void Wall_Oblique_UsesTheSideOfTheWall_AndEachStepStartsAgainFromTheIntent()
    {
        //  Heading +30 degrees (south-east): the displacement goes against the edge direction, side -1, the turn is +pi/16.
        //  Single pass, so the step is refused and the state does not change: the second step with the same intent gives the
        //  same heading, not one more turn.
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        rig.Controller.SetMoveIntent(Intent(MathF.PI / 6f));

        rig.Controller.Update(Step);
        Assert.Equal(MathF.PI / 6f + Deflect, rig.Controller.CurrentHeading, Tolerance);

        rig.Controller.Update(Step);
        Assert.Equal(MathF.PI / 6f + Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
    }

    [Fact]
    public void Wall_Oblique_TwoPasses_AcceptsTheDeflectedStep()
    {
        //  East wall at x = 6.6, heading +30 degrees: pass 1 front probe (6.732, 4.0) is outside, turn to 41.25 degrees;
        //  pass 2 front probe (6.5036, 3.68) is inside and the step is accepted.
        var rig = CreateRig(Rectangle(0f, 0f, 6.6f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 2);
        rig.Controller.SetMoveIntent(Intent(MathF.PI / 6f));

        rig.Controller.Update(Step);

        var heading = MathF.PI / 6f + Deflect;
        Assert.Equal(heading, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f + MathF.Cos(heading), 5f - MathF.Sin(heading), 0f);
    }

    [Fact]
    public void Wall_AheadAndOnTheSide_DoesNotCorrectTheFront_ItCorrectsTheSide()
    {
        //  Heading +30 degrees, east wall at 6.5 (front probe outside, side -1: a front-only correction would be +pi/16) and a
        //  wall under the "plus" probe at y = 3.8: the side correction (-pi/16) applies alone.
        var rig = CreateRig(Rectangle(0f, 3.8f, 6.5f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        rig.Controller.SetMoveIntent(Intent(MathF.PI / 6f));

        rig.Controller.Update(Step);

        Assert.Equal(MathF.PI / 6f - Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void Wall_AheadAndOnTheMinusSide_TurnsTheOtherWay()
    {
        //  Heading -30 degrees, east wall at 6.5 (a front-only correction would be -pi/16) and a wall above the "minus" probe
        //  at y = 6.2: the heading turns by +pi/16.
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 6.2f), new Vector3(5f, 5.5f, 0f), s => s.MaxPasses = 1);
        rig.Controller.SetMoveIntent(Intent(-MathF.PI / 6f));

        rig.Controller.Update(Step);

        Assert.Equal(-MathF.PI / 6f + Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void Wall_OnBothSides_RefusesTheStep_WithoutTurning()
    {
        //  A corridor 1 high: both side probes are outside. The heading is not turned and the position does not change.
        var rig = CreateRig(Rectangle(0f, 4.5f, 10f, 5.5f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 4);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
        Assert.True(rig.Controller.LastContact.H1Curtailed);
    }

    [Fact]
    public void Wall_AheadWithFrontWallDeflectsOff_IsNotCorrected()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f), s =>
        {
            s.MaxPasses = 4;
            s.FrontWallDeflects = false;
        });
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
    }

    // Dash

    [Fact]
    public void Dash_OnAWalkMesh_IsRefused_AndNeverStartsLater()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s =>
        {
            s.DashSpeed = 10f;
            s.DashDurationSeconds = 1f;
        });

        Assert.False(rig.Controller.RequestDash(new Vector2(1f, 0f)));

        rig.Controller.Settings.FieldMoveMode = CharacterFieldMoveMode.Footprint;
        rig.Controller.Update(Step);

        Assert.False(rig.Controller.IsDashing);
    }

    // Obstacles

    [Fact]
    public void Obstacle_AheadOnly_TurnsTheHeading_AndOnlyWhenFrontWallDeflects()
    {
        var obstacle = new PointProbe(new Vector3(7f, 5f, 0f));

        var rig = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1, obstacle);
        rig.Controller.SetMoveIntent(Intent(0f));
        rig.Controller.Update(Step);
        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);

        var noFront = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s =>
        {
            s.MaxPasses = 1;
            s.FrontWallDeflects = false;
        }, obstacle);
        noFront.Controller.SetMoveIntent(Intent(0f));
        noFront.Controller.Update(Step);
        Assert.Equal(0f, noFront.Controller.CurrentHeading, Tolerance);
        AssertPosition(noFront, 5f, 5f, 0f);
    }

    [Fact]
    public void Obstacle_AheadAndOnTheMinusSide_CorrectsTheSideOnly()
    {
        //  Front probe (7, 5) and minus probe (6, 6): the front correction (-pi/16) does not apply, the side one (+pi/16) does.
        var rig = CreateRig(
            Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1,
            new PointProbe(new Vector3(7f, 5f, 0f), new Vector3(6f, 6f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void Wall_OnThePlusSide_AndObstacleOnTheMinusSide_TurnsAwayFromThePlusSide()
    {
        //  Wall under the plus probe (6, 4) at y = 4.5, obstacle on the minus probe (6, 6): -pi/16.
        var rig = CreateRig(
            Rectangle(0f, 4.5f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1,
            new PointProbe(new Vector3(6f, 6f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void Obstacle_OnBothSides_DoesNotRefuseTheStep_ItTurnsFromThePlusSide()
    {
        var rig = CreateRig(
            Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1,
            new PointProbe(new Vector3(6f, 4f, 0f), new Vector3(6f, 6f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void ObstacleContactStops_RefusesTheStepAtTheFirstObstacle_WithoutTurning()
    {
        foreach (var obstaclePoint in new[] { new Vector3(7f, 5f, 0f), new Vector3(6f, 4f, 0f), new Vector3(6f, 6f, 0f) })
        {
            var rig = CreateRig(
                Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.ObstacleContactStops = true, new PointProbe(obstaclePoint));
            rig.Controller.SetMoveIntent(Intent(0f));

            rig.Controller.Update(Step);

            Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
            AssertPosition(rig, 5f, 5f, 0f);
        }
    }

    [Fact]
    public void ObstacleContactStops_False_LetsTheStepGoByTheObstacle()
    {
        //  An obstacle on the front probe only: deflected, then free after one turn (the front probe leaves the obstacle).
        var rig = CreateRig(
            Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), null, new PointProbe(new Vector3(7f, 5f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f + MathF.Cos(Deflect), 5f + MathF.Sin(Deflect), 0f);
    }

    [Fact]
    public void ObstacleProbe_IsAskedAtThePositionOfEachProbe_WithTheGroundHeightAndOffset()
    {
        //  Plane z = 0 and GroundOffset 0.25: the positions given to the probe are c + (1, 0), c + (0, -1), c + (0, 1) at
        //  z = 0.25, c = (6, 5).
        var probe = new PointProbe();
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0.25f), s => s.GroundOffset = 0.25f, probe);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(3, probe.Calls);
        AssertAsked(probe, new Vector3(6f, 4f, 0.25f));
        AssertAsked(probe, new Vector3(6f, 6f, 0.25f));
        AssertAsked(probe, new Vector3(7f, 5f, 0.25f));
        AssertPosition(rig, 6f, 5f, 0.25f);
    }

    [Theory]
    [InlineData(1.05f, true)]
    [InlineData(1.2f, false)]
    public void ObstacleProbe_PlacedAtAPrecomputedDistanceOfTheFrontProbe_IsTouchedOrNot(float distanceFromC, bool touched)
    {
        //  A 0.1 radius obstacle on the heading line, distanceFromC from c: the front probe (1 from c) is inside it for 1.05
        //  (0.05 away) and outside for 1.2 (0.2 away); the side probes (sqrt(1 + d^2) away) never touch it.
        var probe = new PointProbe(new Vector3(6f + distanceFromC, 5f, 0f)) { ObstacleRadius = 0.1f };
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1, probe);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(touched ? -Deflect : 0f, rig.Controller.CurrentHeading, Tolerance);
        if (touched)
        {
            AssertPosition(rig, 5f, 5f, 0f);
        }
        else
        {
            AssertPosition(rig, 6f, 5f, 0f);
        }
    }

    // Slope

    [Fact]
    public void Slope_PerAxis_ShortensEachHorizontalComponentByItsOwnFactor()
    {
        //  Plane z = 0.5 x: n = (-0.5, 0, 1) / sqrt(1.25), n_up = 0.894427, n_a = -0.447214, n_b = 0.
        //  a factor = n_up / sqrt(n_a^2 + n_up^2) = 0.894427, b factor = 1.
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 20f, 0.5f), new Vector3(10f, 10f, 5f), s => s.SlopeMode = WalkMeshSlopeMode.PerAxis);
        rig.Controller.SetMoveIntent(Intent(MathF.PI / 4f));

        rig.Controller.Update(Step);

        var factor = 0.894427f;
        var dx = MathF.Cos(MathF.PI / 4f) * factor;
        var dy = -MathF.Sin(MathF.PI / 4f);
        AssertPosition(rig, 10f + dx, 10f + dy, 0.5f * (10f + dx));
    }

    [Fact]
    public void Slope_Uniform_ShortensTheLengthByTheUpComponentOfTheNormal()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 20f, 0.5f), new Vector3(10f, 10f, 5f), s => s.SlopeMode = WalkMeshSlopeMode.Uniform);
        rig.Controller.SetMoveIntent(Intent(MathF.PI / 4f));

        rig.Controller.Update(Step);

        var factor = 0.894427f;
        var dx = MathF.Cos(MathF.PI / 4f) * factor;
        var dy = -MathF.Sin(MathF.PI / 4f) * factor;
        AssertPosition(rig, 10f + dx, 10f + dy, 0.5f * (10f + dx));
    }

    [Fact]
    public void Slope_None_LeavesTheStepAlone_AndTheFootFollowsThePlane()
    {
        //  The two triangles carry a surface tag: the contact reports the one of the triangle under the character, (11, 10) being in triangle 0.
        var mesh = new CollisionTriangleMesh(
            [new(0f, 0f, 0f), new(20f, 0f, 10f), new(20f, 20f, 10f), new(0f, 20f, 0f)],
            [new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, surfaceTag: "stone"), new CollisionMeshTriangle(0, 2, 3, 0, -1, -1, surfaceTag: "mud")],
            Vector3.UnitZ);
        var rig = CreateRig(new TriangleMeshCollisionField(mesh), new Vector3(10f, 10f, 5.5f), s => s.GroundOffset = 0.5f);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        AssertPosition(rig, 11f, 10f, 6f);
        Assert.True(rig.Controller.IsGrounded);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        Assert.Equal("stone", rig.Controller.LastContact.GroundSurfaceTag);
    }

    // Steps, triangles and state

    [Fact]
    public void Step_AcrossAnEdge_UpdatesTheCurrentTriangle()
    {
        var rig = CreateRig(StackedFloors(), new Vector3(1.5f, 1f, 0f), s => s.Radius = 0.35f);
        rig.Controller.SetMoveIntent(Intent(MathF.PI));

        rig.Controller.Update(Step);

        Assert.Equal(1, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 0.5f, 1f, 0f);
    }

    [Fact]
    public void NoIntent_DoesNotStep_AndKeepsTheHeading()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(1f));
        rig.Controller.Update(Step);
        var heading = rig.Controller.CurrentHeading;
        rig.Controller.SetMoveIntent(Vector2.Zero);
        var position = rig.Root;

        rig.Controller.Update(Step);

        Assert.Equal(heading, rig.Controller.CurrentHeading);
        Assert.Equal(position, rig.Root);
        Assert.Equal(Vector3.Zero, rig.Controller.Velocity);
    }

    [Fact]
    public void Heading_IsTheIntentHeading_AndOrientsTheEntityOnlyWhenAsked()
    {
        var plain = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f));
        plain.Controller.SetMoveIntent(Intent(1f));
        plain.Controller.Update(Step);
        Assert.Equal(1f, plain.Controller.CurrentHeading, Tolerance);
        Assert.Equal(Quaternion.Identity, plain.Pawn.RootComponent!.Orientation);

        var oriented = CreateRig(Rectangle(0f, 0f, 20f, 10f), new Vector3(5f, 5f, 0f), s => s.OrientToHeading = true);
        oriented.Controller.SetMoveIntent(Intent(1f));
        oriented.Controller.Update(Step);
        var expected = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -1f);
        Assert.Equal(expected.X, oriented.Pawn.RootComponent!.Orientation.X, Tolerance);
        Assert.Equal(expected.Y, oriented.Pawn.RootComponent!.Orientation.Y, Tolerance);
        Assert.Equal(expected.Z, oriented.Pawn.RootComponent!.Orientation.Z, Tolerance);
        Assert.Equal(expected.W, oriented.Pawn.RootComponent!.Orientation.W, Tolerance);
    }

    [Fact]
    public void Teleport_BetweenStackedFloors_TakesTheFloorUnderThePoint_OrTheTriangleGiven()
    {
        var rig = CreateRig(StackedFloors(), new Vector3(1.5f, 0.5f, 0f), s => s.Radius = 0.35f);

        rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 3.5f));
        Assert.Equal(2, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 1.5f, 0.5f, 3f);

        rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 2.9f));
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 1.5f, 0.5f, 0f);

        //  The triangle given wins over the floor under the point, and the root is put on its plane.
        rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 0.1f), 2);
        Assert.Equal(2, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 1.5f, 0.5f, 3f);

        Assert.Throws<ArgumentException>(() => rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 0f), 999));
        Assert.Equal(2, rig.Controller.CurrentTriangleId);
    }

    [Fact]
    public void Teleport_BeforeTheWalkMeshIsInstalled_KeepsTheTriangleForTheFirstUpdate()
    {
        var rig = CreateRig(null, new Vector3(1.5f, 0.5f, 0f), s => s.Radius = 0.35f);
        rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 0f), 2);
        Assert.Equal(-1, rig.Controller.CurrentTriangleId);

        rig.World.CollisionField = StackedFloors();
        rig.Controller.Update(Step);

        Assert.Equal(2, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 1.5f, 0.5f, 3f);
    }

    [Fact]
    public void FirstUpdate_TakesTheTriangleUnderTheCharacter()
    {
        var rig = CreateRig(StackedFloors(), new Vector3(0.5f, 1.5f, 3.2f), s => s.Radius = 0.35f);
        Assert.Equal(-1, rig.Controller.CurrentTriangleId);

        rig.Controller.Update(Step);

        Assert.Equal(3, rig.Controller.CurrentTriangleId);
        AssertPosition(rig, 0.5f, 1.5f, 3f);
        Assert.Equal(CharacterMovementState.Grounded, rig.Controller.MovementState);
    }

    [Fact]
    public void StateSnapshot_RestoresTheTriangleAndTheHeading()
    {
        var rig = CreateRig(StackedFloors(), new Vector3(1.5f, 1f, 3f), s => s.Radius = 0.35f);
        rig.Controller.SetMoveIntent(Intent(MathF.PI));
        rig.Controller.Update(Step);
        Assert.Equal(3, rig.Controller.CurrentTriangleId);
        var snapshot = rig.Controller.CaptureStateSnapshot();
        Assert.Equal(3, snapshot.CurrentTriangleId);

        var reloaded = CharacterControllerStateSnapshot.Load(snapshot.Save());
        Assert.Equal(3, reloaded.CurrentTriangleId);
        Assert.Equal(snapshot.CurrentHeading, reloaded.CurrentHeading);

        rig.Controller.Teleport(new Vector3(1.5f, 0.5f, 0f), 0);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);

        rig.Controller.RestoreStateSnapshot(reloaded);

        Assert.Equal(3, rig.Controller.CurrentTriangleId);
        Assert.Equal(snapshot.CurrentHeading, rig.Controller.CurrentHeading);
        AssertPosition(rig, 0.5f, 1f, 3f);
    }

    [Fact]
    public void StateSnapshot_WithoutATriangle_TakesTheOneUnderThePosition_AndAnOldSnapshotLoadsWithNone()
    {
        var rig = CreateRig(StackedFloors(), new Vector3(1.5f, 0.5f, 0f), s => s.Radius = 0.35f);
        rig.Controller.Update(Step);
        var snapshot = rig.Controller.CaptureStateSnapshot() with { Position = new Vector3(1.5f, 0.5f, 3f), CurrentTriangleId = -1 };

        rig.Controller.RestoreStateSnapshot(snapshot);
        Assert.Equal(2, rig.Controller.CurrentTriangleId);

        var json = snapshot.Save();
        json.Remove("current_triangle_id");
        json.Remove("current_heading");
        Assert.Equal(-1, CharacterControllerStateSnapshot.Load(json).CurrentTriangleId);
    }

    [Fact]
    public void Settings_RoundTripThroughCloneAndLoad_AndAreValidated()
    {
        var settings = new CharacterControllerSettings
        {
            GroundOffset = 0.25f,
            SlopeMode = WalkMeshSlopeMode.PerAxis,
            ProbeAngle = 0.5f,
            DeflectStep = 0.1f,
            MaxPasses = 7,
            ObstacleContactStops = true,
            FrontWallDeflects = false,
            OrientToHeading = true,
        };

        var clone = settings.Clone();
        Assert.Equal(0.25f, clone.GroundOffset);
        Assert.Equal(WalkMeshSlopeMode.PerAxis, clone.SlopeMode);
        Assert.Equal(0.5f, clone.ProbeAngle);
        Assert.Equal(0.1f, clone.DeflectStep);
        Assert.Equal(7, clone.MaxPasses);
        Assert.True(clone.ObstacleContactStops);
        Assert.False(clone.FrontWallDeflects);
        Assert.True(clone.OrientToHeading);

        var loaded = new CharacterControllerSettings();
        loaded.Load(Newtonsoft.Json.Linq.JObject.Parse(
            "{\"ground_offset\":0.25,\"slope_mode\":\"uniform\",\"max_passes\":3,\"front_wall_deflects\":false}"));
        Assert.Equal(0.25f, loaded.GroundOffset);
        Assert.Equal(WalkMeshSlopeMode.Uniform, loaded.SlopeMode);
        Assert.Equal(3, loaded.MaxPasses);
        Assert.False(loaded.FrontWallDeflects);
        Assert.Equal(MathF.PI / 4f, loaded.ProbeAngle);

        Assert.Throws<InvalidOperationException>(() => new CharacterControllerSettings { MaxPasses = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new CharacterControllerSettings { DeflectStep = -1f }.Validate());
    }

    [Fact]
    public void WalkMeshStep_DoesNotAllocate()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f), null, new PointProbe(new Vector3(6f, 4f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));
        for (var i = 0; i < 10; i++)
        {
            rig.Controller.Update(Step);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 1000; i++)
        {
            rig.Controller.Update(Step);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void WalkMeshStep_JustAfterAGc_DoesNotAllocate()
    {
        var rig = CreateRig(Rectangle(0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f), null, new PointProbe(new Vector3(6f, 4f, 0f)));
        rig.Controller.SetMoveIntent(Intent(0f));
        for (var i = 0; i < 10; i++)
        {
            rig.Controller.Update(Step);
        }

        // AllocationWindow.Start runs a GC: the first step after it must not allocate either.
        var before = AllocationWindow.Start();
        rig.Controller.Update(Step);

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void AssertAsked(PointProbe probe, Vector3 expected)
    {
        for (var i = 0; i < probe.Calls; i++)
        {
            var asked = probe.Asked[i];
            if (MathF.Abs(asked.X - expected.X) < Tolerance && MathF.Abs(asked.Y - expected.Y) < Tolerance && MathF.Abs(asked.Z - expected.Z) < Tolerance)
            {
                return;
            }
        }

        Assert.Fail($"The probe was not asked at {expected}.");
    }

    private sealed class Rig
    {
        public Rig(Entity pawn, CharacterControllerComponent controller, CasaEngine.Framework.Scene.World.World world)
        {
            Pawn = pawn;
            Controller = controller;
            World = world;
        }

        public Entity Pawn { get; }

        public CharacterControllerComponent Controller { get; }

        public CasaEngine.Framework.Scene.World.World World { get; }

        public Vector3 Root => Pawn.RootComponent!.Position;
    }

    /// <summary>Obstacle probe whose obstacles are small discs (radius <see cref="ObstacleRadius"/>) around fixed points; records what it is asked.</summary>
    private sealed class PointProbe : IMovementObstacleProbe
    {
        private readonly Vector3[] _points;
        private readonly Entity _obstacle = new();

        public PointProbe(params Vector3[] points)
        {
            _points = points;
        }

        public float ObstacleRadius { get; set; } = 0.01f;

        public int Calls { get; private set; }

        public Vector3[] Asked { get; } = new Vector3[64];

        public bool TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)
        {
            if (Calls < Asked.Length)
            {
                Asked[Calls] = candidateRootPosition;
            }

            Calls++;
            for (var i = 0; i < _points.Length; i++)
            {
                var dx = candidateRootPosition.X - _points[i].X;
                var dy = candidateRootPosition.Y - _points[i].Y;
                if (dx * dx + dy * dy < ObstacleRadius * ObstacleRadius)
                {
                    obstacle = _obstacle;
                    return true;
                }
            }

            obstacle = null;
            return false;
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
