using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A world whose game gives an audio service on a fake backend and one looped sound asset, for the tests of the sounds a play
/// holds (ADR-0419). The backend does no mixing: a voice exists until something stops it.
/// </summary>
internal sealed class HeldSoundFixture
{
    internal static readonly Guid SoundAssetId = Guid.Parse("77777777-7777-7777-7777-777777777777");

    /// <summary>The first voice of a fresh fake backend: slot zero, first generation.</summary>
    internal static readonly AudioVoiceHandle FirstVoice = new(0, 0);

    /// <summary>The second voice of a fresh fake backend.</summary>
    internal static readonly AudioVoiceHandle SecondVoice = new(1, 0);

    private readonly AudioSystemComponent _audioComponent;
    private readonly FakeAudioClipProvider _provider = new();
    private long _frame;

    public HeldSoundFixture()
    {
        Service = new AudioService(Backend) { ClipProvider = _provider };
        var asset = new SoundAsset
        {
            Name = "loop",
            AudioFileAssetId = _provider.Register(new FakeAudioClip("loop")),
            IsLooped = true,
        };
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SoundAssetId] = new AssetInfo(SoundAssetId) { Name = "sound", FileName = "sound.sound" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(asset));

        _audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
        SetBackingField(_audioComponent, nameof(AudioSystemComponent.Service), Service);

        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
        SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), _audioComponent);

        // World.Clear releases the physics context of the world through the game.
        var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
        typeof(PhysicsSystemComponent)
            .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
        SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
        SetBackingField(World, nameof(World.Game), game);
    }

    public FakeAudioBackend Backend { get; } = new();

    public AudioService Service { get; }

    public World World { get; } = new();

    public CutsceneDirector Director => World.CutsceneDirector;

    public static PlaySoundCutsceneActionData Sound(string name = null, string entity = null)
        => new() { SoundAssetId = SoundAssetId, Name = name, EntityName = entity };

    public static StopSoundCutsceneActionData Stop(string name, float seconds = 0f) => new() { Name = name, FadeOutSeconds = seconds };

    public static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    public static CutsceneAsset Asset(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return new CutsceneAsset { Name = "Held", RootAction = sequence };
    }

    /// <summary>Plays the actions in sequence on the director of the world and runs their first step, which lets no time pass.</summary>
    public void Play(params CutsceneActionData[] actions)
    {
        Director.Play(Asset(actions));
        Assert.Equal(CutsceneRuntimeState.Playing, State);
        Tick(0f, 1f);
    }

    /// <summary>One update of the world, as far as the cutscenes go: the coroutines, then the phases of the end of the update.</summary>
    public void Tick(float seconds = 0.25f, float timeScale = 1f)
    {
        _frame++;
        var frameTime = new FrameTime(seconds * timeScale, seconds, 0f, 0f, timeScale, _frame);
        World.RuntimeSystems.Update(frameTime);
        World.RuntimeSystems.PoseCameraShots(frameTime);
    }

    public CutsceneRuntimeState State => Director.GetDebugSnapshot().State;

    public Entity AddActor(string name)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        World.Entities.Add(entity);
        return entity;
    }

    /// <summary>Another service in the place of the one the game gives, as a change of audio device does.</summary>
    public AudioService ReplaceService()
    {
        var service = new AudioService(new FakeAudioBackend()) { ClipProvider = _provider };
        SetBackingField(_audioComponent, nameof(AudioSystemComponent.Service), service);
        return service;
    }

    /// <summary>The voice is still heard, and gone ten milliseconds later: the short fade of a stop.</summary>
    public void AssertStopsWithTheShortFade(AudioVoiceHandle voice)
    {
        Assert.True(Service.IsAlive(voice), "the voice was cut instead of faded");
        Assert.True(Service.IsFading(voice), "the voice goes on");
        Service.Update(0.005f);
        Assert.True(Service.IsAlive(voice), "the voice was cut before the end of its fade");
        Service.Update(0.006f);
        Assert.False(Service.IsAlive(voice), "the fade is longer than ten milliseconds");
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        FieldInfo field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }

    private sealed class FixedAssetLoader : IAssetLoader
    {
        private readonly SoundAsset _asset;

        public FixedAssetLoader(SoundAsset asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset;

        public bool IsFileSupported(string fileName) => true;
    }
}
