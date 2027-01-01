using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0255 task B1: the life cycle API. The members exist with the documented shapes, and no component of the engine
/// overrides the callbacks yet (B5 migrates them). Task B2 wired the engine: the defaults and the "not wired" test of B1
/// became maintained values (<see cref="ANewEntityHoldsItsOwnFlagsInTheHierarchy"/>,
/// <see cref="WhatTheEngineCallsNow_AComponentReceivesTheActivityCallbacksOnEntryAndExit"/>), and the matrix of calls is
/// <see cref="ComponentActivityLifecycleTests"/>.
/// </summary>
public class EntityComponentLifecycleApiTests
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>Overrides the three new callbacks and counts what it receives.</summary>
    internal sealed class ListeningComponent : EntityComponent
    {
        public int Enables { get; private set; }
        public int Disables { get; private set; }
        public int VisibilityChanges { get; private set; }

        protected override void OnEnable() => Enables++;

        protected override void OnDisable() => Disables++;

        protected override void OnVisibilityChanged(bool isVisibleInHierarchy) => VisibilityChanges++;

        public override EntityComponent Clone() => new ListeningComponent();
    }

    // ---- the members exist ----

    [Theory]
    [InlineData(nameof(EntityComponent.OnEnabledValueChange), false)]
    [InlineData("OnEnable", true)]
    [InlineData("OnDisable", true)]
    public void TheCallbacksAreProtectedVirtualVoidMethods(string name, bool isNew)
    {
        var method = typeof(EntityComponent).GetMethod(name, AnyInstance, Type.EmptyTypes);

        Assert.NotNull(method);
        Assert.True(method!.IsVirtual);
        Assert.Equal(typeof(void), method.ReturnType);
        Assert.Equal(isNew, method.IsFamily);
        Assert.Equal(!isNew, method.IsPublic);
    }

    [Fact]
    public void OnVisibilityChanged_IsAProtectedVirtualVoidMethodTakingTheInheritedVisibility()
    {
        var method = typeof(EntityComponent).GetMethod("OnVisibilityChanged", AnyInstance, [typeof(bool)]);

        Assert.NotNull(method);
        Assert.True(method!.IsVirtual);
        Assert.True(method.IsFamily);
        Assert.Equal(typeof(void), method.ReturnType);
        Assert.Equal("isVisibleInHierarchy", method.GetParameters()[0].Name);
    }

    [Fact]
    public void TheStatesArePublicReadOnlyForGamesAndSetByTheEngine()
    {
        foreach (var property in new[]
                 {
                     typeof(EntityComponent).GetProperty(nameof(EntityComponent.IsActiveInWorld)),
                     typeof(Entity).GetProperty(nameof(Entity.IsEnabledInHierarchy)),
                     typeof(Entity).GetProperty(nameof(Entity.IsVisibleInHierarchy)),
                     typeof(Entity).GetProperty(nameof(Entity.IsActiveInWorld)),
                 })
        {
            Assert.NotNull(property);
            Assert.Equal(typeof(bool), property!.PropertyType);
            Assert.True(property.GetMethod!.IsPublic);
            Assert.False(property.SetMethod!.IsPublic);
        }
    }

    // ---- documented defaults ----

    [Fact]
    public void ANewComponentIsNotActiveInTheWorld()
    {
        Assert.False(new ListeningComponent().IsActiveInWorld);
    }

    [Fact]
    public void ANewEntityHoldsItsOwnFlagsInTheHierarchy_AndIsNotActive()
    {
        // B2: the inherited flags are maintained whatever the phase is, so a fresh entity reads its own flags; it is
        // active only once it has entered a world.
        var entity = new Entity { Name = "Entity" };

        Assert.True(entity.IsEnabledInHierarchy);
        Assert.True(entity.IsVisibleInHierarchy);
        Assert.False(entity.IsActiveInWorld);
        Assert.True(entity.IsEnabled);
        Assert.True(entity.IsVisible);
    }

    // ---- which engine components override the callbacks ----
    //
    // B5 moves the registrations of the engine to OnEnable and OnDisable one group at a time; the list below is the set of
    // components that override each callback so far, and each group adds its own names here. G1 (audio): the listener and
    // the emitter. G2 (physics and collisions): the physics base component (so the collision component, which inherits it),
    // the static and animated sprites and the tile map. G3 (rendering and media): the particle system, the video sprite and the
    // camera base, for OnDisable only (so the 2D and perspective cameras, which inherit it); the lens flare
    // (ADR-0261) joins it, and the camera occluder (ADR-0394), the render group (ADR-0436) and the parallax layer (ADR-0612), which register with their world. G4 (motion and steering): the nine components
    // driven by the character motion system and the steering obstacle and wall. The components that came with the local line
    // follow the same rule (the collision mesh and the solid cylinder, which register in OnEnable; the camera track, which stops in
    // OnDisable only). The skinned mesh stops moving the voices of its event sounds in OnDisable only (ADR-0444).
    // OnVisibilityChanged is overridden by no engine component.

    private static readonly string[] AudioGroup =
    [
        "CasaEngine.Framework.Scene.Entities.Components.AudioListenerComponent",
        "CasaEngine.Framework.Scene.Entities.Components.SoundEmitterComponent",
    ];

    private static readonly string[] PhysicsAndCollisionsGroup =
    [
        "CasaEngine.Framework.Scene.Entities.Components.PhysicsBaseComponent",
        "CasaEngine.Framework.Scene.Entities.Components.StaticSpriteComponent",
        "CasaEngine.Framework.Scene.Entities.Components.AnimatedSpriteComponent",
        "CasaEngine.Framework.Scene.Entities.Components.TileMapComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CollisionMeshComponent",
        "CasaEngine.Framework.Scene.Entities.Components.SolidCylinderComponent",
    ];

    private static readonly string[] RenderingAndMediaGroup =
    [
        "CasaEngine.Framework.Scene.Entities.Components.ParticleSystemComponent",
        "CasaEngine.Framework.Scene.Entities.Components.VideoSpriteComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CameraComponent",
        "CasaEngine.Framework.Scene.Entities.Components.LensFlareComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CameraTrackComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent",
        "CasaEngine.Framework.Scene.Entities.Components.RenderGroupComponent",
        "CasaEngine.Framework.Scene.Entities.Components.ParallaxLayerComponent",
    ];

    private static readonly string[] MotionAndSteeringGroup =
    [
        "CasaEngine.Framework.Scene.Entities.Components.CharacterControllerComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CharacterControllerAnimationBridgeComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CharacterControllerMoveToDriverComponent",
        "CasaEngine.Framework.Scene.Entities.Components.CharacterControllerRootMotionBridgeComponent",
        "CasaEngine.Framework.AI.Navigation.CharacterControllerNavigationDriverComponent",
        "CasaEngine.Framework.AI.Navigation.CharacterControllerSteeringBridgeComponent",
        "CasaEngine.Framework.AI.Navigation.NavigationAgentComponent",
        "CasaEngine.Framework.AI.Navigation.SteeringAgentComponent",
        "CasaEngine.Framework.AI.Navigation.SteeringPhysicsBridgeComponent",
        "CasaEngine.Framework.AI.Navigation.SteeringObstacleComponent",
        "CasaEngine.Framework.AI.Navigation.SteeringWallComponent",
    ];

    private static readonly string[] MigratedGroups = [.. AudioGroup, .. PhysicsAndCollisionsGroup, .. RenderingAndMediaGroup, .. MotionAndSteeringGroup];

    public static TheoryData<string, Type[], string[]> OverridesOfTheEngine => new()
    {
        { "OnEnable", [], MigratedGroups.Where(n => !n.EndsWith(".CameraComponent") && !n.EndsWith(".CameraTrackComponent")).ToArray() },
        { "OnDisable", [], [.. MigratedGroups, "CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent"] },
        { "OnVisibilityChanged", [typeof(bool)], [] },
    };

    [Theory]
    [MemberData(nameof(OverridesOfTheEngine))]
    public void OnlyTheComponentsOfTheMigratedGroupsOverrideTheCallbacks(string name, Type[] parameters, string[] expected)
    {
        var overriding = new List<string>();
        foreach (var type in typeof(EntityComponent).Assembly.GetTypes())
        {
            if (!typeof(EntityComponent).IsAssignableFrom(type) || type == typeof(EntityComponent))
            {
                continue;
            }

            var method = type.GetMethod(name, AnyInstance, parameters);
            if (method != null && method.DeclaringType == type)
            {
                overriding.Add(type.FullName!);
            }
        }

        Assert.Equal(expected.OrderBy(n => n, StringComparer.Ordinal), overriding.OrderBy(n => n, StringComparer.Ordinal));
    }

    // ---- OnEnabledValueChange: obsolete (B5, K6) ----

    [Fact]
    public void OnEnabledValueChange_IsObsolete_AndPointsToTheCallbacks()
    {
        var attribute = typeof(EntityComponent).GetMethod(nameof(EntityComponent.OnEnabledValueChange))!
            .GetCustomAttribute<ObsoleteAttribute>();

        Assert.NotNull(attribute);
        Assert.False(attribute!.IsError);
        Assert.Contains("OnEnable", attribute.Message);
        Assert.Contains("OnDisable", attribute.Message);
        Assert.Contains("ADR-0257", attribute.Message);
    }

    [Fact]
    public void NoEngineComponentOverridesOnEnabledValueChangeAnyMore()
    {
        // SceneComponent forwarded it to its children; the engine cascades the activity callbacks now (ADR-0255) and the
        // legacy hook is walked by the entity.
        var overriding = typeof(EntityComponent).Assembly.GetTypes()
            .Where(type => typeof(EntityComponent).IsAssignableFrom(type) && type != typeof(EntityComponent))
            .Where(type => type.GetMethod(nameof(EntityComponent.OnEnabledValueChange), AnyInstance, Type.EmptyTypes)?.DeclaringType == type)
            .Select(type => type.FullName)
            .ToList();

        Assert.Empty(overriding);
    }

    // ---- wired by B2: the engine calls them ----

    [Fact]
    public void WhatTheEngineCallsNow_AComponentReceivesTheActivityCallbacksOnEntryAndExit()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var listed = new ListeningComponent();
        var childEntityComponent = new ListeningComponent();
        var parent = new Entity { Name = "Parent" };
        parent.AddComponent(listed);
        var child = new Entity { Name = "Child" };
        child.AddComponent(childEntityComponent);
        parent.AddChild(child);
        var all = new[] { listed, childEntityComponent };

        // Nothing before the entry.
        AssertCounts(all, enables: 0, disables: 0);
        Assert.All(all, c => Assert.False(c.IsActiveInWorld));

        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });

        AssertCounts(all, enables: 1, disables: 0);
        Assert.All(all, c => Assert.True(c.IsActiveInWorld));
        Assert.True(parent.IsActiveInWorld);
        Assert.True(child.IsActiveInWorld);

        // Activation, then exit and re-entry through the editor: strictly paired. Visibility is wired by B4: a hide and a show
        // of the parent are two changes for the parent's component and for the child's.
        parent.IsEnabled = false;
        AssertCounts(all, enables: 1, disables: 1);
        parent.IsEnabled = true;
        AssertCounts(all, enables: 2, disables: 1);
        child.IsEnabled = false;
        child.IsEnabled = true;
        Assert.Equal((2, 1), (listed.Enables, listed.Disables));
        Assert.Equal((3, 2), (childEntityComponent.Enables, childEntityComponent.Disables));
        parent.IsVisible = false;
        parent.IsVisible = true;
        Assert.Equal(2, listed.VisibilityChanges);
        Assert.Equal(2, childEntityComponent.VisibilityChanges);

        EditorWorldEditingService.RemoveEntity(world, parent);
        Assert.Equal((2, 2), (listed.Enables, listed.Disables));
        Assert.Equal((3, 3), (childEntityComponent.Enables, childEntityComponent.Disables));
        Assert.All(all, c => Assert.False(c.IsActiveInWorld));
    }

    private static void AssertCounts(ListeningComponent[] components, int enables, int disables)
    {
        foreach (var component in components)
        {
            Assert.Equal(enables, component.Enables);
            Assert.Equal(disables, component.Disables);
        }
    }
}
