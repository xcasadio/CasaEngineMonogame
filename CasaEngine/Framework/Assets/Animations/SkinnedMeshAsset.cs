using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

public sealed class SkinnedMeshAsset : ObjectBase
{
    public Guid SkeletonAssetId { get; set; } = Guid.Empty;

    public Guid GeometryAssetId { get; set; } = Guid.Empty;

    public Guid DefaultAnimationClipAssetId { get; set; } = Guid.Empty;

    public List<Guid> AnimationClipAssetIds { get; } = new();

    /// <summary>
    /// Key <c>animation_events</c> (ADR-0363): events added to the clips of the model, by clip name, in the order of the
    /// file. Not written when empty.
    /// </summary>
    public List<SkinnedMeshClipEventsAsset> AnimationEvents { get; } = new();

    public override void Load(JObject element)
    {
        base.Load(element);
        SkinnedMeshAssetJsonSerializer.Load(this, element);
    }
}

/// <summary>The events a <c>.model</c> adds to one of its clips (ADR-0363).</summary>
public sealed class SkinnedMeshClipEventsAsset
{
    public SkinnedMeshClipEventsAsset(string clipName)
    {
        ClipName = clipName ?? string.Empty;
    }

    public string ClipName { get; }

    public List<AnimationEventAsset> Events { get; } = new();
}

public static class SkinnedMeshAssetJsonSerializer
{
    private const string AnimationEventsKey = "animation_events";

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
                    eventsNode.Add(AnimationEventAssetJsonSerializer.Save(clipEvents.Events[eventIndex]));
                }

                animationEventsNode[clipEvents.ClipName] = eventsNode;
            }

            node[AnimationEventsKey] = animationEventsNode;
        }
    }

    public static void Load(SkinnedMeshAsset skinnedMeshAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(skinnedMeshAsset);
        ArgumentNullException.ThrowIfNull(node);

        skinnedMeshAsset.SkeletonAssetId = node["skeleton_asset_id"]?.GetGuid() ?? Guid.Empty;
        skinnedMeshAsset.GeometryAssetId = node["geometry_asset_id"]?.GetGuid()
            ?? node["rigged_model_asset_id"]?.GetGuid()
            ?? Guid.Empty;
        skinnedMeshAsset.DefaultAnimationClipAssetId = node["default_animation_clip_asset_id"]?.GetGuid() ?? Guid.Empty;

        skinnedMeshAsset.AnimationClipAssetIds.Clear();
        if (node["animation_clip_asset_ids"] is JArray animationClipIdsNode)
        {
            for (var index = 0; index < animationClipIdsNode.Count; index++)
            {
                if (animationClipIdsNode[index] is { } animationClipIdToken)
                {
                    skinnedMeshAsset.AnimationClipAssetIds.Add(animationClipIdToken.GetGuid());
                }
            }
        }

        LoadAnimationEvents(skinnedMeshAsset, node[AnimationEventsKey]);
    }

    private static void LoadAnimationEvents(SkinnedMeshAsset skinnedMeshAsset, JToken token)
    {
        skinnedMeshAsset.AnimationEvents.Clear();
        if (token == null || token.Type == JTokenType.Null)
        {
            return;
        }

        if (token is not JObject animationEventsNode)
        {
            throw new FormatException($"Model '{skinnedMeshAsset.Name}': key '{AnimationEventsKey}' must be an object whose keys are clip names.");
        }

        foreach (var property in animationEventsNode.Properties())
        {
            if (property.Value is not JArray eventsNode)
            {
                throw new FormatException($"Model '{skinnedMeshAsset.Name}', clip '{property.Name}': the events of key '{AnimationEventsKey}' must be an array.");
            }

            var clipEvents = new SkinnedMeshClipEventsAsset(property.Name);
            for (var eventIndex = 0; eventIndex < eventsNode.Count; eventIndex++)
            {
                if (eventsNode[eventIndex] is not JObject eventNode)
                {
                    throw new FormatException($"Model '{skinnedMeshAsset.Name}', clip '{property.Name}': event {eventIndex} of key '{AnimationEventsKey}' must be an object.");
                }

                try
                {
                    clipEvents.Events.Add(AnimationEventAssetJsonSerializer.Load(eventNode));
                }
                catch (FormatException exception)
                {
                    throw new FormatException($"Model '{skinnedMeshAsset.Name}', clip '{property.Name}': {exception.Message}", exception);
                }
            }

            skinnedMeshAsset.AnimationEvents.Add(clipEvents);
        }
    }
}