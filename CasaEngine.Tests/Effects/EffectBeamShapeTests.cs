using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The shape of a beam, without a world (ADR-0416).</summary>
public sealed class EffectBeamShapeTests
{
    private const float Tolerance = 1e-4f;
    private static readonly Vector3 Sky = new(1f, 10f, 2f);
    private static readonly Vector3 Ground = new(1f, 0f, 2f);

    private static VisualEffectBeamElement Beam() => new() { Segments = 8, Width = 0.2f, Jitter = 0.4f };

    private static EffectBeamPose Pose(double age = 0.0, float visible = 1f, uint seed = 7) => new(seed, Sky, Ground, Vector3.Up, age, visible);

    private static RibbonPoint[] Line(VisualEffectBeamElement beam, in EffectBeamPose pose, out EffectBeamLine line)
    {
        var points = new RibbonPoint[EffectBeamShape.GetMaxPoints(beam.Segments)];
        line = EffectBeamShape.BuildBeam(beam, in pose, points);
        return points[..line.Count];
    }

    private static RibbonPoint[] Line(VisualEffectBeamElement beam, in EffectBeamPose pose) => Line(beam, in pose, out _);

    private static RibbonPoint[] Branch(VisualEffectBeamElement beam, in EffectBeamPose pose, int branch, out float start, out EffectBeamLine line)
    {
        var points = new RibbonPoint[EffectBeamShape.GetMaxPoints(beam.Branches!.Segments)];
        line = EffectBeamShape.BuildBranch(beam, in pose, branch, Line(beam, in pose), points, out start);
        return points[..line.Count];
    }

    private static Vector3 At(ReadOnlySpan<RibbonPoint> points, float place)
    {
        int next = 1;
        while (next + 1 < points.Length && points[next].Age < place)
        {
            next++;
        }

        return Vector3.Lerp(points[next - 1].Position, points[next].Position, (place - points[next - 1].Age) / (points[next].Age - points[next - 1].Age));
    }

    private static float OffLine(in RibbonPoint point) => new Vector2(point.Position.X - Sky.X, point.Position.Z - Sky.Z).Length();

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = Tolerance)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, but was {actual}");

    [Fact]
    public void Points_CutTheLineInEqualPartsAndKeepTheEnds()
    {
        VisualEffectBeamElement beam = Beam();
        RibbonPoint[] points = Line(beam, Pose(), out EffectBeamLine line);

        Assert.Equal(9, points.Length);
        Assert.Equal((8, 0f, 10f), (line.Segments, line.Shift, line.Length));
        Assert.Equal(Sky, points[0].Position);
        AssertNear(Ground, points[^1].Position);
        for (int index = 0; index < points.Length; index++)
        {
            Assert.Equal(index / 8f, points[index].Age, 5);
            Assert.Equal(10f - 10f * index / 8f, points[index].Position.Y, 3);
            Assert.InRange(OffLine(in points[index]), 0f, beam.Jitter + Tolerance);
        }

        Assert.Contains(points, point => OffLine(in point) > 0.1f);
    }

    [Fact]
    public void WithoutJitter_TheLineIsStraight()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Jitter = 0f;
        Assert.All(Line(beam, Pose()), point => Assert.Equal(0f, OffLine(in point), 5));
    }

    [Fact]
    public void Shape_DependsOnTheSeedAndTheElementOnly()
    {
        VisualEffectBeamElement beam = Beam();
        Assert.Equal(Line(beam, Pose(age: 5.0)), Line(beam, Pose()));
        Assert.NotEqual(Line(beam, Pose(seed: 8)), Line(beam, Pose()));
        Assert.Equal(20, Enumerable.Range(0, 20).Select(index => EffectBeamShape.GetElementSeed(1u, index)).Distinct().Count());
        Assert.NotEqual(Line(beam, Pose(seed: EffectBeamShape.GetElementSeed(1u, 1))), Line(beam, Pose(seed: EffectBeamShape.GetElementSeed(2u, 0))));
    }

    [Fact]
    public void Interval_ChangesTheWholeShapeAtItsInstants()
    {
        VisualEffectBeamElement beam = Beam();
        beam.JitterIntervalSeconds = 0.1;
        RibbonPoint[] first = Line(beam, Pose(0.0));

        Assert.Equal(first, Line(beam, Pose(0.099)));
        RibbonPoint[] second = Line(beam, Pose(0.1));
        Assert.Equal(second, Line(beam, Pose(3 * (1.0 / 30.0))));
        Assert.Equal(second, Line(beam, Pose(0.199)));
        for (int index = 1; index < 8; index++)
        {
            Assert.NotEqual(first[index].Position, second[index].Position);
        }
    }

    [Fact]
    public void SmoothJitter_IsContinuousStaysInRangeAndNeverStopsAllAtOnce()
    {
        VisualEffectBeamElement beam = Beam();
        beam.JitterIntervalSeconds = 0.1;
        beam.JitterSmooth = true;
        RibbonPoint[] before = Line(beam, Pose(0.0));
        const int Steps = 2000;
        float moved = 0f;
        float slowest = float.MaxValue;
        for (int step = 1; step <= Steps; step++)
        {
            RibbonPoint[] now = Line(beam, Pose(step * 0.0005));
            float total = 0f;
            for (int index = 1; index < 8; index++)
            {
                float distance = Vector3.Distance(before[index].Position, now[index].Position);
                // The steepest part of 3t² - 2t³ is 1.5 per interval, over at most the diameter of the disc.
                Assert.InRange(distance, 0f, 2f * beam.Jitter * 1.5f * 0.005f + Tolerance);
                Assert.InRange(OffLine(in now[index]), 0f, beam.Jitter + Tolerance);
                total += distance;
            }

            slowest = MathF.Min(slowest, total);
            moved += total;
            before = now;
        }

        Assert.True(moved > 5f, $"the points moved by {moved} only");
        // With one phase for all, every point would slow down to nothing at the same instant, once per interval.
        Assert.True(slowest > 0.1f * moved / Steps, $"the points moved by {slowest} at the slowest step, {moved / Steps} on average");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Scroll_CarriesABendAlongTheBeamWithoutChangingIt(float speed)
    {
        VisualEffectBeamElement beam = Beam();
        beam.JitterScrollSpeed = speed;
        Vector3 bend = Line(beam, Pose())[4].Position;

        // A quarter of a second at one length per second: two segments of eight further.
        RibbonPoint[] moved = Line(beam, Pose(0.25));
        AssertNear(bend + new Vector3(0f, -2.5f * speed, 0f), moved[4 + Math.Sign(speed) * 2].Position, 1e-3f);

        // Between two places too, half a segment further: the bend is still a point of the line.
        RibbonPoint[] between = Line(beam, Pose(1.0 / 16.0), out EffectBeamLine line);
        Assert.Equal(0.5f, line.Shift, 4);
        Assert.Equal(10, between.Length);
        Assert.Contains(between, point => Vector3.Distance(point.Position, bend + new Vector3(0f, -0.625f * speed, 0f)) < 1e-3f);
        Assert.Equal(Sky, between[0].Position);
        AssertNear(Ground, between[^1].Position);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void Scroll_IsContinuousWhilePointsEnterAndLeave(int segments)
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = segments;
        beam.JitterScrollSpeed = 1f;
        RibbonPoint[] before = Line(beam, Pose());
        for (int step = 1; step <= 2000; step++)
        {
            RibbonPoint[] now = Line(beam, Pose(step * 0.0005));
            for (int place = 0; place <= 40; place++)
            {
                // The line moves by 5 mm per step; a bend can be as steep as twice the jitter over a segment.
                float limit = 0.0005f * segments * 4f * beam.Jitter + Tolerance;
                Assert.InRange(Vector3.Distance(At(before, place / 40f), At(now, place / 40f)), 0f, limit);
            }

            before = now;
        }
    }

    [Fact]
    public void OneSegment_BendsByHalfItsJitterAtMostWhenItScrolls()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = 1;
        Assert.Equal(2, Line(beam, Pose()).Length);
        beam.JitterScrollSpeed = 1f;
        float furthest = 0f;
        for (int step = 0; step < 4000; step++)
        {
            foreach (RibbonPoint point in Line(beam, Pose(step * 0.0125)))
            {
                furthest = MathF.Max(furthest, OffLine(in point));
            }
        }

        Assert.InRange(furthest, 0.1f, 0.5f * beam.Jitter + Tolerance);
    }

    [Fact]
    public void AfterAnHour_TheShapeIsStillExact()
    {
        VisualEffectBeamElement beam = Beam();
        beam.JitterIntervalSeconds = 0.15;
        beam.JitterSmooth = true;
        beam.JitterScrollSpeed = 1f;
        RibbonPoint[] points = Line(beam, Pose(3600.0));
        RibbonPoint[] next = Line(beam, Pose(3600.0005));
        for (int index = 1; index < 8; index++)
        {
            Assert.InRange(Vector3.Distance(At(points, index / 8f), At(next, index / 8f)), 0f, 0.03f);
        }

        AssertNear(Ground, points[^1].Position);
    }

    [Theory]
    [InlineData(0.5f, 5)]
    [InlineData(0.55f, 6)]
    [InlineData(0.05f, 2)]
    public void VisibleLength_CutsTheLineExactlyWithoutMovingWhatIsDrawn(float visible, int count)
    {
        VisualEffectBeamElement beam = Beam();
        beam.WidthOverLength = FloatCurve.FadeOut();
        RibbonPoint[] whole = Line(beam, Pose());
        RibbonPoint[] cut = Line(beam, Pose(visible: visible));

        Assert.Equal(count, cut.Length);
        for (int index = 0; index + 1 < count; index++)
        {
            Assert.Equal(whole[index], cut[index]);
        }

        Assert.Equal(visible, cut[^1].Age, 5);
        AssertNear(At(whole, visible), cut[^1].Position);
        Assert.Equal(0.2f * (1f - visible), cut[^1].Width, 5);
    }

    [Fact]
    public void NothingToDraw_GivesNoPoint()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Branches = new VisualEffectBeamBranches { Count = 1 };
        Assert.Empty(Line(beam, Pose(visible: 0f)));
        EffectBeamPose same = Pose() with { End = Sky };
        Assert.Empty(Line(beam, in same));
        Assert.Empty(Branch(beam, in same, 0, out _, out _));
    }

    [Theory]
    [InlineData(0f, -1f, 0f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(1e-4f, 1f, 0f)]
    [InlineData(1e-4f, -1f, 1e-4f)]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0.3f, 0.2f, -0.9f)]
    public void Axes_ExistForEveryDirection(float x, float y, float z)
    {
        foreach (Vector3 up in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            Vector3 direction = Vector3.Normalize(new Vector3(x, y, z));
            EffectBeamShape.GetAxes(direction, up, out Vector3 right, out Vector3 top);
            Assert.Equal(1f, right.Length(), 4);
            Assert.Equal(1f, top.Length(), 4);
            Assert.Equal(0f, Vector3.Dot(right, top), 3);
            Assert.Equal(0f, Vector3.Dot(right, direction), 3);
            Assert.Equal(0f, Vector3.Dot(top, direction), 3);
        }
    }

    [Fact]
    public void Axes_TurnWithABoltThatFallsFromTheSky()
    {
        EffectBeamShape.GetAxes(Vector3.Down, Vector3.Up, out Vector3 right, out Vector3 top);
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            (float sine, float cosine) = MathF.SinCos(MathHelper.ToRadians(degrees));
            Vector3 near = Vector3.Normalize(new Vector3(cosine * 0.01f, -1f, sine * 0.01f));
            EffectBeamShape.GetAxes(near, Vector3.Up, out Vector3 nearRight, out Vector3 nearTop);
            AssertNear(right, nearRight, 0.011f);
            AssertNear(top, nearTop, 0.011f);
        }
    }

    [Fact]
    public void Branches_LeaveFromTheDrawnLineWithinTheirLimitsAndTaper()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Branches = new VisualEffectBeamBranches { Count = 8 };
        for (uint seed = 0; seed < 50; seed++)
        {
            EffectBeamPose pose = Pose(seed: seed);
            RibbonPoint[] main = Line(beam, in pose);
            for (int branch = 0; branch < 8; branch++)
            {
                RibbonPoint[] points = Branch(beam, in pose, branch, out float start, out EffectBeamLine line);
                Assert.InRange(start, 1f / 8f, 7f / 8f);
                AssertNear(At(main, start), points[0].Position);
                Assert.InRange(line.Length, 2f - 1e-3f, 4f + 1e-3f);
                Vector3 direction = Vector3.Normalize(points[^1].Position - points[0].Position);
                Assert.InRange(MathHelper.ToDegrees(MathF.Acos(Math.Clamp(Vector3.Dot(direction, Vector3.Down), -1f, 1f))), 0f, 30.1f);
                Assert.Equal(7, points.Length);
                Assert.Equal(0.1f, points[0].Width, 5);
                Assert.Equal(0.05f, points[3].Width, 5);
                Assert.Equal(0f, points[^1].Width, 5);
                float relative = line.Length / 10f;
                for (int index = 0; index < points.Length; index++)
                {
                    float off = Vector3.Distance(points[index].Position, Vector3.Lerp(points[0].Position, points[^1].Position, points[index].Age));
                    Assert.InRange(off, 0f, beam.Jitter * relative + 1e-3f);
                }
            }
        }
    }

    [Fact]
    public void BranchStart_KeepsItsPlaceWhileTheShapeScrolls()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Branches = new VisualEffectBeamBranches { Count = 3 };
        beam.JitterScrollSpeed = 2f;
        for (int branch = 0; branch < 3; branch++)
        {
            Branch(beam, Pose(), branch, out float start, out _);
            for (int step = 1; step < 50; step++)
            {
                EffectBeamPose pose = Pose(step * 0.017);
                RibbonPoint[] points = Branch(beam, in pose, branch, out float now, out _);
                Assert.Equal(start, now);
                AssertNear(At(Line(beam, in pose), start), points[0].Position);
            }
        }
    }

    [Fact]
    public void SmoothBranches_GlideWithTheScroll()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Branches = new VisualEffectBeamBranches { Count = 3 };
        beam.JitterIntervalSeconds = 0.2;
        beam.JitterSmooth = true;
        beam.JitterScrollSpeed = 1f;
        for (int branch = 0; branch < 3; branch++)
        {
            RibbonPoint[] before = Branch(beam, Pose(), branch, out _, out _);
            for (int step = 1; step <= 1000; step++)
            {
                RibbonPoint[] now = Branch(beam, Pose(step * 0.001), branch, out _, out _);
                Assert.InRange(Vector3.Distance(before[0].Position, now[0].Position), 0f, 0.1f);
                Assert.InRange(Vector3.Distance(before[^1].Position, now[^1].Position), 0f, 0.15f);
                before = now;
            }
        }
    }

    [Fact]
    public void Branches_AppearAtTheirStartAndGrowUntilTheBeamIsWhole()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = 64;
        beam.Branches = new VisualEffectBeamBranches { Count = 8 };
        bool late = false;
        for (uint seed = 0; seed < 40; seed++)
        {
            for (int branch = 0; branch < 8; branch++)
            {
                Branch(beam, Pose(seed: seed), branch, out float start, out EffectBeamLine whole);
                float length = whole.Length / 10f;
                late |= start > 0.9f;
                Assert.Empty(Branch(beam, Pose(visible: start, seed: seed), branch, out _, out _));

                float half = start + 0.5f * MathF.Min(length, 1f - start);
                Assert.Equal(0.5f, Branch(beam, Pose(visible: half, seed: seed), branch, out _, out _)[^1].Age, 3);
                Assert.Equal(1f, Branch(beam, Pose(seed: seed), branch, out _, out _)[^1].Age);
            }
        }

        Assert.True(late, "no branch started past 0.9");
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(10f)]
    public void EveryDrawnVertex_IsInTheBoxOfTheBeam(float length)
    {
        var beam = new VisualEffectBeamElement
        {
            Segments = 6,
            Width = 0.3f,
            WidthOverLength = FloatCurve.Constant(1.5f),
            Jitter = 0.4f,
            JitterIntervalSeconds = 0.1,
            JitterSmooth = true,
            JitterScrollSpeed = 3f,
            Branches = new VisualEffectBeamBranches { Count = 8, LengthMin = 0.5f, LengthMax = 1f, AngleDegrees = 90f, Segments = 3, WidthScale = 1f },
        };
        AssertDrawnInItsBox(beam, length);
    }

    // Each beam has one cause of width and hardly anything else, so the box has no spare room to hide it: the widest key of the
    // curve, then the jitter of a branch on top of the one of the beam it leaves from.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBox_CountsTheWidestKey_AndTheJitterOfTheBranches(bool wide)
    {
        VisualEffectBeamElement beam = wide
            ? new VisualEffectBeamElement { Segments = 8, Width = 1f, WidthOverLength = FloatCurve.Constant(3f) }
            : new VisualEffectBeamElement
            {
                Segments = 8, Width = 0.001f, Jitter = 1f,
                Branches = new VisualEffectBeamBranches { Count = 8, LengthMin = 1f, LengthMax = 1f, AngleDegrees = 0f, Segments = 8 },
            };
        AssertDrawnInItsBox(beam, wide ? 10f : 0.01f);
    }

    private static void AssertDrawnInItsBox(VisualEffectBeamElement beam, float length)
    {
        Vector3 end = Sky + Vector3.Normalize(new Vector3(1f, -2f, 0.5f)) * length;
        Vector3 margin = new(EffectBeamShape.GetMargin(beam, length) + 1e-3f);
        var box = new BoundingBox(Vector3.Min(Sky, end) - margin, Vector3.Max(Sky, end) + margin);
        var view = ParticleView.At(new Vector3(0f, 3f, 20f));
        for (int step = 0; step < 500; step++)
        {
            var pose = new EffectBeamPose((uint)step, Sky, end, Vector3.Up, step * 0.013, 1f);
            RibbonPoint[] main = Line(beam, in pose, out EffectBeamLine line);
            AssertInside(main, in line);
            for (int branch = 0; branch < (beam.Branches?.Count ?? 0); branch++)
            {
                AssertInside(Branch(beam, in pose, branch, out _, out EffectBeamLine branchLine), in branchLine);
            }
        }

        void AssertInside(RibbonPoint[] points, in EffectBeamLine line)
        {
            var vertices = new VertexPositionColorTexture[(points.Length - 1) * 4];
            RibbonGeometry.Orient(points, in view, null);
            EffectBeamShape.WriteQuads(beam, in line, points, Vector2.Zero, vertices);
            Assert.All(vertices, vertex => Assert.Equal(ContainmentType.Contains, box.Contains(vertex.Position)));
        }
    }

    [Fact]
    public void MaxQuads_CoversTheScrolledShape()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = 64;
        beam.Branches = new VisualEffectBeamBranches { Count = 8, Segments = 64 };
        beam.JitterScrollSpeed = 0.01f;
        Assert.Equal(585, EffectBeamShape.GetMaxQuads(beam));
        EffectBeamPose pose = Pose(0.5);
        int quads = Line(beam, in pose).Length - 1;
        for (int branch = 0; branch < 8; branch++)
        {
            quads += Branch(beam, in pose, branch, out _, out _).Length - 1;
        }

        Assert.Equal(585, quads);
    }

    [Fact]
    public void Texture_IsStretchedOnceAndUncoveredWithTheBeam()
    {
        VisualEffectBeamElement beam = Beam();
        Assert.Equal([0f, 0.125f, 0.25f, 0.3f], Coordinates(beam, Pose(visible: 0.3f)), new FloatComparer());
    }

    [Fact]
    public void Texture_RepeatedPerSegment_TravelsWithItsSegment()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = 2;
        beam.TextureMode = VisualEffectBeamTextureMode.RepeatPerSegment;
        Assert.Equal([(0f, 1f), (0f, 1f)], Sides(beam, Pose()));
        beam.JitterScrollSpeed = 1f;
        Assert.Equal([(0.75f, 1f), (0f, 1f), (0f, 0.75f)], Sides(beam, Pose(0.125)));
    }

    [Fact]
    public void Texture_Tiled_FollowsTheLengthInMetres()
    {
        VisualEffectBeamElement beam = Beam();
        beam.Segments = 1;
        beam.TextureMode = VisualEffectBeamTextureMode.Tile;
        beam.TextureTileLength = 2.5f;
        Assert.Equal([(0f, 4f)], Sides(beam, Pose()));
        Assert.Equal([(0f, 2f)], Sides(beam, Pose(visible: 0.5f)));
    }

    [Fact]
    public void Quads_ShareTheirCornersAndTakeTheOffset()
    {
        VisualEffectBeamElement beam = Beam();
        RibbonPoint[] points = Line(beam, Pose(), out EffectBeamLine line);
        RibbonGeometry.Orient(points, ParticleView.At(new Vector3(0f, 5f, 20f)), null);
        var vertices = new VertexPositionColorTexture[(points.Length - 1) * 4];
        EffectBeamShape.WriteQuads(beam, in line, points, new Vector2(0.25f, 0.5f), vertices);

        Assert.Equal(new Vector2(0.25f, 0.5f), vertices[0].TextureCoordinate);
        Assert.Equal(new Vector2(0.375f, 1.5f), vertices[2].TextureCoordinate);
        for (int quad = 1; quad < points.Length - 1; quad++)
        {
            Assert.Equal(vertices[quad * 4 - 3].Position, vertices[quad * 4].Position);
            Assert.Equal(vertices[quad * 4 - 2].Position, vertices[quad * 4 + 3].Position);
        }

        Assert.Equal(0.2f, Vector3.Distance(vertices[0].Position, vertices[3].Position), 4);
    }

    private static (float From, float To)[] Sides(VisualEffectBeamElement beam, EffectBeamPose pose)
    {
        RibbonPoint[] points = Line(beam, in pose, out EffectBeamLine line);
        var sides = new (float, float)[points.Length - 1];
        for (int index = 0; index < sides.Length; index++)
        {
            EffectBeamShape.GetTextureCoordinates(beam, in line, points[index].Age, points[index + 1].Age, out float from, out float to);
            sides[index] = (MathF.Round(from, 4), MathF.Round(to, 4));
        }

        return sides;
    }

    private static float[] Coordinates(VisualEffectBeamElement beam, EffectBeamPose pose)
    {
        (float From, float To)[] sides = Sides(beam, pose);
        return [sides[0].From, .. sides.Select(side => side.To)];
    }

    private sealed class FloatComparer : IEqualityComparer<float>
    {
        public bool Equals(float left, float right) => MathF.Abs(left - right) <= 1e-4f;

        public int GetHashCode(float value) => 0;
    }
}
