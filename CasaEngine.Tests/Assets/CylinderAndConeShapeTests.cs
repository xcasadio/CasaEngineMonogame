using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Common;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>A cylinder keeps its length everywhere; a cone collision shape is refused (ADR-0534).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CylinderAndConeShapeTests : IDisposable
{
    private const string FileName = "asset.json";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "cylinder-length-tests");

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-cylinder-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public CylinderAndConeShapeTests()
    {
        EngineEnvironment.ProjectPath = _root.FullName;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    private static ColliderFixture Cylinder() => new(new Cylinder { Radius = 2.5f, Length = 4f });

    private static Animation2dData Animation(Shape3d shape)
    {
        var animation = new Animation2dData { Name = "walk" };
        var keyframe = new Animation2dCollisionKeyframeData();
        keyframe.Fixtures.Add(new ColliderFixture(shape));
        animation.CollisionKeyframes.Add(keyframe);
        return animation;
    }

    private static Entity Crate(ColliderFixture fixture)
    {
        var collision = new CollisionComponent();
        collision.Fixtures.Add(fixture);
        return new Entity { Name = "crate", RootComponent = collision, GameplayProxyClassName = string.Empty };
    }

    // As a loaded world holds it: adding the entity to a world would start its physics, which needs a game.
    private static World WorldWith(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(new World { Name = "level" },
            new[] { new EntityReference { AssetId = Guid.Empty, Entity = entity } }, node);
        return Materialized(EditorWorldPlaySnapshot.CreatePlayWorld(node));
    }

    // What LoadContent does for the entities saved in the world.
    private static World Materialized(World world)
    {
        foreach (var reference in EditorEntityJsonSerializer.GetEntityReferences(world))
        {
            reference.Load((AssetContentManager)null!);
        }

        return world;
    }

    [Fact]
    public void ACylinder_KeepsItsLength_InAnAnimation()
    {
        var loaded = SaveLoadAndSaveAgain(Animation(Cylinder().Shape));

        AssertCylinder(loaded.CollisionKeyframes[0].Fixtures[0]);
    }

    [Fact]
    public void ACylinder_KeepsItsLength_InAnEntity()
    {
        var loaded = SaveLoadAndSaveAgain(Crate(Cylinder()));

        AssertCylinder(((CollisionComponent)loaded.RootComponent).Fixtures[0]);
    }

    [Fact]
    public void ACylinder_KeepsItsLength_InAWorld_AndInTheCopyOfPlay()
    {
        var world = WorldWith(Crate(Cylinder()));

        var saved = SaveToJson(world);
        var loaded = new World();
        loaded.Load(saved);
        var play = Materialized(EditorWorldPlaySnapshot.CreatePlayWorld(world));

        AssertCylinder(FixtureOf(Materialized(loaded)));
        AssertCylinder(FixtureOf(play));
    }

    [Fact]
    public void TheLengthSetInTheInspector_IsKept()
    {
        var entity = Crate(new ColliderFixture(new Cylinder()));
        var tree = ComponentEditorRegistry.Create(null, (CollisionComponent)entity.RootComponent, null, Context).BuildTree();
        Assert.True(tree.TryFind("CollisionFixtures/Fixture0/Length", out var node));
        Assert.True(Assert.IsAssignableFrom<IInspectorProperty<float>>(node.Property).TrySetValue(4f));

        var loaded = SaveLoadAndSaveAgain(entity);

        Assert.Equal(4f, ((Cylinder)((CollisionComponent)loaded.RootComponent).Fixtures[0].Shape).Length);
    }

    [Fact]
    public void ACone_IsRefused_InAnAnimationAnEntityAndAWorld_AndTheFileIsLeftAsItIs()
    {
        AssertRefused(Animation(new Cone()), "walk");
        AssertRefused(Crate(new ColliderFixture(new Cone())), "crate");
        var world = WorldWith(Crate(Cylinder()));
        FixtureOf(world).Shape = new Cone();
        AssertRefused(world, "crate");
    }

    [Fact]
    public void AnOldConeShape_IsRefused_NamingTheAssetOrTheEntity()
    {
        static JObject Fixture() => new() { ["shape"] = new JObject { ["id"] = Guid.NewGuid(), ["name"] = "shape", ["shape_type"] = "Cone" } };
        var animation = new JObject
        {
            ["id"] = Guid.NewGuid(),
            ["name"] = "walk",
            ["collision_keyframes"] = new JArray(new JObject { ["time_seconds"] = 0, ["fixtures"] = new JArray(Fixture()) }),
        };
        var saved = SaveToJson(Crate(Cylinder()));
        saved["root_component"]!["fixtures"]![0]!["shape"] = Fixture()["shape"]!.DeepClone();

        var animationError = Assert.Throws<InvalidDataException>(() => new Animation2dData().Load(animation));
        var entityError = Assert.Throws<InvalidDataException>(() => new Entity().Load(saved));

        Assert.Contains("Animation 'walk'", animationError.Message);
        Assert.Contains("cone", animationError.Message);
        Assert.Contains("Entity 'crate'", entityError.Message);
        Assert.Contains("cone", entityError.Message);
    }

    // The "Cone" of a particle emitter is another type, used by projects: it stays.
    [Fact]
    public void TheConeShapeOfAParticleEmitter_IsSavedAndReadAsBefore()
    {
        var effect = new ParticleEffectAsset { Name = "sparks" };
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Sparks" };
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 20f;
        effect.Emitters.Add(emitter);

        var loaded = SaveLoadAndSaveAgain(effect);

        Assert.Equal(ParticleShapeType.Cone, loaded.Emitters[0].GetOrAddModule<ShapeModule>().ShapeType);
        Assert.Equal(20f, loaded.Emitters[0].GetOrAddModule<ShapeModule>().AngleDegrees);
    }

    private static void AssertCylinder(ColliderFixture fixture)
    {
        var cylinder = Assert.IsType<Cylinder>(fixture.Shape);
        Assert.Equal((2.5f, 4f), (cylinder.Radius, cylinder.Length));
    }

    private static ColliderFixture FixtureOf(World world)
    {
        var reference = Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(world));
        return ((CollisionComponent)reference.Entity.RootComponent).Fixtures[0];
    }

    private JObject SaveToJson(object asset)
    {
        EditorAssetWriterService.SaveAsset(FileName, asset);
        return JObject.Parse(File.ReadAllText(Path.Combine(_root.FullName, FileName)));
    }

    private void AssertRefused(object asset, string named)
    {
        string path = Path.Combine(_root.FullName, FileName);
        File.WriteAllText(path, "untouched");

        var error = Assert.Throws<InvalidOperationException>(() => EditorAssetWriterService.SaveAsset(FileName, asset));

        Assert.Contains(named, error.Message);
        Assert.Contains("cone", error.Message);
        Assert.Equal("untouched", File.ReadAllText(path));
    }

    private T SaveLoadAndSaveAgain<T>(T asset) where T : ObjectBase
    {
        string path = Path.Combine(_root.FullName, FileName);
        EditorAssetWriterService.SaveAsset(FileName, asset);
        string written = File.ReadAllText(path);

        var info = new AssetInfo(asset.Id) { FileName = FileName, Name = asset.Name };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == asset.Id ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        var loaded = manager.LoadCopy<T>(asset.Id);

        EditorAssetWriterService.SaveAsset(FileName, loaded);
        Assert.Equal(written, File.ReadAllText(path));
        return loaded;
    }
}
