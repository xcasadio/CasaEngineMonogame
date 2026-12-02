#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is exercised on purpose (obsolete since ADR-0257)
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0255, task B2: the engine keeps the state of an entity (phase, inherited flags, activity) on every path and
/// raises <c>OnEnable</c> and <c>OnDisable</c> on every component, scene component or not, in strict alternation. The
/// tests place a journaling component at the places a component can be (the root component, a scene child of the root,
/// a scene component and a plain component of the entity's list, the root, a scene child and a plain component of a child
/// entity) and read what each one receives, in order, on the model of <see cref="EntityLeavesWorldDetachTests"/>.
/// </summary>
public class ComponentActivityLifecycleTests
{
    private const string EvAttach = "Attach";
    private const string EvInitialize = "Initialize";
    private const string EvEnter = "InitializeWithWorld";
    private const string EvEnable = "OnEnable";
    private const string EvDisable = "OnDisable";
    private const string EvDetach = "Detach";
    private const string EvLegacy = "OnEnabledValueChange";

    // ---- the journaling components ----

    internal sealed class Journal
    {
        public List<string> Events { get; } = [];

        /// <summary>Whether the legacy <c>OnEnabledValueChange</c> is journaled too (only the order test wants it).</summary>
        public bool LogLegacy { get; set; }

        public void Add(string label, string callback) => Events.Add($"{label}:{callback}");

        public void Clear() => Events.Clear();

        public List<string> Of(string label)
        {
            var prefix = label + ":";
            return Events.Where(e => e.StartsWith(prefix, StringComparison.Ordinal)).Select(e => e[prefix.Length..]).ToList();
        }
    }

    /// <summary>What a journaling component knows, shared by the scene and the plain one.</summary>
    internal sealed class Probe
    {
        public Probe(Journal journal, string label)
        {
            Journal = journal;
            Label = label;
        }

        public Journal Journal { get; }
        public string Label { get; }
        public bool ThrowOnEntry { get; set; }
        public bool ThrowOnEnable { get; set; }
        public bool ThrowOnDisable { get; set; }

        /// <summary>Runs at the start of <c>InitializeWithWorld</c>, before the base call of a scene component.</summary>
        public Action<EntityComponent>? DuringEntry { get; set; }

        /// <summary>Runs at the end of <c>InitializeWithWorld</c>, after the base call of a scene component.</summary>
        public Action<EntityComponent>? DuringEntryAfterBase { get; set; }

        /// <summary>What the component saw when each callback ran: phase of the owner / its own activity / activity of the owner.</summary>
        public Dictionary<string, string> Seen { get; } = [];

        public int Enables { get; set; }
        public int Disables { get; set; }

        public void Record(string callback, EntityComponent component)
        {
            Journal.Add(Label, callback);
            Seen[callback] = $"{component.Owner?.WorldPhase}/{component.IsActiveInWorld}/{component.Owner?.IsActiveInWorld}";
        }
    }

    internal sealed class ProbeScene : TransformComponent
    {
        public ProbeScene(Journal journal, string label)
        {
            Probe = new Probe(journal, label);
        }

        public Probe Probe { get; }

        public override void Attach(Entity actor)
        {
            Probe.Record(EvAttach, this);
            base.Attach(actor);
        }

        protected override void InitializePrivate()
        {
            Probe.Record(EvInitialize, this);
            base.InitializePrivate();
        }

        public override void InitializeWithWorld(World world)
        {
            Probe.Record(EvEnter, this);
            Probe.DuringEntry?.Invoke(this);
            base.InitializeWithWorld(world);
            Probe.DuringEntryAfterBase?.Invoke(this);

            if (Probe.ThrowOnEntry)
            {
                throw new InvalidOperationException("InitializeWithWorld failed: " + Probe.Label);
            }
        }

        protected override void OnEnable()
        {
            Probe.Record(EvEnable, this);
            Probe.Enables++;
            if (Probe.ThrowOnEnable)
            {
                throw new InvalidOperationException("OnEnable failed: " + Probe.Label);
            }
        }

        protected override void OnDisable()
        {
            Probe.Record(EvDisable, this);
            Probe.Disables++;
            if (Probe.ThrowOnDisable)
            {
                throw new InvalidOperationException("OnDisable failed: " + Probe.Label);
            }
        }

        public override void Detach()
        {
            Probe.Record(EvDetach, this);
            base.Detach();
        }

        public override void OnEnabledValueChange()
        {
            if (Probe.Journal.LogLegacy)
            {
                Probe.Record(EvLegacy, this);
            }

            base.OnEnabledValueChange();
        }
    }

    internal sealed class ProbeComponent : EntityComponent
    {
        public ProbeComponent(Journal journal, string label)
        {
            Probe = new Probe(journal, label);
        }

        public Probe Probe { get; }

        public override void Attach(Entity actor)
        {
            Probe.Record(EvAttach, this);
            base.Attach(actor);
        }

        protected override void InitializePrivate()
        {
            Probe.Record(EvInitialize, this);
            base.InitializePrivate();
        }

        public override void InitializeWithWorld(World world)
        {
            Probe.Record(EvEnter, this);
            Probe.DuringEntry?.Invoke(this);
            base.InitializeWithWorld(world);
            Probe.DuringEntryAfterBase?.Invoke(this);

            if (Probe.ThrowOnEntry)
            {
                throw new InvalidOperationException("InitializeWithWorld failed: " + Probe.Label);
            }
        }

        protected override void OnEnable()
        {
            Probe.Record(EvEnable, this);
            Probe.Enables++;
            if (Probe.ThrowOnEnable)
            {
                throw new InvalidOperationException("OnEnable failed: " + Probe.Label);
            }
        }

        protected override void OnDisable()
        {
            Probe.Record(EvDisable, this);
            Probe.Disables++;
            if (Probe.ThrowOnDisable)
            {
                throw new InvalidOperationException("OnDisable failed: " + Probe.Label);
            }
        }

        public override void Detach()
        {
            Probe.Record(EvDetach, this);
            base.Detach();
        }

        public override EntityComponent Clone() => new ProbeComponent(Probe.Journal, Probe.Label);
    }

    // ---- the tree ----

    private static readonly string[] EntryOrder = ["Root", "SceneChild", "ListedScene", "ListedPlain", "ChildRoot", "ChildSceneChild", "ChildListed"];
    private static readonly string[] ExitOrder = ["ChildListed", "ChildSceneChild", "ChildRoot", "ListedPlain", "ListedScene", "SceneChild", "Root"];
    private static readonly string[] ParentEntry = ["Root", "SceneChild", "ListedScene", "ListedPlain"];
    private static readonly string[] ChildEntry = ["ChildRoot", "ChildSceneChild", "ChildListed"];
    private static readonly string[] ChildExit = ["ChildListed", "ChildSceneChild", "ChildRoot"];

    public enum EntryPath
    {
        /// <summary><c>World.AddEntity</c> then <c>World.Update</c>: the queue.</summary>
        Queue,

        /// <summary>The editor's immediate entry.</summary>
        Immediate,

        /// <summary><c>AddChild</c> on an entity of the world.</summary>
        AsChild,
    }

    public static TheoryData<EntryPath> AllEntryPaths => new() { EntryPath.Queue, EntryPath.Immediate, EntryPath.AsChild };

    internal sealed class Tree
    {
        public Journal Journal { get; } = new();
        public World World = null!;
        public Entity Host = null!;
        public Entity Parent = null!;
        public Entity Child = null!;
        public ProbeComponent HostListed = null!;
        public ProbeScene Root = null!;
        public ProbeScene SceneChild = null!;
        public ProbeScene ListedScene = null!;
        public ProbeComponent ListedPlain = null!;
        public ProbeScene ChildRoot = null!;
        public ProbeScene ChildSceneChild = null!;
        public ProbeComponent ChildListed = null!;

        public EntityComponent[] All => [Root, SceneChild, ListedScene, ListedPlain, ChildRoot, ChildSceneChild, ChildListed];

        public EntityComponent[] ParentGroup => [Root, SceneChild, ListedScene, ListedPlain];

        public EntityComponent[] ChildGroup => [ChildRoot, ChildSceneChild, ChildListed];

        public List<string> Of(string label) => Journal.Of(label);

        public Probe ProbeOf(EntityComponent component) => component switch
        {
            ProbeScene scene => scene.Probe,
            ProbeComponent plain => plain.Probe,
            _ => throw new ArgumentException("not a probe"),
        };
    }

    /// <summary>A parent entity (root and scene child, a scene component and a plain component in its list) with a child
    /// entity (root and scene child, a plain component), and a host entity of its own with one plain component. Nothing has
    /// entered a world.</summary>
    private static Tree BuildTree(World? world = null)
    {
        var tree = new Tree { World = world ?? EntityLeavesWorldDetachTests.CreateWorld() };
        var journal = tree.Journal;

        tree.Root = new ProbeScene(journal, "Root");
        tree.SceneChild = new ProbeScene(journal, "SceneChild");
        tree.ListedScene = new ProbeScene(journal, "ListedScene");
        tree.ListedPlain = new ProbeComponent(journal, "ListedPlain");
        tree.ChildRoot = new ProbeScene(journal, "ChildRoot");
        tree.ChildSceneChild = new ProbeScene(journal, "ChildSceneChild");
        tree.ChildListed = new ProbeComponent(journal, "ChildListed");
        tree.HostListed = new ProbeComponent(journal, "HostListed");

        tree.Root.AddChildComponent(tree.SceneChild);
        tree.Parent = new Entity { Name = "Parent", RootComponent = tree.Root };
        tree.Parent.AddComponent(tree.ListedScene);
        tree.Parent.AddComponent(tree.ListedPlain);

        tree.ChildRoot.AddChildComponent(tree.ChildSceneChild);
        tree.Child = new Entity { Name = "Child", RootComponent = tree.ChildRoot };
        tree.Child.AddComponent(tree.ChildListed);
        tree.Parent.AddChild(tree.Child);

        tree.Host = new Entity { Name = "Host" };
        tree.Host.AddComponent(tree.HostListed);
        return tree;
    }

    private static void EnterWorldImmediately(World world, Entity entity)
    {
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
    }

    /// <summary>Makes <paramref name="tree"/>'s parent entity enter its world by <paramref name="path"/>. For
    /// <see cref="EntryPath.AsChild"/> the host enters first (immediately), and the journal is cleared of its entry.</summary>
    private static void EnterTree(Tree tree, EntryPath path)
    {
        switch (path)
        {
            case EntryPath.Queue:
                tree.World.AddEntity(tree.Parent);
                tree.World.Update(1f / 60f);
                break;
            case EntryPath.Immediate:
                EnterWorldImmediately(tree.World, tree.Parent);
                break;
            case EntryPath.AsChild:
                EnterWorldImmediately(tree.World, tree.Host);
                tree.Journal.Clear();
                tree.Host.AddChild(tree.Parent);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(path));
        }
    }

    /// <summary>The tree under the host, entered: the host, then the parent as its child (the grandparent case).</summary>
    private static Tree EnteredUnderHost()
    {
        var tree = BuildTree();
        EnterTree(tree, EntryPath.AsChild);
        tree.Journal.Clear();
        return tree;
    }

    private static Tree EnteredImmediately()
    {
        var tree = BuildTree();
        EnterTree(tree, EntryPath.Immediate);
        tree.Journal.Clear();
        return tree;
    }

    private static List<string> Events(string callback, IEnumerable<string> labels) => labels.Select(l => $"{l}:{callback}").ToList();

    private static List<string> Join(params IEnumerable<string>[] parts) => parts.SelectMany(p => p).ToList();

    private static void AssertActivity(Tree tree, bool parentGroup, bool childGroup)
    {
        foreach (var component in tree.ParentGroup)
        {
            Assert.Equal(parentGroup, component.IsActiveInWorld);
        }

        foreach (var component in tree.ChildGroup)
        {
            Assert.Equal(childGroup, component.IsActiveInWorld);
        }

        Assert.Equal(parentGroup, tree.Parent.IsActiveInWorld);
        Assert.Equal(childGroup, tree.Child.IsActiveInWorld);
    }

    /// <summary>The two callbacks alternate for every component, and the last one agrees with <c>IsActiveInWorld</c>. A
    /// journal that holds the whole history (<paramref name="completeHistory"/>) must also start with <c>OnEnable</c>: a
    /// component begins inactive.</summary>
    private static void AssertStrictAlternation(Tree tree, bool completeHistory = false)
    {
        foreach (var component in tree.All)
        {
            var probe = tree.ProbeOf(component);
            var activity = tree.Of(probe.Label).Where(e => e is EvEnable or EvDisable).ToList();
            for (var i = 1; i < activity.Count; i++)
            {
                Assert.NotEqual(activity[i - 1], activity[i]);
            }

            if (activity.Count == 0)
            {
                continue;
            }

            if (completeHistory)
            {
                Assert.Equal(EvEnable, activity[0]);
            }

            Assert.Equal(activity[^1] == EvEnable, component.IsActiveInWorld);
        }
    }

    // ================= state before and after the world =================

    [Fact]
    public void AFreshEntityOutsideAnyWorld_ReadsItsOwnFlagsAndIsNotActive()
    {
        var entity = new Entity { Name = "Entity" };

        Assert.True(entity.IsEnabledInHierarchy);
        Assert.True(entity.IsVisibleInHierarchy);
        Assert.False(entity.IsActiveInWorld);
        Assert.Equal(EntityWorldPhase.OutsideWorld, entity.WorldPhase);

        entity.IsEnabled = false;
        entity.IsVisible = false;

        Assert.False(entity.IsEnabledInHierarchy);
        Assert.False(entity.IsVisibleInHierarchy);
        Assert.False(entity.IsActiveInWorld);
    }

    [Fact]
    public void ANewComponentIsNotActive_AndBuildingTheTreeRaisesNothing()
    {
        var tree = BuildTree();

        Assert.All(tree.All, c => Assert.False(c.IsActiveInWorld));
        Assert.DoesNotContain(tree.Journal.Events, e => e.EndsWith(":" + EvEnable) || e.EndsWith(":" + EvDisable));
    }

    // ================= entry =================

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void Entry_JournalIsInitializeThenEnterThenEnable_ParentFirst(EntryPath path)
    {
        var tree = BuildTree();
        tree.Journal.Clear();

        EnterTree(tree, path);

        Assert.Equal(
            Join(Events(EvInitialize, EntryOrder), Events(EvEnter, EntryOrder), Events(EvEnable, EntryOrder)),
            tree.Journal.Events);
        AssertActivity(tree, true, true);
        AssertStrictAlternation(tree, completeHistory: true);
    }

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void Entry_TheComponentSeesTheStateItIsToldAbout(EntryPath path)
    {
        var tree = BuildTree();

        EnterTree(tree, path);

        foreach (var component in tree.All)
        {
            var probe = tree.ProbeOf(component);
            Assert.Equal("Entering/False/False", probe.Seen[EvEnter]);
            Assert.Equal("Entered/True/True", probe.Seen[EvEnable]);
        }

        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);
        Assert.Equal(EntityWorldPhase.Entered, tree.Child.WorldPhase);
    }

    [Fact]
    public void ATreeWaitingInTheQueue_IsNotEnteredNorActiveUntilTheWorldUpdates()
    {
        var tree = BuildTree();
        tree.Journal.Clear();

        tree.World.AddEntity(tree.Parent);

        Assert.Empty(tree.Journal.Events);
        Assert.Equal(EntityWorldPhase.OutsideWorld, tree.Parent.WorldPhase);
        Assert.False(tree.Parent.IsActiveInWorld);

        tree.World.Update(1f / 60f);

        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);
        Assert.True(tree.Parent.IsActiveInWorld);
    }

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void ADisabledEntityEntering_GetsNoOnEnable_UntilItIsEnabled(EntryPath path)
    {
        var tree = BuildTree();
        tree.Parent.IsEnabled = false;
        tree.Journal.Clear();

        EnterTree(tree, path);

        Assert.Equal(
            Join(Events(EvInitialize, EntryOrder), Events(EvEnter, EntryOrder)),
            tree.Journal.Events);
        AssertActivity(tree, false, false);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);

        tree.Journal.Clear();
        tree.Parent.IsEnabled = true;

        Assert.Equal(Events(EvEnable, EntryOrder), tree.Journal.Events);
        AssertActivity(tree, true, true);
    }

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void AnEnabledParentWithADisabledChildEntering_ActivatesOnlyTheParentGroup(EntryPath path)
    {
        var tree = BuildTree();
        tree.Child.IsEnabled = false;
        tree.Journal.Clear();

        EnterTree(tree, path);

        Assert.Equal(Events(EvEnable, ParentEntry), tree.Journal.Events.Where(e => e.EndsWith(":" + EvEnable)).ToList());
        AssertActivity(tree, true, false);

        tree.Journal.Clear();
        tree.Child.IsEnabled = true;

        Assert.Equal(Events(EvEnable, ChildEntry), tree.Journal.Events);
        AssertActivity(tree, true, true);
    }

    [Fact]
    public void ADisabledParentWithAnEnabledChildEntering_ActivatesNothing_ThenTheWholeTreeWhenEnabled()
    {
        var tree = BuildTree();
        tree.Parent.IsEnabled = false;
        EnterTree(tree, EntryPath.Immediate);

        Assert.True(tree.Child.IsEnabled);
        Assert.False(tree.Child.IsEnabledInHierarchy);
        AssertActivity(tree, false, false);
        Assert.DoesNotContain(tree.Journal.Events, e => e.EndsWith(":" + EvEnable));

        tree.Parent.IsEnabled = true;

        Assert.Equal(Events(EvEnable, EntryOrder), tree.Journal.Events.Where(e => e.EndsWith(":" + EvEnable)).ToList());
        AssertActivity(tree, true, true);
    }

    [Fact]
    public void AnEntityInitializedWithAWorldButNeverEntered_NeverBecomesActive()
    {
        // The limit of ADR-0255: World.CreateDefaultCamera and the editor's camera entities are initialized with a world
        // and never listed, so they never enter.
        var tree = BuildTree();
        tree.Journal.Clear();
        tree.Parent.Initialize();

        tree.Parent.InitializeWithWorld(tree.World);

        Assert.Equal(EntityWorldPhase.Entering, tree.Parent.WorldPhase);
        Assert.False(tree.Parent.IsActiveInWorld);
        Assert.All(tree.All, c => Assert.False(c.IsActiveInWorld));
        Assert.DoesNotContain(tree.Journal.Events, e => e.EndsWith(":" + EvEnable));
        Assert.Equal(Events(EvEnter, EntryOrder), tree.Journal.Events.Where(e => e.EndsWith(":" + EvEnter)).ToList());
    }

    [Fact]
    public void AComponentDetachedBeforeTheFirstEntry_IsAttachedBeforeItIsInitialized()
    {
        var tree = BuildTree();
        tree.ListedPlain.Detach();
        Assert.Null(tree.ListedPlain.Owner);
        tree.Journal.Clear();

        EnterTree(tree, EntryPath.Immediate);

        var events = tree.Of("ListedPlain");
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], events);
        Assert.StartsWith("OutsideWorld", tree.ListedPlain.Probe.Seen[EvInitialize]);
        Assert.Same(tree.Parent, tree.ListedPlain.Owner);
    }

    // ================= a component added while the entity enters =================

    private static (Tree Tree, ProbeScene AddedScene, ProbeComponent AddedPlain) TreeWithComponentsAddedDuringEntry(bool sceneAddsBeforeBase)
    {
        var tree = BuildTree();
        var sceneAdder = new ProbeScene(tree.Journal, "SceneAdder");
        var listAdder = new ProbeComponent(tree.Journal, "ListAdder");
        var addedScene = new ProbeScene(tree.Journal, "AddedScene");
        var addedPlain = new ProbeComponent(tree.Journal, "AddedPlain");

        Action<EntityComponent> addScene = c => ((SceneComponent)c).AddChildComponent(addedScene);
        if (sceneAddsBeforeBase)
        {
            sceneAdder.Probe.DuringEntry = addScene;
        }
        else
        {
            sceneAdder.Probe.DuringEntryAfterBase = addScene;
        }

        listAdder.Probe.DuringEntry = c => c.Owner!.AddComponent(addedPlain);
        tree.Parent.AddComponent(sceneAdder);
        tree.Parent.AddComponent(listAdder);
        tree.Journal.Clear();
        return (tree, addedScene, addedPlain);
    }

    [Theory]
    [InlineData(EntryPath.Queue, true)]
    [InlineData(EntryPath.Queue, false)]
    [InlineData(EntryPath.Immediate, true)]
    [InlineData(EntryPath.Immediate, false)]
    [InlineData(EntryPath.AsChild, true)]
    [InlineData(EntryPath.AsChild, false)]
    public void AComponentAddedByAnotherDuringItsInitializeWithWorld_IsInitializedEnteredAndEnabledOnce(EntryPath path, bool sceneAddsBeforeBase)
    {
        var (tree, addedScene, addedPlain) = TreeWithComponentsAddedDuringEntry(sceneAddsBeforeBase);

        EnterTree(tree, path);

        // No manual call anywhere: Initialize, InitializeWithWorld (once, though the cascade reaches the component again
        // after it was attached), then OnEnable (once, from the end-of-entry pass).
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("AddedScene"));
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("AddedPlain"));
        Assert.Equal([EvInitialize, EvEnter, EvEnable], tree.Of("SceneAdder"));
        Assert.Equal([EvInitialize, EvEnter, EvEnable], tree.Of("ListAdder"));
        Assert.True(addedScene.IsActiveInWorld);
        Assert.True(addedPlain.IsActiveInWorld);
        Assert.Equal("Entering/False/False", addedScene.Probe.Seen[EvEnter]);
        Assert.Equal("Entered/True/True", addedPlain.Probe.Seen[EvEnable]);
    }

    [Fact]
    public void AComponentAddedByAnotherDuringTheEntry_IsEnteredAgainByARealReEntry()
    {
        var (tree, addedScene, addedPlain) = TreeWithComponentsAddedDuringEntry(sceneAddsBeforeBase: false);
        // The adders add only once: the second entry brings back what is attached.
        EnterTree(tree, EntryPath.Immediate);
        foreach (var component in tree.Parent.Components.OfType<ProbeComponent>())
        {
            component.Probe.DuringEntry = null;
        }

        foreach (var component in tree.Parent.Components.OfType<ProbeScene>())
        {
            component.Probe.DuringEntryAfterBase = null;
        }

        tree.Journal.Clear();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);
        EditorWorldEditingService.AddEntity(tree.World, tree.Parent);

        Assert.Equal([EvDisable, EvDetach, EvAttach, EvEnter, EvEnable], tree.Of("AddedScene"));
        Assert.Equal([EvDisable, EvDetach, EvAttach, EvEnter, EvEnable], tree.Of("AddedPlain"));
        Assert.True(addedScene.IsActiveInWorld);
        Assert.True(addedPlain.IsActiveInWorld);
    }

    // ================= exits =================

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void DestroyThenUpdate_RaisesOnDisableChildrenFirstAtDestroy_ThenDetachesAtTheRemoval(EntryPath path)
    {
        var tree = BuildTree();
        EnterTree(tree, path);
        tree.Journal.Clear();

        tree.Parent.Destroy();

        // The legacy notification and the OnDisable cascade happen in Destroy, children first.
        Assert.Equal(Events(EvDisable, ExitOrder), tree.Journal.Events);
        AssertActivity(tree, false, false);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);

        tree.Journal.Clear();
        // The update removes the destroyed entity: from the list, or from its host as a destroyed child.
        tree.World.Update(1f / 60f);

        Assert.Equal(Events(EvDetach, EntryOrder), tree.Journal.Events);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Parent.WorldPhase);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Child.WorldPhase);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void DestroyThenUpdate_TheComponentSeesItselfInactiveInOnDisable()
    {
        var tree = EnteredImmediately();

        tree.Parent.Destroy();

        foreach (var component in tree.All)
        {
            Assert.Equal("Entered/False/False", tree.ProbeOf(component).Seen[EvDisable]);
        }
    }

    [Fact]
    public void RemoveEntityImmediate_RaisesOnDisableBeforeDetach_ChildrenFirst()
    {
        var tree = EnteredImmediately();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDetach, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, false, false);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void ClearEntities_RaisesOnDisableBeforeDetachOnce_AndAnotherClearRaisesNothing()
    {
        var tree = EnteredImmediately();

        tree.World.ClearEntities();

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDetach, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, false, false);

        tree.Journal.Clear();
        tree.World.ClearEntities();
        tree.World.Update(1f / 60f);

        Assert.Empty(tree.Journal.Events);
    }

    [Fact]
    public void Clear_RaisesOnDisableBeforeDetachOnce_AndAnEntityStillInTheQueueGetsNothing()
    {
        var tree = BuildTree(new World { Name = "ClearWorld" });
        EnterWorldImmediately(tree.World, tree.Parent);
        var queued = new Entity { Name = "Queued" };
        var queuedComponent = new ProbeComponent(tree.Journal, "Queued");
        queued.AddComponent(queuedComponent);
        tree.World.AddEntity(queued);
        tree.Journal.Clear();

        tree.World.Clear();
        tree.World.Clear();

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDetach, EntryOrder)), tree.Journal.Events);
        AssertStrictAlternation(tree);
    }

    private static CasaEngineGame CreateGame(World currentWorld)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var gameManager = new GameManager(null);
        gameManager.SetWorldToLoad(currentWorld);
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, gameManager);
        return game;
    }

    [Fact]
    public void ClosingTheGame_RaisesOnDisableBeforeDetachOnce()
    {
        var tree = BuildTree(new World { Name = "GameCloseWorld" });
        EnterWorldImmediately(tree.World, tree.Parent);
        tree.Journal.Clear();
        var game = CreateGame(tree.World);

        var unloadContent = typeof(CasaEngineGame).GetMethod("UnloadContent", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.NotNull(unloadContent);
        unloadContent!.Invoke(game, null);

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDetach, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, false, false);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void RemoveChild_OfAnActiveChild_RaisesOneOnDisablePairAtItsExit_ThenDetaches()
    {
        var tree = EnteredImmediately();

        tree.Parent.RemoveChild(tree.Child);

        Assert.Equal(Join(Events(EvDisable, ChildExit), Events(EvDetach, ChildEntry)), tree.Journal.Events);
        AssertActivity(tree, true, false);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Child.WorldPhase);
        foreach (var component in tree.ChildGroup)
        {
            Assert.Equal("Leaving/False/False", tree.ProbeOf(component).Seen[EvDisable]);
        }

        // The caches follow the loss of the parent.
        Assert.Null(tree.Child.Parent);
        Assert.True(tree.Child.IsEnabledInHierarchy);
        AssertStrictAlternation(tree);
    }

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void DestroyOfAChildThenUpdate_RaisesOnDisableAtDestroy_ThenDetachesAtTheRemoval(EntryPath path)
    {
        var tree = BuildTree();
        EnterTree(tree, path);
        tree.Journal.Clear();

        tree.Child.Destroy();

        Assert.Equal(Events(EvDisable, ChildExit), tree.Journal.Events);
        AssertActivity(tree, true, false);

        tree.Journal.Clear();
        tree.World.Update(1f / 60f);

        Assert.Equal(Events(EvDetach, ChildEntry), tree.Journal.Events);
        Assert.DoesNotContain(tree.Child, tree.Parent.Children);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void ADisabledEntityThatLeaves_GetsNoSecondOnDisable_AndOnlyDetach()
    {
        var tree = EnteredImmediately();
        tree.Parent.IsEnabled = false;
        tree.Journal.Clear();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);

        Assert.Equal(Events(EvDetach, EntryOrder), tree.Journal.Events);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void ADisabledThenDestroyedEntity_GetsOnDisableOnceAtTheDisabling_AndNothingAtDestroy()
    {
        var tree = EnteredImmediately();

        tree.Parent.IsEnabled = false;
        Assert.Equal(Events(EvDisable, ExitOrder), tree.Journal.Events);

        tree.Journal.Clear();
        tree.Parent.Destroy();
        Assert.Empty(tree.Journal.Events);

        tree.World.Update(1f / 60f);
        Assert.Equal(Events(EvDetach, EntryOrder), tree.Journal.Events);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void DestroyThenReActivateBeforeTheRemoval_PairsOnDisableAndOnEnable_AndTheEntityStays()
    {
        var tree = EnteredImmediately();

        tree.Parent.Destroy();
        tree.Parent.ReActivate();

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvEnable, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, true, true);

        tree.Journal.Clear();
        tree.World.Update(1f / 60f);

        Assert.Empty(tree.Journal.Events);
        Assert.Contains(tree.Parent, tree.World.Entities);
        AssertStrictAlternation(tree);
    }

    // ================= activation: self, parent, grandparent =================

    [Fact]
    public void DisablingTheParentEntity_RaisesOnDisableOnItsComponentsAndThoseOfItsChildren_ChildrenFirst()
    {
        var tree = EnteredImmediately();

        tree.Parent.IsEnabled = false;

        Assert.Equal(Events(EvDisable, ExitOrder), tree.Journal.Events);
        AssertActivity(tree, false, false);
        Assert.False(tree.Parent.IsEnabledInHierarchy);
        Assert.False(tree.Child.IsEnabledInHierarchy);
        Assert.True(tree.Child.IsEnabled);

        tree.Journal.Clear();
        tree.Parent.IsEnabled = true;

        Assert.Equal(Events(EvEnable, EntryOrder), tree.Journal.Events);
        AssertActivity(tree, true, true);
        Assert.True(tree.Child.IsEnabledInHierarchy);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void DisablingTheChildEntity_TouchesOnlyItsOwnComponents()
    {
        var tree = EnteredImmediately();

        tree.Child.IsEnabled = false;

        Assert.Equal(Events(EvDisable, ChildExit), tree.Journal.Events);
        AssertActivity(tree, true, false);
        Assert.True(tree.Parent.IsEnabledInHierarchy);
        Assert.False(tree.Child.IsEnabledInHierarchy);

        tree.Journal.Clear();
        tree.Child.IsEnabled = true;

        Assert.Equal(Events(EvEnable, ChildEntry), tree.Journal.Events);
        AssertActivity(tree, true, true);
    }

    [Fact]
    public void DisablingTheGrandparent_ReachesEveryComponentBelow_AndEnablingBringsThemBackParentFirst()
    {
        var tree = EnteredUnderHost();

        tree.Host.IsEnabled = false;

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDisable, ["HostListed"])), tree.Journal.Events);
        AssertActivity(tree, false, false);
        Assert.False(tree.Host.IsActiveInWorld);
        Assert.False(tree.Parent.IsEnabledInHierarchy);
        Assert.False(tree.Child.IsEnabledInHierarchy);
        Assert.False(tree.HostListed.IsActiveInWorld);

        tree.Journal.Clear();
        tree.Host.IsEnabled = true;

        Assert.Equal(Join(Events(EvEnable, ["HostListed"]), Events(EvEnable, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, true, true);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void ADescendantThatWasDisabledItself_StaysInactiveWhenItsAncestorsComeBack()
    {
        var tree = EnteredUnderHost();
        tree.Host.IsEnabled = false;
        tree.Journal.Clear();

        // Already inactive through the host: its own flag changes nothing visible, only the cache of the flag itself.
        tree.Child.IsEnabled = false;
        Assert.Empty(tree.Journal.Events);

        tree.Host.IsEnabled = true;

        Assert.Equal(Join(Events(EvEnable, ["HostListed"]), Events(EvEnable, ParentEntry)), tree.Journal.Events);
        AssertActivity(tree, true, false);
        Assert.False(tree.Child.IsEnabledInHierarchy);

        tree.Journal.Clear();
        tree.Child.IsEnabled = true;

        Assert.Equal(Events(EvEnable, ChildEntry), tree.Journal.Events);
    }

    [Fact]
    public void AssigningTheSameValueToIsEnabled_RaisesNothing_AndChangesNoCache()
    {
        var tree = EnteredImmediately();

        tree.Parent.IsEnabled = true;
        tree.Child.IsEnabled = true;
        tree.Parent.IsVisible = true;

        Assert.Empty(tree.Journal.Events);
        AssertActivity(tree, true, true);
    }

    [Fact]
    public void IsEnabledAndIsVisible_AreIndependent_VisibilityNeverDeactivates()
    {
        var tree = EnteredImmediately();

        tree.Parent.IsVisible = false;

        Assert.Empty(tree.Journal.Events);
        AssertActivity(tree, true, true);
        Assert.False(tree.Parent.IsVisibleInHierarchy);
        Assert.False(tree.Child.IsVisibleInHierarchy);
        Assert.True(tree.Child.IsVisible);
        Assert.True(tree.Parent.IsEnabledInHierarchy);

        tree.Parent.IsVisible = true;

        Assert.Empty(tree.Journal.Events);
        Assert.True(tree.Child.IsVisibleInHierarchy);
    }

    [Fact]
    public void TheLegacyNotificationComesBeforeOnEnableAndOnDisable()
    {
        var tree = EnteredImmediately();
        tree.Journal.LogLegacy = true;

        tree.Parent.IsEnabled = false;
        var events = tree.Journal.Events;
        var lastLegacy = events.FindLastIndex(e => e.EndsWith(":" + EvLegacy));
        var firstDisable = events.FindIndex(e => e.EndsWith(":" + EvDisable));
        Assert.True(lastLegacy >= 0);
        Assert.True(lastLegacy < firstDisable, string.Join(", ", events));

        tree.Journal.Clear();
        tree.Parent.IsEnabled = true;
        events = tree.Journal.Events;
        lastLegacy = events.FindLastIndex(e => e.EndsWith(":" + EvLegacy));
        var firstEnable = events.FindIndex(e => e.EndsWith(":" + EvEnable));
        Assert.True(lastLegacy >= 0);
        Assert.True(lastLegacy < firstEnable, string.Join(", ", events));
    }

    [Fact]
    public void ANonSceneComponentOfTheList_NowGetsTheActivityCallbacks()
    {
        var tree = EnteredImmediately();

        tree.Parent.IsEnabled = false;
        tree.Parent.IsEnabled = true;

        Assert.Equal([EvDisable, EvEnable], tree.Of("ListedPlain"));
        Assert.Equal([EvDisable, EvEnable], tree.Of("ChildListed"));
    }

    // ================= inherited flags (caches) =================

    [Fact]
    public void TheInheritedFlags_AreExactAfterEveryChange_WithoutAnyWorld()
    {
        var a = new Entity { Name = "A" };
        var b = new Entity { Name = "B" };
        var c = new Entity { Name = "C" };
        a.AddChild(b);
        b.AddChild(c);
        AssertFlags((a, true, true), (b, true, true), (c, true, true));

        a.IsEnabled = false;
        AssertFlags((a, false, true), (b, false, true), (c, false, true));

        b.IsEnabled = false;
        a.IsEnabled = true;
        AssertFlags((a, true, true), (b, false, true), (c, false, true));

        b.IsEnabled = true;
        AssertFlags((a, true, true), (b, true, true), (c, true, true));

        a.IsVisible = false;
        AssertFlags((a, true, false), (b, true, false), (c, true, false));

        b.RemoveChild(c);
        AssertFlags((a, true, false), (b, true, false), (c, true, true));
        Assert.Null(c.Parent);

        a.RemoveChild(b);
        AssertFlags((a, true, false), (b, true, true), (c, true, true));

        b.IsEnabled = false;
        a.AddChild(b);
        AssertFlags((a, true, false), (b, false, false), (c, true, true));
        b.AddChild(c);
        AssertFlags((a, true, false), (b, false, false), (c, false, false));

        // A removal from a disabled parent: the child reads its own flag again.
        b.RemoveChild(c);
        AssertFlags((c, true, true));
    }

    private static void AssertFlags(params (Entity Entity, bool Enabled, bool Visible)[] expected)
    {
        foreach (var (entity, enabled, visible) in expected)
        {
            Assert.Equal(enabled, entity.IsEnabledInHierarchy);
            Assert.Equal(visible, entity.IsVisibleInHierarchy);
        }
    }

    [Fact]
    public void ACopyHasItsOwnInheritedFlags_AndItsClonedChildrenFollowTheCopy()
    {
        var original = new Entity { Name = "Original" };
        var child = new Entity { Name = "Child" };
        original.AddChild(child);
        original.IsEnabled = false;
        original.IsVisible = false;

        var copy = new Entity(original);

        Assert.False(copy.IsEnabledInHierarchy);
        Assert.False(copy.IsVisibleInHierarchy);
        var copiedChild = Assert.Single(copy.Children);
        Assert.NotSame(child, copiedChild);
        Assert.True(copiedChild.IsEnabled);
        Assert.False(copiedChild.IsEnabledInHierarchy);
        Assert.False(copiedChild.IsVisibleInHierarchy);
        Assert.Same(copy, copiedChild.Parent);
        Assert.Equal(EntityWorldPhase.OutsideWorld, copy.WorldPhase);
        Assert.False(copy.IsActiveInWorld);

        copy.IsEnabled = true;
        copy.IsVisible = true;

        Assert.True(copiedChild.IsEnabledInHierarchy);
        // The original is untouched.
        Assert.False(child.IsEnabledInHierarchy);
    }

    [Fact]
    public void AnEntityInTheWorld_FollowsItsFlagsAndItsParent_WhateverItsPhaseIs()
    {
        var tree = EnteredImmediately();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Parent.WorldPhase);
        tree.Journal.Clear();

        // Left the world (the removal destroyed the entity, so its flags are false): the caches still follow the flags,
        // and nothing is raised.
        Assert.False(tree.Child.IsEnabledInHierarchy);
        tree.Parent.IsEnabled = true;
        tree.Parent.IsVisible = true;
        Assert.True(tree.Child.IsEnabledInHierarchy);
        Assert.True(tree.Child.IsVisibleInHierarchy);
        tree.Child.IsEnabled = false;
        Assert.False(tree.Child.IsEnabledInHierarchy);
        tree.Child.IsEnabled = true;
        Assert.True(tree.Child.IsEnabledInHierarchy);
        tree.Parent.IsVisible = false;
        Assert.False(tree.Child.IsVisibleInHierarchy);
        Assert.Empty(tree.Journal.Events);
    }

    // ================= AddChild / RemoveChild: no stray pair =================

    [Fact]
    public void RemoveChild_FromADisabledParent_RaisesNoOnEnableNorOnDisable_OnlyDetach()
    {
        var tree = EnteredImmediately();
        tree.Parent.IsEnabled = false;
        tree.Journal.Clear();

        tree.Parent.RemoveChild(tree.Child);

        Assert.Equal(Events(EvDetach, ChildEntry), tree.Journal.Events);
        Assert.True(tree.Child.IsEnabledInHierarchy);
        Assert.False(tree.Child.IsActiveInWorld);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void AddChild_UnderADisabledParent_RaisesNoOnEnable_UntilTheParentIsEnabled()
    {
        var tree = BuildTree();
        EnterWorldImmediately(tree.World, tree.Parent);
        tree.Parent.RemoveChild(tree.Child);
        tree.Parent.IsEnabled = false;
        tree.Journal.Clear();

        tree.Parent.AddChild(tree.Child);

        // Attach (re-entry) and InitializeWithWorld, but no activity.
        Assert.Equal(Join(Events(EvAttach, ChildEntry), Events(EvEnter, ChildEntry)), tree.Journal.Events);
        Assert.False(tree.Child.IsEnabledInHierarchy);
        Assert.Equal(EntityWorldPhase.Entered, tree.Child.WorldPhase);
        AssertActivity(tree, false, false);

        tree.Journal.Clear();
        tree.Parent.IsEnabled = true;

        Assert.Equal(Events(EvEnable, EntryOrder), tree.Journal.Events);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void AddChild_UnderAnEnabledParent_RaisesOneOnEnableAfterInitializeWithWorld()
    {
        var tree = BuildTree();
        EnterWorldImmediately(tree.World, tree.Parent);
        tree.Parent.RemoveChild(tree.Child);
        tree.Journal.Clear();

        tree.Parent.AddChild(tree.Child);

        Assert.Equal(Join(Events(EvAttach, ChildEntry), Events(EvEnter, ChildEntry), Events(EvEnable, ChildEntry)), tree.Journal.Events);
        AssertActivity(tree, true, true);
    }

    // ================= a component added or removed on a live entity =================

    [Fact]
    public void AddComponent_OnAnActiveEntity_AttachesInitializesEntersThenEnables_AndRemoveComponentDisablesBeforeDetach()
    {
        var tree = EnteredImmediately();
        var added = new ProbeComponent(tree.Journal, "Added");

        tree.Parent.AddComponent(added);

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("Added"));
        Assert.True(added.IsActiveInWorld);

        tree.Parent.RemoveComponent(added);

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable, EvDisable, EvDetach], tree.Of("Added"));
        Assert.False(added.IsActiveInWorld);
    }

    [Fact]
    public void AddComponent_OfASceneComponentWithAChild_EnablesParentFirst_AndDisablesChildFirst()
    {
        var tree = EnteredImmediately();
        var scene = new ProbeScene(tree.Journal, "AddedScene");
        scene.AddChildComponent(new ProbeScene(tree.Journal, "AddedSceneChild"));
        tree.Journal.Clear();

        tree.Parent.AddComponent(scene);

        Assert.Equal(
            Join(["AddedScene:" + EvInitialize, "AddedSceneChild:" + EvInitialize],
                ["AddedScene:" + EvEnter, "AddedSceneChild:" + EvEnter],
                ["AddedScene:" + EvEnable, "AddedSceneChild:" + EvEnable]),
            tree.Journal.Events.Where(e => !e.EndsWith(":" + EvAttach)).ToList());

        tree.Journal.Clear();
        tree.Parent.RemoveComponent(scene);

        Assert.Equal(
            ["AddedSceneChild:" + EvDisable, "AddedScene:" + EvDisable, "AddedScene:" + EvDetach, "AddedSceneChild:" + EvDetach],
            tree.Journal.Events);
    }

    [Fact]
    public void AddChildComponent_OnAnActiveEntity_EntersThenEnables_AndRemoveChildComponentDisablesBeforeDetach()
    {
        var tree = EnteredImmediately();
        var added = new ProbeScene(tree.Journal, "AddedChild");

        tree.Root.AddChildComponent(added);

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("AddedChild"));

        tree.Root.RemoveChildComponent(added);

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable, EvDisable, EvDetach], tree.Of("AddedChild"));
        Assert.False(added.IsActiveInWorld);
    }

    [Fact]
    public void ARootSetOnAnActiveEntity_IsEnabled_AndTheOldRootIsDisabledChildFirstBeforeItIsDetached()
    {
        var tree = EnteredImmediately();
        var newRoot = new ProbeScene(tree.Journal, "NewRoot");

        tree.Parent.RootComponent = newRoot;

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("NewRoot"));
        Assert.Equal(["SceneChild:" + EvDisable, "Root:" + EvDisable, "Root:" + EvDetach, "SceneChild:" + EvDetach],
            tree.Journal.Events.Where(e => e.StartsWith("Root:") || e.StartsWith("SceneChild:")).ToList());
        Assert.False(tree.Root.IsActiveInWorld);
        Assert.False(tree.SceneChild.IsActiveInWorld);
        Assert.True(newRoot.IsActiveInWorld);
    }

    [Fact]
    public void AComponentAddedToADisabledEntity_IsEnteredButNotEnabled_UntilTheEntityIsEnabled()
    {
        var tree = EnteredImmediately();
        tree.Parent.IsEnabled = false;
        var added = new ProbeComponent(tree.Journal, "Added");

        tree.Parent.AddComponent(added);

        Assert.Equal([EvAttach, EvInitialize, EvEnter], tree.Of("Added"));
        Assert.False(added.IsActiveInWorld);

        tree.Parent.IsEnabled = true;

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("Added"));
    }

    [Fact]
    public void AComponentAddedToAnEntityThatNeverEntered_IsOnlyAttached()
    {
        var tree = BuildTree();
        var added = new ProbeComponent(tree.Journal, "Added");

        tree.Parent.AddComponent(added);

        Assert.Equal([EvAttach], tree.Of("Added"));
        Assert.False(added.IsActiveInWorld);
    }

    [Fact]
    public void AComponentAttachedToAnEntityThatLeft_GetsNeitherInitializeWithWorldNorOnEnable_UntilTheEntityEntersAgain()
    {
        var tree = EnteredImmediately();
        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);
        var late = new ProbeComponent(tree.Journal, "Late");
        var lateScene = new ProbeScene(tree.Journal, "LateScene");
        var lateChild = new ProbeScene(tree.Journal, "LateChild");

        tree.Parent.AddComponent(late);
        tree.Parent.AddComponent(lateScene);
        lateScene.AddChildComponent(lateChild);
        var lateRoot = new ProbeScene(tree.Journal, "LateRoot");
        tree.Parent.RootComponent = lateRoot;

        // Initialized (it has no world to give), not initialized with the old world, never active.
        Assert.Equal([EvAttach, EvInitialize], tree.Of("Late"));
        Assert.Equal([EvAttach, EvInitialize], tree.Of("LateScene"));
        Assert.Equal([EvAttach, EvInitialize], tree.Of("LateChild"));
        Assert.Equal([EvAttach, EvInitialize], tree.Of("LateRoot"));
        Assert.All(new EntityComponent[] { late, lateScene, lateChild, lateRoot }, c => Assert.False(c.IsActiveInWorld));

        EditorWorldEditingService.AddEntity(tree.World, tree.Parent);

        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("Late"));
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("LateScene"));
        Assert.Equal(1, tree.Of("LateChild").Count(e => e == EvEnter));
        Assert.Equal(1, tree.Of("LateChild").Count(e => e == EvEnable));
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable], tree.Of("LateRoot"));
    }

    [Fact]
    public void ManuallyCallingInitializeWithWorldOnALiveComponent_RaisesNoActivityCallback()
    {
        // RacingGame rebuilds a live component this way (LegacyCarVisualComponent, RaceStartLight).
        var tree = EnteredImmediately();

        tree.ListedPlain.InitializeWithWorld(tree.World);
        tree.ListedScene.InitializeWithWorld(tree.World);

        Assert.Equal([EvEnter], tree.Of("ListedPlain"));
        Assert.Equal([EvEnter], tree.Of("ListedScene"));
        AssertActivity(tree, true, true);
    }

    [Fact]
    public void ManuallyCallingInitializeWithWorldOnAnEnteredEntity_EntersItsComponentsAgain_WithoutOnEnable()
    {
        var tree = EnteredImmediately();

        tree.Parent.InitializeWithWorld(tree.World);

        Assert.Equal(Events(EvEnter, EntryOrder), tree.Journal.Events);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);
        AssertActivity(tree, true, true);
    }

    // ================= the editor's leave and enter =================

    [Fact]
    public void EditorLeaveThenEnter_OfARoot_PairsOnDisableBeforeDetach_AndOnEnableAfterInitializeWithWorld()
    {
        var tree = EnteredImmediately();

        var flags = EditorWorldEditingService.LeaveWorld(tree.World, tree.Parent);

        Assert.Equal(Join(Events(EvDisable, ExitOrder), Events(EvDetach, EntryOrder)), tree.Journal.Events);
        AssertActivity(tree, false, false);

        tree.Journal.Clear();
        EditorWorldEditingService.EnterWorld(tree.World, tree.Parent, null, flags);

        Assert.Equal(
            Join(Events(EvAttach, EntryOrder), Events(EvEnter, EntryOrder), Events(EvEnable, EntryOrder)),
            tree.Journal.Events);
        AssertActivity(tree, true, true);
        Assert.True(tree.Parent.IsEnabled);

        // Undo and redo again: still paired.
        EditorWorldEditingService.LeaveWorld(tree.World, tree.Parent);
        EditorWorldEditingService.EnterWorld(tree.World, tree.Parent, null, flags);
        AssertStrictAlternation(tree);
        // The journal was cleared after the first exit: Enable, Disable, Enable.
        Assert.Equal(2, tree.Of("Root").Count(e => e == EvEnable));
        Assert.Equal(1, tree.Of("Root").Count(e => e == EvDisable));
    }

    [Fact]
    public void EditorLeaveThenEnter_OfAChild_PairsOnDisableBeforeDetach_AndOnEnableAfterInitializeWithWorld()
    {
        var tree = EnteredImmediately();

        var flags = EditorWorldEditingService.LeaveWorld(tree.World, tree.Child);

        Assert.Equal(Join(Events(EvDisable, ChildExit), Events(EvDetach, ChildEntry)), tree.Journal.Events);
        AssertActivity(tree, true, false);

        tree.Journal.Clear();
        EditorWorldEditingService.EnterWorld(tree.World, tree.Child, tree.Parent, flags);

        Assert.Equal(
            Join(Events(EvAttach, ChildEntry), Events(EvEnter, ChildEntry), Events(EvEnable, ChildEntry)),
            tree.Journal.Events);
        AssertActivity(tree, true, true);
        AssertStrictAlternation(tree);
    }

    [Fact]
    public void EditorEnterOfADisabledEntity_GetsNoOnEnable_AndADisabledOneLeavesWithoutASecondOnDisable()
    {
        var tree = EnteredImmediately();
        tree.Parent.IsEnabled = false;
        tree.Journal.Clear();

        var flags = EditorWorldEditingService.LeaveWorld(tree.World, tree.Parent);
        EditorWorldEditingService.EnterWorld(tree.World, tree.Parent, null, flags);

        Assert.DoesNotContain(tree.Journal.Events, e => e.EndsWith(":" + EvEnable) || e.EndsWith(":" + EvDisable));
        AssertActivity(tree, false, false);
        Assert.False(tree.Parent.IsEnabled);
        AssertStrictAlternation(tree, completeHistory: true);
    }

    // ================= a failed entry leaves nothing active =================

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void AFailureInInitializeWithWorld_LeavesNoOnEnableNorOnDisable_AndNothingActive(EntryPath path)
    {
        var tree = BuildTree();
        tree.ChildListed.Probe.ThrowOnEntry = true;
        tree.Journal.Clear();

        if (path == EntryPath.Queue)
        {
            EnterTree(tree, path);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => EnterTree(tree, path));
        }

        Assert.DoesNotContain(tree.Journal.Events, e => e.EndsWith(":" + EvEnable) || e.EndsWith(":" + EvDisable));
        foreach (var label in EntryOrder)
        {
            Assert.Equal(1, tree.Of(label).Count(e => e == EvDetach));
        }

        AssertActivity(tree, false, false);
        Assert.DoesNotContain(tree.Parent, tree.World.Entities);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Parent.WorldPhase);
    }

    [Theory]
    [MemberData(nameof(AllEntryPaths))]
    public void AFailureInOnEnable_DisablesExactlyTheComponentsThatWereEnabled_ReverseOrder_ThenDetaches(EntryPath path)
    {
        var tree = BuildTree();
        tree.ListedPlain.Probe.ThrowOnEnable = true;
        tree.Journal.Clear();

        if (path == EntryPath.Queue)
        {
            EnterTree(tree, path);
        }
        else
        {
            var exception = Assert.Throws<InvalidOperationException>(() => EnterTree(tree, path));
            Assert.Equal("OnEnable failed: ListedPlain", exception.Message);
        }

        var afterEntry = tree.Journal.Events.SkipWhile(e => !e.EndsWith(":" + EvEnable)).ToList();
        Assert.Equal(
            Join(Events(EvEnable, ParentEntry),
                Events(EvDisable, ["ListedPlain", "ListedScene", "SceneChild", "Root"]),
                Events(EvDetach, EntryOrder)),
            afterEntry);
        AssertActivity(tree, false, false);
        Assert.False(tree.ListedPlain.IsActiveInWorld);

        // The child group never got OnEnable, so it got no OnDisable.
        foreach (var label in ChildEntry)
        {
            Assert.Equal([EvDetach], tree.Of(label).Skip(2).ToList());
        }

        AssertStrictAlternation(tree);
    }

    [Fact]
    public void AnOnDisableThatThrowsDuringTheRollback_IsLogged_TheOthersStillGetOnDisable_AndTheFirstExceptionGoesUp()
    {
        var tree = BuildTree();
        tree.ListedPlain.Probe.ThrowOnEnable = true;
        tree.Root.Probe.ThrowOnDisable = true;
        tree.Journal.Clear();

        var exception = Assert.Throws<InvalidOperationException>(() => EnterTree(tree, EntryPath.Immediate));

        Assert.Equal("OnEnable failed: ListedPlain", exception.Message);
        Assert.Equal([EvInitialize, EvEnter, EvEnable, EvDisable, EvDetach], tree.Of("Root"));
        Assert.Equal([EvInitialize, EvEnter, EvEnable, EvDisable, EvDetach], tree.Of("SceneChild"));
        AssertActivity(tree, false, false);
    }

    [Fact]
    public void AFailedEntryAsChild_PutsTheChildBackWithItsOwnFlags()
    {
        var tree = BuildTree();
        EnterWorldImmediately(tree.World, tree.Host);
        tree.Host.IsEnabled = false;
        tree.ChildListed.Probe.ThrowOnEntry = true;

        Assert.Throws<InvalidOperationException>(() => tree.Host.AddChild(tree.Parent));

        Assert.Null(tree.Parent.Parent);
        Assert.DoesNotContain(tree.Parent, tree.Host.Children);
        Assert.True(tree.Parent.IsEnabledInHierarchy);
        Assert.True(tree.Child.IsEnabledInHierarchy);
        AssertActivity(tree, false, false);
    }

    // ================= the phases, strictly =================

    [Fact]
    public void ThePhasesFollowTheLifeOfTheEntity()
    {
        var tree = BuildTree();
        Assert.Equal(EntityWorldPhase.OutsideWorld, tree.Parent.WorldPhase);

        EnterWorldImmediately(tree.World, tree.Parent);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);
        Assert.Equal(EntityWorldPhase.Entered, tree.Child.WorldPhase);

        tree.Parent.RemoveChild(tree.Child);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Child.WorldPhase);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Parent);
        Assert.Equal(EntityWorldPhase.Leaving, tree.Parent.WorldPhase);

        EnterWorldImmediately(tree.World, tree.Parent);
        Assert.Equal(EntityWorldPhase.Entered, tree.Parent.WorldPhase);
    }

    // ================= a mixed script keeps the alternation =================

    [Fact]
    public void AnyMixOfChangesKeepsOnEnableAndOnDisableStrictlyAlternating()
    {
        var tree = BuildTree();
        EnterTree(tree, EntryPath.AsChild);

        tree.Host.IsEnabled = false;
        tree.Parent.IsEnabled = false;
        tree.Host.IsEnabled = true;
        tree.Parent.IsEnabled = true;
        tree.Child.IsEnabled = false;
        tree.Parent.RemoveChild(tree.Child);
        tree.Parent.AddChild(tree.Child);
        tree.Child.IsEnabled = true;
        tree.Parent.Destroy();
        tree.Parent.ReActivate();
        tree.Host.RemoveChild(tree.Parent);
        tree.Host.AddChild(tree.Parent);
        tree.Parent.Destroy();
        tree.World.Update(1f / 60f);
        tree.Host.IsEnabled = false;
        tree.Host.IsEnabled = true;
        tree.World.ClearEntities();

        AssertStrictAlternation(tree, completeHistory: true);
        Assert.All(tree.All, c => Assert.False(c.IsActiveInWorld));
        foreach (var component in tree.All)
        {
            var probe = tree.ProbeOf(component);
            Assert.Equal(probe.Enables, probe.Disables);
        }
    }

    // ================= what RacingGame does =================

    /// <summary>
    /// RaceTrackGeneratorComponent in miniature: a scene root that, in its <c>InitializeWithWorld</c> and then again when its
    /// settings change, adds scene children and enters each by hand with <c>InitializeWithWorld</c>
    /// (<c>RaceTrackGeneratorComponent.cs:201-202</c>).
    /// </summary>
    [Fact]
    public void ARaceTrackGeneratorStyleComponent_GetsItsGeneratedChildrenEnabledOnce_AndTheManualEntryStaysHarmless()
    {
        var tree = BuildTree();
        var generator = new ProbeScene(tree.Journal, "Generator");
        var generated = 0;
        ProbeScene? current = null;

        void Rebuild(EntityComponent c)
        {
            var scene = (SceneComponent)c;
            if (current != null)
            {
                scene.RemoveChildComponent(current);
            }

            current = new ProbeScene(tree.Journal, "Generated" + ++generated);
            scene.AddChildComponent(current);
            current.InitializeWithWorld(tree.World);
        }

        generator.Probe.DuringEntryAfterBase = Rebuild;
        tree.Parent.AddComponent(generator);
        tree.Journal.Clear();

        EnterTree(tree, EntryPath.Immediate);

        // On entry: attached, initialized, entered by the engine and by hand, enabled once at the end of the entry.
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnter, EvEnable], tree.Of("Generated1"));
        Assert.True(current!.IsActiveInWorld);
        Assert.True(generator.IsActiveInWorld);

        // A rebuild on the live entity (the settings changed): the old child is disabled before it is detached, the new
        // one is entered by the engine, enabled, then entered by hand again.
        tree.Journal.Clear();
        Rebuild(generator);

        Assert.Equal([EvDisable, EvDetach], tree.Of("Generated1"));
        Assert.Equal([EvAttach, EvInitialize, EvEnter, EvEnable, EvEnter], tree.Of("Generated2"));
        Assert.True(current!.IsActiveInWorld);
        Assert.Equal(1, tree.Of("Generated2").Count(e => e == EvEnable));
    }

    // ================= the model component's generated sub-components =================

    private sealed class ModelLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var model = new StaticModel();
            var root = new StaticModelNode { Name = "root" };
            root.Children.Add(new StaticModelNode { Name = "child" });
            model.RootNode = root;
            return model;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    /// <summary>A model that notes, when it is enabled, whether one of its generated sub-components is already active.</summary>
    private sealed class OrderedModel : StaticModelComponent
    {
        public bool AChildWasActiveInOnEnable { get; private set; }

        protected override void OnEnable()
        {
            AChildWasActiveInOnEnable = Children.Any(c => c.IsActiveInWorld);
            base.OnEnable();
        }
    }

    [Fact]
    public void AStaticModelsGeneratedSubComponents_AreActiveAfterTheEntry_AndAfterAnInitializeWithWorldOnTheLiveModel()
    {
        var assetId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [assetId] = new AssetInfo(assetId) { Name = "prop", FileName = "prop.static_model" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(StaticModel), new ModelLoader());
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(world.Game, manager);
        var model = new OrderedModel { StaticModelAssetId = assetId };
        var entity = new Entity { Name = "Prop", RootComponent = model };

        EnterWorldImmediately(world, entity);

        var first = model.Children.ToList();
        Assert.NotEmpty(first);
        Assert.All(first, c => Assert.True(c.IsActiveInWorld));
        Assert.False(model.AChildWasActiveInOnEnable);

        // A model added to the live entity: its generated components are built while it is attached, and active after it.
        var added = new OrderedModel { StaticModelAssetId = assetId };
        model.AddChildComponent(added);
        Assert.True(added.IsActiveInWorld);
        Assert.NotEmpty(added.Children);
        Assert.All(added.Children, c => Assert.True(c.IsActiveInWorld));
        Assert.False(added.AChildWasActiveInOnEnable);

        // A game rebuilding the live model: the old generated components are disabled and detached, the new ones active.
        model.InitializeWithWorld(world);

        Assert.All(first, c => Assert.False(c.IsActiveInWorld));
        Assert.NotEmpty(model.Children);
        Assert.All(model.Children, c => Assert.True(c.IsActiveInWorld));
    }
}
