using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.Text;

namespace CasaEngine.EditorServices.StaticModels;

public static class StaticMorphJsonWriter
{
    /// <summary>Adds <c>morph</c> to the node of a mesh that has targets.</summary>
    public static void SaveMesh(StaticModelMesh mesh, JObject node)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(node);
        if (mesh.MorphTargets.Count == 0)
        {
            return;
        }

        var targets = new JArray();
        foreach (StaticMorphTarget target in mesh.MorphTargets)
        {
            var targetNode = new JObject { ["name"] = target.Name };
            if (target.Vertices != null)
            {
                targetNode["vertices"] = string.Join(' ', target.Vertices);
            }

            if (target.Positions.Length > 0)
            {
                targetNode["positions"] = WritePositions(target.Positions);
            }

            if (target.Colors.Length > 0)
            {
                targetNode["colors"] = string.Join(' ', target.Colors.Select(static delta => FormattableString.Invariant($"{delta.R} {delta.G} {delta.B} {delta.A}")));
            }

            targets.Add(targetNode);
        }

        node["morph"] = new JObject { ["targets"] = targets };
    }

    /// <summary>Adds <c>morph_weights</c> to a node whose targets have weights at rest.</summary>
    public static void SaveNode(StaticModelNode modelNode, JObject node)
    {
        ArgumentNullException.ThrowIfNull(modelNode);
        ArgumentNullException.ThrowIfNull(node);
        if (modelNode.MorphWeights.Targets.Length > 0)
        {
            node["morph_weights"] = SaveWeights(modelNode.MorphWeights);
        }
    }

    /// <summary>Adds <c>morph_clips</c> to a model that has some.</summary>
    public static void SaveClips(StaticModel model, JObject node)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(node);
        if (model.MorphClips.Count == 0)
        {
            return;
        }

        var clips = new JArray();
        foreach (StaticMorphClip clip in model.MorphClips)
        {
            var channels = new JArray();
            foreach (StaticMorphChannel channel in clip.Channels)
            {
                var channelNode = new JObject { ["nodes"] = new JArray(channel.Nodes) };
                if (channel.Interpolation == AnimationInterpolationMode.Step)
                {
                    channelNode["interpolation"] = "step";
                }

                channelNode["keys"] = new JArray(channel.Keys.Select(static key => new JObject { ["t"] = key.Time, ["w"] = SaveWeights(key.Weights) }));
                channels.Add(channelNode);
            }

            clips.Add(new JObject { ["name"] = clip.Name, ["duration_seconds"] = clip.DurationSeconds, ["channels"] = channels });
        }

        node["morph_clips"] = clips;
    }

    private static JObject SaveWeights(StaticMorphWeights weights)
    {
        var node = new JObject();
        for (int index = 0; index < weights.Targets.Length; index++)
        {
            node[weights.Targets[index].ToString(CultureInfo.InvariantCulture)] = weights.Values[index];
        }

        return node;
    }

    private static string WritePositions(Vector3[] positions)
    {
        var text = new StringBuilder(positions.Length * 24);
        foreach (Vector3 delta in positions)
        {
            if (text.Length > 0)
            {
                text.Append(' ');
            }

            // The shortest text that reads back as the same float.
            text.Append(CultureInfo.InvariantCulture, $"{delta.X} {delta.Y} {delta.Z}");
        }

        return text.ToString();
    }
}
