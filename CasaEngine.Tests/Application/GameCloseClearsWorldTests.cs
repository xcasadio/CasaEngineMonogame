using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0253: the engine clears the current world once when the game closes. MonoGame calls
/// <c>UnloadContent</c> after the exit is confirmed and before <c>Dispose</c> releases the services, so the hook is
/// <c>CasaEngineGame.UnloadContent</c>. A <see cref="CasaEngineGame"/> built without its constructor (no GPU, no window)
/// runs the real hook: it is a protected override that the tests call by reflection, as MonoGame does.
/// </summary>
public class GameCloseClearsWorldTests
{
    private sealed class DetachCountingComponent : EntityComponent
    {
        public int DetachCount { get; private set; }

        public override void Detach()
        {
            DetachCount++;
            base.Detach();
        }

        public override EntityComponent Clone() => new DetachCountingComponent();
    }

    private sealed class DetachCountingSceneComponent : LightComponent
    {
        public int DetachCount { get; private set; }

        public override void Detach()
        {
            DetachCount++;
            base.Detach();
        }
    }

    private sealed class DetachThrowingComponent : EntityComponent
    {
        public override void Detach()
        {
            throw new InvalidOperationException("Detach failed at close.");
        }

        public override EntityComponent Clone() => new DetachThrowingComponent();
    }

    /// <summary>A proxy that counts its <c>OnEndPlay</c>, as a script of a game does.</summary>
    private sealed class EndPlayCountingProxy : GameplayProxy
    {
        public int EndPlayCount { get; private set; }

        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void Draw() { }
        public override void OnHit(CasaEngine.Framework.Physics.Collision collision) { }
        public override void OnHitEnded(CasaEngine.Framework.Physics.Collision collision) { }
        public override void OnBeginPlay(World world) { }

        public override void OnEndPlay(World world)
        {
            EndPlayCount++;
        }

        public override IGameplayProxy Clone() => new EndPlayCountingProxy();
    }

    private sealed class Tree
    {
        public World World = null!;
        public Entity Entity = null!;
        public DetachCountingSceneComponent Root = null!;
        public DetachCountingSceneComponent SceneChild = null!;
        public DetachCountingComponent Listed = null!;
        public DetachCountingComponent OnChild = null!;
        public EndPlayCountingProxy WorldProxy = null!;
        public EndPlayCountingProxy EntityProxy = null!;
    }

    /// <summary>A world with a proxy, and an entity with a proxy and a counting component at each of the four places a
    /// component can be (the root component, a scene child of the root, the entity's list, a child entity).</summary>
    private static Tree BuildWorldWithATree(bool playBegan = true)
    {
        var tree = new Tree
        {
            // The policy is the game's: a world that begins play is one that ends it (ADR-0258).
            World = new World
            {
                Name = "GameCloseWorld",
                ExecutionPolicyOverride = playBegan ? GameplayExecutionPolicies.Runtime : GameplayExecutionPolicies.EditorPreview,
            },
            Root = new DetachCountingSceneComponent(),
            SceneChild = new DetachCountingSceneComponent(),
            Listed = new DetachCountingComponent(),
            OnChild = new DetachCountingComponent(),
            WorldProxy = new EndPlayCountingProxy(),
            EntityProxy = new EndPlayCountingProxy(),
        };

        tree.Root.AddChildComponent(tree.SceneChild);
        tree.Entity = new Entity { Name = "Parent", RootComponent = tree.Root };
        tree.Entity.AddComponent(tree.Listed);
        tree.Entity.SetGameplayProxy(tree.EntityProxy);

        var child = new Entity { Name = "Child", RootComponent = new LightComponent() };
        child.AddComponent(tree.OnChild);
        tree.Entity.AddChild(child);

        EditorWorldEditingService.AddEntityReference(tree.World, new EntityReference
        {
            AssetId = Guid.Empty,
            Entity = tree.Entity,
        });

        typeof(World).GetProperty(nameof(World.GameplayProxy), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(tree.World, tree.WorldProxy);
        tree.World.BeginPlay();
        return tree;
    }

    /// <summary>A game that never ran: no constructor, so no window and no services, only the manager that holds the current world.</summary>
    private static CasaEngineGame CreateGame(World? currentWorld)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var gameManager = new GameManager(null);
        if (currentWorld != null)
        {
            gameManager.SetWorldToLoad(currentWorld);
        }

        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, gameManager);
        return game;
    }

    /// <summary>What <c>Game.Tick</c> does once <c>OnExiting</c> is not cancelled.</summary>
    private static void CloseTheGame(CasaEngineGame game)
    {
        var unloadContent = typeof(CasaEngineGame).GetMethod("UnloadContent", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.NotNull(unloadContent); // CasaEngineGame itself overrides the hook
        unloadContent!.Invoke(game, null);
    }

    [Fact]
    public void Close_ClearsTheCurrentWorld_DetachingEveryComponentOnce()
    {
        var tree = BuildWorldWithATree();
        var game = CreateGame(tree.World);

        CloseTheGame(game);

        Assert.Equal(1, tree.Root.DetachCount);
        Assert.Equal(1, tree.SceneChild.DetachCount);
        Assert.Equal(1, tree.Listed.DetachCount);
        Assert.Equal(1, tree.OnChild.DetachCount);
        Assert.Empty(tree.World.Entities);
    }

    [Fact]
    public void Close_RunsOnEndPlayOfTheWorldProxyAndOfTheEntityProxiesOnce()
    {
        var tree = BuildWorldWithATree();
        var game = CreateGame(tree.World);

        CloseTheGame(game);

        Assert.Equal(1, tree.WorldProxy.EndPlayCount);
        Assert.Equal(1, tree.EntityProxy.EndPlayCount);
    }

    [Fact]
    public void Close_OfAWorldThatNeverBegan_RunsOnEndPlayOfTheWorldProxyOnly()
    {
        // ADR-0258: the world's end always runs; an entity that never began play has no end to send.
        var tree = BuildWorldWithATree(playBegan: false);
        var game = CreateGame(tree.World);

        CloseTheGame(game);

        Assert.Equal(1, tree.WorldProxy.EndPlayCount);
        Assert.Equal(0, tree.EntityProxy.EndPlayCount);
        Assert.Equal(1, tree.Listed.DetachCount);
    }

    [Fact]
    public void Close_ClearsOnlyTheCurrentWorld_NotAWorldItReplacedByReference()
    {
        // GameManager.SetWorldToLoad(World) leaves the replaced world to its caller (ADR-0253).
        var replaced = BuildWorldWithATree();
        var current = BuildWorldWithATree();
        var game = CreateGame(replaced.World);
        game.GameManager.SetWorldToLoad(current.World);

        CloseTheGame(game);

        Assert.Equal(1, current.Listed.DetachCount);
        Assert.Equal(0, replaced.Listed.DetachCount);
        Assert.Single(replaced.World.Entities);
    }

    [Fact]
    public void ClearAfterTheCloseClear_DetachesNothingAgainAndDoesNotThrow()
    {
        var tree = BuildWorldWithATree();
        var game = CreateGame(tree.World);
        CloseTheGame(game);

        // A demo clears its world by hand, a game disposes a holder that clears it: the entities are gone, nothing is detached twice.
        tree.World.Clear();

        Assert.Equal(1, tree.Root.DetachCount);
        Assert.Equal(1, tree.Listed.DetachCount);
        Assert.Equal(1, tree.OnChild.DetachCount);
        Assert.Equal(1, tree.EntityProxy.EndPlayCount);
    }

    [Fact]
    public void CloseAfterAClearByHand_DetachesNothingAgainAndDoesNotThrow()
    {
        var tree = BuildWorldWithATree();
        var game = CreateGame(tree.World);
        tree.World.Clear();

        CloseTheGame(game);

        Assert.Equal(1, tree.Root.DetachCount);
        Assert.Equal(1, tree.Listed.DetachCount);
        Assert.Equal(1, tree.OnChild.DetachCount);
        Assert.Equal(1, tree.EntityProxy.EndPlayCount);
    }

    [Fact]
    public void Close_WithoutACurrentWorld_DoesNothing()
    {
        var game = CreateGame(null);

        CloseTheGame(game);
    }

    [Fact]
    public void Close_WhenTheClearThrows_DoesNotStopTheClose()
    {
        var world = new World { Name = "FailingCloseWorld" };
        var root = new DetachCountingSceneComponent();
        var sceneChild = new DetachCountingSceneComponent();
        root.AddChildComponent(sceneChild);
        var beforeTheThrow = new DetachCountingComponent();
        var entity = new Entity { Name = "Failing", RootComponent = root };
        entity.AddComponent(beforeTheThrow);
        entity.AddComponent(new DetachThrowingComponent());
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        var game = CreateGame(world);

        // The services are still released by Dispose: a game that fails to clear must not turn its exit into a crash.
        CloseTheGame(game);

        // The components of the tree that come before the one that throws were detached, once.
        Assert.Equal(1, root.DetachCount);
        Assert.Equal(1, sceneChild.DetachCount);
        Assert.Equal(1, beforeTheThrow.DetachCount);
    }
}
