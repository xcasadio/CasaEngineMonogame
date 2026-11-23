using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Application;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio.Spatial;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// <see cref="AudioListenerComponent"/> and the pose reading of <see cref="AudioScenePose"/> (plan T9.8, decisions D8, P35, P40),
/// on the fallback backend: what the listener did shows in the gain the voices of a spatial sound take.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AudioListenerComponentTests
{
    private static readonly NumericsVector3 Ahead4 = new(0f, 0f, -4f);

    // ---- pose (a) -----------------------------------------------------------

    [Fact]
    public void ThePoseUnderARotatedParent_ComposesTheRotation_WhereSceneComponentPositionDoesNot()
    {
        var parent = new TransformComponent
        {
            LocalPosition = new Vector3(10f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2),
        };
        var child = new TransformComponent { LocalPosition = new Vector3(1f, 0f, 0f) };
        parent.AddChildComponent(child);

        AudioScenePose.GetWorldPose(child, out var position, out var forward, out var up);

        // The child, one unit along the local X of a parent turned by 90 degrees around Y, is one unit along -Z.
        Assert.Equal(10f, position.X, 4);
        Assert.Equal(0f, position.Y, 4);
        Assert.Equal(-1f, position.Z, 4);
        Assert.Equal(-1f, forward.X, 4);
        Assert.Equal(0f, forward.Y, 4);
        Assert.Equal(0f, forward.Z, 4);
        Assert.Equal(0f, up.X, 4);
        Assert.Equal(1f, up.Y, 4);
        Assert.Equal(0f, up.Z, 4);

        // SceneComponent.Position adds the local positions without composing the rotation: (11, 0, 0), a different point.
        Assert.Equal(new Vector3(11f, 0f, 0f), child.Position);
    }

    [Fact]
    public void ANonUniformScaleOfTheParent_DoesNotChangeThePose()
    {
        var parent = new TransformComponent
        {
            LocalPosition = new Vector3(10f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2),
            LocalScale = new Vector3(2f, 3f, 4f),
        };
        var child = new TransformComponent { LocalPosition = new Vector3(1f, 0f, 0f), LocalScale = new Vector3(5f, 1f, 7f) };
        parent.AddChildComponent(child);

        AudioScenePose.GetWorldPose(child, out var position, out var forward, out _);

        Assert.Equal(10f, position.X, 4);
        Assert.Equal(-1f, position.Z, 4);
        Assert.Equal(-1f, forward.X, 4);
        Assert.Equal(1f, forward.Length(), 4);
    }

    [Fact]
    public void AComponentAtEntityLevel_KeepsItsOwnMatrix_WhateverTheEntityRoot()
    {
        var entity = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(100f, 0f, 0f) } };
        var component = new TransformComponent { LocalPosition = new Vector3(1f, 2f, 3f) };
        entity.AddComponent(component);

        Assert.Equal(new NumericsVector3(1f, 2f, 3f), AudioScenePose.GetWorldPosition(component));
    }

    [Fact]
    public void AComponentInAChildEntity_GetsTheRootOfTheParentEntityTwiceWhenItHasAParent_AsTheEngineComputesIt()
    {
        // Documented existing behaviour of SceneComponent.WorldMatrix* (plan O33), inherited by the audio and not corrected.
        var parentEntity = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) } };
        var childEntity = new Entity { RootComponent = new TransformComponent() };
        var withParent = new TransformComponent { LocalPosition = new Vector3(1f, 0f, 0f) };
        childEntity.RootComponent.AddChildComponent(withParent);
        parentEntity.AddChild(childEntity);

        // The root of the child entity itself: the parent root once.
        Assert.Equal(new NumericsVector3(10f, 0f, 0f), AudioScenePose.GetWorldPosition(childEntity.RootComponent));

        // A component with a parent in the child entity: 1 + 10 (through its parent) + 10 (again, from its own owner).
        Assert.Equal(new NumericsVector3(21f, 0f, 0f), AudioScenePose.GetWorldPosition(withParent));
    }

    // ---- registration (f), ADR-0166: OnEnable registers, OnDisable removes ----------------------------------

    [Fact]
    public void ABoundListenerThatHasNotEntered_IsNotRegistered_AndEnteringAWorldRegistersItsPose()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent { LocalPosition = new Vector3(0f, 0f, -2f) };
        var entity = new Entity { RootComponent = listener };

        listener.BindServiceForTests(rig.Service);

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);

        Enter(entity);

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsRegistered);

        // The listener is two units ahead of the origin: a sound at (0, 0, -4) is two units away, half the gain.
        var voice = rig.PlayAt(rig.CreateAsset(), Ahead4);
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 0f);
    }

    [Fact]
    public void InitializeWithWorldAlone_DoesNotRegister_TheActivationOfTheEntityDoes()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        listener.BindServiceForTests(rig.Service);
        var entity = new Entity { RootComponent = listener };

        // The component is initialized with a world, which resolves the service, but it is not active: nothing registers.
        entity.InitializeWithWorld(new World());

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsActiveInWorld);

        Enter(entity);

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsActiveInWorld);
    }

    [Fact]
    public void Update_PushesThePoseOnlyWhenItChanged()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent { LocalPosition = new Vector3(0f, 0f, 0f) };
        var entity = new Entity { RootComponent = listener };
        listener.BindServiceForTests(rig.Service);
        Enter(entity);

        var voice = rig.PlayAt(rig.CreateAsset(), Ahead4);
        rig.Tick(2);
        rig.Verify(voice, 0.25f, 0f);

        // A sentinel pose written behind the back of the component: a still listener must not overwrite it.
        rig.Service.SetListener(listener, AudioListenerPose.Create(new NumericsVector3(0f, 0f, -2f), new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));
        listener.Update(0.01f);
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 0f);

        // Once it moves, the pose of the component replaces the sentinel.
        listener.LocalPosition = new Vector3(0f, 0f, -3f);
        listener.Update(0.01f);
        rig.Tick(2);
        rig.Verify(voice, 1f, 0f);
    }

    [Fact]
    public void ThePoseFollowsTheParentRotation()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var root = new TransformComponent { LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver2) };
        var listener = new AudioListenerComponent();
        root.AddChildComponent(listener);
        var entity = new Entity { RootComponent = root };
        listener.BindServiceForTests(rig.Service);
        Enter(entity);

        // Turned by -90 degrees around Y, the listener looks along +X and its right is +Z: a sound at +X is dead ahead.
        var voice = rig.PlayAt(rig.CreateAsset(), new NumericsVector3(2f, 0f, 0f));
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 0f);

        rig.Service.SetVoicePosition(voice, new NumericsVector3(0f, 0f, 2f));
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 1f);
    }

    [Fact]
    public void Detach_RemovesTheListener()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        listener.BindServiceForTests(rig.Service);
        Enter(entity);
        Assert.True(rig.Service.HasListener);

        entity.RootComponent = null;

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);
    }

    [Fact]
    public void ADetachedComponentThatWasNeverActive_RemovesNothingAndThrowsNothing()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        listener.BindServiceForTests(rig.Service);

        entity.RootComponent = null;

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);
    }

    [Fact]
    public void DisablingTheEntity_RemovesTheListener_AndEnablingItRegistersItAgain()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        listener.BindServiceForTests(rig.Service);
        Enter(entity);
        Assert.True(rig.Service.HasListener);

        entity.IsEnabled = false;

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);

        // The engine does not update a disabled entity (ADR-0165), and a component updated by hand does not come back
        // either: a listener that is not active registers nothing.
        listener.Update(0.01f);
        Assert.False(rig.Service.HasListener);

        entity.IsEnabled = true;

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsRegistered);
    }

    [Fact]
    public void DisablingTheParentEntity_RemovesTheListenerOfTheChildEntity()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var parentEntity = new Entity();
        var childEntity = new Entity { RootComponent = listener };
        parentEntity.AddChild(childEntity);
        listener.BindServiceForTests(rig.Service);
        Enter(parentEntity);

        Assert.True(rig.Service.HasListener);

        parentEntity.IsEnabled = false;

        Assert.False(rig.Service.HasListener);

        parentEntity.IsEnabled = true;

        Assert.True(rig.Service.HasListener);
    }

    [Fact]
    public void DisablingAGrandparentEntity_RemovesTheListener_AndTheChildEntityOwnFlagIsLeftAlone()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var grandparent = new Entity();
        var parent = new Entity();
        var child = new Entity { RootComponent = listener };
        parent.AddChild(child);
        grandparent.AddChild(parent);
        listener.BindServiceForTests(rig.Service);
        Enter(grandparent);
        Assert.True(rig.Service.HasListener);

        grandparent.IsEnabled = false;

        Assert.False(rig.Service.HasListener);
        Assert.True(child.IsEnabled);

        grandparent.IsEnabled = true;

        Assert.True(rig.Service.HasListener);
    }

    [Fact]
    public void AnEntityDisabledBeforeItEnters_RegistersNothing_UntilItIsEnabled()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener, IsEnabled = false };
        listener.BindServiceForTests(rig.Service);

        Enter(entity);

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);

        entity.IsEnabled = true;

        Assert.True(rig.Service.HasListener);
    }

    [Fact]
    public void EnableAndDisableCycles_KeepASingleRegistration()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        listener.BindServiceForTests(rig.Service);
        Enter(entity);

        for (var cycle = 0; cycle < 3; cycle++)
        {
            entity.IsEnabled = false;
            Assert.False(rig.Service.HasListener);
            entity.IsEnabled = true;
            Assert.True(rig.Service.HasListener);
        }

        // A single registration: one removal empties the service.
        listener.Detach();

        Assert.False(rig.Service.HasListener);
    }

    public enum ListenerExit
    {
        RemoveEntityImmediate,
        RemoveEntityThenUpdate,
        ClearEntities,
        RemoveChildEntity,
        DestroyChildEntityThenUpdate,
        RemoveComponent,
        RootReplaced,
        RemoveChildComponent,
    }

    [Theory]
    [InlineData(ListenerExit.RemoveEntityImmediate)]
    [InlineData(ListenerExit.RemoveEntityThenUpdate)]
    [InlineData(ListenerExit.ClearEntities)]
    [InlineData(ListenerExit.RemoveChildEntity)]
    [InlineData(ListenerExit.DestroyChildEntityThenUpdate)]
    [InlineData(ListenerExit.RemoveComponent)]
    [InlineData(ListenerExit.RootReplaced)]
    [InlineData(ListenerExit.RemoveChildComponent)]
    public void EveryExitPath_RemovesTheListener_ThroughOnDisable(ListenerExit exit)
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var listener = new AudioListenerComponent();
        listener.BindServiceForTests(rig.Service);
        Action leave;

        switch (exit)
        {
            case ListenerExit.RemoveChildEntity:
            case ListenerExit.DestroyChildEntityThenUpdate:
            {
                var parent = new Entity { Name = "Parent", RootComponent = new LightComponent() };
                Enter(parent, world);
                var child = new Entity { Name = "Ears", RootComponent = listener };
                parent.AddChild(child);
                leave = exit == ListenerExit.RemoveChildEntity
                    ? () => parent.RemoveChild(child)
                    : () =>
                    {
                        child.Destroy();
                        world.Update(1f / 60f);
                    };
                break;
            }

            case ListenerExit.RemoveComponent:
            {
                var entity = new Entity { Name = "Ears", RootComponent = new LightComponent() };
                entity.AddComponent(listener);
                Enter(entity, world);
                leave = () => entity.RemoveComponent(listener);
                break;
            }

            case ListenerExit.RootReplaced:
            {
                var entity = new Entity { Name = "Ears", RootComponent = listener };
                Enter(entity, world);
                leave = () => entity.RootComponent = new LightComponent();
                break;
            }

            case ListenerExit.RemoveChildComponent:
            {
                var root = new TransformComponent();
                root.AddChildComponent(listener);
                var entity = new Entity { Name = "Ears", RootComponent = root };
                Enter(entity, world);
                leave = () => root.RemoveChildComponent(listener);
                break;
            }

            default:
            {
                var entity = new Entity { Name = "Ears", RootComponent = listener };
                Enter(entity, world);
                leave = exit switch
                {
                    ListenerExit.RemoveEntityImmediate => () => EditorWorldEditingService.RemoveEntity(world, entity),
                    ListenerExit.RemoveEntityThenUpdate => () =>
                    {
                        world.RemoveEntity(entity);
                        world.Update(1f / 60f);
                    },
                    _ => () => world.ClearEntities(),
                };
                break;
            }
        }

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsActiveInWorld);

        leave();

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);
        Assert.False(listener.IsActiveInWorld);
    }

    [Fact]
    public void TwoListeners_TheLastRegisteredWins_AndTheRemovalOfItReactivatesThePrevious()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var first = new AudioListenerComponent { LocalPosition = new Vector3(0f, 0f, -2f) };
        var second = new AudioListenerComponent { LocalPosition = new Vector3(0f, 0f, -3f) };
        var firstEntity = new Entity { RootComponent = first };
        var secondEntity = new Entity { RootComponent = second };
        first.BindServiceForTests(rig.Service);
        second.BindServiceForTests(rig.Service);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        Enter(firstEntity, world);
        Enter(secondEntity, world);

        var voice = rig.PlayAt(rig.CreateAsset(), Ahead4);
        rig.Tick(2);
        rig.Verify(voice, 1f, 0f);

        secondEntity.IsEnabled = false;
        rig.Tick(2);
        rig.Verify(voice, 0.5f, 0f);
        GC.KeepAlive(firstEntity);
    }

    [Fact]
    public void AnEmitterInitializedBeforeAnyListener_IsSpatializedFromTheFirstUpdateAfterTheListenerRegisters()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();

        var emitter = new SoundEmitterComponent { PlayOnStart = true, LocalPosition = new Vector3(0f, 0f, -4f) };
        emitter.BindServicesForTests(rig.Service, rig.CreateAsset());
        var emitterEntity = new Entity { RootComponent = emitter };
        Enter(emitterEntity, world);

        Assert.True(emitter.IsPlaying);
        var voice = emitter.VoiceForTests;

        // No listener yet: neutral.
        rig.Tick(2);
        rig.Verify(voice, 1f, float.NaN);

        var listener = new AudioListenerComponent();
        listener.BindServiceForTests(rig.Service);
        var listenerEntity = new Entity { RootComponent = listener };
        Enter(listenerEntity, world);

        rig.Tick(2);
        rig.Verify(voice, 0.25f, 0f);
    }

    [Fact]
    public void AListenerEntityWithAStaticModel_StillTicks()
    {
        var plain = new Entity { RootComponent = new StaticModelComponent() };
        Assert.False(plain.GetResolvedPolicies().ShouldUpdateThisFrame);

        var withListener = new Entity { RootComponent = new StaticModelComponent() };
        withListener.AddComponent(new AudioListenerComponent());

        var resolved = withListener.GetResolvedPolicies();

        Assert.True(resolved.ShouldUpdateThisFrame);
        Assert.Equal(TickPolicy.EveryFrame, withListener.GetEffectivePolicySet().TickPolicy);
    }

    // ---- re-entry (ADR-0159, audit L33; ADR-0166) --------------------------------------------------------------

    [Fact]
    public void ReEntryWithAnotherService_LeavesTheListenerInTheNewServiceOnly()
    {
        using var first = new SpatialRig(SpatialBackendKind.Fallback);
        using var second = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };

        Enter(entity, CreateEnterableWorldWithService(first.Service));

        Assert.True(first.Service.HasListener);
        Assert.False(second.Service.HasListener);

        // A game that calls InitializeWithWorld again on a live component (RacingGame): the component is still active and
        // no OnEnable comes, so it takes its place in the service it resolves now, and leaves the old one.
        entity.InitializeWithWorld(CreateWorldWithService(second.Service));

        Assert.False(first.Service.HasListener);
        Assert.True(second.Service.HasListener);
        Assert.True(listener.IsRegistered);

        listener.Detach();

        Assert.False(second.Service.HasListener);
    }

    [Fact]
    public void LeavingThenEnteringAWorldWithAnotherService_LeavesTheListenerInTheNewServiceOnly()
    {
        using var first = new SpatialRig(SpatialBackendKind.Fallback);
        using var second = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        var firstWorld = CreateEnterableWorldWithService(first.Service);
        Enter(entity, firstWorld);

        EditorWorldEditingService.RemoveEntity(firstWorld, entity);

        Assert.False(first.Service.HasListener);
        Assert.False(listener.IsRegistered);

        // The removal destroyed the entity (disabled, hidden, to be removed): it comes back as the editor gives it back.
        entity.ReActivate();
        Enter(entity, CreateEnterableWorldWithService(second.Service));

        Assert.False(first.Service.HasListener);
        Assert.True(second.Service.HasListener);
        Assert.True(listener.IsRegistered);
    }

    [Fact]
    public void ReEntryWithTheSameService_KeepsASingleRegistration()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        var world = CreateEnterableWorldWithService(rig.Service);
        Enter(entity, world);

        entity.InitializeWithWorld(world);

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsRegistered);

        // A single registration: one removal empties the service.
        listener.Detach();

        Assert.False(rig.Service.HasListener);
    }

    [Fact]
    public void ReEntryInAWorldWithoutAService_RemovesTheListenerFromThePreviousOne()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var listener = new AudioListenerComponent();
        var entity = new Entity { RootComponent = listener };
        Enter(entity, CreateEnterableWorldWithService(rig.Service));
        Assert.True(rig.Service.HasListener);

        entity.InitializeWithWorld(new World());

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);
    }

    /// <summary>Enters <paramref name="entity"/> in a world through the immediate path of the editor (it becomes active, so its components get OnEnable).</summary>
    private static World Enter(Entity entity, World world = null)
    {
        world ??= EntityLeavesWorldDetachTests.CreateWorld();
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return world;
    }

    /// <summary>A world a game of the tests can enter an entity in (<see cref="EntityLeavesWorldDetachTests.CreateWorld"/>) that also holds an audio service.</summary>
    private static World CreateEnterableWorldWithService(AudioService service)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var audioSystem = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
        SetBackingField(audioSystem, nameof(AudioSystemComponent.Service), service);
        SetBackingField(world.Game, nameof(CasaEngineGame.AudioSystemComponent), audioSystem);
        return world;
    }

    private static World CreateWorldWithService(AudioService service)
    {
        var audioSystem = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
        SetBackingField(audioSystem, nameof(AudioSystemComponent.Service), service);

        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioSystem);

        var world = new World();
        SetBackingField(world, nameof(World.Game), game);
        return world;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(instance, value);
    }

    // ---- bounding box (g) -----------------------------------------------------

    [Fact]
    public void TheBoundingBoxOfAnEntityWithoutAnAudioComponent_IsTheOneOfItsRoot()
    {
        var entity = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(3f, 0f, 0f) } };

        var box = entity.GetBoundingBox();

        Assert.Equal(new Vector3(2.5f, -0.5f, -0.5f), box.Min);
        Assert.Equal(new Vector3(3.5f, 0.5f, 0.5f), box.Max);
    }

    [Fact]
    public void AnEntityLevelAudioComponent_AddsOnlyASmallBoxAroundItsOwnPose()
    {
        var entity = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(3f, 0f, 0f) } };
        var listener = new AudioListenerComponent { LocalPosition = new Vector3(3f, 0f, 0f) };
        entity.AddComponent(listener);

        var box = entity.GetBoundingBox();

        // Inside the box of the root: nothing stretched.
        Assert.Equal(new Vector3(2.5f, -0.5f, -0.5f), box.Min);
        Assert.Equal(new Vector3(3.5f, 0.5f, 0.5f), box.Max);

        var own = listener.GetBoundingBox();
        Assert.Equal(new Vector3(2.9f, -0.1f, -0.1f), own.Min);
        Assert.Equal(new Vector3(3.1f, 0.1f, 0.1f), own.Max);
    }

    [Fact]
    public void AFarChildEmitter_IsMeasuredWithItsSmallBox()
    {
        var root = new TransformComponent();
        var emitter = new SoundEmitterComponent { LocalPosition = new Vector3(100f, 0f, 0f) };
        root.AddChildComponent(emitter);
        var entity = new Entity { RootComponent = root };

        var box = entity.GetBoundingBox();

        // The box of the transform component is the union of its drawable descendants: the emitter, small, at x = 100.
        Assert.Equal(99.9f, box.Min.X, 4);
        Assert.Equal(100.1f, box.Max.X, 4);
        Assert.Equal(0.1f, box.Max.Y, 4);
    }

    // ---- clone, save, load (c, d) --------------------------------------------

    [Fact]
    public void Clone_CopiesTheTransform()
    {
        var original = new AudioListenerComponent { LocalPosition = new Vector3(1f, 2f, 3f) };

        var clone = original.Clone();

        Assert.NotSame(original, clone);
        Assert.Equal(new Vector3(1f, 2f, 3f), clone.LocalPosition);
        Assert.False(clone.IsRegistered);
    }

    [Fact]
    public void SaveThenLoad_KeepsAListenerAsRoot()
    {
        var entity = new Entity { Name = "Ears" };
        entity.RootComponent = new AudioListenerComponent { LocalPosition = new Vector3(4f, 5f, 6f) };

        var reloaded = Reload(entity);

        var listener = Assert.IsType<AudioListenerComponent>(reloaded.RootComponent);
        Assert.Equal(new Vector3(4f, 5f, 6f), listener.LocalPosition);
    }

    [Fact]
    public void SaveThenLoad_KeepsAListenerAtEntityLevelAndAsAChild()
    {
        var entity = new Entity { Name = "Ears" };
        var root = new TransformComponent();
        root.AddChildComponent(new AudioListenerComponent { LocalPosition = new Vector3(1f, 0f, 0f) });
        entity.RootComponent = root;
        entity.AddComponent(new AudioListenerComponent { LocalPosition = new Vector3(0f, 2f, 0f) });

        var reloaded = Reload(entity);

        var child = Assert.IsType<AudioListenerComponent>(Assert.Single(reloaded.RootComponent.Children));
        Assert.Equal(new Vector3(1f, 0f, 0f), child.LocalPosition);

        var atEntityLevel = Assert.IsType<AudioListenerComponent>(Assert.Single(reloaded.Components));
        Assert.Equal(new Vector3(0f, 2f, 0f), atEntityLevel.LocalPosition);
    }

    internal static Entity Reload(Entity entity)
    {
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);

        var reloaded = new Entity();
        reloaded.Load(document);
        return reloaded;
    }
}
