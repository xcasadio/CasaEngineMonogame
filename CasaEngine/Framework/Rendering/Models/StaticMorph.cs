using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>How much a morph target changes a vertex colour: display colour components, from -255 to 255 (ADR-0410).</summary>
public readonly record struct StaticMorphColorDelta(short R, short G, short B, short A);

/// <summary>
/// One shape of a static mesh (ADR-0410): what it adds to the position and to the colour of the vertices it touches when its
/// weight is 1. Shared by every instance of the mesh and never changed.
/// </summary>
public sealed class StaticMorphTarget
{
    /// <param name="name">The name of the target.</param>
    /// <param name="vertices">The indices of the touched vertices, in increasing order; null when the target gives every vertex.</param>
    /// <param name="positions">One delta per touched vertex, or null when the target moves nothing.</param>
    /// <param name="colors">One delta per touched vertex, or null when the target changes no colour.</param>
    public StaticMorphTarget(string name, int[] vertices, Vector3[] positions, StaticMorphColorDelta[] colors)
    {
        Name = name ?? string.Empty;
        Vertices = vertices;
        Positions = positions ?? Array.Empty<Vector3>();
        Colors = colors ?? Array.Empty<StaticMorphColorDelta>();
    }

    public string Name { get; }

    /// <summary>The indices of the touched vertices, in increasing order; null when the target gives every vertex of the mesh.</summary>
    public int[] Vertices { get; }

    /// <summary>One position delta per touched vertex; empty when the target moves nothing.</summary>
    public Vector3[] Positions { get; }

    /// <summary>One colour delta per touched vertex; empty when the target changes no colour.</summary>
    public StaticMorphColorDelta[] Colors { get; }

    /// <summary>
    /// A target from one delta per vertex (null: none), keeping only the vertices it touches when that is smaller, and no
    /// attribute that is zero everywhere.
    /// </summary>
    public static StaticMorphTarget FromDense(string name, int vertexCount, Vector3[] positions, StaticMorphColorDelta[] colors)
    {
        if (positions != null && Array.TrueForAll(positions, static delta => delta == Vector3.Zero))
        {
            positions = null;
        }

        if (colors != null && Array.TrueForAll(colors, static delta => delta == default))
        {
            colors = null;
        }

        var touched = new List<int>();
        for (int index = 0; index < vertexCount; index++)
        {
            if ((positions != null && positions[index] != Vector3.Zero) || (colors != null && colors[index] != default))
            {
                touched.Add(index);
            }
        }

        // An index costs about one number: below three quarters of the vertices the list of the touched ones is smaller.
        if (touched.Count * 4 >= vertexCount * 3 && vertexCount > 0)
        {
            return new StaticMorphTarget(name, null, positions, colors);
        }

        int[] vertices = touched.ToArray();
        return new StaticMorphTarget(
            name,
            vertices,
            positions == null ? null : Array.ConvertAll(vertices, index => positions[index]),
            colors == null ? null : Array.ConvertAll(vertices, index => colors[index]));
    }
}

/// <summary>
/// The weights of the targets of a mesh: only those that are not zero, so a key of a suite of a hundred shapes costs one pair
/// (ADR-0410).
/// </summary>
public readonly struct StaticMorphWeights
{
    private readonly int[] _targets;
    private readonly float[] _values;

    public StaticMorphWeights(int[] targets, float[] values)
    {
        _targets = targets;
        _values = values;
    }

    /// <summary>The indices of the targets whose weight is not zero, in increasing order.</summary>
    public int[] Targets => _targets ?? Array.Empty<int>();

    /// <summary>The weight of each target of <see cref="Targets"/>; not limited to 0..1.</summary>
    public float[] Values => _values ?? Array.Empty<float>();

    /// <summary>The weights that are not zero among the weight of every target.</summary>
    public static StaticMorphWeights FromDense(IReadOnlyList<float> weights)
    {
        int count = 0;
        for (int index = 0; index < weights.Count; index++)
        {
            count += weights[index] != 0f ? 1 : 0;
        }

        var targets = new int[count];
        var values = new float[count];
        for (int index = 0, write = 0; index < weights.Count; index++)
        {
            if (weights[index] != 0f)
            {
                targets[write] = index;
                values[write++] = weights[index];
            }
        }

        return new StaticMorphWeights(targets, values);
    }
}

/// <summary>The weights of a morph channel at a time, in seconds from the start of the clip (ADR-0410).</summary>
public readonly record struct StaticMorphKey(double Time, StaticMorphWeights Weights);

/// <summary>The weights over time of the nodes it names, which follow the same keys (ADR-0410).</summary>
public sealed class StaticMorphChannel
{
    public StaticMorphChannel(IReadOnlyList<string> nodes, AnimationInterpolationMode interpolation, StaticMorphKey[] keys)
    {
        Nodes = nodes;
        Interpolation = interpolation;
        Keys = keys;
    }

    /// <summary>The paths of the nodes the channel draws (<see cref="StaticModelNodePaths"/>).</summary>
    public IReadOnlyList<string> Nodes { get; }

    /// <summary>The law between two keys.</summary>
    public AnimationInterpolationMode Interpolation { get; }

    /// <summary>The keys, sorted by strictly increasing time.</summary>
    public StaticMorphKey[] Keys { get; }
}

/// <summary>A named animation of the morph weights of a static model (ADR-0410).</summary>
public sealed class StaticMorphClip
{
    public StaticMorphClip(string name, double durationSeconds, IReadOnlyList<StaticMorphChannel> channels)
    {
        Name = name ?? string.Empty;
        DurationSeconds = durationSeconds;
        Channels = channels;
    }

    public string Name { get; }

    public double DurationSeconds { get; }

    public IReadOnlyList<StaticMorphChannel> Channels { get; }
}
