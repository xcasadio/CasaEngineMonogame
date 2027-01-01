using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework.Graphics;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Serialization;

public class JsonHelperNamedReadTests : IDisposable
{
    private readonly WarningCapture _warnings = WarningCapture.Start();

    public void Dispose() => _warnings.Dispose();

    private static string Owner() => "thing " + Guid.NewGuid().ToString("N");

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "count": null }""")]
    [InlineData("""{ "count": "many" }""")]
    public void ReadRequired_RefusesAndNamesTheKeyAndTheObject(string json)
    {
        string owner = Owner();

        var exception = Assert.Throws<InvalidDataException>(() => JObject.Parse(json).ReadRequired("count", owner, JsonHelper.GetInt32));

        Assert.Contains("'count'", exception.Message);
        Assert.Contains(owner, exception.Message);
        if (json.Contains("many"))
        {
            Assert.Contains("many", exception.Message);
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "count": "many" }""")]
    public void ReadOptional_GivesTheDefaultAndWarnsOnce(string json)
    {
        string owner = Owner();

        Assert.Equal(7, JObject.Parse(json).ReadOptional("count", owner, JsonHelper.GetInt32, 7));

        string warning = Assert.Single(_warnings.Containing(owner));
        Assert.Contains("'count'", warning);
    }

    [Fact]
    public void ReadOptional_AValidValue_WarnsNothing()
    {
        string owner = Owner();

        Assert.Equal(3, JObject.Parse("""{ "count": 3 }""").ReadOptional("count", owner, JsonHelper.GetInt32, 7));
        Assert.Empty(_warnings.Containing(owner));
    }

    [Theory]
    [InlineData("""{ "mode": "Sideways" }""")]
    [InlineData("""{ "mode": "42" }""")]
    public void ReadEnum_AValueOutsideTheList_IsAWrongValue(string json)
    {
        string owner = Owner();
        var node = JObject.Parse(json);

        var exception = Assert.Throws<InvalidDataException>(() => node.ReadRequiredEnum<TextureAddressMode>("mode", owner));
        Assert.Contains("'mode'", exception.Message);

        Assert.Equal(TextureAddressMode.Clamp, node.ReadOptionalEnum("mode", owner, TextureAddressMode.Clamp));
        Assert.Single(_warnings.Containing(owner));
    }

    [Fact]
    public void Texture_WithoutSamplerState_LoadsWithTheDefaultOne_AndWarns()
    {
        var texture = new Texture();
        string name = Owner();

        texture.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = name,
            ["texture_asset_id"] = Guid.NewGuid().ToString()
        });

        Assert.Same(SamplerState.AnisotropicWrap, texture.PreferredSamplerState);
        Assert.Contains("'sampler_state'", Assert.Single(_warnings.Containing(name)));
    }

    [Fact]
    public void Texture_WithoutImageId_IsRefusedWithTheKey()
    {
        var exception = Assert.Throws<InvalidDataException>(() => new Texture().Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "orphan"
        }));

        Assert.Contains("'texture_asset_id'", exception.Message);
        Assert.Contains("orphan", exception.Message);
    }
}
