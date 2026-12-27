using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of the material documents: a material asset, instance data and a slot override.</summary>
public sealed class MaterialJsonWriterTests
{
    private static readonly Guid SomeId = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void AMaterialThatSetsEverything_IsWrittenAsTheReferenceText()
    {
        var material = new MaterialAsset("lit-pbr")
        {
            Name = "Everything",
            ParentMaterialAssetId = SomeId,
            ShaderAssetId = SomeId,
            IsTransparent = true,
            Queue = RenderQueue.Transparent,
            CastShadows = false,
            ReceiveShadows = false,
            BlendStateName = "AlphaBlend",
            DepthStencilStateName = "Read",
            RasterizerStateName = "CullNone",
            SamplerStateName = "LinearWrap",
            DepthBias = 0.25f,
            SlopeScaleDepthBias = -1.5f,
        };
        foreach (var property in material.GetRequiredDefinition().Properties)
        {
            material.SetPropertyValue(property.Key, ValueOf(property.ValueType));
        }

        var node = new JObject();
        MaterialAssetJsonWriter.Save(material, node);

        AssertWrittenAs("material-full.json", node.ToString().Replace(material.Id.ToString(), "<id>"));
    }

    [Fact]
    public void AMaterialThatSetsNothing_IsWrittenAsTheReferenceText()
    {
        var material = new MaterialAsset("lit-diffuse") { Name = "Nothing" };

        var node = new JObject();
        MaterialAssetJsonWriter.Save(material, node);

        AssertWrittenAs("material-default.json", node.ToString().Replace(material.Id.ToString(), "<id>"));
    }

    [Fact]
    public void ASlotOverrideWithEveryValueType_IsWrittenAsTheReferenceText()
    {
        var slot = new MaterialSlotOverride { SlotName = "body", SlotIndex = 2, MaterialAssetId = SomeId };
        foreach (var type in Enum.GetValues<MaterialPropertyType>())
        {
            slot.MaterialInstanceData.SetPropertyOverride(type.ToString(), ValueOf(type));
        }

        var node = new JObject();
        MaterialSlotOverrideJsonWriter.Save(slot, node);
        var instance = new JObject();
        MaterialInstanceDataJsonWriter.Save(slot.MaterialInstanceData, instance);
        var empty = new JObject();
        MaterialSlotOverrideJsonWriter.Save(new MaterialSlotOverride(), empty);
        MaterialInstanceDataJsonWriter.Save(new MaterialInstanceData(), empty);

        AssertWrittenAs("material-slot-override.json", new JArray(node, instance, empty).ToString());
    }

    private static MaterialValue ValueOf(MaterialPropertyType type) => type switch
    {
        MaterialPropertyType.Float => MaterialValue.FromFloat(0.75f),
        MaterialPropertyType.Integer => MaterialValue.FromInteger(-7),
        MaterialPropertyType.Boolean => MaterialValue.FromBoolean(true),
        MaterialPropertyType.Color => MaterialValue.FromColor(new Color(10, 20, 30, 40)),
        MaterialPropertyType.Vector2 => MaterialValue.FromVector2(new Vector2(1.5f, -2f)),
        MaterialPropertyType.Vector3 => MaterialValue.FromVector3(new Vector3(1f, 2.5f, -3f)),
        MaterialPropertyType.Vector4 => MaterialValue.FromVector4(new Vector4(0.1f, 0.2f, 0.3f, 0.4f)),
        MaterialPropertyType.Texture => MaterialValue.FromTextureId(SomeId),
        MaterialPropertyType.Enum => MaterialValue.FromEnum("Choice"),
        _ => MaterialValue.FromString("text"),
    };

    private static void AssertWrittenAs(string fixture, string actual)
    {
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
