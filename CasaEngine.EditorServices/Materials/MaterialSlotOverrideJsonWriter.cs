using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Materials;

public static class MaterialSlotOverrideJsonWriter
{
    public static void Save(MaterialSlotOverride materialSlotOverride, JObject node)
    {
        ArgumentNullException.ThrowIfNull(materialSlotOverride);
        ArgumentNullException.ThrowIfNull(node);

        node["slot_name"] = materialSlotOverride.SlotName;
        node["slot_index"] = materialSlotOverride.SlotIndex;
        node["material_asset_id"] = materialSlotOverride.MaterialAssetId.ToString();

        if (!materialSlotOverride.MaterialInstanceData.IsEmpty)
        {
            var materialInstanceNode = new JObject();
            MaterialInstanceDataJsonWriter.Save(materialSlotOverride.MaterialInstanceData, materialInstanceNode);
            node["material_instance"] = materialInstanceNode;
        }
    }
}
