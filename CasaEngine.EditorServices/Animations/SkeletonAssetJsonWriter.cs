using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class SkeletonAssetJsonWriter
{
    public static void Save(SkeletonAsset skeletonAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(skeletonAsset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = skeletonAsset.Id.ToString();
        node["name"] = skeletonAsset.Name;

        var jointsNode = new JArray();
        for (var index = 0; index < skeletonAsset.Joints.Count; index++)
        {
            jointsNode.Add(SaveJoint(skeletonAsset.Joints[index]));
        }

        node["joints"] = jointsNode;
    }

    private static JObject SaveJoint(SkeletonJointAsset joint)
    {
        ArgumentNullException.ThrowIfNull(joint);

        var node = new JObject
        {
            ["name"] = joint.Name,
            ["parent_index"] = joint.ParentIndex,
            ["local_bind_transform"] = AnimationAuthoringJsonWriter.SaveBoneTransform(joint.LocalBindTransform),
            ["inverse_bind_matrix"] = AnimationAuthoringJsonWriter.SaveMatrix(joint.InverseBindMatrix),
            ["skin_palette_index"] = joint.SkinPaletteIndex,
        };
        if (joint.IsDeclaredAttachPoint)
        {
            node[SkeletonAssetJsonSerializer.AttachPointKey] = true;
        }

        return node;
    }
}
