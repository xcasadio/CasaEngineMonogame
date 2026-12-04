using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0250: the editor no longer enters a component the engine has already entered. A component added in the three
/// placements (list, root, scene child) is initialized and initialized with the world once per add: once when it is
/// added, once more when the add is redone, never twice by the editor on top of the engine.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorComponentEntryTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "editor-component-entry-tests");
    private readonly World _world = new() { Name = "TestWorld" };

    public EditorComponentEntryTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose() => EditorHistoryService.Current.Remove(Context);

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(Context);

    private Entity AddEntity(SceneComponent root = null)
    {
        var entity = new Entity { Name = "Entity", RootComponent = root };
        EditorWorldOperations.AddEntity(Context, _world, entity, null, null);
        return entity;
    }

    [Fact]
    public void AddComponent_AsRoot_IsEnteredOncePerAdd_AcrossUndoAndRedo()
    {
        Entity entity = AddEntity();
        var root = new ComponentEntryOnceTests.CountingScene();

        EditorWorldOperations.AddComponent(Context, entity, root, ComponentPlacement.Root, null, null);

        Assert.Equal(1, root.Initializations);
        Assert.Equal(1, root.Entries);

        History.Undo();

        Assert.Equal(1, root.Detaches);
        Assert.Equal(1, root.Entries);

        History.Redo();

        Assert.Same(root, entity.RootComponent);
        Assert.Equal(1, root.Initializations);
        Assert.Equal(2, root.Entries);
    }

    [Fact]
    public void AddComponent_AsSceneChild_IsEnteredOncePerAdd_AcrossUndoAndRedo()
    {
        var parent = new ComponentEntryOnceTests.CountingScene();
        Entity entity = AddEntity(parent);
        var child = new ComponentEntryOnceTests.CountingScene();

        EditorWorldOperations.AddComponent(Context, entity, child, ComponentPlacement.Child, parent, parent);

        Assert.Equal(1, child.Initializations);
        Assert.Equal(1, child.Entries);

        History.Undo();

        Assert.Equal(1, child.Detaches);
        Assert.Equal(1, child.Entries);

        History.Redo();

        Assert.Same(parent, child.Parent);
        Assert.Equal(1, child.Initializations);
        Assert.Equal(2, child.Entries);
        // The parent is not entered again by the add of its child.
        Assert.Equal(1, parent.Entries);
    }

    [Fact]
    public void AddComponent_InTheList_IsEnteredOncePerAdd_AcrossUndoAndRedo()
    {
        Entity entity = AddEntity(new ComponentEntryOnceTests.CountingScene());
        var listed = new ComponentEntryOnceTests.CountingComponent();

        EditorWorldOperations.AddComponent(Context, entity, listed, ComponentPlacement.List, null, null);

        Assert.Equal(1, listed.Initializations);
        Assert.Equal(1, listed.Entries);

        History.Undo();

        Assert.Equal(1, listed.Entries);
        Assert.Null(listed.Owner);

        History.Redo();

        Assert.Equal(1, listed.Initializations);
        Assert.Equal(2, listed.Entries);
    }

    [Fact]
    public void RemoveComponent_ThenUndo_EntersTheChildOnceMore()
    {
        var parent = new ComponentEntryOnceTests.CountingScene();
        Entity entity = AddEntity(parent);
        var child = new ComponentEntryOnceTests.CountingScene();
        EditorWorldOperations.AddComponent(Context, entity, child, ComponentPlacement.Child, parent, parent);

        Assert.True(EditorWorldOperations.TryRemoveComponent(Context, entity, child, out _));
        History.Undo();

        Assert.Equal(1, child.Initializations);
        Assert.Equal(2, child.Entries);
    }

    private sealed class CountingParticle : ParticleSystemComponent
    {
        public int Entries { get; private set; }

        public override void InitializeWithWorld(World world)
        {
            Entries++;
            base.InitializeWithWorld(world);
        }
    }

    [Fact]
    public void ParticleService_AttachComponent_EntersTheComponentOnce_InTheThreePlacements()
    {
        // Root.
        Entity rootEntity = AddEntity();
        var asRoot = new CountingParticle();
        EditorParticleSystemComponentService.AttachComponent(
            rootEntity, asRoot, EditorParticleSystemComponentService.CreateAttachment(rootEntity));
        Assert.Same(asRoot, rootEntity.RootComponent);
        Assert.Equal(1, asRoot.Entries);

        // Child of the root.
        var asChild = new CountingParticle();
        EditorParticleSystemComponentService.AttachComponent(
            rootEntity, asChild, EditorParticleSystemComponentService.CreateAttachment(rootEntity));
        Assert.Same(asRoot, asChild.Parent);
        Assert.Equal(1, asChild.Entries);

        // List.
        var listed = new CountingParticle();
        EditorParticleSystemComponentService.AttachComponent(
            rootEntity, listed, new ParticleSystemComponentAttachment(null, AttachAsRoot: false));
        Assert.Contains(listed, rootEntity.Components);
        Assert.Equal(1, listed.Entries);
    }
}
