using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Textures;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The import, the reimport and the texture panel write the same <c>.texture</c> document.</summary>
public sealed class TextureDocumentTests
{
    [Fact]
    public void TheImportedDocument_IsTheOneThePanelSaves()
    {
        var imageId = Guid.NewGuid();
        var texture = new Texture(imageId, null!) { Name = "model_wood" };

        Assert.True(EditorAssetWriterService.TrySerializeAsset(texture, out var saved));
        JObject imported = EditorAssetImportService.CreateTextureWrapperDocument(texture.Id, texture.Name, imageId);

        Assert.Equal(saved.ToString(), imported.ToString());
        Assert.Equal(new[] { "id", "name", "texture_asset_id", "sampler_state" }, imported.Properties().Select(property => property.Name));
        Assert.Equal(imageId.ToString(), (string?)imported["texture_asset_id"]);
    }
}
