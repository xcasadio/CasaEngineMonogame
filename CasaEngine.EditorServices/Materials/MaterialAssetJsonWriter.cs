using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Materials;

public static class MaterialAssetJsonWriter
{
    public static void Save(MaterialAsset materialAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(materialAsset);
        ArgumentNullException.ThrowIfNull(node);

        var definition = materialAsset.GetRequiredDefinition();

        node["id"] = materialAsset.Id.ToString();
        node["name"] = materialAsset.Name;
        node["definition_id"] = definition.Id;
        if (materialAsset.ParentMaterialAssetId != Guid.Empty)
        {
            node["parent_material_asset_id"] = materialAsset.ParentMaterialAssetId.ToString();
        }

        node["shader_asset_id"] = materialAsset.ShaderAssetId.ToString();
        node["is_transparent"] = materialAsset.IsTransparent;
        node["queue"] = materialAsset.Queue.ToString();
        node["cast_shadows"] = materialAsset.CastShadows;
        node["receive_shadows"] = materialAsset.ReceiveShadows;
        node["blend_state"] = materialAsset.BlendStateName;
        node["depth_stencil_state"] = materialAsset.DepthStencilStateName;
        node["rasterizer_state"] = materialAsset.RasterizerStateName;
        // ADR-0329: written only when not 0, so that a material without bias is unchanged to the byte.
        if (materialAsset.DepthBias != 0f)
        {
            node["depth_bias"] = materialAsset.DepthBias;
        }

        if (materialAsset.SlopeScaleDepthBias != 0f)
        {
            node["slope_scale_depth_bias"] = materialAsset.SlopeScaleDepthBias;
        }

        node["sampler_state"] = materialAsset.SamplerStateName;

        var propertiesNode = new JObject();
        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var propertyDefinition = definition.Properties[i];
            if (!materialAsset.PropertyValues.TryGetValue(propertyDefinition.Key, out var value))
            {
                continue;
            }

            propertiesNode[propertyDefinition.Key] = MaterialValueJsonWriter.Save(propertyDefinition.ValueType, value);
        }

        node["properties"] = propertiesNode;
    }
}
