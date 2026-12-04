using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Plan editor-hidden-entities-up-axis, T1.3: an editor operation never changes <c>is_visible</c> (ADR-0129). Delete, its Undo,
/// Duplicate, Add and Reparent keep an entity that starts hidden hidden, and the world file keeps writing the flag.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class HiddenEntityEditingTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "hidden-entity-editing-tests");
    private readonly World _world = new() { Name = "TestWorld" };

    public HiddenEntityEditingTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose() => EditorHistoryService.Current.Remove(Context);

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(Context);

    private Entity AddHiddenEntity(string name, Entity parent = null)
    {
        var entity = new Entity { Name = name, IsVisible = false };
        EditorWorldOperations.AddEntity(Context, _world, entity, parent, null);
        return entity;
    }

    [Fact]
    public void AddEntity_OfAHiddenEntity_KeepsItHidden_ThroughUndoAndRedo()
    {
        Entity entity = AddHiddenEntity("Hidden");
        Assert.False(entity.IsVisible);

        History.Undo();
        Assert.DoesNotContain(entity, _world.Entities);

        History.Redo();
        Assert.Contains(entity, _world.Entities);
        Assert.False(entity.IsVisible);
    }

    [Fact]
    public void DeleteEntity_OfAHiddenRootEntity_UndoPutsItBackHidden()
    {
        Entity entity = AddHiddenEntity("Hidden");

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        Assert.DoesNotContain(entity, _world.Entities);

        History.Undo();
        Assert.Contains(entity, _world.Entities);
        Assert.False(entity.IsVisible);

        History.Redo();
        Assert.DoesNotContain(entity, _world.Entities);

        History.Undo();
        Assert.Contains(entity, _world.Entities);
        Assert.False(entity.IsVisible);
    }

    [Fact]
    public void DeleteEntity_OfAHiddenChild_UndoPutsItBackHidden()
    {
        var parent = new Entity { Name = "Parent" };
        EditorWorldOperations.AddEntity(Context, _world, parent, null, null);
        Entity child = AddHiddenEntity("Child", parent);

        EditorWorldOperations.DeleteEntity(Context, _world, child);
        Assert.Null(child.Parent);

        History.Undo();
        Assert.Same(parent, child.Parent);
        Assert.False(child.IsVisible);
        Assert.True(parent.IsVisible);
    }

    [Fact]
    public void DeleteEntity_OfADisabledEntity_UndoPutsItBackDisabled()
    {
        var entity = new Entity { Name = "Disabled", IsEnabled = false };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        History.Undo();

        Assert.Contains(entity, _world.Entities);
        Assert.False(entity.IsEnabled);
    }

    [Fact]
    public void DeleteEntity_OfAVisibleEntity_StaysVisibleThroughUndo()
    {
        var entity = new Entity { Name = "Visible" };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);

        EditorWorldOperations.DeleteEntity(Context, _world, entity);
        History.Undo();

        Assert.True(entity.IsVisible);
    }

    [Fact]
    public void DuplicateEntity_OfAHiddenEntity_GivesAHiddenCopy_ThroughUndoAndRedo()
    {
        Entity source = AddHiddenEntity("Source");
        Entity duplicate = source.Clone();
        duplicate.Name = "Source Copy";
        Assert.False(duplicate.IsVisible);

        EditorWorldOperations.DuplicateEntity(Context, _world, duplicate, null, source);
        Assert.Contains(duplicate, _world.Entities);
        Assert.False(duplicate.IsVisible);
        Assert.False(source.IsVisible);

        History.Undo();
        History.Redo();
        Assert.Contains(duplicate, _world.Entities);
        Assert.False(duplicate.IsVisible);
    }

    [Fact]
    public void TryReparentEntity_OfAHiddenEntity_KeepsItHidden_ThroughUndoAndRedo()
    {
        var newParent = new Entity { Name = "NewParent" };
        EditorWorldOperations.AddEntity(Context, _world, newParent, null, null);
        Entity entity = AddHiddenEntity("Hidden");

        Assert.True(EditorWorldOperations.TryReparentEntity(Context, _world, entity, newParent, out _));
        Assert.Same(newParent, entity.Parent);
        Assert.False(entity.IsVisible);

        History.Undo();
        Assert.Null(entity.Parent);
        Assert.False(entity.IsVisible);

        History.Redo();
        Assert.Same(newParent, entity.Parent);
        Assert.False(entity.IsVisible);
    }

    [Fact]
    public void SaveWorld_WritesIsVisibleFalseOnlyForAHiddenEntity_AndLoadReadsItBack()
    {
        Entity hidden = AddHiddenEntity("Hidden");
        var visible = new Entity { Name = "Visible" };
        EditorWorldOperations.AddEntity(Context, _world, visible, null, null);

        // Delete then undo, as an author would, before saving.
        EditorWorldOperations.DeleteEntity(Context, _world, hidden);
        History.Undo();

        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(_world, node);

        var references = (JArray)node["entity_references"];
        JObject hiddenNode = Assert.Single(references, r => (string)r["entity"]["name"] == "Hidden")["entity"].ToObject<JObject>();
        JObject visibleNode = Assert.Single(references, r => (string)r["entity"]["name"] == "Visible")["entity"].ToObject<JObject>();
        Assert.Equal(false, (bool?)hiddenNode["is_visible"]);
        Assert.Null(visibleNode["is_visible"]);

        var loadedHidden = new Entity();
        loadedHidden.Load(hiddenNode);
        Assert.False(loadedHidden.IsVisible);
        var loadedVisible = new Entity();
        loadedVisible.Load(visibleNode);
        Assert.True(loadedVisible.IsVisible);
    }

    [Fact]
    public void SetEntityVisibleInGame_IsUndoableAndRedoable_AndCallsAfterApplyEachTime()
    {
        var entity = new Entity { Name = "E" };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);
        int applied = 0;

        Assert.True(EditorWorldOperations.SetEntityVisibleInGame(Context, entity, false, () => applied++));
        Assert.False(entity.IsVisible);
        Assert.Equal(1, applied);

        History.Undo();
        Assert.True(entity.IsVisible);
        Assert.Equal(2, applied);

        History.Redo();
        Assert.False(entity.IsVisible);
        Assert.Equal(3, applied);
    }

    [Fact]
    public void SetEntityVisibleInGame_WithTheSameValue_AddsNoHistoryEntry()
    {
        var entity = new Entity { Name = "E" };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);
        long revision = History.CurrentRevision;

        Assert.False(EditorWorldOperations.SetEntityVisibleInGame(Context, entity, true));

        Assert.Equal(revision, History.CurrentRevision);
    }

    [Fact]
    public void SetEntityVisibleInGame_RaisesTheHistoryRevision_ForTheModifiedMarker()
    {
        var entity = new Entity { Name = "E" };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);
        long revision = History.CurrentRevision;

        EditorWorldOperations.SetEntityVisibleInGame(Context, entity, false);

        Assert.NotEqual(revision, History.CurrentRevision);
    }
}
