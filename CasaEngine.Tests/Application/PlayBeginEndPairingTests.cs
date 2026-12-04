using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0258, task B6: <c>OnBeginPlay</c> and <c>OnEndPlay</c> of the proxy of an entity are paired, on every path. A
/// recording proxy and a recording component (<c>OnEnable</c>, <c>OnDisable</c>, <c>Detach</c>) write in the same journal, so
/// each test reads the exact order of the calls an entity gets. The world's own proxy writes in it too, under the label "W".
/// </summary>
public class PlayBeginEndPairingTests
{
    private const string Begin = "OnBeginPlay";
    private const string End = "OnEndPlay";
    private const string Enable = "OnEnable";
    private const string Disable = "OnDisable";
    private const string DetachCall = "Detach";

    private sealed class RecordingProxy : GameplayProxy
    {
        private readonly List<string> _journal;
        private readonly string _label;

        public RecordingProxy(List<string> journal, string label)
        {
            _journal = journal;
            _label = label;
        }

        public bool ThrowOnBegin { get; set; }
        public bool ThrowOnEnd { get; set; }
        public Action<World>? WhenBegin { get; set; }
        public int Begins { get; private set; }
        public int Ends { get; private set; }

        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void Draw() { }
        public override void OnHit(CasaEngine.Framework.Physics.Collision collision) { }
        public override void OnHitEnded(CasaEngine.Framework.Physics.Collision collision) { }

        public override void OnBeginPlay(World world)
        {
            Begins++;
            _journal.Add($"{_label}:{Begin}");
            WhenBegin?.Invoke(world);

            if (ThrowOnBegin)
            {
                throw new InvalidOperationException("OnBeginPlay failed: " + _label);
            }
        }

        public override void OnEndPlay(World world)
        {
            Ends++;
            _journal.Add($"{_label}:{End}");

            if (ThrowOnEnd)
            {
                throw new InvalidOperationException("OnEndPlay failed: " + _label);
            }
        }

        public override IGameplayProxy Clone() => new RecordingProxy(_journal, _label);
    }

    private sealed class RecordingComponent : EntityComponent
    {
        private readonly List<string> _journal;
        private readonly string _label;

        public RecordingComponent(List<string> journal, string label)
        {
            _journal = journal;
            _label = label;
        }

        protected override void OnEnable() => _journal.Add($"{_label}:{Enable}");

        protected override void OnDisable() => _journal.Add($"{_label}:{Disable}");

        public override void Detach()
        {
            _journal.Add($"{_label}:{DetachCall}");
            base.Detach();
        }

        public override EntityComponent Clone() => new RecordingComponent(_journal, _label);
    }

    private sealed class Rig
    {
        public Rig(GameplayExecutionPolicy? policy = null)
        {
            // No game: Clear needs no physics system, and the policy is the world's own, as it is for the editor's play world.
            World = new World { Name = "PlayPairingWorld", ExecutionPolicyOverride = policy ?? GameplayExecutionPolicies.Runtime };
        }

        public List<string> Journal { get; } = [];
        public World World { get; }

        public RecordingProxy AttachWorldProxy(string label = "W")
        {
            var proxy = new RecordingProxy(Journal, label);
            SetWorldProxy(World, proxy);
            return proxy;
        }

        public Entity Make(string label, out RecordingProxy proxy)
        {
            var entity = new Entity { Name = label };
            proxy = new RecordingProxy(Journal, label);
            entity.SetGameplayProxy(proxy);
            entity.AddComponent(new RecordingComponent(Journal, label));
            return entity;
        }

        public Entity Make(string label) => Make(label, out _);

        /// <summary>The editor's immediate entry, which keeps the flags the entity has.</summary>
        public void Enter(Entity entity) => EditorWorldEditingService.EnterWorld(World, entity, null);

        public void Update() => World.Update(1f / 60f);

        public void Clear() => Journal.Clear();
    }

    private static void SetWorldProxy(World world, GameplayProxy proxy)
    {
        typeof(World).GetProperty(nameof(World.GameplayProxy), BindingFlags.Instance | BindingFlags.Public)!.SetValue(world, proxy);
    }

    private static string[] Of(List<string> journal, string label)
    {
        return journal.Where(e => e.StartsWith(label + ":", StringComparison.Ordinal)).ToArray();
    }

    // ================= begin =================

    [Fact]
    public void AnEntityPresentAtTheBegin_GetsOnBeginPlayAfterOnEnable_AndTheWorldProxyBeginsToo()
    {
        var rig = new Rig();
        var worldProxy = rig.AttachWorldProxy();
        var entity = rig.Make("E");
        rig.Enter(entity);
        Assert.Equal(["E:OnEnable"], rig.Journal);

        rig.World.BeginPlay();

        Assert.Equal(["E:OnEnable", "W:OnBeginPlay", "E:OnBeginPlay"], rig.Journal);
        Assert.Equal(1, worldProxy.Begins);
        Assert.True(entity.HasBegunPlay);
    }

    [Fact]
    public void BeginPlayTwice_BeginsAnEntityOnce()
    {
        var rig = new Rig();
        var entity = rig.Make("E");
        rig.Enter(entity);

        rig.World.BeginPlay();
        rig.World.BeginPlay();

        Assert.Equal(["E:OnEnable", "E:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void AnEntityAddedDuringPlay_GetsOnBeginPlayAfterItsOnEnable()
    {
        var rig = new Rig();
        rig.World.BeginPlay();

        rig.World.AddEntity(rig.Make("E"));
        rig.Update();

        Assert.Equal(["E:OnEnable", "E:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void AnEntityTheWorldProxyAddsInItsOnBeginPlay_BeginsOnceAtItsEntry()
    {
        var rig = new Rig();
        var worldProxy = rig.AttachWorldProxy();
        worldProxy.WhenBegin = world => world.AddEntity(rig.Make("Late"));

        rig.World.BeginPlay();
        Assert.Equal(["W:OnBeginPlay"], rig.Journal);

        rig.Update();

        Assert.Equal(["W:OnBeginPlay", "Late:OnEnable", "Late:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void ChildEntities_BeginParentFirst_AtTheBegin()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        var grandChild = rig.Make("G");
        child.AddChild(grandChild);
        parent.AddChild(child);
        rig.Enter(parent);
        rig.Journal.Clear();

        rig.World.BeginPlay();

        Assert.Equal(["P:OnBeginPlay", "C:OnBeginPlay", "G:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void ATreeThatEntersDuringPlay_BeginsEachEntityRightAfterItsOwnOnEnable_ParentFirst()
    {
        var rig = new Rig();
        rig.World.BeginPlay();
        var parent = rig.Make("P");
        parent.AddChild(rig.Make("C"));

        rig.Enter(parent);

        Assert.Equal(["P:OnEnable", "P:OnBeginPlay", "C:OnEnable", "C:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void AChildAddedDuringPlay_GetsOnBeginPlay()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Journal.Clear();

        parent.AddChild(rig.Make("C"));

        Assert.Equal(["C:OnEnable", "C:OnBeginPlay"], rig.Journal);
    }

    [Fact]
    public void AnEntityDisabledAtTheBegin_BeginsAtItsFirstActivation_AndNotAgainAfterAToggle()
    {
        var rig = new Rig();
        var entity = rig.Make("E");
        entity.IsEnabled = false;
        rig.Enter(entity);
        rig.World.BeginPlay();
        Assert.Empty(rig.Journal);
        Assert.False(entity.HasBegunPlay);

        entity.IsEnabled = true;
        Assert.Equal(["E:OnEnable", "E:OnBeginPlay"], rig.Journal);

        // A deactivation is not an end of play, so the next activation is not a new begin.
        entity.IsEnabled = false;
        entity.IsEnabled = true;
        Assert.Equal(["E:OnEnable", "E:OnBeginPlay", "E:OnDisable", "E:OnEnable"], rig.Journal);
        Assert.True(entity.HasBegunPlay);
    }

    [Fact]
    public void ADisabledChild_AndTheChildrenOfADisabledParent_BeginWhenTheyBecomeActive()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var disabledChild = rig.Make("D");
        disabledChild.IsEnabled = false;
        parent.AddChild(disabledChild);
        parent.AddChild(rig.Make("C"));
        rig.Enter(parent);
        rig.World.BeginPlay();
        Assert.Equal(["P:OnEnable", "C:OnEnable", "P:OnBeginPlay", "C:OnBeginPlay"], rig.Journal);

        rig.Journal.Clear();
        disabledChild.IsEnabled = true;
        Assert.Equal(["D:OnEnable", "D:OnBeginPlay"], rig.Journal);

        // A parent disabled at the begin: nothing under it begins until it is activated, then parent first.
        var rig2 = new Rig();
        var parent2 = rig2.Make("P");
        parent2.IsEnabled = false;
        parent2.AddChild(rig2.Make("C"));
        rig2.Enter(parent2);
        rig2.World.BeginPlay();
        Assert.Empty(rig2.Journal);

        parent2.IsEnabled = true;
        Assert.Equal(["P:OnEnable", "P:OnBeginPlay", "C:OnEnable", "C:OnBeginPlay"], rig2.Journal);
    }

    [Fact]
    public void AnEditorSimulationWorld_BeginsItsEntities_AnEditorPreviewWorldDoesNot()
    {
        var simulation = new Rig(GameplayExecutionPolicies.EditorSimulation);
        simulation.Enter(simulation.Make("E"));
        simulation.World.BeginPlay();
        Assert.Equal(["E:OnEnable", "E:OnBeginPlay"], simulation.Journal);

        var preview = new Rig(GameplayExecutionPolicies.EditorPreview);
        preview.Enter(preview.Make("E"));
        preview.World.BeginPlay();
        Assert.Equal(["E:OnEnable"], preview.Journal);
    }

    // ================= end, path by path =================

    private static (Rig Rig, Entity Entity, RecordingProxy Proxy) BegunEntity(string label = "E")
    {
        var rig = new Rig();
        var entity = rig.Make(label, out var proxy);
        rig.Enter(entity);
        rig.World.BeginPlay();
        rig.Clear();
        return (rig, entity, proxy);
    }

    [Fact]
    public void RemoveEntityThenUpdate_EndsPlayThenDisablesThenDetaches()
    {
        var (rig, entity, _) = BegunEntity();

        rig.World.RemoveEntity(entity);
        Assert.Equal(["E:OnEndPlay", "E:OnDisable"], rig.Journal);

        rig.Update();

        Assert.Equal(["E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
        Assert.False(entity.HasBegunPlay);
        Assert.Empty(rig.World.Entities);
    }

    [Fact]
    public void DestroyOfAChildThenUpdate_EndsPlayThenDisablesThenDetaches_AndTheParentIsUntouched()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Clear();

        child.Destroy();
        Assert.Equal(["C:OnEndPlay", "C:OnDisable"], rig.Journal);

        rig.Update();

        Assert.Equal(["C:OnEndPlay", "C:OnDisable", "C:Detach"], rig.Journal);
        Assert.True(parent.HasBegunPlay);
        Assert.Empty(parent.Children);
    }

    [Fact]
    public void DestroyOfAParent_EndsPlayOfItsChildrenBeforeItself_BeforeTheDisableCascade()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var first = rig.Make("C1");
        var second = rig.Make("C2");
        parent.AddChild(first);
        parent.AddChild(second);
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Clear();

        rig.World.RemoveEntity(parent);

        // End of play: the children, the last first, then the parent; then the cascade of OnDisable in the same order.
        Assert.Equal(
            ["C2:OnEndPlay", "C1:OnEndPlay", "P:OnEndPlay", "C2:OnDisable", "C1:OnDisable", "P:OnDisable"],
            rig.Journal);

        rig.Update();

        Assert.Equal(1, Of(rig.Journal, "C1").Count(e => e.EndsWith(End)));
        Assert.Equal(1, Of(rig.Journal, "C2").Count(e => e.EndsWith(End)));
        Assert.Equal(1, Of(rig.Journal, "P").Count(e => e.EndsWith(End)));
    }

    [Fact]
    public void TheEditorsLeaveWorld_EndsPlayThenDisablesThenDetaches_AndTheUndoBeginsAgain()
    {
        var (rig, entity, _) = BegunEntity();

        var flags = EditorWorldEditingService.LeaveWorld(rig.World, entity);

        Assert.Equal(["E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
        Assert.False(entity.HasBegunPlay);

        rig.Clear();
        EditorWorldEditingService.EnterWorld(rig.World, entity, null, flags);

        Assert.Equal(["E:OnEnable", "E:OnBeginPlay"], rig.Journal);
        Assert.True(entity.HasBegunPlay);
    }

    [Fact]
    public void TheEditorsLeaveWorldOfAChild_EndsPlayOfTheChildOnly()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Clear();

        EditorWorldEditingService.LeaveWorld(rig.World, child);

        Assert.Equal(["C:OnEndPlay", "C:OnDisable", "C:Detach"], rig.Journal);
        Assert.True(parent.HasBegunPlay);
    }

    [Fact]
    public void Clear_EndsTheWorldProxyFirst_ThenTheEntityEndsDisablesAndDetaches()
    {
        var rig = new Rig();
        rig.AttachWorldProxy();
        rig.Enter(rig.Make("E"));
        rig.World.BeginPlay();
        rig.Clear();

        rig.World.Clear();

        Assert.Equal(["W:OnEndPlay", "E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
    }

    [Fact]
    public void Clear_EndsEveryBegunEntityOnce_BeforeItsOwnOnDisable_AndBeforeAnyEntityIsTornDown()
    {
        var rig = new Rig();
        rig.Enter(rig.Make("A"));
        var parent = rig.Make("B");
        parent.AddChild(rig.Make("BC"));
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Clear();

        rig.World.Clear();

        // The ends are sent while the world is still whole (children before their parent); the teardown follows.
        Assert.Equal(["A:OnEndPlay", "BC:OnEndPlay", "B:OnEndPlay"], rig.Journal.Take(3));
        foreach (var label in new[] { "A", "B", "BC" })
        {
            var calls = Of(rig.Journal, label);
            Assert.Equal(1, calls.Count(e => e.EndsWith(End)));
            Assert.True(Array.IndexOf(calls, label + ":" + End) < Array.IndexOf(calls, label + ":" + Disable));
            Assert.True(Array.IndexOf(calls, label + ":" + Disable) < Array.IndexOf(calls, label + ":" + DetachCall));
        }
    }

    [Fact]
    public void RemoveChildWithoutDestroy_EndsPlayThenDisablesThenDetaches()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.World.BeginPlay();
        rig.Clear();

        parent.RemoveChild(child);

        Assert.Equal(["C:OnEndPlay", "C:OnDisable", "C:Detach"], rig.Journal);
        Assert.False(child.HasBegunPlay);
    }

    [Fact]
    public void AnEntityDisabledThenRemoved_GetsItsEndAtTheExit_AfterItsEarlierOnDisable()
    {
        var (rig, entity, _) = BegunEntity();

        entity.IsEnabled = false;
        Assert.Equal(["E:OnDisable"], rig.Journal);

        rig.World.RemoveEntity(entity);
        rig.Update();

        Assert.Equal(["E:OnDisable", "E:OnEndPlay", "E:Detach"], rig.Journal);
    }

    [Fact]
    public void AChildDisabledThenRemovedByRemoveChild_GetsItsEndAtTheExit_AfterItsEarlierOnDisable()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.World.BeginPlay();
        child.IsEnabled = false;
        rig.Clear();

        parent.RemoveChild(child);

        Assert.Equal(["C:OnEndPlay", "C:Detach"], rig.Journal);
    }

    [Fact]
    public void DestroyThenReActivateBeforeTheRemoval_EndsThenBeginsAgain_AndTheEntityStays()
    {
        var (rig, entity, _) = BegunEntity();

        entity.Destroy();
        Assert.Equal(["E:OnEndPlay", "E:OnDisable"], rig.Journal);

        entity.ReActivate();
        Assert.Equal(["E:OnEndPlay", "E:OnDisable", "E:OnEnable", "E:OnBeginPlay"], rig.Journal);

        rig.Update();

        Assert.Equal(["E:OnEndPlay", "E:OnDisable", "E:OnEnable", "E:OnBeginPlay"], rig.Journal);
        Assert.Contains(entity, rig.World.Entities);
        Assert.True(entity.HasBegunPlay);
    }

    [Fact]
    public void DestroyTwice_AndTheRemovalAfterIt_SendTheEndOnce()
    {
        var (rig, entity, proxy) = BegunEntity();

        entity.Destroy();
        entity.Destroy();
        rig.World.RemoveEntity(entity);
        rig.Update();

        Assert.Equal(1, proxy.Ends);
    }

    [Fact]
    public void ADeactivation_IsNotAnEndOfPlay()
    {
        var (rig, entity, proxy) = BegunEntity();

        entity.IsEnabled = false;
        entity.IsEnabled = true;

        Assert.Equal(0, proxy.Ends);
        Assert.Equal(["E:OnDisable", "E:OnEnable"], rig.Journal);
    }

    [Fact]
    public void ARemovedChildAddedAgainDuringPlay_BeginsAgain()
    {
        var rig = new Rig();
        var parent = rig.Make("P");
        var child = rig.Make("C");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.World.BeginPlay();
        parent.RemoveChild(child);
        rig.Clear();

        parent.AddChild(child);

        Assert.Equal(["C:OnEnable", "C:OnBeginPlay"], rig.Journal);
    }

    // ================= the world =================

    [Fact]
    public void AWorldClearedTwice_EndsItsProxyOnce_AndEachEntityOnce()
    {
        var rig = new Rig();
        var worldProxy = rig.AttachWorldProxy();
        var entity = rig.Make("E", out var entityProxy);
        rig.Enter(entity);
        rig.World.BeginPlay();

        rig.World.Clear();
        rig.World.Clear();

        Assert.Equal(1, worldProxy.Ends);
        Assert.Equal(1, entityProxy.Ends);
        Assert.Equal(["E:OnEnable", "W:OnBeginPlay", "E:OnBeginPlay", "W:OnEndPlay", "E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
    }

    [Fact]
    public void AWorldReloadedWithANewProxy_SendsTheEndOnceMore_WithTheNewProxy()
    {
        var rig = new Rig();
        var first = rig.AttachWorldProxy("W1");
        rig.World.BeginPlay();
        rig.World.Clear();

        // What LoadContent does: CreateGameplayProxy replaces the proxy.
        var second = rig.AttachWorldProxy("W2");
        rig.World.BeginPlay();
        rig.World.Clear();
        rig.World.Clear();

        Assert.Equal(1, first.Ends);
        Assert.Equal(1, second.Ends);
        Assert.Equal(["W1:OnBeginPlay", "W1:OnEndPlay", "W2:OnBeginPlay", "W2:OnEndPlay"], rig.Journal);
    }

    [Fact]
    public void AWorldThatNeverBegan_EndsItsProxyOnceAtItsFirstClear_AndNoEntity()
    {
        var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var worldProxy = rig.AttachWorldProxy();
        var entity = rig.Make("E", out var entityProxy);
        rig.Enter(entity);
        rig.World.BeginPlay();

        rig.World.Clear();
        rig.World.Clear();

        Assert.Equal(0, worldProxy.Begins);
        Assert.Equal(1, worldProxy.Ends);
        Assert.Equal(0, entityProxy.Begins);
        Assert.Equal(0, entityProxy.Ends);
        Assert.Equal(["E:OnEnable", "W:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
    }

    [Fact]
    public void InAPreviewWorld_NoExitOfAnEntityEndsPlay()
    {
        var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var parent = rig.Make("P");
        var child = rig.Make("C");
        var other = rig.Make("O");
        parent.AddChild(child);
        rig.Enter(parent);
        rig.Enter(other);
        rig.Clear();

        parent.RemoveChild(child);
        rig.World.RemoveEntity(other);
        rig.Update();
        EditorWorldEditingService.LeaveWorld(rig.World, parent);

        Assert.DoesNotContain(rig.Journal, e => e.EndsWith(Begin) || e.EndsWith(End));
    }

    [Fact]
    public void AnEntityThatEntersAfterAClear_NeverBegan_SoItsExitSendsNoEnd()
    {
        var rig = new Rig();
        rig.World.BeginPlay();
        rig.World.Clear();
        rig.Clear();

        var entity = rig.Make("E", out var proxy);
        rig.Enter(entity);
        rig.World.Clear();

        Assert.Equal(0, proxy.Begins);
        Assert.Equal(0, proxy.Ends);
        Assert.Equal(["E:OnEnable", "E:OnDisable", "E:Detach"], rig.Journal);
    }

    [Fact]
    public void AnEntityBegunBeforeTheClear_IsEndedByIt_ThenABeginPlayOfTheReusedWorldBeginsNewEntities()
    {
        var rig = new Rig();
        var first = rig.Make("A", out var firstProxy);
        rig.Enter(first);
        rig.World.BeginPlay();
        rig.World.Clear();
        Assert.Equal(1, firstProxy.Ends);

        var second = rig.Make("B", out var secondProxy);
        rig.Enter(second);
        rig.World.BeginPlay();
        rig.World.Clear();

        Assert.Equal(1, secondProxy.Begins);
        Assert.Equal(1, secondProxy.Ends);
        Assert.Equal(1, firstProxy.Begins);
        Assert.Equal(1, firstProxy.Ends);
    }

    // ================= exceptions =================

    [Fact]
    public void AnOnEndPlayThatThrows_IsLogged_AndTheExitGoesToItsEnd()
    {
        var (rig, entity, proxy) = BegunEntity();
        proxy.ThrowOnEnd = true;

        rig.World.RemoveEntity(entity);
        rig.Update();

        Assert.Equal(["E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
        Assert.Empty(rig.World.Entities);
    }

    [Fact]
    public void AnOnEndPlayThatThrows_DoesNotStopTheClear_NorTheEndsOfTheOthers()
    {
        var rig = new Rig();
        var worldProxy = rig.AttachWorldProxy();
        worldProxy.ThrowOnEnd = true;
        var failing = rig.Make("A", out var failingProxy);
        failingProxy.ThrowOnEnd = true;
        rig.Enter(failing);
        rig.Enter(rig.Make("B"));
        rig.World.BeginPlay();
        rig.Clear();

        var exception = Record.Exception(() => rig.World.Clear());

        Assert.Null(exception);
        Assert.Contains("B:OnEndPlay", rig.Journal);
        Assert.Contains("A:Detach", rig.Journal);
        Assert.Contains("B:Detach", rig.Journal);
        Assert.Empty(rig.World.Entities);
    }

    [Fact]
    public void AnOnBeginPlayThatThrowsAtTheEntry_RollsTheEntryBack_AndThePairingHolds()
    {
        var rig = new Rig();
        rig.World.BeginPlay();
        var entity = rig.Make("E", out var proxy);
        proxy.ThrowOnBegin = true;

        rig.World.AddEntity(entity);
        rig.Update();

        // The begin was started, so the rollback ends it, then disables and detaches like any exit.
        Assert.Equal(["E:OnEnable", "E:OnBeginPlay", "E:OnEndPlay", "E:OnDisable", "E:Detach"], rig.Journal);
        Assert.Empty(rig.World.Entities);
        Assert.False(entity.HasBegunPlay);
    }

    [Fact]
    public void AnOnBeginPlayThatThrowsOnAToggle_GoesUpToTheCaller_WithTheEntityBegun()
    {
        var rig = new Rig();
        var entity = rig.Make("E", out var proxy);
        entity.IsEnabled = false;
        rig.Enter(entity);
        rig.World.BeginPlay();
        proxy.ThrowOnBegin = true;

        Assert.Throws<InvalidOperationException>(() => entity.IsEnabled = true);

        Assert.True(entity.IsActiveInWorld);
        Assert.True(entity.HasBegunPlay);
        Assert.Equal(1, proxy.Begins);

        rig.World.RemoveEntity(entity);
        Assert.Equal(1, proxy.Ends);
    }

    [Fact]
    public void AnOnBeginPlayThatThrowsInTheWorldBeginPlay_StillBeginsTheOtherEntities_ThenTheExceptionGoesUp()
    {
        var rig = new Rig();
        var failing = rig.Make("A", out var failingProxy);
        failingProxy.ThrowOnBegin = true;
        rig.Enter(failing);
        rig.Enter(rig.Make("B"));

        Assert.Throws<InvalidOperationException>(() => rig.World.BeginPlay());

        Assert.Contains("A:OnBeginPlay", rig.Journal);
        Assert.Contains("B:OnBeginPlay", rig.Journal);
    }
}
