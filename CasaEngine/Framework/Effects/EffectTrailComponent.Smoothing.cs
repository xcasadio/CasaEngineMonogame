using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The smoothing of a trail (ADR-0418): between two samples the ribbon follows a curve through them. The samples, their number and
/// their lifetime do not change. A band has one curve for its base and one for its tip, cut into the same pieces.
/// </summary>
internal sealed partial class EffectTrailComponent
{
    private RibbonPoint[] _curve;
    private RibbonPoint[] _tipCurve;

    private void AllocateCurves()
    {
        if (_trail.Smoothing == null)
        {
            return;
        }

        _curve = new RibbonPoint[QuadCapacity + 1];
        _tipCurve = IsLine ? null : new RibbonPoint[QuadCapacity + 1];
    }

    // The living segments are drawn whole, as without smoothing; the sample behind them only gives the direction of the curve.
    private int SubmitSmoothedBand(ParticleRendererComponent renderer, in EffectTrailDrawnState drawn, Vector3 cameraPosition)
    {
        EffectTrailView view = Samples.Readable(drawn.View);
        int segments = Samples.CountLivingSegments(view, drawn.Time);
        if (segments == 0)
        {
            return 0;
        }

        int count = Math.Min(view.Count, segments + 2);
        Span<RibbonPoint> bases = stackalloc RibbonPoint[count];
        Span<RibbonPoint> tips = stackalloc RibbonPoint[count];
        float factor = GetColorFactor(drawn.ColorMultiplier);
        Vector3 color = drawn.ColorMultiplier / factor;
        for (int index = 0; index < count; index++)
        {
            Samples.Get(view, index, out Vector3 basePosition, out Vector3 tipPosition, out double time);
            float age = (float)Math.Clamp((drawn.Time - time) / Samples.SegmentLifetimeSeconds, 0.0, 1.0);
            Color corner = CornerColor(_trail, age, color, drawn.Opacity);
            bases[index] = new RibbonPoint { Position = basePosition, Age = age, Color = corner };
            tips[index] = new RibbonPoint { Position = tipPosition, Age = age, Color = corner };
        }

        int points = RibbonGeometry.Smooth(bases, _trail.Smoothing, _curve, tips, segments);
        RibbonGeometry.Smooth(tips, _trail.Smoothing, _tipCurve, bases, segments);

        VisualEffectUvRect uv = _trail.UvRect;
        bool repeat = _trail.TextureMode == VisualEffectTrailTextureMode.RepeatPerSegment;
        Span<VertexPositionColorTexture> vertices = renderer.ExplicitQuads.Add(points - 1, out int first);
        for (int piece = 0; piece + 1 < points; piece++)
        {
            ref readonly RibbonPoint newer = ref _curve[piece];
            ref readonly RibbonPoint older = ref _curve[piece + 1];
            // A repeated rectangle covers a segment between two samples, not each of its pieces.
            float newerU = !repeat ? newer.Age : piece > 0 && newer.Part < 1f ? newer.Part : 0f;
            float olderU = repeat ? older.Part : older.Age;
            newerU = MathHelper.Lerp(uv.U0, uv.U1, newerU);
            olderU = MathHelper.Lerp(uv.U0, uv.U1, olderU);
            Span<VertexPositionColorTexture> quad = vertices.Slice(piece * 4, 4);
            quad[0] = new VertexPositionColorTexture(newer.Position, newer.Color, new Vector2(newerU, uv.V0));
            quad[1] = new VertexPositionColorTexture(older.Position, older.Color, new Vector2(olderU, uv.V0));
            quad[2] = new VertexPositionColorTexture(_tipCurve[piece + 1].Position, older.Color, new Vector2(olderU, uv.V1));
            quad[3] = new VertexPositionColorTexture(_tipCurve[piece].Position, newer.Color, new Vector2(newerU, uv.V1));
        }

        int middle = points / 2;
        Vector3 center = (_curve[middle].Position + _tipCurve[middle].Position) * 0.5f;
        ParticleRenderPacket packet = CreatePacket(center, drawn.Blend, factor, Vector3.DistanceSquared(center, cameraPosition), 0);
        packet.SetExplicitQuads(first, points - 1);
        renderer.Submit(in packet);
        return points - 1;
    }

    // A tangent is shorter than twice its segment: the curve stays within half the length of a segment around it.
    private float GetCurveMargin(EffectTrailView view)
    {
        if (_trail.Smoothing == null)
        {
            return 0f;
        }

        float longest = 0f;
        for (int index = 0; index + 1 < view.Count; index++)
        {
            Samples.Get(view, index, out Vector3 newerBase, out Vector3 newerTip, out _);
            Samples.Get(view, index + 1, out Vector3 olderBase, out Vector3 olderTip, out _);
            longest = MathF.Max(longest, MathF.Max(Vector3.Distance(newerBase, olderBase), Vector3.Distance(newerTip, olderTip)));
        }

        return longest * 0.5f;
    }
}
