using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The PlayCameraTrack and StartCameraTrack cutscene actions (ADR-0266) over a real world video and a real camera track:
/// the first picture shown has the pose of its key in both orders of a Parallel, PlayCameraTrack waits for the end of the
/// track and stops it when its play stops, StartCameraTrack returns at once and leaves the track running, and a later play of
/// the track takes it over. A frame of the game runs the coroutines, then the film, then the camera, as the game does. The
/// film has 3 pictures at 10 pictures per second; the keys are on pictures 0, 1 and 2.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CameraTrackCutsceneActionGpuTests : IDisposable
{
    private const float Step = 0.1f;

    private static readonly Vector3 Key0 = new(10f, 0f, 0f);
    private static readonly Vector3 Key1 = new(20f, 0f, 0f);
    private static readonly Vector3 Key2 = new(30f, 0f, 0f);

    private readonly List<string> _files = new();

    public void Dispose()
    {
        foreach (var file in _files)
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // Left to the system.
            }
        }
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParallelOfTheFilmAndTheTrack_ShowsTheFirstPictureWithTheKeyOfItsFrame_InBothOrders(bool trackFirst)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            var parallel = new ParallelCutsceneActionData();
            if (trackFirst)
            {
                parallel.Actions.Add(StartTrack());
                parallel.Actions.Add(StartFilm());
            }
            else
            {
                parallel.Actions.Add(StartFilm());
                parallel.Actions.Add(StartTrack());
            }

            scene.Play(parallel);

            // The coroutines of the children start in the update after the one that runs the Parallel, both in the same update,
            // before any update of an entity.
            scene.CoroutineUpdate();
            scene.CoroutineUpdate();

            // Nothing has updated an entity yet: the first picture to draw is picture 0 and the camera is on its key.
            Assert.Equal(0, scene.Video.CurrentFrameIndex);
            Assert.True(scene.Video.IsPlaying);
            Assert.True(scene.Track.IsPlaying);
            Assert.Equal(Key0, scene.Camera.LocalPosition);

            scene.RunFrame();
            Assert.Equal(1, scene.Video.CurrentFrameIndex);
            Assert.Equal(Key1, scene.Camera.LocalPosition);
        });
    }

    [GpuFact]
    public void PlayCameraTrack_WaitsForTheEndOfTheTrack_ThenTheNextActionRuns()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            var marker = scene.AddMarker();
            scene.Play(Sequence(StartFilm(), PlayTrack(), new HideSpriteCutsceneActionData { EntityName = "Marker" }));

            scene.CoroutineUpdate();
            Assert.True(scene.Track.IsPlaying);
            Assert.True(marker.IsVisible);

            var frames = 0;
            while (marker.IsVisible && frames < 20)
            {
                scene.RunFrame();
                frames++;
            }

            Assert.False(marker.IsVisible);
            Assert.True(scene.Track.IsEnded);
            Assert.Equal(Key2, scene.Camera.LocalPosition);
            Assert.InRange(frames, 3, 5);
            Assert.Equal(CutsceneRuntimeState.Completed, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        });
    }

    [GpuFact]
    public void PlayCameraTrack_WithAFollow_AddsTheFollowedPositionToTheKeyOfEachPicture_UpToTheEndOfTheFilm()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            var actor = new Entity { Name = "Actor", RootComponent = new StaticSpriteComponent() };
            actor.RootComponent!.LocalPosition = new Vector3(0f, 50f, 0f);
            scene.World.Entities.Add(actor);
            var marker = scene.AddMarker();
            scene.Play(Sequence(StartFilm(), new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" }, new HideSpriteCutsceneActionData { EntityName = "Marker" }));

            scene.CoroutineUpdate();
            Assert.Equal(Key0 + new Vector3(0f, 50f, 0f), scene.Camera.LocalPosition);

            scene.RunFrame();
            Assert.Equal(Key1 + new Vector3(0f, 50f, 0f), scene.Camera.LocalPosition);

            // The actor moves while the picture stays: the camera follows it in the update of the camera entity.
            actor.RootComponent.LocalPosition = new Vector3(5f, 60f, 0f);
            scene.Camera.LocalPosition = Vector3.Zero;
            scene.CameraEntity.Update(0.001f);
            Assert.Equal(Key1 + new Vector3(5f, 60f, 0f), scene.Camera.LocalPosition);

            var frames = 0;
            while (marker.IsVisible && frames < 20)
            {
                scene.RunFrame();
                frames++;
            }

            Assert.False(marker.IsVisible);
            Assert.True(scene.Track.IsEnded);
            Assert.Equal(Key2 + new Vector3(5f, 60f, 0f), scene.Camera.LocalPosition);
        });
    }

    [GpuFact]
    public void PlayCameraTrack_WithoutAClock_WaitsForItsOwnTimeToPassTheLastKey()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var cameraEntity = rig.AddCamera(null);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var world = rig.World;
            var marker = new Entity { Name = "Marker", RootComponent = new StaticSpriteComponent() };
            world.Entities.Add(marker);
            world.CutsceneDirector.Play(new CutsceneAsset
            {
                Name = "Track",
                RootAction = Sequence(PlayTrack(), new HideSpriteCutsceneActionData { EntityName = "Marker" }),
            });

            var frames = 0;
            while (marker.IsVisible && frames < 20)
            {
                frames++;
                world.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, frames));
                cameraEntity.Update(Step);
            }

            Assert.False(marker.IsVisible);
            Assert.True(track.IsEnded);
            Assert.Equal(Key2, CameraTrackTestRig.Camera(cameraEntity).LocalPosition);
            Assert.InRange(frames, 3, 6);
        });
    }

    [GpuFact]
    public void StartCameraTrack_ReturnsAtOnce_AndTheTrackRunsToItsEnd()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            var marker = scene.AddMarker();
            scene.Play(Sequence(StartFilm(), StartTrack(), new HideSpriteCutsceneActionData { EntityName = "Marker" }, Wait(10f)));

            scene.CoroutineUpdate();

            Assert.False(marker.IsVisible);
            Assert.True(scene.Track.IsPlaying);

            for (var frame = 0; frame < 6 && !scene.Track.IsEnded; frame++)
            {
                scene.RunFrame();
            }

            Assert.True(scene.Track.IsEnded);
            Assert.Equal(Key2, scene.Camera.LocalPosition);
            Assert.Equal(CutsceneRuntimeState.Playing, scene.World.CutsceneDirector.GetDebugSnapshot().State);
        });
    }

    [GpuTheory]
    [InlineData("stop")]
    [InlineData("replace")]
    public void AStoppedPlayCameraTrack_StopsTheTrack_AndTheCameraKeepsItsPose(string how)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            scene.Play(Sequence(StartFilm(), PlayTrack()));
            scene.CoroutineUpdate();
            scene.RunFrame();
            Assert.True(scene.Track.IsPlaying);
            Assert.Equal(Key1, scene.Camera.LocalPosition);

            if (how == "stop")
            {
                scene.World.CutsceneDirector.Stop();
            }
            else
            {
                scene.World.CutsceneDirector.Play(new CutsceneAsset { Name = "next", RootAction = Wait(10f) });
            }

            scene.CoroutineUpdate();

            Assert.False(scene.Track.IsPlaying);
            Assert.False(scene.Track.IsEnded);
            Assert.Equal(Key1, scene.Camera.LocalPosition);
        });
    }

    [GpuFact]
    public void AStoppedStartCameraTrack_LeavesTheTrackRunning()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            scene.Play(Sequence(StartFilm(), StartTrack(), Wait(10f)));
            scene.CoroutineUpdate();
            scene.RunFrame();

            scene.World.CutsceneDirector.Stop();
            scene.CoroutineUpdate();

            Assert.True(scene.Track.IsPlaying);
            scene.RunFrame();
            Assert.Equal(Key2, scene.Camera.LocalPosition);
        });
    }

    [GpuFact]
    public void ALaterPlayOfTheTrack_TakesItOver_TheStoppedActionDoesNotStopIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            scene.Play(Sequence(StartFilm(), PlayTrack()));
            scene.CoroutineUpdate();
            scene.RunFrame();

            // Another play starts the same track while the first one still waits for it, then the first one stops.
            scene.Track.Play();
            scene.World.CutsceneDirector.Stop();
            scene.CoroutineUpdate();

            Assert.True(scene.Track.IsPlaying);
        });
    }

    [GpuFact]
    public void ClearingTheWorld_WhilePlayCameraTrackWaits_DoesNotThrow_AndLeavesNoPlayingTrack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var scene = new Scene(rig, "Film");
            scene.Play(Sequence(StartFilm(), PlayTrack()));
            scene.CoroutineUpdate();
            scene.RunFrame();

            scene.World.ClearEntities();
            scene.CoroutineUpdate();

            Assert.False(scene.Track.IsPlaying);
        });
    }

    // ---- Helpers ----

    private CameraTrackTestRig NewRig()
    {
        var path = WorldVideoTestFiles.Write(3, 10, 1);
        _files.Add(path);
        return new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }), path, GpuDeviceHost.Instance.GraphicsDevice);
    }

    private static StartVideoSpriteCutsceneActionData StartFilm() => new() { EntityName = "Film" };

    private static StartCameraTrackCutsceneActionData StartTrack() => new() { EntityName = "Camera" };

    private static PlayCameraTrackCutsceneActionData PlayTrack() => new() { EntityName = "Camera" };

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    /// <summary>A film entity and a camera entity clocked by it in the rig's world, and frames in the order of the game.</summary>
    private sealed class Scene
    {
        private long _frame;

        public Scene(CameraTrackTestRig rig, string clock)
        {
            World = rig.World;
            Film = rig.AddFilm(clock);
            CameraEntity = rig.AddCamera(clock);
        }

        public World World { get; }

        public Entity Film { get; }

        public Entity CameraEntity { get; }

        public VideoSpriteComponent Video => CameraTrackTestRig.Film(Film);

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);

        public PerspectiveCameraComponent Camera => CameraTrackTestRig.Camera(CameraEntity);

        public void Play(CutsceneActionData root) => World.CutsceneDirector.Play(new CutsceneAsset { Name = "Track", RootAction = root });

        public void CoroutineUpdate()
        {
            _frame++;
            World.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, _frame));
        }

        /// <summary>One frame of the game: the coroutines, then the film, then the camera.</summary>
        public void RunFrame()
        {
            CoroutineUpdate();
            Film.Update(Step);
            CameraEntity.Update(Step);
        }

        public Entity AddMarker()
        {
            var marker = new Entity { Name = "Marker", RootComponent = new StaticSpriteComponent() };
            World.Entities.Add(marker);
            return marker;
        }
    }
}
