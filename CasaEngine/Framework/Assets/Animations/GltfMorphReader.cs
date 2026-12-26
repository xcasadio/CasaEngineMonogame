using System.Text.Json.Nodes;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using SharpGLTF.Schema2;
using AnimationInterpolationMode = CasaEngine.Framework.Animations.AnimationInterpolationMode;
using NumericsVector3 = System.Numerics.Vector3;
using NumericsVector4 = System.Numerics.Vector4;

namespace CasaEngine.Framework.Assets.Animations;

/// <summary>
/// Reads the morph targets and the weight animations of a glTF file that has no skeleton and moves no node (ADR-0410):
/// <c>POSITION</c> and <c>COLOR_0</c> deltas, any number of targets, the weights of each key.
/// </summary>
internal sealed class GltfMorphReader
{
    private readonly string _filePath;
    private readonly Dictionary<(int Mesh, int Primitive), StaticMorphTarget[]> _targets = new();
    private readonly SortedSet<string> _ignoredAttributes = new(StringComparer.Ordinal);

    public GltfMorphReader(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>True when a primitive of the file has a morph target.</summary>
    public static bool HasTargets(ModelRoot root)
        => root.LogicalMeshes.Any(mesh => mesh.Primitives.Any(primitive => primitive.MorphTargetsCount > 0));

    /// <summary>True when every channel of the animation moves the weights of morph targets.</summary>
    public static bool IsWeightsOnly(Animation animation)
        => animation.Channels.Count > 0 && animation.Channels.All(channel => channel.TargetNodePath == PropertyPath.weights);

    /// <summary>The targets of a primitive, read once for all the nodes that place it; empty when it has none.</summary>
    public StaticMorphTarget[] ReadTargets(MeshPrimitive primitive)
    {
        var key = (primitive.LogicalParent.LogicalIndex, primitive.LogicalIndex);
        if (_targets.TryGetValue(key, out StaticMorphTarget[] targets))
        {
            return targets;
        }

        int vertexCount = primitive.GetVertexAccessor("POSITION")?.Count ?? 0;
        IList<NumericsVector4> baseColors = primitive.GetVertexAccessor("COLOR_0")?.AsVector4Array();
        IReadOnlyList<string> names = ReadTargetNames(primitive.LogicalParent);
        targets = new StaticMorphTarget[primitive.MorphTargetsCount];
        for (int index = 0; index < targets.Length; index++)
        {
            Vector3[] positions = null;
            StaticMorphColorDelta[] colors = null;
            foreach ((string attribute, Accessor accessor) in primitive.GetMorphTargetAccessors(index))
            {
                switch (attribute)
                {
                    case "POSITION" when accessor.Count == vertexCount:
                        positions = ReadPositions(accessor);
                        break;
                    case "COLOR_0" when accessor.Count == vertexCount && baseColors != null && baseColors.Count == vertexCount:
                        colors = ReadColors(accessor, baseColors);
                        break;
                    case "NORMAL" or "TANGENT":
                        // An effect is not lit: nothing would read them.
                        break;
                    default:
                        _ignoredAttributes.Add(attribute);
                        break;
                }
            }

            string name = index < names.Count && !string.IsNullOrWhiteSpace(names[index])
                ? names[index]
                : "target" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            targets[index] = StaticMorphTarget.FromDense(name, vertexCount, positions, colors);
        }

        _targets.Add(key, targets);
        return targets;
    }

    /// <summary>
    /// The weight clips of the file: one channel for each animated node of the scene, with the time and the weights of its keys.
    /// Null, after an error, when the duration of an animation is refused.
    /// </summary>
    public List<RiggedMorphWeightClip> ReadClips(ModelRoot root, IReadOnlyDictionary<Node, RiggedModel.RiggedModelNode> nodeMap)
    {
        bool cubicWarningLogged = false;
        var clips = new List<RiggedMorphWeightClip>();
        foreach (Animation animation in root.LogicalAnimations)
        {
            if (!GltfRiggedModelReader.TryReadAnimationDuration(animation, _filePath, out double duration))
            {
                return null;
            }

            var channels = new List<RiggedMorphWeightChannel>();
            foreach (AnimationChannel channel in animation.Channels)
            {
                if (channel.TargetNode == null || !nodeMap.TryGetValue(channel.TargetNode, out RiggedModel.RiggedModelNode node))
                {
                    continue;
                }

                var keys = new List<(float Time, float[] Value)>();
                AnimationInterpolationMode interpolation = GltfRiggedModelReader.ReadChannelKeys(
                    channel.GetMorphSampler(), animation.Name, node.Name, "weights", ref cubicWarningLogged, keys);
                if (keys.Count > 0)
                {
                    channels.Add(new RiggedMorphWeightChannel(
                        node, interpolation, keys.Select(key => new StaticMorphKey(key.Time, StaticMorphWeights.FromDense(key.Value))).ToArray()));
                }
            }

            clips.Add(new RiggedMorphWeightClip(animation.Name ?? string.Empty, duration, channels));
        }

        return clips;
    }

    /// <summary>One warning for the file when its targets change attributes the engine does not play.</summary>
    public void ReportIgnoredAttributes()
    {
        if (_ignoredAttributes.Count > 0)
        {
            Logs.WriteWarning($"glTF model \"{_filePath}\": its morph targets change {string.Join(", ", _ignoredAttributes)}, which is not played: only POSITION and COLOR_0 are, on a primitive that has them.");
        }
    }

    private static Vector3[] ReadPositions(Accessor accessor)
    {
        IList<NumericsVector3> source = accessor.AsVector3Array();
        var positions = new Vector3[source.Count];
        for (int index = 0; index < positions.Length; index++)
        {
            NumericsVector3 delta = source[index];
            positions[index] = new Vector3(delta.X, delta.Y, delta.Z);
        }

        return positions;
    }

    // COLOR_0 is linear in glTF and the vertex colours of the engine are 8-bit display colours: the delta is the difference between
    // the two converted colours, so a weight of 1 gives exactly the colour of the target.
    private static StaticMorphColorDelta[] ReadColors(Accessor accessor, IList<NumericsVector4> baseColors)
    {
        bool hasAlpha = accessor.Dimensions == DimensionType.VEC4;
        IList<NumericsVector4> four = hasAlpha ? accessor.AsVector4Array() : null;
        IList<NumericsVector3> three = hasAlpha ? null : accessor.AsVector3Array();
        var colors = new StaticMorphColorDelta[baseColors.Count];
        for (int index = 0; index < colors.Length; index++)
        {
            NumericsVector4 from = baseColors[index];
            NumericsVector4 to = from + (hasAlpha ? four![index] : new NumericsVector4(three![index], 0f));
            Color before = ToDisplayColor(from);
            Color after = ToDisplayColor(to);
            colors[index] = new StaticMorphColorDelta(
                (short)(after.R - before.R), (short)(after.G - before.G), (short)(after.B - before.B), (short)(after.A - before.A));
        }

        return colors;
    }

    private static Color ToDisplayColor(NumericsVector4 linear)
        => VertexColorBytes.Round(ColorSpace.Encode(new Vector4(linear.X, linear.Y, linear.Z, linear.W)));

    private static IReadOnlyList<string> ReadTargetNames(Mesh mesh)
    {
        if (mesh.Extras is not JsonObject extras || extras["targetNames"] is not JsonArray names)
        {
            return Array.Empty<string>();
        }

        return names.Select(static name => name is JsonValue value && value.TryGetValue(out string text) ? text : null).ToList();
    }
}
