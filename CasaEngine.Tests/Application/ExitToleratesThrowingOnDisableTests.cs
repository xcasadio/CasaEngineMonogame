using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;
using Journal = CasaEngine.Tests.Application.ComponentActivityLifecycleTests.Journal;
using ProbeComponent = CasaEngine.Tests.Application.ComponentActivityLifecycleTests.ProbeComponent;
using ProbeScene = CasaEngine.Tests.Application.ComponentActivityLifecycleTests.ProbeScene;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0257, task B5 (first group): every path out of a world tolerates a component whose <c>OnDisable</c> throws. The
/// exception is logged and the exit goes to its end: every other component gets its <c>OnDisable</c> then its
/// <c>Detach</c>, the lists are consistent, nothing is thrown at the caller. A toggle of <c>IsEnabled</c> is not an exit: it
/// goes to its end too (every component is disabled) and the first exception goes up to the caller.
/// </summary>
public class ExitToleratesThrowingOnDisableTests
{
    private const string EvDisable = "OnDisable";
    private const string EvEnable = "OnEnable";
    private const string EvDetach = "Detach";

    /// <summary>
    /// "Victim": a root with a scene child that has a scene child of its own, three plain components in its list, and a
    /// child entity with a root and a plain component. The ones named in <see cref="Throwing"/> throw from OnDisable.
    /// </summary>
    private sealed class Rig
    {
        public Rig(params string[] throwing)
        {
            World = EntityLeavesWorldDetachTests.CreateWorld();
            Journal = new Journal();

            Root = new ProbeScene(Journal, "Root");
            SceneChild = new ProbeScene(Journal, "SceneChild");
            Grand = new ProbeScene(Journal, "Grand");
            ListedA = new ProbeComponent(Journal, "ListedA");
            ListedB = new ProbeComponent(Journal, "ListedB");
            ListedC = new ProbeComponent(Journal, "ListedC");
            ChildRoot = new ProbeScene(Journal, "ChildRoot");
            ChildListed = new ProbeComponent(Journal, "ChildListed");

            SceneChild.AddChildComponent(Grand);
            Root.AddChildComponent(SceneChild);
            Victim = new Entity { Name = "Victim", RootComponent = Root };
            Victim.AddComponent(ListedA);
            Victim.AddComponent(ListedB);
            Victim.AddComponent(ListedC);

            ChildEntity = new Entity { Name = "Child", RootComponent = ChildRoot };
            ChildEntity.AddComponent(ChildListed);
            Victim.AddChild(ChildEntity);

            Throwing = throwing;
            foreach (var component in All)
            {
                var probe = ProbeOf(component);
                probe.ThrowOnDisable = throwing.Contains(probe.Label);
            }
        }

        public string[] Throwing { get; }
        public World World { get; }
        public Journal Journal { get; }
        public Entity Victim { get; }
        public Entity ChildEntity { get; }
        public ProbeScene Root { get; }
        public ProbeScene SceneChild { get; }
        public ProbeScene Grand { get; }
        public ProbeComponent ListedA { get; }
        public ProbeComponent ListedB { get; }
        public ProbeComponent ListedC { get; }
        public ProbeScene ChildRoot { get; }
        public ProbeComponent ChildListed { get; }

        public EntityComponent[] All => [Root, SceneChild, Grand, ListedA, ListedB, ListedC, ChildRoot, ChildListed];

        public EntityComponent[] VictimGroup => [Root, SceneChild, Grand, ListedA, ListedB, ListedC];

        public EntityComponent[] ChildGroup => [ChildRoot, ChildListed];

        public static ComponentActivityLifecycleTests.Probe ProbeOf(EntityComponent component) => component switch
        {
            ProbeScene scene => scene.Probe,
            ProbeComponent plain => plain.Probe,
            _ => throw new ArgumentException("not a probe"),
        };

        public static string LabelOf(EntityComponent component) => ProbeOf(component).Label;

        public List<string> Of(EntityComponent component) => Journal.Of(LabelOf(component));

        public void Enter()
        {
            EditorWorldEditingService.AddEntityReference(World, new EntityReference { AssetId = Guid.Empty, Entity = Victim });
            Journal.Clear();
        }
    }

    public enum Exit
    {
        RemoveEntityImmediate,
        RemoveEntityThenUpdate,
        ClearEntities,
        DestroyThenUpdate,
    }

    [Theory]
    [InlineData(Exit.RemoveEntityImmediate)]
    [InlineData(Exit.RemoveEntityThenUpdate)]
    [InlineData(Exit.ClearEntities)]
    [InlineData(Exit.DestroyThenUpdate)]
    public void AnEntityLeavingTheWorld_WithThrowingOnDisables_GivesEveryComponentItsOnDisableThenItsDetach(Exit exit)
    {
        // A throwing component in the child entity, in the middle of the list and the root (the last one disabled).
        var rig = new Rig("ChildListed", "ListedB", "Root");
        rig.Enter();

        var exception = Record.Exception(() => Leave(rig, exit));

        Assert.Null(exception);
        AssertEveryComponentDisabledThenDetached(rig, rig.All);
        Assert.False(rig.Victim.IsActiveInWorld);
        Assert.False(rig.ChildEntity.IsActiveInWorld);
        Assert.DoesNotContain(rig.Victim, rig.World.Entities);
        Assert.Null(rig.Root.Owner);
        Assert.Null(rig.ListedB.Owner);
    }

    private static void Leave(Rig rig, Exit exit)
    {
        switch (exit)
        {
            case Exit.RemoveEntityImmediate:
                EditorWorldEditingService.RemoveEntity(rig.World, rig.Victim);
                break;
            case Exit.RemoveEntityThenUpdate:
                rig.World.RemoveEntity(rig.Victim);
                rig.World.Update(1f / 60f);
                break;
            case Exit.ClearEntities:
                rig.World.ClearEntities();
                break;
            default:
                rig.Victim.Destroy();
                rig.World.Update(1f / 60f);
                break;
        }
    }

    [Fact]
    public void DestroyAlone_WithAThrowingOnDisable_DoesNotThrow_AndTheCascadeIsComplete()
    {
        var rig = new Rig("ListedB", "ChildListed");
        rig.Enter();

        var exception = Record.Exception(() => rig.Victim.Destroy());

        Assert.Null(exception);
        Assert.True(rig.Victim.ToBeRemoved);
        Assert.False(rig.Victim.IsVisible);
        foreach (var component in rig.All)
        {
            Assert.Equal([EvDisable], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
        }

        // The removal of the next update does not give a second OnDisable.
        rig.World.Update(1f / 60f);
        foreach (var component in rig.All)
        {
            Assert.Equal([EvDisable, EvDetach], rig.Of(component));
        }
    }

    [Fact]
    public void AChildEntityRemovedByRemoveChild_WithAThrowingOnDisable_LeavesCompletely()
    {
        var rig = new Rig("ChildRoot");
        rig.Enter();

        var exception = Record.Exception(() => rig.Victim.RemoveChild(rig.ChildEntity));

        Assert.Null(exception);
        AssertEveryComponentDisabledThenDetached(rig, rig.ChildGroup);
        Assert.Null(rig.ChildEntity.Parent);
        Assert.DoesNotContain(rig.ChildEntity, rig.Victim.Children);
        Assert.False(rig.ChildEntity.IsActiveInWorld);

        // The rest of the entity is untouched and still active.
        foreach (var component in rig.VictimGroup)
        {
            Assert.Empty(rig.Of(component));
            Assert.True(component.IsActiveInWorld);
        }
    }

    [Fact]
    public void AChildEntityDestroyed_WithAThrowingOnDisable_LeavesCompletelyAtTheNextUpdate()
    {
        var rig = new Rig("ChildListed");
        rig.Enter();

        var exception = Record.Exception(() =>
        {
            rig.ChildEntity.Destroy();
            rig.World.Update(1f / 60f);
        });

        Assert.Null(exception);
        AssertEveryComponentDisabledThenDetached(rig, rig.ChildGroup);
        Assert.Null(rig.ChildEntity.Parent);
        Assert.True(rig.Victim.IsActiveInWorld);
    }

    [Fact]
    public void RemoveComponent_WithAThrowingOnDisable_DetachesTheComponent_AndKeepsTheListConsistent()
    {
        var rig = new Rig("ListedB");
        rig.Enter();

        var exception = Record.Exception(() => rig.Victim.RemoveComponent(rig.ListedB));

        Assert.Null(exception);
        Assert.Equal([EvDisable, EvDetach], rig.Of(rig.ListedB));
        Assert.False(rig.ListedB.IsActiveInWorld);
        Assert.Null(rig.ListedB.Owner);
        Assert.DoesNotContain(rig.ListedB, rig.Victim.Components);
        Assert.Contains(rig.ListedA, rig.Victim.Components);
        Assert.Contains(rig.ListedC, rig.Victim.Components);
        Assert.Empty(rig.Of(rig.ListedA));
        Assert.True(rig.ListedA.IsActiveInWorld);
    }

    [Fact]
    public void ARootReplaced_WithAThrowingOnDisable_DisablesAndDetachesItsSceneChildren_AndTheNewRootIsActive()
    {
        var rig = new Rig("Root", "SceneChild");
        rig.Enter();
        var replacement = new ProbeScene(rig.Journal, "Replacement");

        var exception = Record.Exception(() => rig.Victim.RootComponent = replacement);

        Assert.Null(exception);
        foreach (var component in new EntityComponent[] { rig.Root, rig.SceneChild, rig.Grand })
        {
            Assert.Equal([EvDisable, EvDetach], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
            Assert.Null(component.Owner);
        }

        Assert.Same(replacement, rig.Victim.RootComponent);
        Assert.True(replacement.IsActiveInWorld);
        Assert.Contains(EvEnable, rig.Journal.Of("Replacement"));
    }

    [Fact]
    public void RemoveChildComponent_WithAThrowingOnDisable_DisablesAndDetachesTheWholeSubtree()
    {
        var rig = new Rig("SceneChild");
        rig.Enter();

        var exception = Record.Exception(() => rig.Root.RemoveChildComponent(rig.SceneChild));

        Assert.Null(exception);
        foreach (var component in new EntityComponent[] { rig.SceneChild, rig.Grand })
        {
            Assert.Equal([EvDisable, EvDetach], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
            Assert.Null(component.Owner);
        }

        Assert.DoesNotContain(rig.SceneChild, rig.Root.Children);
        Assert.Empty(rig.Of(rig.Root));
        Assert.True(rig.Root.IsActiveInWorld);
    }

    [Fact]
    public void AToggleOfIsEnabled_GoesToItsEnd_AndTheFirstExceptionGoesUpToTheCaller()
    {
        // Order of the deactivation: the child entity, then the list from the end (ListedB throws), then the root tree
        // from the deepest (Root throws last). The first exception goes up, the second is logged.
        var rig = new Rig("ListedB", "Root");
        rig.Enter();

        var exception = Assert.Throws<InvalidOperationException>(() => rig.Victim.IsEnabled = false);

        Assert.Equal("OnDisable failed: ListedB", exception.Message);
        foreach (var component in rig.All)
        {
            Assert.Equal([EvDisable], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
        }

        Assert.False(rig.Victim.IsActiveInWorld);
        Assert.False(rig.ChildEntity.IsActiveInWorld);
    }

    [Fact]
    public void AnExitAfterAThrowingToggle_DoesNotLeaveAComponentActive_NorGiveASecondOnDisable()
    {
        var rig = new Rig("ListedC");
        rig.Enter();
        Assert.Throws<InvalidOperationException>(() => rig.Victim.IsEnabled = false);

        EditorWorldEditingService.RemoveEntity(rig.World, rig.Victim);

        foreach (var component in rig.All)
        {
            Assert.Equal([EvDisable, EvDetach], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
        }
    }

    [Fact]
    public void ReEnablingAfterAThrowingToggle_RaisesOnEnableOnEveryComponent_InStrictAlternation()
    {
        var rig = new Rig("ListedB");
        rig.Enter();
        Assert.Throws<InvalidOperationException>(() => rig.Victim.IsEnabled = false);

        rig.Victim.IsEnabled = true;

        foreach (var component in rig.All)
        {
            Assert.Equal([EvDisable, EvEnable], rig.Of(component));
            Assert.True(component.IsActiveInWorld);
        }
    }

    [Fact]
    public void ADisabledEntityThatLeaves_GivesNoSecondOnDisable_EvenWhenItsOnDisableThrew()
    {
        var rig = new Rig("ListedB");
        rig.Enter();
        Assert.Throws<InvalidOperationException>(() => rig.Victim.IsEnabled = false);
        rig.Journal.Clear();

        var exception = Record.Exception(() => rig.World.ClearEntities());

        Assert.Null(exception);
        foreach (var component in rig.All)
        {
            Assert.Equal([EvDetach], rig.Of(component));
        }
    }

    private static void AssertEveryComponentDisabledThenDetached(Rig rig, IEnumerable<EntityComponent> components)
    {
        foreach (var component in components)
        {
            Assert.Equal([EvDisable, EvDetach], rig.Of(component));
            Assert.False(component.IsActiveInWorld);
        }

        // Every OnDisable of the exit comes before any Detach: the exit is a pass of disabling, then a pass of detaching.
        var lastDisable = rig.Journal.Events.FindLastIndex(e => e.EndsWith(":" + EvDisable, StringComparison.Ordinal));
        var firstDetach = rig.Journal.Events.FindIndex(e => e.EndsWith(":" + EvDetach, StringComparison.Ordinal));
        Assert.True(lastDisable < firstDetach, string.Join(", ", rig.Journal.Events));
    }
}
