using System.Reflection;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The camera track component (ADR-0266) clocked by a real world video: the pose follows the picture of the film in the update
/// that changes it, whatever the order of the entities and of the plays, the end of the track is the end of the film, the clock
/// is looked up by <c>Play</c>, and the frames allocate nothing. The asset catalogue is global state: these tests share the
/// single-threaded GPU collection. The film has 3 pictures at 10 pictures per second.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CameraTrackComponentGpuTests : IDisposable
{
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
                // A test that keeps its player open leaves the temporary file to the system.
            }
        }
    }

    private CameraTrackTestRig NewRig(string trackJson = null)
    {
        var path = WorldVideoTestFiles.Write(3, 10, 1);
        _files.Add(path);
        return new CameraTrackTestRig(trackJson ?? CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }), path, GpuDeviceHost.Instance.GraphicsDevice);
    }

    private static int Subscribers(VideoSpriteComponent film)
    {
        var field = typeof(VideoSpriteComponent).GetField(nameof(VideoSpriteComponent.FrameChanged), BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (field.GetValue(film) as Delegate)?.GetInvocationList().Length ?? 0;
    }

    private static readonly Vector3 Key0 = new(10f, 0f, 0f);
    private static readonly Vector3 Key1 = new(20f, 0f, 0f);
    private static readonly Vector3 Key2 = new(30f, 0f, 0f);

    [GpuFact]
    public void ThePoseFollowsThePictureOfTheFilm_InTheSameUpdate()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();
            CameraTrackTestRig.Film(film).Play();
            Assert.Equal(Key0, camera.LocalPosition);

            // Only the film is updated: the pose has already moved, no update of the camera entity is needed.
            film.Update(0.1f);
            Assert.Equal(1, CameraTrackTestRig.Film(film).CurrentFrameIndex);
            Assert.Equal(Key1, camera.LocalPosition);
            Assert.Equal(0.51f, camera.FieldOfView, 4);

            film.Update(0.1f);
            Assert.Equal(Key2, camera.LocalPosition);
            Assert.True(track.IsPlaying);
        });
    }

    [GpuFact]
    public void ATrackOnAFilm_HoldsThePictureOfAFollowCamera_UpToTheEndOfTheFilm()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var hero = new Entity { Name = "hero", RootComponent = new TransformComponent { LocalPosition = new Vector3(3f, 0f, -10f) } };
            rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = hero }, hero);
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            cameraEntity.AddComponent(new PictureFollowCameraComponent { TargetEntityName = "hero" });
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            Assert.NotEqual(Vector2.Zero, camera.ShownPictureOffset);
            Vector2 followed = camera.ShownPictureOffset;

            CameraTrackTestRig.Track(cameraEntity).Play();
            CameraTrackTestRig.Film(film).Play();
            film.Update(0.1f);
            cameraEntity.Update(0.1f);
            Assert.Equal(Key1, camera.LocalPosition);
            Assert.Equal(Vector2.Zero, camera.ShownPictureOffset);

            film.Update(1f);
            cameraEntity.Update(0.016f);
            Assert.True(CameraTrackTestRig.Track(cameraEntity).IsEnded);
            Assert.Equal(Vector3.Zero, camera.LocalPosition);
            Assert.Equal(followed, camera.ShownPictureOffset);
        });
    }

    [GpuFact]
    public void ALinearTrackFollowsThePlayedTimeOfTheFilm_BetweenItsPictures_InTheSameUpdate()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
            var film = rig.AddFilm();
            var filmComponent = CameraTrackTestRig.Film(film);
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();
            filmComponent.Play();
            Assert.Equal(Key0, camera.LocalPosition);

            // Only the film is updated: 10 pictures per second, half a picture in, the camera is halfway to the next key.
            film.Update(0.05f);
            Assert.Equal(0, filmComponent.CurrentFrameIndex);
            Assert.Equal(0.05, filmComponent.PositionSeconds, 6);
            Assert.Equal(15f, camera.LocalPosition.X, 3);

            film.Update(0.075f);
            Assert.Equal(1, filmComponent.CurrentFrameIndex);
            Assert.Equal(22.5f, camera.LocalPosition.X, 3);
            Assert.Equal(0.5125f, camera.FieldOfView, 4);

            // The film ends: the camera is on the key of its last picture.
            film.Update(1f);
            Assert.True(filmComponent.IsEnded);
            cameraEntity.Update(0.016f);
            Assert.Equal(Key2, camera.LocalPosition);
            Assert.True(track.IsEnded);
        });
    }

    [GpuFact]
    public void ATrackKeyedPastTheLastPicture_NeverMovesBackAtTheEndOfTheFilm()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // Three pictures, keys at 0 and 3: during the last picture the camera stops at the pose of picture 2.
            using var rig = NewRig(CameraTrackTestRig.TrackJson(new[] { 0, 3 }, "linear"));
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();
            CameraTrackTestRig.Film(film).Play();

            var previous = camera.LocalPosition.X;
            for (var i = 0; i < 40 && !CameraTrackTestRig.Film(film).IsEnded; i++)
            {
                film.Update(0.01f);
                Assert.True(camera.LocalPosition.X >= previous - 1e-4f, $"update {i}: {camera.LocalPosition.X} after {previous}");
                previous = camera.LocalPosition.X;
            }

            Assert.True(CameraTrackTestRig.Film(film).IsEnded);
            Assert.Equal(30f, camera.LocalPosition.X, 3);
        });
    }

    [GpuFact]
    public void ALinearTrackFollowingAFilm_AllocatesNothingAtEachUpdateOfTheFilm()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();
            CameraTrackTestRig.Film(film).Play();
            film.Update(0.001f);

            // Small steps between the pictures: the film advances, raises its advance and the track poses the camera.
            var before = AllocationWindow.Start();
            for (var i = 0; i < 30; i++)
            {
                film.Update(0.003f);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0, allocated);
            Assert.True(track.IsPlaying);
            Assert.True(camera.LocalPosition.X > 10f);
        });
    }

    [GpuFact]
    public void AStepTrackStaysOnTheKeyOfThePicture_BetweenItsPictures()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            CameraTrackTestRig.Track(cameraEntity).Play();
            CameraTrackTestRig.Film(film).Play();

            film.Update(0.05f);
            Assert.Equal(Key0, camera.LocalPosition);
            film.Update(0.075f);
            Assert.Equal(Key1, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void TheFirstPictureHasTheKeyOfItsFrame_WhateverTheOrderOfThePlays()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var filmComponent = CameraTrackTestRig.Film(film);

            // The film first, then the track.
            filmComponent.Play();
            track.Play();
            Assert.Equal(Key0, camera.LocalPosition);

            // Run the film to its end, then the track first, then the film.
            film.Update(0.1f);
            film.Update(0.1f);
            film.Update(0.2f);
            camera.LocalPosition = Vector3.Zero;
            track.Play();
            filmComponent.Play();
            Assert.Equal(Key0, camera.LocalPosition);
            Assert.True(track.IsPlaying);
        });
    }

    [GpuFact]
    public void ReplayingAFinishedFilm_PutsTheCameraBackOnTheFirstKey_InTheSameUpdate()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var filmComponent = CameraTrackTestRig.Film(film);
            track.Play();
            filmComponent.Play();
            film.Update(0.1f);
            film.Update(0.1f);
            Assert.Equal(Key2, camera.LocalPosition);

            // The film finishes before the camera entity is updated: the track still plays and follows the new play.
            film.Update(0.3f);
            Assert.True(filmComponent.IsEnded);
            filmComponent.Play();

            Assert.Equal(Key0, camera.LocalPosition);
            cameraEntity.Update(0.016f);
            Assert.True(track.IsPlaying);
            Assert.Equal(Key0, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void TheTrackEnds_WhenTheFilmEndsOnAPictureItAlreadyShowed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();
            CameraTrackTestRig.Film(film).Play();
            film.Update(0.1f);
            film.Update(0.1f);
            cameraEntity.Update(0.1f);
            Assert.True(track.IsPlaying);

            // The last picture is already shown: the film ends without a change of picture.
            film.Update(0.2f);
            Assert.True(CameraTrackTestRig.Film(film).IsEnded);
            Assert.True(track.IsPlaying);
            cameraEntity.Update(0.016f);

            Assert.False(track.IsPlaying);
            Assert.True(track.IsEnded);
            Assert.Equal(Key2, camera.LocalPosition);

            // The camera keeps the pose of the last key and no longer follows the film.
            CameraTrackTestRig.Film(film).Play();
            Assert.Equal(Key2, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void ACameraDeclaredBeforeTheFilm_FindsItAtPlay_AndFollowsIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var cameraEntity = rig.AddCamera("Film");
            var film = rig.AddFilm();
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);

            track.Play();
            CameraTrackTestRig.Film(film).Play();
            film.Update(0.1f);

            Assert.Contains(cameraEntity, rig.World.Entities);
            Assert.True(track.IsPlaying);
            Assert.Equal(Key1, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void BeforeTheFirstKey_TheCameraKeepsItsPose_UntilTheFilmReachesTheKey()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig(CameraTrackTestRig.TrackJson(new[] { 1, 2 }));
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            camera.LocalPosition = new Vector3(1f, 2f, 3f);

            track.Play();
            CameraTrackTestRig.Film(film).Play();
            Assert.False(track.HasPose);
            Assert.Equal(new Vector3(1f, 2f, 3f), camera.LocalPosition);

            film.Update(0.1f);
            Assert.True(track.HasPose);
            Assert.Equal(Key1, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void Stop_UnsubscribesFromTheFilm_AndPlayingTwiceSubscribesOnce()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var filmComponent = CameraTrackTestRig.Film(film);
            track.Play();
            filmComponent.Play();
            film.Update(0.1f);

            track.Stop();
            film.Update(0.1f);
            Assert.Equal(Key1, camera.LocalPosition);
            Assert.False(track.IsPlaying);

            // Playing twice in a row subscribes once; one Stop unsubscribes.
            track.Play();
            track.Play();
            Assert.Equal(1, Subscribers(filmComponent));
            filmComponent.Play();
            film.Update(0.1f);
            Assert.Equal(Key1, camera.LocalPosition);
            Assert.True(track.IsPlaying);

            track.Stop();
            Assert.Equal(0, Subscribers(filmComponent));
            camera.LocalPosition = Vector3.Zero;
            film.Update(0.1f);
            Assert.Equal(Vector3.Zero, camera.LocalPosition);
        });
    }

    [GpuFact]
    public void ReleasingTheFilm_EndsTheTrackAtItsNextUpdate()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var track = CameraTrackTestRig.Track(cameraEntity);
            track.Play();

            CameraTrackTestRig.Film(film).Dispose();
            cameraEntity.Update(0.016f);

            Assert.False(track.IsPlaying);
            Assert.True(track.IsEnded);
        });
    }

    [GpuFact]
    public void ThePlayOfATrackOnAFilm_AllocatesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var track = CameraTrackTestRig.Track(cameraEntity);
            var filmComponent = CameraTrackTestRig.Film(film);
            track.Play();
            filmComponent.Play();
            cameraEntity.Update(0.016f);
            track.Stop();
            track.Play();

            // Playing the track again, looking up its clock, subscribing and posing, then updating: no allocation.
            var before = AllocationWindow.Start();
            for (var i = 0; i < 30; i++)
            {
                track.Stop();
                track.Play();
                cameraEntity.Update(0.016f);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0, allocated);
            Assert.True(track.IsPlaying);
        });
    }
}
