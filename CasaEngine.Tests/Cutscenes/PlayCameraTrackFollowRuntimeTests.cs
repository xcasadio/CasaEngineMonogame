using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// PlayCameraTrack with a follow and a bone (ADR-0347) over a real camera track and a real world, without a graphics device:
/// the camera follows the root of an entity, or one of its bones, by name or by role, the failures of the start name the entity
/// and the bone and leave the track unstarted, and the follow ends with the play, the track or the entity. The track here has
/// 41 keys at 10 keys per second, all at (1, 2, 3), so the position of the camera minus (1, 2, 3) is where it follows. A frame
/// runs the coroutines, then the camera entity, as the game does. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue and the log seam are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayCameraTrackFollowRuntimeTests
{
    private const float Step = 0.05f;

    private static readonly Vector3 Key = new(1f, 2f, 3f);

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void FollowingAnEntityByName_TheCameraIsTheKeyOffsetFromItsRoot_InWorldAxes()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(100f, 0f, -4f));

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });
        scene.Frame();
        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(Key + new Vector3(100f, 0f, -4f), scene.Camera.LocalPosition);

        // The actor moves and turns: only its position counts, and the offset is not turned with it.
        actor.RootComponent!.LocalPosition = new Vector3(-7f, 5f, 20f);
        actor.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        scene.Frame();

        Assert.Equal(Key + new Vector3(-7f, 5f, 20f), scene.Camera.LocalPosition);
        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(Quaternion.Identity, scene.Camera.LocalOrientation)), 5);
        Assert.Equal(0.8f, scene.Camera.FieldOfView, 4);
    }

    [Fact]
    public void FollowingARole_ResolvesItToItsEntity()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Anything", new Vector3(0f, 9f, 0f));
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "target" },
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$target" },
        };

        scene.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["target"] = actor });
        scene.Frame();

        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(Key + new Vector3(0f, 9f, 0f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void FollowingABone_TheCameraIsTheKeyOffsetFromTheJointInTheCurrentPose()
    {
        using var scene = new Scene();
        // The root of the entity is four meters in front of the origin; the clip moves the hand four meters along X in a second.
        SkinnedMeshComponent mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(scene.World, "Actor", new Vector3(0f, 0f, -4f));
        Assert.True(mesh.PlayAnimation("Reach", false));

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor", Bone = "Hand" });
        scene.Frame();
        Assert.Equal(Key + new Vector3(0f, 0f, -4f), scene.Camera.LocalPosition);

        mesh.Update(0.5f);
        scene.Frame();
        Assert.Equal(Key.X + 2f, scene.Camera.LocalPosition.X, 3);
        Assert.Equal(Key.Z - 4f, scene.Camera.LocalPosition.Z, 3);

        mesh.Update(1f);
        scene.Frame();
        Assert.Equal(Key.X + 4f, scene.Camera.LocalPosition.X, 3);
    }

    [Fact]
    public void FollowingAnEntityMovedByMoveBy_TheCameraKeepsItsOffsetAtEachFrame()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", Vector3.Zero);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(0f, 0f, -10f), Seconds = 1f });
        parallel.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });

        scene.Play(parallel);
        scene.Frame();
        scene.Frame();
        var previous = float.MaxValue;
        for (var frame = 0; frame < 10; frame++)
        {
            scene.Frame();

            Assert.True(scene.Track.IsPlaying);
            Assert.Equal(actor.RootComponent!.Position + Key, scene.Camera.LocalPosition);
            Assert.True(actor.RootComponent.Position.Z < previous);
            previous = actor.RootComponent.Position.Z;
        }
    }

    [Fact]
    public void WithoutAFollow_TheTrackIsPlayedAsBefore()
    {
        using var scene = new Scene();
        PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(100f, 0f, -4f));

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Frame();

        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(Key, scene.Camera.LocalPosition);
    }

    [Theory]
    [InlineData("Ghost", null, "PlayCameraTrack: entity 'Ghost' to follow was not found in the world.")]
    [InlineData("Camera", null, "PlayCameraTrack: entity 'Camera' is the camera of the track and cannot follow itself.")]
    [InlineData("Camera", "Hand", "PlayCameraTrack: entity 'Camera' is the camera of the track and cannot follow itself.")]
    [InlineData("Bare", null, "PlayCameraTrack: entity 'Bare' has no root component to follow.")]
    [InlineData("Plain", "Hand", "PlayCameraTrack: entity 'Plain' has no SkinnedMeshComponent to find bone 'Hand'.")]
    [InlineData("NoPose", "Hand", "PlayCameraTrack: entity 'NoPose' has no animated pose to find bone 'Hand'.")]
    [InlineData("Actor", "Tail", "PlayCameraTrack: bone 'Tail' was not found in the skeleton of entity 'Actor'.")]
    public void AFollowThatCannotBeResolved_FailsTheAction_NamingTheEntityAndTheBone_AndTheTrackDoesNotStart(string follow, string bone, string reason)
    {
        using var scene = new Scene();
        PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(scene.World, "Actor", Vector3.Zero);
        PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Plain", Vector3.Zero);
        scene.World.Entities.Add(new Entity { Name = "Bare" });
        scene.World.Entities.Add(new Entity { Name = "NoPose", RootComponent = new SkinnedMeshComponent() });
        Assert.Equal(0, scene.Track.PlayGeneration);

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = follow, Bone = bone });
        scene.Frame();

        CutsceneDebugSnapshot snapshot = scene.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal(reason, snapshot.ActiveActionStopReason);
        Assert.Equal(0, scene.Track.PlayGeneration);
        Assert.False(scene.Track.IsPlaying);
        Assert.False(scene.Track.HasPose);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction_NamingTheRole()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", Vector3.Zero);
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "target" },
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$target" },
        };
        scene.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["target"] = actor });
        scene.World.Entities.Remove(actor);

        scene.Frame();

        CutsceneDebugSnapshot snapshot = scene.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal("PlayCameraTrack: entity '$target' to follow was not found in the world.", snapshot.ActiveActionStopReason);
        Assert.False(scene.Track.IsPlaying);
    }

    [Fact]
    public void WhenTheFollowedEntityLeavesTheWorld_TheFollowStops_TheTrackGoesOnToItsEnd_AndOneWarningIsLogged()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(10f, 0f, 0f));
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });
            scene.Frame();
            actor.RootComponent!.LocalPosition = new Vector3(20f, 0f, 0f);
            scene.Frame();
            Assert.Equal(Key + new Vector3(20f, 0f, 0f), scene.Camera.LocalPosition);

            scene.World.Entities.Remove(actor);
            actor.RootComponent.LocalPosition = new Vector3(999f, 0f, 0f);
            for (var frame = 0; frame < 5; frame++)
            {
                scene.Frame();
            }

            Assert.True(scene.Track.IsPlaying);
            Assert.Equal(Key + new Vector3(20f, 0f, 0f), scene.Camera.LocalPosition);

            for (var frame = 0; frame < 100 && scene.Track.IsPlaying; frame++)
            {
                scene.Frame();
            }
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        scene.Frame();
        Assert.True(scene.Track.IsEnded);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(Key + new Vector3(20f, 0f, 0f), scene.Camera.LocalPosition);
        var warning = Assert.Single(logger.Warnings);
        Assert.Contains("entity 'Actor'", warning);
    }

    [Fact]
    public void WhenThePlayStops_TheTrackStops_TheCameraKeepsItsPose_AndTheFollowEnds()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(10f, 0f, 0f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });
        scene.Frame();
        actor.RootComponent!.LocalPosition = new Vector3(30f, 0f, 0f);
        scene.Frame();
        Assert.Equal(Key + new Vector3(30f, 0f, 0f), scene.Camera.LocalPosition);

        scene.World.CutsceneDirector.Stop();
        scene.Frame();
        Assert.False(scene.Track.IsPlaying);

        actor.RootComponent.LocalPosition = new Vector3(-500f, 0f, 0f);
        scene.Frame();
        scene.Frame();

        Assert.Equal(Key + new Vector3(30f, 0f, 0f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void WhenTheTrackEnds_TheActionEnds_AndTheCameraDoesNotFollowAnyMore()
    {
        using var scene = new Scene();
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(10f, 0f, 0f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });

        for (var frame = 0; frame < 100 && (frame == 0 || scene.Track.IsPlaying); frame++)
        {
            scene.Frame();
        }

        scene.Frame();
        Assert.True(scene.Track.IsEnded);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        var ended = scene.Camera.LocalPosition;

        actor.RootComponent!.LocalPosition = new Vector3(-500f, 0f, 0f);
        scene.Frame();

        Assert.Equal(ended, scene.Camera.LocalPosition);
    }

    private sealed class Scene : IDisposable
    {
        private readonly CameraTrackTestRig _rig;
        private long _frame;

        public Scene()
        {
            _rig = new CameraTrackTestRig(KeysJson());
            CameraEntity = _rig.AddCamera(null);
        }

        public World World => _rig.World;

        public Entity CameraEntity { get; }

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);

        public PerspectiveCameraComponent Camera => CameraTrackTestRig.Camera(CameraEntity);

        public void Dispose() => _rig.Dispose();

        public void Play(CutsceneActionData action) => World.CutsceneDirector.Play(new CutsceneAsset { Name = "Follow", RootAction = action });

        /// <summary>One frame of the game: the runtime systems of the world (the director, the coroutines), then the camera entity.</summary>
        public void Frame()
        {
            _frame++;
            World.RuntimeSystems.Update(FrameTime.FromElapsedTime(Step, _frame));
            CameraEntity.Update(Step);
        }

        /// <summary>41 keys, at 10 keys per second: 4 seconds, all at (1, 2, 3), field of view 0.8, no rotation.</summary>
        private static string KeysJson()
        {
            var keys = string.Join(",", Enumerable.Range(0, 41).Select(frame =>
                $"{{\"frame\": {frame}, \"position\": [1, 2, 3], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}}"));
            return $"{{\"frame_rate\": {{\"numerator\": 10, \"denominator\": 1}}, \"interpolation\": \"step\", \"keys\": [{keys}]}}";
        }
    }
}
