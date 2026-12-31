using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>A disabled entity is saved as disabled, in the world or placed from an asset (ADR-0583).</summary>
public sealed class EntityEnabledPersistenceTests : IDisposable
{
    private readonly string _projectPath = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
    private readonly Dictionary<Guid, AssetInfo> _assets = new();
    private readonly AssetContentManager _assetContentManager;

    public EntityEnabledPersistenceTests()
    {
        Directory.CreateDirectory(_projectPath);
        _assetContentManager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), _projectPath, id => _assets.GetValueOrDefault(id)),
        };
        _assetContentManager.RegisterAssetLoader(typeof(Entity), new AssetLoader<Entity>());
    }

    public void Dispose() => Directory.Delete(_projectPath, recursive: true);

    [Fact]
    public void AnInlineEntityAndItsChild_StayDisabled_AndTheOthersWriteNothingNew()
    {
        var parent = new Entity { Name = "Parent" };
        parent.AddChild(new Entity { Name = "Off child", IsEnabled = false });
        var off = new Entity { Name = "Off", IsEnabled = false };

        var node = Save(new World(),
            new EntityReference { Entity = parent },
            new EntityReference { Entity = off });
        var loaded = Load(node);

        Assert.Null(node["entity_references"]![0]!["entity"]!["is_enabled"]);
        Assert.False((bool)node["entity_references"]![0]!["entity"]!["children"]![0]!["is_enabled"]!);
        Assert.False((bool)node["entity_references"]![1]!["entity"]!["is_enabled"]!);
        Assert.True(loaded.EntityReferences[0].Entity.IsEnabled);
        Assert.False(loaded.EntityReferences[0].Entity.Children.Single().IsEnabled);
        Assert.False(loaded.EntityReferences[1].Entity.IsEnabled);
    }

    [Fact]
    public void ADisabledInstanceOfAnAsset_IsSavedInItsEnvelope_AndOnlyItIsDisabled()
    {
        var assetId = AddAsset("Lamp", new Entity { Name = "Lamp" });
        var world = OpenWorldWithInstances(assetId, "First", "Second");
        world.EntityReferences[0].Entity.IsEnabled = false;

        var node = Save(world);
        var loaded = Load(node);

        Assert.False((bool)node["entity_references"]![0]!["is_enabled"]!);
        Assert.Null(node["entity_references"]![1]!["is_enabled"]);
        Assert.False(loaded.EntityReferences[0].Entity.IsEnabled);
        Assert.True(loaded.EntityReferences[1].Entity.IsEnabled);
    }

    [Fact]
    public void AnEnabledInstanceOfADisabledAsset_StaysEnabled()
    {
        var assetId = AddAsset("Lamp", new Entity { Name = "Lamp", IsEnabled = false });
        var reference = EntityReference.CreateFromAssetInfo(_assets[assetId], _assetContentManager);
        EditorEntityJsonSerializer.CaptureLoadedReference(reference);
        reference.Entity.IsEnabled = true;

        var loaded = Load(Save(new World(), reference));

        Assert.True(loaded.EntityReferences[0].Entity.IsEnabled);
    }

    [Fact]
    public void AnOldFile_GivesEnabledEntities()
    {
        var assetId = AddAsset("Lamp", new Entity { Name = "Lamp" });
        var node = Save(new World(), new EntityReference { Entity = new Entity { Name = "Inline" } });
        ((JArray)node["entity_references"]!).Add(Envelope(assetId, "Instance"));

        var loaded = Load(node);

        Assert.All(loaded.EntityReferences, reference => Assert.True(reference.Entity.IsEnabled));
    }

    [Fact]
    public void ADisabledEntity_IsDisabledInPlay()
    {
        var assetId = AddAsset("Lamp", new Entity { Name = "Lamp" });
        var world = OpenWorldWithInstances(assetId, "First");
        world.EntityReferences[0].Entity.IsEnabled = false;

        var play = EditorWorldPlaySnapshot.CreatePlayWorld(world);
        play.EntityReferences[0].Load(_assetContentManager);

        Assert.False(play.EntityReferences[0].Entity.IsEnabled);
    }

    private Guid AddAsset(string name, Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var info = new AssetInfo(entity.Id) { Name = name, FileName = name + ".entity" };
        File.WriteAllText(Path.Combine(_projectPath, info.FileName), node.ToString());
        _assets.Add(info.Id, info);
        return info.Id;
    }

    private static JObject Envelope(Guid assetId, string name)
    {
        var transform = new JObject();
        new CasaEngine.Core.Math.LocalTransform().Save(transform);
        return new JObject { ["asset_id"] = assetId, ["name"] = name, ["initial_local_transform"] = transform };
    }

    private World OpenWorldWithInstances(Guid assetId, params string[] names)
    {
        var node = Save(new World());
        node["entity_references"] = new JArray(names.Select(name => Envelope(assetId, name)));
        var world = Load(node);
        foreach (var reference in world.EntityReferences)
        {
            EditorEntityJsonSerializer.CaptureLoadedReference(reference);
        }

        return world;
    }

    private static JObject Save(World world, params EntityReference[] references)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, references.Length > 0 ? references : world.EntityReferences, node);
        return node;
    }

    private World Load(JObject node)
    {
        var world = new World();
        world.Load((JObject)node.DeepClone());
        foreach (var reference in world.EntityReferences)
        {
            reference.Load(_assetContentManager);
        }

        return world;
    }
}
