using System.Collections;
using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio.Spatial;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// ADR-0259, task B7: a world sleeps (<see cref="EditorWorldSleepService.Sleep"/>) and wakes
/// (<see cref="EditorWorldSleepService.Wake"/>), and the editor clears its worlds when it closes
/// (<see cref="EditorWorldSleepService.CloseWorlds"/>). A sleeping world has no active entity: its components get
/// <c>OnDisable</c> through the transition of ADR-0255 (children first), nothing is detached, no flag changes, and it is
/// not an end of play. The journaling components of the tests of B2 write in a journal shared with the proxies, so each
/// test reads the exact order of the calls. Headless: no GPU, no game (a service-only audio rig for the listener).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class EditorWorldSleepServiceTests
{
    private const string Enable = "OnEnable";
    private const string Disable = "OnDisable";
    private const string DetachCall = "Detach";
    private const string Begin = "OnBeginPlay";
    private const string End = "OnEndPlay";

    // ---- pieces ----

    private sealed class JournalProxy : GameplayProxy
    {
        private readonly ComponentActivityLifecycleTests.Journal _journal;
        private readonly string _label;

        public JournalProxy(ComponentActivityLifecycleTests.Journal journal, string label)
        {
            _journal = journal;
            _label = label;
        }

        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void Draw() { }
        public override void OnHit(CasaEngine.Framework.Physics.Collision collision) { }
        public override void OnHitEnded(CasaEngine.Framework.Physics.Collision collision) { }
        public override void OnBeginPlay(World world) => _journal.Add(_label, Begin);
        public override void OnEndPlay(World world) => _journal.Add(_label, End);
        public override IGameplayProxy Clone() => new JournalProxy(_journal, _label);
    }

    /// <summary>A component that fails to detach, to see that a failing world does not stop the other one.</summary>
    private sealed class FailingDetachComponent : EntityComponent
    {
        public override void Detach() => throw new InvalidOperationException("Detach failed on purpose");

        public override EntityComponent Clone() => new FailingDetachComponent();
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Infos { get; } = [];
        public List<string> Errors { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    /// <summary>A world with a parent entity (a root with a scene child, a listed component) and a child entity (a root, a
    /// listed component), whose journal labels start with <paramref name="prefix"/>. Entry order: Root, Scene, Listed,
    /// ChildRoot, ChildListed; exit order: the reverse.</summary>
    private sealed class Rig
    {
        public Rig(string prefix, ComponentActivityLifecycleTests.Journal? journal = null, bool enter = true)
        {
            Prefix = prefix;
            Journal = journal ?? new ComponentActivityLifecycleTests.Journal();
            World = new World { Name = prefix + "World", ExecutionPolicyOverride = GameplayExecutionPolicies.Runtime };

            Root = new ComponentActivityLifecycleTests.ProbeScene(Journal, prefix + "Root");
            Scene = new ComponentActivityLifecycleTests.ProbeScene(Journal, prefix + "Scene");
            Listed = new ComponentActivityLifecycleTests.ProbeComponent(Journal, prefix + "Listed");
            ChildRoot = new ComponentActivityLifecycleTests.ProbeScene(Journal, prefix + "ChildRoot");
            ChildListed = new ComponentActivityLifecycleTests.ProbeComponent(Journal, prefix + "ChildListed");

            Root.AddChildComponent(Scene);
            Parent = new Entity { Name = prefix + "Parent", RootComponent = Root };
            Parent.AddComponent(Listed);
            Parent.SetGameplayProxy(new JournalProxy(Journal, prefix + "ParentProxy"));
            Child = new Entity { Name = prefix + "Child", RootComponent = ChildRoot };
            Child.AddComponent(ChildListed);
            Parent.AddChild(Child);

            if (enter)
            {
                Enter(Parent);
            }
        }

        public string Prefix { get; }
        public ComponentActivityLifecycleTests.Journal Journal { get; }
        public World World { get; }
        public Entity Parent { get; }
        public Entity Child { get; }
        public ComponentActivityLifecycleTests.ProbeScene Root { get; }
        public ComponentActivityLifecycleTests.ProbeScene Scene { get; }
        public ComponentActivityLifecycleTests.ProbeComponent Listed { get; }
        public ComponentActivityLifecycleTests.ProbeScene ChildRoot { get; }
        public ComponentActivityLifecycleTests.ProbeComponent ChildListed { get; }

        public EntityComponent[] All => [Root, Scene, Listed, ChildRoot, ChildListed];

        public string[] EntryOrder => [Prefix + "Root", Prefix + "Scene", Prefix + "Listed", Prefix + "ChildRoot", Prefix + "ChildListed"];

        public string[] ExitOrder => EntryOrder.Reverse().ToArray();

        public JournalProxy AttachWorldProxy()
        {
            var proxy = new JournalProxy(Journal, Prefix + "WorldProxy");
            typeof(World).GetProperty(nameof(World.GameplayProxy), BindingFlags.Instance | BindingFlags.Public)!.SetValue(World, proxy);
            return proxy;
        }

        /// <summary>The immediate entry of the editor, which keeps the flags the entity has.</summary>
        public void Enter(Entity entity) => EditorWorldEditingService.EnterWorld(World, entity, null);

        public void AssertAllActive(bool active)
        {
            foreach (var component in All)
            {
                Assert.Equal(active, component.IsActiveInWorld);
            }

            Assert.Equal(active, Parent.IsActiveInWorld);
            Assert.Equal(active, Child.IsActiveInWorld);
        }
    }

    private static List<string> Events(string callback, IEnumerable<string> labels) => labels.Select(l => $"{l}:{callback}").ToList();

    private static List<string> Join(params IEnumerable<string>[] parts) => parts.SelectMany(p => p).ToList();

    // ================= sleep =================

    [Fact]
    public void Sleep_GivesOnDisableToEveryActiveComponentOnce_ChildrenFirst_WithoutDetachNorEndPlay_AndChangesNoFlag()
    {
        var rig = new Rig("E");
        rig.World.BeginPlay();
        rig.Journal.Clear();
        Assert.True(rig.Parent.HasBegunPlay);
        rig.AssertAllActive(true);

        EditorWorldSleepService.Sleep(rig.World);

        Assert.Equal(Events(Disable, rig.ExitOrder), rig.Journal.Events);
        Assert.True(rig.World.IsAsleep);
        rig.AssertAllActive(false);

        // The state held by the entities is untouched: sleeping is not a disable, not a destroy, not a way out of the world.
        foreach (var entity in new[] { rig.Parent, rig.Child })
        {
            Assert.True(entity.IsEnabled);
            Assert.True(entity.IsVisible);
            Assert.True(entity.IsEnabledInHierarchy);
            Assert.True(entity.IsVisibleInHierarchy);
            Assert.False(entity.ToBeRemoved);
            Assert.Equal(EntityWorldPhase.Entered, entity.WorldPhase);
            Assert.Same(rig.World, entity.World);
        }

        Assert.True(rig.Parent.HasBegunPlay);
        Assert.Same(rig.Parent, rig.Root.Owner);
        Assert.Same(rig.Child, rig.ChildListed.Owner);
        Assert.Same(rig.Parent, rig.Child.Parent);
        Assert.Contains(rig.Parent, rig.World.Entities);
        Assert.DoesNotContain(rig.Journal.Events, e => e.EndsWith(":" + DetachCall) || e.EndsWith(":" + End));
    }

    [Fact]
    public void ASecondSleep_DoesNothing_AndWakingAnAwakeWorldDoesNothing()
    {
        var rig = new Rig("E");
        rig.Journal.Clear();
        EditorWorldSleepService.Wake(rig.World);
        Assert.Empty(rig.Journal.Events);

        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();
        EditorWorldSleepService.Sleep(rig.World);

        Assert.Empty(rig.Journal.Events);
        Assert.True(rig.World.IsAsleep);
    }

    [Fact]
    public void Sleep_OfAnEntityDisabledBeforehand_GivesNothingToIt_AndTheOthersStillGetTheirs()
    {
        var rig = new Rig("E");
        rig.Child.IsEnabled = false;
        rig.Journal.Clear();

        EditorWorldSleepService.Sleep(rig.World);

        Assert.Equal(Events(Disable, ["EListed", "EScene", "ERoot"]), rig.Journal.Events);
    }

    [Fact]
    public void ASleepingWorld_DoesNotUpdateNorDrawItsEntities_NorAdvanceTheirCoroutines_AndWakingResumesThem()
    {
        var tree = new InactiveComponentUpdateDrawTests.Tree();
        var counter = new int[1];
        var frame = 0L;
        tree.Parent.Entity.StartCoroutine(Count(counter));
        tree.UpdateWorld();
        tree.DrawEntities();
        Step(tree.World, ref frame, 2);
        Assert.Equal(1, tree.Parent.Counts.RootUpdates);
        Assert.Equal(1, tree.Parent.Counts.RootDraws);
        var beforeSleep = counter[0];
        Assert.True(beforeSleep >= 2);

        EditorWorldSleepService.Sleep(tree.World);
        tree.UpdateWorld();
        tree.DrawEntities();
        Step(tree.World, ref frame, 3);

        foreach (var node in tree.All)
        {
            Assert.Equal(1, node.Counts.RootUpdates);
            Assert.Equal(1, node.Counts.PlainUpdates);
            Assert.Equal(1, node.Counts.ProxyUpdates);
            Assert.Equal(1, node.Counts.RootDraws);
            Assert.Equal(1, node.Counts.ProxyDraws);
        }

        Assert.Equal(beforeSleep, counter[0]);

        EditorWorldSleepService.Wake(tree.World);
        tree.UpdateWorld();
        tree.DrawEntities();
        var afterWake = counter[0];
        Step(tree.World, ref frame, 2);

        foreach (var node in tree.All)
        {
            Assert.Equal(2, node.Counts.RootUpdates);
            Assert.Equal(2, node.Counts.RootDraws);
        }

        Assert.Equal(afterWake + 2, counter[0]);
    }

    private static IEnumerator Count(int[] counter)
    {
        while (true)
        {
            counter[0]++;
            yield return null;
        }
    }

    private static void Step(World world, ref long frame, int count)
    {
        for (var i = 0; i < count; i++)
        {
            frame++;
            world.CoroutineManager.Update(new CasaEngine.Framework.Scripting.Coroutines.CoroutineUpdateContext(0.1f, 0.1f, 1f, frame));
        }
    }

    [Fact]
    public void ASleepingWorld_SuspendsTheRebindingOfViews()
    {
        var world = new World();
        Assert.False(world.SuspendsViewRebinding);

        EditorWorldSleepService.Sleep(world);
        Assert.True(world.SuspendsViewRebinding);
        Assert.False(world.IsBeingCleared);

        EditorWorldSleepService.Wake(world);
        Assert.False(world.SuspendsViewRebinding);
    }

    // ================= wake =================

    [Fact]
    public void Wake_GivesOnEnableOnce_ParentFirst_WithoutASecondBeginOfPlay()
    {
        var rig = new Rig("E");
        rig.World.BeginPlay();
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(Events(Enable, rig.EntryOrder), rig.Journal.Events);
        Assert.False(rig.World.IsAsleep);
        rig.AssertAllActive(true);
        Assert.True(rig.Parent.HasBegunPlay);

        // A second wake does nothing.
        rig.Journal.Clear();
        EditorWorldSleepService.Wake(rig.World);
        Assert.Empty(rig.Journal.Events);
    }

    [Fact]
    public void Wake_GivesNothingToAnEntityDisabledDuringTheSleep_ButTheOthers_AndItsOwnEnableComesLater()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        // Disabling an entity that is already inactive raises nothing, and neither does the wake.
        rig.Child.IsEnabled = false;
        Assert.Empty(rig.Journal.Events);

        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(Events(Enable, ["ERoot", "EScene", "EListed"]), rig.Journal.Events);
        Assert.True(rig.Parent.IsActiveInWorld);
        Assert.False(rig.Child.IsActiveInWorld);
        Assert.False(rig.ChildRoot.IsActiveInWorld);

        rig.Journal.Clear();
        rig.Child.IsEnabled = true;
        Assert.Equal(Events(Enable, ["EChildRoot", "EChildListed"]), rig.Journal.Events);
    }

    [Fact]
    public void AnEntityEnteredDuringTheSleep_EntersInactive_AndActivatesAtTheWake()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        var late = new Rig("L", rig.Journal, enter: false);
        rig.Journal.Clear();

        // The immediate entry of the editor.
        EditorWorldEditingService.EnterWorld(rig.World, late.Parent, null);

        Assert.Equal(EntityWorldPhase.Entered, late.Parent.WorldPhase);
        Assert.Equal(EntityWorldPhase.Entered, late.Child.WorldPhase);
        Assert.False(late.Parent.IsActiveInWorld);
        Assert.False(late.Child.IsActiveInWorld);
        Assert.DoesNotContain(rig.Journal.Events, e => e.EndsWith(":" + Enable) || e.EndsWith(":" + Disable));
        Assert.Contains("LRoot:InitializeWithWorld", rig.Journal.Events);

        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(Join(Events(Enable, rig.EntryOrder), Events(Enable, late.EntryOrder)), rig.Journal.Events.Where(e => e.EndsWith(":" + Enable)).ToList());
        late.World.Clear();
        rig.AssertAllActive(true);
    }

    [Fact]
    public void AnEntityQueuedAndEnteredDuringTheSleep_StaysInactive_UntilTheWake()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        var queued = new Rig("Q", rig.Journal, enter: false);
        rig.Journal.Clear();

        rig.World.AddEntity(queued.Parent);
        rig.World.Update(1f / 60f);

        Assert.Equal(EntityWorldPhase.Entered, queued.Parent.WorldPhase);
        Assert.False(queued.Parent.IsActiveInWorld);
        Assert.DoesNotContain(rig.Journal.Events, e => e.EndsWith(":" + Enable));

        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(Events(Enable, queued.EntryOrder), rig.Journal.Events.Where(e => e.StartsWith("Q", StringComparison.Ordinal) && e.EndsWith(":" + Enable)).ToList());
        Assert.True(queued.Parent.IsActiveInWorld);
    }

    [Fact]
    public void AnEntityRemovedDuringTheSleep_GetsNoSecondOnDisable_JustItsDetach_AndTheWakeLeavesItAlone()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        rig.World.RemoveEntityImmediate(rig.Parent);

        Assert.Equal(Events(DetachCall, rig.EntryOrder), rig.Journal.Events);

        rig.Journal.Clear();
        EditorWorldSleepService.Wake(rig.World);
        Assert.Empty(rig.Journal.Events);
    }

    [Fact]
    public void AChildRemovedFromItsParentDuringTheSleep_GetsNoOnDisable_JustItsDetach()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        rig.Parent.RemoveChild(rig.Child);

        Assert.Equal(Events(DetachCall, ["EChildRoot", "EChildListed"]), rig.Journal.Events);
    }

    [Fact]
    public void AComponentAddedDuringTheSleep_IsInactive_AndGetsOnEnableAtTheWake_OneRemovedGetsNoOnDisable()
    {
        var rig = new Rig("E");
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        var added = new ComponentActivityLifecycleTests.ProbeComponent(rig.Journal, "Added");
        rig.Parent.AddComponent(added);
        rig.Parent.RemoveComponent(rig.Listed);

        Assert.False(added.IsActiveInWorld);
        Assert.Equal(
            ["Added:Attach", "Added:Initialize", "Added:InitializeWithWorld", "EListed:Detach"],
            rig.Journal.Events);

        rig.Journal.Clear();
        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(["ERoot:OnEnable", "EScene:OnEnable", "Added:OnEnable", "EChildRoot:OnEnable", "EChildListed:OnEnable"], rig.Journal.Events);
    }

    [Fact]
    public void ACallbackThatThrows_DoesNotStopTheSleepNorTheWake()
    {
        var rig = new Rig("E");
        rig.Listed.Probe.ThrowOnDisable = true;
        rig.Scene.Probe.ThrowOnEnable = true;
        rig.Journal.Clear();

        EditorWorldSleepService.Sleep(rig.World);

        Assert.Equal(Events(Disable, rig.ExitOrder), rig.Journal.Events);
        rig.Journal.Clear();

        EditorWorldSleepService.Wake(rig.World);

        Assert.Equal(Events(Enable, rig.EntryOrder), rig.Journal.Events);
    }

    [Fact]
    public void SleepAndWake_OfANullWorld_ThrowAnArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => EditorWorldSleepService.Sleep(null!));
        Assert.Throws<ArgumentNullException>(() => EditorWorldSleepService.Wake(null!));
    }

    // ================= the audio listener =================

    [Fact]
    public void TheListenerOfTheEditWorld_IsUnregisteredDuringTheSleep_AndOnlyThatOfThePlayWorldRemains()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var editListener = new AudioListenerComponent();
        editListener.BindServiceForTests(rig.Service);
        var editWorld = EntityLeavesWorldDetachTests.CreateWorld();
        EditorWorldEditingService.AddEntityReference(editWorld, new EntityReference { AssetId = Guid.Empty, Entity = new Entity { RootComponent = editListener } });
        Assert.True(editListener.IsRegistered);
        Assert.True(rig.Service.HasListener);

        EditorWorldSleepService.Sleep(editWorld);
        Assert.False(editListener.IsRegistered);
        Assert.False(rig.Service.HasListener);

        var playListener = new AudioListenerComponent { LocalPosition = new Vector3(0f, 0f, -2f) };
        playListener.BindServiceForTests(rig.Service);
        var playWorld = EntityLeavesWorldDetachTests.CreateWorld();
        var playEntity = new Entity { RootComponent = playListener };
        EditorWorldEditingService.AddEntityReference(playWorld, new EntityReference { AssetId = Guid.Empty, Entity = playEntity });
        Assert.True(playListener.IsRegistered);
        Assert.False(editListener.IsRegistered);

        // The play world goes away: the listener of the edit world does not linger in the service.
        playWorld.RemoveEntityImmediate(playEntity);
        Assert.False(playListener.IsRegistered);
        Assert.False(rig.Service.HasListener);

        EditorWorldSleepService.Wake(editWorld);
        Assert.True(editListener.IsRegistered);
        Assert.True(rig.Service.HasListener);
    }

    // ================= clear and close =================

    [Fact]
    public void ClearingASleepingWorld_DetachesWithoutASecondOnDisable_AndTheProxyOfTheWorldEndsOnce()
    {
        var rig = new Rig("E");
        rig.AttachWorldProxy();
        EditorWorldSleepService.Sleep(rig.World);
        rig.Journal.Clear();

        rig.World.Clear();
        rig.World.Clear();

        Assert.Equal(Join(["EWorldProxy:OnEndPlay"], Events(DetachCall, rig.EntryOrder)), rig.Journal.Events);
    }

    [Fact]
    public void CloseWorlds_DuringPlay_ClearsThePlayWorldFirst_ThenTheSleepingEditWorld_WithoutASecondOnDisable()
    {
        var journal = new ComponentActivityLifecycleTests.Journal();
        var edit = new Rig("E", journal);
        edit.AttachWorldProxy();
        var play = new Rig("P", journal);
        play.AttachWorldProxy();
        EditorWorldSleepService.Sleep(edit.World);
        play.World.BeginPlay();
        Assert.Equal(Events(Disable, edit.ExitOrder), journal.Events.Where(e => e.StartsWith("E", StringComparison.Ordinal) && e.EndsWith(":" + Disable)).ToList());
        journal.Clear();

        EditorWorldSleepService.CloseWorlds(edit.World, play.World);

        Assert.Equal(
            Join(
                ["PWorldProxy:OnEndPlay", "PParentProxy:OnEndPlay"],
                Events(Disable, play.ExitOrder),
                Events(DetachCall, play.EntryOrder),
                ["EWorldProxy:OnEndPlay"],
                Events(DetachCall, edit.EntryOrder)),
            journal.Events);
        Assert.Empty(play.World.Entities);
        Assert.Empty(edit.World.Entities);
    }

    [Fact]
    public void CloseWorlds_OutsidePlay_GivesOnDisableThenDetachOnce_AndTheProxyOfTheWorldEndsOnce()
    {
        var rig = new Rig("E");
        rig.AttachWorldProxy();
        rig.World.BeginPlay();
        rig.Journal.Clear();

        EditorWorldSleepService.CloseWorlds(rig.World, null);

        Assert.Equal(
            Join(
                ["EWorldProxy:OnEndPlay", "EParentProxy:OnEndPlay"],
                Events(Disable, rig.ExitOrder),
                Events(DetachCall, rig.EntryOrder)),
            rig.Journal.Events);

        // A second close does nothing more: nothing is attached, and the proxy of the world has ended.
        rig.Journal.Clear();
        EditorWorldSleepService.CloseWorlds(rig.World, null);
        Assert.Empty(rig.Journal.Events);
    }

    [Fact]
    public void CloseWorlds_WritesOneLineForEachWorldCleared_NamingIt()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);

        try
        {
            var edit = new Rig("E");
            var play = new Rig("P");

            EditorWorldSleepService.CloseWorlds(edit.World, play.World);

            Assert.Equal(
                [
                    $"{EditorWorldSleepService.ClosedWorldTracePrefix}play world 'PWorld'.",
                    $"{EditorWorldSleepService.ClosedWorldTracePrefix}edit world 'EWorld'.",
                ],
                logger.Infos.Where(i => i.StartsWith(EditorWorldSleepService.ClosedWorldTracePrefix, StringComparison.Ordinal)).ToList());
            Assert.Equal("CloseWorlds: cleared the play world 'PWorld'.", logger.Infos.First(i => i.Contains("play world")));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void CloseWorlds_IsNullSafe_ClearsAnAloneWorldOnce_AndWritesNothingForNoWorld()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);

        try
        {
            EditorWorldSleepService.CloseWorlds(null, null);
            Assert.Empty(logger.Infos);

            var only = new Rig("E");
            only.Journal.Clear();
            EditorWorldSleepService.CloseWorlds(null, only.World);
            Assert.Single(logger.Infos);
            Assert.Equal(Events(DetachCall, only.EntryOrder), only.Journal.Events.Where(e => e.EndsWith(":" + DetachCall)).ToList());

            // The same world given twice is cleared once.
            var same = new Rig("S");
            logger.Infos.Clear();
            EditorWorldSleepService.CloseWorlds(same.World, same.World);
            Assert.Single(logger.Infos);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void CloseWorlds_WithAWorldThatFailsToClear_LogsIt_AndStillClearsTheOther()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);

        try
        {
            var edit = new Rig("E");
            var play = new Rig("P");
            play.Parent.AddComponent(new FailingDetachComponent());
            edit.Journal.Clear();

            EditorWorldSleepService.CloseWorlds(edit.World, play.World);

            Assert.Contains(logger.Errors, e => e.Contains("Detach failed on purpose"));
            Assert.Equal(Events(DetachCall, edit.EntryOrder), edit.Journal.Events.Where(e => e.EndsWith(":" + DetachCall)).ToList());
            Assert.Single(logger.Infos, i => i.StartsWith(EditorWorldSleepService.ClosedWorldTracePrefix, StringComparison.Ordinal));
            Assert.Contains("edit world 'EWorld'", logger.Infos.Single(i => i.StartsWith(EditorWorldSleepService.ClosedWorldTracePrefix, StringComparison.Ordinal)));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }
}
