using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Materials;

/// <summary>Writes a <c>.matdef</c> file, in a fixed order, so that the same type always gives the same bytes.</summary>
public static class ProjectMaterialDefinitionJsonWriter
{
    public static void Save(ProjectMaterialDefinition definition, JObject node)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(node);

        node["version"] = ProjectMaterialDefinition.CurrentVersion;
        node["name"] = definition.Name;
        node["shader_asset_id"] = definition.ShaderAssetId.ToString();
        if (definition.Surface is { } surface)
        {
            node["surface"] = surface.ToString();
        }

        if (definition.TwoSided is { } twoSided)
        {
            node["two_sided"] = twoSided;
        }

        var parameters = new JArray();
        for (int i = 0; i < definition.Parameters.Count; i++)
        {
            parameters.Add(SaveParameter(definition.Parameters[i]));
        }

        node["parameters"] = parameters;
    }

    private static JObject SaveParameter(ProjectMaterialParameter parameter)
    {
        var node = new JObject
        {
            ["key"] = parameter.Key,
            ["name"] = parameter.Name,
            ["type"] = parameter.Type.ToString(),
            ["shader_parameter"] = parameter.ShaderParameter,
        };

        if (parameter.Default != null)
        {
            node["default"] = MaterialValueJsonWriter.Save(parameter.Type, parameter.Default);
        }

        if (parameter.Min is { } min)
        {
            node["min"] = min;
        }

        if (parameter.Max is { } max)
        {
            node["max"] = max;
        }

        if (parameter.EmptyTexture is { } emptyTexture)
        {
            node["empty_texture"] = emptyTexture.ToString();
        }

        return node;
    }
}
