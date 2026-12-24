using System.Globalization;
using System.Text;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The morph data of a <c>.staticModel</c> (ADR-0410): <c>morph.targets</c> of a mesh, <c>morph_weights</c> of a node and
/// <c>morph_clips</c> of the model. All optional: a model without a target writes none of them. The deltas are lines of numbers
/// separated by spaces, one string an array, which a person can read and a file comparison can follow.
/// </summary>
/// <remarks>
/// Data that is wrong refuses the model with a <see cref="FormatException"/> that names the place: a shape drawn from half of its
/// deltas would be a different shape.
/// </remarks>
public static class StaticMorphJsonSerializer
{
    // ---- Writing --------------------------------------------------------------------------------------------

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

    // ---- Reading --------------------------------------------------------------------------------------------

    /// <summary>The targets of a mesh of <paramref name="vertexCount"/> vertices; empty when its node has no <c>morph</c>.</summary>
    /// <exception cref="FormatException">The data is wrong.</exception>
    public static StaticMorphTarget[] LoadMesh(JObject node, int vertexCount, string meshName)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node["morph"] is not { } token)
        {
            return Array.Empty<StaticMorphTarget>();
        }

        string path = $"mesh '{meshName}', morph.targets";
        if (token is not JObject morph || morph["targets"] is not JArray targetArray)
        {
            throw new FormatException($"{path}: must be an array of targets.");
        }

        var targets = new StaticMorphTarget[targetArray.Count];
        for (int index = 0; index < targets.Length; index++)
        {
            if (targetArray[index] is not JObject targetNode)
            {
                throw new FormatException($"{path}[{index}]: must be an object.");
            }

            targets[index] = LoadTarget(targetNode, vertexCount, $"{path}[{index}]");
        }

        return targets;
    }

    private static StaticMorphTarget LoadTarget(JObject node, int vertexCount, string path)
    {
        string name = ReadText(node, "name", path) ?? string.Empty;
        path = $"{path} '{name}'";
        int[] vertices = null;
        int count = vertexCount;
        if (ReadText(node, "vertices", path) is { } vertexText)
        {
            vertices = ReadIntegers(vertexText, $"{path}.vertices");
            count = vertices.Length;
            for (int index = 0; index < vertices.Length; index++)
            {
                if (vertices[index] < 0 || vertices[index] >= vertexCount)
                {
                    throw new FormatException($"{path}.vertices: {vertices[index]} is not a vertex of the mesh, which has {vertexCount}.");
                }

                if (index > 0 && vertices[index] <= vertices[index - 1])
                {
                    throw new FormatException($"{path}.vertices: the indices must increase, but {vertices[index]} follows {vertices[index - 1]}.");
                }
            }
        }

        Vector3[] positions = null;
        if (ReadText(node, "positions", path) is { } positionText)
        {
            float[] numbers = ReadNumbers(positionText, count * 3, count, $"{path}.positions");
            positions = new Vector3[count];
            for (int index = 0; index < count; index++)
            {
                positions[index] = new Vector3(numbers[index * 3], numbers[index * 3 + 1], numbers[index * 3 + 2]);
            }
        }

        StaticMorphColorDelta[] colors = null;
        if (ReadText(node, "colors", path) is { } colorText)
        {
            int[] numbers = ReadIntegers(colorText, $"{path}.colors");
            RequireCount(numbers.Length, count * 4, count, $"{path}.colors");
            colors = new StaticMorphColorDelta[count];
            for (int index = 0; index < numbers.Length; index++)
            {
                if (numbers[index] is < -255 or > 255)
                {
                    throw new FormatException($"{path}.colors: {numbers[index]} is outside -255 to 255.");
                }
            }

            for (int index = 0; index < count; index++)
            {
                colors[index] = new StaticMorphColorDelta(
                    (short)numbers[index * 4], (short)numbers[index * 4 + 1], (short)numbers[index * 4 + 2], (short)numbers[index * 4 + 3]);
            }
        }

        return new StaticMorphTarget(name, vertices, positions, colors);
    }

    /// <summary>The weights at rest of a node; none when it has no <c>morph_weights</c>.</summary>
    /// <exception cref="FormatException">The data is wrong.</exception>
    public static StaticMorphWeights LoadNode(JObject node, string nodeName)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node["morph_weights"] is { } token ? LoadWeights(token, $"node '{nodeName}', morph_weights") : default;
    }

    /// <summary>
    /// The clips of a model whose meshes and nodes are read: every node they name must exist and draw a mesh that has the targets
    /// they weight, the weights at rest included.
    /// </summary>
    /// <exception cref="FormatException">The data is wrong.</exception>
    public static List<StaticMorphClip> LoadClips(JObject node, StaticModel model)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(model);
        var clips = new List<StaticMorphClip>();
        bool hasTargets = model.Meshes.Exists(static mesh => mesh.MorphTargets.Count > 0);
        if (node["morph_clips"] is null && !hasTargets)
        {
            return clips;
        }

        var nodes = new Dictionary<string, StaticModelNode>(StringComparer.Ordinal);
        foreach ((string nodePath, StaticModelNode modelNode) in StaticModelNodePaths.Build(model.RootNode))
        {
            nodes.Add(nodePath, modelNode);
            RequireTargets(model, modelNode, modelNode.MorphWeights, $"node '{nodePath}', morph_weights");
        }

        if (node["morph_clips"] is not { } token)
        {
            return clips;
        }

        if (token is not JArray clipArray)
        {
            throw new FormatException("morph_clips: must be an array of clips.");
        }

        for (int index = 0; index < clipArray.Count; index++)
        {
            string path = $"morph_clips[{index}]";
            if (clipArray[index] is not JObject clipNode)
            {
                throw new FormatException($"{path}: must be an object.");
            }

            string name = ReadText(clipNode, "name", path);
            if (string.IsNullOrWhiteSpace(name) || clips.Exists(clip => clip.Name == name))
            {
                throw new FormatException($"{path}.name: '{name}' must be a name no other clip of the model has.");
            }

            clips.Add(LoadClip(clipNode, name, model, nodes, $"{path} '{name}'"));
        }

        return clips;
    }

    private static StaticMorphClip LoadClip(JObject node, string name, StaticModel model, Dictionary<string, StaticModelNode> nodes, string path)
    {
        double duration = ReadNumber(node["duration_seconds"], $"{path}.duration_seconds");
        if (duration < 0d)
        {
            throw new FormatException($"{path}.duration_seconds: {duration} must be 0 or more.");
        }

        if (node["channels"] is not JArray channelArray)
        {
            throw new FormatException($"{path}.channels: must be an array of channels.");
        }

        var channels = new List<StaticMorphChannel>(channelArray.Count);
        var driven = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < channelArray.Count; index++)
        {
            string channelPath = $"{path}.channels[{index}]";
            if (channelArray[index] is not JObject channelNode)
            {
                throw new FormatException($"{channelPath}: must be an object.");
            }

            if (channelNode["nodes"] is not JArray { Count: > 0 } nodeArray)
            {
                throw new FormatException($"{channelPath}.nodes: must name at least one node.");
            }

            var names = new List<string>(nodeArray.Count);
            foreach (JToken nodeName in nodeArray)
            {
                string text = nodeName.Type == JTokenType.String ? nodeName.GetString() : null;
                if (text == null || !nodes.ContainsKey(text))
                {
                    throw new FormatException($"{channelPath}.nodes: the model has no node '{nodeName}'.");
                }

                if (!driven.Add(text))
                {
                    throw new FormatException($"{channelPath}.nodes: another channel of the clip already moves the node '{text}'.");
                }

                names.Add(text);
            }

            AnimationInterpolationMode interpolation = ReadText(channelNode, "interpolation", channelPath) switch
            {
                null or "linear" => AnimationInterpolationMode.Linear,
                "step" => AnimationInterpolationMode.Step,
                var other => throw new FormatException($"{channelPath}.interpolation: must be one of linear, step, but is '{other}'."),
            };
            StaticMorphKey[] keys = LoadKeys(channelNode, duration, channelPath);
            for (int key = 0; key < keys.Length; key++)
            {
                foreach (string nodeName in names)
                {
                    RequireTargets(model, nodes[nodeName], keys[key].Weights, $"{channelPath}.keys[{key}].w, node '{nodeName}'");
                }
            }

            channels.Add(new StaticMorphChannel(names, interpolation, keys));
        }

        return new StaticMorphClip(name, duration, channels);
    }

    private static StaticMorphKey[] LoadKeys(JObject channelNode, double duration, string channelPath)
    {
        if (channelNode["keys"] is not JArray { Count: > 0 } keyArray)
        {
            throw new FormatException($"{channelPath}.keys: must hold at least one key.");
        }

        var keys = new StaticMorphKey[keyArray.Count];
        for (int index = 0; index < keys.Length; index++)
        {
            string path = $"{channelPath}.keys[{index}]";
            if (keyArray[index] is not JObject keyNode)
            {
                throw new FormatException($"{path}: must be an object.");
            }

            double time = ReadNumber(keyNode["t"], $"{path}.t");
            if (time < 0d || time > duration || (index > 0 && time <= keys[index - 1].Time))
            {
                throw new FormatException($"{path}.t: {time} must be after the key before it and within the duration of the clip (0 to {duration}).");
            }

            keys[index] = new StaticMorphKey(time, LoadWeights(keyNode["w"], $"{path}.w"));
        }

        return keys;
    }

    private static StaticMorphWeights LoadWeights(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new FormatException($"{path}: must be an object of target indices and weights.");
        }

        var pairs = new SortedDictionary<int, float>();
        foreach (JProperty property in node.Properties())
        {
            if (!int.TryParse(property.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int target))
            {
                throw new FormatException($"{path}: '{property.Name}' is not the index of a target.");
            }

            float weight = (float)ReadNumber(property.Value, $"{path}.{property.Name}");
            if (!float.IsFinite(weight) || !pairs.TryAdd(target, weight))
            {
                throw new FormatException($"{path}.{property.Name}: must be one finite number for each target.");
            }
        }

        return new StaticMorphWeights(pairs.Keys.ToArray(), pairs.Values.ToArray());
    }

    private static void RequireTargets(StaticModel model, StaticModelNode node, StaticMorphWeights weights, string path)
    {
        if (weights.Targets.Length == 0)
        {
            return;
        }

        int count = node.MeshIndex >= 0 && node.MeshIndex < model.Meshes.Count ? model.Meshes[node.MeshIndex].MorphTargets.Count : 0;
        if (weights.Targets[^1] >= count)
        {
            throw new FormatException($"{path}: the target {weights.Targets[^1]} does not exist, the mesh of the node has {count}.");
        }
    }

    private static string ReadText(JObject node, string key, string path)
    {
        return node[key] switch
        {
            null => null,
            { Type: JTokenType.String } token => token.GetString(),
            _ => throw new FormatException($"{path}.{key}: must be a string."),
        };
    }

    private static double ReadNumber(JToken token, string path)
    {
        if (token is not { Type: JTokenType.Integer or JTokenType.Float } || !double.IsFinite(token.Value<double>()))
        {
            throw new FormatException($"{path}: must be a finite number.");
        }

        return token.Value<double>();
    }

    private static float[] ReadNumbers(string text, int expected, int vertexCount, string path)
    {
        var numbers = new float[expected];
        int count = 0;
        ReadOnlySpan<char> rest = text;
        while (TryReadWord(ref rest, out ReadOnlySpan<char> word))
        {
            if (!float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number))
            {
                throw new FormatException($"{path}: '{word}' is not a finite number.");
            }

            if (count < expected)
            {
                numbers[count] = number;
            }

            count++;
        }

        RequireCount(count, expected, vertexCount, path);
        return numbers;
    }

    private static int[] ReadIntegers(string text, string path)
    {
        var numbers = new List<int>();
        ReadOnlySpan<char> rest = text;
        while (TryReadWord(ref rest, out ReadOnlySpan<char> word))
        {
            if (!int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
            {
                throw new FormatException($"{path}: '{word}' is not an integer.");
            }

            numbers.Add(number);
        }

        return numbers.ToArray();
    }

    private static void RequireCount(int count, int expected, int vertexCount, string path)
    {
        if (count != expected)
        {
            throw new FormatException($"{path}: holds {count} numbers, but {expected} are needed for {vertexCount} vertices.");
        }
    }

    private static bool TryReadWord(ref ReadOnlySpan<char> rest, out ReadOnlySpan<char> word)
    {
        rest = rest.TrimStart();
        if (rest.IsEmpty)
        {
            word = default;
            return false;
        }

        int end = 0;
        while (end < rest.Length && !char.IsWhiteSpace(rest[end]))
        {
            end++;
        }

        word = rest[..end];
        rest = rest[end..];
        return true;
    }
}
