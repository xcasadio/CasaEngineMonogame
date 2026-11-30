using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0181, task B4: <c>OnVisibilityChanged</c> reaches the active components once per change of the visibility their
/// entity inherits, parent entity first; never to an inactive component, never at activation (<c>OnEnable</c> reads
/// <c>IsVisibleInHierarchy</c>); <c>Entity.Draw</c>, the light collection and the editor overlays read the inherited state.
/// A tree of three entities (grandparent, parent, child) each carries a root component, a scene child of the root and a plain
/// component, all journaling, and is entered through the editor's immediate entry (no GPU).
/// </summary>
public class ComponentVisibilityNotificationTests
{
    // ---- journaling pieces ----

    internal sealed class Log
    {
        public List<string> Events { get; } = [];

        public List<string> Of(string label)
        {
            var prefix = label + ":";
            return Events.Where(e => e.StartsWith(prefix, StringComparison.Ordinal)).Select(e => e[prefix.Length..]).ToList();
        }

        public void Clear() => Events.Clear();
    }

    /// <summary>What a journaling component does on a notification, and what it saw in <c>OnEnable</c>.</summary>
    internal sealed class Behaviour
    {
        public Behaviour(Log log, string label)
        {
            Log = log;
            Label = label;
        }

        public Log Log { get; }
        public string Label { get; }
        public bool ThrowOnChange { get; set; }
        public Action<bool>? OnChange { get; set; }
        public List<bool> VisibleReadInEnable { get; } = [];

        public void Enable(EntityComponent component)
        {
            VisibleReadInEnable.Add(component.Owner!.IsVisibleInHierarchy);
            Log.Events.Add($"{Label}:enable");
        }

        public void Disable() => Log.Events.Add($"{Label}:disable");

        public void Change(bool visible)
        {
            Log.Events.Add($"{Label}:{(visible ? "shown" : "hidden")}");
            OnChange?.Invoke(visible);
            if (ThrowOnChange)
            {
                throw new InvalidOperationException($"{Label} refuses");
            }
        }
    }

    internal sealed class SceneProbe : TransformComponent
    {
        public SceneProbe(Behaviour behaviour) => Behaviour = behaviour;

        public Behaviour Behaviour { get; }

        protected override void OnEnable() => Behaviour.Enable(this);

        protected override void OnDisable() => Behaviour.Disable();

        protected override void OnVisibilityChanged(bool isVisibleInHierarchy) => Behaviour.Change(isVisibleInHierarchy);

        public void Notify(bool tolerateFailures) => NotifyVisibilityChanged(tolerateFailures);
    }

    internal sealed class PlainProbe : EntityComponent
    {
        public PlainProbe(Behaviour behaviour) => Behaviour = behaviour;

        public Behaviour Behaviour { get; }

        protected override void OnEnable() => Behaviour.Enable(this);

        protected override void OnDisable() => Behaviour.Disable();

        protected override void OnVisibilityChanged(bool isVisibleInHierarchy) => Behaviour.Change(isVisibleInHierarchy);

        public override EntityComponent Clone() => new PlainProbe(Behaviour);
    }

    internal sealed class Node
    {
        public Node(Log log, string name)
        {
            Root = new SceneProbe(new Behaviour(log, name + ".root"));
            Leaf = new SceneProbe(new Behaviour(log, name + ".leaf"));
            Plain = new PlainProbe(new Behaviour(log, name + ".plain"));
            Root.AddChildComponent(Leaf);
            Entity = new Entity { Name = name, RootComponent = Root };
            Entity.AddComponent(Plain);
            Name = name;
        }

        public string Name { get; }
        public SceneProbe Root { get; }
        public SceneProbe Leaf { get; }
        public PlainProbe Plain { get; }
        public Entity Entity { get; }

        public EntityComponent[] Components => [Root, Leaf, Plain];

        public List<string> Notifications(Log log) =>
            log.Events.Where(e => e.StartsWith(Name + ".", StringComparison.Ordinal)
                                  && (e.EndsWith(":shown", StringComparison.Ordinal) || e.EndsWith(":hidden", StringComparison.Ordinal))).ToList();
    }

    internal sealed class Tree
    {
        public Tree(bool enter = true)
        {
            Grand = new Node(Log, "G");
            Parent = new Node(Log, "P");
            Child = new Node(Log, "C");
            Grand.Entity.AddChild(Parent.Entity);
            Parent.Entity.AddChild(Child.Entity);

            if (enter)
            {
                EditorWorldEditingService.AddEntity(World, Grand.Entity);
                Log.Clear();
            }
        }

        public Log Log { get; } = new();
        public World World { get; } = EntityLeavesWorldDetachTests.CreateWorld();
        public Node Grand { get; }
        public Node Parent { get; }
        public Node Child { get; }

        public Node[] All => [Grand, Parent, Child];

        /// <summary>The notifications received, in order, as "label:shown|hidden".</summary>
        public List<string> Notified() =>
            Log.Events.Where(e => e.EndsWith(":shown", StringComparison.Ordinal) || e.EndsWith(":hidden", StringComparison.Ordinal)).ToList();
    }

    private static List<string> Expected(string name, bool shown)
    {
        var word = shown ? "shown" : "hidden";
        return [$"{name}.root:{word}", $"{name}.leaf:{word}", $"{name}.plain:{word}"];
    }

    // ================= once per change of the inherited state =================

    [Fact]
    public void HidingAnEntity_NotifiesItsComponentsOnce_RootThenSceneChildThenListed_AndShowingAgainNotifiesOnce()
    {
        var tree = new Tree();

        tree.Child.Entity.IsVisible = false;
        Assert.Equal(Expected("C", false), tree.Notified());
        tree.Log.Clear();

        tree.Child.Entity.IsVisible = true;
        Assert.Equal(Expected("C", true), tree.Notified());
    }

    [Fact]
    public void HidingAParent_NotifiesItsComponentsAndThoseOfItsChildren_ParentEntityFirst()
    {
        var tree = new Tree();

        tree.Parent.Entity.IsVisible = false;

        Assert.Equal(Expected("P", false).Concat(Expected("C", false)).ToList(), tree.Notified());

        tree.Log.Clear();
        tree.Parent.Entity.IsVisible = true;

        Assert.Equal(Expected("P", true).Concat(Expected("C", true)).ToList(), tree.Notified());
    }

    [Fact]
    public void HidingTheGrandparent_NotifiesTheThreeLevels_GrandparentFirst()
    {
        var tree = new Tree();

        tree.Grand.Entity.IsVisible = false;

        Assert.Equal(Expected("G", false).Concat(Expected("P", false)).Concat(Expected("C", false)).ToList(), tree.Notified());
        Assert.All(tree.All, node => Assert.False(node.Entity.IsVisibleInHierarchy));
    }

    [Fact]
    public void NothingIsNotified_WhenTheInheritedStateDoesNotChange()
    {
        var tree = new Tree();

        // The same value: not a change.
        tree.Child.Entity.IsVisible = true;
        Assert.Empty(tree.Notified());

        // The parent hides: the child's inherited state changes once; hiding the child itself meanwhile changes nothing,
        // and neither does showing the parent while the child stays hidden of its own.
        tree.Parent.Entity.IsVisible = false;
        tree.Log.Clear();
        tree.Child.Entity.IsVisible = false;
        Assert.Empty(tree.Notified());

        tree.Parent.Entity.IsVisible = true;
        Assert.Equal(Expected("P", true), tree.Notified());
        Assert.False(tree.Child.Entity.IsVisibleInHierarchy);

        // Hiding the grandparent while the parent is already hidden of its own: the parent and the child are told nothing.
        tree.Log.Clear();
        tree.Parent.Entity.IsVisible = false;
        Assert.Equal(Expected("P", false), tree.Notified());
        tree.Log.Clear();
        tree.Grand.Entity.IsVisible = false;
        Assert.Equal(Expected("G", false), tree.Notified());
    }

    [Fact]
    public void ADisabledEntity_ChangingItsEnabledState_NotifiesNoVisibility()
    {
        var tree = new Tree();

        tree.Child.Entity.IsEnabled = false;
        tree.Child.Entity.IsEnabled = true;

        Assert.Empty(tree.Notified());
    }

    // ================= never to an inactive component, never at activation =================

    [Fact]
    public void AnInactiveComponent_IsNotNotified_AndReadsTheStateInOnEnable_WhenItBecomesActive()
    {
        var tree = new Tree();
        tree.Child.Entity.IsEnabled = false;
        tree.Log.Clear();

        tree.Child.Entity.IsVisible = false;

        // Disabled: nothing is raised, the cache is right.
        Assert.Empty(tree.Notified());
        Assert.False(tree.Child.Entity.IsVisibleInHierarchy);

        tree.Child.Entity.IsEnabled = true;

        // Activation: OnEnable, which reads the hidden state; no OnVisibilityChanged.
        Assert.Empty(tree.Notified());
        foreach (var component in tree.Child.Components)
        {
            var behaviour = component is SceneProbe scene ? scene.Behaviour : ((PlainProbe)component).Behaviour;
            Assert.Equal([true, false], behaviour.VisibleReadInEnable); // the entry, then this activation
            Assert.True(component.IsActiveInWorld);
        }

        // From there on the component is told of changes.
        tree.Child.Entity.IsVisible = true;
        Assert.Equal(Expected("C", true), tree.Notified());
    }

    [Fact]
    public void AnEntityThatEntersHidden_RaisesNoNotification_AndItsComponentsReadHiddenInOnEnable()
    {
        var tree = new Tree(enter: false);
        tree.Parent.Entity.IsVisible = false;

        EditorWorldEditingService.AddEntity(tree.World, tree.Grand.Entity);

        Assert.Empty(tree.Notified());
        Assert.Equal([true], ((SceneProbe)tree.Grand.Components[0]).Behaviour.VisibleReadInEnable);
        Assert.Equal([false], ((SceneProbe)tree.Parent.Components[0]).Behaviour.VisibleReadInEnable);
        Assert.Equal([false], ((SceneProbe)tree.Child.Components[0]).Behaviour.VisibleReadInEnable);
        Assert.Equal([false], ((PlainProbe)tree.Child.Components[2]).Behaviour.VisibleReadInEnable);
    }

    [Fact]
    public void AComponentAddedToAnActiveHiddenEntity_ReadsHiddenInOnEnable_AndIsNotNotified_ThenIsNotifiedOfTheNextChange()
    {
        var tree = new Tree();
        tree.Parent.Entity.IsVisible = false;
        tree.Log.Clear();
        var added = new PlainProbe(new Behaviour(tree.Log, "late"));

        tree.Child.Entity.AddComponent(added);

        Assert.Empty(tree.Notified());
        Assert.Equal([false], added.Behaviour.VisibleReadInEnable);

        tree.Parent.Entity.IsVisible = true;

        Assert.Contains("late:shown", tree.Notified());
        Assert.Equal(1, tree.Notified().Count(e => e.StartsWith("late:", StringComparison.Ordinal)));
    }

    [Fact]
    public void ARemovedComponent_IsNotNotified()
    {
        var tree = new Tree();
        tree.Child.Entity.RemoveComponent(tree.Child.Plain);
        tree.Log.Clear();

        tree.Parent.Entity.IsVisible = false;

        Assert.DoesNotContain(tree.Notified(), e => e.StartsWith("C.plain:", StringComparison.Ordinal));
        Assert.Contains("C.root:hidden", tree.Notified());
    }

    [Fact]
    public void AComponentThatIsNotActive_OnAnActiveEntity_IsNotNotified_WhateverTheEntityDoes()
    {
        var tree = new Tree();
        // The engine never leaves such a component on an active entity; the entry point checks it all the same.
        tree.Child.Plain.IsActiveInWorld = false;

        tree.Child.Entity.IsVisible = false;

        Assert.Equal(["C.root:hidden", "C.leaf:hidden"], tree.Notified());
    }

    [Fact]
    public void ADestroyedEntity_IsDisabledFirst_SoItsHidingNotifiesNothing()
    {
        var tree = new Tree();

        tree.Child.Entity.Destroy();

        Assert.Empty(tree.Notified());
        Assert.False(tree.Child.Entity.IsVisibleInHierarchy);
        Assert.All(tree.Child.Components, component => Assert.False(component.IsActiveInWorld));
    }

    [Fact]
    public void ReActivate_OnAnEntityThatIsActive_NotifiesTheShowOnce()
    {
        var tree = new Tree();
        tree.Child.Entity.IsVisible = false;
        tree.Log.Clear();

        tree.Child.Entity.ReActivate();

        Assert.Equal(Expected("C", true), tree.Notified());
    }

    [Fact]
    public void ANotificationIsNotRaisedForAnEntityThatLeavesTheWorld_OnlyOnDisable()
    {
        var tree = new Tree();
        tree.Parent.Entity.IsVisible = false;
        tree.Log.Clear();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Grand.Entity);

        Assert.Empty(tree.Notified());
    }

    // ================= AddChild and RemoveChild =================

    [Fact]
    public void AChildAddedUnderAHiddenParent_OfAnEnteredWorld_ReadsHiddenInOnEnable_AndIsNotNotified()
    {
        var tree = new Tree();
        tree.Parent.Entity.IsVisible = false;
        tree.Log.Clear();
        var added = new Node(tree.Log, "A");

        tree.Parent.Entity.AddChild(added.Entity);

        Assert.False(added.Entity.IsVisibleInHierarchy);
        Assert.True(added.Entity.IsActiveInWorld);
        Assert.Empty(tree.Notified());
        Assert.Equal([false], added.Root.Behaviour.VisibleReadInEnable);

        // The parent shows: the child is told, once.
        tree.Parent.Entity.IsVisible = true;
        Assert.Equal(Expected("P", true).Concat(Expected("C", true)).Concat(Expected("A", true)).ToList(), tree.Notified());
    }

    [Fact]
    public void AChildRemovedFromAHiddenParent_LeavesWithoutNotification_AndItsCacheFollowsTheLossOfTheParent()
    {
        var tree = new Tree();
        tree.Parent.Entity.IsVisible = false;
        tree.Log.Clear();

        tree.Parent.Entity.RemoveChild(tree.Child.Entity);

        Assert.Empty(tree.Notified());
        Assert.True(tree.Child.Entity.IsVisibleInHierarchy);
        Assert.False(tree.Child.Entity.IsActiveInWorld);
        Assert.All(tree.Child.Components, component => Assert.False(component.IsActiveInWorld));
    }

    [Fact]
    public void TheCachesFollowAddChildAndRemoveChild_OutsideAndInsideAWorld()
    {
        var hiddenParent = new Entity { Name = "Hidden", IsVisible = false };
        var child = new Entity { Name = "Child" };
        var grandchild = new Entity { Name = "Grandchild" };
        child.AddChild(grandchild);

        hiddenParent.AddChild(child);
        Assert.False(child.IsVisibleInHierarchy);
        Assert.False(grandchild.IsVisibleInHierarchy);

        hiddenParent.RemoveChild(child);
        Assert.True(child.IsVisibleInHierarchy);
        Assert.True(grandchild.IsVisibleInHierarchy);

        var tree = new Tree();
        tree.Grand.Entity.IsVisible = false;
        var added = new Entity { Name = "Added" };
        tree.Child.Entity.AddChild(added);
        Assert.False(added.IsVisibleInHierarchy);

        tree.Child.Entity.RemoveChild(added);
        Assert.True(added.IsVisibleInHierarchy);
        Assert.False(tree.Child.Entity.IsVisibleInHierarchy);
    }

    // ================= writers of IsVisible =================

    /// <summary>Hides its entity while it is entering, as <see cref="VideoSpriteComponent"/> does in <c>InitializeWithWorld</c>.</summary>
    internal sealed class HidesOnEntry : EntityComponent
    {
        public List<string> Events { get; } = [];

        public override void InitializeWithWorld(World world)
        {
            base.InitializeWithWorld(world);
            Owner!.IsVisible = false;
        }

        protected override void OnEnable() => Events.Add($"enable:{Owner!.IsVisibleInHierarchy}");

        protected override void OnVisibilityChanged(bool isVisibleInHierarchy) => Events.Add($"visibility:{isVisibleInHierarchy}");

        public override EntityComponent Clone() => new HidesOnEntry();
    }

    [Fact]
    public void AComponentThatHidesItsEntityWhileEntering_IsNotNotified_AndTheCacheIsRightAtTheEndOfTheEntry()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var node = new InactiveComponentUpdateDrawTests.Node("Video");
        var hider = new HidesOnEntry();
        node.Entity.AddComponent(hider);

        // The entry path of the game, which keeps the flags (AddEntity of the editor gives them back as visible and enabled).
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = node.Entity });

        Assert.False(node.Entity.IsVisibleInHierarchy);
        Assert.True(node.Entity.IsActiveInWorld);
        Assert.Equal(["enable:False"], hider.Events);

        node.Entity.Draw(0f);
        Assert.Equal(0, node.Counts.RootDraws);

        // Shown later (a cutscene action): told once, and drawn.
        node.Entity.IsVisible = true;
        Assert.Equal(["enable:False", "visibility:True"], hider.Events);
        node.Entity.Draw(0f);
        Assert.Equal(1, node.Counts.RootDraws);
    }

    // ================= robustness =================

    [Fact]
    public void AHandlerThatChangesTheVisibilityAgain_NeverMakesAComponentReceiveTheSameStateTwiceOrAnOlderOne()
    {
        var tree = new Tree();
        // The root of the child shows the entity again as soon as it is told it is hidden.
        tree.Child.Root.Behaviour.OnChange = visible =>
        {
            if (!visible)
            {
                tree.Child.Entity.IsVisible = true;
            }
        };

        tree.Child.Entity.IsVisible = false;

        // The root saw hidden then shown; the others, reached after the entity was shown again, saw no change at all.
        Assert.Equal(["hidden", "shown"], tree.Child.Root.Behaviour.Log.Of("C.root"));
        Assert.Empty(tree.Log.Of("C.leaf"));
        Assert.Empty(tree.Log.Of("C.plain"));
        Assert.True(tree.Child.Entity.IsVisibleInHierarchy);
    }

    [Fact]
    public void AHandlerThatThrows_Propagates_AsOnEnableDoes_ButTheCachesOfTheChildrenAreRight()
    {
        var tree = new Tree();
        tree.Parent.Root.Behaviour.ThrowOnChange = true;

        var exception = Assert.Throws<InvalidOperationException>(() => tree.Parent.Entity.IsVisible = false);

        Assert.Equal("P.root refuses", exception.Message);
        Assert.False(tree.Parent.Entity.IsVisibleInHierarchy);
        Assert.False(tree.Child.Entity.IsVisibleInHierarchy);
        // The child's components were still told (children are refreshed even when a handler of the parent throws).
        Assert.Equal(Expected("C", false), tree.Notified().Where(e => e.StartsWith("C.", StringComparison.Ordinal)).ToList());

        // The state the throwing component was told is remembered: the next change is a real one.
        tree.Parent.Root.Behaviour.ThrowOnChange = false;
        tree.Log.Clear();
        tree.Parent.Entity.IsVisible = true;
        Assert.Contains("P.root:shown", tree.Notified());
    }

    [Fact]
    public void TheEntryPointOfAComponent_ToleratesAThrowingHandlerOnRequest_AndPropagatesOtherwise()
    {
        var tree = new Tree();
        var component = tree.Child.Root;
        component.Behaviour.ThrowOnChange = true;

        // Make the cached state differ from the one the component knows, without going through the entity.
        tree.Child.Entity.IsVisibleInHierarchy = false;
        Assert.Throws<InvalidOperationException>(() => component.Notify(tolerateFailures: false));

        tree.Child.Entity.IsVisibleInHierarchy = true;
        component.Notify(tolerateFailures: true); // logs, does not throw

        Assert.Equal(["hidden", "shown"], tree.Log.Of("C.root"));
    }

    // ================= drawing reads the inherited state =================

    private static void AssertDraws(InactiveComponentUpdateDrawTests.Tree tree, int grand, int parent, int child)
    {
        Assert.Equal(grand, tree.Grand.Counts.RootDraws);
        Assert.Equal(parent, tree.Parent.Counts.RootDraws);
        Assert.Equal(child, tree.Child.Counts.RootDraws);
    }

    [Fact]
    public void AHiddenParent_HidesItsSubtree_AndUnhidingShowsItAgain_WhileUpdatesContinue()
    {
        var tree = new InactiveComponentUpdateDrawTests.Tree();

        tree.Parent.Entity.IsVisible = false;
        tree.UpdateWorld();
        tree.DrawEntities();

        AssertDraws(tree, 1, 0, 0);
        Assert.Equal(1, tree.Parent.Counts.RootUpdates);
        Assert.Equal(1, tree.Child.Counts.RootUpdates);
        Assert.Equal(0, tree.Child.Counts.ProxyDraws);

        tree.Parent.Entity.IsVisible = true;
        tree.DrawEntities();

        AssertDraws(tree, 2, 1, 1);
    }

    [Fact]
    public void AHiddenGrandparent_HidesTheWholeTree_AndAChildHiddenOfItsOwnStaysHiddenWhenTheParentShows()
    {
        var tree = new InactiveComponentUpdateDrawTests.Tree();
        tree.Child.Entity.IsVisible = false;
        tree.Grand.Entity.IsVisible = false;

        tree.DrawEntities();
        AssertDraws(tree, 0, 0, 0);

        tree.Grand.Entity.IsVisible = true;
        tree.DrawEntities();
        AssertDraws(tree, 1, 1, 0);
    }

    [Fact]
    public void DrawingAChildDirectly_ReadsTheInheritedVisibility_NotItsOwnFlag()
    {
        var tree = new InactiveComponentUpdateDrawTests.Tree();
        tree.Grand.Entity.IsVisible = false;

        // The child's own flag is still true; the parents are hidden.
        Assert.True(tree.Child.Entity.IsVisible);
        tree.Child.Entity.Draw(0f);
        Assert.Equal(0, tree.Child.Counts.RootDraws);
        Assert.Equal(0, tree.Child.Counts.ProxyDraws);

        tree.Grand.Entity.IsVisible = true;
        tree.Child.Entity.Draw(0f);
        Assert.Equal(1, tree.Child.Counts.RootDraws);
    }

    [Fact]
    public void TheWorldDraw_UsesTheInheritedVisibility_OfAnEntityAndOfItsChild()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = new InactiveComponentUpdateDrawTests.Node("Parent");
        var child = new InactiveComponentUpdateDrawTests.Node("Child");
        parent.Entity.AddChild(child.Entity);
        EditorWorldEditingService.AddEntity(world, parent.Entity);

        var camera = new PerspectiveCameraComponent { LocalPosition = new Vector3(0f, 0f, 10f), FarPlane = 100f, NearPlane = 0.1f };
        camera.OnScreenResized(64, 64);
        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64));

        world.Draw(in frame);
        Assert.Equal((1, 1), (parent.Counts.RootDraws, child.Counts.RootDraws));

        parent.Entity.IsVisible = false;
        world.Draw(in frame);
        Assert.Equal((1, 1), (parent.Counts.RootDraws, child.Counts.RootDraws));

        parent.Entity.IsVisible = true;
        world.Draw(in frame);
        Assert.Equal((2, 2), (parent.Counts.RootDraws, child.Counts.RootDraws));
    }

    // ================= lights =================

    private static int Collect(World world, InactiveComponentUpdateDrawTests.CountingLight light)
    {
        var before = light.Appends;
        WorldLightCollector.Collect(world, new LightingContext(), default(ResolvedEnvironmentSettings));
        return light.Appends - before;
    }

    [Fact]
    public void TheLightOfAChildOfAHiddenParent_AndOfAGrandchild_IsNotCollected_ThenIsAgainWhenShown()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var grand = new Entity { Name = "Grand" };
        var parent = new Entity { Name = "Parent" };
        var childLight = new InactiveComponentUpdateDrawTests.CountingLight();
        var grandchildLight = new InactiveComponentUpdateDrawTests.CountingLight();
        var child = new Entity { Name = "ChildLamp", RootComponent = childLight };
        var grandchild = new Entity { Name = "GrandchildLamp", RootComponent = grandchildLight };
        grand.AddChild(parent);
        parent.AddChild(child);
        child.AddChild(grandchild);
        EditorWorldEditingService.AddEntity(world, grand);
        Assert.Equal(1, Collect(world, childLight));
        Assert.Equal(1, Collect(world, grandchildLight));

        parent.IsVisible = false;
        Assert.Equal(0, Collect(world, childLight));
        Assert.Equal(0, Collect(world, grandchildLight));

        parent.IsVisible = true;
        child.IsVisible = false;
        Assert.Equal(0, Collect(world, childLight));
        Assert.Equal(0, Collect(world, grandchildLight));

        child.IsVisible = true;
        Assert.Equal(1, Collect(world, childLight));
        Assert.Equal(1, Collect(world, grandchildLight));
    }

    // ================= editor overlays =================

    private static Entity LightEntity(string name, out LightComponent light)
    {
        light = new LightComponent { Type = LightType.Point };
        return new Entity { Name = name, RootComponent = light };
    }

    [Fact]
    public void TheLightOverlayCollector_SkipsTheChildrenOfAHiddenOrDisabledEntity_OfAnEditWorldThatNeverEnteredAnythingElse()
    {
        var world = new World();
        var parent = new Entity { Name = "Parent" };
        var child = LightEntity("Child", out var childLight);
        var grandchild = LightEntity("Grandchild", out var grandchildLight);
        parent.AddChild(child);
        child.AddChild(grandchild);
        world.Entities.Add(parent);
        var collector = new EditorLightOverlayCollector();

        // Nothing has entered a world here: the inherited flags, not IsActiveInWorld, decide.
        var items = collector.Collect(world, parent, null);
        Assert.Contains(items, item => ReferenceEquals(item.Light, childLight));
        Assert.Contains(items, item => ReferenceEquals(item.Light, grandchildLight));

        parent.IsVisible = false;
        Assert.Empty(collector.Collect(world, parent, null));

        parent.IsVisible = true;
        parent.IsEnabled = false;
        Assert.Empty(collector.Collect(world, parent, null));

        parent.IsEnabled = true;
        child.IsVisible = false;
        Assert.Empty(collector.Collect(world, parent, null));

        child.IsVisible = true;
        Assert.Equal(2, collector.Collect(world, parent, null).Count);
    }

    [Fact]
    public void TheLightOverlayCollector_HonoursTheInheritedStateOfAnEnteredEditWorldEntity()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = new Entity { Name = "Parent" };
        var child = LightEntity("Child", out var childLight);
        parent.AddChild(child);
        EditorWorldEditingService.AddEntity(world, parent);
        var collector = new EditorLightOverlayCollector();

        Assert.Single(collector.Collect(world, parent, null));

        parent.IsVisible = false;
        Assert.Empty(collector.Collect(world, parent, null));

        parent.IsVisible = true;
        parent.IsEnabled = false;
        Assert.Empty(collector.Collect(world, parent, null));

        parent.IsEnabled = true;
        var items = collector.Collect(world, parent, null);
        Assert.Single(items);
        Assert.Same(childLight, items[0].Light);
    }

    [Fact]
    public void TheParticleOverlayCollector_SkipsTheChildrenOfAHiddenOrDisabledEntity()
    {
        var world = new World();
        var parent = new Entity { Name = "Parent" };
        var particles = new ParticleSystemComponent();
        particles.SetParticleEffectAsset(new ParticleEffectAsset());
        var child = new Entity { Name = "Child", RootComponent = particles };
        parent.AddChild(child);
        world.Entities.Add(parent);
        var collector = new EditorParticleOverlayCollector();

        Assert.Single(collector.Collect(world, child, null));

        parent.IsVisible = false;
        Assert.Empty(collector.Collect(world, child, null));

        parent.IsVisible = true;
        parent.IsEnabled = false;
        Assert.Empty(collector.Collect(world, child, null));

        parent.IsEnabled = true;
        Assert.Single(collector.Collect(world, child, null));
    }
}
