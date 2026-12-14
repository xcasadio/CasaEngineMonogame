using System.Globalization;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The track key of PlayCameraTrack and StartCameraTrack (ADR-0326) over real camera tracks and a real world, without a
/// graphics device: a camera plays the track an action names, one after the other on a single camera, a failure names the
/// action and the value, and the component holds the track of a play and gives it back. Each track here has 3 keys at 10 keys
/// per second, all at the same position, so a track lasts six frames of 0.05 seconds and the camera tells which track plays. A
/// frame runs the coroutines, then the camera entity, as the game does. Runs in <see cref="ProjectEnvironmentCollection"/>: the
/// asset catalogue and the log seam are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraTrackKeyRuntimeTests
{
    private const float Step = 0.05f;

    /// <summary>A track of three keys at (<paramref name="x"/>, 0, 0), at 10 keys per second.</summary>
    private static string TrackAt(float x)
    {
        var position = x.ToString(CultureInfo.InvariantCulture);
        var keys = string.Join(",", Enumerable.Range(0, 3).Select(frame =>
            $"{{\"frame\": {frame}, \"position\": [{position}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}}"));
        return $"{{\"frame_rate\": {{\"numerator\": 10, \"denominator\": 1}}, \"interpolation\": \"step\", \"keys\": [{keys}]}}";
    }

    [Fact]
    public void ThreePlayCameraTracksInASequence_PlayTheirOwnTrackOnOneCamera_EachAfterThePreviousEnded()
    {
        using var scene = new Scene(ownTrack: false);
        var first = scene.AddTrack("shot-1", 100f);
        var second = scene.AddTrack("shot-2", 200f);
        var third = scene.AddTrack("shot-3", 300f);
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = second.ToString() }); // by id
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-3" });

        scene.Play(sequence);
        var xByFrame = new List<float>();
        var generationByFrame = new List<int>();
        for (var frame = 0; frame < 100 && (frame == 0 || scene.World.CutsceneDirector.IsPlaying); frame++)
        {
            scene.Frame();
            xByFrame.Add(scene.Camera.LocalPosition.X);
            generationByFrame.Add(scene.Track.PlayGeneration);
        }

        scene.Frame();
        Assert.Equal(CutsceneRuntimeState.Completed, scene.World.CutsceneDirector.GetDebugSnapshot().State);

        // The pieces come in order, each one for the six frames of its track, and a piece starts after the previous one ended.
        var distinct = xByFrame.Distinct().ToArray();
        Assert.Equal([100f, 200f, 300f], distinct);
        foreach (var x in distinct)
        {
            Assert.True(xByFrame.Count(value => value == x) >= 5, $"the track at {x}");
        }

        Assert.Equal(3, scene.Track.PlayGeneration);
        Assert.Equal(1, generationByFrame[0]);
        Assert.Equal(new[] { 1, 2, 3 }, generationByFrame.Distinct().ToArray());
        for (var index = 1; index < xByFrame.Count; index++)
        {
            Assert.Equal(xByFrame[index] != xByFrame[index - 1], generationByFrame[index] != generationByFrame[index - 1]);
        }

        // The tracks were held one at a time: the last one stays with the component, the others were given back.
        Assert.Equal(0, scene.Rig.HandleCount(first));
        Assert.Equal(0, scene.Rig.HandleCount(second));
        Assert.Equal(1, scene.Rig.HandleCount(third));
        Assert.True(scene.Track.IsEnded);
    }

    [Fact]
    public void APlayCameraTrackWithoutTrack_PlaysTheOwnTrackOfTheCamera_AfterAGivenOne()
    {
        using var scene = new Scene(ownTrack: true);
        var given = scene.AddTrack("shot-1", 200f);
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });

        scene.Play(sequence);
        scene.Frame();
        Assert.Equal(200f, scene.Camera.LocalPosition.X);
        Assert.Equal(1, scene.Rig.HandleCount(given));

        for (var frame = 0; frame < 100 && scene.Camera.LocalPosition.X == 200f; frame++)
        {
            scene.Frame();
        }

        Assert.Equal(100f, scene.Camera.LocalPosition.X); // the own track of the component
        Assert.Equal(0, scene.Rig.HandleCount(given));
        Assert.Equal(1, scene.Rig.HandleCount(CameraTrackTestRig.TrackId));
    }

    [Fact]
    public void ATrackKey_NeedsNoOwnTrackOnTheCamera_AndAnActionWithoutOneFailsNamingTheEntity()
    {
        using var scene = new Scene(ownTrack: false);

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Frame();

        CutsceneDebugSnapshot snapshot = scene.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal(
            "PlayCameraTrack: entity 'Camera' has no camera track to play: its CameraTrackComponent names no 'track' and the action gives none.",
            snapshot.ActiveActionStopReason);
        Assert.Equal(0, scene.Track.PlayGeneration);
    }

    [Fact]
    public void AStartCameraTrackWithATrack_PlaysItAtOnce_TheComponentHoldsItAfterTheCutscene_AndStopGivesItBack()
    {
        using var scene = new Scene(ownTrack: false);
        var given = scene.AddTrack("shot-1", 200f);

        scene.Play(new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        scene.Frame();

        Assert.Equal(CutsceneRuntimeState.Completed, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(200f, scene.Camera.LocalPosition.X);
        Assert.Equal(1, scene.Rig.HandleCount(given));

        scene.Track.Stop();

        Assert.Equal(0, scene.Rig.HandleCount(given));
    }

    [Fact]
    public void AStartCameraTrackWithATrack_IsReplacedByTheNextPlayAndItsTrackIsGivenBack()
    {
        using var scene = new Scene(ownTrack: false);
        var first = scene.AddTrack("shot-1", 200f);
        var second = scene.AddTrack("shot-2", 300f);
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" });

        scene.Play(sequence);
        scene.Frame();

        Assert.Equal(300f, scene.Camera.LocalPosition.X);
        Assert.Equal(0, scene.Rig.HandleCount(first));
        Assert.Equal(1, scene.Rig.HandleCount(second));
    }

    [Theory]
    [InlineData("PlayCameraTrack", "no-such-track", "PlayCameraTrack: track 'no-such-track' cannot be played: it is not in the asset catalog.")]
    [InlineData("StartCameraTrack", "no-such-track", "StartCameraTrack: track 'no-such-track' cannot be played: it is not in the asset catalog.")]
    [InlineData("PlayCameraTrack", CameraTrackTestRig.FilmName, "PlayCameraTrack: track 'unit-track-film' cannot be played: asset 'unit-track-film'")]
    [InlineData("StartCameraTrack", CameraTrackTestRig.FilmName, "StartCameraTrack: track 'unit-track-film' cannot be played: asset 'unit-track-film'")]
    [InlineData("PlayCameraTrack", "broken", "PlayCameraTrack: track 'broken' cannot be played: the asset 'broken'")]
    public void ATrackThatCannotBePlayed_FailsTheAction_NamingTheActionAndTheValue_AndNothingStaysHeld(string type, string track, string reason)
    {
        using var scene = new Scene(ownTrack: true);
        var broken = scene.AddTrack("broken", "this is not a track");
        CutsceneActionData action = type == "PlayCameraTrack"
            ? new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = track }
            : new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = track };

        scene.Play(action);
        scene.Frame();

        CutsceneDebugSnapshot snapshot = scene.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.StartsWith(reason, snapshot.ActiveActionStopReason);
        Assert.Equal(0, scene.Track.PlayGeneration);
        Assert.False(scene.Track.IsPlaying);
        Assert.False(scene.Track.HasPose);
        Assert.Equal(0, scene.Rig.HandleCount(broken));
        Assert.Equal(1, scene.Rig.HandleCount(CameraTrackTestRig.TrackId)); // the own track only
    }

    [Fact]
    public void AFollowThatCannotBeResolved_FailsBeforeTheTrackIsAcquired_AndNothingStaysHeld()
    {
        using var scene = new Scene(ownTrack: false);
        var given = scene.AddTrack("shot-1", 200f);

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1", FollowName = "Ghost" });
        scene.Frame();

        Assert.Equal(CutsceneRuntimeState.Failed, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(0, scene.Rig.HandleCount(given));
        Assert.Equal(0, scene.Track.PlayGeneration);
    }

    [Fact]
    public void AGivenTrack_IsFollowedLikeTheOwnTrack()
    {
        using var scene = new Scene(ownTrack: false);
        scene.AddTrack("shot-1", 200f);
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(0f, 7f, 0f));

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1", FollowName = "Actor" });
        scene.Frame();
        Assert.Equal(new Vector3(200f, 7f, 0f), scene.Camera.LocalPosition);

        actor.RootComponent!.LocalPosition = new Vector3(0f, 9f, 0f);
        scene.Frame();

        Assert.Equal(new Vector3(200f, 9f, 0f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void WhenThePlayStops_TheGivenTrackIsGivenBack()
    {
        using var scene = new Scene(ownTrack: false);
        var given = scene.AddTrack("shot-1", 200f);
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        scene.Frame();
        Assert.Equal(1, scene.Rig.HandleCount(given));

        scene.World.CutsceneDirector.Stop();
        scene.Frame();
        scene.Frame();

        Assert.False(scene.Track.IsPlaying);
        Assert.Equal(0, scene.Rig.HandleCount(given));
    }

    private sealed class Scene : IDisposable
    {
        private long _frame;

        public Scene(bool ownTrack)
        {
            Rig = new CameraTrackTestRig(TrackAt(100f));
            CameraEntity = Rig.AddCamera(null, track: ownTrack ? CameraTrackTestRig.TrackName : string.Empty);
        }

        public CameraTrackTestRig Rig { get; }

        public World World => Rig.World;

        public Entity CameraEntity { get; }

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);

        public PerspectiveCameraComponent Camera => CameraTrackTestRig.Camera(CameraEntity);

        public Guid AddTrack(string name, float x) => Rig.AddTrack(name, TrackAt(x));

        public Guid AddTrack(string name, string json) => Rig.AddTrack(name, json);

        public void Dispose() => Rig.Dispose();

        public void Play(CutsceneActionData action) => World.CutsceneDirector.Play(new CutsceneAsset { Name = "Track", RootAction = action });

        /// <summary>One frame of the game: the runtime systems of the world (the director, the coroutines), then the camera entity.</summary>
        public void Frame()
        {
            _frame++;
            World.RuntimeSystems.Update(FrameTime.FromElapsedTime(Step, _frame));
            CameraEntity.Update(Step);
        }
    }
}
