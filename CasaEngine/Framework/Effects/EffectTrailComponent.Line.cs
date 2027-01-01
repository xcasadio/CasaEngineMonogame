using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Effects;

/// <summary>What a line follows, read where it is drawn (ADR-0409).</summary>
internal interface IEffectLineSource
{
    /// <summary>The place of what the line follows at the render time of the open scope; false when it cannot be read.</summary>
    bool TryGetDrawnPosition(out Vector3 position);
}

/// <summary>
/// The head of a line at one step: the place of what it follows, when it was there, the axis of its width, whether it still
/// follows and the origin shift it was read with.
/// </summary>
internal readonly record struct EffectTrailHead(Vector3 Position, double Time, Vector3 Axis, bool Live, Vector3 Shift);

/// <summary>
/// The line mode of a trail (ADR-0409): the head is what the line follows; behind it, a point is left each time the head has
/// gone <see cref="VisualEffectTrailElement.MinVertexDistance"/>. The points are kept in the ring of samples, the shape is that of
/// the ribbon of a particle (<see cref="RibbonGeometry"/>).
/// </summary>
internal sealed partial class EffectTrailComponent
{
    private bool _started;
    private bool _moving;
    private Vector3 _shift;

    private bool IsLine => _trail.Mode == VisualEffectTrailMode.Line;

    /// <summary>The number of quads the component draws at most.</summary>
    private int QuadCapacity => _trail.Smoothing is { } smoothing ? _trail.MaxSamples * smoothing.MaxSubdivisions
        : _trail.MaxSamples;

    // A line, and a smoothed ribbon, are one packet.
    private int PacketCapacity => IsLine || _trail.Smoothing != null ? 1 : _trail.MaxSamples;

    /// <summary>The head of the line at the last update of the logic.</summary>
    internal EffectTrailHead Head { get; private set; }

    /// <summary>What the line follows, read again where it is drawn; null keeps the head of the step.</summary>
    internal IEffectLineSource LineSource { get; set; }

    /// <summary>What the jitter of the line is drawn from.</summary>
    internal uint JitterSeed { get; init; }

    /// <summary>Moves the head with what it follows, and leaves a point when it went far enough. Allocates nothing.</summary>
    internal void Follow(Vector3 position, Vector3 axis, double time)
    {
        if (!_started)
        {
            _started = true;
            Head = new EffectTrailHead(position, time, axis, true, _shift);
            LeavePoint();
            return;
        }

        if (!Head.Live)
        {
            // What was lost is dated where it was, then the line goes on from there.
            LeavePoint();
        }

        bool moving = position != Head.Position;
        if (moving != _moving)
        {
            // Where the head stops or starts, a point dates it: the line runs out while what it follows rests.
            _moving = moving;
            LeavePoint();
        }

        Head = new EffectTrailHead(position, time, axis, true, _shift);
        EffectTrailView view = Samples.Logic;
        Samples.Get(view, 0, out Vector3 last, out _, out _);
        if (moving && Vector3.DistanceSquared(position, last) >= _trail.MinVertexDistance * _trail.MinVertexDistance)
        {
            LeavePoint();
        }
    }

    /// <summary>What the line follows ended, is hidden or cannot be read: no more points, and the line runs out.</summary>
    internal void Lose()
    {
        if (_started && Head.Live)
        {
            Head = Head with { Live = false };
        }
    }

    private void LeavePoint()
    {
        EffectTrailView view = Samples.Logic;
        if (view.Count > 0)
        {
            Samples.Get(view, 0, out Vector3 last, out _, out double lastTime);
            if (lastTime == Head.Time && last == Head.Position)
            {
                return;
            }
        }

        Samples.Add(Head.Position, Head.Position, Head.Time);
    }

    private void TranslateLine(Vector3 offset)
    {
        _shift += offset;
        Head = Head with { Position = Head.Position + offset, Shift = _shift };
    }

    private bool IsOver(double age) => age >= _trail.SegmentLifetimeSeconds - EffectTrack.StepSnapSeconds;

    // The points of the line at a time, the head first, the last one cut where the lifetime ends.
    private int ReadLine(EffectTrailView view, double time, in EffectTrailHead head, Vector3 headPosition, Span<RibbonPoint> points,
        out float lastSegmentPart)
    {
        lastSegmentPart = 1f;
        double newerAge = time - head.Time;
        if (IsOver(newerAge))
        {
            return 0;
        }

        double lifetime = _trail.SegmentLifetimeSeconds;
        float jitter = _trail.Jitter;
        long draw = jitter > 0f ? RibbonGeometry.GetJitterDraw(time, _trail.JitterIntervalSeconds) : 0L;
        Vector3 moved = _shift - head.Shift;
        Vector3 read = head.Position + moved;
        points[0] = new RibbonPoint { Position = headPosition, Age = (float)Math.Max(0.0, newerAge / lifetime) };
        int count = 1;
        for (int index = 0; index < view.Count && count < points.Length; index++)
        {
            Samples.Get(view, index, out Vector3 position, out _, out double pointTime);
            // The point left at the head of the step is that head, unless the drawn one went on between two steps.
            if (count == 1 && pointTime == head.Time && position == read && headPosition == read)
            {
                continue;
            }

            double age = time - pointTime;
            // Numbered from the birth of the line, so that a new point does not move the others.
            float offset = jitter > 0f ? jitter * RibbonGeometry.GetJitter(JitterSeed, view.Serial - 1 - index, draw) : 0f;
            if (IsOver(age))
            {
                if (_trail.Smoothing != null)
                {
                    // ADR-0418: the curve cuts itself; it needs the expired point in its place and the one behind it.
                    points[count++] = new RibbonPoint { Position = position, Age = MathF.Max(1f, (float)(age / lifetime)), Offset = offset };
                    if (index + 1 < view.Count && count < points.Length)
                    {
                        Samples.Get(view, index + 1, out Vector3 before, out _, out double beforeTime);
                        points[count++] = new RibbonPoint
                        {
                            Position = before,
                            Age = MathF.Max(1f, (float)((time - beforeTime) / lifetime)),
                            Offset = jitter > 0f ? jitter * RibbonGeometry.GetJitter(JitterSeed, view.Serial - 2 - index, draw) : 0f,
                        };
                    }

                    break;
                }

                lastSegmentPart = (float)Math.Clamp((lifetime - newerAge) / (age - newerAge), 0.0, 1.0);
                ref readonly RibbonPoint newer = ref points[count - 1];
                points[count++] = new RibbonPoint
                {
                    Position = Vector3.Lerp(newer.Position, position, lastSegmentPart),
                    Age = 1f,
                    Offset = MathHelper.Lerp(newer.Offset, offset, lastSegmentPart),
                };
                break;
            }

            points[count++] = new RibbonPoint { Position = position, Age = (float)Math.Max(0.0, age / lifetime), Offset = offset };
            newerAge = age;
        }

        return count;
    }

    internal int SubmitLine(ParticleRendererComponent renderer, in EffectTrailDrawnState drawn, in ParticleView view)
    {
        EffectTrailHead head = drawn.Head;
        if (!_started)
        {
            return 0;
        }

        Vector3 headPosition = head.Position + (_shift - head.Shift);

        // On a clock, the head is where what it follows is drawn, between the two steps: no gap opens in front of the line.
        if (head.Live && EffectRenderState is { Clock.IsRenderScopeOpen: true } && LineSource != null
            && LineSource.TryGetDrawnPosition(out Vector3 followed))
        {
            headPosition = followed;
        }

        // Smoothed, the expired point and the one behind it follow the head and the kept points.
        Span<RibbonPoint> buffer = stackalloc RibbonPoint[_trail.Smoothing != null ? _trail.MaxSamples + 2 : _trail.MaxSamples + 1];
        int count = ReadLine(Samples.Readable(drawn.View), drawn.Time, in head, headPosition, buffer, out float lastSegmentPart);
        if (count < 2)
        {
            return 0;
        }

        Span<RibbonPoint> points = buffer[..count];
        float factor = GetColorFactor(drawn.ColorMultiplier);
        Vector3 color = drawn.ColorMultiplier / factor;
        for (int index = 0; index < count; index++)
        {
            ref RibbonPoint point = ref points[index];
            point.Width = _trail.Width * _trail.WidthOverTrail.Evaluate(point.Age);
            // The expired point of a smoothed line is older than the lifetime; the gradient stops at its end.
            point.Color = CornerColor(_trail, MathF.Min(point.Age, 1f), color, drawn.Opacity);
        }

        Vector3? widthAxis = _trail.Alignment == RibbonAlignment.Axis ? head.Axis : null;
        bool repeat = _trail.TextureMode == VisualEffectTrailTextureMode.RepeatPerSegment;
        Span<VertexPositionColorTexture> vertices;
        int first;
        if (_trail.Smoothing is { } smoothing)
        {
            if (_trail.Jitter > 0f)
            {
                // At rest the head and the point where it stopped are one place, which the jitter moves apart. The straight
                // form shows a flat quad between them; a curve would not be flat, so it starts at the second one.
                bool flatHead = Vector3.DistanceSquared(points[0].Position, points[1].Position) < 1e-12f;

                // The curve goes through the points where the jitter puts them.
                RibbonGeometry.Orient(points, in view, widthAxis);
                if (flatHead)
                {
                    points = points[1..];
                    // The curve starts here, already moved: it must not be moved again.
                    points[0].Offset = 0f;
                    if (points.Length < 2)
                    {
                        return 0;
                    }
                }
            }

            count = RibbonGeometry.Smooth(points, smoothing, _curve);
            points = _curve.AsSpan(0, count);
            RibbonGeometry.Orient(points, in view, widthAxis);
            vertices = renderer.ExplicitQuads.Add(count - 1, out first);
            RibbonGeometry.WriteCurveQuads(points, repeat, vertices);
        }
        else
        {
            RibbonGeometry.Orient(points, in view, widthAxis);
            vertices = renderer.ExplicitQuads.Add(count - 1, out first);
            RibbonGeometry.WriteQuads(points, repeat, lastSegmentPart, vertices);
        }

        VisualEffectUvRect uv = _trail.UvRect;
        for (int index = 0; index < vertices.Length; index++)
        {
            Vector2 coordinate = vertices[index].TextureCoordinate;
            vertices[index].TextureCoordinate = new Vector2(MathHelper.Lerp(uv.U0, uv.U1, coordinate.X), MathHelper.Lerp(uv.V0, uv.V1, coordinate.Y));
        }

        Vector3 middle = points[count / 2].Position;
        ParticleRenderPacket packet = CreatePacket(middle, drawn.Blend, factor, Vector3.DistanceSquared(middle, view.CameraPosition), 0);
        packet.SetExplicitQuads(first, count - 1);
        renderer.Submit(in packet);
        return count - 1;
    }

    private bool TryGetLineBounds(out BoundingBox bounds)
    {
        bounds = default;
        EffectTrailHead head = Head;
        if (!_started || IsOver(LogicTime - head.Time))
        {
            return false;
        }

        float widest = 0f;
        // By index: enumerating the interface allocates, and the bounds are computed at every step.
        var keys = _trail.WidthOverTrail.Keys;
        for (int index = 0; index < keys.Count; index++)
        {
            widest = MathF.Max(widest, keys[index].Value);
        }

        bounds = new BoundingBox(head.Position, head.Position);
        EffectTrailView view = Samples.Logic;
        for (int index = 0; index < view.Count; index++)
        {
            Samples.Get(view, index, out Vector3 position, out _, out double time);
            bounds.ExpandBy(position);
            if (IsOver(LogicTime - time))
            {
                break;
            }
        }

        float jitter = _trail.Jitter;
        float margin = GetCurveMargin(view);
        if (_trail.Smoothing != null)
        {
            // The jitter of two neighbours lengthens their segment, and so the reach of the curve; the head has a segment too.
            jitter *= 2f;
            if (view.Count > 0)
            {
                Samples.Get(view, 0, out Vector3 last, out _, out _);
                margin = MathF.Max(margin, Vector3.Distance(head.Position, last) * 0.5f);
            }
        }

        var extent = new Vector3(_trail.Width * widest * 0.5f + jitter + margin);
        bounds.Min -= extent;
        bounds.Max += extent;
        return true;
    }
}
