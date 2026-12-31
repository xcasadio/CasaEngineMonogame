using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// Reading the box of a physics component does not consume its mark: the world still learns that the bounds changed, and the
/// editor preview puts the body in its new place once by move (ADR-0572).
/// </summary>
public sealed class PhysicsBoundsReadTests
{
    private static readonly Vector3 Far = new(500f, 0f, 0f);
    private const float Step = 1f / 50f;

    [Fact]
    public void ABodyMovedAndReadByAScript_IsStillMovedInTheIndex()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld, editorPreview: false);
        CollisionComponent body = CreateBoxBody();
        var entity = new Entity { Name = "body", RootComponent = body };
        //  Never updated: nothing marks the body again after the read.
        entity.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        world.AddEntity(entity);
        world.Update(Step);

        body.LocalPosition = Far;
        body.SyncTransformFromScene();
        _ = entity.GetBoundingBox();
        world.Update(Step);

        var found = new List<Entity>();
        world.SpatialServices.WorldIndex.Query(new BoundingBox(Far - new Vector3(5f), Far + new Vector3(5f)), found);
        Assert.Contains(entity, found);
    }

    [Fact]
    public void TheBoxOfABodyUnderAParentThatMoved_IsUpToDate()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld, editorPreview: false);
        var root = new TransformComponent();
        CollisionComponent body = CreateBoxBody();
        root.AddChildComponent(body);
        var entity = new Entity { Name = "carrier", RootComponent = root };
        world.AddEntity(entity);
        world.Update(Step);
        _ = body.GetBoundingBox();

        root.LocalPosition = Far;

        Assert.Equal(ContainmentType.Contains, body.GetBoundingBox().Contains(new BoundingBox(Far, Far)));
    }

    [Fact]
    public void InTheEditorPreview_ABodyIsPutBackInPlaceOnce_AfterEachMove()
    {
        using var physicsWorld = CreatePhysicsWorld();
        World world = CreateWorld(physicsWorld, editorPreview: true);
        var root = new TransformComponent();
        CollisionComponent body = CreateBoxBody();
        root.AddChildComponent(body);
        var entity = new Entity { Name = "carrier", RootComponent = root };
        world.AddEntity(entity);
        world.Update(Step);

        root.LocalPosition = Far;
        world.Update(Step);
        Assert.Equal(Far.X, Assert.Single(body.Bodies).WorldTransform.Translation.X, 3);

        //  Someone else moves the body: with no move of the scene, the preview leaves it there.
        body.Bodies[0].WorldTransform = Matrix.CreateTranslation(-Far);
        world.Update(Step);
        world.Update(Step);
        Assert.Equal(-Far.X, body.Bodies[0].WorldTransform.Translation.X, 3);
    }

    private static CollisionComponent CreateBoxBody()
    {
        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box()));
        return body;
    }

    private static PhysicsWorld CreatePhysicsWorld() => new(false, new TopDownElevationSimulationSpacePolicy());

    //  A game built without its constructor, enough for World.Update (as in EntityBoundsWithChildrenTests).
    private static World CreateWorld(PhysicsWorld physicsWorld, bool editorPreview)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = editorPreview ? GameplayExecutionPolicies.EditorPreview : GameplayExecutionPolicies.Runtime;
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());

        var gameManager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        typeof(GameManager).GetField("<ViewManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(gameManager, new ViewManager());
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, gameManager);

        typeof(World).GetProperty(nameof(World.Game))!.SetValue(world, game);
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(world, physicsWorld);
        return world;
    }
}
