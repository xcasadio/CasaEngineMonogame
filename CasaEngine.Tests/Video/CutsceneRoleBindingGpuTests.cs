using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Tests.UI.Backend;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Video;

/// <summary>
/// Roles bound to entities that share one name (ADR-0302), over a real film and a real camera track: each action acts on its
/// own entity, and the cleanup of a stopped PlayVideoSprite or PlayCameraTrack finds its entity by reference, not by name,
/// after the bindings of its play are gone.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CutsceneRoleBindingGpuTests : IDisposable
{
    private static readonly Guid VideoId = Guid.Parse("d3000000-0000-4000-8000-000000000002");
    private const string VideoName = "role-film";
    private const float Step = 0.1f;

    private readonly List<string> _files = new();

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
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

    [GpuFact]
    public void PlayCameraTrack_OnTwoCamerasOfTheSameName_DrivesEachOwnTrack_AndTheStopStopsBoth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            Entity first = rig.AddCamera(null);
            Entity second = rig.AddCamera(null);
            CameraTrackComponent firstTrack = CameraTrackTestRig.Track(first);
            CameraTrackComponent secondTrack = CameraTrackTestRig.Track(second);
            var asset = new CutsceneAsset
            {
                Name = "Twins",
                Roles = { "left", "right" },
                RootAction = new ParallelCutsceneActionData
                {
                    Actions =
                    {
                        new PlayCameraTrackCutsceneActionData { EntityName = "$left" },
                        new PlayCameraTrackCutsceneActionData { EntityName = "$right" },
                    },
                },
            };

            rig.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["left"] = first, ["right"] = second });
            long frame = 0;
            CoroutineUpdate(rig.World, ref frame);
            CoroutineUpdate(rig.World, ref frame);

            Assert.True(firstTrack.IsPlaying);
            Assert.True(secondTrack.IsPlaying);

            rig.World.CutsceneDirector.Stop();
            CoroutineUpdate(rig.World, ref frame);

            Assert.False(firstTrack.IsPlaying);
            Assert.False(secondTrack.IsPlaying);
        });
    }

    [GpuFact]
    public void PlayCameraTrack_BoundToTheSecondCameraOfTheSameName_PlaysItAndStopsIt_NotTheFirst()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = NewRig();
            Entity first = rig.AddCamera(null);
            Entity second = rig.AddCamera(null);
            CameraTrackComponent firstTrack = CameraTrackTestRig.Track(first);
            CameraTrackComponent secondTrack = CameraTrackTestRig.Track(second);
            var asset = new CutsceneAsset
            {
                Name = "Track",
                Roles = { "camera" },
                RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "$camera" },
            };

            rig.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["camera"] = second });
            long frame = 0;
            CoroutineUpdate(rig.World, ref frame);

            Assert.False(firstTrack.IsPlaying);
            Assert.True(secondTrack.IsPlaying);

            // The cleanup runs in the coroutine update after the stop, when the bindings of the play are already gone.
            rig.World.CutsceneDirector.Stop();
            Assert.Null(rig.World.CutsceneDirector.GetBoundEntity("camera"));
            CoroutineUpdate(rig.World, ref frame);

            Assert.False(secondTrack.IsPlaying);
            Assert.False(secondTrack.IsEnded);
        });
    }

    [GpuFact]
    public void PlayVideoSprite_BoundToTheSecondFilmOfTheSameName_PlaysItAndStopsIt_NotTheFirst()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), GpuDeviceHost.Instance.GraphicsDevice);
            Entity first = AddFilm(harness);
            Entity second = AddFilm(harness);
            var asset = new CutsceneAsset
            {
                Name = "Film",
                Roles = { "film" },
                RootAction = new PlayVideoSpriteCutsceneActionData { EntityName = "$film" },
            };
            harness.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["film"] = second });
            long frame = 0;

            Frame(harness.World, ref frame, first, second);
            Frame(harness.World, ref frame, first, second);

            Assert.False(Video(first).IsPlaying);
            Assert.False(first.IsVisible);
            Assert.True(Video(second).IsPlaying);
            Assert.True(second.IsVisible);

            harness.World.CutsceneDirector.Stop();
            Assert.Null(harness.World.CutsceneDirector.GetBoundEntity("film"));
            harness.World.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, 10));

            Assert.False(Video(second).IsPlaying);
            Assert.False(second.IsVisible);
            Assert.False(Video(first).IsPlaying);
        });
    }

    private CameraTrackTestRig NewRig()
    {
        // One picture per second and three keys: a track that runs for seconds, long enough to be stopped.
        var path = WorldVideoTestFiles.Write(3, 1, 1);
        _files.Add(path);
        return new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, rateNumerator: 1), path, GpuDeviceHost.Instance.GraphicsDevice);
    }

    private string NewVideo(int frameCount)
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "role-film.mdecvideo", AssetType = "mdecvideo" });
        var path = WorldVideoTestFiles.Write(frameCount, 10, 1);
        _files.Add(path);
        return path;
    }

    private static Entity AddFilm(WorldVideoHarness harness)
    {
        var entity = new Entity { Name = "Film", RootComponent = new VideoSpriteComponent { VideoName = VideoName } };
        harness.World.Entities.Add(entity);
        harness.AddToWorld(entity);
        return entity;
    }

    private static VideoSpriteComponent Video(Entity entity) => (VideoSpriteComponent)entity.RootComponent!;

    private static void CoroutineUpdate(World world, ref long frame)
    {
        frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, frame));
    }

    private static void Frame(World world, ref long frame, params Entity[] entities)
    {
        CoroutineUpdate(world, ref frame);
        foreach (Entity entity in entities)
        {
            entity.Update(Step);
        }
    }
}
