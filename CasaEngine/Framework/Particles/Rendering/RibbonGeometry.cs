using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>One point of a ribbon to draw (ADR-0409), the head first.</summary>
internal struct RibbonPoint
{
    public Vector3 Position;

    /// <summary>The width of the ribbon at this point, in world units.</summary>
    public float Width;

    /// <summary>The place of the point from the head (0) to the end of its life (1): the texture coordinate along the ribbon.</summary>
    public float Age;

    public Color Color;

    /// <summary>How far the point is moved along its side before it is drawn, in world units.</summary>
    public float Offset;

    /// <summary>The direction of the width, of length 1, written by <see cref="RibbonGeometry.Orient"/>.</summary>
    public Vector3 Side;
}

/// <summary>
/// The shape of a ribbon (ADR-0409), without state: from the points of the line and the camera of the view to the corners of its
/// quads. Two neighbouring quads share the corners of the point between them.
/// </summary>
internal static class RibbonGeometry
{
    /// <summary>Below this sine of the angle between the line and the sight, a point has no side of its own.</summary>
    private const float MinimumSine = 1e-4f;

    /// <summary>
    /// Gives each point its side, then moves it by its offset. With <paramref name="widthAxis"/> (of length 1), the side is that
    /// axis; without it, the side is across the line and the sight, so that the ribbon faces the camera. The line at a point is
    /// the one of its two segments. A point without side (seen end on, or on its neighbours) takes the one of its neighbour, and
    /// a ribbon without any takes the right of the view.
    /// </summary>
    public static void Orient(Span<RibbonPoint> points, in ParticleView view, Vector3? widthAxis)
    {
        int firstKnown = -1;
        for (int index = 0; index < points.Length; index++)
        {
            ref RibbonPoint point = ref points[index];
            if (widthAxis is { } axis)
            {
                point.Side = axis;
                firstKnown = 0;
                continue;
            }

            Vector3 line = Vector3.Zero;
            if (index > 0)
            {
                line += Direction(points[index - 1].Position - point.Position);
            }
            if (index + 1 < points.Length)
            {
                line += Direction(point.Position - points[index + 1].Position);
            }

            Vector3 side = Vector3.Cross(Direction(line), view.GetSight(point.Position));
            float sine = side.Length();
            if (sine > MinimumSine)
            {
                point.Side = side / sine;
                firstKnown = firstKnown < 0 ? index : firstKnown;
            }
            else
            {
                point.Side = firstKnown < 0 ? Vector3.Zero : points[index - 1].Side;
            }
        }

        Vector3 first = firstKnown < 0 ? Vector3.Transform(Vector3.UnitX, view.CameraRotation) : Vector3.Zero;
        for (int index = 0; index < points.Length; index++)
        {
            ref RibbonPoint point = ref points[index];
            if (firstKnown < 0)
            {
                point.Side = first;
            }
            else if (index < firstKnown)
            {
                point.Side = points[firstKnown].Side;
            }
        }

        // After every side is known: the offset of a point does not turn its neighbours.
        for (int index = 0; index < points.Length; index++)
        {
            points[index].Position += points[index].Side * points[index].Offset;
        }
    }

    /// <summary>
    /// Writes the quads between the points, four vertices each: corners 0 and 3 at the newer point, 1 and 2 at the older one. The
    /// texture runs once over the life of the ribbon, or once per segment.
    /// </summary>
    /// <param name="lastSegmentPart">The part of its texture the last segment shows when it repeats: less than 1 when the tail is cut inside it.</param>
    public static void WriteQuads(ReadOnlySpan<RibbonPoint> points, bool repeatPerSegment, float lastSegmentPart, Span<VertexPositionColorTexture> vertices)
    {
        for (int segment = 0; segment + 1 < points.Length; segment++)
        {
            ref readonly RibbonPoint newer = ref points[segment];
            ref readonly RibbonPoint older = ref points[segment + 1];
            float newerU = repeatPerSegment ? 0f : newer.Age;
            float olderU = !repeatPerSegment ? older.Age : segment + 2 == points.Length ? lastSegmentPart : 1f;
            Vector3 newerHalf = newer.Side * (newer.Width * 0.5f);
            Vector3 olderHalf = older.Side * (older.Width * 0.5f);
            Span<VertexPositionColorTexture> quad = vertices.Slice(segment * 4, 4);
            quad[0] = new VertexPositionColorTexture(newer.Position - newerHalf, newer.Color, new Vector2(newerU, 0f));
            quad[1] = new VertexPositionColorTexture(older.Position - olderHalf, older.Color, new Vector2(olderU, 0f));
            quad[2] = new VertexPositionColorTexture(older.Position + olderHalf, older.Color, new Vector2(olderU, 1f));
            quad[3] = new VertexPositionColorTexture(newer.Position + newerHalf, newer.Color, new Vector2(newerU, 1f));
        }
    }

    /// <summary>
    /// The number of the draw of the jitter at a time: it changes every <paramref name="interval"/> seconds, or never with 0. A
    /// time that a step reaches within <see cref="EffectTrack.StepSnapSeconds"/> counts as reached.
    /// </summary>
    public static long GetJitterDraw(double time, double interval)
        => interval > 0.0 ? (long)Math.Floor((time + EffectTrack.StepSnapSeconds) / interval) : 0L;

    /// <summary>
    /// The jitter of a point, from -1 to 1: a pure function of a seed, the number of the point since the birth of its ribbon and
    /// the number of the draw, so nothing is kept and a replay gives the same line.
    /// </summary>
    public static float GetJitter(uint seed, long point, long draw)
    {
        ulong value = Mix(Mix(Mix(seed) ^ (ulong)point) ^ (ulong)draw);
        return (float)((value >> 40) * (2.0 / ((1 << 24) - 1)) - 1.0);
    }

    // The finalizer of SplitMix64.
    private static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    private static Vector3 Direction(Vector3 value)
    {
        float length = value.Length();
        return length > 1e-6f ? value / length : Vector3.Zero;
    }
}
