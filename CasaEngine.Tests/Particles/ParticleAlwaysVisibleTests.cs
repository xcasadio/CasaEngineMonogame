using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The entity of an effect with an "Always Visible" emitter is drawn once by every view, and stays in the spatial index
/// (ADR-0584).
/// </summary>
public sealed class ParticleAlwaysVisibleTests : IDisposable
{
    private const float Step = 1f / 50f;
    private static readonly Vector3 Spot = new(0f, 0f, -50f);
    private static readonly Vector3 OutOfView = new(500f, 0f, -50f);

    private readonly PhysicsWorld _physicsWorld = new(false, new TopDownElevationSimulationSpacePolicy());
    private readonly WarningLogger _warnings = new();
    private readonly World _world;

    public ParticleAlwaysVisibleTests()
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
    public void AnEffectOutOfView_IsDrawnOnce_StaysFoundByQueries_AndNamesNoWarning()
    {
        var (entity, root, _) = CreateEffectEntity(OutOfView, alwaysVisible: true);
        _world.AddEntity(entity);
        _world.Update(Step);
        _world.Update(Step);

        Draw();
        Draw();

        Assert.Equal(2, root.DrawCount);
        Assert.Contains(entity, QueryAround(OutOfView));
        Assert.Empty(_warnings.Naming(entity));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEffectInView_IsDrawnOnce(bool withShadow)
    {
        var (entity, root, _) = CreateEffectEntity(Spot, alwaysVisible: true);
        _world.AddEntity(entity);
        _world.Update(Step);

        Draw(withShadow);

        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void AnEffectOfAChildEntity_DrawsTheListedEntity()
    {
        var root = new CountingComponent { LocalPosition = OutOfView };
        var parent = new Entity { Name = "parent", RootComponent = root };
        var (child, childRoot, _) = CreateEffectEntity(Vector3.Zero, alwaysVisible: true);
        parent.AddChild(child);
        _world.AddEntity(parent);
        _world.Update(Step);
        _world.Update(Step);

        Draw();

        Assert.Equal(1, root.DrawCount);
        Assert.Equal(1, childRoot.DrawCount);
    }

    [Fact]
    public void TheSettingChangedWhileTheGameRuns_IsFollowed()
    {
        var (entity, root, effect) = CreateEffectEntity(OutOfView, alwaysVisible: false);
        _world.AddEntity(entity);
        _world.Update(Step);
        Draw();
        Assert.Equal(0, root.DrawCount);
        DrawModule renderer = effect.RuntimeInstance.Emitters[0].Definition.FindModule<DrawModule>();

        renderer.AlwaysVisible = true;
        _world.Update(Step);
        Draw();
        Assert.Equal(1, root.DrawCount);

        renderer.AlwaysVisible = false;
        _world.Update(Step);
        Draw();
        Assert.Equal(1, root.DrawCount);
    }

    [Fact]
    public void AClearedEffect_AndARemovedEntity_AreNotDrawnOutOfViewAnyMore()
    {
        var (entity, root, effect) = CreateEffectEntity(OutOfView, alwaysVisible: true);
        var (removed, removedRoot, _) = CreateEffectEntity(OutOfView, alwaysVisible: true);
        _world.AddEntity(entity);
        _world.AddEntity(removed);
        _world.Update(Step);

        effect.ClearParticleEffectAsset();
        _world.RemoveEntity(removed);
        _world.Update(Step);
        Draw();

        Assert.Equal(0, root.DrawCount);
        Assert.Equal(0, removedRoot.DrawCount);
    }

    [Fact]
    public void ADisabledEntity_LeavesTheRegistration_AndAnEnabledOneEntersItAgainAtOnce()
    {
        var (entity, _, effect) = CreateEffectEntity(OutOfView, alwaysVisible: true);
        _world.AddEntity(entity);
        _world.Update(Step);
        Assert.Contains(effect, Registered());

        entity.IsEnabled = false;
        Assert.Empty(Registered());
        effect.UpdateByOwner(Step);
        Assert.Empty(Registered());

        entity.IsEnabled = true;
        Assert.Contains(effect, Registered());
    }

    private HashSet<EntityComponent> Registered()
        => (HashSet<EntityComponent>)typeof(World).GetField("_alwaysDrawnComponents", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(_world)!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFrame_DoesNotAllocate(bool alwaysVisible)
    {
        var (entity, _, _) = CreateEffectEntity(OutOfView, alwaysVisible);
        _world.AddEntity(entity);
        var frame = CreateFrame();
        for (int i = 0; i < 5; i++)
        {
            _world.Update(Step);
            _world.Draw(in frame);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 20; i++)
        {
            _world.Update(Step);
            _world.Draw(in frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static (Entity Entity, CountingComponent Root, ParticleSystemComponent Effect) CreateEffectEntity(
        Vector3 position, bool alwaysVisible)
    {
        var root = new CountingComponent { LocalPosition = position };
        var effect = new ParticleSystemComponent();
        root.AddChildComponent(effect);
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, MaxParticles = 4 };
        emitter.FindModule<DrawModule>().AlwaysVisible = alwaysVisible;
        asset.Emitters.Add(emitter);
        effect.SetParticleEffectAsset(asset);
        return (new Entity { Name = "effect-" + Guid.NewGuid(), RootComponent = root }, root, effect);
    }

    private static RenderFrame CreateFrame()
    {
        var eye = Spot + new Vector3(0f, 0f, 20f);
        var view = Matrix.CreateLookAt(eye, Spot, Vector3.Up);
        var projection = Matrix.CreateOrthographic(10f, 10f, 0.1f, 40f);
        return new RenderFrame { View = view, Projection = projection, ViewProjection = view * projection };
    }

    private void Draw(bool withShadow = false)
    {
        var frame = CreateFrame();
        if (withShadow)
        {
            var lighting = new LightingContext();
            lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(
                new Vector3(0f, -1f, -1f), Vector3.One, Vector3.One, 1f, true));
            frame = new RenderFrame(frame.View, frame.Projection, Spot + new Vector3(0f, 0f, 20f), new Rectangle(0, 0, 64, 64),
                default, lighting, new ShadowSettings { Enabled = true });
        }

        _world.Draw(in frame);
    }

    private List<Entity> QueryAround(Vector3 point)
    {
        var found = new List<Entity>();
        _world.QueryEntities(new BoundingBox(point - new Vector3(5f), point + new Vector3(5f)), found);
        return found;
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
