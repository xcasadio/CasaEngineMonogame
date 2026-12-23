using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The <c>disable_fog</c> property of the three built-in material definitions: its declaration, its compilation and its file.</summary>
public class MaterialDisableFogTests
{
    [Theory]
    [InlineData("lit-diffuse")]
    [InlineData("unlit-texture")]
    [InlineData("lit-pbr")]
    public void Definition_DeclaresABooleanOffByDefaultWithoutSlotOverride(string definitionId)
    {
        var property = MaterialDefinitionRegistry.GetRequiredById(definitionId).GetRequiredProperty("disable_fog");

        Assert.Equal(MaterialPropertyType.Boolean, property.ValueType);
        Assert.Equal(MaterialPropertyGroup.Rendering, property.Group);
        Assert.False(property.GetDefaultValue<bool>());
        Assert.False(property.Flags.HasFlag(MaterialPropertyFlags.SupportsOverrides));
    }

    [Theory]
    [InlineData("lit-diffuse")]
    [InlineData("unlit-texture")]
    [InlineData("lit-pbr")]
    public void Compile_ReadsTheProperty_AndKeepsTheFogWithoutIt(string definitionId)
    {
        var asset = new MaterialAsset(definitionId);
        Assert.False(new MaterialCompiler().CompileRuntimeMaterial(asset, new AssetContentManager()).DisableFog);

        asset.SetPropertyValue("disable_fog", MaterialValue.FromBoolean(true));
        Assert.True(new MaterialCompiler().CompileRuntimeMaterial(asset, new AssetContentManager()).DisableFog);
    }

    [Theory]
    [InlineData("lit-diffuse")]
    [InlineData("unlit-texture")]
    [InlineData("lit-pbr")]
    public void File_OfAMaterialWithoutTheProperty_IsUnchanged_AndARoundTripKeepsIt(string definitionId)
    {
        var plain = new JObject();
        MaterialAssetJsonSerializer.Save(new MaterialAsset(definitionId) { Name = "Stone" }, plain);
        Assert.DoesNotContain("fog", plain.ToString(), StringComparison.OrdinalIgnoreCase);

        // The serializer leaves the id and the name of the asset to its caller.
        var reloaded = new MaterialAsset(definitionId) { Name = "Stone" };
        MaterialAssetJsonSerializer.Load(reloaded, plain);
        var again = new JObject();
        MaterialAssetJsonSerializer.Save(reloaded, again);
        plain.Remove("id");
        again.Remove("id");
        Assert.Equal(plain.ToString(), again.ToString());

        var exempted = new MaterialAsset(definitionId);
        exempted.SetPropertyValue("disable_fog", MaterialValue.FromBoolean(true));
        var node = new JObject();
        MaterialAssetJsonSerializer.Save(exempted, node);
        var loaded = new MaterialAsset(definitionId);
        MaterialAssetJsonSerializer.Load(loaded, node);
        Assert.True(new MaterialCompiler().CompileRuntimeMaterial(loaded, new AssetContentManager()).DisableFog);
    }
}
