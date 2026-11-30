using System.Globalization;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// Fixed step, step hooks, motion requests and heading offset of the character motion on a walk mesh (P6, P7 and P8). The walk
/// meshes are Z-up rectangles split along the diagonal from (minX, minY) to (maxX, maxY): triangle 10 is the one below it
/// (y &lt;= x) and triangle 11 the one above it. A character has a speed of 2 and a step of 0.5 s unless said otherwise, so it
/// walks 1 unit per step, and its radius is 0.35.
/// </summary>
public sealed class CharacterMotionWalkMeshTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;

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

    private static Rig CreateWalkMeshRig(Vector3 position, int triangleId, float speed = 2f, Action<CharacterControllerSettings>? configure = null)
    {
        var world = new World { CollisionField = Rectangle(0f, 0f, 10f, 10f) };
        var rig = CreateRig(world, speed, configure);
        rig.Controller.Teleport(position, triangleId);
        return rig;
    }

    private static Rig CreateRig(World world, float speed, Action<CharacterControllerSettings>? configure = null)
    {
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.MaxHorizontalSpeed = speed;
        settings.Acceleration = float.PositiveInfinity;
        settings.Deceleration = float.PositiveInfinity;
        settings.Gravity = 0f;
        configure?.Invoke(settings);
        controller.Settings = settings;
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return new Rig(world, entity, controller);
    }

    private static Entity CreateTarget(World world, Vector3 position)
    {
        var target = new Entity { RootComponent = new TestSceneComponent() };
        target.RootComponent.Position = position;
        world.AddEntity(target);
        world.Update(FrameTime.FromElapsedTime(0f));
        return target;
    }

    private static void RunSteps(Rig rig, int count, Action<int>? beforeFrame = null)
    {
        for (var frame = 1; frame <= count; frame++)
        {
            beforeFrame?.Invoke(frame);
            rig.World.Update(FrameTime.FromElapsedTime(Step, frame));
        }
    }

    // Step hooks and the fixed step

    [Fact]
    public void StepHooks_RunOncePerFixedStep_BeforeAndAfterTheMovement()
    {
        var rig = CreateWalkMeshRig(new Vector3(5f, 5f, 0f), 10);
        rig.World.CharacterMotion.FixedTimeStep = 0.1f;
        rig.Controller.SetMoveIntent(Vector2.UnitX);
        var log = new List<string>();
        string Format(string tag, float dt) => string.Create(CultureInfo.InvariantCulture, $"{tag}{rig.Pawn.RootComponent!.Position.X:0.00}:{dt:0.00}");
        rig.World.CharacterMotion.BeforeStep += dt => log.Add(Format("B", dt));
        rig.World.CharacterMotion.AfterStep += dt => log.Add(Format("A", dt));

        rig.World.Update(FrameTime.FromElapsedTime(0.35f, 1));

        //  Three whole steps of 0.1 s at speed 2: 0.2 units each, the hook before sees the position before the step and the hook
        //  after the position after it.
        Assert.Equal(3, rig.World.CharacterMotion.ExecutedFixedStepCount);
        Assert.Equal(
            ["B5.00:0.10", "A5.20:0.10", "B5.20:0.10", "A5.40:0.10", "B5.40:0.10", "A5.60:0.10"],
            log);
    }

    [Fact]
    public void FixedStep_RunsTheStepsOfTheElapsedTime_AndCarriesTheRemainder()
    {
        var world = new World();
        world.CharacterMotion.FixedTimeStep = 0.25f;
        var beforeCount = 0;
        var afterCount = 0;
        world.CharacterMotion.BeforeStep += _ => beforeCount++;
        world.CharacterMotion.AfterStep += _ => afterCount++;

        world.Update(FrameTime.FromElapsedTime(0.5f, 1));
        Assert.Equal(2, world.CharacterMotion.ExecutedFixedStepCount);

        world.Update(FrameTime.FromElapsedTime(0.125f, 2));
        Assert.Equal(2, world.CharacterMotion.ExecutedFixedStepCount);

        world.Update(FrameTime.FromElapsedTime(0.125f, 3));
        Assert.Equal(3, world.CharacterMotion.ExecutedFixedStepCount);
        Assert.Equal(3, beforeCount);
        Assert.Equal(3, afterCount);
    }

    [Fact]
    public void StepHooks_AllocateNothing()
    {
        var world = new World();
        world.CharacterMotion.FixedTimeStep = 0.25f;
        var calls = 0;
        Action<float> hook = _ => calls++;
        world.CharacterMotion.BeforeStep += hook;
        world.CharacterMotion.AfterStep += hook;
        for (var frame = 1; frame <= 8; frame++)
        {
            world.CharacterMotion.Update(FrameTime.FromElapsedTime(0.25f, frame));
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 9; frame <= 1000; frame++)
        {
            world.CharacterMotion.Update(FrameTime.FromElapsedTime(0.25f, frame));
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(2000, calls);
        Assert.True(allocated < 1024, $"Allocated {allocated} bytes over 992 steps with two step hooks.");
    }

    [Fact]
    public void FixedStep_IsReadFromTheWorldData_AndAWorldWithoutTheKeyKeepsTheCodeValue()
    {
        var world = new World { CharacterMotionFixedTimeStep = 1f / 30f };
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, node);

        Assert.Equal(1f / 30f, (float)node["character_motion_fixed_step"]!, Tolerance);

        var loaded = new World();
        loaded.Load(node);
        Assert.Equal(1f / 30f, loaded.CharacterMotionFixedTimeStep, Tolerance);
        Assert.Equal(1f / 30f, loaded.CharacterMotion.FixedTimeStep, Tolerance);

        var untouched = new World { CharacterMotionFixedTimeStep = 0.5f };
        var withoutKey = new JObject();
        EditorEntityJsonSerializer.SaveWorld(new World(), withoutKey);
        Assert.False(withoutKey.ContainsKey("character_motion_fixed_step"));
        untouched.Load(withoutKey);
        Assert.Equal(0.5f, untouched.CharacterMotionFixedTimeStep);
    }

    // MoveTo

    [Fact]
    public void MoveTo_ZUp_WalksToAPoint_AlongBothHorizontalAxes()
    {
        var rig = CreateWalkMeshRig(new Vector3(5f, 5f, 0f), 10);

        var toEast = rig.World.CharacterMotion.MoveTo(rig.Pawn, new Vector3(9f, 5f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 8);
        Assert.True(toEast.HasReachedDestination);
        Assert.False(toEast.IsActive);
        Assert.Equal(9f, rig.Root.X, 0.1f);
        Assert.Equal(5f, rig.Root.Y, 0.1f);

        //  Toward +Y: the intent of the request maps (x, y) onto (X, -Y) on a Z-up mesh.
        var toNorth = rig.World.CharacterMotion.MoveTo(rig.Pawn, new Vector3(9f, 8f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 8);
        Assert.True(toNorth.HasReachedDestination);
        Assert.Equal(9f, rig.Root.X, 0.1f);
        Assert.Equal(8f, rig.Root.Y, 0.1f);
        Assert.Equal(0f, rig.Root.Z, Tolerance);
    }

    [Fact]
    public void MoveTo_ArrivalRadius_StopsBeforeThePointWithoutAnySolid()
    {
        var rig = CreateWalkMeshRig(new Vector3(2f, 5f, 0f), 10);

        var handle = rig.World.CharacterMotion.MoveTo(
            rig.Pawn, new Vector3(9f, 5f, 0f), new CharacterMoveToOptions { ArrivalRadius = 3.5f, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(rig, 12);

        //  Steps of 1 unit: at x = 5 the point is 4 away, at x = 6 it is 3 away, inside the radius.
        Assert.True(handle.HasReachedDestination);
        Assert.Equal(6f, rig.Root.X, 0.1f);
    }

    [Fact]
    public void MoveTo_FollowsAnEntityThatMoves()
    {
        var rig = CreateWalkMeshRig(new Vector3(1f, 5f, 0f), 10);
        var target = CreateTarget(rig.World, new Vector3(9f, 5f, 0f));

        var handle = rig.World.CharacterMotion.MoveTo(
            rig.Pawn, target, new CharacterMoveToOptions { ArrivalRadius = 2.5f, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(rig, 20, frame =>
        {
            //  After three steps the follower is at x = 4; the target leaves for the other side.
            if (frame == 4)
            {
                target.RootComponent!.Position = new Vector3(4f, 9f, 0f);
            }
        });

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(4f, rig.Root.X, 0.1f);
        Assert.Equal(6.5f, rig.Root.Y, 0.6f);
        Assert.True(Vector3.Distance(rig.Root, target.RootComponent!.Position) <= 2.5f);
    }

    [Fact]
    public void MoveTo_Followed_EndsWithoutArrivalWhenTheTargetLosesItsRoot()
    {
        var rig = CreateWalkMeshRig(new Vector3(1f, 5f, 0f), 10);
        var target = CreateTarget(rig.World, new Vector3(9f, 5f, 0f));
        var handle = rig.World.CharacterMotion.MoveTo(rig.Pawn, target, CharacterMoveToOptions.Default);
        RunSteps(rig, 1);

        target.RootComponent = null;
        RunSteps(rig, 1);

        Assert.True(handle.HasCompleted);
        Assert.False(handle.HasReachedDestination);
        Assert.False(handle.IsActive);
    }

    [Fact]
    public void MoveTo_FinalJump_CrossesAnEdgeAndSetsTheTriangleOfArrival()
    {
        //  Speed 4: a step is 2 units. From (5, 4) in triangle 10 to (4, 5) in triangle 11 is 1.41 units, across the diagonal.
        var rig = CreateWalkMeshRig(new Vector3(5f, 4f, 0f), 10, speed: 4f);
        Assert.Equal(10, rig.Controller.CurrentTriangleId);

        var handle = rig.World.CharacterMotion.MoveTo(
            rig.Pawn,
            new Vector3(4f, 5f, 0f),
            new CharacterMoveToOptions { StoppingDistance = 0f, JumpToTargetWithinStep = true, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(rig, 1);

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(11, rig.Controller.CurrentTriangleId);
        Assert.Equal(4f, rig.Root.X, Tolerance);
        Assert.Equal(5f, rig.Root.Y, Tolerance);
        Assert.Equal(0f, rig.Root.Z, Tolerance);
    }

    [Fact]
    public void MoveTo_FinalJump_FarFromTheTarget_StepsInsteadOfJumping()
    {
        var rig = CreateWalkMeshRig(new Vector3(2f, 2f, 0f), 10);

        var handle = rig.World.CharacterMotion.MoveTo(
            rig.Pawn,
            new Vector3(8f, 2f, 0f),
            new CharacterMoveToOptions { StoppingDistance = 0f, JumpToTargetWithinStep = true, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(rig, 1);

        Assert.True(handle.IsActive);
        Assert.Equal(3f, rig.Root.X, Tolerance);
    }

    [Fact]
    public void MoveTo_FinalJump_IsRefusedByAWall()
    {
        //  The target is 1.5 units east of the east wall (x = 10), under one step of 2: the jump is tried, reaches the wall
        //  and is refused; the step that follows is refused too (both side probes and the front probe are outside).
        var rig = CreateWalkMeshRig(new Vector3(9f, 4f, 0f), 10, speed: 4f);

        var handle = rig.World.CharacterMotion.MoveTo(
            rig.Pawn,
            new Vector3(10.5f, 4f, 0f),
            new CharacterMoveToOptions { StoppingDistance = 0f, JumpToTargetWithinStep = true, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(rig, 1);

        Assert.True(handle.IsActive);
        Assert.False(handle.HasReachedDestination);
        Assert.Equal(9f, rig.Root.X, Tolerance);
        Assert.Equal(4f, rig.Root.Y, Tolerance);
        Assert.Equal(10, rig.Controller.CurrentTriangleId);
    }

    [Fact]
    public void MoveTo_Cancel_EndsTheRequestWithoutArrival_AndStopsTheCharacter()
    {
        var rig = CreateWalkMeshRig(new Vector3(2f, 5f, 0f), 10);
        var handle = rig.World.CharacterMotion.MoveTo(rig.Pawn, new Vector3(9f, 5f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 1);
        var position = rig.Root;

        rig.World.CharacterMotion.Cancel(handle);
        RunSteps(rig, 2);

        Assert.True(handle.HasCompleted);
        Assert.False(handle.IsActive);
        Assert.False(handle.HasReachedDestination);
        Assert.Equal(Vector2.Zero, rig.Controller.MoveIntent);
        Assert.Equal(position, rig.Root);
    }

    [Fact]
    public void MoveTo_YUp_KeepsMovingInTheXzPlane()
    {
        //  A world without a collision field and with the default (Y-up) space: the intent of the request is (X, -Z), as before.
        var world = new World();
        var rig = CreateRig(world, 10f);
        rig.Pawn.RootComponent!.Position = new Vector3(0f, 2f, 0f);

        var handle = world.CharacterMotion.MoveTo(rig.Pawn, new Vector3(3f, 2f, -4f), CharacterMoveToOptions.Default);
        for (var frame = 1; frame <= 12 && handle.IsActive; frame++)
        {
            world.Update(FrameTime.FromElapsedTime(0.1f, frame));
        }

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(3f, rig.Root.X, 0.15f);
        Assert.Equal(-4f, rig.Root.Z, 0.15f);
        Assert.Equal(2f, rig.Root.Y, 0.15f);
    }

    [Fact]
    public void MoveToOptions_RejectANegativeArrivalRadius()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CharacterMoveToOptions { ArrivalRadius = -1f }.Validate());
    }

    // Heading offset

    [Fact]
    public void InputHeadingOffset_TurnsAPlayerIntent_ButNotAnotherOne()
    {
        var rig = CreateWalkMeshRig(new Vector3(5f, 5f, 0f), 10, configure: s => s.InputHeadingOffset = MathF.PI / 2f);

        //  Heading 0 points to +X; a quarter turn clockwise seen from +Z points to -Y.
        rig.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Player);
        rig.Controller.Update(Step);
        Assert.Equal(MathF.PI / 2f, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(5f, rig.Root.X, Tolerance);
        Assert.Equal(4f, rig.Root.Y, Tolerance);

        rig.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Other);
        rig.Controller.Update(Step);
        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(6f, rig.Root.X, Tolerance);
        Assert.Equal(4f, rig.Root.Y, Tolerance);

        rig.Controller.SetMoveIntent(Vector2.UnitX);
        rig.Controller.Update(Step);
        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(7f, rig.Root.X, Tolerance);
    }

    [Fact]
    public void InputHeadingOffset_TurnsTheIntentOfAnInputSnapshot()
    {
        var rig = CreateWalkMeshRig(new Vector3(5f, 5f, 0f), 10, configure: s => s.InputHeadingOffset = MathF.PI);

        rig.Controller.ApplyInputSnapshot(new CharacterControllerInputSnapshot(Vector2.UnitX, false, false, Vector2.Zero));
        rig.Controller.Update(Step);

        Assert.Equal(MathF.PI, rig.Controller.CurrentHeading, Tolerance);
        Assert.Equal(4f, rig.Root.X, Tolerance);
        Assert.Equal(5f, rig.Root.Y, Tolerance);
    }

    [Fact]
    public void InputHeadingOffset_DoesNotKeepAMoveToFromReachingItsTarget()
    {
        var rig = CreateWalkMeshRig(new Vector3(2f, 5f, 0f), 10, configure: s => s.InputHeadingOffset = MathF.PI / 3f);
        rig.Controller.SetMoveIntent(Vector2.UnitY, MoveIntentSource.Player);

        var handle = rig.World.CharacterMotion.MoveTo(rig.Pawn, new Vector3(8f, 5f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 10);

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(8f, rig.Root.X, 0.1f);
        Assert.Equal(5f, rig.Root.Y, 0.1f);
    }

    [Fact]
    public void MoveIntentSource_IsPartOfTheStateSnapshot_AndAnOldSnapshotReadsAsAnotherSource()
    {
        var rig = CreateWalkMeshRig(new Vector3(5f, 5f, 0f), 10);
        rig.Controller.SetMoveIntent(Vector2.UnitX, MoveIntentSource.Player);

        var snapshot = rig.Controller.CaptureStateSnapshot();
        Assert.Equal(MoveIntentSource.Player, snapshot.MoveIntentSource);

        var reloaded = CharacterControllerStateSnapshot.Load(snapshot.Save());
        Assert.Equal(MoveIntentSource.Player, reloaded.MoveIntentSource);

        var json = snapshot.Save();
        json.Remove("move_intent_source");
        Assert.Equal(MoveIntentSource.Other, CharacterControllerStateSnapshot.Load(json).MoveIntentSource);

        rig.Controller.Stop();
        rig.Controller.RestoreStateSnapshot(snapshot);
        Assert.Equal(MoveIntentSource.Player, rig.Controller.CaptureStateSnapshot().MoveIntentSource);
    }

    [Fact]
    public void InputHeadingOffset_RoundTripsThroughCloneAndLoad()
    {
        var clone = new CharacterControllerSettings { InputHeadingOffset = 0.75f }.Clone();
        Assert.Equal(0.75f, clone.InputHeadingOffset);

        var loaded = new CharacterControllerSettings();
        loaded.Load(JObject.Parse("{\"input_heading_offset\":0.5}"));
        Assert.Equal(0.5f, loaded.InputHeadingOffset);
        Assert.Equal(0f, new CharacterControllerSettings().InputHeadingOffset);
    }

    private sealed class Rig
    {
        public Rig(World world, Entity pawn, CharacterControllerComponent controller)
        {
            World = world;
            Pawn = pawn;
            Controller = controller;
        }

        public World World { get; }

        public Entity Pawn { get; }

        public CharacterControllerComponent Controller { get; }

        public Vector3 Root => Pawn.RootComponent!.Position;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
