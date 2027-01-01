using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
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

    /// <summary>On a curve (ADR-0418), the place of the point between two samples of the ribbon: above 0, and 1 on the older one.</summary>
    public float Part;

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
    /// <see cref="Orient"/> for the samples of a ribbon that is both jittered and smoothed (ADR-0418), before its curve is made,
    /// which goes through the samples where the jitter puts them. A curve over a stretch that only the jitter made would show a
    /// piece of ribbon of full width, however short the way, which the straight form shows flat. So samples of one place (what is
    /// followed rested there) stay together, where the jitter puts the oldest of them; and a head closer to the second sample than
    /// <paramref name="jitter"/> follows the move of that sample, the more the closer it is. A head on it is left out.
    /// </summary>
    /// <param name="samples">Two at least, the head first, which has no offset of its own.</param>
    /// <returns>The samples the curve goes through.</returns>
    public static Span<RibbonPoint> OrientJittered(Span<RibbonPoint> samples, in ParticleView view, Vector3? widthAxis, float jitter)
    {
        Vector3 second = samples[1].Position;
        float distance = Vector3.Distance(samples[0].Position, second);
        Orient(samples, in view, widthAxis);

        // From the tail, each sample that was where the older one was goes where that one went.
        Vector3 olderPlace = samples[^1].Position - samples[^1].Side * samples[^1].Offset;
        for (int index = samples.Length - 2; index > 0; index--)
        {
            Vector3 place = samples[index].Position - samples[index].Side * samples[index].Offset;
            if (Vector3.DistanceSquared(place, olderPlace) < 1e-10f)
            {
                samples[index].Position = samples[index + 1].Position;
            }

            olderPlace = place;
        }

        if (distance < 1e-6f)
        {
            samples = samples[1..];
            // The curve starts here, already moved: it must not be moved again.
            samples[0].Offset = 0f;
        }
        else if (distance < jitter)
        {
            samples[0].Position += (samples[1].Position - second) * (1f - distance / jitter);
        }

        return samples;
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
            WriteQuad(in newer, in older, newerU, olderU, vertices.Slice(segment * 4, 4));
        }
    }

    /// <summary>
    /// Writes the quads between the points of a curve made by <see cref="Smooth"/>. A texture that repeats does so between two
    /// samples of the ribbon, not on each piece, so smoothing does not change its scale.
    /// </summary>
    public static void WriteCurveQuads(ReadOnlySpan<RibbonPoint> curve, bool repeatPerSegment, Span<VertexPositionColorTexture> vertices)
    {
        for (int piece = 0; piece + 1 < curve.Length; piece++)
        {
            ref readonly RibbonPoint newer = ref curve[piece];
            ref readonly RibbonPoint older = ref curve[piece + 1];
            float newerU = !repeatPerSegment ? newer.Age : newer.Part < 1f ? newer.Part : 0f;
            WriteQuad(in newer, in older, newerU, repeatPerSegment ? older.Part : older.Age, vertices.Slice(piece * 4, 4));
        }
    }

    /// <summary>
    /// The points of a centripetal Catmull-Rom curve through the samples of a ribbon (ADR-0418), the head first: it passes through
    /// each of them and makes no loop between two. At an end, the missing neighbour is the mirror of the other sample. The first
    /// sample of age 1 or more ends the ribbon: the curve is cut where the age reaches 1, and the sample after it, if any, only
    /// gives its direction. The age is linear between two samples, and the width and the colour are so up to the cut.
    /// </summary>
    /// <remarks>A tangent is shorter than twice its segment, so the curve stays within half the length of a segment around it.</remarks>
    /// <param name="guide">The samples of the other edge of a ribbon of two edges: a segment takes the number of pieces of the longer
    /// of its two chords, so that both edges are cut alike. Empty for a ribbon of one line.</param>
    /// <param name="drawnSegments">0 or more: that many segments are drawn whole, whatever the ages, and the samples after them only
    /// give the direction. Below 0, the ribbon ends where the age reaches 1.</param>
    /// <returns>The number of points written in <paramref name="curve"/>.</returns>
    public static int Smooth(ReadOnlySpan<RibbonPoint> samples, RibbonSmoothing smoothing, Span<RibbonPoint> curve,
        ReadOnlySpan<RibbonPoint> guide = default, int drawnSegments = -1)
    {
        curve[0] = samples[0];
        int count = 1;
        int segments = drawnSegments < 0 ? samples.Length - 1 : Math.Min(drawnSegments, samples.Length - 1);
        for (int index = 0; index < segments; index++)
        {
            ref readonly RibbonPoint newer = ref samples[index];
            ref readonly RibbonPoint older = ref samples[index + 1];
            Vector3 chord = older.Position - newer.Position;
            Vector3 newerTangent = Tangent(chord, index > 0 ? newer.Position - samples[index - 1].Position : chord);
            Vector3 olderTangent = Tangent(chord, index + 2 < samples.Length ? samples[index + 2].Position - older.Position : chord);
            bool last = drawnSegments < 0 && older.Age >= 1f;
            float cut = last && older.Age > newer.Age ? Math.Clamp((1f - newer.Age) / (older.Age - newer.Age), 0f, 1f) : 1f;
            float length = chord.Length();
            if (!guide.IsEmpty)
            {
                length = MathF.Max(length, Vector3.Distance(guide[index].Position, guide[index + 1].Position));
            }

            int pieces = Math.Max(1, (int)MathF.Min(MathF.Ceiling(length / smoothing.MaxSegmentLength), smoothing.MaxSubdivisions));
            for (int piece = 1; piece <= pieces; piece++)
            {
                float part = MathF.Min(piece / (float)pieces, cut);
                float shown = cut > 0f ? part / cut : 1f;
                curve[count++] = new RibbonPoint
                {
                    Position = part < 1f ? Vector3.Hermite(newer.Position, newerTangent, older.Position, olderTangent, part) : older.Position,
                    Width = MathHelper.Lerp(newer.Width, older.Width, shown),
                    Age = MathF.Min(MathHelper.Lerp(newer.Age, older.Age, part), 1f),
                    Color = Color.Lerp(newer.Color, older.Color, shown),
                    Part = part,
                };
                if (part >= cut)
                {
                    break;
                }
            }

            if (last)
            {
                break;
            }
        }

        return count;
    }

    // The derivative at an end of a segment, over that segment, of the centripetal curve that goes on with a neighbour segment.
    private static Vector3 Tangent(Vector3 chord, Vector3 neighbour)
    {
        float neighbourLength = neighbour.Length();
        if (neighbourLength < 1e-6f)
        {
            return chord;
        }

        float chordLength = chord.Length();
        float chordRoot = MathF.Sqrt(chordLength);
        float neighbourRoot = MathF.Sqrt(neighbourLength);
        return (chord * neighbourRoot + neighbour * (chordLength / neighbourRoot)) / (neighbourRoot + chordRoot);
    }

    private static void WriteQuad(in RibbonPoint newer, in RibbonPoint older, float newerU, float olderU, Span<VertexPositionColorTexture> quad)
    {
        Vector3 newerHalf = newer.Side * (newer.Width * 0.5f);
        Vector3 olderHalf = older.Side * (older.Width * 0.5f);
        quad[0] = new VertexPositionColorTexture(newer.Position - newerHalf, newer.Color, new Vector2(newerU, 0f));
        quad[1] = new VertexPositionColorTexture(older.Position - olderHalf, older.Color, new Vector2(olderU, 0f));
        quad[2] = new VertexPositionColorTexture(older.Position + olderHalf, older.Color, new Vector2(olderU, 1f));
        quad[3] = new VertexPositionColorTexture(newer.Position + newerHalf, newer.Color, new Vector2(newerU, 1f));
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
