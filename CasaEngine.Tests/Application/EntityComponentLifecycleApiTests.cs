using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0164 task B1: the life cycle API is declared and not wired. The members exist with the documented defaults, no
/// component of the engine overrides the callbacks yet, and a component that overrides them receives nothing on
/// entry and exit. B2 replaces the "not wired" tests (<see cref="WhatTheEngineCallsToday"/>) with the matrix of calls.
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
    public void ANewEntityHoldsFalseForTheThreeStates()
    {
        var entity = new Entity { Name = "Entity" };

        Assert.False(entity.IsEnabledInHierarchy);
        Assert.False(entity.IsVisibleInHierarchy);
        Assert.False(entity.IsActiveInWorld);
        // The existing flags are untouched.
        Assert.True(entity.IsEnabled);
        Assert.True(entity.IsVisible);
    }

    // ---- no engine component overrides them yet ----

    [Theory]
    [InlineData("OnEnable", new Type[0])]
    [InlineData("OnDisable", new Type[0])]
    [InlineData("OnVisibilityChanged", new[] { typeof(bool) })]
    public void NoComponentOfTheEngineOverridesTheNewCallbacksYet(string name, Type[] parameters)
    {
        var overriding = new List<string>();
        foreach (var type in typeof(EntityComponent).Assembly.GetTypes())
        {
            if (!typeof(EntityComponent).IsAssignableFrom(type) || type == typeof(EntityComponent))
            {
                continue;
            }

            var method = type.GetMethod(name, AnyInstance, parameters);
            if (method != null && method.DeclaringType != typeof(EntityComponent))
            {
                overriding.Add(type.FullName!);
            }
        }

        Assert.Empty(overriding);
    }

    // ---- not wired: nothing calls them ----

    [Fact]
    public void WhatTheEngineCallsToday_ANewCallbackReceivesNothingOnEntryAndExit()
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

        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });

        AssertReceivedNothing(all);
        AssertNotMaintained(parent, child, all);

        // Activation, visibility, exit and re-entry.
        parent.IsEnabled = false;
        parent.IsEnabled = true;
        parent.IsVisible = false;
        parent.IsVisible = true;
        child.IsEnabled = false;
        child.IsEnabled = true;
        EditorWorldEditingService.RemoveEntity(world, parent);
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        world.Update(1f / 60f);
        parent.Destroy();
        world.Update(1f / 60f);
        world.ClearEntities();

        AssertReceivedNothing(all);
        AssertNotMaintained(parent, child, all);
    }

    private static void AssertReceivedNothing(ListeningComponent[] components)
    {
        foreach (var component in components)
        {
            Assert.Equal(0, component.Enables);
            Assert.Equal(0, component.Disables);
            Assert.Equal(0, component.VisibilityChanges);
        }
    }

    private static void AssertNotMaintained(Entity parent, Entity child, ListeningComponent[] components)
    {
        foreach (var component in components)
        {
            Assert.False(component.IsActiveInWorld);
        }

        foreach (var entity in new[] { parent, child })
        {
            Assert.False(entity.IsEnabledInHierarchy);
            Assert.False(entity.IsVisibleInHierarchy);
            Assert.False(entity.IsActiveInWorld);
        }
    }
}
