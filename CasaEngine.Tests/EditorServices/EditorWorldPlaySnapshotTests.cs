using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

public class EditorWorldPlaySnapshotTests
{
    private static World CreateEditWorld()
    {
        var world = new World
        {
            Name = "EditWorld",
            FileName = "EditWorld.world",
            GameplayProxyClassName = typeof(CasaEngine.Framework.Scripting.ScriptArcBallCamera).FullName,
        };

        var entity = new Entity
        {
            Name = "Hero",
            RootComponent = new LightComponent(),
        };

        EditorWorldEditingService.AddEntityReference(world, new EntityReference
        {
            AssetId = Guid.Empty,
            Entity = entity,
        });

        return world;
    }

    [Fact]
    public void Capture_WritesWorldDocumentShape()
    {
        var world = CreateEditWorld();

        var snapshot = EditorWorldPlaySnapshot.Capture(world);

        Assert.Equal("EditWorld", (string?)snapshot["name"]);
        Assert.Equal(typeof(CasaEngine.Framework.Scripting.ScriptArcBallCamera).FullName, (string?)snapshot["script_class_name"]);
        var references = Assert.IsType<JArray>(snapshot["entity_references"]);
        var referenceNode = Assert.IsType<JObject>(Assert.Single(references));
        var entityNode = Assert.IsType<JObject>(referenceNode["entity"]);
        Assert.Equal("Hero", (string?)entityNode["name"]);
    }

    [Fact]
    public void CreatePlayWorld_ProducesIndependentWorldWithSameContent()
    {
        var editWorld = CreateEditWorld();

        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);

        Assert.NotSame(editWorld, playWorld);
        Assert.Equal(editWorld.Name, playWorld.Name);
        Assert.Equal(editWorld.FileName, playWorld.FileName);
        Assert.Equal(editWorld.GameplayProxyClassName, playWorld.GameplayProxyClassName);

        // The play copy carries the reference data; entities materialize at LoadContent,
        // exactly like a world loaded from disk.
        Assert.Empty(playWorld.Entities);
    }

    [Fact]
    public void TwoPlayWorldsOfOneSnapshot_DoNotShareTheStateOfTheirScript()
    {
        var snapshot = EditorWorldPlaySnapshot.Capture(CreateEditWorld());
        snapshot["script"] = new JObject { ["gold"] = 5 };

        var first = EditorWorldPlaySnapshot.CreatePlayWorld(snapshot);
        first.GameplayProxyState["gold"] = 9;
        var second = EditorWorldPlaySnapshot.CreatePlayWorld(snapshot);

        Assert.Equal(5, (int)second.GameplayProxyState["gold"]!);
        Assert.Equal(5, (int)snapshot["script"]!["gold"]!);
    }

    [Fact]
    public void CreatePlayWorld_DoesNotTouchTheEditWorld()
    {
        var editWorld = CreateEditWorld();
        var entityBefore = Assert.Single(editWorld.Entities);

        EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);

        var entityAfter = Assert.Single(editWorld.Entities);
        Assert.Same(entityBefore, entityAfter);
        Assert.Equal("EditWorld", editWorld.Name);
    }

    [Fact]
    public void Capture_ProducesLoadableInlineEntityData()
    {
        var editWorld = CreateEditWorld();
        var snapshot = EditorWorldPlaySnapshot.Capture(editWorld);

        var references = Assert.IsType<JArray>(snapshot["entity_references"]);
        var entityNode = Assert.IsType<JObject>(Assert.IsType<JObject>(references[0])["entity"]);

        // ADR-0037 (P4): an inline entity is deserialized directly, as EntityReference does.
        var materialized = new Entity();
        materialized.Load(entityNode);

        Assert.Equal("Hero", materialized.Name);
        Assert.IsType<LightComponent>(materialized.RootComponent);
    }

    private static readonly Guid SkinnedMeshAssetId = new("5f0c7d0e-2b1a-4c55-9f6e-0a1b2c3d4e01");
    private static readonly Guid RiggedModelAssetId = new("5f0c7d0e-2b1a-4c55-9f6e-0a1b2c3d4e02");

    // The serializer the play snapshot and the world writer use (EditorEntityJsonSerializer.SaveWorld), fed with a reference
    // that was never added to the world: adding it would initialize the component against a world without a game.
    private static JObject CaptureWorldWithSkinnedMesh(Guid skinnedMeshAssetId, SkinnedMesh skinnedMesh)
    {
        var world = new World { Name = "EditWorld", FileName = "EditWorld.world" };
        var component = new SkinnedMeshComponent { SkinnedMeshAssetId = skinnedMeshAssetId, SkinnedMesh = skinnedMesh };
        var reference = new EntityReference
        {
            AssetId = Guid.Empty,
            Entity = new Entity { Name = "Model", RootComponent = component },
        };

        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, new[] { reference }, node);
        return node;
    }

    private static JObject GetRootComponentNode(JObject snapshot)
    {
        var references = Assert.IsType<JArray>(snapshot["entity_references"]);
        var referenceNode = Assert.IsType<JObject>(Assert.Single(references));
        var entityNode = Assert.IsType<JObject>(referenceNode["entity"]);
        return Assert.IsType<JObject>(entityNode["root_component"]);
    }

    // The play copy reads skinned_mesh_id as the id of the SkinnedMesh asset (.model). Writing the id of the rigged model
    // (.gltf/.glb) there made the play copy acquire a SkinnedMesh under an id the edit world had cached as a RiggedModel.
    [Fact]
    public void Capture_WritesTheSkinnedMeshAssetIdOfASkinnedMeshComponent()
    {
        var skinnedMesh = new SkinnedMesh { RiggedModelAssetId = RiggedModelAssetId };
        var rootNode = GetRootComponentNode(CaptureWorldWithSkinnedMesh(SkinnedMeshAssetId, skinnedMesh));

        Assert.Equal(SkinnedMeshAssetId.ToString(), (string?)rootNode["skinned_mesh_id"]);

        var reloaded = new SkinnedMeshComponent();
        reloaded.Load(rootNode);
        Assert.Equal(SkinnedMeshAssetId, reloaded.SkinnedMeshAssetId);
    }

    // A mesh set in code, without an asset id (as an editor preview does), has no asset to name: the play copy gets none.
    [Fact]
    public void Capture_WritesAnEmptyIdForASkinnedMeshSetWithoutAnAsset()
    {
        var skinnedMesh = new SkinnedMesh { RiggedModelAssetId = RiggedModelAssetId };
        var rootNode = GetRootComponentNode(CaptureWorldWithSkinnedMesh(Guid.Empty, skinnedMesh));

        Assert.Equal(Guid.Empty.ToString(), (string?)rootNode["skinned_mesh_id"]);
    }
}
