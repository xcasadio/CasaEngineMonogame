using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets.Animations;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class SkinnedMeshAssetJsonWriter
{
    public static void Save(SkinnedMeshAsset skinnedMeshAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(skinnedMeshAsset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = skinnedMeshAsset.Id.ToString();
        node["name"] = skinnedMeshAsset.Name;
        node["skeleton_asset_id"] = skinnedMeshAsset.SkeletonAssetId.ToString();
        node["geometry_asset_id"] = skinnedMeshAsset.GeometryAssetId.ToString();

        if (skinnedMeshAsset.DefaultAnimationClipAssetId != Guid.Empty)
        {
            node["default_animation_clip_asset_id"] = skinnedMeshAsset.DefaultAnimationClipAssetId.ToString();
        }

        var animationClipIdsNode = new JArray();
        for (var index = 0; index < skinnedMeshAsset.AnimationClipAssetIds.Count; index++)
        {
            animationClipIdsNode.Add(skinnedMeshAsset.AnimationClipAssetIds[index].ToString());
        }

        node["animation_clip_asset_ids"] = animationClipIdsNode;

        if (skinnedMeshAsset.AnimationEvents.Count > 0)
        {
            var animationEventsNode = new JObject();
            for (var clipIndex = 0; clipIndex < skinnedMeshAsset.AnimationEvents.Count; clipIndex++)
            {
                var clipEvents = skinnedMeshAsset.AnimationEvents[clipIndex];
                var eventsNode = new JArray();
                for (var eventIndex = 0; eventIndex < clipEvents.Events.Count; eventIndex++)
                {
                    eventsNode.Add(AnimationEventAssetJsonWriter.Save(clipEvents.Events[eventIndex]));
                }

                animationEventsNode[clipEvents.ClipName] = eventsNode;
            }

            node[SkinnedMeshAssetJsonSerializer.AnimationEventsKey] = animationEventsNode;
        }
    }
}
