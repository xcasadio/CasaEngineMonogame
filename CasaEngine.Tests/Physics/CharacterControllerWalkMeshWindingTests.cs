using System.Globalization;
using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The sense of a walk heading follows the winding of the walk mesh: it grows clockwise seen from +up on a counter-clockwise
/// mesh and counter-clockwise on a clockwise one, so that a clockwise mesh is the exact mirror image of a counter-clockwise one.
/// The meshes are Z-up rectangles (a = X, b = Y). The move intent (x, y) is the world direction (x, -y), whatever the mesh, so the
/// intent (cos t, sin t) walks toward the world direction at the angle t south of east. The characters have a radius of 1 and a
/// step of 1, a probe angle of 90 degrees and a deflect step of 11.25 degrees, like <see cref="CharacterControllerWalkMeshTests"/>.
/// </summary>
public sealed class CharacterControllerWalkMeshWindingTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;
    private const float Deflect = MathF.PI / 16f;
    private const float Degrees = MathF.PI / 180f;

    //  Rectangle [minX, maxX] x [minY, maxY] of two triangles (ids 10 and 11) with the declared winding, the vertices listed in the
    //  order that gives that winding.
    private static WalkMeshCollisionField Rectangle(bool clockwise, float minX, float minY, float maxX, float maxY)
    {
        string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        var vertices = clockwise
            ? $"[{F(minX)},{F(minY)},0],[{F(minX)},{F(maxY)},0],[{F(maxX)},{F(maxY)},0],[{F(maxX)},{F(minY)},0]"
            : $"[{F(minX)},{F(minY)},0],[{F(maxX)},{F(minY)},0],[{F(maxX)},{F(maxY)},0],[{F(minX)},{F(maxY)},0]";
        var json =
            $"{{\"up_axis\":\"z\",\"winding\":\"{(clockwise ? "cw" : "ccw")}\",\"vertices\":[{vertices}]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/rectangle.walkmesh"));
    }

    //  The counter-clockwise rectangle, or its mirror image: y negated, the indices of the vertices and of the triangles kept, which
    //  makes the mesh clockwise.
    private static WalkMeshCollisionField MirrorableRectangle(bool mirrored, float minX, float minY, float maxX, float maxY)
    {
        string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        float Y(float y) => mirrored ? -y : y;
        var json =
            $"{{\"up_axis\":\"z\",\"winding\":\"{(mirrored ? "cw" : "ccw")}\",\"vertices\":[" +
            $"[{F(minX)},{F(Y(minY))},0],[{F(maxX)},{F(Y(minY))},0],[{F(maxX)},{F(Y(maxY))},0],[{F(minX)},{F(Y(maxY))},0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/mirrorable.walkmesh"));
    }

    private static Rig CreateRig(
        WalkMeshCollisionField field, Vector3 position, Action<CharacterControllerSettings> configure = null, IMovementObstacleProbe probe = null)
    {
        var world = new World { CollisionField = field, MovementObstacleProbe = probe };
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
        configure?.Invoke(settings);
        entity.AddComponent(controller);
        entity.RootComponent!.Position = position;
        return new Rig(entity, controller, world);
    }

    //  The move intent that walks toward the world direction at the angle t south of east: (cos t, -sin t) in the world.
    private static Vector2 Intent(float southOfEast) => new(MathF.Cos(southOfEast), MathF.Sin(southOfEast));

    // The repro: a wall straight ahead or oblique, on both windings

    [Theory]
    //  Counter-clockwise: head-on, the front correction goes by the side +1 of the tie and turns toward +Y (north).
    [InlineData(false, 0f, -45f)]
    [InlineData(false, 30f, 52.5f)]
    [InlineData(false, -30f, -52.5f)]
    //  Clockwise: the stored edge of the wall runs toward -Y, so the tie turns toward south; the oblique cases end where they do on
    //  the counter-clockwise mesh, since the same world scenario turns the same way on the same geometry.
    [InlineData(true, 0f, 45f)]
    [InlineData(true, 30f, 52.5f)]
    [InlineData(true, -30f, -52.5f)]
    public void Wall_OnAnyWinding_TheStepSlidesAlongTheWall(bool clockwise, float southOfEastDegrees, float finalSouthOfEastDegrees)
    {
        //  East wall at x = 6.5, 16 passes. The heading turns until the front probe (5 + 2 cos t) is inside, and the step is walked.
        var rig = CreateRig(Rectangle(clockwise, 0f, 0f, 6.5f, 10f), new Vector3(5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(southOfEastDegrees * Degrees));

        rig.Controller.Update(Step);

        var final = finalSouthOfEastDegrees * Degrees;
        Assert.Equal(5f + MathF.Cos(final), rig.Root.X, Tolerance);
        Assert.Equal(5f - MathF.Sin(final), rig.Root.Y, Tolerance);
        Assert.Equal(clockwise ? -final : final, rig.Controller.CurrentHeading, Tolerance);
        Assert.True(Vector3.Distance(rig.Root, new Vector3(5f, 5f, 0f)) > 0.9f);
    }

    [Fact]
    public void HeadingOfADirection_IsTheMirrorOnAClockwiseMesh()
    {
        var ccw = Rectangle(false, 0f, 0f, 1f, 1f);
        var cw = Rectangle(true, 0f, 0f, 1f, 1f);
        Assert.Equal(1f, ccw.HeadingSign);
        Assert.Equal(-1f, cw.HeadingSign);

        ccw.GetHeadingDirection(0.7f, out var ccwA, out var ccwB);
        cw.GetHeadingDirection(0.7f, out var cwA, out var cwB);
        Assert.Equal(MathF.Cos(0.7f), ccwA);
        Assert.Equal(-MathF.Sin(0.7f), ccwB);
        Assert.Equal(ccwA, cwA);
        Assert.Equal(-ccwB, cwB);

        Assert.Equal(0.7f, ccw.GetHeadingOfDirection(ccwA, ccwB), Tolerance);
        Assert.Equal(0.7f, cw.GetHeadingOfDirection(cwA, cwB), Tolerance);
    }

    // The mirror property

    public sealed record Scenario(
        string Name, Vector4 Rect, Vector2 Start, Vector2[] Intents, Vector2[] Obstacles, Action<CharacterControllerSettings> Configure, bool MustMove = true);

    public static IEnumerable<object[]> Scenarios()
    {
        var east = Intent(0f);
        yield return [new Scenario(
            "Head-on wall (exact tie)", new Vector4(0f, 0f, 6.5f, 10f), new Vector2(5f, 5f), [east, east, east, east], [], null)];
        yield return [new Scenario(
            "Oblique wall, two passes", new Vector4(0f, 0f, 6.6f, 10f), new Vector2(5f, 5f),
            [Intent(30f * Degrees), Intent(-30f * Degrees), Intent(30f * Degrees), Intent(-30f * Degrees)], [], s => s.MaxPasses = 2)];
        yield return [new Scenario(
            "Wall at a corner", new Vector4(0f, 0f, 6.5f, 6.2f), new Vector2(5f, 5.5f),
            [Intent(-30f * Degrees), east, Intent(80f * Degrees), Intent(-80f * Degrees), Intent(170f * Degrees)], [], null)];
        yield return [new Scenario(
            "Obstacle on the minus side", new Vector4(0f, 0f, 20f, 10f), new Vector2(5f, 5f),
            [east, east, east], [new Vector2(6f, 6f)], null)];
        yield return [new Scenario(
            "Obstacle on the plus side and one ahead", new Vector4(0f, 0f, 20f, 10f), new Vector2(5f, 5f),
            [east, east, Intent(20f * Degrees)], [new Vector2(6f, 4f), new Vector2(8f, 5f)], null)];
        yield return [new Scenario(
            "Obstacle straight ahead (tie)", new Vector4(0f, 0f, 20f, 10f), new Vector2(5f, 5f),
            [east, east, east], [new Vector2(7f, 5f)], null)];
        yield return [new Scenario(
            "Wall on one side and an obstacle on the other", new Vector4(0f, 4.5f, 20f, 10f), new Vector2(5f, 5f),
            [east, east, east], [new Vector2(6f, 6f)], null)];
        yield return [new Scenario(
            "Corridor: both sides are walls", new Vector4(0f, 4.5f, 10f, 5.5f), new Vector2(5f, 5f),
            [east, east], [], s => s.MaxPasses = 4, MustMove: false)];
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void AClockwiseMesh_BehavesAsTheExactMirrorOfTheCounterClockwiseOne(Scenario scenario)
    {
        var ccw = Run(scenario, mirrored: false);
        var cw = Run(scenario, mirrored: true);

        Assert.Equal(ccw.Count, cw.Count);
        for (var i = 0; i < ccw.Count; i++)
        {
            Assert.Equal(ccw[i].Position.X, cw[i].Position.X, 1e-5f);
            Assert.Equal(ccw[i].Position.Y, -cw[i].Position.Y, 1e-5f);
            Assert.Equal(ccw[i].Position.Z, cw[i].Position.Z, 1e-5f);
            Assert.Equal(ccw[i].TriangleId, cw[i].TriangleId);
            Assert.Equal(ccw[i].Heading, cw[i].Heading, 1e-5f);
        }

        var start = new Vector3(scenario.Start.X, scenario.Start.Y, 0f);
        var moved = ccw.Any(sample => Vector3.Distance(sample.Position, start) > 1e-3f);
        Assert.True(scenario.MustMove == moved, $"{scenario.Name}: moved = {moved}, last position {ccw[^1].Position}");
    }

    private readonly record struct Sample(Vector3 Position, int TriangleId, float Heading);

    private static List<Sample> Run(Scenario scenario, bool mirrored)
    {
        float Y(float y) => mirrored ? -y : y;
        var rect = scenario.Rect;
        var field = MirrorableRectangle(mirrored, rect.X, rect.Y, rect.Z, rect.W);
        var probe = scenario.Obstacles.Length > 0
            ? new PointProbe(scenario.Obstacles.Select(o => new Vector3(o.X, Y(o.Y), 0f)).ToArray())
            : null;
        var rig = CreateRig(field, new Vector3(scenario.Start.X, Y(scenario.Start.Y), 0f), scenario.Configure, probe);

        var samples = new List<Sample>();
        foreach (var intent in scenario.Intents)
        {
            //  The mirror image of a walk is the walk of the mirrored intent: its y component is negated.
            rig.Controller.SetMoveIntent(mirrored ? new Vector2(intent.X, -intent.Y) : intent);
            rig.Controller.Update(Step);
            samples.Add(new Sample(rig.Root, rig.Controller.CurrentTriangleId, rig.Controller.CurrentHeading));
        }

        return samples;
    }

    // Interaction target and facing

    [Fact]
    public void TryFindInteractionTarget_OnAClockwiseMesh_FacesTheDirectionOfTheLastStep()
    {
        foreach (var clockwise in new[] { false, true })
        {
            //  The character walks toward the south-east (30 degrees south of east) and so faces it, on either winding.
            var rig = CreateRig(Rectangle(clockwise, 0f, 0f, 40f, 40f), new Vector3(10f, 10f, 0f));
            rig.Controller.SetMoveIntent(Intent(30f * Degrees));
            rig.Controller.Update(Step);
            rig.Controller.Stop();
            Assert.Equal(clockwise ? -30f * Degrees : 30f * Degrees, rig.Controller.CurrentHeading, Tolerance);

            var southEast = AddTarget(rig, "South-east", new Vector2(MathF.Cos(30f * Degrees), -MathF.Sin(30f * Degrees)), 2f);
            var northEast = AddTarget(rig, "North-east", new Vector2(MathF.Cos(30f * Degrees), MathF.Sin(30f * Degrees)), 2f);

            Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 20f * Degrees, 1f, out var target));
            Assert.Same(southEast.Owner, target);

            rig.World.Solids.Remove(southEast);
            Assert.False(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 20f * Degrees, 1f, out _));
            Assert.NotNull(northEast);
        }
    }

    private static SolidCylinderComponent AddTarget(Rig rig, string name, Vector2 direction, float distance)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, rig.World);
        var solid = new SolidCylinderComponent { Radius = 0.5f, HalfHeight = 1f, IsSolid = true, IsInteractive = true };
        entity.AddComponent(solid);
        entity.RootComponent!.Position = new Vector3(rig.Root.X + direction.X * distance, rig.Root.Y + direction.Y * distance, rig.Root.Z);
        rig.World.Solids.Add(solid);
        return solid;
    }

    [Fact]
    public void FacingEvent_OnAClockwiseMesh_UsesTheHeadingInTheSenseOfTheMesh()
    {
        foreach (var clockwise in new[] { false, true })
        {
            var world = new World { CollisionField = Rectangle(clockwise, 0f, 0f, 20f, 20f) };
            world.Update(FrameTime.FromElapsedTime(0f));
            world.SegmentTriggers.FacingHalfAngle = 30f * Degrees;
            //  Two segments a little ahead of (5, 5), each perpendicular to the direction it lies in: the south-east one is in front of
            //  a character walking south-east, the north-east one is 60 degrees to its side.
            var sin = MathF.Sin(30f * Degrees);
            var cos = MathF.Cos(30f * Degrees);
            var southEast = new Vector3(5f + 0.2f * cos, 5f - 0.2f * sin, 0f);
            var northEast = new Vector3(5f + 0.2f * cos, 5f + 0.2f * sin, 0f);
            world.SegmentTriggers.Add(1, southEast + new Vector3(0.5f * sin, 0.5f * cos, 0f), southEast - new Vector3(0.5f * sin, 0.5f * cos, 0f), "line", true, false);
            world.SegmentTriggers.Add(2, northEast + new Vector3(-0.5f * sin, 0.5f * cos, 0f), northEast - new Vector3(-0.5f * sin, 0.5f * cos, 0f), "line", true, false);

            var entity = new Entity { Name = "C", RootComponent = new TestSceneComponent() };
            var controller = new CharacterControllerComponent();
            controller.Settings.MaxHorizontalSpeed = 2f;
            controller.Settings.Acceleration = float.PositiveInfinity;
            controller.Settings.Deceleration = float.PositiveInfinity;
            controller.Settings.Gravity = 0f;
            controller.Settings.RaisesSegmentEvents = true;
            entity.AddComponent(controller);
            world.AddEntity(entity);
            world.Update(FrameTime.FromElapsedTime(0f));
            controller.Teleport(new Vector3(5f, 5f, 0f), 10);
            controller.SetMoveIntent(Intent(30f * Degrees));

            var log = new List<string>();
            world.SegmentTriggers.EventRaised += e => log.Add($"{e.Segment.Id}:{e.Kind}");
            world.Update(FrameTime.FromElapsedTime(Step, 1));

            Assert.Contains("1:Touching", log);
            Assert.Contains("2:Touching", log);
            Assert.Contains("1:Facing", log);
            Assert.DoesNotContain("2:Facing", log);
        }
    }

    // Input heading offset and orientation

    [Fact]
    public void InputHeadingOffset_OnAClockwiseMesh_TurnsTheOtherWay_ForAPlayerIntentOnly()
    {
        //  An offset of a quarter turn: clockwise seen from +Z on a counter-clockwise mesh (heading 0 is +X, so -Y), counter-clockwise on
        //  a clockwise one (+Y). The heading has the same value, since the sense of the heading is mirrored too.
        var rig = CreateRig(Rectangle(true, 0f, 0f, 20f, 20f), new Vector3(5f, 5f, 0f), s => s.InputHeadingOffset = MathF.PI / 2f);

        rig.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Player);
        rig.Controller.Update(Step);
        Assert.Equal(MathF.PI / 2f, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(5f, rig.Root.X, Tolerance);
        Assert.Equal(6f, rig.Root.Y, Tolerance);

        rig.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Other);
        rig.Controller.Update(Step);
        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(6f, rig.Root.X, Tolerance);
        Assert.Equal(6f, rig.Root.Y, Tolerance);

        var counterClockwise = CreateRig(Rectangle(false, 0f, 0f, 20f, 20f), new Vector3(5f, 5f, 0f), s => s.InputHeadingOffset = MathF.PI / 2f);
        counterClockwise.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Player);
        counterClockwise.Controller.Update(Step);
        Assert.Equal(MathF.PI / 2f, counterClockwise.Controller.CurrentHeading, Tolerance);
        Assert.Equal(4f, counterClockwise.Root.Y, Tolerance);
    }

    [Fact]
    public void OrientToHeading_GivesTheSameWorldOrientationOnBothWindings()
    {
        //  The intent (cos 1, sin 1) walks toward the world direction 1 radian south of east: an orientation of -1 radian about +Z.
        foreach (var clockwise in new[] { false, true })
        {
            var rig = CreateRig(Rectangle(clockwise, 0f, 0f, 20f, 20f), new Vector3(5f, 5f, 0f), s => s.OrientToHeading = true);
            rig.Controller.SetMoveIntent(Intent(1f));
            rig.Controller.Update(Step);

            Assert.Equal(clockwise ? -1f : 1f, rig.Controller.CurrentHeading, Tolerance);
            var expected = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -1f);
            var orientation = rig.Pawn.RootComponent!.Orientation;
            Assert.Equal(expected.X, orientation.X, Tolerance);
            Assert.Equal(expected.Y, orientation.Y, Tolerance);
            Assert.Equal(expected.Z, orientation.Z, Tolerance);
            Assert.Equal(expected.W, orientation.W, Tolerance);
        }
    }

    private sealed class Rig
    {
        public Rig(Entity pawn, CharacterControllerComponent controller, World world)
        {
            Pawn = pawn;
            Controller = controller;
            World = world;
        }

        public Entity Pawn { get; }

        public CharacterControllerComponent Controller { get; }

        public World World { get; }

        public Vector3 Root => Pawn.RootComponent!.Position;
    }

    /// <summary>Obstacle probe whose obstacles are small discs around fixed points.</summary>
    private sealed class PointProbe : IMovementObstacleProbe
    {
        private readonly Vector3[] _points;
        private readonly Entity _obstacle = new();

        public PointProbe(params Vector3[] points)
        {
            _points = points;
        }

        public bool TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)
        {
            for (var i = 0; i < _points.Length; i++)
            {
                var dx = candidateRootPosition.X - _points[i].X;
                var dy = candidateRootPosition.Y - _points[i].Y;
                if (dx * dx + dy * dy < 0.01f * 0.01f)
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
