using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// A skinned mesh component plays the sound of the animation events it crosses (ADR-0444). The audio is the fake backend.
/// The listener is at the origin and looks toward -Z, and a spatial sound uses the inverse clamped model with a reference
/// distance of one, so a voice started at a distance d plays at a gain of 1 / d: the volume the backend receives tells
/// where the voice was started. The mesh is a CPU-only rig: "Root", and "Hand" under it, which "Reach" moves from the root
/// to (4, 0, 0) in one second.
/// </summary>
public sealed class AnimationEventSoundPlaybackTests
{
    private const string ClipName = "Reach";
    private const string HandBone = "Hand";
    private static readonly Vector3 ActorPosition = new(0f, 0f, -4f);

    [Fact]
    public void ACrossedEvent_PlaysItsSoundOnce_WithoutAnySubscriber()
    {
        var fixture = new Fixture();
        var sound = fixture.CreateSound();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", sound));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.25f);
        Assert.Equal(0, fixture.Backend.PlayCount);

        mesh.Update(0.5f);
        mesh.Update(0.5f);

        Assert.Equal(1, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AnEventAtTimeZero_PlaysItsSoundAtTheFirstUpdate_Once()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0f, "Footstep", fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, false));
        Assert.Equal(0, fixture.Backend.PlayCount);

        mesh.Update(0.25f);
        mesh.Update(0.25f);

        Assert.Equal(1, fixture.Backend.PlayCount);
    }

    [Fact]
    public void TheGameIsStillSignalled_WithTheSound_AndTheSoundPlaysOnce()
    {
        var fixture = new Fixture();
        var sound = fixture.CreateSound();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", sound));
        var received = new List<AnimationEventKeyframe>();
        mesh.AnimationEventTriggered += received.Add;
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        var keyframe = Assert.Single(received);
        Assert.Equal("Footstep", keyframe.EventName);
        Assert.Same(sound, keyframe.Sound);
        Assert.Equal(1, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ASoundOnABone_StartsWhereTheCrossingUpdatePutTheBone()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Touch", fixture.CreateSound(boneName: HandBone)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.25f);
        mesh.Update(0.35f);

        // At 0.6 s the hand is at (2.4, 0, 0) from the actor at (0, 0, -4); at 0.25 s, the previous update, it was at 1.
        AssertVolume(fixture, FirstVoice, 1f / MathF.Sqrt((2.4f * 2.4f) + 16f));
    }

    [Fact]
    public void ASoundWithoutBone_StartsAtTheRootOfTheEntity()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Shout", fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        AssertVolume(fixture, FirstVoice, 0.25f);
    }

    [Fact]
    public void ANonSpatialSound_PlaysWithoutPosition_AtItsVolumeTimesTheEventVolume()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Shout", fixture.CreateSound(boneName: HandBone, volume: 0.5f, spatial: false)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        AssertVolume(fixture, FirstVoice, 0.5f);
    }

    [Fact]
    public void AFollowedSound_MovesWithTheBone()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.25f, "Touch", fixture.CreateSound(boneName: HandBone, follow: true)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.3f);
        mesh.Update(0.7f);
        fixture.Service.Update(0.016f);

        // At 1 s the hand is at (4, 0, -4).
        AssertVolume(fixture, FirstVoice, 1f / MathF.Sqrt(32f));
    }

    [Fact]
    public void AFollowedSound_StaysWhereItIs_OnceItsEntityLeftTheWorld_AndKeepsPlaying()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.25f, "Touch", fixture.CreateSound(boneName: HandBone, follow: true)));
        Assert.True(mesh.PlayAnimation(ClipName, false));
        mesh.Update(0.5f);
        fixture.Service.Update(0.016f);
        var volumeAtRemoval = fixture.Backend.GetParameters(FirstVoice).Volume;

        mesh.Owner!.Destroy();
        mesh.Update(0.5f);
        fixture.Service.Update(0.016f);

        Assert.True(fixture.Backend.IsVoiceAlive(FirstVoice));
        Assert.Equal(volumeAtRemoval, fixture.Backend.GetParameters(FirstVoice).Volume, 0.0001f);
    }

    [Fact]
    public void ASoundOfAGroup_StopsThePreviousVoiceOfThatGroupOnTheSameComponent_WhateverTheCase()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(
            Event(0.25f, "Left", fixture.CreateSound(group: "Feet")),
            Event(0.75f, "Right", fixture.CreateSound(group: "feet")));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.3f);
        var firstVoice = FirstVoice;
        Assert.True(fixture.Backend.IsVoiceAlive(firstVoice));

        mesh.Update(0.5f);

        Assert.Equal(2, fixture.Backend.PlayCount);
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void TheVoicesOfAGroup_OnTwoComponents_PlayTogether()
    {
        var fixture = new Fixture();
        var sound = fixture.CreateSound(group: "voice");
        var first = fixture.AddActor(Event(0.25f, "Shout", sound));
        var second = fixture.AddActor(Event(0.25f, "Shout", sound));
        Assert.True(first.PlayAnimation(ClipName, false));
        Assert.True(second.PlayAnimation(ClipName, false));

        first.Update(0.3f);
        second.Update(0.3f);

        Assert.Equal(2, fixture.Backend.PlayCount);
        Assert.Equal(2, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void AStepOverSeveralTurns_SignalsEveryTurn_AndPlaysTheSoundOnce()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound()));
        var signalCount = 0;
        mesh.AnimationEventTriggered += _ => signalCount++;
        Assert.True(mesh.PlayAnimation(ClipName, true));

        mesh.Update(3.5f);

        Assert.Equal(4, signalCount);
        Assert.Equal(1, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AClipPlayedOnALayer_PlaysItsSound()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.4f, "Hit", fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, true));
        mesh.Update(0.5f);
        var playedBefore = fixture.Backend.PlayCount;
        mesh.SetAnimationLayer(0, mesh.AnimationClips.Single(), loop: false);

        mesh.Update(0.45f);

        Assert.Equal(playedBefore + 1, fixture.Backend.PlayCount);
    }

    [Fact]
    public void InOneUpdate_OnlyTheLastCrossedSoundOfAGroupStarts()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(
            Event(0.25f, "Left", fixture.CreateSound(group: "feet", volume: 0.3f, spatial: false)),
            Event(0.75f, "Right", fixture.CreateSound(group: "feet", volume: 0.6f, spatial: false)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(1f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        AssertVolume(fixture, FirstVoice, 0.6f);
    }

    [Fact]
    public void AWorldWithoutAudio_PlaysNothing_AndStillSignals()
    {
        var world = new World();
        var mesh = AddActor(world, Event(0.5f, "Footstep", new AnimationEventSound(Guid.NewGuid()) { SoundAsset = new SoundAsset() }));
        var signalCount = 0;
        mesh.AnimationEventTriggered += _ => signalCount++;
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, signalCount);
    }

    [Fact]
    public void AWorldWhoseCutsceneDirectorHasAHost_PlaysOnTheAudioOfTheHost()
    {
        var fixture = new Fixture();
        var (hostBackend, hostService) = fixture.CreateService();
        fixture.World.CutsceneDirector.EffectHost = new Host { Audio = hostService };
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, hostBackend.PlayCount);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AHostThatGivesNoAudio_PlaysNothing_AndStillSignals()
    {
        var fixture = new Fixture();
        fixture.World.CutsceneDirector.EffectHost = new Host();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound()));
        var signalCount = 0;
        mesh.AnimationEventTriggered += _ => signalCount++;
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, signalCount);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void WhenTheAudioServiceChanges_TheVoicesStartedOnThePreviousOne_AreNeitherStoppedNorFollowed()
    {
        var fixture = new Fixture();
        var (hostBackend, hostService) = fixture.CreateService();
        var host = new Host();
        fixture.World.CutsceneDirector.EffectHost = host;
        var mesh = fixture.AddActor(
            Event(0.25f, "Left", fixture.CreateSound(boneName: HandBone, group: "feet", follow: true)),
            Event(0.75f, "Right", fixture.CreateSound(group: "feet")));
        Assert.True(mesh.PlayAnimation(ClipName, false));
        host.Audio = hostService;
        mesh.Update(0.5f);
        hostService.Update(0.016f);
        var volumeBefore = hostBackend.GetParameters(FirstVoice).Volume;

        // The host gives another service, whose first voice has the same handle as the one of the previous service.
        host.Audio = fixture.Service;
        mesh.Update(0.5f);
        hostService.Update(0.016f);
        fixture.Service.Update(0.016f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.True(hostBackend.IsVoiceAlive(FirstVoice));
        Assert.Equal(volumeBefore, hostBackend.GetParameters(FirstVoice).Volume, 0.0001f);
        // The new voice stays at the root, at a distance of four: it is not taken for the followed voice of the hand.
        AssertVolume(fixture, FirstVoice, 0.25f);
    }

    [Fact]
    public void AnEditorPreviewWorld_PlaysNothing_AndStillSignals()
    {
        var fixture = new Fixture(GameplayExecutionPolicies.EditorPreview);
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound()));
        var signalCount = 0;
        mesh.AnimationEventTriggered += _ => signalCount++;
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, signalCount);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ASoundThatWasNotLoaded_PlaysNothing_AndStillSignals()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", new AnimationEventSound(Guid.NewGuid())));
        var signalCount = 0;
        mesh.AnimationEventTriggered += _ => signalCount++;
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.Update(0.6f);

        Assert.Equal(1, signalCount);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ADisabledEntity_PlaysNothing()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound()));
        Assert.True(mesh.PlayAnimation(ClipName, false));
        mesh.Owner!.IsEnabled = false;

        mesh.AdvanceAnimation(0.6f);

        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void DriveAnimation_PlaysTheSoundAtTheStepThatCrossesTheEvent()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(Event(0.5f, "Footstep", fixture.CreateSound(boneName: HandBone)));
        Assert.True(mesh.PlayAnimation(ClipName, false));

        mesh.DriveAnimation(0.25f, 0.25f);
        Assert.Equal(0, fixture.Backend.PlayCount);

        mesh.DriveAnimation(0.75f, 0.5f);

        Assert.Equal(1, fixture.Backend.PlayCount);
        // At 0.75 s the hand is at (3, 0, -4): a distance of five.
        AssertVolume(fixture, FirstVoice, 0.2f);
    }

    [Fact]
    public void PlayingEventSounds_AllocatesNothing_OnceWarm()
    {
        var fixture = new Fixture();
        var mesh = fixture.AddActor(
            Event(0.25f, "Left", fixture.CreateSound(boneName: HandBone, group: "feet", follow: true)),
            Event(0.75f, "Right", fixture.CreateSound(group: "feet")));
        Assert.True(mesh.PlayAnimation(ClipName, true));
        for (var index = 0; index < 20; index++)
        {
            mesh.Update(0.1f);
        }

        var before = AllocationWindow.Start();
        for (var index = 0; index < 40; index++)
        {
            mesh.Update(0.1f);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(fixture.Backend.PlayCount > 2);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void TheEditorSerializerOfA2dAnimation_KeepsTheSoundOfAnEvent()
    {
        var animation = new Animation2dData { Name = "Run" };
        var animationEvent = new AnimationEventAsset(0.25f, "Footstep")
        {
            Sound = new AnimationEventSoundAsset(Guid.NewGuid(), 0.5f, Group: "feet"),
        };
        animation.Events.Add(animationEvent);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(animation, out var document));
        var loaded = new Animation2dData();
        loaded.Load(document);

        Assert.Equal(animationEvent, Assert.Single(loaded.Events));
    }

    /// <summary>The first voice of a fresh fake backend: slot zero, first generation.</summary>
    private static AudioVoiceHandle FirstVoice => new(0, 0);

    private static AnimationEventKeyframe Event(float timeSeconds, string name, AnimationEventSound sound)
        => new(timeSeconds, name) { Sound = sound };

    private static void AssertVolume(Fixture fixture, AudioVoiceHandle voice, float volume)
    {
        Assert.True(fixture.Backend.IsVoiceAlive(voice));
        Assert.Equal(volume, fixture.Backend.GetParameters(voice).Volume, 0.01f);
    }

    private static SkinnedMeshComponent AddActor(World world, params AnimationEventKeyframe[] events)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(events) };
        mesh.LocalPosition = ActorPosition;
        var entity = new Entity { Name = "Actor", RootComponent = mesh };
        world.Entities.Add(entity);
        // The entity is in the world without the full world entry, which needs a renderer.
        typeof(Entity).GetProperty(nameof(Entity.World))!.SetValue(entity, world);
        return mesh;
    }

    internal static SkinnedMesh CreateSkinnedMesh(AnimationEventKeyframe[] events)
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
                new SkeletonJointDefinition(HandBone, 0, BoneTransform.Identity, Matrix.Identity, 1),
            });

        // The joint index of each sound is the one the converter resolves from its bone name.
        for (var index = 0; index < events.Length; index++)
        {
            var sound = events[index].Sound;
            if (sound != null && !string.IsNullOrEmpty(sound.BoneName))
            {
                Assert.True(skeleton.TryGetJointIndex(sound.BoneName, out var joint));
                events[index] = events[index] with { Sound = sound with { JointIndex = joint } };
            }
        }

        // One node per joint, same names and order, as RiggedModel.OverrideRuntimeAnimationAssets requires.
        var riggedModel = new RiggedModel();
        RiggedModel.RiggedModelNode parent = null;
        foreach (var nodeName in new[] { "Root", HandBone })
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = nodeName,
                IsTheRootNode = parent == null,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = riggedModel.FlatListToAllNodes.Count,
                BindLocalTransformMg = Matrix.Identity,
                LocalTransformMg = Matrix.Identity,
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
            };
            parent?.Children.Add(node);
            riggedModel.FlatListToAllNodes.Add(node);
            riggedModel.FlatListToBoneNodes.Add(node);
            if (parent == null)
            {
                riggedModel.RootNodeOfTree = node;
                riggedModel.FirstRealBoneInTree = node;
            }

            parent = node;
        }

        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                new AnimationClip(
                    ClipName,
                    skeleton,
                    new[]
                    {
                        new JointAnimationTrack(
                            1,
                            new Vector3AnimationTrack(
                                new[]
                                {
                                    new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                                    new AnimationKeyframe<Vector3>(1f, new Vector3(4f, 0f, 0f)),
                                }),
                            null,
                            null),
                    },
                    1f,
                    events.Length > 0 ? new AnimationEventTrack(events) : null),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    internal sealed class Fixture
    {
        private readonly object _listenerSource = new();
        private readonly FakeAudioClipProvider _provider = new();

        public FakeAudioBackend Backend { get; } = new();

        public AudioService Service { get; }

        public World World { get; } = new();

        public Fixture(GameplayExecutionPolicy executionPolicy = null)
        {
            // A world takes its execution policy before it is loaded into a game.
            if (executionPolicy != null)
            {
                World.ExecutionPolicyOverride = executionPolicy;
            }

            Service = new AudioService(Backend) { ClipProvider = _provider };
            Service.SetListener(_listenerSource, AudioListenerPose.Create(NumericsVector3.Zero, new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);

            // World.Clear releases the physics context of the world through the game.
            var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent)
                .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
            SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
            SetBackingField(World, nameof(World.Game), game);
        }

        /// <summary>Another audio service on its own fake backend, with the same listener and audio files.</summary>
        public (FakeAudioBackend Backend, AudioService Service) CreateService()
        {
            var backend = new FakeAudioBackend();
            var service = new AudioService(backend) { ClipProvider = _provider };
            service.SetListener(_listenerSource, AudioListenerPose.Create(NumericsVector3.Zero, new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));
            return (backend, service);
        }

        public AnimationEventSound CreateSound(string boneName = "", float volume = 1f, bool follow = false, string group = "", bool spatial = true)
        {
            var asset = CreateSoundAsset("step", spatial);
            return new AnimationEventSound(asset.Id, volume, boneName, follow, group) { SoundAsset = asset };
        }

        /// <summary>A <c>.sound</c> whose audio file is a fake clip named <paramref name="clipName"/>.</summary>
        public SoundAsset CreateSoundAsset(string clipName, bool spatial = true)
        {
            return new SoundAsset
            {
                Name = clipName,
                AudioFileAssetId = _provider.Register(new FakeAudioClip(clipName)),
                SpatialMode = spatial ? AudioSpatialMode.Spatial3D : AudioSpatialMode.None,
                DistanceModel = AudioDistanceModel.InverseDistanceClamped,
                ReferenceDistance = 1f,
                MaxDistance = float.MaxValue,
                RolloffFactor = 1f,
            };
        }

        public SkinnedMeshComponent AddActor(params AnimationEventKeyframe[] events)
            => AnimationEventSoundPlaybackTests.AddActor(World, events);
    }

    private sealed class Host : ICutsceneEffectHost
    {
        public AudioService Audio { get; set; }

        public ScreenEffectService ScreenEffects => null;

        public bool AllowGameRequest(CutsceneActionData action) => true;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
