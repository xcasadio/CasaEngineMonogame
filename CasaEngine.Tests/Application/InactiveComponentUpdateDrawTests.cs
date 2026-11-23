using System.Collections;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0165, task B3: an inactive entity (not entered, leaving, disabled in the hierarchy) is neither updated nor drawn,
/// nor are its components, its children and its gameplay proxy; its coroutines wait, and its lights are not collected.
/// A tree of three entities (grandparent, parent, child) each carries a counting root component, a counting plain component
/// and a counting proxy, and is entered through the editor's immediate entry (no GPU).
/// </summary>
public class InactiveComponentUpdateDrawTests
{
    // ---- counting pieces ----

    internal sealed class Counts
    {
        public int RootUpdates;
        public int RootDraws;
        public int PlainUpdates;
        public int ProxyUpdates;
        public int ProxyDraws;

        public int Updates => RootUpdates + PlainUpdates + ProxyUpdates;

        public int Draws => RootDraws + ProxyDraws;
    }

    internal sealed class CountingScene : TransformComponent
    {
        public CountingScene(Counts counts)
        {
            Counts = counts;
        }

        public Counts Counts { get; }

        /// <summary>Runs in <c>OnDisable</c>: lets a test update and draw the entity while it is leaving.</summary>
        public Action<CountingScene>? WhenDisabled { get; set; }

        public override void Update(float elapsedTime)
        {
            Counts.RootUpdates++;
            base.Update(elapsedTime);
        }

        public override void Draw(float elapsedTime)
        {
            Counts.RootDraws++;
            base.Draw(elapsedTime);
        }

        protected override void OnDisable() => WhenDisabled?.Invoke(this);
    }

    internal sealed class CountingPlain : EntityComponent
    {
        public CountingPlain(Counts counts)
        {
            Counts = counts;
        }

        public Counts Counts { get; }

        public override void Update(float elapsedTime)
        {
            Counts.PlainUpdates++;
            base.Update(elapsedTime);
        }

        public override EntityComponent Clone() => new CountingPlain(Counts);

        public CoroutineHandle Start(IEnumerator routine) => StartCoroutine(routine);
    }

    internal sealed class CountingProxy : GameplayProxy
    {
        private readonly Counts _counts;

        public CountingProxy(Counts counts)
        {
            _counts = counts;
        }

        public override void InitializeWithWorld(World world)
        {
        }

        public override void Update(float elapsedTime) => _counts.ProxyUpdates++;

        public override void Draw() => _counts.ProxyDraws++;

        public override void OnHit(CasaEngine.Framework.Physics.Collision collision)
        {
        }

        public override void OnHitEnded(CasaEngine.Framework.Physics.Collision collision)
        {
        }

        public override void OnBeginPlay(World world)
        {
        }

        public override void OnEndPlay(World world)
        {
        }

        public override IGameplayProxy Clone() => throw new NotSupportedException();
    }

    internal sealed class Node
    {
        public Node(string name)
        {
            Counts = new Counts();
            Scene = new CountingScene(Counts);
            Plain = new CountingPlain(Counts);
            Entity = new Entity { Name = name, RootComponent = Scene };
            Entity.AddComponent(Plain);
            Entity.SetGameplayProxy(new CountingProxy(Counts));
        }

        public Counts Counts { get; }
        public CountingScene Scene { get; }
        public CountingPlain Plain { get; }
        public Entity Entity { get; }
    }

    internal sealed class Tree
    {
        public World World { get; } = EntityLeavesWorldDetachTests.CreateWorld();
        public Node Grand { get; } = new("Grand");
        public Node Parent { get; } = new("Parent");
        public Node Child { get; } = new("Child");

        public Node[] All => [Grand, Parent, Child];

        public Tree(bool enter = true)
        {
            Grand.Entity.AddChild(Parent.Entity);
            Parent.Entity.AddChild(Child.Entity);

            if (enter)
            {
                EditorWorldEditingService.AddEntity(World, Grand.Entity);
            }
        }

        public void UpdateWorld() => World.Update(1f / 60f);

        public void DrawEntities() => Grand.Entity.Draw(0f);
    }

    private static void AssertCounts(Node node, int updates, int draws)
    {
        Assert.Equal(updates, node.Counts.RootUpdates);
        Assert.Equal(updates, node.Counts.PlainUpdates);
        Assert.Equal(updates, node.Counts.ProxyUpdates);
        Assert.Equal(draws, node.Counts.RootDraws);
        Assert.Equal(draws, node.Counts.ProxyDraws);
    }

    // ================= update and draw =================

    [Fact]
    public void AnActiveTree_IsUpdatedAndDrawn()
    {
        var tree = new Tree();

        tree.UpdateWorld();
        tree.DrawEntities();

        foreach (var node in tree.All)
        {
            AssertCounts(node, 1, 1);
        }
    }

    [Fact]
    public void ADisabledEntity_IsNotUpdatedNorDrawn_ItsComponentsAndItsProxyNeither_AndItsParentsStillAre()
    {
        var tree = new Tree();
        tree.Child.Entity.IsEnabled = false;

        tree.UpdateWorld();
        tree.DrawEntities();

        AssertCounts(tree.Grand, 1, 1);
        AssertCounts(tree.Parent, 1, 1);
        AssertCounts(tree.Child, 0, 0);
    }

    [Fact]
    public void ADisabledParent_StopsTheUpdateAndTheDrawOfItsChild_ButNotOfItsOwnParent()
    {
        var tree = new Tree();
        tree.Parent.Entity.IsEnabled = false;

        tree.UpdateWorld();
        tree.DrawEntities();

        AssertCounts(tree.Grand, 1, 1);
        AssertCounts(tree.Parent, 0, 0);
        AssertCounts(tree.Child, 0, 0);
    }

    [Fact]
    public void ADisabledGrandparent_StopsTheWholeTree()
    {
        var tree = new Tree();
        tree.Grand.Entity.IsEnabled = false;

        tree.UpdateWorld();
        tree.DrawEntities();

        foreach (var node in tree.All)
        {
            AssertCounts(node, 0, 0);
        }
    }

    [Fact]
    public void ReEnabling_ResumesTheUpdateAndTheDraw_AtEachLevel()
    {
        var tree = new Tree();
        tree.Grand.Entity.IsEnabled = false;
        tree.UpdateWorld();
        tree.DrawEntities();
        tree.Grand.Entity.IsEnabled = true;

        tree.UpdateWorld();
        tree.DrawEntities();

        foreach (var node in tree.All)
        {
            AssertCounts(node, 1, 1);
        }

        tree.Parent.Entity.IsEnabled = false;
        tree.UpdateWorld();
        tree.DrawEntities();
        tree.Parent.Entity.IsEnabled = true;
        tree.Child.Entity.IsEnabled = false;
        tree.UpdateWorld();
        tree.DrawEntities();
        tree.Child.Entity.IsEnabled = true;
        tree.UpdateWorld();
        tree.DrawEntities();

        AssertCounts(tree.Grand, 4, 4);
        AssertCounts(tree.Parent, 3, 3);
        AssertCounts(tree.Child, 2, 2);
    }

    [Fact]
    public void ADisabledEntity_ThatIsEnteredWhileDisabled_IsNotUpdatedNorDrawnUntilItIsEnabled()
    {
        var tree = new Tree(enter: false);
        tree.Parent.Entity.IsEnabled = false;
        EditorWorldEditingService.AddEntity(tree.World, tree.Grand.Entity);

        tree.UpdateWorld();
        tree.DrawEntities();
        AssertCounts(tree.Parent, 0, 0);
        AssertCounts(tree.Child, 0, 0);

        tree.Parent.Entity.IsEnabled = true;
        tree.UpdateWorld();
        tree.DrawEntities();

        AssertCounts(tree.Parent, 1, 1);
        AssertCounts(tree.Child, 1, 1);
    }

    [Fact]
    public void AnEntityThatNeverEnteredAWorld_IsNotUpdatedNorDrawn_EvenWhenCalledDirectly()
    {
        var tree = new Tree(enter: false);

        tree.Grand.Entity.Update(0.1f);
        tree.Grand.Entity.Draw(0f);

        foreach (var node in tree.All)
        {
            AssertCounts(node, 0, 0);
        }

        // Initialized with a world is not entered: the entity becomes active only through an entry path of the engine.
        tree.Grand.Entity.InitializeWithWorld(tree.World);
        tree.Grand.Entity.Update(0.1f);
        tree.Grand.Entity.Draw(0f);

        foreach (var node in tree.All)
        {
            AssertCounts(node, 0, 0);
        }
    }

    [Fact]
    public void AnEntityThatLeftTheWorld_IsNotUpdatedNorDrawn()
    {
        var tree = new Tree();
        tree.UpdateWorld();
        tree.DrawEntities();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Grand.Entity);
        tree.Grand.Entity.Update(0.1f);
        tree.Grand.Entity.Draw(0f);

        foreach (var node in tree.All)
        {
            AssertCounts(node, 1, 1);
        }
    }

    [Fact]
    public void AnEntityThatIsLeaving_IsNotUpdatedNorDrawn_WhileItsComponentsGetOnDisable()
    {
        var tree = new Tree();
        var disables = 0;
        foreach (var node in tree.All)
        {
            var current = node;
            current.Scene.WhenDisabled = _ =>
            {
                disables++;
                current.Entity.Update(0.1f);
                current.Entity.Draw(0f);
            };
        }

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Grand.Entity);

        Assert.Equal(3, disables);
        foreach (var node in tree.All)
        {
            AssertCounts(node, 0, 0);
        }
    }

    [Fact]
    public void AnInvisibleEntity_IsStillUpdated_ButNotDrawn()
    {
        var tree = new Tree();
        tree.Child.Entity.IsVisible = false;

        tree.UpdateWorld();
        tree.DrawEntities();

        AssertCounts(tree.Child, 1, 0);
        AssertCounts(tree.Parent, 1, 1);
    }

    [Fact]
    public void TheWorldDraw_SkipsADisabledEntity_AndDrawsItAgainWhenEnabled()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var node = new Node("Drawn");
        EditorWorldEditingService.AddEntity(world, node.Entity);

        var camera = new PerspectiveCameraComponent { LocalPosition = new Vector3(0f, 0f, 10f), FarPlane = 100f, NearPlane = 0.1f };
        camera.OnScreenResized(64, 64);
        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64));

        world.Draw(in frame);
        Assert.Equal(1, node.Counts.RootDraws);

        node.Entity.IsEnabled = false;
        world.Draw(in frame);
        Assert.Equal(1, node.Counts.RootDraws);

        node.Entity.IsEnabled = true;
        world.Draw(in frame);
        Assert.Equal(2, node.Counts.RootDraws);
    }

    [Fact]
    public void TheWorldUpdate_DoesNotUpdateADisabledEntity_AndUpdatesItOnceEnabled()
    {
        var tree = new Tree();
        var entity = tree.Grand.Entity;
        entity.IsEnabled = false;

        tree.UpdateWorld();
        tree.UpdateWorld();
        AssertCounts(tree.Grand, 0, 0);

        entity.IsEnabled = true;
        tree.UpdateWorld();

        AssertCounts(tree.Grand, 1, 0);
    }

    // ================= coroutines =================

    private static CoroutineUpdateContext Context(long frame) => new(0.1f, 0.1f, 1f, frame);

    private static IEnumerator Count(int[] counter)
    {
        while (true)
        {
            counter[0]++;
            yield return null;
        }
    }

    private static IEnumerator WaitThenMark(float seconds, int[] counter)
    {
        yield return new WaitForSeconds(seconds);
        counter[0]++;
    }

    private static void RunFrames(World world, ref long frame, int count)
    {
        for (var i = 0; i < count; i++)
        {
            frame++;
            world.CoroutineManager.Update(Context(frame));
        }
    }

    [Fact]
    public void TheCoroutineOfADisabledEntity_IsSuspended_ThenResumesWhenItIsEnabledAgain()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        var handle = tree.Parent.Entity.StartCoroutine(Count(counter));
        RunFrames(tree.World, ref frame, 3);
        Assert.Equal(3, counter[0]);

        tree.Parent.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 5);

        Assert.Equal(3, counter[0]);
        Assert.True(tree.World.CoroutineManager.IsRunning(handle));

        tree.Parent.Entity.IsEnabled = true;
        RunFrames(tree.World, ref frame, 2);

        Assert.Equal(5, counter[0]);
        Assert.True(tree.World.CoroutineManager.IsRunning(handle));
    }

    [Fact]
    public void ASuspendedWait_DoesNotCountDown()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        tree.Parent.Entity.StartCoroutine(WaitThenMark(0.5f, counter));
        RunFrames(tree.World, ref frame, 2); // 0.2 s of the wait

        tree.Parent.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 20); // 2 s of a disabled entity

        Assert.Equal(0, counter[0]);

        tree.Parent.Entity.IsEnabled = true;
        RunFrames(tree.World, ref frame, 2);
        Assert.Equal(0, counter[0]);
        RunFrames(tree.World, ref frame, 2);
        Assert.Equal(1, counter[0]);
    }

    [Fact]
    public void TheCoroutineOfAComponentOfADisabledChild_IsSuspended_AlsoThroughAParentAndAGrandparent()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        tree.Child.Plain.Start(Count(counter));
        RunFrames(tree.World, ref frame, 2);
        Assert.Equal(2, counter[0]);

        tree.Child.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 3);
        Assert.Equal(2, counter[0]);
        tree.Child.Entity.IsEnabled = true;
        RunFrames(tree.World, ref frame, 1);
        Assert.Equal(3, counter[0]);

        tree.Parent.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 3);
        Assert.Equal(3, counter[0]);
        tree.Parent.Entity.IsEnabled = true;
        RunFrames(tree.World, ref frame, 1);
        Assert.Equal(4, counter[0]);

        tree.Grand.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 3);
        Assert.Equal(4, counter[0]);
        tree.Grand.Entity.IsEnabled = true;
        RunFrames(tree.World, ref frame, 1);
        Assert.Equal(5, counter[0]);
    }

    [Fact]
    public void TheCoroutineOfASceneComponentOfADisabledEntity_IsSuspended()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        tree.World.CoroutineManager.StartCoroutine(Count(counter), tree.Child.Scene);

        tree.Child.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 3);

        Assert.Equal(0, counter[0]);
    }

    [Fact]
    public void ACoroutineThatDoesNotBelongToAnEntityOrAComponent_KeepsRunningWhateverTheEntitiesDo()
    {
        var tree = new Tree();
        var counters = new int[4][];
        long frame = 0;
        var manager = tree.World.CoroutineManager;
        for (var i = 0; i < counters.Length; i++)
        {
            counters[i] = new int[1];
        }

        manager.StartCoroutine(Count(counters[0]));                  // no owner
        manager.StartCoroutine(Count(counters[1]), tree.World);      // owned by the world
        manager.StartCoroutine(Count(counters[2]), new object());    // owned by something else (a director, say)
        manager.StartCoroutine(Count(counters[3]), "text");

        tree.Grand.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 4);

        foreach (var counter in counters)
        {
            Assert.Equal(4, counter[0]);
        }
    }

    [Fact]
    public void TheCoroutineOfAnEntityThatNeverEntered_DoesNotAdvance()
    {
        var tree = new Tree(enter: false);
        var counter = new int[1];
        long frame = 0;
        tree.Grand.Entity.InitializeWithWorld(tree.World); // initialized with the world, not entered
        tree.Grand.Entity.StartCoroutine(Count(counter));

        RunFrames(tree.World, ref frame, 3);

        Assert.Equal(0, counter[0]);
    }

    [Fact]
    public void TheCoroutinesOfADisabledEntity_AreStoppedWhenItLeavesTheWorld()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        var entityHandle = tree.Parent.Entity.StartCoroutine(Count(counter));
        var componentHandle = tree.Child.Plain.Start(Count(counter));
        RunFrames(tree.World, ref frame, 1);
        tree.Parent.Entity.IsEnabled = false;
        RunFrames(tree.World, ref frame, 2);
        Assert.True(tree.World.CoroutineManager.IsRunning(entityHandle));
        Assert.True(tree.World.CoroutineManager.IsRunning(componentHandle));

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Grand.Entity);

        Assert.False(tree.World.CoroutineManager.IsRunning(entityHandle));
        Assert.False(tree.World.CoroutineManager.IsRunning(componentHandle));
    }

    [Fact]
    public void TheCoroutinesOfAnActiveEntity_AreStoppedWhenItLeavesTheWorld()
    {
        var tree = new Tree();
        var counter = new int[1];
        long frame = 0;
        var entityHandle = tree.Parent.Entity.StartCoroutine(Count(counter));
        var componentHandle = tree.Child.Plain.Start(Count(counter));
        RunFrames(tree.World, ref frame, 1);

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Grand.Entity);

        Assert.False(tree.World.CoroutineManager.IsRunning(entityHandle));
        Assert.False(tree.World.CoroutineManager.IsRunning(componentHandle));
    }

    [Fact]
    public void TheDebugInfoOfASuspendedCoroutine_ReadsWaiting()
    {
        var tree = new Tree();
        var counter = new int[1];
        tree.Parent.Entity.StartCoroutine(Count(counter), "Counter"); // never run: without the suspension it would read Running
        tree.Parent.Entity.IsEnabled = false;

        var info = Assert.Single(tree.World.CoroutineManager.GetActiveCoroutines());

        Assert.Equal("Waiting", info.State);
        Assert.True(info.IsPaused);
    }

    // ================= lights =================

    internal sealed class CountingLight : TransformComponent, IRenderLightSource
    {
        public int Appends { get; private set; }

        /// <summary>Runs at the end of <c>InitializeWithWorld</c>: the entity is in the world's list but has not entered yet.</summary>
        public Action? WhenEntering { get; set; }

        public void AppendLights(LightingContext lightingContext) => Appends++;

        public override void InitializeWithWorld(World world)
        {
            base.InitializeWithWorld(world);
            WhenEntering?.Invoke();
        }
    }

    private static int Collect(World world, CountingLight light)
    {
        var before = light.Appends;
        WorldLightCollector.Collect(world, new LightingContext(), default(ResolvedEnvironmentSettings));
        return light.Appends - before;
    }

    private static (Entity Entity, CountingLight Light) LightEntity(string name)
    {
        var light = new CountingLight();
        return (new Entity { Name = name, RootComponent = light }, light);
    }

    [Fact]
    public void TheLightOfAnActiveEntity_IsCollected()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var (entity, light) = LightEntity("Lamp");
        EditorWorldEditingService.AddEntity(world, entity);

        Assert.Equal(1, Collect(world, light));
    }

    [Fact]
    public void TheLightOfADisabledEntity_IsNotCollected_AndIsAgainWhenEnabled()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var (entity, light) = LightEntity("Lamp");
        EditorWorldEditingService.AddEntity(world, entity);

        entity.IsEnabled = false;
        Assert.Equal(0, Collect(world, light));

        entity.IsEnabled = true;
        Assert.Equal(1, Collect(world, light));
    }

    [Fact]
    public void TheLightOfAChildOfADisabledParent_AndOfAGrandchild_IsNotCollected()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var grand = new Entity { Name = "Grand" };
        var parent = new Entity { Name = "Parent" };
        var (child, childLight) = LightEntity("ChildLamp");
        var (grandchild, grandchildLight) = LightEntity("GrandchildLamp");
        grand.AddChild(parent);
        parent.AddChild(child);
        child.AddChild(grandchild);
        EditorWorldEditingService.AddEntity(world, grand);
        Assert.Equal(1, Collect(world, childLight));
        Assert.Equal(1, Collect(world, grandchildLight));

        parent.IsEnabled = false;

        Assert.Equal(0, Collect(world, childLight));
        Assert.Equal(0, Collect(world, grandchildLight));

        parent.IsEnabled = true;
        grand.IsEnabled = false;

        Assert.Equal(0, Collect(world, childLight));
        Assert.Equal(0, Collect(world, grandchildLight));
    }

    [Fact]
    public void TheLightOfAnInvisibleEntity_IsStillNotCollected()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var (entity, light) = LightEntity("Lamp");
        EditorWorldEditingService.AddEntity(world, entity);

        entity.IsVisible = false;

        Assert.Equal(0, Collect(world, light));
    }

    [Fact]
    public void TheLightOfAnEntityThatIsEntering_IsNotCollected_WhileItIsListedButNotEntered()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var (entity, light) = LightEntity("Lamp");
        var collectedWhileEntering = -1;
        var stillListed = false;
        light.WhenEntering = () =>
        {
            stillListed = world.Entities.Contains(entity);
            collectedWhileEntering = Collect(world, light);
        };

        EditorWorldEditingService.AddEntity(world, entity);

        Assert.True(stillListed);
        Assert.Equal(0, collectedWhileEntering);
        Assert.Equal(1, Collect(world, light));
    }

    [Fact]
    public void TheLightOfAnEntityThatLeftTheWorld_IsNotCollected()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var (entity, light) = LightEntity("Lamp");
        EditorWorldEditingService.AddEntity(world, entity);
        EditorWorldEditingService.RemoveEntity(world, entity);

        Assert.Equal(0, Collect(world, light));
    }
}
