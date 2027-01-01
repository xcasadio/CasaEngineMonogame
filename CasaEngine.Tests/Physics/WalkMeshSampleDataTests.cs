using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Guards the data of Projects/WalkMeshSample, whose script is the only code of the sample (a small gameplay DLL that reads the
/// keyboard and drives the characters through the engine): the committed files are what <see cref="WalkMeshSampleData"/> writes,
/// the mesh has the shape the README describes, and the moves the script asks for (the walk up the ramp, the jump over the
/// pit, the ladder, the gate) work on that data, driven through the same engine calls.
/// </summary>
public sealed class WalkMeshSampleDataTests
{
    private const float Tolerance = 1e-3f;

    // ---- The committed files ----

    [Fact]
    public void EveryGeneratedFile_IsByteForByteTheCommittedFile()
    {
        foreach (var (path, expected) in WalkMeshSampleData.Files())
        {
            var committed = File.ReadAllBytes(Path.Combine(ProjectPath(), path));
            // A checkout with automatic line ending conversion turns the line feeds of the text files into carriage return and line
            // feed pairs; the binary files (the pictures, the collision mesh and the sound) are compared as they are.
            var binary = path.EndsWith(".png", StringComparison.Ordinal) || path.EndsWith(".collisionMesh", StringComparison.Ordinal)
                || path.EndsWith(".wav", StringComparison.Ordinal);
            var actual = binary ? committed : committed.Where(value => value != 13).ToArray();

            Assert.True(expected.AsSpan().SequenceEqual(actual), $"{path} differs from WalkMeshSampleData.");
        }
    }

    [Fact]
    public void TheBoxModel_IsTheCopyOfTheModelOfAnotherSample()
    {
        var committed = File.ReadAllBytes(Path.Combine(ProjectPath(), "Models", "box.staticModel")).Where(value => value != 13).ToArray();
        var other = File.ReadAllBytes(Path.Combine(RepositoryRoot(), "Projects", "VideoCameraTrackSample", "Models", "box.staticModel")).Where(value => value != 13).ToArray();

        Assert.True(other.AsSpan().SequenceEqual(committed));
        Assert.Equal(WalkMeshSampleData.BoxModelId.ToString(), (string?)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Models", "box.staticModel")))["id"]);
    }

    /// <summary>Writes the generated files into the folder named by WALKMESH_SAMPLE_WRITE; does nothing when the variable is not set.</summary>
    [Fact]
    public void WriteTheFiles_WhenAskedByTheEnvironment()
    {
        var folder = Environment.GetEnvironmentVariable("WALKMESH_SAMPLE_WRITE");
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        foreach (var (path, bytes) in WalkMeshSampleData.Files())
        {
            var target = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
        }
    }

    [Fact]
    public void EveryCataloguedFile_ExistsAndEveryIdAndNameIsUnique()
    {
        var catalog = Catalog();

        foreach (var info in catalog)
        {
            Assert.True(File.Exists(Path.Combine(ProjectPath(), (string)info["file_name"]!)), (string?)info["file_name"]);
        }

        foreach (var type in new[] { "material", "texture", "staticmodel" })
        {
            foreach (var info in catalog.Where(info => (string?)info["asset_type"] == type))
            {
                var file = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));
                Assert.Equal((string?)info["id"], (string?)file["id"]);
                Assert.Equal((string?)info["name"], (string?)file["name"]);
            }
        }

        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["id"]).Distinct().Count());
        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["name"]).Distinct().Count());
    }

    [Fact]
    public void TheReferencesOfTheWorldAndOfTheMaterials_ResolveInTheCatalogue()
    {
        var catalog = Catalog();
        var world = LoadWorld();

        Assert.Equal(WalkMeshSampleData.WorldFile, (string?)world["name"] + ".world");
        Assert.Contains(catalog, info => (string?)info["file_name"] == WalkMeshSampleData.WorldFile && (string?)info["asset_type"] == "world");
        Assert.Contains(catalog, info => (string?)info["name"] == WalkMeshSampleData.CollisionMeshName && (string?)info["asset_type"] == "collisionmesh");
        Assert.Equal("identity_3d_z_up", (string?)world["space_policy"]);
        Assert.Equal(WalkMeshSampleData.ScriptClassName, (string?)world["script_class_name"]);

        foreach (var name in WalkMeshSampleData.EntityNames.Except(["camera", "field"]))
        {
            var root = EntityNodes()[name]["root_component"]!;
            Assert.Equal("StaticModelComponent", (string?)root["type"]);
            AssertCatalogued(catalog, (string?)root["static_model_asset_id"], "staticmodel");
            var material = LoadCatalogued(catalog, info => (string?)info["id"] == (string?)root["material_slot_overrides"]![0]!["material_asset_id"], "material");
            var texture = LoadCatalogued(catalog, info => (string?)info["id"] == (string?)material["properties"]!["base_color_texture"], "texture");
            AssertCatalogued(catalog, (string?)texture["texture_asset_id"], "png");
        }

        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), WalkMeshSampleData.ProjectFile)));
        Assert.Equal("CasaEngine.WalkMeshSample.dll", (string?)project["GameplayDllName"]);
        Assert.Equal(WalkMeshSampleData.WorldFile, (string?)project["FirstWorldLoaded"]);
    }

    [Fact]
    public void TheWorld_NamesTheEntitiesTheScriptLooksFor_WithTheirComponents()
    {
        var nodes = EntityNodes();

        Assert.Equal(WalkMeshSampleData.EntityNames.Order(), nodes.Keys.Order());
        Assert.Equal(WalkMeshSampleData.CollisionMeshName, (string?)nodes["field"]["components"]![0]!["collision_mesh"]);

        foreach (var name in new[] { "player", "follower", "patrol" })
        {
            var controller = Assert.IsType<CharacterControllerComponent>(LoadComponent(nodes[name], "CharacterControllerComponent"));
            Assert.Equal(CharacterFieldMoveMode.HeadingDeflect, controller.Settings.FieldMoveMode);
            Assert.Equal((float)WalkMeshSampleData.GroundOffset, controller.Settings.GroundOffset);
            Assert.Equal(WalkMeshSlopeMode.PerAxis, controller.Settings.SlopeMode);
            Assert.True(controller.Settings.OrientToHeading);
            Assert.IsType<SolidCylinderComponent>(LoadComponent(nodes[name], "SolidCylinderComponent"));
        }

        Assert.True(((CharacterControllerComponent)LoadComponent(nodes["player"], "CharacterControllerComponent")).Settings.RaisesPushOnContact);
        Assert.True(((CharacterControllerComponent)LoadComponent(nodes["player"], "CharacterControllerComponent")).Settings.RaisesSegmentEvents);
        Assert.True(((CharacterControllerComponent)LoadComponent(nodes["patrol"], "CharacterControllerComponent")).Settings.RaisesSegmentEvents);
        Assert.False(((CharacterControllerComponent)LoadComponent(nodes["follower"], "CharacterControllerComponent")).Settings.RaisesSegmentEvents);
        Assert.True(((SolidCylinderComponent)LoadComponent(nodes["pillar"], "SolidCylinderComponent")).IsInteractive);
        Assert.False(((SolidCylinderComponent)LoadComponent(nodes["player"], "SolidCylinderComponent")).IsInteractive);
    }

    [Fact]
    public void TheCamera_LooksAtTheTargetWithZUp()
    {
        var node = EntityNodes()["camera"]["root_component"]!;
        var camera = Assert.IsType<PerspectiveCameraComponent>(ElementFactory.LoadComponent<SceneComponent>((JObject)node));
        var target = new Vector3((float)WalkMeshSampleData.CameraTarget.X, (float)WalkMeshSampleData.CameraTarget.Y, (float)WalkMeshSampleData.CameraTarget.Z);

        var forward = Vector3.Transform(Vector3.Forward, camera.LocalOrientation);
        var up = Vector3.Transform(Vector3.Up, camera.LocalOrientation);

        Assert.True(Vector3.Distance(forward, Vector3.Normalize(target - camera.LocalPosition)) < 1e-3f);
        Assert.True(up.Z > 0.5f);
        Assert.Equal(0f, Vector3.Dot(up, forward), 1e-3f);
    }

    // ---- The scenery ----

    // The volumes of the physics are hidden by default: without its boxes the sample would show its characters in the void.
    [Fact]
    public void EveryCellOfTheMesh_HasABoxUnderIt_AndThePitShowsItsBottomLower()
    {
        // The scenery only: a character or the ladder is not a floor.
        var nodes = EntityNodes();
        var boxes = WalkMeshSampleData.Scenery
            .Select(decor => nodes[decor.Name]["root_component"]!)
            .Select(root => ElementFactory.LoadComponent<SceneComponent>((JObject)root))
            .ToList();

        // The top of the highest box under a point, from above the given height.
        float? Top(float x, float y, float from)
        {
            float? best = null;
            foreach (var box in boxes)
            {
                var toBox = Matrix.Invert(
                    Matrix.CreateScale(box.LocalScale) * Matrix.CreateFromQuaternion(box.LocalOrientation) * Matrix.CreateTranslation(box.LocalPosition));
                var origin = Vector3.Transform(new Vector3(x, y, from), toBox);
                var direction = Vector3.TransformNormal(-Vector3.UnitZ, toBox);
                var hit = new Ray(origin, direction).Intersects(new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f)));
                if (hit is { } distance && (best == null || from - distance > best))
                {
                    best = from - distance;
                }
            }

            return best;
        }

        foreach (var cell in WalkMeshSampleData.Cells())
        {
            var x = (float)(WalkMeshSampleData.GridX[cell.Column] + WalkMeshSampleData.GridX[cell.Column + 1]) / 2f + 0.013f;
            var y = (float)(WalkMeshSampleData.GridY[cell.Row] + WalkMeshSampleData.GridY[cell.Row + 1]) / 2f + 0.013f;
            var height = (float)(cell.Balcony ? WalkMeshSampleData.BalconyHeight : WalkMeshSampleData.FloorHeight(x));

            Assert.Equal(height, Top(x, y, height + 0.3f) ?? float.NaN, 1e-2f);
        }

        Assert.True(Top(-3f, 0f, 2f) < -0.5f, "The pit has no bottom below the floor.");
    }

    // ---- The collision mesh ----

    [Fact]
    public void TheCollisionMesh_LoadsWithTheShapeOfTheReadme()
    {
        var mesh = LoadMesh();
        var field = new TriangleMeshCollisionField(mesh);

        Assert.Equal(Vector3.UnitZ, mesh.Up);
        Assert.Equal(1f, field.HeadingSign);
        Assert.Equal(WalkMeshSampleData.Cells().Count * 2, mesh.TriangleCount);
        Assert.Equal(3, mesh.Segments.Length);
        Assert.Equal(WalkMeshSampleData.Waypoints.Length + 2, mesh.Points.Length);

        // The lower level, the middle of the ramp, the plateau and the balcony.
        AssertGround(field, new Vector3(-6f, -3f, 5f), 0f);
        AssertGround(field, new Vector3(2f, 0f, 5f), 1f);
        AssertGround(field, new Vector3(6f, 0f, 5f), 2f);
        AssertGround(field, new Vector3(-6f, 3f, 5f), 3f);
        AssertGround(field, new Vector3(-6f, 3f, 1f), 0f);

        // No floor in the pit, and none beside the ramp.
        Assert.False(field.TrySampleGround(new Vector3(-3f, 0f, 1f), 5f, out _));
        Assert.False(field.TrySampleGround(new Vector3(2f, 3f, 5f), 5f, out _));
    }

    [Fact]
    public void TheGateTriangles_AreTheOnesEastOfTheGateSegment()
    {
        var mesh = LoadMesh();
        var gate = mesh.Segments.ToArray().Single(segment => segment.Kind == "gate");

        var flagged = 0;
        for (var index = 0; index < mesh.TriangleCount; index++)
        {
            ref readonly var triangle = ref mesh.GetTriangle(index);
            var minX = Math.Min(mesh.GetVertex(triangle.Vertex0).X, Math.Min(mesh.GetVertex(triangle.Vertex1).X, mesh.GetVertex(triangle.Vertex2).X));
            var isGate = (triangle.Flags & WalkMeshSampleData.GateFlag) != 0;
            Assert.Equal(minX >= gate.Start.X - Tolerance, isGate);
            flagged += isGate ? 1 : 0;
        }

        Assert.Equal(8, flagged);
    }

    [Fact]
    public void ThePoints_LieOnTheSurface()
    {
        var mesh = LoadMesh();
        var field = new TriangleMeshCollisionField(mesh);

        foreach (var point in mesh.Points)
        {
            Assert.True(field.TrySampleGround(point.Position + new Vector3(0f, 0f, 0.5f), 1f, out var sample), $"point {point.Id}");
            Assert.Equal(point.Position.Z, sample.GroundHeight, Tolerance);
        }

        var bottom = Sample(field, mesh.Points.ToArray().Single(point => point.Kind == "ladder-bottom").Position);
        var top = Sample(field, mesh.Points.ToArray().Single(point => point.Kind == "ladder-top").Position);
        Assert.NotEqual(bottom.TriangleId, top.TriangleId);
    }

    // ---- The moves the script asks for, on the data ----

    [Fact]
    public void ThePlayer_WalksUpTheRampToThePlateau_ThroughTheStepsOfTheWorld()
    {
        var rig = CreateRig();

        // Round the pit (a straight line to the ramp would meet its walls: there is no path finding), to the foot of the ramp, up
        // the ramp, then on the plateau.
        var (_, arrived, _) = rig.Go(rig.Player, new Vector3(-3f, -3f, 0f));
        Assert.True(arrived);
        (_, arrived, _) = rig.Go(rig.Player, new Vector3(-1f, -0.5f, 0f));
        Assert.True(arrived);
        (_, arrived, _) = rig.Go(rig.Player, new Vector3(5f, 0f, 0f));
        Assert.True(arrived);
        (_, arrived, var triangle) = rig.Go(rig.Player, new Vector3(6f, -3f, 0f));
        Assert.True(arrived);

        var position = rig.Player.RootComponent!.Position;
        Assert.Equal(2f + (float)WalkMeshSampleData.GroundOffset, position.Z, Tolerance);
        Assert.Equal(rig.Sample(new Vector3(6f, -3f, 3f)).TriangleId, triangle);
    }

    [Fact]
    public void ThePatrol_FollowsItsWaypointsOnThePlateau()
    {
        var rig = CreateRig();

        foreach (var (x, y, z) in WalkMeshSampleData.Waypoints.Skip(1).Append(WalkMeshSampleData.Waypoints[0]))
        {
            var (_, arrived, _) = rig.Go(rig.Patrol, new Vector3((float)x, (float)y, (float)z));
            Assert.True(arrived, $"waypoint ({x}, {y})");
        }
    }

    [Fact]
    public void TheGate_IsAWallWhileItsTrianglesAreLocked_AndAPassageOnceUnlocked()
    {
        var rig = CreateRig();
        rig.SetGateLocked(true);
        rig.Go(rig.Patrol, new Vector3(7f, 0f, 0f));

        var (_, arrived, _) = rig.Go(rig.Patrol, new Vector3(9f, 0f, 0f), 6f);
        Assert.False(arrived);
        Assert.True(rig.Patrol.RootComponent!.Position.X < 8f);

        rig.SetGateLocked(false);
        (_, arrived, var triangle) = rig.Go(rig.Patrol, new Vector3(9f, 0f, 0f));
        Assert.True(arrived);
        Assert.NotEqual(0u, rig.Mesh.GetTriangle(triangle).Flags & WalkMeshSampleData.GateFlag);
    }

    [Fact]
    public void TheJumpOverThePit_LandsOnTheFarSideOnTheTriangleUnderTheTarget()
    {
        var rig = CreateRig();
        rig.Go(rig.Player, new Vector3(-5f, 0f, 0f));
        var controller = rig.Player.GetComponent<CharacterControllerComponent>()!;
        var start = rig.Player.RootComponent!.Position;
        var target = start + new Vector3(4f, 0f, 0f);
        var sample = rig.Sample(target);
        Assert.True(sample.HasGround);

        controller.BeginExternalMove(JumpMove.WithDuration(start, target, sample.TriangleId, 20 * (float)WalkMeshSampleData.FixedStep, 1.2f));
        rig.Run(20);

        Assert.Null(controller.ExternalMove);
        Assert.Equal(target.X, rig.Player.RootComponent.Position.X, Tolerance);
        Assert.Equal(sample.TriangleId, controller.CurrentTriangleId);
        Assert.False(rig.Sample(start + new Vector3(2f, 0f, 0f)).HasGround);
    }

    [Fact]
    public void TheLadder_ClimbsFromTheLowerLevelToTheBalconyAndBack()
    {
        var rig = CreateRig();
        var bottomPoint = rig.Mesh.Points.ToArray().Single(point => point.Kind == "ladder-bottom").Position;
        var topPoint = rig.Mesh.Points.ToArray().Single(point => point.Kind == "ladder-top").Position;
        var offset = new Vector3(0f, 0f, (float)WalkMeshSampleData.GroundOffset);
        rig.Go(rig.Player, new Vector3(bottomPoint.X, bottomPoint.Y, 0f));
        var controller = rig.Player.GetComponent<CharacterControllerComponent>()!;
        var bottomTriangle = rig.Sample(bottomPoint + new Vector3(0f, 0f, 0.5f)).TriangleId;
        var topTriangle = rig.Sample(topPoint + new Vector3(0f, 0f, 0.5f)).TriangleId;

        var ladder = new LadderMove(bottomPoint + offset, bottomTriangle, topPoint + offset, topTriangle, LadderIntentAxis.ForwardBackward, 1.5f);
        controller.BeginExternalMove(ladder);
        controller.SetMoveIntent(new Vector2(0f, 1f), MoveIntentSource.Player);
        rig.Run(120);

        Assert.True(ladder.IsCompleted);
        Assert.Equal(LadderEnd.To, ladder.ReachedEnd);
        Assert.Equal(topTriangle, controller.CurrentTriangleId);
        Assert.True(Vector3.Distance(rig.Player.RootComponent!.Position, topPoint + offset) < Tolerance);

        // On the balcony the character walks on its floor, and walks off it by the ladder only: the other edges are walls.
        controller.SetMoveIntent(new Vector2(0f, 1f), MoveIntentSource.Other);
        rig.Run(30);
        Assert.Equal(3f + (float)WalkMeshSampleData.GroundOffset, rig.Player.RootComponent.Position.Z, Tolerance);
        controller.SetMoveIntent(Vector2.Zero);
    }

    [Fact]
    public void TheSegments_RaiseTheirEventsForThePlayerOnTheRamp()
    {
        var rig = CreateRig();
        rig.SetGateLocked(true);
        foreach (var segment in rig.Mesh.Segments.ToArray())
        {
            rig.World.SegmentTriggers.Add(segment);
        }

        var crossed = new List<int>();
        rig.World.SegmentTriggers.EventRaised += e =>
        {
            if (e.Kind == SegmentEventKind.Crossed && e.Entity == rig.Player)
            {
                crossed.Add(e.Segment.Id);
            }
        };

        rig.Go(rig.Player, new Vector3(-3f, -3f, 0f));
        rig.Go(rig.Player, new Vector3(-1f, -0.5f, 0f));
        rig.Go(rig.Player, new Vector3(5f, 0f, 0f));

        Assert.Equal([1], crossed);
    }

    // ---- The walk of the startup cutscene (ADR-0401) ----

    [Fact]
    public void TheWalkCutscene_IsTheStartupCutsceneOfTheWorld_AndValidatesWithNoErrorAndNoWarning()
    {
        var catalog = Catalog();
        AssertCatalogued(catalog, (string?)LoadWorld()["startup_cutscene_asset_id"], "cutscene");
        Assert.Equal(WalkMeshSampleData.WalkCutsceneId.ToString(), (string?)LoadWorld()["startup_cutscene_asset_id"]);

        var result = CutsceneValidator.Validate(LoadWalk());

        Assert.Empty(result.Messages);
    }

    [Fact]
    public void TheStepSound_PointsAtACataloguedWavAndDoesNotLoop()
    {
        var catalog = Catalog();
        var sound = LoadCatalogued(catalog, info => (string?)info["name"] == "step-sound", "sound");

        AssertCatalogued(catalog, (string?)sound["audio_file_asset_id"], "wav");
        Assert.False((bool)sound["is_looped"]!);
        Assert.False((bool)sound["is_streaming"]!);
    }

    [Fact]
    public void ThePointsOfTheWalk_StartAtThePlayer_LieGroundOffsetAboveTheSurface_AndStepOnEveryPointButTheFirst()
    {
        var rig = CreateRig();
        var walk = Assert.IsType<FollowPathCutsceneActionData>(LoadWalk().RootAction);

        Assert.Equal("player", walk.EntityName);
        Assert.Equal(rig.Player.RootComponent!.Position, walk.Points[0].Position!.Value);
        Assert.Null(walk.Points[0].Event);
        for (var index = 0; index < walk.Points.Count; index++)
        {
            var position = walk.Points[index].Position!.Value;
            var ground = rig.Sample(position + new Vector3(0f, 0f, 1f));
            Assert.True(ground.TriangleId >= 0, $"point {index} has no floor");
            Assert.Equal(ground.GroundHeight + (float)WalkMeshSampleData.GroundOffset, position.Z, Tolerance);
            if (index > 0)
            {
                Assert.Equal("step", walk.Points[index].Event!.Name);
            }
        }
    }

    [Fact]
    public void PlayingTheWalk_TakesThePlayerToThePlateau_RaisesEveryStep_AndGivesTheControllerBack()
    {
        var rig = CreateRig();
        var controller = rig.Player.GetComponent<CharacterControllerComponent>()!;
        var walk = LoadWalk();
        var steps = new List<string>();
        rig.World.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => steps.Add(notification.Action.Payload);

        rig.World.CutsceneDirector.Play(walk);
        rig.Run(30);
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
        rig.Run(30 * 8);

        var last = ((FollowPathCutsceneActionData)walk.RootAction!).Points[^1].Position!.Value;
        Assert.Equal(CutsceneRuntimeState.Completed, rig.World.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(WalkMeshSampleData.WalkFloorPoints.Length - 1, steps.Count);
        Assert.Equal("left", steps[0]);
        Assert.Equal("right", steps[1]);
        Assert.Equal(last, rig.Player.RootComponent!.Position);
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
        Assert.Equal(rig.Sample(last).TriangleId, controller.CurrentTriangleId);

        // The controller walks again from where the walk left the player.
        var (_, arrived, _) = rig.Go(rig.Player, new Vector3(6f, -3f, 0f));
        Assert.True(arrived);
    }

    [Fact]
    public void PlayingTheStroll_LeadsTheGuideAlongTheCurve_AndTurnsItIntoItsWay()
    {
        var rig = CreateRig();
        // The world of the sample is Z up (space_policy identity_3d_z_up): the turn of the path is about Z.
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(rig.World, physicsWorld);
        var node = EntityNodes()[WalkMeshSampleData.GuideName]["root_component"]!["coordinates"]!;
        var guide = new Entity { Name = WalkMeshSampleData.GuideName, RootComponent = new TestSceneComponent() };
        guide.RootComponent.Position = new Vector3((float)node["position"]!["x"]!, (float)node["position"]!["y"]!, (float)node["position"]!["z"]!);
        guide.RootComponent.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        rig.World.AddEntity(guide);
        rig.World.Update(FrameTime.FromElapsedTime(0f));
        var stroll = new CutsceneAsset();
        stroll.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "stroll.cutscene"))));
        var action = Assert.IsType<FollowPathCutsceneActionData>(stroll.RootAction);

        Assert.Empty(CutsceneValidator.Validate(stroll).Messages);
        Assert.Equal(guide.RootComponent!.Position, action.Points[0].Position!.Value);

        rig.World.CutsceneDirector.Play(stroll);
        rig.Run(30 * 10);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.World.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(action.Points[^1].Position!.Value, guide.RootComponent.Position);
        // The last segment goes to +X and a little to +Y: the arrow ends turned that way, level.
        var forward = Vector3.Transform(Vector3.Forward, guide.RootComponent.Orientation);
        Assert.True(forward.X > 0.8f, forward.ToString());
        Assert.Equal(0f, forward.Z, Tolerance);
    }

    [Fact]
    public void TheGuide_NeverSinksIntoTheFloorOfItsPath()
    {
        var rig = CreateRig();
        var scale = EntityNodes()[WalkMeshSampleData.GuideName]["root_component"]!["coordinates"]!["scale"]!;
        // Turned a quarter turn about X: its height is its local Y, its length its local Z.
        float halfHeight = (float)scale["y"]! / 2f;
        float halfLength = (float)scale["z"]! / 2f;
        var stroll = new CutsceneAsset();
        stroll.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "stroll.cutscene"))));
        var action = (FollowPathCutsceneActionData)stroll.RootAction!;
        var path = new CutscenePath();
        path.SetPoints(action.Points, action.Shape, action.Ease, Vector3.UnitZ, action.TurnSeconds);

        for (double time = path.StartSeconds; time <= path.EndSeconds; time += 1d / 30d)
        {
            Vector3 center = path.PositionAt(time);
            Assert.True(path.TryGetHeading(time, out Vector3 heading));
            for (int end = -1; end <= 1; end++)
            {
                Vector3 place = center + heading * (halfLength * end);
                float floor = rig.Sample(new Vector3(place.X, place.Y, center.Z + 0.5f)).GroundHeight;
                Assert.True(center.Z - halfHeight >= floor - 0.02f, $"at {time:0.00} s, end {end}: bottom {center.Z - halfHeight} under the floor {floor}");
            }
        }
    }

    private static CutsceneAsset LoadWalk()
    {
        var cutscene = new CutsceneAsset();
        cutscene.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "walk.cutscene"))));
        return cutscene;
    }

    // ---- The rig ----

    private sealed class Rig
    {
        public Rig(World world, CollisionTriangleMesh mesh, TriangleMeshCollisionField field, Entity player, Entity follower, Entity patrol)
        {
            World = world;
            Mesh = mesh;
            Field = field;
            Player = player;
            Follower = follower;
            Patrol = patrol;
        }

        public World World { get; }

        public CollisionTriangleMesh Mesh { get; }

        public TriangleMeshCollisionField Field { get; }

        public Entity Player { get; }

        public Entity Follower { get; }

        public Entity Patrol { get; }

        private int _frame;

        public void Run(int steps)
        {
            for (var step = 0; step < steps; step++)
            {
                World.Update(FrameTime.FromElapsedTime((float)WalkMeshSampleData.FixedStep, ++_frame));
            }
        }

        public GroundSample Sample(Vector3 point)
        {
            Field.TrySampleGround(point, 10f, out var sample);
            return sample;
        }

        public (int Steps, bool Arrived, int Triangle) Go(Entity entity, Vector3 destination, float timeoutSeconds = 40f)
        {
            var handle = World.CharacterMotion.MoveTo(entity, destination, new CharacterMoveToOptions { StoppingDistance = 0.15f, TimeoutSeconds = timeoutSeconds, ControlMode = CharacterControlMode.Cutscene }, this);
            var steps = 0;
            while (handle.IsActive && steps < 30 * 60)
            {
                Run(1);
                steps++;
            }

            handle.Cancel();
            return (steps, handle.HasReachedDestination, entity.GetComponent<CharacterControllerComponent>()!.CurrentTriangleId);
        }

        public void SetGateLocked(bool locked)
        {
            for (var index = 0; index < Mesh.TriangleCount; index++)
            {
                if ((Mesh.GetTriangle(index).Flags & WalkMeshSampleData.GateFlag) != 0)
                {
                    Field.Locator.SetEntryLocked(index, locked);
                }
            }
        }
    }

    private static Rig CreateRig()
    {
        var mesh = LoadMesh();
        var field = new TriangleMeshCollisionField(mesh);
        var world = new World { CollisionField = field, CharacterMotionFixedTimeStep = (float)WalkMeshSampleData.FixedStep };
        var nodes = EntityNodes();

        Entity Create(string name)
        {
            var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
            var root = nodes[name]["root_component"]!["coordinates"]!["position"]!;
            entity.RootComponent.Position = new Vector3((float)root["x"]!, (float)root["y"]!, (float)root["z"]!);
            foreach (var type in new[] { "CharacterControllerComponent", "SolidCylinderComponent" })
            {
                entity.AddComponent(LoadComponent(nodes[name], type));
            }

            world.AddEntity(entity);
            return entity;
        }

        var player = Create("player");
        var follower = Create("follower");
        var patrol = Create("patrol");

        var pillar = new Entity { Name = "pillar", RootComponent = new TestSceneComponent() };
        var pillarPosition = nodes["pillar"]["root_component"]!["coordinates"]!["position"]!;
        pillar.RootComponent.Position = new Vector3((float)pillarPosition["x"]!, (float)pillarPosition["y"]!, (float)pillarPosition["z"]!);
        pillar.AddComponent(LoadComponent(nodes["pillar"], "SolidCylinderComponent"));
        world.AddEntity(pillar);

        world.Update(FrameTime.FromElapsedTime(0f));
        return new Rig(world, mesh, field, player, follower, patrol);
    }

    private static EntityComponent LoadComponent(JToken entityNode, string type)
    {
        var node = (JObject)entityNode["components"]!.Single(component => (string?)component["type"] == type);
        return ElementFactory.LoadComponent<EntityComponent>(node);
    }

    private static void AssertGround(TriangleMeshCollisionField field, Vector3 point, float height)
    {
        Assert.True(field.TrySampleGround(point, 10f, out var sample), $"no ground at {point}");
        Assert.Equal(height, sample.GroundHeight, Tolerance);
    }

    private static GroundSample Sample(TriangleMeshCollisionField field, Vector3 floorPoint)
    {
        Assert.True(field.TrySampleGround(floorPoint + new Vector3(0f, 0f, 0.5f), 1f, out var sample));
        return sample;
    }

    private static CollisionTriangleMesh LoadMesh() => CollisionTriangleMeshFormat.Load(Path.Combine(ProjectPath(), "Meshes", "field.collisionMesh"));

    private static JObject LoadWorld() => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), WalkMeshSampleData.WorldFile)));

    private static Dictionary<string, JToken> EntityNodes()
        => LoadWorld()["entity_references"]!.ToDictionary(reference => (string)reference["entity"]!["name"]!, reference => reference["entity"]!);

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

    private static JObject LoadCatalogued(JToken catalog, Predicate<JToken> match, string assetType)
    {
        var info = Assert.Single(catalog, match);
        Assert.Equal(assetType, (string?)info["asset_type"]);
        return JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));
    }

    private static void AssertCatalogued(JToken catalog, string? id, string assetType)
    {
        var info = Assert.Single(catalog, candidate => (string?)candidate["id"] == id);
        Assert.Equal(assetType, (string?)info["asset_type"]);
    }

    private static string ProjectPath() => Path.Combine(RepositoryRoot(), "Projects", "WalkMeshSample");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
