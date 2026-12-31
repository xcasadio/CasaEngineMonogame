using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Engine.Physics;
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
/// Positions and counts that broke the octree the world used before (ADR-0574): an entity that goes very far, and many
/// zero-size boxes at one point.
/// </summary>
public sealed class WorldSpatialIndexExtremesTests : IDisposable
{
    private const float Step = 1f / 50f;

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly World _world;

    public WorldSpatialIndexExtremesTests()
    {
        _world = CreateWorld(_physicsWorld);
    }

    public void Dispose() => _physicsWorld.Dispose();

    [Fact]
    public void AnEntityFallingBeyondFourHundredMillionUnits_HidesNoOtherEntity()
    {
        var still = new List<CountingComponent>();
        for (int i = 0; i < 200; i++)
        {
            var (entity, root) = CreateEntity(new Vector3(i % 20 - 10f, i / 20 - 5f, -50f));
            still.Add(root);
            _world.AddEntity(entity);
        }

        var (faller, fallerRoot) = CreateEntity(new Vector3(0f, 0f, -50f));
        _world.AddEntity(faller);
        _world.Update(Step);

        float height = 0f;
        for (int i = 0; i <= 22; i++)
        {
            height = -100f * (1 << i);
            fallerRoot.LocalPosition = new Vector3(0f, height, -50f);
            _world.Update(Step);
        }

        Assert.True(height < -400_000_000f);

        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 20f), new Vector3(0f, 0f, -50f), Vector3.Up);
        var projection = Matrix.CreateOrthographic(60f, 60f, 0.1f, 200f);
        var frame = new RenderFrame { View = view, Projection = projection, ViewProjection = view * projection };
        _world.Draw(in frame);

        Assert.All(still, root => Assert.Equal(1, root.DrawCount));
        Assert.Equal(0, fallerRoot.DrawCount);
        Assert.Contains(faller, QueryAround(new Vector3(0f, height, -50f)));
    }

    [Fact]
    public void SixtyFiveZeroScaleEntitiesAtOnePoint_AllEnterTheWorld()
    {
        var point = new Vector3(10f, 10f, 10f);
        for (int i = 0; i < 65; i++)
        {
            var (entity, root) = CreateEntity(point);
            root.LocalScale = Vector3.Zero;
            _world.AddEntity(entity);
        }

        _world.Update(Step);

        Assert.Equal(65, QueryAround(point).Count);
    }

    [Fact]
    public void HoldingAnEmptyBox_StopsNothing()
    {
        var (entity, _) = CreateEntity(Vector3.Zero);
        _world.AddEntity(entity);
        _world.Update(Step);

        _world.HoldSpatialBounds(entity, BoundingBoxHelper.Create());

        Assert.Single(QueryAround(Vector3.Zero), entity);
    }

    [Fact]
    public void HeldBounds_AreTheOnesTheIndexDraws()
    {
        var (entity, _) = CreateEntity(Vector3.Zero);
        _world.AddEntity(entity);
        _world.Update(Step);

        _world.HoldSpatialBounds(entity, new BoundingBox(new Vector3(100f), new Vector3(102f)));
        _world.Update(Step);

        Assert.Single(QueryAround(new Vector3(101f)), entity);
        Assert.Empty(QueryAround(Vector3.Zero));
    }

    private List<Entity> QueryAround(Vector3 point)
    {
        var found = new List<Entity>();
        _world.QueryEntities(new BoundingBox(point - new Vector3(5f), point + new Vector3(5f)), found);
        return found;
    }

    private static (Entity Entity, CountingComponent Root) CreateEntity(Vector3 position)
    {
        var root = new CountingComponent { LocalPosition = position };
        return (new Entity { Name = "extreme", RootComponent = root }, root);
    }

    //  A game built without its constructor, enough for World.Update and World.Draw (as in DrawHiddenEntitiesTests).
    private static World CreateWorld(PhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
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

    private sealed class CountingComponent : SceneComponent
    {
        public CountingComponent()
        {
        }

        private CountingComponent(CountingComponent other) : base(other)
        {
        }

        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override CountingComponent Clone() => new(this);
    }
}
