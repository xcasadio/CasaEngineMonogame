using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// PlaySound on an entity (ADR-0303): the sound is played by <c>AudioService.PlaySoundAt</c> at the world position of the root
/// component of the entity when the action starts. The audio is the fake backend, no device. The listener is at the origin and
/// looks toward -Z, and the spatial asset uses the inverse clamped model with a reference distance of one, so a voice started at
/// a distance of d plays at a gain of 1 / d: the volume the backend receives tells where the voice was started. A voice started
/// without a position (<c>PlaySound</c>), or a non spatial asset (which <c>PlaySoundAt</c> plays like <c>PlaySound</c>,
/// <c>AudioService.PlayClipCore</c>), plays at full volume.
/// </summary>
public sealed class PlaySoundAtEntityCutsceneActionTests
{
    private static readonly Guid SoundAssetId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    /// <summary>The first voice of a fresh fake backend: slot zero, first generation.</summary>
    private static readonly AudioVoiceHandle FirstVoice = new(0, 0);

    private long _frame;

    [Fact]
    public void WithAnEntity_TheVoiceStartsAtThePositionOfItsRoot()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        Assert.Equal(1, fixture.Backend.PlayCount);
        // A distance of four: a gain of a quarter, and nothing to the left or to the right.
        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void TheVoiceIsPannedByTheSideOfTheEntity()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Right", new Vector3(4f, 0f, 0f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Right" });

        Assert.Equal(0.25f, fixture.Backend.GetParameters(FirstVoice).Volume, 0.01f);
        Assert.True(fixture.Backend.GetParameters(FirstVoice).Pan > 0.5f);
    }

    [Fact]
    public void TheSoundDoesNotFollowTheEntity()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, -100f);
        for (int index = 0; index < 3; index++)
        {
            fixture.Service.Update(0.016f);
            Tick(fixture.World);
        }

        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void WithoutAnEntity_TheSoundPlaysWithoutAPosition_AsBefore()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId });

        Assert.Equal(1, fixture.Backend.PlayCount);
        AssertVoice(fixture, 1f, 0f);
    }

    [Fact]
    public void ANonSpatialAsset_PlaysAtAnEntityLikePlaySound()
    {
        var fixture = new Fixture(spatial: false);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -40f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        Assert.Equal(1, fixture.Backend.PlayCount);
        AssertVoice(fixture, 1f, 0f);
    }

    [Fact]
    public void TheVolumeOfTheActionAndItsLifetime_AreKeptWithAnEntity()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -2f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Volume = 0.5f, Lifetime = CutsceneAudioLifetime.Game });
        Assert.Equal(0.25f, fixture.Backend.GetParameters(FirstVoice).Volume, 0.01f);

        // A voice bound to the game survives the clear of the world, as it does without an entity.
        fixture.World.Clear();
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void AWorldBoundVoice_IsStoppedByTheClearOfItsWorld()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -2f));
        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);

        fixture.World.Clear();

        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ARole_IsResolvedToItsEntity()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Anything", new Vector3(0f, 0f, -2f));
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };

        fixture.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        Start(fixture.World);

        Assert.Equal(CutsceneRuntimeState.Completed, State(fixture.World));
        AssertVoice(fixture, 0.5f, 0f);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt_AndNothingPlays()
    {
        var fixture = new Fixture(spatial: true);

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Ghost" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", Vector3.Zero);
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };
        fixture.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        fixture.World.Entities.Remove(actor);

        Start(fixture.World);
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AnEntityWithoutARootComponent_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        fixture.World.Entities.Add(new Entity { Name = "Bare" });

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Bare" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Bare'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void Validate_RefusesARoleTheAssetDoesNotDeclare_AndAcceptsADeclaredOne()
    {
        var declared = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };
        var undeclared = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$other" },
        };
        var plainName = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" } };

        Assert.True(declared.Validate().IsValid);
        Assert.True(plainName.Validate().IsValid);
        Assert.Equal("PlaySound.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    private void Play(Fixture fixture, PlaySoundCutsceneActionData action)
    {
        fixture.World.CutsceneDirector.Play(new CutsceneAsset { Name = "Sound", RootAction = action });
        Start(fixture.World);
    }

    /// <summary>The first update of a play, which lets no time pass: the coroutine starts and runs its first step.</summary>
    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private void Tick(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0.25f, _frame));
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    /// <summary>The volume and the pan the backend received for the voice, which fold the distance gain and the direction.</summary>
    private static void AssertVoice(Fixture fixture, float volume, float pan)
    {
        Assert.True(fixture.Backend.IsVoiceAlive(FirstVoice));
        AudioVoiceParameters received = fixture.Backend.GetParameters(FirstVoice);
        Assert.Equal(volume, received.Volume, 0.01f);
        Assert.Equal(pan, received.Pan, 0.01f);
    }

    private static Entity AddActor(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent();
        root.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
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

    /// <summary>A world whose game gives the audio service of the fake backend and the sound asset, and a listener at the origin.</summary>
    private sealed class Fixture
    {
        private readonly object _listenerSource = new();

        public FakeAudioBackend Backend { get; } = new();

        public AudioService Service { get; }

        public World World { get; } = new();

        public Fixture(bool spatial)
        {
            var provider = new FakeAudioClipProvider();
            Service = new AudioService(Backend) { ClipProvider = provider };
            Service.SetListener(_listenerSource, AudioListenerPose.Create(NumericsVector3.Zero, new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));

            var asset = new SoundAsset
            {
                Name = "clip",
                AudioFileAssetId = provider.Register(new FakeAudioClip("clip")),
                SpatialMode = spatial ? AudioSpatialMode.Spatial3D : AudioSpatialMode.None,
                DistanceModel = AudioDistanceModel.InverseDistanceClamped,
                ReferenceDistance = 1f,
                MaxDistance = float.MaxValue,
                RolloffFactor = 1f,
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

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);

            // World.Clear releases the physics context of the world through the game.
            var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent)
                .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
            SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
            SetBackingField(World, nameof(World.Game), game);
        }
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        FieldInfo? field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
