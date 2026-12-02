using System.Globalization;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Regions;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// Events of the ground regions (ADR-0255) for characters, evaluated by the character motion system once per step on the
/// position of the root. The regions are squares on the XY plane (Z up): region 1 is [0, 4] x [0, 4], region 2 is [6, 10] x [0, 4]
/// and region 3 is [0, 10] x [0, 4]. A character is moved by teleporting it, so that the step itself does not matter.
/// </summary>
public sealed class GroundRegionEventTests
{
    public enum FieldKind
    {
        None,
        TriangleField,
        WalkMesh,
    }

    private const float Step = 0.5f;

    private static int _frame;

    private static Vector3[] Square(float minX, float maxX) =>
    [
        new(minX, 0f, 0f), new(maxX, 0f, 0f), new(maxX, 4f, 0f), new(minX, 4f, 0f),
    ];

    private static CollisionTriangleMesh TriangleMesh()
    {
        var vertices = new List<Vector3>
        {
            new(-10f, -10f, 0f), new(20f, -10f, 0f), new(20f, 20f, 0f), new(-10f, 20f, 0f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(0, 2, 3) };
        var up = Vector3.UnitZ;
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, up), up);
    }

    private static WalkMeshCollisionField WalkMesh()
    {
        string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        var json =
            "{\"up_axis\":\"z\",\"vertices\":[" +
            $"[{F(-10)},{F(-10)},0],[{F(20)},{F(-10)},0],[{F(20)},{F(20)},0],[{F(-10)},{F(20)},0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/square.walkmesh"));
    }

    private static World CreateWorld(FieldKind kind = FieldKind.None)
    {
        var world = new World();
        switch (kind)
        {
            case FieldKind.TriangleField:
                world.CollisionField = new TriangleMeshCollisionField(TriangleMesh());
                break;
            case FieldKind.WalkMesh:
                world.CollisionField = WalkMesh();
                break;
        }

        world.Update(FrameTime.FromElapsedTime(0f));
        return world;
    }

    private static void AddRegions(World world)
    {
        //  Added in the order 1, 3, 2: the order of addition is not the order of the ids.
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        world.GroundRegions.Add(3, Square(0f, 10f), Vector3.UnitZ);
        world.GroundRegions.Add(2, Square(6f, 10f), Vector3.UnitZ);
    }

    private static CharacterControllerComponent AddCharacter(
        World world, string name, Vector3 position, bool raisesEvents = true)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Gravity = 0f;
        settings.RaisesRegionEvents = raisesEvents;
        controller.Settings = settings;
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        controller.Teleport(position);
        return controller;
    }

    private static List<string> Record(World world)
    {
        var log = new List<string>();
        world.GroundRegions.EventRaised += e => log.Add($"{e.Entity.Name}:{e.Region.Id}:{e.Kind}");
        return log;
    }

    private static void RunStep(World world) => world.Update(FrameTime.FromElapsedTime(Step, ++_frame));

    private static Vector3 At(float x) => new(x, 2f, 0f);

    [Theory]
    [InlineData(FieldKind.None)]
    [InlineData(FieldKind.TriangleField)]
    [InlineData(FieldKind.WalkMesh)]
    public void EnterThenStayThenExit_WhateverTheCollisionField(FieldKind kind)
    {
        var world = CreateWorld(kind);
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var a = AddCharacter(world, "A", At(-2f));
        var log = Record(world);

        RunStep(world);
        Assert.Empty(log);

        a.Teleport(At(2f));
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);

        log.Clear();
        RunStep(world);
        RunStep(world);
        Assert.Equal(["A:1:Inside", "A:1:Inside"], log);

        log.Clear();
        a.Teleport(At(5f));
        RunStep(world);
        Assert.Equal(["A:1:Exited"], log);

        log.Clear();
        RunStep(world);
        Assert.Empty(log);
    }

    [Fact]
    public void KindsAreRaisedByGroups_ExitsThenEntriesThenPresences_InTheOrderOfAddition()
    {
        var world = CreateWorld();
        AddRegions(world);
        //  At x = 2 the character is in 1 and 3.
        var a = AddCharacter(world, "A", At(2f));
        var log = Record(world);
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:3:Entered", "A:1:Inside", "A:3:Inside"], log);

        //  At x = 8 it is in 3 and 2: it leaves 1, enters 2, and is inside 3 (added before 2) and 2.
        log.Clear();
        a.Teleport(At(8f));
        RunStep(world);
        Assert.Equal(["A:1:Exited", "A:2:Entered", "A:3:Inside", "A:2:Inside"], log);

        //  Out of everything: the exits follow the order of addition (3 then 2), not the ids.
        log.Clear();
        a.Teleport(At(12f));
        RunStep(world);
        Assert.Equal(["A:3:Exited", "A:2:Exited"], log);
    }

    [Fact]
    public void CharactersAreEvaluatedInTheOrderOfTheMotionSystem()
    {
        var world = CreateWorld();
        AddRegions(world);
        AddCharacter(world, "A", At(2f));
        AddCharacter(world, "B", At(8f));
        var log = Record(world);

        RunStep(world);

        Assert.Equal(
            [
                "A:1:Entered", "A:3:Entered", "A:1:Inside", "A:3:Inside",
                "B:3:Entered", "B:2:Entered", "B:3:Inside", "B:2:Inside",
            ],
            log);
    }

    [Fact]
    public void ARemovedRegionRaisesAnExit_AndKeepsItsPlaceInTheOrder()
    {
        var world = CreateWorld();
        AddRegions(world);
        var a = AddCharacter(world, "A", At(8f));
        var log = Record(world);
        RunStep(world);

        //  3 and 2 are both left: 3 is removed, 2 stays; the character moves out of 2 at the same time.
        log.Clear();
        world.GroundRegions.Remove(3);
        a.Teleport(At(12f));
        RunStep(world);

        Assert.Equal(["A:3:Exited", "A:2:Exited"], log);

        //  Removed while the character stays in the other one: only an exit.
        log.Clear();
        a.Teleport(At(2f));
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);
        log.Clear();
        world.GroundRegions.Remove(1);
        RunStep(world);
        Assert.Equal(["A:1:Exited"], log);
    }

    [Fact]
    public void ADeactivatedRegionRaisesAnExit_AndAReactivatedOneAnEntry()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        AddCharacter(world, "A", At(2f));
        var log = Record(world);
        RunStep(world);

        log.Clear();
        world.GroundRegions.SetActive(1, false);
        RunStep(world);
        Assert.Equal(["A:1:Exited"], log);

        log.Clear();
        RunStep(world);
        Assert.Empty(log);

        world.GroundRegions.SetActive(1, true);
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);
    }

    [Fact]
    public void AControllerWithoutTheSetting_IsIgnored()
    {
        var world = CreateWorld();
        AddRegions(world);
        AddCharacter(world, "Quiet", At(2f), raisesEvents: false);
        var log = Record(world);

        RunStep(world);
        RunStep(world);

        Assert.Empty(log);
    }

    [Fact]
    public void AHandlerThatChangesTheRegions_TakesEffectAtTheNextStep()
    {
        var world = CreateWorld();
        AddRegions(world);
        AddCharacter(world, "A", At(2f));
        var log = new List<string>();
        world.GroundRegions.EventRaised += e =>
        {
            log.Add($"{e.Region.Id}:{e.Kind}");
            if (e.Kind == GroundRegionEventKind.Entered && e.Region.Id == 1)
            {
                world.GroundRegions.Remove(1);
                world.GroundRegions.Remove(3);
            }
        };

        RunStep(world);

        //  The events of the step were all computed before the handler removed the regions.
        Assert.Equal(["1:Entered", "3:Entered", "1:Inside", "3:Inside"], log);

        log.Clear();
        RunStep(world);
        Assert.Equal(["1:Exited", "3:Exited"], log);
    }

    [Fact]
    public void ACloneStartsWithNoMembership_SoItEntersAtItsFirstStep()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var original = AddCharacter(world, "Original", At(2f));
        RunStep(world);

        var cloneEntity = original.Owner!.Clone();
        cloneEntity.Name = "Clone";
        world.AddEntity(cloneEntity);
        world.Update(FrameTime.FromElapsedTime(0f));
        cloneEntity.RootComponent!.Position = At(2f);
        var log = Record(world);

        RunStep(world);

        Assert.Equal(["Original:1:Inside", "Clone:1:Entered", "Clone:1:Inside"], log);
    }

    [Fact]
    public void RestoringAState_InTheSameRegion_RaisesNoExitAndOneEntry()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var a = AddCharacter(world, "A", At(2f));
        RunStep(world);
        var snapshot = a.CaptureStateSnapshot();
        var log = Record(world);

        a.RestoreStateSnapshot(snapshot);
        RunStep(world);

        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);
        log.Clear();
        RunStep(world);
        Assert.Equal(["A:1:Inside"], log);
    }

    [Fact]
    public void TurningTheSettingOff_ClearsTheMembershipsWithoutEvent_AndTurningItOnEntersAgain()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var a = AddCharacter(world, "A", At(2f));
        RunStep(world);
        var log = Record(world);

        a.Settings.RaisesRegionEvents = false;
        RunStep(world);
        RunStep(world);
        Assert.Empty(log);

        a.Settings.RaisesRegionEvents = true;
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);
    }

    [Fact]
    public void AControllerLeavingTheMotionSystem_ClearsItsMembershipsWithoutEvent()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var a = AddCharacter(world, "A", At(2f));
        RunStep(world);
        var log = Record(world);
        var entity = a.Owner!;

        entity.RemoveComponent(a);
        RunStep(world);
        Assert.Empty(log);
        Assert.Empty(a.GroundRegionMemberships);

        entity.AddComponent(a);
        world.Update(FrameTime.FromElapsedTime(0f));
        RunStep(world);
        Assert.Equal(["A:1:Entered", "A:1:Inside"], log);
    }

    [Fact]
    public void TheMotionSystemClear_ClearsTheMembershipsOfEveryController()
    {
        var world = CreateWorld();
        world.GroundRegions.Add(1, Square(0f, 4f), Vector3.UnitZ);
        var a = AddCharacter(world, "A", At(2f));
        RunStep(world);
        Assert.Single(a.GroundRegionMemberships);

        world.CharacterMotion.Clear();

        Assert.Empty(a.GroundRegionMemberships);
    }

    [Fact]
    public void TheSetting_RoundTripsThroughCloneAndLoad()
    {
        Assert.False(new CharacterControllerSettings().RaisesRegionEvents);
        Assert.True(new CharacterControllerSettings { RaisesRegionEvents = true }.Clone().RaisesRegionEvents);

        var loaded = new CharacterControllerSettings();
        loaded.Load(JObject.Parse("{\"raises_region_events\":true}"));
        Assert.True(loaded.RaisesRegionEvents);
        loaded.Load(JObject.Parse("{}"));
        Assert.True(loaded.RaisesRegionEvents);
        loaded.Load(JObject.Parse("{\"raises_region_events\":false}"));
        Assert.False(loaded.RaisesRegionEvents);
    }

    [Fact]
    public void EvaluatingTheRegions_AllocatesNothingInSteadyState()
    {
        var world = CreateWorld();
        AddRegions(world);
        var a = AddCharacter(world, "A", At(2f));
        var b = AddCharacter(world, "B", At(8f));
        var count = 0;
        world.GroundRegions.EventRaised += _ => count++;
        //  Warm up: the lists reach their capacity and the first events go through.
        for (var i = 0; i < 4; i++)
        {
            a.Teleport(At(i % 2 == 0 ? 2f : 8f));
            RunStep(world);
        }

        var allocatedWithout = Measure(world, a, b, regionsOn: false);
        var allocatedWith = Measure(world, a, b, regionsOn: true);

        Assert.True(count > 0);
        Assert.True(allocatedWith - allocatedWithout < 512, $"Regions: {allocatedWith} bytes, baseline {allocatedWithout}.");
    }

    private static long Measure(World world, CharacterControllerComponent a, CharacterControllerComponent b, bool regionsOn)
    {
        a.Settings.RaisesRegionEvents = regionsOn;
        b.Settings.RaisesRegionEvents = regionsOn;
        RunStep(world);
        RunStep(world);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 200; i++)
        {
            //  The characters keep crossing between regions, so that every kind of event is raised.
            var x = i % 2 == 0 ? 2f : 8f;
            a.Teleport(At(x));
            b.Teleport(At(10f - x));
            RunStep(world);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
