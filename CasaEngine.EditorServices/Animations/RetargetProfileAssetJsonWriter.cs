using CasaEngine.Framework.Assets.Animations;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

/// <summary>Writes the <c>.retargetProfile</c> asset that the engine reads (ADR-0527).</summary>
public static class RetargetProfileAssetJsonWriter
{
    public static void Save(RetargetProfileAsset retargetProfileAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(retargetProfileAsset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = retargetProfileAsset.Id.ToString();
        node["name"] = retargetProfileAsset.Name;
        node["source_skeleton_asset_id"] = retargetProfileAsset.SourceSkeletonAssetId.ToString();
        node["target_skeleton_asset_id"] = retargetProfileAsset.TargetSkeletonAssetId.ToString();
        node["reference_pose_mode"] = retargetProfileAsset.ReferencePoseMode.ToString();
        node["source_forward_axis"] = retargetProfileAsset.SourceForwardAxis.ToString();
        node["source_up_axis"] = retargetProfileAsset.SourceUpAxis.ToString();
        node["target_forward_axis"] = retargetProfileAsset.TargetForwardAxis.ToString();
        node["target_up_axis"] = retargetProfileAsset.TargetUpAxis.ToString();
        node["root_translation_scale"] = retargetProfileAsset.RootTranslationScale;

        var mappingsNode = new JArray();
        for (var mappingIndex = 0; mappingIndex < retargetProfileAsset.JointMappings.Count; mappingIndex++)
        {
            mappingsNode.Add(SaveMapping(retargetProfileAsset.JointMappings[mappingIndex]));
        }

        node["joint_mappings"] = mappingsNode;
    }

    private static JObject SaveMapping(RetargetJointMappingAsset mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);

        return new JObject
        {
            ["source_joint_name"] = mapping.SourceJointName,
            ["target_joint_name"] = mapping.TargetJointName,
            ["translation_scale"] = mapping.TranslationScale,
        };
    }
}
