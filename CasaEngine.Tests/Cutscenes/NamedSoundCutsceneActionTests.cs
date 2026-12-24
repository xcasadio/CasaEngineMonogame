using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Tests.Audio;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0425: a cutscene names a sound it starts, fades it, stops it, and may bind it to its play.</summary>
public class NamedSoundCutsceneActionTests
{
    private static readonly Guid SoundAssetId = Guid.Parse("88888888-8888-8888-8888-888888888888");

    // ----- format and validation -----

    [Fact]
    public void ThePartsOfASound_SurviveARoundTrip_AndAFileWithoutThemStaysAsItWas()
    {
        var root = Assert.IsType<SequenceCutsceneActionData>(RoundTrip(Sequence(
            Sound("engine", CutsceneAudioLifetime.Cutscene), Fade("engine", 0.25f, 1.5f), StopNamed("engine", 0.5f))).RootAction);

        var sound = Assert.IsType<PlaySoundCutsceneActionData>(root.Actions[0]);
        Assert.Equal("engine", sound.Name);
        Assert.Equal(CutsceneAudioLifetime.Cutscene, sound.Lifetime);
        var fade = Assert.IsType<FadeSoundCutsceneActionData>(root.Actions[1]);
        Assert.Equal(("engine", 0.25f, 1.5f), (fade.Name, fade.TargetVolume!.Value, fade.DurationSeconds));
        var stop = Assert.IsType<StopSoundCutsceneActionData>(root.Actions[2]);
        Assert.Equal(("engine", 0.5f), (stop.Name, stop.FadeOutSeconds));

        var plain = (JObject)Save(Sound(null))["root_action"]!;
        Assert.Null(plain["name"]);
        Assert.Null(plain["lifetime"]);
    }

    [Theory]
    [InlineData("""{ "type": "PlaySound", "sound_asset_id": "88888888-8888-8888-8888-888888888888", "name": "my sound" }""", "PlaySound.name 'my sound'")]
    [InlineData("""{ "type": "PlaySound", "sound_asset_id": "88888888-8888-8888-8888-888888888888", "name": 3 }""", "PlaySound.name")]
    [InlineData("""{ "type": "PlayMusic", "sound_asset_id": "88888888-8888-8888-8888-888888888888", "lifetime": "Cutscene" }""", "PlayMusic.lifetime")]
    [InlineData("""{ "type": "FadeSound", "target_volume": 1 }""", "FadeSound.name")]
    [InlineData("""{ "type": "FadeSound", "name": "other", "target_volume": 1 }""", "FadeSound.name 'other' is not the name of a PlaySound")]
    [InlineData("""{ "type": "FadeSound", "name": "known" }""", "FadeSound.target_volume is required")]
    [InlineData("""{ "type": "FadeSound", "name": "known", "target_volume": 1.5 }""", "FadeSound.target_volume")]
    [InlineData("""{ "type": "FadeSound", "name": "known", "target_volume": 1, "duration_seconds": -1 }""", "FadeSound.duration_seconds")]
    [InlineData("""{ "type": "FadeSound", "name": "known", "target_volume": 1, "duration_seconds": "long" }""", "FadeSound.duration_seconds")]
    [InlineData("""{ "type": "StopSound" }""", "StopSound.name")]
    [InlineData("""{ "type": "StopSound", "name": "other" }""", "StopSound.name 'other' is not the name of a PlaySound")]
    [InlineData("""{ "type": "StopSound", "name": "known", "fade_out_seconds": -1 }""", "StopSound.fade_out_seconds")]
    public void AMalformedAction_IsRefusedWithItsField(string json, string expected)
    {
        var node = new JObject
        {
            ["type"] = "Parallel",
            ["actions"] = new JArray(JObject.Parse(json), new JObject
            {
                // The sound is declared after the action, and deeper: only its presence matters.
                ["type"] = "At",
                ["seconds"] = 1,
                ["actions"] = new JArray(JObject.Parse("""{ "type": "PlaySound", "sound_asset_id": "88888888-8888-8888-8888-888888888888", "name": "known" }""")),
            }),
        };
        var asset = new CutsceneAsset();
        asset.Load(new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "c", ["root_action"] = node });

        var message = Assert.Single(asset.Validate().Messages);

        Assert.Equal("root_action.actions[0]", message.Path);
        Assert.StartsWith(expected, message.Message, StringComparison.Ordinal);
    }

    // ----- fade -----

    [Fact]
    public void AFade_KeepsTheScaleOfPlaySound_AndHoldsItsDuration()
    {
        var rig = new Rig(volume: 0.5f);
        rig.Play(Sound("engine", volume: 0.5f), Fade("engine", 1f, 1f), Marker());
        rig.Tick();
        // The first tick already includes one update of the fade.
        Assert.InRange(rig.Volume, 0.25f, 0.255f);

        rig.Run(0.5f);
        Assert.InRange(rig.Volume, 0.35f, 0.41f);
        Assert.Equal(0, rig.Markers);

        rig.Run(0.6f);

        // 1 is the own volume of the asset, as "volume": 1 of PlaySound.
        Assert.Equal(0.5f, rig.Volume);
        Assert.Equal(1, rig.Markers);
    }

    [Fact]
    public void AFade_KeepsTheVariationTheAssetDrew()
    {
        var rig = new Rig(volume: 0.8f, variation: 0.5f);
        rig.Play(Sound("engine", volume: 0.5f), Fade("engine", 1f, 0f), Wait(10f));
        rig.Tick();

        Assert.Equal(0.4f, rig.Volume, 4);
    }

    [Fact]
    public void ASoundStartedAtZero_FadesInToItsOwnVolume()
    {
        var rig = new Rig(volume: 0.5f);
        rig.Play(Sound("engine", volume: 0f), Fade("engine", 1f, 0.5f), Wait(10f));
        rig.Tick();
        Assert.InRange(rig.Volume, 0f, 0.05f);

        rig.Run(0.6f);

        Assert.Equal(0.5f, rig.Volume);
    }

    [Fact]
    public void ASoundFadedToZero_KeepsPlaying_AndComesBack()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), Fade("engine", 0f, 0.2f), Wait(0.3f), Fade("engine", 1f, 0.2f), Wait(10f));
        rig.Run(0.4f);
        Assert.Equal(0f, rig.Volume);
        Assert.Equal(1, rig.Service.ActiveVoiceCount);

        rig.Run(0.6f);

        Assert.Equal(1f, rig.Volume);
        Assert.Equal(1, rig.Backend.PlayCount);
    }

    [Fact]
    public void ASecondFade_GoesOnFromTheVolumeReached()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), new ParallelCutsceneActionData
        {
            Actions = { Fade("engine", 0f, 1f), new AtCutsceneActionData { Seconds = 0.5f, Actions = { Fade("engine", 1f, 1f) } } },
        }, Wait(10f));

        float lowest = 1f;
        float previous = 1f;
        for (int index = 0; index < 120; index++)
        {
            rig.Tick();
            Assert.InRange(MathF.Abs(rig.Volume - previous), 0f, 0.04f);
            previous = rig.Volume;
            lowest = MathF.Min(lowest, previous);
        }

        Assert.InRange(lowest, 0.4f, 0.6f);
        Assert.Equal(1f, previous);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AFade_GivesTheSameVolume_AtEveryFrameRate(int rate)
    {
        var rig = new Rig { Delta = 1f / rate };
        rig.Play(Sound("engine"), Fade("engine", 0.2f, 1f), Wait(10f));

        // The service is updated after the cutscene in each tick, so the fade has advanced by all of them.
        rig.Run(0.5f);
        Assert.Equal(0.6f, rig.Volume, 3);

        rig.Run(0.6f);
        Assert.Equal(0.2f, rig.Volume, 5);
    }

    [Fact]
    public void AFadeOfASoundThatIsOver_StillHoldsItsDuration()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), Wait(0.1f), Fade("engine", 0f, 1f), Marker());
        rig.Tick();
        rig.Backend.CompleteAllVoices();
        rig.Run(0.2f);
        Assert.Equal(0, rig.Service.ActiveVoiceCount);

        rig.Run(0.7f);
        Assert.Equal(0, rig.Markers);
        rig.Run(0.4f);

        Assert.Equal(1, rig.Markers);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.Director.GetDebugSnapshot().State);
    }

    [Fact]
    public void ASoundTheServiceRefuses_ChangesNothingToTheTiming()
    {
        var rig = new Rig();
        rig.Backend.RefusesPlay = true;
        rig.Play(Sound("engine", CutsceneAudioLifetime.Cutscene), Fade("engine", 0f, 0.5f), StopNamed("engine", 0f), Marker());

        rig.Run(0.4f);
        Assert.Equal(0, rig.Markers);
        rig.Run(0.2f);
        Assert.Equal(1, rig.Markers);
    }

    [Fact]
    public void OnAClockTheGameAdvances_TheActionLastsItsSteps()
    {
        var rig = new Rig();
        var director = rig.World.RuntimeSystems.CreateCutsceneDirector(10);
        int markers = 0;
        director.EventRaised += (in CutsceneEventNotification _) => markers++;
        director.Play(Asset(Sound("engine"), Fade("engine", 0f, 0.5f), StopNamed("engine", 0f), Marker()));
        Assert.NotEqual(CutsceneRuntimeState.Invalid, director.GetDebugSnapshot().State);

        director.Step();
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        Assert.Equal(0, markers);
        director.Step();
        Assert.Equal(1, markers);
        Assert.Equal(0, rig.Service.ActiveVoiceCount);
    }

    // ----- names, stop and lifetime -----

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void AStop_EndsALoopedSound_WithoutHoldingTheCutscene(float fadeOut)
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), Wait(0.2f), StopNamed("engine", fadeOut), Marker(), Wait(10f));
        rig.Run(0.3f);
        Assert.Equal(1, rig.Markers);
        Assert.Equal(fadeOut > 0f ? 1 : 0, rig.Service.ActiveVoiceCount);

        rig.Run(fadeOut);

        Assert.Equal(0, rig.Service.ActiveVoiceCount);
    }

    [Fact]
    public void AFadeAfterAStop_DoesNotBringTheSoundBack()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), StopNamed("engine", 0.5f), Fade("engine", 1f, 0f), Wait(10f));

        rig.Run(0.6f);

        Assert.Equal(0, rig.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ANameGivenAgain_DesignatesTheNewSound_AndTheFirstOneGoesOn()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), Sound("engine"), StopNamed("engine", 0f), Wait(10f));
        rig.Tick();

        Assert.Equal(2, rig.Backend.PlayCount);
        Assert.Equal(1, rig.Service.ActiveVoiceCount);
        Assert.Equal(1f, rig.Volume);
    }

    [Theory]
    [InlineData(CutsceneAudioLifetime.Cutscene, "engine", 0)]
    [InlineData(CutsceneAudioLifetime.Cutscene, null, 0)]
    [InlineData(CutsceneAudioLifetime.World, "engine", 1)]
    [InlineData(CutsceneAudioLifetime.World, null, 1)]
    [InlineData(CutsceneAudioLifetime.Game, "engine", 1)]
    public void TheEndOfThePlay_StopsOnlyTheSoundsBoundToIt(CutsceneAudioLifetime lifetime, string? name, int left)
    {
        // Stopped by the player.
        var rig = new Rig();
        rig.Play(Sound(name, lifetime), Wait(10f));
        rig.Tick();
        Assert.Equal(1, rig.Service.ActiveVoiceCount);
        rig.Director.Stop();
        Assert.Equal(left, rig.Service.ActiveVoiceCount);

        // Replaced by another play.
        rig = new Rig();
        rig.Play(Sound(name, lifetime), Wait(10f));
        rig.Tick();
        rig.Play(Wait(10f));
        Assert.Equal(left, rig.Service.ActiveVoiceCount);

        // Completed.
        rig = new Rig();
        rig.Play(Sound(name, lifetime), Wait(0.1f));
        rig.Run(0.3f);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.Director.GetDebugSnapshot().State);
        Assert.Equal(left, rig.Service.ActiveVoiceCount);

        // Failed.
        rig = new Rig();
        rig.Play(Sound(name, lifetime), new HideSpriteCutsceneActionData { EntityName = "nobody" });
        rig.Run(0.1f);
        Assert.Equal(CutsceneRuntimeState.Failed, rig.Director.GetDebugSnapshot().State);
        Assert.Equal(left, rig.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ASoundWhoseNameWasTaken_StillEndsWithThePlayItIsBoundTo()
    {
        var rig = new Rig();
        rig.Play(Sound("engine", CutsceneAudioLifetime.Cutscene), Sound("engine", CutsceneAudioLifetime.World), Wait(10f));
        rig.Tick();
        Assert.Equal(2, rig.Service.ActiveVoiceCount);

        rig.Director.Stop();

        Assert.Equal(1, rig.Service.ActiveVoiceCount);
    }

    [Fact]
    public void AName_IsUnknownToTheNextPlay()
    {
        var rig = new Rig();
        rig.Play(Sound("engine"), Wait(10f));
        rig.Tick();

        // The second play declares the name, but stops it before it starts its own sound.
        rig.Play(StopNamed("engine", 0f), Wait(0.1f), Sound("engine"), Wait(10f));
        rig.Tick();
        Assert.Equal(1, rig.Service.ActiveVoiceCount);

        rig.Run(0.3f);
        Assert.Equal(2, rig.Service.ActiveVoiceCount);
    }

    // ----- editor -----

    [Fact]
    public void TheEditor_DescribesTheSounds_AndShowsTheBarsOfTheirFades()
    {
        Assert.EndsWith("vol 1  as engine  (cutscene)", CutsceneActionSummary.Describe(Sound("engine", CutsceneAudioLifetime.Cutscene)), StringComparison.Ordinal);
        Assert.Equal("FadeSound  engine → 0.5 over 2 s", CutsceneActionSummary.Describe(Fade("engine", 0.5f, 2f)));
        Assert.Equal("StopSound  engine  fade out 1 s", CutsceneActionSummary.Describe(StopNamed("engine", 1f)));

        var fade = Fade("engine", 0.5f, 2f);
        var stop = StopNamed("engine", 1f);
        var marker = Marker();
        var layout = CutsceneTimelineProjection.Build(Sequence(Sound("engine"), fade, stop, marker));
        var items = layout.Items;
        var fadeItem = Assert.Single(items, item => ReferenceEquals(item.Action, fade));
        var stopItem = Assert.Single(items, item => ReferenceEquals(item.Action, stop));
        Assert.Equal((0d, 2d), (fadeItem.StartSeconds, fadeItem.DurationSeconds));
        Assert.Equal((2d, 1d), (stopItem.StartSeconds, stopItem.DurationSeconds));

        // The fade holds the sequence, the stop does not.
        Assert.Equal(2d, Assert.Single(items, item => ReferenceEquals(item.Action, marker)).StartSeconds);
    }

    // ----- helpers -----

    private static PlaySoundCutsceneActionData Sound(string? name, CutsceneAudioLifetime lifetime = CutsceneAudioLifetime.World, float volume = 1f)
        => new() { SoundAssetId = SoundAssetId, Name = name, Lifetime = lifetime, Volume = volume };

    private static FadeSoundCutsceneActionData Fade(string name, float target, float seconds) => new() { Name = name, TargetVolume = target, DurationSeconds = seconds };

    private static StopSoundCutsceneActionData StopNamed(string name, float seconds) => new() { Name = name, FadeOutSeconds = seconds };

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static EventCutsceneActionData Marker() => new() { Name = "marker" };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneAsset Asset(params CutsceneActionData[] actions) => new() { Name = "Sounds", RootAction = Sequence(actions) };

    private static JObject Save(CutsceneActionData root)
    {
        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = root }, document);
        return document;
    }

    private static CutsceneAsset RoundTrip(CutsceneActionData root)
    {
        var asset = new CutsceneAsset();
        asset.Load(Save(root));
        Assert.Empty(asset.Validate().Messages);
        return asset;
    }

    /// <summary>A world whose game gives a looped sound asset and the audio service of the fake backend, updated after the world as in the game.</summary>
    private sealed class Rig
    {
        public Rig(float volume = 1f, float variation = 1f)
        {
            var provider = new FakeAudioClipProvider();
            Service = new AudioService(Backend) { ClipProvider = provider };
            var asset = new SoundAsset
            {
                Name = "clip",
                AudioFileAssetId = provider.Register(new FakeAudioClip("clip")),
                Volume = volume,
                IsLooped = true,
                VariationVolumeMin = variation,
                VariationVolumeMax = variation,
            };
            var infos = new Dictionary<Guid, AssetInfo> { [SoundAssetId] = new AssetInfo(SoundAssetId) { Name = "sound", FileName = "sound.sound" } };
            var manager = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)) };
            manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(asset));

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);
            // World.Clear and the runtime systems reach the physics through the game.
            var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent)
                .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
            SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
            SetBackingField(World, nameof(World.Game), game);
            Director.EventRaised += (in CutsceneEventNotification _) => Markers++;
        }

        public FakeAudioBackend Backend { get; } = new();

        public AudioService Service { get; }

        public World World { get; } = new();

        public CutsceneDirector Director => World.RuntimeSystems.CutsceneDirector;

        public float Delta { get; init; } = 1f / 60f;

        public int Markers { get; private set; }

        /// <summary>The volume of the oldest voice still playing.</summary>
        public float Volume => Backend.GetParameters(FirstAliveVoice()).Volume;

        public void Play(params CutsceneActionData[] actions) => Director.Play(Asset(actions));

        public void Tick()
        {
            World.RuntimeSystems.Update(FrameTime.FromElapsedTime(Delta, ++_frame));
            Service.Update(Delta);
        }

        public void Run(float seconds)
        {
            int ticks = (int)MathF.Round(seconds / Delta);
            for (int index = 0; index < ticks; index++)
            {
                Tick();
            }
        }

        private long _frame;

        // The backend reuses its slots with a new generation each time.
        private AudioVoiceHandle FirstAliveVoice()
        {
            for (int index = 0; index < 8; index++)
            {
                for (int generation = 0; generation < 8; generation++)
                {
                    var voice = new AudioVoiceHandle(index, generation);
                    if (Backend.IsVoiceAlive(voice))
                    {
                        return voice;
                    }
                }
            }

            throw new InvalidOperationException("No voice is alive.");
        }
    }

    private sealed class FixedAssetLoader(SoundAsset asset) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => asset;

        public bool IsFileSupported(string fileName) => true;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
