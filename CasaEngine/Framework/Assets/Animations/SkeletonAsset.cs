using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

public sealed class SkeletonAsset : ObjectBase
{
    public List<SkeletonJointAsset> Joints { get; } = new();

    public override void Load(JObject element)
    {
        base.Load(element);
        SkeletonAssetJsonSerializer.Load(this, element);
    }
}

public sealed class SkeletonJointAsset
{
    public string Name { get; set; } = string.Empty;

    public int ParentIndex { get; set; } = -1;

    public BoneTransform LocalBindTransform { get; set; } = BoneTransform.Identity;

    public Matrix InverseBindMatrix { get; set; } = Matrix.Identity;

    public int SkinPaletteIndex { get; set; } = -1;

    /// <summary>True when the joint is declared an attach point (<c>attach_point</c>, written only when true, ADR-0395).</summary>
    public bool IsDeclaredAttachPoint { get; set; }
}

public static class SkeletonAssetJsonSerializer
{
    private const string AttachPointKey = "attach_point";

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

    public static void Load(SkeletonAsset skeletonAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(skeletonAsset);
        ArgumentNullException.ThrowIfNull(node);

        skeletonAsset.Joints.Clear();
        var warnings = new AnimationAssetWarnings();

        if (node["joints"] is not JArray jointsNode)
        {
            return;
        }

        for (var index = 0; index < jointsNode.Count; index++)
        {
            if (jointsNode[index] is JObject jointNode)
            {
                skeletonAsset.Joints.Add(LoadJoint(skeletonAsset, jointNode, warnings));
            }
        }

        warnings.Write("Skeleton", skeletonAsset);
    }

    private static JObject SaveJoint(SkeletonJointAsset joint)
    {
        ArgumentNullException.ThrowIfNull(joint);

        var node = new JObject
        {
            ["name"] = joint.Name,
            ["parent_index"] = joint.ParentIndex,
            ["local_bind_transform"] = AnimationAuthoringJsonSerialization.SaveBoneTransform(joint.LocalBindTransform),
            ["inverse_bind_matrix"] = AnimationAuthoringJsonSerialization.SaveMatrix(joint.InverseBindMatrix),
            ["skin_palette_index"] = joint.SkinPaletteIndex,
        };
        if (joint.IsDeclaredAttachPoint)
        {
            node[AttachPointKey] = true;
        }

        return node;
    }

    private static SkeletonJointAsset LoadJoint(SkeletonAsset skeletonAsset, JObject node, AnimationAssetWarnings warnings)
    {
        ArgumentNullException.ThrowIfNull(node);

        return new SkeletonJointAsset
        {
            Name = warnings.Read(node, "name", "name")?.Value<string>() ?? string.Empty,
            ParentIndex = warnings.Read(node, "parent_index", "parent_index")?.Value<int>() ?? -1,
            LocalBindTransform = AnimationAuthoringJsonSerialization.LoadBoneTransform(node["local_bind_transform"], warnings),
            InverseBindMatrix = AnimationAuthoringJsonSerialization.LoadMatrix(node["inverse_bind_matrix"], warnings),
            SkinPaletteIndex = warnings.Read(node, "skin_palette_index", "skin_palette_index")?.Value<int>() ?? -1,
            IsDeclaredAttachPoint = LoadAttachPoint(skeletonAsset, node),
        };
    }

    private static bool LoadAttachPoint(SkeletonAsset skeletonAsset, JObject node)
    {
        JToken value = node[AttachPointKey];
        if (value == null)
        {
            return false;
        }

        if (value.Type != JTokenType.Boolean)
        {
            throw new InvalidDataException($"Skeleton asset '{skeletonAsset.Name}', joint '{node["name"]}': {AttachPointKey} '{value}' is not a boolean.");
        }

        return value.Value<bool>();
    }
}