using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Materials.Serialization;

public static class MaterialAssetJsonSerializer
{
    public static void Load(MaterialAsset materialAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(materialAsset);
        ArgumentNullException.ThrowIfNull(node);

        if (node["definition_id"] is null)
        {
            if (node["type"] is not null)
            {
                throw new InvalidOperationException(
                    $"'{node["name"]}' is an old material document ('type' without 'definition_id'): it is no longer read. Create a Material asset.");
            }

            throw new InvalidOperationException("Material asset is missing 'definition_id'.");
        }

        materialAsset.ClearPropertyValues();
        materialAsset.DefinitionId = node["definition_id"]?.Value<string>()
            ?? throw new InvalidOperationException("Material asset is missing 'definition_id'.");
        materialAsset.ParentMaterialAssetId = node["parent_material_asset_id"]?.GetGuid() ?? Guid.Empty;
        materialAsset.ShaderAssetId = node["shader_asset_id"]?.GetGuid() ?? Guid.Empty;
        materialAsset.IsTransparent = node["is_transparent"]?.Value<bool>() ?? false;
        materialAsset.Queue = node["queue"] is { } queueToken
            && Enum.TryParse<RenderQueue>(queueToken.Value<string>(), true, out var queue)
                ? queue
                : RenderQueue.Opaque;
        materialAsset.CastShadows = node["cast_shadows"]?.Value<bool>() ?? true;
        materialAsset.ReceiveShadows = node["receive_shadows"]?.Value<bool>() ?? true;
        materialAsset.BlendStateName = node["blend_state"]?.Value<string>() ?? MaterialAsset.DefaultBlendStateName;
        materialAsset.DepthStencilStateName = node["depth_stencil_state"]?.Value<string>() ?? MaterialAsset.DefaultDepthStencilStateName;
        materialAsset.RasterizerStateName = node["rasterizer_state"]?.Value<string>() ?? MaterialAsset.DefaultRasterizerStateName;
        materialAsset.DepthBias = node["depth_bias"]?.Value<float>() ?? 0f;
        materialAsset.SlopeScaleDepthBias = node["slope_scale_depth_bias"]?.Value<float>() ?? 0f;
        materialAsset.SamplerStateName = node["sampler_state"]?.Value<string>() ?? MaterialAsset.DefaultSamplerStateName;

        if (node["properties"] is not JObject propertiesNode)
        {
            return;
        }

        var definition = materialAsset.GetRequiredDefinition();
        foreach (var propertyNode in propertiesNode.Properties())
        {
            // A project type changes as its file does: a value it no longer takes must not make the material unreadable.
            if (definition.Project != null)
            {
                LoadProjectValue(materialAsset, definition, propertyNode);
                continue;
            }

            if (!definition.TryGetPropertyBySerializedName(propertyNode.Name, out var propertyDefinition))
            {
                throw new KeyNotFoundException(
                    $"Material definition '{definition.Id}' does not expose a property named '{propertyNode.Name}'.");
            }

            var value = MaterialValueJsonSerializer.Load(propertyDefinition.ValueType, propertyNode.Value);
            materialAsset.SetPropertyValue(propertyDefinition.Key, value);
        }
    }

    private static void LoadProjectValue(MaterialAsset materialAsset, MaterialDefinition definition, JProperty propertyNode)
    {
        string reason;
        if (!definition.TryGetPropertyBySerializedName(propertyNode.Name, out var propertyDefinition))
        {
            reason = "the type has no such parameter";
        }
        else if (MaterialValueJsonSerializer.TryLoad(propertyDefinition.ValueType, propertyNode.Value, out var value, out reason))
        {
            bool finite = MaterialValueBounds.IsFinite(value);
            if (finite && value.TryGetFloat(out float number))
            {
                value = MaterialValue.FromFloat(MaterialValueBounds.Clamp(
                    propertyDefinition, number, materialAsset.Id, materialAsset.Name, fromObject: false));
            }

            if (!finite)
            {
                reason = MaterialValueBounds.NotFiniteReason;
            }
            else if (propertyDefinition.IsValueCompatible(value, out reason))
            {
                materialAsset.SetPropertyValue(propertyDefinition.Key, value);
                return;
            }
        }

        if (MaterialDefinitionRegistry.ShouldWarnIgnoredValue(materialAsset.Id, propertyNode.Name))
        {
            Logs.WriteWarning(
                $"Material '{materialAsset.Name}' ({materialAsset.Id}): the value of '{propertyNode.Name}' is ignored, the default applies ({reason}).");
        }
    }
}
