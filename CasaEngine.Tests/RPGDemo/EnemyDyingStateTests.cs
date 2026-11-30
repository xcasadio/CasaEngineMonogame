using System.Reflection;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.RPGDemo.Controllers;
using CasaEngine.RPGDemo.Controllers.EnemyState;
using Xunit;
using Controller = CasaEngine.RPGDemo.Controllers.Controller;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.RPGDemo;

/// <summary>
/// ADR-0175 and ADR-0180: the death of an enemy of RPGDemo spawns the <c>smoke_ring_effect</c> entity of the project, a queued entity
/// that the world enters when it takes it from its queue. The state used to enter it by hand as well: the second entry reset
/// the animations and the world entered the entity a second time. The effect is the real asset of the project (its entity file,
/// its animation data), loaded through the real loaders; no device is needed until a frame is drawn. The catalogue is global
/// state, so this class runs in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EnemyDyingStateTests : IDisposable
{
    private const string EffectName = "smoke_ring_effect";
    private static readonly string ProjectDirectory = Path.Combine(GetRepositoryRoot(), "Projects", "RPGDemo");

    public EnemyDyingStateTests()
    {
        AssetCatalog.Load(Path.Combine(ProjectDirectory, "AssetInfos.json"));
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    /// <summary>A sprite that counts its entries into a world. The clone made by <c>SpawnEntity</c> is a new object, so the count is the one of that clone.</summary>
    private sealed class EntryCountingSprite : AnimatedSpriteComponent
    {
        public EntryCountingSprite()
        {
        }

        private EntryCountingSprite(EntryCountingSprite other)
            : base(other)
        {
        }

        public int Entries { get; private set; }

        public override void InitializeWithWorld(World world)
        {
            Entries++;
            base.InitializeWithWorld(world);
        }

        public override AnimatedSpriteComponent Clone() => new EntryCountingSprite(this);
    }

    /// <summary>The loader of entity assets of a world whose effect is a minimal entity: an animated sprite that counts its entries.</summary>
    private sealed class CountingEffectLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var sprite = new EntryCountingSprite();
            var animationData = new Animation2dData { Name = "ring" };
            animationData.Parts.Add(new Animation2dPartData { Id = "sprite" });
            sprite.AddAnimation(new Animation2d(animationData));
            return new Entity { Name = EffectName, RootComponent = sprite };
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class DyingController : Controller
    {
        public DyingController(Character character)
            : base(character)
        {
        }

        public override void InitializePrivate(World world)
        {
        }
    }

    private static World CreateWorld(IAssetLoader? entityLoader = null)
    {
        var world = RpgDemoLifecycleRig.CreateWorld(out _);
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, ProjectDirectory, AssetCatalog.Get),
        };
        manager.RegisterAssetLoader(typeof(Entity), entityLoader ?? new AssetLoader<Entity>());
        manager.RegisterAssetLoader(typeof(Animation2dData), new AssetLoader<Animation2dData>());

        var field = typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(world.Game, manager);
        return world;
    }

    private static (Entity Enemy, Controller Controller) AddEnemy(World world)
    {
        var enemy = new Entity { Name = "octopus", RootComponent = new TransformComponent() };
        enemy.RootComponent.LocalTransform.Position = new Microsoft.Xna.Framework.Vector3(12f, 34f, 0f);
        world.AddEntity(enemy);
        world.Update(1f / 60f);
        Assert.Same(world, enemy.World);
        return (enemy, new DyingController(new Character(enemy)));
    }

    private static Entity TheEffect(World world, Entity enemy)
        => Assert.Single(world.Entities, entity => entity.Name == EffectName);

    [Fact]
    public void TheDeathOfAnEnemy_QueuesTheEffect_WithoutException()
    {
        var world = CreateWorld();
        var (enemy, controller) = AddEnemy(world);

        var exception = Record.Exception(() => new EnemyDyingState().Enter(controller));

        Assert.Null(exception);
        Assert.True(enemy.ToBeRemoved);
    }

    [Fact]
    public void TheEffect_EntersOnce_WhenTheWorldTakesItFromItsQueue_AndPlaysTheAnimationZero()
    {
        var world = CreateWorld();
        var (enemy, controller) = AddEnemy(world);

        new EnemyDyingState().Enter(controller);
        // Queued: not in the list, not entered.
        Assert.DoesNotContain(world.Entities, entity => entity.Name == EffectName);

        world.Update(1f / 60f);

        var effect = TheEffect(world, enemy);
        Assert.Same(world, effect.World);
        var sprite = Assert.IsType<AnimatedSpriteComponent>(effect.RootComponent);
        Assert.Single(sprite.Animations);
        Assert.Same(sprite.Animations[0], sprite.CurrentAnimation);
        Assert.Equal(enemy.RootComponent!.Position, effect.RootComponent!.Position);
    }

    [Fact]
    public void TheEffect_IsEnteredByTheWorldAlone_AndPlaysItsFirstAnimation()
    {
        // A minimal effect with the name of the project's one (the entity file is not read): the entry of the clone that the state
        // spawns is counted, so that a second entry, by hand or by the world, shows.
        var world = CreateWorld(new CountingEffectLoader());
        var (_, controller) = AddEnemy(world);

        var exception = Record.Exception(() => new EnemyDyingState().Enter(controller));
        Assert.Null(exception);
        world.Update(1f / 60f);

        var sprite = Assert.IsType<EntryCountingSprite>(Assert.Single(world.Entities, entity => entity.Name == EffectName).RootComponent);
        Assert.Equal(1, sprite.Entries);
        Assert.Same(sprite.Animations[0], sprite.CurrentAnimation);
    }

    private static string GetRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found from " + AppContext.BaseDirectory);
    }
}
