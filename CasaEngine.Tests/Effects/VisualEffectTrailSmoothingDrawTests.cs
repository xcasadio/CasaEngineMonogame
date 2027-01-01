using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The quads of a smoothed trail element, in both modes (ADR-0418).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private const float Radius = 1f;
    private const float ArcStep = MathF.PI / 6f;

    private static Vector3 OnArc(float angle) => new(Radius * MathF.Cos(angle), Radius * MathF.Sin(angle), 0f);

    private static List<ParticleRenderPacket> PacketsOf(ParticleRendererComponent renderer)
        => (List<ParticleRenderPacket>)typeof(ParticleRendererComponent)
            .GetField("_packets", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;

    private static RenderFrame AboveTheArc()
        => new(Matrix.Identity, Matrix.Identity, new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 64, 64));

    // A blade, or the head of a line, going round an arc of 1 m with a sample every 30 degrees.
    private static (EffectTrailComponent Component, ParticleRendererComponent Renderer, Fixture Fixture) DrawnArc(
        VisualEffectTrailMode mode, RibbonSmoothing smoothing, int samples = 6, double lifetime = 100.0,
        Action<VisualEffectTrailElement> configure = null, Action<CutsceneDirector> played = null)
    {
        var fixture = new Fixture();
        // Before the element, as in a game: the element reserves its room in it.
        var renderer = new ParticleRendererComponent(fixture.World.Game);
        SkinnedMeshComponent actor = fixture.AddActor("Actor", OnArc(0f));
        CutsceneDirector director = fixture.Director();
        VisualEffectTrailElement trail = Line(lifetime: lifetime, minDistance: 0f);
        trail.Mode = mode;
        trail.Tip = new Vector3(0f, 0f, 1f);
        trail.Width = 0.1f;
        trail.Smoothing = smoothing;
        configure?.Invoke(trail);
        int id = director.PlayEffect(Effect(100.0, trail));
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 1; step < samples; step++)
        {
            actor.LocalPosition = OnArc(ArcStep * step);
            director.Step();
        }

        played?.Invoke(director);
        EffectTrailComponent component = TrailComponentOf(fixture);
        fixture.World.SetCurrentRenderFrame(AboveTheArc());
        component.Draw(0f);
        return (component, renderer, fixture);
    }

    // The middle of the width at the start and the end of each quad, the head first.
    private static List<Vector3> DrawnPath(ParticleRendererComponent renderer, int quads)
    {
        var path = new List<Vector3>();
        for (int quad = 0; quad < quads; quad++)
        {
            ReadOnlySpan<VertexPositionColorTexture> corners = renderer.ExplicitQuads.Get(quad);
            if (quad == 0)
            {
                path.Add((corners[0].Position + corners[3].Position) * 0.5f);
            }

            path.Add((corners[1].Position + corners[2].Position) * 0.5f);
        }

        return path;
    }

    // A band keeps the corners in the order base, base, tip, tip: the base of a piece is its corners 0 and 1.
    private static List<Vector3> DrawnBasePath(ParticleRendererComponent renderer, int quads)
    {
        var path = new List<Vector3> { renderer.ExplicitQuads.Get(0)[0].Position };
        for (int quad = 0; quad < quads; quad++)
        {
            path.Add(renderer.ExplicitQuads.Get(quad)[1].Position);
        }

        return path;
    }

    [Theory]
    [InlineData(VisualEffectTrailMode.Band)]
    [InlineData(VisualEffectTrailMode.Line)]
    public void ASmoothedTrail_GoesThroughEverySample_RoundBetweenThem_InOnePacket(VisualEffectTrailMode mode)
    {
        var smoothing = new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 };

        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(mode, smoothing);

        int quads = component.LastSubmittedSegmentCount;
        Assert.Equal(5 * 8, quads);
        Assert.Single(PacketsOf(renderer));
        List<Vector3> path = mode == VisualEffectTrailMode.Band ? DrawnBasePath(renderer, quads) : DrawnPath(renderer, quads);
        for (int sample = 0; sample < 6; sample++)
        {
            AssertNear(OnArc(ArcStep * (5 - sample)), path[sample * 8]);
        }

        for (int index = 0; index < path.Count; index++)
        {
            // Inner segments stay within 1 cm of the circle, the two end ones within 2.5 cm.
            float limit = index < 8 || index > 32 ? 0.025f : 0.01f;
            Assert.InRange(MathF.Abs(new Vector2(path[index].X, path[index].Y).Length() - Radius), 0f, limit);
        }
    }

    [Theory]
    [InlineData(VisualEffectTrailMode.Band, 5)]
    [InlineData(VisualEffectTrailMode.Line, 5)]
    public void ATrailWithoutSmoothing_KeepsItsStraightSegments(VisualEffectTrailMode mode, int segments)
    {
        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(mode, null);

        Assert.Equal(segments, component.LastSubmittedSegmentCount);
        Assert.Equal(mode == VisualEffectTrailMode.Band ? segments : 1, PacketsOf(renderer).Count);
    }

    // The curve of a tail that ran out is cut on its own path: the points before the cut do not move.
    [Fact]
    public void TheCutTailOfASmoothedLine_StaysOnTheCurve()
    {
        var smoothing = new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 };

        (EffectTrailComponent component, ParticleRendererComponent renderer, _) =
            DrawnArc(VisualEffectTrailMode.Line, smoothing, lifetime: 2.5 / Rate);

        List<Vector3> path = DrawnPath(renderer, component.LastSubmittedSegmentCount);
        Assert.Equal(2 * 8 + 4, component.LastSubmittedSegmentCount);
        Assert.All(path, point => Assert.InRange(MathF.Abs(new Vector2(point.X, point.Y).Length() - Radius), 0f, 0.025f));
        AssertNear(OnArc(ArcStep * 5), path[0]);
        AssertNear(OnArc(ArcStep * 3), path[16]);
    }

    // T-2: the expired point is older than the lifetime; its colour stays that of the end of the gradient.
    [Fact]
    public void TheCutTailOfASmoothedLine_HasTheColourOfTheEndOfItsAgeGradient()
    {
        var end = new Vector4(0.2f, 0.2f, 0.6f, 0.5f);

        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(VisualEffectTrailMode.Line,
            new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 }, lifetime: 2.5 / Rate,
            configure: trail =>
            {
                trail.AgeColorStart = new Vector4(1f, 0f, 0f, 1f);
                trail.AgeColorEnd = end;
            });

        Color expected = new(end);
        Color actual = renderer.ExplicitQuads.Get(component.LastSubmittedSegmentCount - 1)[1].Color;
        // The colours of the points are mixed in bytes: one level of rounding.
        Assert.InRange(actual.R, expected.R - 1, expected.R + 1);
        Assert.InRange(actual.G, expected.G - 1, expected.G + 1);
        Assert.InRange(actual.B, expected.B - 1, expected.B + 1);
        Assert.InRange(actual.A, expected.A - 1, expected.A + 1);
    }

    // T-3: what is followed rests; the head stays on it (ADR-0409) and no piece of ribbon shows around it.
    [Fact]
    public void ASmoothedJitteredLine_AtRest_StartsOnWhatItFollows()
    {
        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(VisualEffectTrailMode.Line,
            new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 }, configure: trail => trail.Jitter = 0.2f);
        Vector3 stop = component.Head.Position;

        component.Follow(stop, component.Head.Axis, component.Head.Time + 1.0 / Rate);
        component.LogicTime = component.Head.Time;
        renderer.ClearSubmissions();
        component.Draw(0f);

        List<Vector3> path = DrawnPath(renderer, component.LastSubmittedSegmentCount);
        AssertNear(stop, path[0]);
        // The stretches dated at the stop have no length.
        Assert.All(path.TakeWhile(point => Vector3.Distance(point, stop) < 0.05f), point => AssertNear(stop, point));
    }

    // A step leaves a point under the head, which weighs nothing there and little just after: the curve does not jump.
    [Fact]
    public void ASmoothedJitteredLine_DoesNotJump_WhenAPointIsLeftUnderItsHead()
    {
        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(VisualEffectTrailMode.Line,
            new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 }, configure: trail => trail.Jitter = 0.2f);
        List<Vector3> before = DrawnPath(renderer, component.LastSubmittedSegmentCount);

        Vector3 head = component.Head.Position;
        component.Follow(head + Vector3.Normalize(head - OnArc(ArcStep * 4)) * 1e-4f, component.Head.Axis, component.Head.Time + 1.0 / Rate);
        component.LogicTime = component.Head.Time;
        renderer.ClearSubmissions();
        component.Draw(0f);

        List<Vector3> after = DrawnPath(renderer, component.LastSubmittedSegmentCount);
        // The same line, whatever the places it is sampled at.
        static float FromPath(Vector3 point, List<Vector3> path) => Enumerable.Range(0, path.Count - 1).Min(index =>
        {
            Vector3 along = path[index + 1] - path[index];
            float part = along.LengthSquared() > 0f ? Math.Clamp(Vector3.Dot(point - path[index], along) / along.LengthSquared(), 0f, 1f) : 0f;
            return Vector3.Distance(point, path[index] + along * part);
        });

        Assert.All(before, point => Assert.InRange(FromPath(point, after), 0f, 5e-3f));
        Assert.All(after, point => Assert.InRange(FromPath(point, before), 0f, 5e-3f));
    }

    // T-5: the jitter of two neighbours lengthens their segment, so the reach of the curve, by as much again.
    [Fact]
    public void TheBoundsOfASmoothedJitteredLine_CountTheJitterTwice()
    {
        (EffectTrailComponent component, _, _) = DrawnArc(VisualEffectTrailMode.Line, new RibbonSmoothing(),
            configure: trail => trail.Jitter = 0.2f);

        Assert.True(component.TryGetLivingBounds(out BoundingBox bounds));

        // The samples are in the plane z = 0: half a width, twice the jitter and half of a chord of the arc.
        Assert.True(bounds.Max.Z >= 0.05f + 2f * 0.2f + Radius * MathF.Sin(ArcStep * 0.5f) - 1e-4f, $"{bounds.Max.Z}");
    }

    // Integration: the cut of a smoothed line in an effect takes points off the tail without moving the rest of the curve.
    [Fact]
    public void TheCurveOfASmoothedLine_DoesNotMoveWhenItsTailIsCut()
    {
        var smoothing = new RibbonSmoothing { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 };
        (EffectTrailComponent whole, ParticleRendererComponent wholeRenderer, _) = DrawnArc(VisualEffectTrailMode.Line, smoothing);
        List<Vector3> full = DrawnPath(wholeRenderer, whole.LastSubmittedSegmentCount);

        (EffectTrailComponent cut, ParticleRendererComponent cutRenderer, _) =
            DrawnArc(VisualEffectTrailMode.Line, smoothing, lifetime: 2.5 / Rate);
        List<Vector3> path = DrawnPath(cutRenderer, cut.LastSubmittedSegmentCount);

        Assert.True(path.Count < full.Count);
        for (int index = 0; index < path.Count; index++)
        {
            AssertNear(full[index], path[index]);
        }
    }

    // Integration: drawing again gives the same curve; a head that moves at every step is drawn where it is, without allocating.
    [Theory]
    [InlineData(VisualEffectTrailMode.Band)]
    [InlineData(VisualEffectTrailMode.Line)]
    public void ASmoothedTrailInAnEffect_IsTheSameDrawnAgain_AndStepsAndDrawsAMovingHeadWithoutAllocating(VisualEffectTrailMode mode)
    {
        CutsceneDirector director = null;
        (EffectTrailComponent component, ParticleRendererComponent renderer, Fixture fixture) =
            DrawnArc(mode, new RibbonSmoothing(), played: value => director = value);
        var before = new List<Vector3>(DrawnPath(renderer, component.LastSubmittedSegmentCount));
        for (int frame = 0; frame < 5; frame++)
        {
            renderer.ClearSubmissions();
            component.Draw(0f);
        }

        Assert.Equal(before, DrawnPath(renderer, component.LastSubmittedSegmentCount));

        SkinnedMeshComponent actor = fixture.World.Entities.Select(entity => entity.RootComponent).OfType<SkinnedMeshComponent>().Single();
        long allocated = 0;
        for (int step = 0; step < 100; step++)
        {
            Vector3 place = OnArc(ArcStep * (6 + step));
            actor.LocalPosition = place;
            long start = AllocationWindow.Start();
            director.Step();
            renderer.ClearSubmissions();
            component.Draw(0f);
            // The first steps warm the code up.
            allocated += step < 40 ? 0 : GC.GetAllocatedBytesForCurrentThread() - start;

            ReadOnlySpan<VertexPositionColorTexture> head = renderer.ExplicitQuads.Get(0);
            // A band keeps the base in corner 0; the middle of a line is between corners 0 and 3.
            AssertNear(place, mode == VisualEffectTrailMode.Band ? head[0].Position : (head[0].Position + head[3].Position) * 0.5f);
        }

        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(VisualEffectTrailMode.Band)]
    [InlineData(VisualEffectTrailMode.Line)]
    public void ASmoothedTrail_DrawsWithoutAllocating(VisualEffectTrailMode mode)
    {
        var smoothing = new RibbonSmoothing();
        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(mode, smoothing);
        for (int draw = 0; draw < 4; draw++)
        {
            renderer.ClearSubmissions();
            component.Draw(0f);
        }

        long before = AllocationWindow.Start();
        for (int draw = 0; draw < 100; draw++)
        {
            renderer.ClearSubmissions();
            component.Draw(0f);
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(component.LastSubmittedSegmentCount >= 5);
        Assert.Equal(0, after - before);
    }

    // T-3: just off the place where it stopped, the head must not open a piece of ribbon to the side.
    [Theory]
    [InlineData(1e-4f)]
    [InlineData(1e-3f)]
    public void ASmoothedJitteredLine_JustOffItsStopPoint_ShowsNoPieceOfRibbonToTheSide(float distance)
    {
        (EffectTrailComponent component, ParticleRendererComponent renderer, _) = DrawnArc(VisualEffectTrailMode.Line,
            new RibbonSmoothing { MaxSegmentLength = 100f }, configure: trail => trail.Jitter = 0.2f);
        Vector3 stop = component.Head.Position;

        Vector3 Draw(Vector3 head, double time)
        {
            component.Follow(head, component.Head.Axis, time);
            component.LogicTime = time;
            renderer.ClearSubmissions();
            component.Draw(0f);
            ReadOnlySpan<VertexPositionColorTexture> corners = renderer.ExplicitQuads.Get(0);
            return (corners[0].Position + corners[3].Position) * 0.5f;
        }

        Draw(stop, component.Head.Time + 1.0 / Rate);
        // It then leaves along the line it came by.
        Vector3 along = Vector3.Normalize(stop - OnArc(ArcStep * 4));
        Vector3 drawnHead = Draw(stop + along * distance, component.Head.Time + 1.0 / Rate);
        AssertNear(stop + along * distance, drawnHead);

        ReadOnlySpan<VertexPositionColorTexture> first = renderer.ExplicitQuads.Get(0);
        Vector3 newer = (first[0].Position + first[3].Position) * 0.5f;
        Vector3 older = (first[1].Position + first[2].Position) * 0.5f;
        Assert.True(Vector3.Distance(newer, older) <= 2f * distance, $"{Vector3.Distance(newer, older)} m for a head {distance} m away");
        Assert.True(Vector3.Distance(stop, older) <= 2f * distance, $"{Vector3.Distance(stop, older)}");

        // Two points date the stop, its start and its end: they stay one place, whatever their jitter.
        ReadOnlySpan<VertexPositionColorTexture> rest = renderer.ExplicitQuads.Get(1);
        AssertNear((rest[0].Position + rest[3].Position) * 0.5f, (rest[1].Position + rest[2].Position) * 0.5f);
    }
}
