using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>The bounds of the child entities count for the visibility of their root entity (ADR-0575).</summary>
public sealed class ChildEntityVisibilityTests : IDisposable
{
    private const float Step = 1f / 50f;
    private static readonly Vector3 Spot = new(0f, 0f, -50f);
    private static readonly Vector3 Away = new(300f, 0f, -50f);

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly WarningLogger _warnings = new();
    private readonly World _world;

    public ChildEntityVisibilityTests()
    {
        Logs.AddLogger(_warnings);
        _world = CreateWorld(_physicsWorld);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_warnings);
        _physicsWorld.Dispose();
    }

    [Fact]
    public void AChildFarFromItsParent_IsDrawnByAViewThatSeesOnlyTheChild()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, childRoot) = CreateEntity(Away - Spot);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        Draw(Away);

        Assert.Equal(1, childRoot.DrawCount);
    }

    [Fact]
    public void AGrandChildFarAway_IsDrawn()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, _) = CreateEntity(Vector3.Zero);
        var (grandChild, grandChildRoot) = CreateEntity(Away - Spot);
        child.AddChild(grandChild);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        Draw(Away);

        Assert.Equal(1, grandChildRoot.DrawCount);
    }

    [Fact]
    public void AChildThatMovesAlone_IsDrawnAtItsNewPlace_FromTheNextUpdate()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, childRoot) = CreateEntity(Vector3.Zero);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        childRoot.LocalPosition = Away - Spot;
        _world.Update(Step);
        Draw(Away);

        Assert.Equal(1, childRoot.DrawCount);
    }

    [Fact]
    public void AChildAddedToAnEntityInTheWorld_IsCounted_AndNoLongerOnceItLeaves()
    {
        var (parent, _) = CreateEntity(Spot);
        _world.AddEntity(parent);
        _world.Update(Step);
        var (child, _) = CreateEntity(Away - Spot);

        parent.AddChild(child);
        _world.Update(Step);
        Assert.Contains(parent, QueryAround(Away));

        parent.RemoveChild(child);
        _world.Update(Step);
        Assert.DoesNotContain(parent, QueryAround(Away));
    }

    [Fact]
    public void AChildCarriedByABody_IsFollowed()
    {
        var (parent, _) = CreateEntity(Spot);
        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box()));
        body.AddChildComponent(new CountingComponent());
        var child = new Entity { Name = "body child", RootComponent = body };
        child.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        body.LocalPosition = Away - Spot;
        body.SyncTransformFromScene();
        _world.Update(Step);

        Assert.Contains(parent, QueryAround(Away));
    }

    [Fact]
    public void AChildWithNothingToShow_DoesNotStretchTheBoundsOfItsParent()
    {
        var (parent, _) = CreateEntity(Spot);
        var empty = new Entity { Name = "marker", RootComponent = new TransformComponent { LocalPosition = Away - Spot } };
        parent.AddChild(empty);
        _world.AddEntity(parent);
        _world.Update(Step);

        Assert.DoesNotContain(parent, QueryAround(Away));
        Assert.DoesNotContain(parent, QueryAround((Spot + Away) * 0.5f));
    }

    [Fact]
    public void AChildOnABone_IsIndexedWhereThePoseHoldsIt()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = Spot };
        mesh.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone });
        var parent = new Entity { Name = "actor", RootComponent = mesh };
        // The child is held above the hand, out of the reach of the bounds of the mesh.
        var above = new Vector3(0f, 20f, 0f);
        var childRoot = new CountingComponent { LocalPosition = above };
        var child = new Entity { Name = "sword", RootComponent = childRoot, ParentAttachmentName = "Grip" };
        parent.AddChild(child);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        world.AddEntity(parent);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(ClipName, false));
        world.Update(0f);

        world.Update(1f);
        world.Update(0f);

        var found = new List<Entity>();
        var held = Spot + Reach + above;
        var query = new BoundingBox(held - new Vector3(0.1f), held + new Vector3(0.1f));
        Assert.False(parent.GetBoundingBox().Intersects(query));
        world.QueryEntities(query, found);
        Assert.Contains(parent, found);
    }

    [Fact]
    public void AChildShiftedAlone_IsDrawnWhereItWasShiftedTo()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, childRoot) = CreateEntity(Vector3.Zero);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        _world.ShiftEntities(new[] { child }, Away - Spot);

        Assert.Contains(parent, QueryAround(Away));
        Draw(Away);
        Assert.Equal(1, childRoot.DrawCount);
    }

    [Fact]
    public void AChildWithoutAUsablePlace_LeavesItsRootDrawnInEveryView_AndIsNamedInTheWarning()
    {
        var (parent, parentRoot) = CreateEntity(Spot);
        var (child, childRoot) = CreateEntity(Vector3.Zero);
        child.Name = "broken-" + Guid.NewGuid();
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        childRoot.LocalPosition = new Vector3(float.NaN, 0f, 0f);
        _world.Update(Step);
        _world.Update(Step);
        Draw(Away);

        Assert.Equal(1, parentRoot.DrawCount);
        Assert.Contains(parent.Name, Assert.Single(_warnings.Naming(child)));
    }

    [Fact]
    public void TheShadowOfAChildOutOfView_IsAskedFor()
    {
        var (parent, _) = CreateEntity(Spot + new Vector3(300f, 0f, 0f));
        var (child, _) = CreateEntity(new Vector3(-300f, 8f, 8f));
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        var found = new List<Entity>();
        var around = Spot + new Vector3(0f, 8f, 8f);
        _world.QueryEntities(new BoundingBox(around - Vector3.One, around + Vector3.One), found);

        Assert.Contains(parent, found);
    }

    [Fact]
    public void GetBoundingBox_StillLeavesTheChildEntitiesOut()
    {
        var (parent, _) = CreateEntity(Spot);
        var (child, _) = CreateEntity(Away - Spot);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);

        Assert.True(parent.GetBoundingBox().Max.X < 10f);
    }

    private void Draw(Vector3 target)
    {
        var view = Matrix.CreateLookAt(target + new Vector3(0f, 0f, 20f), target, Vector3.Up);
        var projection = Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f);
        var frame = new RenderFrame { View = view, Projection = projection, ViewProjection = view * projection };
        _world.Draw(in frame);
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
        return (new Entity { Name = "family-" + Guid.NewGuid(), RootComponent = root }, root);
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

    private sealed class WarningLogger : ILogger
    {
        private readonly List<string> _messages = new();

        public List<string> Naming(Entity entity)
        {
            lock (_messages)
            {
                return _messages.Where(message => message.Contains(entity.Name)).ToList();
            }
        }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg)
        {
            lock (_messages)
            {
                _messages.Add(msg);
            }
        }

        public void WriteError(string msg) { }
    }
}
