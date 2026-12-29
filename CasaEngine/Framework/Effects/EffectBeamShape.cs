using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Effects;

/// <summary>What the shape of a beam depends on (ADR-0416).</summary>
/// <param name="Seed">The seed of the play, mixed with the rank of the element by <see cref="EffectBeamShape.GetElementSeed"/>.</param>
/// <param name="Up">The up of the world, of length 1.</param>
/// <param name="Age">The time since the declared start of the element, in seconds, 0 or more.</param>
/// <param name="VisibleLength">The part of the beam that is drawn, 0 to 1.</param>
internal readonly record struct EffectBeamPose(uint Seed, Vector3 Start, Vector3 End, Vector3 Up, double Age, float VisibleLength);

/// <summary>A line built by <see cref="EffectBeamShape"/>, a beam or a branch: how its texture is laid.</summary>
/// <param name="Count">How many points were written, 0 for a line that is not drawn.</param>
/// <param name="Segments">How many segments the line has.</param>
/// <param name="Shift">How far the points travelled past their place, in segments, 0 to 1 excluded.</param>
/// <param name="Length">The length of the whole line, in metres.</param>
internal readonly record struct EffectBeamLine(int Count, int Segments, float Shift, float Length);

/// <summary>
/// The shape of a beam (ADR-0416), without state: every point is a pure function of the seed, of its number and of the age, so a
/// pause, a seek and a replay give the same line. <see cref="RibbonPoint.Age"/> holds the place of the point along its line, 0 to 1.
/// </summary>
internal static class EffectBeamShape
{
    // One stream of draws each. A branch takes three more for its own points, from BranchPoints on.
    private const int PointRadius = 0;
    private const int BranchStart = 3;
    private const int BranchLength = 4;
    private const int BranchDirection = 5;
    private const int BranchPoints = 8;

    private const float MinimumLength = 1e-5f;

    /// <summary>The most points a line of <paramref name="segments"/> has: one more than its corners, for the scroll.</summary>
    public static int GetMaxPoints(int segments) => segments + 2;

    /// <summary>The most quads a beam draws, its branches included.</summary>
    public static int GetMaxQuads(VisualEffectBeamElement beam)
        => beam.Segments + 1 + (beam.Branches is { } branches ? branches.Count * (branches.Segments + 1) : 0);

    /// <summary>The seed of an element: two beams of an effect have two shapes.</summary>
    public static uint GetElementSeed(uint seed, int elementIndex) => GetStream(seed, 1000 + elementIndex);

    /// <summary>How far from the segment between its two ends a beam of <paramref name="length"/> metres can be drawn, at any time.</summary>
    public static float GetMargin(VisualEffectBeamElement beam, float length)
    {
        float widest = 1f;
        if (beam.WidthOverLength is { } widths)
        {
            widest = 0f;
            for (int index = 0; index < widths.Keys.Count; index++)
            {
                widest = MathF.Max(widest, widths.Keys[index].Value);
            }
        }

        float margin = beam.Jitter + beam.Width * widest * 0.5f;
        return beam.Branches is { } branches ? margin + branches.LengthMax * (length + beam.Jitter) : margin;
    }

    /// <summary>
    /// Writes the points of the beam from its first end to its visible length: their positions, places and widths. Nothing is
    /// written for two ends at the same place or without a visible length.
    /// </summary>
    public static EffectBeamLine BuildBeam(VisualEffectBeamElement beam, in EffectBeamPose pose, Span<RibbonPoint> points)
    {
        EffectBeamLine line = BuildLine(beam, pose.Seed, PointRadius, pose.Start, pose.End - pose.Start, pose.Up, pose.Age, beam.Segments, beam.Jitter,
            pose.VisibleLength, points);
        for (int index = 0; index < line.Count; index++)
        {
            points[index].Width = GetWidth(beam, points[index].Age);
        }

        return line;
    }

    /// <summary>
    /// Writes the points of a branch as <see cref="BuildBeam"/> writes those of the beam, which it leaves from
    /// <paramref name="beamPoints"/>; <paramref name="start"/> is the place of its start along the beam. It is uncovered from
    /// there at the speed of the beam, and is whole when the beam is.
    /// </summary>
    public static EffectBeamLine BuildBranch(VisualEffectBeamElement beam, in EffectBeamPose pose, int branch, ReadOnlySpan<RibbonPoint> beamPoints,
        Span<RibbonPoint> points, out float start)
    {
        VisualEffectBeamBranches branches = beam.Branches!;
        Vector3 axis = pose.End - pose.Start;
        float beamLength = axis.Length();
        Draws draws = GetDraws(beam, pose.Seed, BranchDirection + 2, branch, pose.Age);
        float margin = 1f / beam.Segments;
        start = MathHelper.Lerp(margin, 1f - margin, DrawUnit(pose.Seed, BranchStart, branch, draws));
        if (beamPoints.Length < 2 || beamLength < MinimumLength || pose.VisibleLength <= start)
        {
            return default;
        }

        float length = MathHelper.Lerp(branches.LengthMin, branches.LengthMax, DrawUnit(pose.Seed, BranchLength, branch, draws));
        Vector2 side = DrawDisc(pose.Seed, BranchDirection, branch, draws);
        axis /= beamLength;
        GetAxes(axis, pose.Up, out Vector3 right, out Vector3 top);
        float turn = side.Length();
        (float sine, float cosine) = MathF.SinCos(turn * MathHelper.ToRadians(branches.AngleDegrees));
        Vector3 direction = axis * cosine;
        if (turn > 0f)
        {
            direction += (right * side.X + top * side.Y) * (sine / turn);
        }

        float visible = MathF.Min(1f, (pose.VisibleLength - start) / MathF.Min(length, 1f - start));
        EffectBeamLine line = BuildLine(beam, pose.Seed, BranchPoints + branch * 3, PositionAt(beamPoints, start), direction * (length * beamLength), pose.Up,
            pose.Age, branches.Segments, beam.Jitter * length, visible, points);
        float width = GetWidth(beam, start) * branches.WidthScale;
        for (int index = 0; index < line.Count; index++)
        {
            points[index].Width = width * (1f - points[index].Age);
        }

        return line;
    }

    /// <summary>
    /// Writes the quads between points that <see cref="RibbonGeometry.Orient"/> placed, four vertices each, u along the line from its
    /// start. <paramref name="offset"/> is added to the texture coordinates.
    /// </summary>
    public static void WriteQuads(VisualEffectBeamElement beam, in EffectBeamLine line, ReadOnlySpan<RibbonPoint> points, Vector2 offset, Span<VertexPositionColorTexture> vertices)
    {
        for (int segment = 0; segment + 1 < points.Length; segment++)
        {
            ref readonly RibbonPoint from = ref points[segment];
            ref readonly RibbonPoint to = ref points[segment + 1];
            GetTextureCoordinates(beam, in line, from.Age, to.Age, out float fromU, out float toU);
            Vector3 fromHalf = from.Side * (from.Width * 0.5f);
            Vector3 toHalf = to.Side * (to.Width * 0.5f);
            Span<VertexPositionColorTexture> quad = vertices.Slice(segment * 4, 4);
            quad[0] = new VertexPositionColorTexture(from.Position - fromHalf, from.Color, new Vector2(fromU, 0f) + offset);
            quad[1] = new VertexPositionColorTexture(to.Position - toHalf, to.Color, new Vector2(toU, 0f) + offset);
            quad[2] = new VertexPositionColorTexture(to.Position + toHalf, to.Color, new Vector2(toU, 1f) + offset);
            quad[3] = new VertexPositionColorTexture(from.Position + fromHalf, from.Color, new Vector2(fromU, 1f) + offset);
        }
    }

    /// <summary>The coordinates along the texture of the two sides of the segment between two places of a line.</summary>
    internal static void GetTextureCoordinates(VisualEffectBeamElement beam, in EffectBeamLine line, float from, float to, out float fromU, out float toU)
    {
        switch (beam.TextureMode)
        {
            case VisualEffectBeamTextureMode.Tile:
                float repeats = line.Length / beam.TextureTileLength!.Value;
                fromU = from * repeats;
                toU = to * repeats;
                break;
            case VisualEffectBeamTextureMode.RepeatPerSegment:
                // In segments from the travelling points: a segment cut by an end keeps the part of its texture that is still there.
                fromU = from * line.Segments - line.Shift;
                toU = to * line.Segments - line.Shift;
                float segment = MathF.Floor((fromU + toU) * 0.5f);
                fromU -= segment;
                toU -= segment;
                break;
            default:
                fromU = from;
                toU = to;
                break;
        }
    }

    /// <summary>
    /// Two axes across a direction of length 1, by the smallest rotation that brings the down of the world onto it: they exist
    /// for every direction and turn with it, but around straight up, the one place where they are arbitrary.
    /// </summary>
    internal static void GetAxes(Vector3 direction, Vector3 up, out Vector3 right, out Vector3 top)
    {
        right = Vector3.Normalize(Vector3.Cross(up, MathF.Abs(up.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ));
        top = Vector3.Cross(right, up);
        float cosine = 1f - Vector3.Dot(up, direction);
        if (cosine < 1e-6f)
        {
            top = -top;
            return;
        }

        Vector3 turn = Vector3.Cross(direction, up);
        right = Rotate(right);
        top = Rotate(top);

        Vector3 Rotate(Vector3 value)
        {
            Vector3 first = Vector3.Cross(turn, value);
            return Vector3.Normalize(value + first + Vector3.Cross(turn, first) / cosine);
        }
    }

    // A line of equal segments whose inner points are off it, less near its two ends. The points travel with their number, so a bend
    // keeps its shape on its way; one enters at an end while another one leaves at the other.
    private static EffectBeamLine BuildLine(VisualEffectBeamElement beam, uint seed, int stream, Vector3 start, Vector3 axis, Vector3 up, double age,
        int segments, float jitter, float visible, Span<RibbonPoint> points)
    {
        float length = axis.Length();
        if (length < MinimumLength || !(visible > 0f))
        {
            return default;
        }

        GetAxes(axis / length, up, out Vector3 right, out Vector3 top);
        double travelled = beam.JitterScrollSpeed * age * segments;
        double whole = Math.Floor(travelled);
        float shift = (float)(travelled - whole);
        if (shift >= 1f)
        {
            shift = 0f;
            whole++;
        }

        points[0] = new RibbonPoint { Position = start };
        int count = 1;
        for (int index = shift > 0f ? 0 : 1; index < segments; index++)
        {
            float place = (index + shift) / segments;
            if (place <= 0f || place >= 1f)
            {
                continue;
            }

            Vector2 offset = Vector2.Zero;
            if (jitter > 0f)
            {
                long number = index - (long)whole;
                float taper = MathF.Min(1f, MathF.Min(place, 1f - place) * segments);
                offset = DrawDisc(seed, stream, number, GetDraws(beam, seed, stream + 2, number, age)) * (jitter * taper);
            }

            points[count++] = new RibbonPoint { Position = start + axis * place + right * offset.X + top * offset.Y, Age = place };
            if (place >= visible)
            {
                break;
            }
        }

        if (points[count - 1].Age < visible)
        {
            points[count++] = new RibbonPoint { Position = start + axis, Age = 1f };
        }

        if (points[count - 1].Age > visible)
        {
            points[count - 1] = new RibbonPoint { Position = PositionAt(points[..count], visible), Age = visible };
        }

        return new EffectBeamLine(count, segments, shift, length);
    }

    private static float GetWidth(VisualEffectBeamElement beam, float place) => beam.Width * (beam.WidthOverLength?.Evaluate(place) ?? 1f);

    private static Vector3 PositionAt(ReadOnlySpan<RibbonPoint> points, float place)
    {
        int next = 1;
        while (next + 1 < points.Length && points[next].Age < place)
        {
            next++;
        }

        ref readonly RibbonPoint from = ref points[next - 1];
        ref readonly RibbonPoint to = ref points[next];
        return Vector3.Lerp(from.Position, to.Position, Math.Clamp((place - from.Age) / (to.Age - from.Age), 0f, 1f));
    }

    // ---- Draws ----------------------------------------------------------------------------------------------------

    // The number of the draw an item shows, and how far it is on its way to the next one.
    private readonly record struct Draws(long Current, float Blend);

    // At once, every item changes at the same instants; eased, each item has its phase, or all would stop together at each interval.
    private static Draws GetDraws(VisualEffectBeamElement beam, uint seed, int phaseStream, long item, double age)
    {
        double interval = beam.JitterIntervalSeconds;
        if (!beam.JitterSmooth || interval <= 0.0)
        {
            return new Draws(RibbonGeometry.GetJitterDraw(age, interval), 0f);
        }

        double time = age / interval + Unit(RibbonGeometry.GetJitter(GetStream(seed, phaseStream), item, 0L));
        double current = Math.Floor(time);
        float part = (float)(time - current);
        return new Draws((long)current, part * part * (3f - 2f * part));
    }

    private static float DrawUnit(uint seed, int stream, long item, in Draws draws)
    {
        uint source = GetStream(seed, stream);
        float value = Unit(RibbonGeometry.GetJitter(source, item, draws.Current));
        return draws.Blend > 0f ? MathHelper.Lerp(value, Unit(RibbonGeometry.GetJitter(source, item, draws.Current + 1L)), draws.Blend) : value;
    }

    // Uniform over the disc of radius 1. The way from one draw to the next stays in it.
    private static Vector2 DrawDisc(uint seed, int stream, long item, in Draws draws)
    {
        Vector2 value = Disc(draws.Current);
        return draws.Blend > 0f ? Vector2.Lerp(value, Disc(draws.Current + 1L), draws.Blend) : value;

        Vector2 Disc(long draw)
        {
            float radius = MathF.Sqrt(Unit(RibbonGeometry.GetJitter(GetStream(seed, stream), item, draw)));
            (float sine, float cosine) = MathF.SinCos(MathF.PI * RibbonGeometry.GetJitter(GetStream(seed, stream + 1), item, draw));
            return new Vector2(cosine, sine) * radius;
        }
    }

    private static float Unit(float jitter) => (jitter + 1f) * 0.5f;

    private static uint GetStream(uint seed, int stream) => unchecked(seed * 0x9E3779B1u + ((uint)stream + 1u) * 0x85EBCA77u);
}
