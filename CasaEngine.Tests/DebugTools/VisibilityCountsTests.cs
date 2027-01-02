using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>What a measured frame counts of the search for the visible entities.</summary>
public sealed class VisibilityCountsTests : IDisposable
{
    private const float Step = 1f / 50f;
    private static readonly Vector3 Spot = new(0f, 0f, -50f);

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly FrameRecorder _recorder = new();
    private readonly World _world;

    public VisibilityCountsTests()
    {
        _world = CreateWorld(_physicsWorld);
    }

    public void Dispose()
    {
        _recorder.Abandon();
        _physicsWorld.Dispose();
    }

    [Fact]
    public void OneView_CountsWhatIsIndexedAndKept()
    {
        Add(Spot);
        Add(Spot + new Vector3(1f, 0f, 0f));
        Add(Spot + new Vector3(500f, 0f, 0f));
        Add(new Vector3(float.NaN, 0f, 0f));
        _world.Update(Step);

        Measure(() => Draw(shadows: false));

        AssertCounts(indexed: 3, views: 1, kept: 2, shadows: 0, reindexed: 0, unbounded: 1);
    }

    [Fact]
    public void AnAlwaysVisibleEffect_IsCountedOnceAsKept_InViewOrNot()
    {
        AddAlwaysVisibleEffect(Spot);
        AddAlwaysVisibleEffect(Spot + new Vector3(500f, 0f, 0f));
        _world.Update(Step);
        _world.Update(Step);

        Measure(() => Draw(shadows: false));

        AssertCounts(indexed: 2, views: 1, kept: 2, shadows: 0, reindexed: 0, unbounded: 0);
    }

    [Fact]
    public void TwoViews_AddWhatTheyKeep_AndCountTheWorldOnce()
    {
        Add(Spot);
        Add(Spot + new Vector3(500f, 0f, 0f));
        _world.Update(Step);

        Measure(() =>
        {
            Draw(shadows: false);
            Draw(shadows: false);
        });

        AssertCounts(indexed: 2, views: 2, kept: 2, shadows: 0, reindexed: 0, unbounded: 0);
    }

    [Fact]
    public void Shadows_CountTheCastersOutOfTheView_AndOnlyWhenOn()
    {
        Add(Spot);
        Add(Spot + new Vector3(0f, 8f, 8f));
        _world.Update(Step);

        Measure(() => Draw(shadows: true));
        AssertCounts(indexed: 2, views: 1, kept: 1, shadows: 1, reindexed: 0, unbounded: 0);

        Measure(() => Draw(shadows: false));
        AssertCounts(indexed: 2, views: 1, kept: 1, shadows: 0, reindexed: 0, unbounded: 0);
    }

    [Fact]
    public void OnlyTheEntitiesThatMove_AreCountedAsReindexed()
    {
        var moved = Add(Spot);
        Add(Spot + new Vector3(1f, 0f, 0f));
        _world.Update(Step);

        Measure(() => _world.Update(Step));
        Assert.Equal(0, _recorder.GetCount(0, FrameCounter.ReindexedEntities));

        Measure(() =>
        {
            moved.RootComponent.LocalPosition = Spot + new Vector3(2f, 0f, 0f);
            _world.Update(Step);
        });
        Assert.Equal(1, _recorder.GetCount(0, FrameCounter.ReindexedEntities));
    }

    [Fact]
    public void AnEntityThatComesBackFromWithoutAPlace_IsCountedAsReindexed()
    {
        var moved = Add(Spot);
        _world.Update(Step);
        moved.RootComponent.LocalPosition = new Vector3(float.NaN, 0f, 0f);
        _world.Update(Step);

        Measure(() =>
        {
            moved.RootComponent.LocalPosition = Spot;
            _world.Update(Step);
        });

        Assert.Equal(1, _recorder.GetCount(0, FrameCounter.ReindexedEntities));
    }

    [Fact]
    public void Counting_AllocatesNothing()
    {
        var moved = Add(Spot);
        _world.Update(Step);

        void Frame(int i)
        {
            _recorder.BeginFrame();
            moved.RootComponent.LocalPosition = Spot + new Vector3(i % 2, 0f, 0f);
            _world.Update(Step);
            _recorder.EndFrame();
        }

        for (var i = 0; i < 20; i++)
        {
            Frame(i);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 20; i++)
        {
            Frame(i);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1, _recorder.GetCount(0, FrameCounter.ReindexedEntities));
    }

    private void Measure(Action frame)
    {
        _recorder.BeginFrame();
        frame();
        Assert.True(_recorder.EndFrame());
    }

    private void AssertCounts(int indexed, int views, int kept, int shadows, int reindexed, int unbounded)
    {
        Assert.Equal(indexed, _recorder.GetCount(0, FrameCounter.IndexedEntities));
        Assert.Equal(views, _recorder.GetCount(0, FrameCounter.Views));
        Assert.Equal(kept, _recorder.GetCount(0, FrameCounter.KeptForViews));
        Assert.Equal(shadows, _recorder.GetCount(0, FrameCounter.AddedForShadows));
        Assert.Equal(reindexed, _recorder.GetCount(0, FrameCounter.ReindexedEntities));
        Assert.Equal(unbounded, _recorder.GetCount(0, FrameCounter.UnboundedEntities));
    }

    private Entity Add(Vector3 position)
    {
        var (entity, _) = CreateEntity(position);
        _world.AddEntity(entity);
        return entity;
    }

    private void AddAlwaysVisibleEffect(Vector3 position)
    {
        var (entity, root) = CreateEntity(position);
        var effect = new ParticleSystemComponent();
        root.AddChildComponent(effect);
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, MaxParticles = 4 };
        emitter.FindModule<DrawModule>().AlwaysVisible = true;
        asset.Emitters.Add(emitter);
        effect.SetParticleEffectAsset(asset);
        _world.AddEntity(entity);
    }

    private void Draw(bool shadows)
    {
        var lighting = new LightingContext();
        lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(
            new Vector3(0f, -1f, -1f), Vector3.One, Vector3.One, 1f, true));
        var eye = Spot + new Vector3(0f, 0f, 20f);
        var frame = new RenderFrame(
            Matrix.CreateLookAt(eye, Spot, Vector3.Up),
            Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f),
            eye,
            new Rectangle(0, 0, 64, 64),
            default,
            lighting,
            new ShadowSettings { Enabled = shadows });

        _world.Draw(in frame);
    }

    private static (Entity Entity, CountingComponent Root) CreateEntity(Vector3 position)
    {
        var root = new CountingComponent { LocalPosition = position };
        return (new Entity { Name = "counted", RootComponent = root }, root);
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
