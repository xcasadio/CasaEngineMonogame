using System.Globalization;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// Events of the trigger segments (P10) for characters walking a Z-up walk mesh, evaluated by the character motion system once
/// per step. The mesh is the rectangle [0, 20] x [0, 20] unless said otherwise (its axes are a = X and b = Y, heading 0 is +X,
/// and the intent (cos h, sin h) gives the heading h). A character has a speed of 2 and a step of 0.5 s, so a step is 1 unit
/// long, and its radius is 0.35 unless said otherwise.
/// </summary>
public sealed class SegmentTriggerTests
{
    private const float Step = 0.5f;
    private const float Deflect = MathF.PI / 16f;

    private static WalkMeshCollisionField Rectangle(float minX, float minY, float maxX, float maxY)
    {
        string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        var json =
            "{\"up_axis\":\"z\",\"vertices\":[" +
            $"[{F(minX)},{F(minY)},0],[{F(maxX)},{F(minY)},0],[{F(maxX)},{F(maxY)},0],[{F(minX)},{F(maxY)},0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/rectangle.walkmesh"));
    }

    private static World CreateWorld(float maxX = 20f)
    {
        var world = new World { CollisionField = Rectangle(0f, 0f, maxX, 20f) };
        world.Update(FrameTime.FromElapsedTime(0f));
        return world;
    }

    private static CharacterControllerComponent AddCharacter(
        World world, string name, Vector3 position, Action<CharacterControllerSettings>? configure = null, bool raisesEvents = true)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.Deceleration = float.PositiveInfinity;
        settings.Gravity = 0f;
        settings.RaisesSegmentEvents = raisesEvents;
        configure?.Invoke(settings);
        controller.Settings = settings;
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        controller.Teleport(position, 10);
        return controller;
    }

    private static List<string> Record(World world)
    {
        var log = new List<string>();
        world.SegmentTriggers.EventRaised += e => log.Add($"{e.Entity.Name}:{e.Segment.Id}:{e.Kind}");
        return log;
    }

    private static int _frame;

    private static void RunStep(World world) => world.Update(FrameTime.FromElapsedTime(Step, ++_frame));

    //  The move intent that gives the heading h.
    private static Vector2 Intent(float heading) => new(MathF.Cos(heading), MathF.Sin(heading));

    //  A vertical (parallel to Y) segment at x, from y0 to y1.
    private static void AddLine(World world, int id, float x, float y0, float y1, bool active = true, bool noSlide = false)
        => world.SegmentTriggers.Add(id, new Vector3(x, y0, 0f), new Vector3(x, y1, 0f), "line", active, noSlide);

    [Fact]
    public void TwoCharactersAndTwoSegments_RaiseTheEventsInTheStableOrder()
    {
        var world = CreateWorld();
        //  Added out of order: the segments are evaluated by increasing id.
        AddLine(world, 2, 4.9f, 4f, 6f);
        AddLine(world, 1, 5.2f, 4f, 6f);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var b = AddCharacter(world, "B", new Vector3(5.1f, 5.5f, 0f));
        a.SetMoveIntent(Intent(0f));
        b.SetMoveIntent(Intent(MathF.PI));
        var log = Record(world);

        RunStep(world);

        //  A walks +X from (5, 5): it crosses x = 5.2 (segment 1) and faces it, touches x = 4.9 (segment 2) behind its back.
        //  B walks -X from (5.1, 5.5): it touches x = 5.2 behind its back, crosses x = 4.9 and faces it.
        Assert.Equal(
            [
                "A:1:Crossed", "A:1:TouchBegin", "A:1:Touching", "A:1:Facing",
                "A:2:TouchBegin", "A:2:Touching",
                "B:1:TouchBegin", "B:1:Touching",
                "B:2:Crossed", "B:2:TouchBegin", "B:2:Touching", "B:2:Facing",
            ],
            log);
    }

    [Fact]
    public void TouchingContinues_AndTouchEndIsRaisedWhenTheCharacterMovesAway()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);

        RunStep(world);
        RunStep(world);
        Assert.Equal(["A:1:TouchBegin", "A:1:Touching", "A:1:Facing", "A:1:Touching", "A:1:Facing"], log);

        //  The character did not move so far; now it walks +X, from x = 5 to x = 6, across the line x = 5.2.
        log.Clear();
        a.SetMoveIntent(Intent(0f));
        RunStep(world);
        Assert.Equal(["A:1:Crossed", "A:1:Touching", "A:1:Facing"], log);

        //  Now at x = 6: the segment is 0.8 away, farther than the radius.
        log.Clear();
        RunStep(world);
        Assert.Equal(["A:1:TouchEnd"], log);

        log.Clear();
        RunStep(world);
        Assert.Empty(log);
    }

    [Fact]
    public void ARefusedStep_StillCrossesTheSegmentAtItsLastCandidate()
    {
        //  East wall at x = 6.5: from (6, 5) the one-pass step toward +X is refused (the front probe at x = 7.35 is a wall).
        var world = new World { CollisionField = Rectangle(0f, 0f, 6.5f, 10f) };
        world.Update(FrameTime.FromElapsedTime(0f));
        AddLine(world, 1, 6.2f, 4f, 6f);
        var a = AddCharacter(world, "A", new Vector3(6f, 5f, 0f), s => s.MaxPasses = 1);
        a.SetMoveIntent(Intent(0f));
        var log = Record(world);

        RunStep(world);

        Assert.Equal(6f, a.Owner!.RootComponent!.Position.X, 1e-4f);
        Assert.Equal(["A:1:Crossed", "A:1:TouchBegin", "A:1:Touching", "A:1:Facing"], log);
    }

    [Fact]
    public void CrossingTheLineOutsideTheSegment_IsNotACrossing()
    {
        var world = CreateWorld();
        //  The line x = 5.2 is crossed by the step, but the perpendicular from (5, 5) falls at y = 5, outside [5.6, 6.6].
        AddLine(world, 1, 5.2f, 5.6f, 6.6f);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        a.SetMoveIntent(Intent(0f));
        var log = Record(world);

        RunStep(world);

        Assert.Empty(log);
    }

    [Theory]
    [InlineData(5f, 6f)]
    [InlineData(4f, 5f)]
    public void CrossingExactlyAtAnEndOfTheSegment_IsACrossing(float y0, float y1)
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, y0, y1);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        a.SetMoveIntent(Intent(0f));
        var log = Record(world);

        RunStep(world);

        Assert.Equal(["A:1:Crossed", "A:1:TouchBegin", "A:1:Touching", "A:1:Facing"], log);
    }

    [Fact]
    public void ACrossingIsReportedOnce_WhateverTheCharacterStopsExactlyOnTheLine()
    {
        var world = CreateWorld();
        AddLine(world, 1, 6f, 4f, 6f);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f), s =>
        {
            s.Radius = 1.5f;
            s.Height = 3f;
        });
        a.SetMoveIntent(Intent(0f));
        var log = Record(world);

        //  Step 1 ends exactly on the line (x = 6), step 2 leaves it. The point on the line is on the positive side.
        RunStep(world);
        RunStep(world);
        RunStep(world);

        Assert.Equal(1, log.Count(entry => entry.EndsWith(":Crossed", StringComparison.Ordinal)));
    }

    [Fact]
    public void Facing_DependsOnTheSideOfTheSegmentTheCharacterIsOn_AndOnTheHalfAngle()
    {
        var world = CreateWorld();
        AddLine(world, 1, 10f, 0f, 20f);
        //  West of the segment looking east, then east of it looking east.
        var west = AddCharacter(world, "West", new Vector3(9.9f, 5f, 0f));
        var east = AddCharacter(world, "East", new Vector3(10.1f, 8f, 0f));
        west.SetMoveIntent(Intent(0f));
        east.SetMoveIntent(Intent(0f));
        var log = Record(world);

        RunStep(world);

        Assert.Contains("West:1:Facing", log);
        Assert.DoesNotContain("East:1:Facing", log);
        Assert.Contains("East:1:Touching", log);
    }

    [Fact]
    public void Facing_UsesTheHalfAngleOfTheSystem()
    {
        //  Heading 45 degrees (toward +X, +Y): the vector to the segment x = 5.2 is along +X.
        var narrow = CreateWorld();
        narrow.SegmentTriggers.FacingHalfAngle = MathF.PI / 6f;
        AddLine(narrow, 1, 5.2f, 4f, 6f);
        var a = AddCharacter(narrow, "A", new Vector3(5f, 5f, 0f));
        a.SetMoveIntent(Intent(-MathF.PI / 4f));
        var narrowLog = Record(narrow);
        RunStep(narrow);
        Assert.DoesNotContain("A:1:Facing", narrowLog);

        var wide = CreateWorld();
        wide.SegmentTriggers.FacingHalfAngle = MathF.PI / 3f;
        AddLine(wide, 1, 5.2f, 4f, 6f);
        var b = AddCharacter(wide, "A", new Vector3(5f, 5f, 0f));
        b.SetMoveIntent(Intent(-MathF.PI / 4f));
        var wideLog = Record(wide);
        RunStep(wide);
        Assert.Contains("A:1:Facing", wideLog);

        Assert.Throws<ArgumentOutOfRangeException>(() => wide.SegmentTriggers.FacingHalfAngle = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => wide.SegmentTriggers.FacingHalfAngle = MathF.PI + 0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => wide.SegmentTriggers.FacingHalfAngle = float.NaN);
    }

    [Fact]
    public void ACharacterOnTheSegment_FacesIt()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5f, 4f, 6f);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);

        RunStep(world);

        Assert.Equal(["A:1:TouchBegin", "A:1:Touching", "A:1:Facing"], log);
    }

    [Fact]
    public void AnInactiveSegment_RaisesNothing_AndEndsTheTouchWhenItBecomesInactive()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f, active: false);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);

        RunStep(world);
        Assert.Empty(log);

        world.SegmentTriggers.SetActive(1, true);
        RunStep(world);
        Assert.Equal(["A:1:TouchBegin", "A:1:Touching", "A:1:Facing"], log);

        log.Clear();
        world.SegmentTriggers.SetActive(1, false);
        RunStep(world);
        Assert.Equal(["A:1:TouchEnd"], log);
    }

    [Fact]
    public void AMovedSegment_IsEvaluatedAtItsNewPlace()
    {
        var world = CreateWorld();
        AddLine(world, 1, 15f, 4f, 6f);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);

        RunStep(world);
        Assert.Empty(log);

        world.SegmentTriggers.Move(1, new Vector3(5.2f, 4f, 0f), new Vector3(5.2f, 6f, 0f));
        RunStep(world);
        Assert.Equal(["A:1:TouchBegin", "A:1:Touching", "A:1:Facing"], log);

        log.Clear();
        world.SegmentTriggers.Move(1, new Vector3(15f, 4f, 0f), new Vector3(15f, 6f, 0f));
        RunStep(world);
        Assert.Equal(["A:1:TouchEnd"], log);
    }

    [Fact]
    public void ARemovedSegment_EndsTheTouch_InTheOrderOfTheIds()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f);
        AddLine(world, 2, 5.1f, 4f, 6f);
        AddLine(world, 3, 5.3f, 4f, 6f);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);

        RunStep(world);
        log.Clear();
        world.SegmentTriggers.Remove(2);
        RunStep(world);

        Assert.Equal(["A:1:Touching", "A:1:Facing", "A:2:TouchEnd", "A:3:Touching", "A:3:Facing"], log);
    }

    [Fact]
    public void ACharacterWithoutTheSetting_IsNotEvaluated()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f), raisesEvents: false);
        var log = Record(world);

        RunStep(world);

        Assert.Empty(log);
    }

    [Fact]
    public void AHandler_CanChangeTheSegments_WithoutDisturbingTheEvaluation()
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f);
        AddLine(world, 2, 5.1f, 4f, 6f);
        AddCharacter(world, "A", new Vector3(5f, 5f, 0f));
        var log = Record(world);
        world.SegmentTriggers.EventRaised += e =>
        {
            if (e.Kind == SegmentEventKind.TouchBegin && e.Segment.Id == 1)
            {
                world.SegmentTriggers.Remove(1);
                world.SegmentTriggers.Add(0, new Vector3(5f, 0f, 0f), new Vector3(5f, 1f, 0f));
            }
        };

        RunStep(world);

        //  The segment removed by the handler is still reported for this step; the removal applies from the next one.
        Assert.Equal(
            ["A:1:TouchBegin", "A:1:Touching", "A:1:Facing", "A:2:TouchBegin", "A:2:Touching", "A:2:Facing"],
            log);

        log.Clear();
        RunStep(world);
        Assert.Equal(["A:1:TouchEnd", "A:2:Touching", "A:2:Facing"], log);
    }

    // No slide

    [Fact]
    public void ANoSlideSegment_LimitsTheNextStepToTwoDeflectionPasses_AndOnlyThatStep()
    {
        //  East wall at x = 6.5, probes at a radius of 1: with 16 passes the heading turns to -pi/4 and the step is walked, with
        //  two passes it only reaches -pi/8 and the step is refused.
        var world = new World { CollisionField = Rectangle(0f, 0f, 6.5f, 10f) };
        world.Update(FrameTime.FromElapsedTime(0f));
        AddLine(world, 1, 5.2f, 4f, 6f, noSlide: true);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f), s =>
        {
            s.Radius = 1f;
            s.Height = 2f;
            s.ProbeAngle = MathF.PI / 2f;
            s.DeflectStep = Deflect;
        });
        var root = a.Owner!.RootComponent!;

        //  Step 1 has no intent: the segment is touched, the next step is limited.
        RunStep(world);
        a.SetMoveIntent(Intent(0f));
        world.SegmentTriggers.SetActive(1, false);

        RunStep(world);
        Assert.Equal(5f, root.Position.X, 1e-4f);
        Assert.Equal(-2f * Deflect, a.CurrentHeading, 1e-4f);

        //  The segment was not touched at step 2: step 3 is free.
        RunStep(world);
        Assert.Equal(-MathF.PI / 4f, a.CurrentHeading, 1e-4f);
        Assert.Equal(5f + MathF.Cos(MathF.PI / 4f), root.Position.X, 1e-4f);
    }

    [Fact]
    public void ASlidingSegment_DoesNotLimitTheNextStep()
    {
        var world = new World { CollisionField = Rectangle(0f, 0f, 6.5f, 10f) };
        world.Update(FrameTime.FromElapsedTime(0f));
        AddLine(world, 1, 5.2f, 4f, 6f, noSlide: false);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f), s =>
        {
            s.Radius = 1f;
            s.Height = 2f;
            s.ProbeAngle = MathF.PI / 2f;
            s.DeflectStep = Deflect;
        });

        RunStep(world);
        a.SetMoveIntent(Intent(0f));
        RunStep(world);

        Assert.Equal(-MathF.PI / 4f, a.CurrentHeading, 1e-4f);
    }

    // Settings and cost

    [Fact]
    public void RaisesSegmentEvents_RoundTripsThroughCloneAndLoad()
    {
        Assert.False(new CharacterControllerSettings().RaisesSegmentEvents);
        Assert.True(new CharacterControllerSettings { RaisesSegmentEvents = true }.Clone().RaisesSegmentEvents);

        var loaded = new CharacterControllerSettings();
        loaded.Load(JObject.Parse("{\"raises_segment_events\":true}"));
        Assert.True(loaded.RaisesSegmentEvents);
    }

    [Fact]
    public void EvaluatingTheSegments_AllocatesNothing()
    {
        var allocatedWithout = Measure(false);
        var allocatedWith = Measure(true);
        Assert.True(allocatedWith - allocatedWithout < 512, $"Segments: {allocatedWith} bytes, baseline {allocatedWithout}.");
    }

    private static long Measure(bool withSegments)
    {
        var world = CreateWorld();
        AddLine(world, 1, 5.2f, 4f, 6f);
        AddLine(world, 2, 5.1f, 4f, 6f, noSlide: true);
        var a = AddCharacter(world, "A", new Vector3(5f, 5f, 0f), raisesEvents: withSegments);
        var b = AddCharacter(world, "B", new Vector3(5.1f, 5.5f, 0f), raisesEvents: withSegments);
        var count = 0;
        world.SegmentTriggers.EventRaised += _ => count++;

        //  The characters walk back and forth over the segments.
        void Walk(int steps)
        {
            for (var i = 0; i < steps; i++)
            {
                var heading = (i / 4) % 2 == 0 ? 0f : MathF.PI;
                a.SetMoveIntent(Intent(heading) * 0.2f);
                b.SetMoveIntent(Intent(MathF.PI - heading) * 0.2f);
                RunStep(world);
            }
        }

        Walk(64);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Walk(1000);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(!withSegments || count > 1000, $"Only {count} events were raised.");
        return allocated;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
