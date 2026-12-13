using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The camera track component that follows a world position (ADR-0320) and is clocked by a real world video: the camera follows
/// the source in the updates in which the picture does not change, and the offset added is the key of the picture. The asset
/// catalogue is global state: these tests share the single-threaded GPU collection. The film has 3 pictures at 10 pictures per
/// second.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CameraTrackComponentFollowGpuTests : IDisposable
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

    private CameraTrackTestRig NewRig(string interpolation)
    {
        var path = WorldVideoTestFiles.Write(3, 10, 1);
        _files.Add(path);
        return new CameraTrackTestRig(
            CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, interpolation),
            path,
            GpuDeviceHost.Instance.GraphicsDevice);
    }

    [GpuFact]
    public void AStepTrackClockedByAFilm_FollowsTheSource_BetweenTwoPictures()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig("step");
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var source = new CameraTrackComponentFollowTests.MovingSource { Position = new Vector3(0f, 1f, 0f) };
            track.Play(source);
            CameraTrackTestRig.Film(film).Play();
            Assert.Equal(new Vector3(10f, 1f, 0f), camera.LocalPosition);

            // The film does not change picture: only the camera entity is updated, and the camera moves with the source.
            source.Position = new Vector3(5f, 2f, 3f);
            cameraEntity.Update(0.016f);
            Assert.Equal(0, CameraTrackTestRig.Film(film).CurrentFrameIndex);
            Assert.Equal(new Vector3(15f, 2f, 3f), camera.LocalPosition);

            // The picture changes: the key of the picture is the offset.
            film.Update(0.1f);
            Assert.Equal(1, CameraTrackTestRig.Film(film).CurrentFrameIndex);
            Assert.Equal(new Vector3(25f, 2f, 3f), camera.LocalPosition);
            Assert.True(track.IsPlaying);
        });
    }

    [GpuFact]
    public void ALinearTrackClockedByAFilm_AddsTheSourceToThePositionAtThePlayedTime()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig("linear");
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var source = new CameraTrackComponentFollowTests.MovingSource { Position = new Vector3(0f, 1f, 0f) };
            track.Play(source);
            CameraTrackTestRig.Film(film).Play();

            film.Update(0.05f);
            Assert.Equal(new Vector3(15f, 1f, 0f), camera.LocalPosition);

            source.Position = new Vector3(4f, 1f, 0f);
            cameraEntity.Update(0.016f);
            Assert.Equal(new Vector3(19f, 1f, 0f), camera.LocalPosition);
        });
    }

    [GpuFact]
    public void WhenTheFilmEnds_TheFollowEnds_AfterTheLastReposeOfTheSource()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig("step");
            var film = rig.AddFilm();
            var cameraEntity = rig.AddCamera("Film");
            var camera = CameraTrackTestRig.Camera(cameraEntity);
            var track = CameraTrackTestRig.Track(cameraEntity);
            var source = new CameraTrackComponentFollowTests.MovingSource { Position = Vector3.Zero };
            track.Play(source);
            CameraTrackTestRig.Film(film).Play();

            film.Update(1f);
            source.Position = new Vector3(0f, 9f, 0f);
            cameraEntity.Update(0.016f);

            Assert.True(track.IsEnded);
            Assert.Equal(new Vector3(30f, 9f, 0f), camera.LocalPosition);
            var reads = source.Reads;

            source.Position = new Vector3(0f, -9f, 0f);
            cameraEntity.Update(0.016f);

            Assert.Equal(new Vector3(30f, 9f, 0f), camera.LocalPosition);
            Assert.Equal(reads, source.Reads);
        });
    }
}
