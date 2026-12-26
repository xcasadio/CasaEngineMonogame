using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Materials;

public static class MaterialInstanceDataJsonWriter
{
    public static void Save(MaterialInstanceData materialInstanceData, JObject node)
    {
        ArgumentNullException.ThrowIfNull(materialInstanceData);
        ArgumentNullException.ThrowIfNull(node);

        if (materialInstanceData.PropertyOverrideCount == 0)
        {
            return;
        }

        var propertyOverridesNode = new JObject();
        foreach (var pair in materialInstanceData.PropertyOverrides)
        {
            propertyOverridesNode[pair.Key] = MaterialValueJsonWriter.SaveTyped(pair.Value);
        }

        if (propertyOverridesNode.Count > 0)
        {
            node["property_overrides"] = propertyOverridesNode;
        }
    }
}
