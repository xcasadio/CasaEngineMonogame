using System.ComponentModel;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0092, task T2.1: the world edits shared by the panels and the remote commands, each undone and redone.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorWorldOperationsTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "editor-world-operations-tests");
    private readonly World _world = new() { Name = "TestWorld" };

    public EditorWorldOperationsTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose() => EditorHistoryService.Current.Remove(Context);

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(Context);

    private static void UndoRedo(Action assertDone, Action assertUndone)
    {
        assertDone();
        History.Undo();
        assertUndone();
        History.Redo();
        assertDone();
    }

    private Entity AddEntity(string name, Entity parent = null)
    {
        var entity = new Entity { Name = name };
        EditorWorldOperations.AddEntity(Context, _world, entity, parent, null);
        return entity;
    }

    [Fact]
    public void ReferencedBranch_RefusesHierarchyEditsWithoutHistory()
    {
        var root = new Entity { Name = "Reference" };
        var child = new Entity { Name = "Child" };
        root.AddChild(child);
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = Guid.NewGuid(), Entity = root });
        var inline = AddEntity("Inline");
        long revision = History.CurrentRevision;

        Assert.False(EditorWorldOperations.AddEntity(Context, _world, new Entity(), root, null));
        Assert.False(EditorWorldOperations.DuplicateEntity(Context, _world, child.Clone(), root, null, source: child));
        Assert.False(EditorWorldOperations.DeleteEntity(Context, _world, child));
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, inline, root, out var error));
        Assert.Contains("referenced", error);
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, child, null, out _));
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, root, inline, out _));
        Assert.Equal(revision, History.CurrentRevision);
        Assert.Same(root, child.Parent);
        Assert.Null(inline.Parent);
    }

    private string[] WorldNames() => _world.Entities.Select(entity => entity.Name).ToArray();

    private string[] SavedNames() => EditorEntityJsonSerializer.GetEntityReferences(_world).Select(reference => reference.Entity.Name).ToArray();

    [Fact]
    public void TheBoundsOfAPictureFollow_AreDrawnAtOnce_AndUndone()
    {
        var camera = new PerspectiveCameraComponent { FieldOfView = MathHelper.PiOver2, FarPlane = 50f };
        var entity = new Entity { RootComponent = camera };
        var follow = new PictureFollowCameraComponent { HasBounds = true };
        entity.AddComponent(follow);
        camera.OnScreenResized(160, 90);
        PropertyDescriptor property = EditorPropertyRules.FindEditableProperty(follow, nameof(follow.BoundsMax));

        Assert.True(EditorWorldOperations.SetProperty(Context, "Bounds", follow, property, new Vector2(3f, 1f)));

        // Without a target they are on the far plane, where a height is twice the depth.
        UndoRedo(() => AssertCorner(new Vector3(300f, -100f, -50f)), () => AssertCorner(new Vector3(200f, -50f, -50f)));

        void AssertCorner(Vector3 expected)
        {
            var corners = new Vector3[EditorCameraFrustum.CornerCount];
            Assert.True(EditorCameraFrustum.TryComputePictureBounds(camera, corners));
            Assert.True(Vector3.Distance(expected, corners[2]) < 1e-2f, $"{corners[2]}");
        }
    }

    [Fact]
    public void UndoingADeletion_PutsTheEntityBackWhereItWas()
    {
        AddEntity("a");
        var b = AddEntity("b");
        AddEntity("c");
        string[] order = ["a", "b", "c"];

        Assert.True(EditorWorldOperations.DeleteEntity(Context, _world, b));
        UndoRedo(() => Assert.Equal(["a", "c"], WorldNames()), () => Assert.Equal(order, WorldNames()));
        History.Undo();

        Assert.Equal(order, WorldNames());
        Assert.Equal(order, SavedNames());
    }

    [Fact]
    public void UndoingTheDeletionOfAChild_PutsItBackAmongItsSiblings()
    {
        var parent = AddEntity("parent");
        AddEntity("a", parent);
        var b = AddEntity("b", parent);
        AddEntity("c", parent);

        Assert.True(EditorWorldOperations.DeleteEntity(Context, _world, b));
        History.Undo();

        Assert.Equal(["a", "b", "c"], parent.Children.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void UndoingTheDeletionOfSeveralEntities_GivesBackTheOrder()
    {
        var a = AddEntity("a");
        AddEntity("b");
        var c = AddEntity("c");
        AddEntity("d");
        string[] order = ["a", "b", "c", "d"];

        Assert.True(EditorWorldOperations.DeleteEntities(Context, _world, [c, a]));
        UndoRedo(() => Assert.Equal(["b", "d"], WorldNames()), () => Assert.Equal(order, WorldNames()));
        History.Undo();

        Assert.Equal(order, SavedNames());
    }

    [Fact]
    public void DeleteReferencedRoot_UndoRestoresTheReference()
    {
        var root = new Entity { Name = "Reference" };
        var assetId = Guid.NewGuid();
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = assetId, Entity = root });

        Assert.True(EditorWorldOperations.DeleteEntity(Context, _world, root));
        Assert.Empty(EditorEntityJsonSerializer.GetEntityReferences(_world));
        History.Undo();
        Assert.Equal(assetId, Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(_world)).AssetId);
        History.Redo();
        Assert.Empty(EditorEntityJsonSerializer.GetEntityReferences(_world));
        History.Undo();
        Assert.Equal(assetId, Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(_world)).AssetId);
    }

    [Fact]
    public void AddEntity_UndoRefusesWhenItsParentBecomesReferenced()
    {
        var parent = AddEntity("Parent");
        var child = AddEntity("Child", parent);
        EditorWorldEditingService.LeaveWorld(_world, parent);
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = Guid.NewGuid(), Entity = parent });

        History.Undo();

        Assert.Same(parent, child.Parent);
        Assert.Contains(child, parent.Children);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("delete")]
    [InlineData("reparent")]
    public void Undo_RefusesWhenTheDestinationBecomesReferenced(string operation)
    {
        var parent = AddEntity("Parent");
        var child = AddEntity("Child", operation == "reparent" ? null : parent);
        Entity affected = child;
        if (operation == "duplicate")
        {
            affected = child.Clone();
            Assert.True(EditorWorldOperations.DuplicateEntity(Context, _world, affected, parent, null, source: child));
        }
        else if (operation == "delete")
        {
            Assert.True(EditorWorldOperations.DeleteEntity(Context, _world, child));
        }
        else
        {
            Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, child, parent, out _));
        }

        EditorWorldEditingService.LeaveWorld(_world, parent);
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = Guid.NewGuid(), Entity = parent });
        History.Undo();

        if (operation == "delete")
        {
            Assert.DoesNotContain(affected, parent.Children);
        }
        else
        {
            Assert.Contains(affected, parent.Children);
        }
    }

    [Theory]
    [InlineData("add")]
    [InlineData("duplicate")]
    [InlineData("delete")]
    [InlineData("reparent")]
    [InlineData("viewport delete")]
    public void Redo_RefusesWhenTheDestinationBecomesReferenced(string operation)
    {
        var parent = AddEntity("Parent");
        var child = operation == "add" ? new Entity { Name = "Child" } : AddEntity("Child", operation == "reparent" ? null : parent);
        Entity affected = child;
        switch (operation)
        {
            case "add":
                Assert.True(EditorWorldOperations.AddEntity(Context, _world, child, parent, null));
                break;
            case "duplicate":
                affected = child.Clone();
                Assert.True(EditorWorldOperations.DuplicateEntity(Context, _world, affected, parent, null, source: child));
                break;
            case "delete":
                Assert.True(EditorWorldOperations.DeleteEntity(Context, _world, child));
                break;
            case "reparent":
                Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, child, parent, out _));
                break;
            case "viewport delete":
                Assert.True(EditorWorldOperations.DeleteEntities(Context, _world, [child]));
                break;
        }

        History.Undo();
        EditorWorldEditingService.LeaveWorld(_world, parent);
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = Guid.NewGuid(), Entity = parent });
        var expectedParent = affected.Parent;
        var expectedChildren = parent.Children.ToArray();

        History.Redo();

        Assert.Same(expectedParent, affected.Parent);
        Assert.Equal(expectedChildren, parent.Children);
    }

    [Fact]
    public void ViewportDelete_RefusesTheChildAndRoundTripsTheReferenceAfterUndoAndRedo()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-viewport-delete-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string previous = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            _world.FileName = "world.world";
            var root = new Entity { Name = "Reference" };
            root.AddChild(new Entity { Name = "Child" });
            var assetId = Guid.NewGuid();
            EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = assetId, Entity = root });
            var child = Assert.Single(root.Children);
            long revision = History.CurrentRevision;

            Assert.False(EditorWorldOperations.DeleteEntities(Context, _world, [child]));
            Assert.Equal(revision, History.CurrentRevision);
            Assert.Same(root, child.Parent);
            Assert.True(EditorWorldOperations.DeleteEntities(Context, _world, [root]));
            UndoRedo(
                () => Assert.Empty(EditorEntityJsonSerializer.GetEntityReferences(_world)),
                () => Assert.Equal(assetId, Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(_world)).AssetId));
            History.Undo();

            EditorWorldWriter.SaveWorld(_world);
            var document = JObject.Parse(File.ReadAllText(Path.Combine(directory, "world.world")));
            var reference = Assert.Single((JArray)document["entity_references"]!);
            Assert.Equal(assetId, (Guid?)reference["asset_id"]);
            Assert.Null(reference["entity"]);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReparentInline_UndoRedoAndWorldRoundTripKeepTheTree()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-hierarchy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string previous = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            _world.FileName = "world.world";
            var parent = AddEntity("Parent");
            var child = AddEntity("Child");
            Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, child, parent, out _));
            UndoRedo(() => Assert.Same(parent, child.Parent), () => Assert.Null(child.Parent));

            EditorWorldWriter.SaveWorld(_world);
            var loaded = new World();
            loaded.Load(JObject.Parse(File.ReadAllText(Path.Combine(directory, "world.world"))));
            var reference = Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(loaded));
            reference.Load((CasaEngine.Framework.Assets.AssetContentManager)null);
            Assert.Equal("Child", Assert.Single(reference.Entity.Children).Name);
            Assert.Same(reference.Entity, Assert.Single(reference.Entity.Children).Parent);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AddEntity_IsUndoable_AndCallsTheSelection()
    {
        Entity selected = null;
        var entity = new Entity { Name = "A" };

        EditorWorldOperations.AddEntity(Context, _world, entity, null, null, e => selected = e);

        Assert.Same(entity, selected);
        UndoRedo(() => Assert.Contains(entity, _world.Entities), () => Assert.DoesNotContain(entity, _world.Entities));
        Assert.Same(entity, selected);
    }

    [Fact]
    public void AddEntity_UnderAParent()
    {
        Entity parent = AddEntity("Parent");
        Entity child = AddEntity("Child", parent);

        UndoRedo(() => Assert.Same(parent, child.Parent), () => Assert.Null(child.Parent));
    }

    [Fact]
    public void DuplicateAndDelete_AreUndoable()
    {
        Entity source = AddEntity("Source");
        Entity duplicate = source.Clone();
        duplicate.Name = "Source Copy";

        EditorWorldOperations.DuplicateEntity(Context, _world, duplicate, null, source);
        UndoRedo(() => Assert.Contains(duplicate, _world.Entities), () => Assert.DoesNotContain(duplicate, _world.Entities));

        EditorWorldOperations.DeleteEntity(Context, _world, source);
        UndoRedo(() => Assert.DoesNotContain(source, _world.Entities), () => Assert.Contains(source, _world.Entities));
    }

    [Fact]
    public void Rename_IsUndoable_AndSameNameIsNoEntry()
    {
        Entity entity = AddEntity("Old");
        long revision = History.CurrentRevision;

        Assert.False(EditorWorldOperations.RenameEntity(Context, entity, "Old"));
        Assert.Equal(revision, History.CurrentRevision);

        Assert.True(EditorWorldOperations.RenameEntity(Context, entity, "New"));
        UndoRedo(() => Assert.Equal("New", entity.Name), () => Assert.Equal("Old", entity.Name));
    }

    [Fact]
    public void AddComponent_AsRoot_AsChild_AndInTheList()
    {
        Entity entity = AddEntity("E");
        var root = new TestSceneComponent();
        var child = new TestSceneComponent();
        var plain = new WorldOperationsTestComponent();

        EditorWorldOperations.AddComponent(Context, entity, root, ComponentPlacement.Root, null, null);
        UndoRedo(() => Assert.Same(root, entity.RootComponent), () => Assert.Null(entity.RootComponent));

        EditorWorldOperations.AddComponent(Context, entity, child, ComponentPlacement.Child, root, root);
        UndoRedo(() => Assert.Same(root, child.Parent), () => Assert.DoesNotContain(child, root.Children));

        EditorWorldOperations.AddComponent(Context, entity, plain, ComponentPlacement.List, null, null);
        UndoRedo(() => Assert.Contains(plain, entity.Components), () => Assert.DoesNotContain(plain, entity.Components));

        Assert.True(EditorWorldOperations.TryGetPlacement(entity, child, out ComponentPlacement placement, out SceneComponent parent));
        Assert.Equal(ComponentPlacement.Child, placement);
        Assert.Same(root, parent);
    }

    [Fact]
    public void AddComponent_RejectsAnInvalidPlacement()
    {
        Entity entity = AddEntity("E");
        EditorWorldOperations.AddComponent(Context, entity, new TestSceneComponent(), ComponentPlacement.Root, null, null);

        Assert.Throws<ArgumentException>(() => EditorWorldOperations.AddComponent(Context, entity, new TestSceneComponent(), ComponentPlacement.Root, null, null));
        Assert.Throws<ArgumentException>(() => EditorWorldOperations.AddComponent(Context, entity, new WorldOperationsTestComponent(), ComponentPlacement.Child, entity.RootComponent, null));
        Assert.Throws<ArgumentException>(() => EditorWorldOperations.AddComponent(Context, entity, new TestSceneComponent(), ComponentPlacement.Child, null, null));
    }

    [Fact]
    public void RemoveComponent_RootWithoutChildren_ThenUndoPutsItBack()
    {
        Entity entity = AddEntity("E");
        var root = new TestSceneComponent();
        EditorWorldOperations.AddComponent(Context, entity, root, ComponentPlacement.Root, null, null);

        Assert.True(EditorWorldOperations.TryRemoveComponent(Context, entity, root, out string error));
        Assert.Null(error);
        UndoRedo(() => Assert.Null(entity.RootComponent), () => Assert.Same(root, entity.RootComponent));
    }

    [Fact]
    public void RemoveComponent_WithChildren_IsRefused()
    {
        Entity entity = AddEntity("E");
        var root = new TestSceneComponent();
        EditorWorldOperations.AddComponent(Context, entity, root, ComponentPlacement.Root, null, null);
        EditorWorldOperations.AddComponent(Context, entity, new TestSceneComponent(), ComponentPlacement.Child, root, root);
        long revision = History.CurrentRevision;

        Assert.False(EditorWorldOperations.TryRemoveComponent(Context, entity, root, out string error));

        Assert.Contains("child", error);
        Assert.Equal(revision, History.CurrentRevision);
        Assert.Same(root, entity.RootComponent);
    }

    [Fact]
    public void RemoveComponent_Child_UndoPutsItBackUnderTheSameParent()
    {
        Entity entity = AddEntity("E");
        var root = new TestSceneComponent();
        var child = new TestSceneComponent();
        EditorWorldOperations.AddComponent(Context, entity, root, ComponentPlacement.Root, null, null);
        EditorWorldOperations.AddComponent(Context, entity, child, ComponentPlacement.Child, root, root);

        Assert.True(EditorWorldOperations.TryRemoveComponent(Context, entity, child, out _));

        UndoRedo(() => Assert.DoesNotContain(child, root.Children), () => Assert.Same(root, child.Parent));
    }

    [Fact]
    public void RemoveComponent_FromTheList_AndOfAnotherEntity()
    {
        Entity entity = AddEntity("E");
        Entity other = AddEntity("Other");
        var plain = new WorldOperationsTestComponent();
        EditorWorldOperations.AddComponent(Context, entity, plain, ComponentPlacement.List, null, null);

        Assert.False(EditorWorldOperations.TryRemoveComponent(Context, other, plain, out _));
        Assert.True(EditorWorldOperations.TryRemoveComponent(Context, entity, plain, out _));

        UndoRedo(() => Assert.DoesNotContain(plain, entity.Components), () => Assert.Contains(plain, entity.Components));
    }

    [Fact]
    public void SetProperty_IsUndoable_AndEqualValueIsNoEntry()
    {
        var target = new WorldOperationsTestComponent { Speed = 1f };
        PropertyDescriptor speed = TypeDescriptor.GetProperties(target)[nameof(WorldOperationsTestComponent.Speed)]!;
        int applied = 0;

        Assert.False(EditorWorldOperations.SetProperty(Context, "Speed", target, speed, 1f, () => applied++));
        Assert.True(EditorWorldOperations.SetProperty(Context, "Speed", target, speed, 4f, () => applied++));

        UndoRedo(() => Assert.Equal(4f, target.Speed), () => Assert.Equal(1f, target.Speed));
        Assert.Equal(3, applied);
    }

    /// <summary>ADR-0093 P8: root to child, child to root and child to another parent, each undone and redone.</summary>
    [Fact]
    public void Reparent_MovesAndUndoes_KeepingComponentsAndState()
    {
        Entity a = AddEntity("A");
        Entity b = AddEntity("B");
        Entity moved = AddEntity("Moved");
        var component = new WorldOperationsTestComponent { Speed = 2f };
        EditorWorldOperations.AddComponent(Context, moved, component, ComponentPlacement.List, null, null);
        moved.IsEnabled = false;

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, moved, a, out _));
        UndoRedo(() => Assert.Same(a, moved.Parent), () => Assert.Null(moved.Parent));

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, moved, b, out _));
        UndoRedo(() => Assert.Same(b, moved.Parent), () => Assert.Same(a, moved.Parent));

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, moved, null, out _));
        UndoRedo(() => Assert.Null(moved.Parent), () => Assert.Same(b, moved.Parent));

        Assert.Contains(moved, _world.Entities);
        Assert.Same(component, Assert.Single(moved.Components));
        Assert.Equal(2f, component.Speed);
        Assert.False(moved.IsEnabled);
        Assert.False(moved.ToBeRemoved);
    }

    [Fact]
    public void Reparent_RefusesCycles_ADeletedParent_AndAnUnchangedParent()
    {
        Entity parent = AddEntity("Parent");
        Entity child = AddEntity("Child", parent);
        Entity grandChild = AddEntity("GrandChild", child);
        Entity deleted = AddEntity("Deleted");
        EditorWorldOperations.DeleteEntity(Context, _world, deleted);
        long revision = History.CurrentRevision;

        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, parent, parent, out string self));
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, parent, grandChild, out string cycle));
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, child, deleted, out string removed));
        Assert.False(EditorWorldOperations.TryReparentEntity(Context, _world, child, parent, out string same));

        Assert.All(new[] { self, cycle, removed, same }, error => Assert.False(string.IsNullOrEmpty(error)));
        Assert.Equal(revision, History.CurrentRevision);
        Assert.Same(parent, child.Parent);
        Assert.Same(child, grandChild.Parent);
    }

    /// <summary>A Redo that would now make a cycle is skipped, not applied.</summary>
    [Fact]
    public void Reparent_RedoThatBecameACycle_IsSkipped()
    {
        var other = new EditorHistoryContext(EditorHistoryContextKind.World, "editor-world-operations-tests-other");
        try
        {
            Entity a = AddEntity("A");
            Entity b = AddEntity("B");
            Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, a, b, out _));
            History.Undo();

            // b goes under a in another history: redoing "a under b" would now be a cycle.
            Assert.True(EditorWorldOperations.TryReparentEntity(other, _world, b, a, out _));
            History.Redo();

            Assert.Same(a, b.Parent);
            Assert.Null(a.Parent);
        }
        finally
        {
            EditorHistoryService.Current.Remove(other);
        }
    }

    [Fact]
    public void ComponentTypes_OnlyCreateAllowedTypes()
    {
        Assert.True(EditorWorldOperations.TryCreateComponent(nameof(WorldOperationsTestComponent), out EntityComponent created));
        Assert.IsType<WorldOperationsTestComponent>(created);

        Assert.False(EditorWorldOperations.TryCreateComponent("Process", out _));
        Assert.False(EditorWorldOperations.TryCreateComponent(nameof(WorldOperationsHiddenComponent), out _));
        Assert.False(EditorWorldOperations.TryCreateComponent(nameof(EntityComponent), out _));
        Assert.False(EditorWorldOperations.TryCreateComponent(string.Empty, out _));
    }

    public sealed class WorldOperationsTestComponent : EntityComponent
    {
        public float Speed { get; set; }

        public override WorldOperationsTestComponent Clone() => new() { Speed = Speed };
    }

    [Browsable(false)]
    public sealed class WorldOperationsHiddenComponent : EntityComponent
    {
        public override WorldOperationsHiddenComponent Clone() => new();
    }

    public sealed class TestSceneComponent : SceneComponent
    {
        public TestSceneComponent()
        {
        }

        private TestSceneComponent(TestSceneComponent other) : base(other)
        {
        }

        public override TestSceneComponent Clone() => new(this);
    }
}
