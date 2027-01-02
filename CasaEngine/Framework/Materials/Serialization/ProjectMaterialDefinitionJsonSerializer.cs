using System.Reflection;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Rendering.Shaders;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Materials.Serialization;

/// <summary>Reads a <c>.matdef</c> file. Every refusal names the file and the field.</summary>
public static class ProjectMaterialDefinitionJsonSerializer
{
    // The names the engine writes itself: a parameter that took one would be overwritten, or would overwrite it.
    private static readonly HashSet<string> ReservedShaderParameters = CollectEngineParameterNames();

    public static ProjectMaterialDefinition Load(JObject node, string fileName)
    {
        ArgumentNullException.ThrowIfNull(node);

        var version = Required(node, "version", JTokenType.Integer, fileName, "version");
        if (version is not JValue { Value: long and ProjectMaterialDefinition.CurrentVersion })
        {
            throw Refuse(fileName, "version", $"version {version} is not supported (this engine reads version {ProjectMaterialDefinition.CurrentVersion}).");
        }

        var name = Text(node, "name", fileName, "name");

        var shaderText = Text(node, "shader_asset_id", fileName, "shader_asset_id");
        if (!Guid.TryParse(shaderText, out var shaderAssetId) || shaderAssetId == Guid.Empty)
        {
            throw Refuse(fileName, "shader_asset_id", $"'{shaderText}' is not an asset id.");
        }

        MaterialSurfaceMode? surface = node["surface"] is null ? null : Named<MaterialSurfaceMode>(node, "surface", fileName, "surface");
        bool? twoSided = node["two_sided"] is null
            ? null
            : Required(node, "two_sided", JTokenType.Boolean, fileName, "two_sided").Value<bool>();

        var parameters = new List<ProjectMaterialParameter>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var shaderParameters = new HashSet<string>(StringComparer.Ordinal);
        if (node["parameters"] is { } parametersToken)
        {
            if (parametersToken is not JArray array)
            {
                throw Refuse(fileName, "parameters", "a list is expected.");
            }

            for (int i = 0; i < array.Count; i++)
            {
                if (array[i] is not JObject parameterNode)
                {
                    throw Refuse(fileName, $"parameters[{i}]", "an object is expected.");
                }

                var parameter = LoadParameter(parameterNode, fileName, $"parameters[{i}]");
                if (!keys.Add(parameter.Key))
                {
                    throw Refuse(fileName, $"parameters[{i}].key", $"the key '{parameter.Key}' is used twice.");
                }

                if (!shaderParameters.Add(parameter.ShaderParameter))
                {
                    throw Refuse(fileName, $"parameters[{i}].shader_parameter", $"the parameter '{parameter.ShaderParameter}' is used twice.");
                }

                parameters.Add(parameter);
            }
        }

        return new ProjectMaterialDefinition(name, shaderAssetId, parameters, surface, twoSided);
    }

    private static ProjectMaterialParameter LoadParameter(JObject node, string fileName, string path)
    {
        var key = Text(node, "key", fileName, $"{path}.key");
        var name = Text(node, "name", fileName, $"{path}.name");

        var type = Named<MaterialPropertyType>(node, "type", fileName, $"{path}.type");
        if (type is MaterialPropertyType.Integer or MaterialPropertyType.Enum or MaterialPropertyType.String)
        {
            throw Refuse(fileName, $"{path}.type", $"the type '{type}' of the parameter '{key}' is not allowed.");
        }

        var shaderParameter = Text(node, "shader_parameter", fileName, $"{path}.shader_parameter");
        if (ReservedShaderParameters.Contains(shaderParameter))
        {
            throw Refuse(fileName, $"{path}.shader_parameter", $"the parameter '{key}' targets '{shaderParameter}', a name the engine writes itself.");
        }

        float? min = Number(node, "min", type, fileName, $"{path}.min");
        float? max = Number(node, "max", type, fileName, $"{path}.max");
        if (min > max)
        {
            throw Refuse(fileName, $"{path}.min", $"the minimum of '{key}' is above its maximum.");
        }

        MaterialValue defaultValue = null;
        if (node["default"] is { } defaultToken)
        {
            defaultValue = LoadDefault(type, defaultToken, fileName, $"{path}.default");
            if (!MaterialValueBounds.IsFinite(defaultValue))
            {
                throw Refuse(fileName, $"{path}.default", $"the default of '{key}' is not a finite number.");
            }

            if (defaultValue.TryGetFloat(out var number) && (number < min || number > max))
            {
                throw Refuse(fileName, $"{path}.default", $"the default of '{key}' is outside its bounds.");
            }
        }

        ProjectMaterialEmptyTexture? emptyTexture = null;
        if (node["empty_texture"] is not null)
        {
            if (type != MaterialPropertyType.Texture)
            {
                throw Refuse(fileName, $"{path}.empty_texture", $"'{key}' is not a texture.");
            }

            emptyTexture = Named<ProjectMaterialEmptyTexture>(node, "empty_texture", fileName, $"{path}.empty_texture");
        }

        return new ProjectMaterialParameter(key, name, type, shaderParameter, defaultValue, min, max, emptyTexture);
    }

    private static MaterialValue LoadDefault(MaterialPropertyType type, JToken token, string fileName, string path)
        => MaterialValueJsonSerializer.TryLoad(type, token, out var value, out var reason)
            ? value
            : throw Refuse(fileName, path, $"{reason}.");

    private static float? Number(JObject node, string field, MaterialPropertyType type, string fileName, string path)
    {
        if (node[field] is not { } token)
        {
            return null;
        }

        if (type != MaterialPropertyType.Float)
        {
            throw Refuse(fileName, path, "only a Float parameter has bounds.");
        }

        // An integer too large for a long is a BigInteger, which does not convert.
        if (token is not JValue { Value: long or double })
        {
            throw Refuse(fileName, path, "a number is expected.");
        }

        float number = token.Value<float>();
        return float.IsFinite(number) ? number : throw Refuse(fileName, path, "a finite number is expected.");
    }

    private static TEnum Named<TEnum>(JObject node, string field, string fileName, string path) where TEnum : struct, Enum
    {
        var text = Text(node, field, fileName, path);
        foreach (var value in Enum.GetValues<TEnum>())
        {
            if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        throw Refuse(fileName, path, $"'{text}' is unknown. Allowed values: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }

    private static string Text(JObject node, string field, string fileName, string path)
    {
        var text = Required(node, field, JTokenType.String, fileName, path).Value<string>();
        return string.IsNullOrWhiteSpace(text) ? throw Refuse(fileName, path, "the text is empty.") : text;
    }

    private static JToken Required(JObject node, string field, JTokenType type, string fileName, string path)
    {
        var token = node[field] ?? throw Refuse(fileName, path, "the field is missing.");
        return token.Type == type ? token : throw Refuse(fileName, path, $"a value of kind {type} is expected.");
    }

    private static InvalidDataException Refuse(string fileName, string field, string reason)
        => new($"Material definition '{fileName}', field '{field}': {reason}");

    private static HashSet<string> CollectEngineParameterNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in typeof(ShaderParameterNames).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            switch (field.GetValue(null))
            {
                case string name:
                    names.Add(name);
                    break;
                case string[] many:
                    names.UnionWith(many);
                    break;
            }
        }

        return names;
    }
}
