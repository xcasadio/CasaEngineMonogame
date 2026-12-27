using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The pose of a dynamic body is written to the scene after each step of the physics, so that the frame that is drawn shows
/// what the physics holds, and what follows an entity is applied again on that pose (ADR-0499).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DynamicBodyDrawnPoseTests
{
    private static readonly Vector3 Velocity = new(6f, 0f, 0f);

    private sealed class Reader : EntityComponent
    {
        public Entity Read = null!;
        public List<float> Positions { get; } = [];
        public override void Update(float elapsedTime) => Positions.Add(Read.RootComponent!.Position.X);
        public override EntityComponent Clone() => new Reader();
    }

    private sealed class Scene
    {
        private TimeSpan _total;

        public Scene(Action<World, Entity>? configure = null)
        {
            Rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
            var view = HeadlessGameRig.NewView("Main");
            view.UIView = new UI.FirstScreenTests.StubUIViewRuntime();
            Rig.Manager.ViewManager.Add(view);

            World = HeadlessGameRig.NewWorld("First", "Camera");
            Body = NewBody("body", out Collision);
            ReaderBefore = new Reader { Read = Body };
            var before = new Entity { Name = "before" };
            before.AddComponent(ReaderBefore);
            World.AddEntity(before);
            World.AddEntity(Body);
            ReaderAfter = new Reader { Read = Body };
            var after = new Entity { Name = "after" };
            after.AddComponent(ReaderAfter);
            World.AddEntity(after);
            configure?.Invoke(World, Body);
            view.World = World;

            Rig.Manager.SetWorldToLoad(World);
            Frame();
            Collision.Velocity = Velocity;
        }

        public HeadlessGameRig Rig { get; }
        public World World { get; }
        public Entity Body { get; }
        public readonly CollisionComponent Collision;
        public Reader ReaderBefore { get; }
        public Reader ReaderAfter { get; }
        public float BodyX => Collision.Bodies[0].WorldTransform.Translation.X;
        public float EntityX => Body.RootComponent!.Position.X;

        public long FrameTicks { get; set; } = 166667;

        public void Frame()
        {
            var elapsed = TimeSpan.FromTicks(FrameTicks);
            _total += elapsed;
            Rig.Update(new GameTime(_total, elapsed));
        }
    }

    private static Entity NewBody(string name, out CollisionComponent collision)
    {
        collision = new CollisionComponent();
        collision.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        collision.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        collision.PhysicsDefinition.Mass = 1f;
        collision.PhysicsDefinition.ApplyGravity = false;
        var root = new TransformComponent();
        root.AddChildComponent(collision);
        return new Entity { Name = name, RootComponent = root };
    }

    [Fact]
    public void AfterAFrame_TheEntityIsWhereTheBodyIs()
    {
        var scene = new Scene();

        for (int i = 0; i < 5; i++)
        {
            scene.Frame();
            Assert.True(scene.BodyX > 0f);
            Assert.Equal(scene.BodyX, scene.EntityX, 1e-4f);
        }
    }

    [Fact]
    public void AComponentAttachedToTheBodyEntity_IsWhereTheBodyIsAfterAFrame()
    {
        var child = new TransformComponent { LocalPosition = new Vector3(0f, 2f, 0f) };
        var scene = new Scene((_, body) => body.RootComponent!.AddChildComponent(child));

        scene.Frame();
        scene.Frame();

        Assert.Equal(scene.BodyX, child.Position.X, 1e-4f);
    }

    [Fact]
    public void ScriptsReadThePoseOfTheLastStep_WhereverTheyRunInTheUpdate()
    {
        var scene = new Scene();
        scene.Frame();
        scene.Frame();
        float lastStep = scene.BodyX;

        scene.Frame();

        // Before, one that ran ahead of the physics component read the step before the last one.
        Assert.Equal(lastStep, scene.ReaderBefore.Positions[^1], 1e-4f);
        // One that runs after it reads what it did before.
        Assert.Equal(lastStep, scene.ReaderAfter.Positions[^1], 1e-4f);
    }

    [Fact]
    public void AFollowCamera_ShowsTheSameInstantAsItsTarget_WithOneFollowStepAFrame()
    {
        var camera = new PerspectiveCameraComponent();
        var scene = new Scene((world, body) =>
        {
            var follow = new Follow2dCameraComponent { DeadZone = new Vector2(0.1f, 0.1f), Target = body };
            var entity = new Entity { Name = "follow", RootComponent = camera };
            entity.AddComponent(follow);
            world.AddEntity(entity);
        });

        for (int i = 0; i < 5; i++)
        {
            float before = camera.LocalPosition.X;
            scene.Frame();

            // The dead zone of the new pose, applied once from where the camera was.
            float expected = MathF.Max(before, scene.BodyX - 0.05f);
            Assert.Equal(expected, camera.LocalPosition.X, 1e-4f);
        }
    }

    [Fact]
    public void ACameraAScriptMoved_IsLeftWhereTheScriptPutIt()
    {
        var camera = new PerspectiveCameraComponent();
        var mover = new Mover { Camera = camera };
        var scene = new Scene((world, body) =>
        {
            var entity = new Entity { Name = "follow", RootComponent = camera };
            entity.AddComponent(new Follow2dCameraComponent { Target = body });
            entity.AddComponent(mover);
            world.AddEntity(entity);
        });

        scene.Frame();

        Assert.Equal(new Vector3(50f, 0f, 0f), camera.LocalPosition);
    }

    private sealed class Mover : EntityComponent
    {
        public CameraComponent Camera = null!;
        public override void Update(float elapsedTime) => Camera.LocalPosition = new Vector3(50f, 0f, 0f);
        public override EntityComponent Clone() => new Mover();
    }

    private static CameraShotPointData Following(Vector3 offset, CameraShotCurve curve = CameraShotCurve.Cut, float halfLife = 0f)
    {
        var point = new CameraShotPointData { Target = "body", Offset = offset, Follow = true };
        point.Transition.Curve = curve;
        point.Transition.HalfLifeSeconds = halfLife;
        return point;
    }

    private static Scene ShotScene(CameraShotPointData eye, out PerspectiveCameraComponent camera)
    {
        var scene = new Scene();
        camera = scene.World.Entities.First(e => e.Name == "Camera").RootComponent as PerspectiveCameraComponent;
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new CameraShotCutsceneActionData { EntityName = "Camera", Eye = eye, Focus = Following(Vector3.Zero), Wait = false });
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 60f });
        // The shot lives as long as the cutscene does.
        var asset = new CutsceneAsset { Name = "Shot", RootAction = sequence };
        scene.World.CutsceneDirector.Play(asset);
        scene.Frame();
        return scene;
    }

    [Fact]
    public void AFollowingShot_FramesTheBodyOfTheSameFrame()
    {
        var offset = new Vector3(0f, 0f, 10f);
        var scene = ShotScene(Following(offset), out var camera);

        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
        }

        Assert.Equal(scene.BodyX, camera.LocalPosition.X, 1e-4f);
    }

    [Fact]
    public void ADampedShot_DampsOnceAFrame_TowardsTheBodyOfThatFrame()
    {
        var offset = new Vector3(0f, 0f, 10f);
        const float halfLife = 0.1f;
        var scene = ShotScene(Following(offset, CameraShotCurve.Damp, halfLife), out var camera);
        scene.Frame();
        scene.Frame();
        var previous = camera.LocalPosition;
        float tolerance = new CameraShotTransitionData().Tolerance;

        scene.Frame();

        var target = new Vector3(scene.BodyX, 0f, 0f) + offset;
        var expected = CameraShotBlend.Damp(previous, target, scene.Rig.Manager.LastFrameTime.DeltaTime, halfLife, tolerance, out _);
        Assert.Equal(expected.X, camera.LocalPosition.X, 1e-4f);
    }

    [Fact]
    public void ACameraTrackThatFollows_IsPosedOnTheSourceAgain_WithoutMovingItsTime()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new SteppedSource();
        track.Play(source);
        entity.Update(0.05f);
        var posed = camera.LocalPosition;
        double time = track.StandaloneTimeSeconds;

        source.Position = new Vector3(0f, 3f, 0f);
        ((IPhysicsPoseFollower)track).FollowPhysicsPose();

        // A source the step did not move is not read again.
        Assert.Equal(posed, camera.LocalPosition);

        source.Moved = true;
        ((IPhysicsPoseFollower)track).FollowPhysicsPose();

        Assert.Equal(posed + source.Position, camera.LocalPosition);
        Assert.Equal(time, track.StandaloneTimeSeconds);
    }

    [Fact]
    public void WhilePaused_NothingMoves_AndAStepShowsItsOwnResult()
    {
        var scene = new Scene();
        scene.Frame();
        scene.Rig.Game.SimulationClock.Pause();
        scene.Frame();
        float paused = scene.EntityX;
        scene.Frame();
        Assert.Equal(paused, scene.EntityX);
        Assert.Equal(scene.BodyX, scene.EntityX, 1e-4f);

        scene.Rig.Game.SimulationClock.RequestSteps(1);
        scene.Frame();

        Assert.True(scene.EntityX > paused);
        Assert.Equal(scene.BodyX, scene.EntityX, 1e-4f);
    }

    [Fact]
    public void WritingThePosesAfterTheStep_AllocatesNothing()
    {
        var camera = new PerspectiveCameraComponent();
        var scene = new Scene((world, body) =>
        {
            var entity = new Entity { Name = "follow", RootComponent = camera };
            entity.AddComponent(new Follow2dCameraComponent { Target = body });
            world.AddEntity(entity);
            body.RootComponent!.AddChildComponent(new RenderProjectionComponent());
            var child = NewBody("child", out _);
            child.RootComponent!.LocalPosition = new Vector3(0f, 5f, 0f);
            body.AddChild(child);
        });
        for (int i = 0; i < 30; i++)
        {
            scene.Frame();
        }

        var physics = (CasaEngine.Framework.Application.Components.Physics.PhysicsWorld)scene.World.PhysicsWorld;
        physics.Stepped = null;
        long allocated = 0;
        for (int i = 0; i < 20; i++)
        {
            scene.World.Update(1f / 60f);
            physics.Update(1f / 60f);
            long before = AllocationWindow.Start();
            scene.World.ApplySteppedBodyPoses();
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.True(scene.EntityX > 0.5f);
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void ARestingBodyUnderAMovingDynamicEntity_StaysWhereItsBodyIs()
    {
        CollisionComponent resting = null!;
        Entity child = null!;
        var scene = new Scene((_, body) =>
        {
            child = NewBody("child", out resting);
            child.RootComponent!.LocalPosition = new Vector3(0f, 5f, 0f);
            body.AddChild(child);
        });

        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
            Assert.True(scene.BodyX > 0f);
            Assert.Equal(resting.Bodies[0].WorldTransform.Translation.X, child.RootComponent!.Position.X, 1e-4f);
        }
    }

    [Fact]
    public void ADeepBodyListedBeforeAShallowerOne_IsWrittenAfterIt()
    {
        var mid = new TransformComponent { LocalPosition = new Vector3(0f, 5f, 0f) };
        var deep = new CollisionComponent();
        deep.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        deep.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        deep.PhysicsDefinition.Mass = 1f;
        deep.PhysicsDefinition.ApplyGravity = false;
        var scene = new Scene((_, body) =>
        {
            // The deep branch comes first in the tree, so it is updated and queued before the body under the root.
            var shallow = body.RootComponent!.Children[0];
            body.RootComponent.RemoveChildComponent(shallow);
            body.RootComponent.AddChildComponent(mid);
            mid.AddChildComponent(deep);
            body.RootComponent.AddChildComponent(shallow);
        });

        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
            Assert.True(scene.BodyX > 0f);
            Assert.Equal(deep.Bodies[0].WorldTransform.Translation.X, mid.Position.X, 1e-4f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARenderProjection_ShowsThePoseOfTheFrame(bool snapToPixel)
    {
        var projection = new RenderProjectionComponent { SnapToPixel = snapToPixel };
        var scene = new Scene((world, body) =>
        {
            world.SpacePolicyName = SimulationSpacePolicyNames.TopDownElevation;
            body.RootComponent!.AddChildComponent(projection);
        });
        scene.Collision.Velocity = new Vector3(60f, 60f, 120f);
        var policy = scene.World.PhysicsWorld.SpacePolicy;

        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
            var expected = policy.DeriveRenderPosition(scene.Body.RootComponent!.Position);
            if (snapToPixel)
            {
                expected = policy.SnapRenderPosition(expected);
            }

            Assert.True(Vector3.Distance(expected, projection.Position) < 1e-3f, $"{expected} {projection.Position}");
        }
    }

    [Fact]
    public void AKineticVolumeCarriedByADynamicEntity_IsWhereTheEntityIs()
    {
        var volume = new CollisionComponent();
        volume.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        volume.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        var scene = new Scene((_, body) => body.RootComponent!.AddChildComponent(volume));

        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
            Assert.Equal(scene.BodyX, volume.Bodies[0].WorldTransform.Translation.X, 1e-4f);
        }
    }

    [Fact]
    public void AStepRunByTheDriverOfAPreview_ShowsThePoseOfThatStep()
    {
        var scene = new Scene();

        for (int i = 0; i < 4; i++)
        {
            // What a preview does: the world, then its physics world, with no physics component of the game.
            scene.World.Update(1f / 60f);
            scene.World.PhysicsWorld.Update(1f / 60f);
            Assert.True(scene.BodyX > 0f);
            Assert.Equal(scene.BodyX, scene.EntityX, 1e-4f);
        }
    }

    [Fact]
    public void AFollowCameraOfATargetAScriptMoves_KeepsItsBehaviour_WhileBodiesMove()
    {
        var camera = new PerspectiveCameraComponent();
        var walker = new Entity { Name = "walker", RootComponent = new TransformComponent() };
        var scene = new Scene((world, _) =>
        {
            var entity = new Entity { Name = "follow", RootComponent = camera };
            entity.AddComponent(new Follow2dCameraComponent { Target = walker });
            world.AddEntity(entity);
            // Listed after the camera: it moves once the camera has followed it.
            walker.AddComponent(new Walker());
            world.AddEntity(walker);
        });

        for (int i = 0; i < 4; i++)
        {
            float before = walker.RootComponent!.Position.X;
            scene.Frame();
            Assert.Equal(before, camera.LocalPosition.X);
        }
    }

    private sealed class Walker : EntityComponent
    {
        public override void Update(float elapsedTime) => Owner.RootComponent!.Position += Vector3.UnitX;
        public override EntityComponent Clone() => new Walker();
    }

    [Fact]
    public void AboveSixtyFramesASecond_TheCameraAndItsTargetStayTogether()
    {
        var camera = new PerspectiveCameraComponent();
        var scene = new Scene((world, body) =>
        {
            var entity = new Entity { Name = "follow", RootComponent = camera };
            entity.AddComponent(new Follow2dCameraComponent { Target = body });
            world.AddEntity(entity);
        });
        scene.FrameTicks = TimeSpan.TicksPerSecond / 144;
        int still = 0;

        for (int i = 0; i < 72; i++)
        {
            float before = scene.EntityX;
            scene.Frame();
            Assert.Equal(scene.BodyX, scene.EntityX, 1e-4f);
            Assert.Equal(scene.EntityX, camera.LocalPosition.X, 1e-4f);
            Assert.True(scene.EntityX >= before);
            still += scene.EntityX == before ? 1 : 0;
        }

        // Frames without a step happened, so both cases were seen.
        Assert.InRange(still, 20, 60);
    }

    private sealed class Shifter : EntityComponent
    {
        public Entity[] Group = null!;
        public bool Armed;

        public override void Update(float elapsedTime)
        {
            if (Armed)
            {
                Armed = false;
                Owner.World.ShiftEntities(Group, new Vector3(100f, 0f, 0f));
            }
        }

        public override EntityComponent Clone() => new Shifter();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACameraShiftedWithItsTarget_StaysWithItInTheFrameOfTheShift(bool shot)
    {
        var camera = new PerspectiveCameraComponent();
        var shifter = new Shifter();
        var scene = shot
            ? ShotScene(Following(new Vector3(0f, 0f, 10f)), out camera)
            : new Scene((world, body) =>
            {
                var entity = new Entity { Name = "Camera follow", RootComponent = camera };
                entity.AddComponent(new Follow2dCameraComponent { Target = body });
                world.AddEntity(entity);
            });
        var driver = new Entity { Name = "shifter" };
        driver.AddComponent(shifter);
        scene.World.AddEntity(driver);
        scene.Frame();
        scene.Frame();
        shifter.Group = [scene.Body, camera.Owner];
        shifter.Armed = true;

        scene.Frame();

        Assert.True(scene.EntityX > 100f);
        Assert.Equal(scene.EntityX, camera.LocalPosition.X, 1e-3f);
    }

    [Fact]
    public void APositionAScriptGivesARestingBody_IsOverwrittenInTheSameFrame()
    {
        var scene = new Scene();
        scene.Collision.Velocity = Vector3.Zero;
        scene.Frame();
        float rest = scene.BodyX;
        var driver = new Entity { Name = "mover" };
        driver.AddComponent(new Teleport { Target = scene.Body });
        scene.World.AddEntity(driver);

        scene.Frame();
        scene.Frame();

        Assert.Equal(rest, scene.EntityX, 1e-4f);
    }

    private sealed class Teleport : EntityComponent
    {
        public Entity Target = null!;
        public override void Update(float elapsedTime) => Target.RootComponent!.Position = new Vector3(20f, 0f, 0f);
        public override EntityComponent Clone() => new Teleport();
    }

    private sealed class SteppedSource : ICameraTrackFollowSource
    {
        public Vector3 Position { get; set; }
        public bool Moved { get; set; }
        public string Description => "stepped source";
        public bool MovedByPhysicsStep() => Moved;

        public bool TryGetWorldPosition(out Vector3 position)
        {
            position = Position;
            return true;
        }
    }
}
