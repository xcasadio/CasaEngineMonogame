#nullable enable
using CasaEngine.Engine.Input;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.Backend.MonoGame;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.Video;
using CasaEngine.Tests.Audio;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using MGUI.Core.UI;
using MGUI.Shared.Assets;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The hosts of a video that play and stop its sound (video sound T2.2): the UI asset provider that gives its audio service and
/// the Music bus to the players it creates, the data-driven screen that stops the sound of a video it skips or releases, and the
/// world component that starts the sound with the film, pauses it with a zero time and stops it with <c>Stop</c>. The audio is a
/// <see cref="FakeAudioBackend"/>; the players run on the real device. The asset catalogue is global state: these tests share
/// the single-threaded GPU collection.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VideoHostSoundGpuTests : IDisposable
{
    private const int SoundRate = 22050;
    private static readonly Guid VideoId = Guid.Parse("d3000000-0000-4000-8000-000000000001");
    private const string VideoName = "host-sound-film";

    private readonly List<string> _files = new();
    private readonly string _root = Directory.CreateTempSubdirectory("video-host-sound-").FullName;

    public VideoHostSoundGpuTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "host-sound-film.mdecvideo", AssetType = "mdecvideo" });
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
                // A test that keeps its player open leaves the temporary file to the system.
            }
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>A video of images at <paramref name="rate"/> per second, with one second of sound unless
    /// <paramref name="withSound"/> is false.</summary>
    private string NewVideo(bool withSound = true, int frameCount = 3, uint rate = 10)
    {
        var audio = withSound ? WavBuilder.CreatePcm16(SoundRate, 1, SoundRate) : null;
        var path = WorldVideoTestFiles.Write(frameCount, rate, 1, audio: audio);
        _files.Add(path);
        return path;
    }

    private static AudioService NewService(out FakeAudioBackend backend)
    {
        backend = new FakeAudioBackend(8);
        return new AudioService(backend);
    }

    /// <summary>The handles of the voices the backend holds, whatever their state.</summary>
    private static List<AudioVoiceHandle> LiveVoices(FakeAudioBackend backend)
    {
        var voices = new List<AudioVoiceHandle>();
        for (var slot = 0; slot < 16; slot++)
        {
            for (var generation = 0; generation < 16; generation++)
            {
                var handle = new AudioVoiceHandle(slot, generation);
                if (backend.IsVoiceAlive(handle))
                {
                    voices.Add(handle);
                }
            }
        }

        return voices;
    }

    private static int CountVoices(FakeAudioBackend backend, AudioVoiceState state)
        => LiveVoices(backend).Count(voice => backend.GetState(voice) == state);

    // ---- CasaUIAssetProvider ----

    private static CasaUIAssetProvider NewProvider(AssetContentManager manager, Func<AudioService>? resolver)
        => new(new ContentManager(NullServiceProvider.Instance),
            new FontManager(new ContentManager(NullServiceProvider.Instance), "Arial"), manager, resolver);

    private static AssetContentManager NewManager(string path)
    {
        var manager = new AssetContentManager();
        manager.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
        manager.RegisterAssetLoader(typeof(MdecVideoAsset), new WorldVideoTestFiles.Loader(path));
        return manager;
    }

    private sealed class NullServiceProvider : IServiceProvider
    {
        public static readonly NullServiceProvider Instance = new();
        public object? GetService(Type serviceType) => null;
    }

    [GpuFact]
    public void TryCreateVideo_GivesThePlayerTheServiceTheMusicBusAndItselfAsOwner()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var provider = NewProvider(NewManager(path), () => service);

            Assert.True(provider.TryCreateVideo(VideoName, out var video));

            var player = Assert.IsType<MdecVideoPlayer>(video);
            Assert.True(player.HasSound);
            var voice = Assert.Single(LiveVoices(backend));
            Assert.Equal(AudioBusNames.Music, service.GetVoiceBus(voice));

            // The first advance of positive time starts it, as for a player built by hand.
            player.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));

            // The provider owns the voice.
            service.StopVoicesOwnedBy(provider);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
        });
    }

    [GpuFact]
    public void TryCreateVideo_ResolvesTheServiceAtEachCreation_NotWhenTheProviderIsBuilt()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AudioService service = null!;
            var calls = 0;
            using var provider = NewProvider(NewManager(path), () =>
            {
                calls++;
                return service;
            });
            Assert.Equal(0, calls);

            // No service yet: silent, and no error.
            Assert.True(provider.TryCreateVideo(VideoName, out var early));
            Assert.Equal(1, calls);
            Assert.False(((MdecVideoPlayer)early).HasSound);

            // The service exists later: the next video has its sound.
            service = NewService(out var backend);
            Assert.True(provider.TryCreateVideo(VideoName, out var late));
            Assert.Equal(2, calls);
            Assert.True(((MdecVideoPlayer)late).HasSound);
            Assert.Single(LiveVoices(backend));
        });
    }

    [GpuFact]
    public void TryCreateVideo_WithoutAResolver_IsSilent_WithoutError()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var provider = NewProvider(NewManager(path), null);

            Assert.True(provider.TryCreateVideo(VideoName, out var video));

            var player = Assert.IsType<MdecVideoPlayer>(video);
            Assert.False(player.HasSound);
            player.Advance(TimeSpan.FromSeconds(0.1));
            Assert.Equal(1, player.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void TryCreateVideo_OfAContainerWithoutSound_PlaysNothing_WithAService()
    {
        var path = NewVideo(withSound: false);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var provider = NewProvider(NewManager(path), () => service);

            Assert.True(provider.TryCreateVideo(VideoName, out var video));

            Assert.False(((MdecVideoPlayer)video).HasSound);
            Assert.Empty(LiveVoices(backend));
        });
    }

    [GpuFact]
    public void TheBackendOptions_GiveTheResolverToTheDefaultProvider()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var manager = NewManager(path);
            var host = new UiTestHost(GpuDeviceHost.Instance.Game);
            var runtime = CasaMonoGameBackendBootstrap.Create(host, options: new CasaMonoGameBackendOptions
            {
                AssetContentManager = manager,
                AudioServiceResolver = () => service,
            }).Runtime;
            var provider = Assert.IsType<CasaUIAssetProvider>(runtime.AssetProvider);

            Assert.True(provider.TryCreateVideo(VideoName, out var video));

            Assert.True(((MdecVideoPlayer)video).HasSound);
            Assert.Single(LiveVoices(backend));
            video.Dispose();
            Assert.Empty(LiveVoices(backend));
        });
    }

    private sealed class UiTestHost : IRenderHost, IRawInputSource
    {
        private readonly HeadlessGame _game;

        public UiTestHost(HeadlessGame game) => _game = game;

        public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;
        public Rectangle GetBounds() => new(0, 0, 64, 64);
        public object GetService(Type serviceType) => _game.Services.GetService(serviceType)!;
        public MouseState GetMouseState() => default;
        public KeyboardState GetKeyboardState() => default;

        public event EventHandler<TimeSpan>? PreviewUpdate { add { } remove { } }
        public event EventHandler<EventArgs>? EndUpdate { add { } remove { } }
    }

    // ---- DataDrivenScreen ----

    private const string Header = """xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200" """;

    /// <summary>Gives the desktop the real provider's videos, and the harness's own images.</summary>
    private sealed class ScreenProvider(IUIAssetProvider inner, CasaUIAssetProvider videos) : IUIAssetProvider, IUIVideoCreationScope
    {
        public void BeginVideoCreationScope(List<IUIVideo> created) => ((IUIVideoCreationScope)videos).BeginVideoCreationScope(created);

        public void EndVideoCreationScope() => ((IUIVideoCreationScope)videos).EndVideoCreationScope();

        public IUIImageResource LoadImage(string assetName) => inner.LoadImage(assetName);

        public bool TryLoadImage(string assetName, out IUIImageResource image) => inner.TryLoadImage(assetName, out image);

        public bool TryCreateVideo(string name, out IUIVideo video) => videos.TryCreateVideo(name, out video);
    }

    private DataDrivenScreen BuildScreen(AudioService service, string videoMarkup, out CasaUIAssetProvider provider)
    {
        provider = NewProvider(NewManager(NewVideo()), () => service);
        var inner = HeadlessUiTestHarness.NewDesktop().Runtime.AssetProvider;
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768, new ScreenProvider(inner, provider));

        var envelope = Path.Combine(_root, "video.uiscreen");
        File.WriteAllText(Path.Combine(_root, "video.xaml"),
            $"""
             <Window {Header}>
               <StackPanel Orientation="Vertical" Spacing="8" Padding="16">
                 <Button Name="btnPlay" CommandName="Play" Content="Play" />
                 {videoMarkup}
               </StackPanel>
             </Window>
             """);
        var asset = new UIScreenAsset { SourceXamlFile = "video.xaml", DefaultFocus = "btnPlay" };
        asset.UICommands.Add(Command("Play", "quit"));
        var context = new UIScreenActionContext
        {
            ScreenExists = _ => false,
            WorldExists = _ => false,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = _ => true,
            OpenScreen = _ => { },
            CloseScreen = _ => { },
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => { },
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
        };

        var screen = new DataDrivenScreen(asset, envelope, context);
        desktop.Windows.Add(screen.BuildWindow(desktop));
        return screen;
    }

    private static UIScreenCommandData Command(string name, string actionType)
    {
        var holder = new UIScreenAsset();
        holder.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "holder",
            ["ui_commands"] = new JArray(new JObject
            {
                ["name"] = name,
                ["actions"] = new JArray(new JObject { ["type"] = actionType }),
            }),
        });

        return Assert.Single(holder.UICommands);
    }

    private static MdecVideoPlayer PlayerOf(DataDrivenScreen screen)
    {
        var window = Assert.Single(screen.GetWindows());
        Assert.True(window.TryGetElementByName("vid", out MGVideo video));
        return Assert.IsType<MdecVideoPlayer>(video.Video);
    }

    [GpuFact]
    public void ASkippedVideo_HasItsSoundStopped_BeforeTheScreenIsReleased()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var screen = BuildScreen(service, """<Video Name="vid" SourceName="host-sound-film" IsSkippable="True" />""", out var provider);
            using var _ = provider;
            var player = PlayerOf(screen);
            Assert.True(player.HasSound);
            player.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));

            Assert.True(screen.SkipVideos());

            // The screen is not released yet: the sound is already gone.
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(0, service.Music.ActiveTrackCount);
            Assert.Equal(1, screen.VideoCount);

            screen.Dispose();
        });
    }

    [GpuFact]
    public void AVideoThatIsNotSkippable_KeepsItsSound_WhenTheScreenSkips()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var screen = BuildScreen(service, """<Video Name="vid" SourceName="host-sound-film" />""", out var provider);
            using var _ = provider;
            PlayerOf(screen).Advance(TimeSpan.FromMilliseconds(1));

            Assert.False(screen.SkipVideos());

            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));
            screen.Dispose();
        });
    }

    [GpuFact]
    public void DisposingTheScreen_StopsTheSoundOfItsVideos()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var screen = BuildScreen(service, """<Video Name="vid" SourceName="host-sound-film" />""", out var provider);
            using var _ = provider;
            PlayerOf(screen).Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));

            screen.Dispose();

            Assert.Empty(LiveVoices(backend));
            Assert.Equal(0, service.Music.ActiveTrackCount);
        });
    }

    // ---- VideoSpriteComponent ----

    private (WorldVideoHarness Harness, Entity Entity, VideoSpriteComponent Component, AudioService Service, FakeAudioBackend Backend)
        NewWorldFilm(string? soundBus = null, int frameCount = 3, uint rate = 10)
    {
        var path = NewVideo(true, frameCount, rate);
        var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), GpuDeviceHost.Instance.GraphicsDevice);
        var service = NewService(out var backend);
        harness.UseAudio(service);
        var component = new VideoSpriteComponent { VideoName = VideoName };
        if (soundBus != null)
        {
            component.SoundBus = soundBus;
        }

        var entity = new Entity { Name = "Film", RootComponent = component };
        harness.AddToWorld(entity);
        return (harness, entity, component, service, backend);
    }

    [GpuFact]
    public void AFilmInitializedButNotPlayed_HasStartedNoVoice_ThenPlayAndUpdateStartItAndStopStopsIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, service, backend) = NewWorldFilm();

            // The player is made with the world, silent until the film is told to play.
            Assert.True(component.HasPlayer);
            component.Update(0.1f);
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));

            component.Play();
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(1, service.Music.ActiveTrackCount);

            component.Update(0.1f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));

            component.Stop();
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(0, service.Music.ActiveTrackCount);

            // The picture stays, and a later Play starts the sound again from the start.
            component.Play();
            component.Update(0.1f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));
        });
    }

    [GpuFact]
    public void AZeroTime_PausesTheSound_AndTheFirstPositiveTimeResumesIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, _, backend) = NewWorldFilm();
            component.Play();
            component.Update(0.01f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));

            component.Update(0f);
            component.Update(0f);

            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Paused));
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));

            component.Update(0.01f);

            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Paused));
        });
    }

    [GpuFact]
    public void AZeroTimeBeforeTheFirstPositiveTime_KeepsTheSoundUnstarted_UntilThatTime()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, _, backend) = NewWorldFilm();
            component.Play();

            component.Update(0f);
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Paused));

            component.Update(0.01f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));
        });
    }

    [GpuFact]
    public void APlayAfterAPausedTime_StartsAnUnpausedSound()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, _, backend) = NewWorldFilm();
            component.Play();
            component.Update(0.01f);
            component.Update(0f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Paused));

            component.Play();
            component.Update(0.01f);

            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));
            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Paused));
        });
    }

    [GpuFact]
    public void TheSoundBusAndTheWorldOwner_AreTheOnesOfTheComponent()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (harness, _, component, service, backend) = NewWorldFilm(AudioBusNames.Ui);
            var voice = Assert.Single(LiveVoices(backend));
            Assert.Equal(AudioBusNames.Ui, service.GetVoiceBus(voice));

            component.Play();
            component.Update(0.01f);
            voice = Assert.Single(LiveVoices(backend), handle => backend.GetState(handle) == AudioVoiceState.Playing);
            Assert.Equal(AudioBusNames.Ui, service.GetVoiceBus(voice));

            // What World.Clear does: the sound leaves with the world.
            service.StopVoicesOwnedBy(harness.World);

            Assert.Equal(0, CountVoices(backend, AudioVoiceState.Playing));
        });
    }

    [GpuFact]
    public void TheDefaultSoundBus_IsMusic()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, _, service, backend) = NewWorldFilm();

            Assert.Equal(AudioBusNames.Music, service.GetVoiceBus(Assert.Single(LiveVoices(backend))));
        });
    }

    [GpuFact]
    public void DetachAndDispose_StopTheSound()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, service, backend) = NewWorldFilm();
            component.Play();
            component.Update(0.01f);
            Assert.Equal(1, CountVoices(backend, AudioVoiceState.Playing));

            component.Dispose();

            Assert.Empty(LiveVoices(backend));
            Assert.Equal(0, service.Music.ActiveTrackCount);
        });
    }

    [GpuFact]
    public void AFilmWithoutAudioService_PlaysSilentAndAsBefore()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), GpuDeviceHost.Instance.GraphicsDevice);
            var entity = new Entity { Name = "Film", RootComponent = new VideoSpriteComponent { VideoName = VideoName } };
            harness.AddToWorld(entity);
            var component = (VideoSpriteComponent)entity.RootComponent!;

            component.Play();
            component.Update(0f);
            component.Update(0.1f);
            component.Stop();

            Assert.Equal(1, component.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void Update_AllocatesNothing_WhilePlayingWithSound_ZeroTimesIncluded()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var (_, _, component, _, backend) = NewWorldFilm(frameCount: 40, rate: 30);

            // The picture follows the time given, so the loop decodes new pictures.
            backend.ReportsPlayedFrames = false;
            component.Play();
            const float step = 1f / 30f;
            component.Update(step);
            component.Update(0f);
            component.Update(step);

            var before = AllocationWindow.Start();
            for (var i = 0; i < 20; i++)
            {
                component.Update(i % 5 == 0 ? 0f : step);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
        });
    }
}
