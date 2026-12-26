using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Textures;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices;

/// <summary>What the editor saves of the state the engine keeps to itself comes back as it was.</summary>
public sealed class SavedPrivateStateRoundTripTests
{
    [Fact]
    public void TheImageOfATexture_ComesBack()
    {
        var imageId = Guid.NewGuid();
        Assert.True(EditorAssetWriterService.TrySerializeAsset(new Texture(imageId, null), out var saved));

        var loaded = new Texture();
        loaded.Load(saved);

        Assert.Equal(imageId.ToString(), (string?)saved["texture_asset_id"]);
        Assert.Equal(imageId, loaded.ImageAssetId);
    }

    [Fact]
    public void TheEntitiesOfAWorld_ComeBack()
    {
        var world = new World { Name = "saved" };
        var entity = new Entity { Name = "door" };
        world.AddEntityReferenceImmediate(new EntityReference { Name = "door", Entity = entity }, entity);
        var saved = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, saved);

        var loaded = new World();
        loaded.Load(saved);

        Assert.Equal("door", (string?)Assert.Single((JArray)saved["entity_references"]!)["entity"]!["name"]);
        var reference = Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(loaded));
        reference.Load((AssetContentManager)null!);
        Assert.Equal("door", reference.Entity.Name);
    }

    [Fact]
    public void ASpriteThatWaitsToBeLoaded_KeepsItsNameAndItsIdentifier()
    {
        var sprite = new AssetInfo(Guid.NewGuid()) { Name = "hero", FileName = $"{Guid.NewGuid():N}.sprite" };
        AssetCatalog.AddInternal(sprite);
        try
        {
            var entity = new Entity { RootComponent = new StaticSpriteComponent { SpriteAssetId = sprite.Id } };
            var saved = new JObject();
            EditorEntityJsonSerializer.SaveEntity(entity, saved);

            var loaded = new Entity();
            loaded.Load(saved);
            var again = new JObject();
            EditorEntityJsonSerializer.SaveEntity(loaded, again);

            Assert.Equal("hero", (string?)saved["root_component"]!["spriteDataName"]);
            Assert.Equal(sprite.Id.ToString(), (string?)saved["root_component"]!["sprite_asset_id"]);
            Assert.Equal(saved.ToString(), again.ToString());
        }
        finally
        {
            AssetCatalog.RemoveInternal(sprite.Id, out _);
        }
    }
}
