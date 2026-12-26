using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>The weights to draw: from one set to another, as the weights of two neighbouring keys (ADR-0410).</summary>
internal readonly record struct StaticMorphShape(StaticMorphWeights From, StaticMorphWeights To, float Amount)
{
    /// <summary>The shape of one set of weights.</summary>
    public StaticMorphShape(StaticMorphWeights weights)
        : this(weights, weights, 0f)
    {
    }
}

/// <summary>
/// Blends the morph targets of a static mesh on the processor (ADR-0410): the base shape plus the deltas of each target multiplied by
/// its weight, without limiting the weights. Pure functions; they allocate nothing.
/// </summary>
internal static class StaticMorphBlender
{
    /// <summary>Writes the position of every vertex for <paramref name="shape"/>.</summary>
    public static void BlendPositions(
        ReadOnlySpan<VertexPositionNormalTexture> vertices, ReadOnlySpan<StaticMorphTarget> targets, in StaticMorphShape shape, Span<Vector3> positions)
    {
        for (int index = 0; index < vertices.Length; index++)
        {
            positions[index] = vertices[index].Position;
        }

        AddPositions(targets, shape.From, 1f - shape.Amount, positions);
        if (shape.Amount != 0f)
        {
            AddPositions(targets, shape.To, shape.Amount, positions);
        }
    }

    /// <summary>
    /// Writes the colour of every vertex for <paramref name="shape"/>: a blend of display colours, each component brought to 0..255.
    /// </summary>
    /// <param name="work">One element per vertex, where the sums are made: a component may go past its limits on the way.</param>
    public static void BlendColors(
        ReadOnlySpan<Color> baseColors, ReadOnlySpan<StaticMorphTarget> targets, in StaticMorphShape shape, Span<Vector4> work, Span<Color> colors)
    {
        for (int index = 0; index < baseColors.Length; index++)
        {
            Color color = baseColors[index];
            work[index] = new Vector4(color.R, color.G, color.B, color.A);
        }

        AddColors(targets, shape.From, 1f - shape.Amount, work);
        if (shape.Amount != 0f)
        {
            AddColors(targets, shape.To, shape.Amount, work);
        }

        for (int index = 0; index < baseColors.Length; index++)
        {
            Vector4 sum = work[index];
            colors[index] = new Color(ToByte(sum.X), ToByte(sum.Y), ToByte(sum.Z), ToByte(sum.W));
        }
    }

    private static void AddPositions(ReadOnlySpan<StaticMorphTarget> targets, in StaticMorphWeights weights, float scale, Span<Vector3> positions)
    {
        int[] indices = weights.Targets;
        float[] values = weights.Values;
        for (int entry = 0; entry < indices.Length; entry++)
        {
            StaticMorphTarget target = targets[indices[entry]];
            float weight = values[entry] * scale;
            Vector3[] deltas = target.Positions;
            int[] touched = target.Vertices;
            for (int index = 0; index < deltas.Length; index++)
            {
                positions[touched == null ? index : touched[index]] += deltas[index] * weight;
            }
        }
    }

    private static void AddColors(ReadOnlySpan<StaticMorphTarget> targets, in StaticMorphWeights weights, float scale, Span<Vector4> work)
    {
        int[] indices = weights.Targets;
        float[] values = weights.Values;
        for (int entry = 0; entry < indices.Length; entry++)
        {
            StaticMorphTarget target = targets[indices[entry]];
            float weight = values[entry] * scale;
            StaticMorphColorDelta[] deltas = target.Colors;
            int[] touched = target.Vertices;
            for (int index = 0; index < deltas.Length; index++)
            {
                StaticMorphColorDelta delta = deltas[index];
                work[touched == null ? index : touched[index]] += new Vector4(delta.R, delta.G, delta.B, delta.A) * weight;
            }
        }
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(MathF.Round(value), 0f, 255f);
}
