#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is exercised on purpose (obsolete since ADR-0257)
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0252: the editor enters an entity before it gives back its enabled and visible flags. Everything an editor
/// command does to make an entity leave or come back goes through <see cref="EditorWorldEditingService.LeaveWorld"/> and
/// <see cref="EditorWorldEditingService.EnterWorld"/>, held by <see cref="EntityWorldPlacement"/>: the commands of
/// <see cref="EditorWorldOperations"/> (add, duplicate, delete, move) and those of <c>WorldViewportPanel</c>
/// (<c>DeleteEntities</c>, the asset drop), which the tests replay with the same <see cref="EntityWorldPlacement"/> calls
/// (the panel needs a GPU).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorEntityFlagsRestoreTests : IDisposable
{
    private const string Entered = "InitializeWithWorld";
    private const string Attached = "Attach";
    private const string Detached = "Detach";
    private const string EnabledTrue = "Enabled:True";
    private const string EnabledFalse = "Enabled:False";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "editor-entity-flags-restore-tests");
    private readonly World _world = EntityLeavesWorldDetachTests.CreateWorld();

    public EditorEntityFlagsRestoreTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose() => EditorHistoryService.Current.Remove(Context);

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(Context);

    // ---- components and helpers ----

    /// <summary>A scene component (the root, or one of the list) that notes what the engine tells it, and the enabled state it sees on each activation notification.</summary>
    private sealed class OrderRecordingScene : SceneComponent
    {
        public OrderRecordingScene()
        {
        }

        private OrderRecordingScene(OrderRecordingScene other) : base(other)
        {
        }

        public List<string> Calls { get; } = [];

        public override OrderRecordingScene Clone() => new(this);

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void OnEnabledValueChange()
        {
            Calls.Add($"Enabled:{Owner?.IsEnabled}");
            base.OnEnabledValueChange();
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }
    }

    private sealed class PlainScene : SceneComponent
    {
        public PlainScene()
        {
        }

        private PlainScene(PlainScene other) : base(other)
        {
        }

        public override PlainScene Clone() => new(this);
    }

    private static Entity CreateEntity(string name, bool enabled = true, bool visible = true, bool recording = false)
    {
        // The flags first: no component is attached yet to be told.
        var entity = new Entity { Name = name, IsEnabled = enabled, IsVisible = visible };
        entity.RootComponent = recording ? new OrderRecordingScene() : new PlainScene();
        if (recording)
        {
            entity.AddComponent(new OrderRecordingScene()); // a scene component of the list: told about the activation too
        }

        return entity;
    }

    /// <summary>The recording scene component of the entity's list (<c>GetComponent</c> would find the root first).</summary>
    private static OrderRecordingScene ListedOf(Entity entity)
    {
        foreach (var component in entity.Components)
        {
            return (OrderRecordingScene)component;
        }

        throw new InvalidOperationException("No listed component.");
    }

    private Entity AddEntity(Entity entity, Entity parent = null)
    {
        EditorWorldOperations.AddEntity(Context, _world, entity, parent, null);
        return entity;
    }

    private static void AssertFlags(Entity entity, bool enabled, bool visible)
    {
        Assert.Equal(enabled, entity.IsEnabled);
        Assert.Equal(visible, entity.IsVisible);
    }

    /// <summary>
    /// What <c>WorldViewportPanel.DeleteEntities</c> does (<c>EntityWorldPlacement</c> per entity, <c>Leave</c> on execute,
    /// <c>Enter</c> on undo): returns the two directions.
    /// </summary>
    private (Action Delete, Action Undo) ViewportDelete(params Entity[] entities)
    {
        var deletions = new List<EntityWorldPlacement>(entities.Length);
        foreach (var entity in entities)
        {
            deletions.Add(new EntityWorldPlacement(entity, entity.Parent));
        }

        return (
            () =>
            {
                for (int index = 0; index < deletions.Count; index++)
                {
                    deletions[index].Leave(_world);
                }
            },
            () =>
            {
                for (int index = 0; index < deletions.Count; index++)
                {
                    deletions[index].Enter(_world);
                }
            });
    }

    /// <summary>
    /// What <c>WorldViewportPanel.DropAssets</c> does: a placement per created entity, entered in order on execute and redo,
    /// left in reverse order on undo.
    /// </summary>
    private (Action Drop, Action Undo) ViewportDrop(params Entity[] entities)
    {
        var placements = new EntityWorldPlacement[entities.Length];
        for (int index = 0; index < placements.Length; index++)
        {
            placements[index] = new EntityWorldPlacement(entities[index], null);
        }

        return (
            () =>
            {
                for (int index = 0; index < placements.Length; index++)
                {
                    placements[index].Enter(_world);
                }
            },
            () =>
            {
                for (int index = placements.Length - 1; index >= 0; index--)
                {
                    placements[index].Leave(_world);
                }
            });
    }

    /// <summary>The entity the drop of an asset creates: the asset's file is loaded, then cloned (<c>EntityReference.CreateFromAssetInfo</c>).</summary>
    private static Entity LoadAssetEntity(bool isVisible)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { Name = "Asset", RootComponent = new PlainScene(), IsVisible = isVisible }, node);
        Assert.Equal(isVisible, node["is_visible"] == null);

        var loaded = new Entity();
        loaded.Load(node);
        return loaded.Clone();
    }

    private static void AssertNoActivationBeforeEntry(List<string> calls)
    {
        int entered = calls.LastIndexOf(Entered);
        Assert.True(entered >= 0, string.Join(",", calls));
        for (int index = 0; index < entered; index++)
        {
            Assert.NotEqual(EnabledTrue, calls[index]);
        }
    }

    // ---- the common path ----

    [Fact]
    public void LeaveWorld_ReturnsTheFlagsOfBeforeTheDestruction_AndEnterWorldGivesThemBackAfterTheEntry()
    {
        Entity entity = AddEntity(CreateEntity("E", enabled: true, visible: false, recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        root.Calls.Clear();

        EntityActivationFlags flags = EditorWorldEditingService.LeaveWorld(_world, entity);

        Assert.Equal(new EntityActivationFlags(true, false), flags);
        AssertFlags(entity, enabled: false, visible: false);
        Assert.True(entity.ToBeRemoved);

        EditorWorldEditingService.EnterWorld(_world, entity, null, flags);

        AssertFlags(entity, enabled: true, visible: false);
        Assert.False(entity.ToBeRemoved);
        Assert.Equal([EnabledFalse, Detached, Attached, Entered, EnabledTrue], root.Calls);
    }

    [Fact]
    public void EnterWorld_WithoutFlags_ClearsTheDestroyedMarkAndKeepsTheFlagsTheEntityHas()
    {
        Entity entity = AddEntity(CreateEntity("E"));
        EditorWorldEditingService.LeaveWorld(_world, entity);

        EditorWorldEditingService.EnterWorld(_world, entity, null);

        Assert.False(entity.ToBeRemoved);
        AssertFlags(entity, enabled: false, visible: false);
        _world.Update(1f / 60f);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void TheLegacyAttachAndAdd_StillGiveAnEnabledAndVisibleEntity_AfterItsEntry()
    {
        Entity entity = CreateEntity("E", enabled: false, visible: false, recording: true);
        var recording = (OrderRecordingScene)entity.RootComponent;

        EditorWorldEditingService.AttachEntity(_world, entity, null);

        AssertFlags(entity, enabled: true, visible: true);
        Assert.Equal([Attached, Entered, EnabledTrue], recording.Calls);

        EditorWorldEditingService.DetachEntity(_world, entity);
        EditorWorldEditingService.AddEntity(_world, entity);

        AssertFlags(entity, enabled: true, visible: true);
        Assert.False(entity.ToBeRemoved);
    }

    [Fact]
    public void ReActivate_IsUnchanged()
    {
        var entity = new Entity();
        entity.Destroy();

        entity.ReActivate();

        Assert.False(entity.ToBeRemoved);
        AssertFlags(entity, enabled: true, visible: true);
    }

    // ---- the view: DeleteEntities ----

    [Fact]
    public void ViewportDelete_OfAVisibleAndEnabledEntity_ThenUndo_IsVisibleAndEnabled()
    {
        Entity entity = AddEntity(CreateEntity("E"));
        var (delete, undo) = ViewportDelete(entity);

        delete();
        Assert.DoesNotContain(entity, _world.Entities);
        undo();

        Assert.Contains(entity, _world.Entities);
        AssertFlags(entity, enabled: true, visible: true);
        delete();
        undo();
        AssertFlags(entity, enabled: true, visible: true);
    }

    [Fact]
    public void ViewportDelete_OfAHiddenEntity_ThenUndo_IsHidden()
    {
        Entity entity = AddEntity(CreateEntity("E", visible: false));
        var (delete, undo) = ViewportDelete(entity);

        delete();
        undo();

        AssertFlags(entity, enabled: true, visible: false);
    }

    [Fact]
    public void ViewportDelete_OfSeveralEntities_RestoresTheFlagsOfEachOne()
    {
        Entity hidden = AddEntity(CreateEntity("Hidden", visible: false));
        Entity disabled = AddEntity(CreateEntity("Disabled", enabled: false));
        Entity plain = AddEntity(CreateEntity("Plain"));
        var (delete, undo) = ViewportDelete(hidden, disabled, plain);

        delete();
        undo();

        AssertFlags(hidden, enabled: true, visible: false);
        AssertFlags(disabled, enabled: false, visible: true);
        AssertFlags(plain, enabled: true, visible: true);
    }

    [Fact]
    public void ViewportDelete_OfARoot_ThenUndo_ThenWorldUpdate_StaysListed()
    {
        Entity entity = AddEntity(CreateEntity("E"));
        var (delete, undo) = ViewportDelete(entity);

        delete();
        undo();
        _world.Update(1f / 60f);
        _world.Update(1f / 60f);

        Assert.Contains(entity, _world.Entities);
        Assert.False(entity.ToBeRemoved);
        AssertFlags(entity, enabled: true, visible: true);
    }

    [Fact]
    public void ViewportDelete_OfAChild_ThenUndo_ThenWorldUpdate_StaysUnderItsParent()
    {
        Entity parent = AddEntity(CreateEntity("Parent"));
        Entity child = CreateEntity("Child", visible: false);
        parent.AddChild(child);
        var (delete, undo) = ViewportDelete(child);

        delete();
        _world.Update(1f / 60f);
        Assert.Null(child.Parent);
        undo();
        _world.Update(1f / 60f);

        Assert.Same(parent, child.Parent);
        Assert.False(child.ToBeRemoved);
        AssertFlags(child, enabled: true, visible: false);
    }

    [Fact]
    public void ViewportDelete_OfADisabledEntity_ThenUndo_IsDisabled_AndNoComponentSawAnActivation()
    {
        Entity entity = AddEntity(CreateEntity("E", enabled: false, recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        var listed = ListedOf(entity);
        var (delete, undo) = ViewportDelete(entity);
        root.Calls.Clear();
        listed.Calls.Clear();

        delete();
        undo();

        AssertFlags(entity, enabled: false, visible: true);
        Assert.Equal([Detached, Attached, Entered], root.Calls);
        Assert.Equal([Detached, Attached, Entered], listed.Calls);
    }

    // ---- the view: the drop of an asset ----

    [Fact]
    public void ViewportDrop_OfAnAssetSavedHidden_IsHidden_AndStillHiddenAfterUndoThenRedo()
    {
        Entity entity = LoadAssetEntity(isVisible: false);
        Assert.False(entity.IsVisible);
        var (drop, undo) = ViewportDrop(entity);

        drop();
        Assert.Contains(entity, _world.Entities);
        AssertFlags(entity, enabled: true, visible: false);

        undo();
        Assert.DoesNotContain(entity, _world.Entities);
        drop();

        Assert.Contains(entity, _world.Entities);
        AssertFlags(entity, enabled: true, visible: false);
        _world.Update(1f / 60f);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void ViewportDrop_OfAVisibleAsset_IsEnabledAndVisible_AfterUndoThenRedo()
    {
        Entity first = LoadAssetEntity(isVisible: true);
        Entity second = LoadAssetEntity(isVisible: false);
        var (drop, undo) = ViewportDrop(first, second);

        drop();
        undo();
        drop();

        AssertFlags(first, enabled: true, visible: true);
        AssertFlags(second, enabled: true, visible: false);
        Assert.Contains(first, _world.Entities);
        Assert.Contains(second, _world.Entities);
    }

    // ---- EditorWorldOperations: add, duplicate, delete, move ----

    [Fact]
    public void AddEntity_ThenUndoThenRedo_IsEnabledAndVisible()
    {
        Entity entity = AddEntity(CreateEntity("E"));
        AssertFlags(entity, enabled: true, visible: true);

        History.Undo();
        Assert.DoesNotContain(entity, _world.Entities);
        History.Redo();

        Assert.Contains(entity, _world.Entities);
        AssertFlags(entity, enabled: true, visible: true);
        _world.Update(1f / 60f);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void AddEntity_OfAHiddenAndDisabledEntity_KeepsItsFlags_ThroughUndoAndRedo()
    {
        Entity entity = AddEntity(CreateEntity("E", enabled: false, visible: false));
        AssertFlags(entity, enabled: false, visible: false);

        History.Undo();
        History.Redo();

        AssertFlags(entity, enabled: false, visible: false);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void AddEntity_UnderAParent_ThenUndoThenRedo_KeepsTheFlags()
    {
        Entity parent = AddEntity(CreateEntity("Parent"));
        Entity child = AddEntity(CreateEntity("Child", visible: false), parent);

        History.Undo();
        History.Redo();

        Assert.Same(parent, child.Parent);
        AssertFlags(child, enabled: true, visible: false);
        _world.Update(1f / 60f);
        Assert.Same(parent, child.Parent);
    }

    [Fact]
    public void AddEntity_FlagsChangedBeforeTheUndo_AreTheOnesTheRedoGivesBack()
    {
        Entity entity = AddEntity(CreateEntity("E"));
        entity.IsVisible = false;

        History.Undo();
        History.Redo();

        AssertFlags(entity, enabled: true, visible: false);
    }

    [Fact]
    public void DuplicateEntity_OfAHiddenEntity_IsHidden_AndStillHiddenAfterUndoThenRedo()
    {
        Entity source = AddEntity(CreateEntity("Source", visible: false));
        Entity duplicate = source.Clone();
        Assert.False(duplicate.IsVisible);

        EditorWorldOperations.DuplicateEntity(Context, _world, duplicate, null, source);
        AssertFlags(duplicate, enabled: true, visible: false);

        History.Undo();
        Assert.DoesNotContain(duplicate, _world.Entities);
        History.Redo();

        Assert.Contains(duplicate, _world.Entities);
        AssertFlags(duplicate, enabled: true, visible: false);
        AssertFlags(source, enabled: true, visible: false);
    }

    [Fact]
    public void DuplicateEntity_OfADisabledEntity_IsDisabled_ThroughUndoAndRedo()
    {
        Entity source = AddEntity(CreateEntity("Source", enabled: false));
        Entity duplicate = source.Clone();

        EditorWorldOperations.DuplicateEntity(Context, _world, duplicate, null, source);
        History.Undo();
        History.Redo();

        AssertFlags(duplicate, enabled: false, visible: true);
    }

    [Fact]
    public void DeleteEntity_OfAHiddenEntity_ThenUndo_IsHidden_AndAgainAfterRedoAndUndo()
    {
        Entity entity = AddEntity(CreateEntity("E", visible: false));

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        History.Undo();
        AssertFlags(entity, enabled: true, visible: false);
        History.Redo();
        History.Undo();

        AssertFlags(entity, enabled: true, visible: false);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void DeleteEntity_OfARoot_ThenUndo_ThenWorldUpdate_StaysListed()
    {
        Entity entity = AddEntity(CreateEntity("E"));

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        History.Undo();
        _world.Update(1f / 60f);

        Assert.Contains(entity, _world.Entities);
        AssertFlags(entity, enabled: true, visible: true);
    }

    [Fact]
    public void DeleteEntity_OfADisabledEntity_ThenUndo_IsDisabled()
    {
        Entity entity = AddEntity(CreateEntity("E", enabled: false));

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        History.Undo();

        AssertFlags(entity, enabled: false, visible: true);
    }

    [Fact]
    public void TryReparentEntity_OfADisabledAndHiddenEntity_AndBack_KeepsItsFlags()
    {
        Entity other = AddEntity(CreateEntity("Other"));
        Entity entity = AddEntity(CreateEntity("E", enabled: false, visible: false));

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, other, out _));
        Assert.Same(other, entity.Parent);
        AssertFlags(entity, enabled: false, visible: false);
        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, null, out _));

        Assert.Null(entity.Parent);
        AssertFlags(entity, enabled: false, visible: false);
        History.Undo();
        AssertFlags(entity, enabled: false, visible: false);
    }

    [Fact]
    public void TryReparentEntity_OfAnActiveEntity_KeepsItEnabledAndVisible_AndItStaysInTheWorld()
    {
        Entity other = AddEntity(CreateEntity("Other"));
        Entity entity = AddEntity(CreateEntity("E"));

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, other, out _));
        _world.Update(1f / 60f);
        AssertFlags(entity, enabled: true, visible: true);
        Assert.Same(other, entity.Parent);

        History.Undo();
        _world.Update(1f / 60f);
        AssertFlags(entity, enabled: true, visible: true);
        Assert.Contains(entity, _world.Entities);
    }

    // ---- order: the entry comes before any activation ----

    [Fact]
    public void AddEntity_TellsNoActivationBeforeTheEntry()
    {
        Entity entity = CreateEntity("E", recording: true);
        var root = (OrderRecordingScene)entity.RootComponent;
        var listed = ListedOf(entity);
        root.Calls.Clear();
        listed.Calls.Clear();

        AddEntity(entity);

        // Attached when the entity was built; the entry tells nothing about the activation (the flags do not change).
        Assert.Equal([Entered], root.Calls);
        Assert.Equal([Entered], listed.Calls);

        root.Calls.Clear();
        History.Undo();
        History.Redo();

        // Undo: the destruction tells the deactivation while the components are attached, then the detach; redo: the entry
        // comes before the activation.
        Assert.Equal([EnabledFalse, Detached, Attached, Entered, EnabledTrue], root.Calls);
        AssertNoActivationBeforeEntry(root.Calls);
    }

    [Fact]
    public void UndoOfADelete_TellsTheActivationOnlyAfterTheEntry()
    {
        Entity entity = AddEntity(CreateEntity("E", recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        var listed = ListedOf(entity);

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        root.Calls.Clear();
        listed.Calls.Clear();
        History.Undo();

        Assert.Equal([Attached, Entered, EnabledTrue], root.Calls);
        Assert.Equal([Attached, Entered, EnabledTrue], listed.Calls);
        AssertNoActivationBeforeEntry(root.Calls);
    }

    [Fact]
    public void ViewportDeleteUndo_TellsTheActivationOnlyAfterTheEntry()
    {
        Entity entity = AddEntity(CreateEntity("E", recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        var (delete, undo) = ViewportDelete(entity);

        delete();
        root.Calls.Clear();
        undo();

        Assert.Equal([Attached, Entered, EnabledTrue], root.Calls);
    }

    [Fact]
    public void DuplicateEntity_TellsNoActivationBeforeTheEntry()
    {
        Entity source = AddEntity(CreateEntity("Source", recording: true));
        Entity duplicate = source.Clone();
        var root = (OrderRecordingScene)duplicate.RootComponent;
        var listed = ListedOf(duplicate);
        root.Calls.Clear();
        listed.Calls.Clear();

        EditorWorldOperations.DuplicateEntity(Context, _world, duplicate, null, source);

        Assert.Equal([Entered], root.Calls);
        Assert.Equal([Entered], listed.Calls);

        root.Calls.Clear();
        History.Undo();
        History.Redo();

        Assert.Equal([EnabledFalse, Detached, Attached, Entered, EnabledTrue], root.Calls);
        AssertNoActivationBeforeEntry(root.Calls);
    }

    [Fact]
    public void Move_TellsTheActivationOnlyAfterTheEntry_ForTheRootAndTheListedComponent()
    {
        Entity other = AddEntity(CreateEntity("Other"));
        Entity entity = AddEntity(CreateEntity("E", recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        var listed = ListedOf(entity);
        root.Calls.Clear();
        listed.Calls.Clear();

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, other, out _));

        string[] expected = [EnabledFalse, Detached, Attached, Entered, EnabledTrue];
        Assert.Equal(expected, root.Calls);
        Assert.Equal(expected, listed.Calls);

        root.Calls.Clear();
        History.Undo();

        Assert.Equal(expected, root.Calls);
        AssertNoActivationBeforeEntry(root.Calls);
    }

    [Fact]
    public void Move_OfADisabledEntity_TellsNoActivationAtAll()
    {
        Entity other = AddEntity(CreateEntity("Other"));
        Entity entity = AddEntity(CreateEntity("E", enabled: false, recording: true));
        var root = (OrderRecordingScene)entity.RootComponent;
        root.Calls.Clear();

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, other, out _));
        History.Undo();

        Assert.Equal([Detached, Attached, Entered, Detached, Attached, Entered], root.Calls);
    }

    // ---- physics: a disabled entity has no body, whatever the editor does to it ----

    private sealed class PhysicsRig : IDisposable
    {
        public PhysicsRig(World world, AssetContentManager assets = null)
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = world;
            if (assets != null)
            {
                SetField(world.Game, "<AssetContentManager>k__BackingField", assets);
            }

            SetProperty(world, nameof(World.PhysicsWorld), Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }

        public void Dispose() => Physics.Dispose();
    }

    private static void SetField(object target, string name, object value)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(field);
        field!.SetValue(target, value);
    }

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        var property = typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(target, value);
    }

    private static Entity CreateCollisionEntity(bool enabled)
    {
        var collision = new CollisionComponent();
        collision.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        collision.Fixtures.Add(new ColliderFixture(new Box()));
        collision.Fixtures.Add(new ColliderFixture(new Sphere()) { ProfileName = CollisionProfileNames.Trigger });

        var entity = new Entity { Name = "Collision" };
        entity.IsEnabled = enabled;
        entity.RootComponent = collision;
        return entity;
    }

    /// <summary>Add, move under another entity and back, delete and undo, delete and undo again: the bodies at each step.</summary>
    private void RunEveryStep(Entity entity, PhysicsRig rig, int bodiesWhenEntered, bool expectedEnabled)
    {
        Entity other = AddEntity(CreateEntity("Other"));

        AddEntity(entity);
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, other, out _));
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, null, out _));
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        History.Undo();
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        History.Redo();
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        History.Undo();
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        // The view's delete.
        var (delete, undo) = ViewportDelete(entity);
        delete();
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        undo();
        Assert.Equal(bodiesWhenEntered, rig.Physics.CollisionObjectCount);
        Assert.Equal(expectedEnabled, entity.IsEnabled);

        _world.Update(1f / 60f);
        Assert.Contains(entity, _world.Entities);
    }

    [Fact]
    public void ADisabledCollisionEntity_HasNoBody_WhenMovedAndBack_DeletedAndUndone()
    {
        using var rig = new PhysicsRig(_world);

        RunEveryStep(CreateCollisionEntity(enabled: false), rig, bodiesWhenEntered: 0, expectedEnabled: false);
    }

    [Fact]
    public void AnEnabledCollisionEntity_HasItsTwoBodies_WhenEntered_AndNoneWhenDeleted()
    {
        using var rig = new PhysicsRig(_world);

        RunEveryStep(CreateCollisionEntity(enabled: true), rig, bodiesWhenEntered: 2, expectedEnabled: true);
    }

    private sealed class SpriteAssets
    {
        public SpriteAssets()
        {
            var texture2dId = Guid.NewGuid();
            Manager.Register(texture2dId, (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)));
            var sheetId = Guid.NewGuid();
            Manager.Register(sheetId, new CasaEngine.Framework.Assets.Textures.Texture(texture2dId, null));

            SpriteId = Guid.NewGuid();
            var data = new SpriteData(SpriteId) { Name = "sprite", SpriteSheetAssetId = sheetId };
            foreach (var shape in new[] { new ShapeRectangle(1f, 1f), new ShapeRectangle(2f, 2f) })
            {
                data.CollisionShapes.Add(new Collision2d { Shape = shape, ProfileName = CollisionProfileNames.AttackVolume });
            }

            Manager.Register(SpriteId, data);
        }

        public AssetContentManager Manager { get; } = new();
        public Guid SpriteId { get; }
    }

    private static Entity CreateSpriteEntity(SpriteAssets assets, bool enabled)
    {
        var entity = new Entity { Name = "Sprite", RootComponent = new StaticSpriteComponent { SpriteAssetId = assets.SpriteId } };
        entity.IsEnabled = enabled;
        return entity;
    }

    [Fact]
    public void ADisabledStaticSpriteEntity_HasNoCollisionBody_WhenMovedAndBack_DeletedAndUndone()
    {
        var assets = new SpriteAssets();
        using var rig = new PhysicsRig(_world, assets.Manager);

        RunEveryStep(CreateSpriteEntity(assets, enabled: false), rig, bodiesWhenEntered: 0, expectedEnabled: false);
    }

    [Fact]
    public void AnEnabledStaticSpriteEntity_HasItsCollisionBodies_WhenEntered_AndNoneWhenDeleted()
    {
        var assets = new SpriteAssets();
        using var rig = new PhysicsRig(_world, assets.Manager);

        RunEveryStep(CreateSpriteEntity(assets, enabled: true), rig, bodiesWhenEntered: 2, expectedEnabled: true);
    }
}
