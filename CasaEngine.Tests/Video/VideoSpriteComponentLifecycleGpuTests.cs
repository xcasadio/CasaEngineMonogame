using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Framework.Video;
using CasaEngine.Tests.Audio;
using CasaEngine.Tests.UI.Backend;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Video;

/// <summary>
/// ADR-0182, task B5 (third group): the playback of a <see cref="VideoSpriteComponent"/> follows the activity of the
/// component. <c>OnDisable</c> stops the film; <c>OnEnable</c> starts it again from its first picture when it was playing at the
/// moment of the <c>OnDisable</c> (with its hide-at-the-end rule), and leaves it stopped otherwise; the player lives from
/// <c>InitializeWithWorld</c> to <c>Detach</c>; the cutscene actions keep their documented behaviour. Over the real player.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VideoSpriteComponentLifecycleGpuTests : IDisposable
{
    private static readonly Guid VideoId = Guid.Parse("d6000000-0000-4000-8000-000000000001");
    private const string VideoName = "lifecycle-film";
    private const float Step = 0.1f;

    private readonly List<string> _files = new();

    public VideoSpriteComponentLifecycleGpuTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "lifecycle-film.mdecvideo", AssetType = "mdecvideo" });
    }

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

    private string NewVideo(int frameCount)
    {
        var path = WorldVideoTestFiles.Write(frameCount, 10, 1);
        _files.Add(path);
        return path;
    }

    private static WorldVideoHarness NewHarness(string path)
        => new(new WorldVideoTestFiles.Loader(path), GpuDeviceHost.Instance.GraphicsDevice);

    private static Entity NewFilm(string name = "Film")
        => new() { Name = name, RootComponent = new VideoSpriteComponent { VideoName = VideoName } };

    private static Entity AddFilm(WorldVideoHarness harness, string name = "Film")
    {
        var entity = NewFilm(name);
        harness.World.Entities.Add(entity);
        harness.AddToWorld(entity);
        return entity;
    }

    private static VideoSpriteComponent Video(Entity entity) => (VideoSpriteComponent)entity.RootComponent!;

    private static void Frame(World world, Entity entity, ref long frame)
    {
        frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, frame));
        entity.Update(Step);
    }

    [GpuFact]
    public void APlayingFilm_StopsWhenTheEntityIsDisabled_AndStartsAgainFromItsFirstPictureWhenItIsEnabled()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            video.Play();
            video.Update(0.35f);
            Assert.True(video.IsPlaying);
            Assert.True(video.CurrentFrameIndex > 0);
            var generation = video.PlayGeneration;

            entity.IsEnabled = false;

            Assert.False(video.IsPlaying);
            Assert.True(video.HasPlayer);

            entity.IsEnabled = true;

            Assert.True(video.IsPlaying);
            Assert.Equal(0, video.CurrentFrameIndex);
            Assert.Equal(generation, video.PlayGeneration);
        });
    }

    // A film with an audio section: 3 s of 8 kHz mono sound, longer than the queue the player keeps (about 1 s).
    private (string Path, AudioService Audio) NewVideoWithSound()
    {
        var path = WorldVideoTestFiles.Write(30, 10, 1, audio: WavBuilder.CreatePcm16(8000, 1, 3 * 8000));
        _files.Add(path);
        return (path, new AudioService(new FakeAudioBackend()));
    }

    private static MdecVideoPlayer Player(VideoSpriteComponent video) => (MdecVideoPlayer)WorldVideoHarness.Field(video, "_player");

    [GpuFact]
    public void APlayingFilmWithSound_StopsItsVoiceWhenTheEntityIsDisabled_AndStartsItAgainWhenItIsEnabled()
    {
        var (path, audio) = NewVideoWithSound();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            harness.UseAudio(audio);
            var entity = AddFilm(harness);
            var video = Video(entity);
            video.Play();
            var player = Player(video);
            Assert.True(player.IsPlayingAudio);
            Assert.Equal(1, audio.ActiveVoiceCount);

            entity.IsEnabled = false;

            Assert.False(video.IsPlaying);
            Assert.False(player.IsPlayingAudio);
            Assert.Equal(0, audio.ActiveVoiceCount);

            entity.IsEnabled = true;

            Assert.True(video.IsPlaying);
            Assert.True(player.IsPlayingAudio);
            Assert.Equal(1, audio.ActiveVoiceCount);
        });
    }

    [GpuFact]
    public void AFilmWithSoundThatWasNotPlaying_HasNoVoiceLeftAfterADisable_AndStaysSilentAfterAnEnable()
    {
        var (path, audio) = NewVideoWithSound();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            harness.UseAudio(audio);
            var entity = AddFilm(harness);
            var video = Video(entity);
            var player = Player(video);

            entity.IsEnabled = false;

            Assert.False(player.IsPlayingAudio);
            Assert.Equal(0, audio.ActiveVoiceCount);

            entity.IsEnabled = true;

            Assert.False(video.IsPlaying);
            Assert.False(player.IsPlayingAudio);
            Assert.Equal(0, audio.ActiveVoiceCount);
        });
    }

    [GpuFact]
    public void AFilmThatWasNotPlaying_StaysStopped_AfterADisableAndAnEnable()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);

            entity.IsEnabled = false;
            entity.IsEnabled = true;

            Assert.False(video.IsPlaying);
            Assert.True(video.HasPlayer);
        });
    }

    [GpuFact]
    public void AnEntityThatEntersTheWorld_NeverPlaysByItself_AndStaysHidden()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);

            Assert.False(Video(entity).IsPlaying);
            Assert.False(entity.IsVisible);
        });
    }

    [GpuFact]
    public void AFilmOfAChildEntity_FollowsItsParent_AndTheOwnFlagOfTheChildDoesNotRestartIt()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var parent = new Entity { Name = "Parent" };
            var child = NewFilm("Child");
            parent.AddChild(child);
            harness.World.Entities.Add(parent);
            harness.AddToWorld(parent);
            var video = Video(child);
            video.Play();

            parent.IsEnabled = false;
            Assert.False(video.IsPlaying);
            Assert.True(child.IsEnabled);

            child.IsEnabled = true;
            Assert.False(video.IsPlaying);

            parent.IsEnabled = true;
            Assert.True(video.IsPlaying);
            Assert.Equal(0, video.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void TheHideAtTheEndRule_SurvivesADisableAndAnEnable()
    {
        var path = NewVideo(3);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            entity.IsVisible = true;
            video.Play(hideWhenEnded: true);

            entity.IsEnabled = false;
            Assert.False(video.HidesWhenEnded);
            entity.IsEnabled = true;

            Assert.True(video.IsPlaying);
            Assert.True(video.HidesWhenEnded);
            for (var i = 0; i < 10 && video.IsPlaying; i++)
            {
                entity.Update(Step);
            }

            Assert.False(video.IsPlaying);
            Assert.False(entity.IsVisible);
        });
    }

    [GpuFact]
    public void AnExplicitStopWhileTheEntityIsDisabled_CancelsTheRestart()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            video.Play();

            entity.IsEnabled = false;
            video.Stop();
            entity.IsEnabled = true;

            Assert.False(video.IsPlaying);
        });
    }

    [GpuFact]
    public void LeavingTheWorld_StopsTheFilm_AndEnteringAgainDoesNotRestartIt()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            video.Play();

            entity.BeginLeaving();
            Assert.False(video.IsPlaying);
            video.Detach();
            Assert.False(video.HasPlayer);

            entity.AttachDetachedComponents();
            entity.InitializeWithWorld(harness.World);
            entity.CompleteEntry();

            Assert.True(video.HasPlayer);
            Assert.False(video.IsPlaying);
        });
    }

    [GpuFact]
    public void ThePlayerAndTheAssetHold_AreKeptWhileTheEntityIsDisabled_AndGivenBackAtDetach()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);

            entity.IsEnabled = false;

            Assert.True(video.HasPlayer);
            Assert.Equal(0, harness.Manager.CollectUnreferenced());

            entity.BeginLeaving();
            video.Detach();

            Assert.False(video.HasPlayer);
            Assert.Equal(1, harness.Manager.CollectUnreferenced());
        });
    }

    // ---- the cutscene actions keep their documented behaviour ----

    [GpuFact]
    public void PlayVideoSprite_EndsAndHidesTheEntity_WhenTheEntityIsDisabledWhileItWaits_AndTheEnableDoesNotBringTheFilmBack()
    {
        var path = NewVideo(30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            harness.World.CutsceneDirector.Play(new CutsceneAsset
            {
                Name = "Film",
                RootAction = new PlayVideoSpriteCutsceneActionData { EntityName = "Film" },
            });
            long frame = 0;
            Frame(harness.World, entity, ref frame);
            Frame(harness.World, entity, ref frame);
            Assert.True(video.IsPlaying);

            entity.IsEnabled = false;
            // The inactive entity is not updated; the coroutines go on, see the film stopped and clean up.
            harness.World.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, ++frame));
            harness.World.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, ++frame));

            Assert.Equal(CutsceneRuntimeState.Completed, harness.World.CutsceneDirector.GetDebugSnapshot().State);
            Assert.False(entity.IsVisible);

            entity.IsEnabled = true;

            Assert.False(video.IsPlaying);
            Assert.False(entity.IsVisible);
        });
    }

    [GpuFact]
    public void PlayVideoSprite_KeepsWaiting_WhenTheEntityIsDisabledAndEnabledAgainBeforeTheCoroutinesRun()
    {
        var path = NewVideo(5);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            harness.World.CutsceneDirector.Play(new CutsceneAsset
            {
                Name = "Film",
                RootAction = new PlayVideoSpriteCutsceneActionData { EntityName = "Film" },
            });
            long frame = 0;
            Frame(harness.World, entity, ref frame);
            Assert.True(video.IsPlaying);

            entity.IsEnabled = false;
            entity.IsEnabled = true;

            // The same play goes on: the action still owns the film and ends it at its end.
            Assert.True(video.IsPlaying);
            while (harness.World.CutsceneDirector.GetDebugSnapshot().State == CutsceneRuntimeState.Playing && frame < 40)
            {
                Frame(harness.World, entity, ref frame);
            }

            Assert.Equal(CutsceneRuntimeState.Completed, harness.World.CutsceneDirector.GetDebugSnapshot().State);
            Assert.False(video.IsPlaying);
            Assert.False(entity.IsVisible);
        });
    }

    [GpuFact]
    public void StartVideoSprite_FilmRestartsOnEnable_AndStillHidesTheEntityAtItsEnd()
    {
        var path = NewVideo(3);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = NewHarness(path);
            var entity = AddFilm(harness);
            var video = Video(entity);
            harness.World.CutsceneDirector.Play(new CutsceneAsset
            {
                Name = "Film",
                RootAction = new StartVideoSpriteCutsceneActionData { EntityName = "Film" },
            });
            long frame = 0;
            Frame(harness.World, entity, ref frame);
            Assert.True(video.IsPlaying);
            Assert.True(entity.IsVisible);

            entity.IsEnabled = false;
            Assert.False(video.IsPlaying);
            entity.IsEnabled = true;

            Assert.True(video.IsPlaying);
            Assert.True(video.HidesWhenEnded);
            for (var i = 0; i < 10 && video.IsPlaying; i++)
            {
                Frame(harness.World, entity, ref frame);
            }

            Assert.False(video.IsPlaying);
            Assert.False(entity.IsVisible);
        });
    }
}
