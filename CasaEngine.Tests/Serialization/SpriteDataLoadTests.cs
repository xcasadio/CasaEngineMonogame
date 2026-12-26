using CasaEngine.Framework.Assets.Sprites;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Serialization;

public class SpriteDataLoadTests
{
    private const string Sprite = """
        {
          "id": "8b0b6e58-57a4-4f3c-9a3a-2a9a3a0d9d11",
          "name": "hero",
          "sprite_sheet_asset_id": "1d1d9a57-07c6-4a8e-8f0e-6a2b0c2a7f10",
          "location": { "x": 1, "y": 2, "w": 3, "h": 4 },
          "hotspot": { "x": 1, "y": 1 },
          "collisions": [ { "location": { "x": 0, "y": 0 }, "orientation": 0, "shape_type": "Rectangle", "w": 2, "h": 2 } ],
          "sockets": [ { "name": "hand", "position": { "x": 1, "y": 1 } } ]
        }
        """;

    [Fact]
    public void TheCompleteSpriteLoads()
    {
        var sprite = new SpriteData();

        sprite.Load(JObject.Parse(Sprite));

        Assert.Single(sprite.CollisionShapes);
        Assert.Single(sprite.Sockets);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    public void AMissingIdOrName_IsNamed(string field)
    {
        var document = JObject.Parse(Sprite);
        document.Remove(field);

        var exception = Assert.Throws<InvalidDataException>(() => new SpriteData().Load(document));

        Assert.Contains($"'{field}'", exception.Message);
    }

    [Theory]
    [InlineData("sprite_sheet_asset_id", "sprite_sheet_asset_id")]
    [InlineData("location", "location")]
    [InlineData("hotspot", "hotspot")]
    [InlineData("location.w", "location")]
    [InlineData("collisions[0].location", "location")]
    [InlineData("collisions[0].orientation", "orientation")]
    [InlineData("collisions[0].shape_type", "shape_type")]
    [InlineData("sockets[0].name", "name")]
    [InlineData("sockets[0].position", "position")]
    public void AMissingRequiredField_IsNamed(string path, string field)
    {
        var document = JObject.Parse(Sprite);
        document.SelectToken(path)!.Parent!.Remove();

        var exception = Assert.Throws<InvalidDataException>(() => new SpriteData().Load(document));

        Assert.Contains($"'{field}'", exception.Message);
        Assert.Contains("hero", exception.Message);
    }
}
