using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

/// <summary>The curve through the samples of a ribbon, without state (ADR-0418).</summary>
public sealed class RibbonSmoothingTests(ITestOutputHelper output)
{
    private static readonly RibbonSmoothing Fine = new() { MaxSegmentLength = 0.01f, MaxSubdivisions = 8 };

    /// <summary>Samples of ages 0 to 0.9, so that nothing is cut.</summary>
    private static RibbonPoint[] Samples(params Vector3[] positions)
        => positions.Select((position, index) => new RibbonPoint
        {
            Position = position, Width = 1f + index, Age = 0.9f * index / (positions.Length - 1), Color = new Color(index * 20, 0, 0),
        }).ToArray();

    private static RibbonPoint[] Smooth(RibbonPoint[] samples, RibbonSmoothing smoothing)
    {
        var curve = new RibbonPoint[(samples.Length - 1) * smoothing.MaxSubdivisions + 1];
        curve = curve[..RibbonGeometry.Smooth(samples, smoothing, curve)];
        Assert.All(curve, point => Assert.True(float.IsFinite(point.Position.LengthSquared()) && float.IsFinite(point.Width) && float.IsFinite(point.Age)));
        return curve;
    }

    private static Vector3 OnCircle(float degrees)
        => new(MathF.Cos(MathHelper.ToRadians(degrees)), MathF.Sin(MathHelper.ToRadians(degrees)), 0f);

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-5f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void AnArcOfSixSamples_StaysCloseToItsCircle_AndPassesThroughEachSample()
    {
        RibbonPoint[] samples = Samples(Enumerable.Range(0, 7).Select(index => OnCircle(30f * index)).ToArray());

        RibbonPoint[] curve = Smooth(samples, Fine);

        Assert.Equal(6 * 8 + 1, curve.Length);
        float[] errors = new float[6];
        for (int index = 0; index < curve.Length; index++)
        {
            int segment = Math.Min(index / 8, 5);
            errors[segment] = MathF.Max(errors[segment], MathF.Abs(curve[index].Position.Length() - 1f));
            if (index % 8 == 0)
            {
                Assert.Equal(samples[index / 8].Position, curve[index].Position);
                Assert.Equal(samples[index / 8].Width, curve[index].Width, 1e-5f);
                Assert.Equal(samples[index / 8].Age, curve[index].Age, 1e-5f);
                Assert.Equal(samples[index / 8].Color, curve[index].Color);
            }
        }

        output.WriteLine($"distance to the circle of 1 m: ends {errors[0] * 1000f:0.0} and {errors[5] * 1000f:0.0} mm, inside {errors[1..5].Max() * 1000f:0.0} mm, straight segments {(1f - MathF.Cos(MathHelper.ToRadians(15f))) * 1000f:0.0} mm");
        Assert.True(MathF.Max(errors[0], errors[5]) < 0.025f);
        Assert.True(errors[1..5].Max() < 0.01f);
    }

    [Fact]
    public void ALiveHead_LeavingItsLastSample_KeepsTheCurveCloseToTheCircle()
    {
        float worst = 0f;
        for (float degrees = 0.1f; degrees <= 30f; degrees += 0.1f)
        {
            RibbonPoint[] curve = Smooth(Samples(OnCircle(90f + degrees), OnCircle(90f), OnCircle(60f), OnCircle(30f), OnCircle(0f)), Fine);
            worst = MathF.Max(worst, curve.Max(point => MathF.Abs(point.Position.Length() - 1f)));
        }

        output.WriteLine($"worst distance to the circle while the head moves: {worst * 1000f:0.0} mm");
        Assert.True(worst < 0.025f);
    }

    [Fact]
    public void ASegment_IsCutByItsLength_UpToTheLargestNumberOfPieces()
    {
        var smoothing = new RibbonSmoothing { MaxSegmentLength = 0.05f, MaxSubdivisions = 4 };

        RibbonPoint[] curve = Smooth(Samples(Vector3.Zero, new Vector3(0.12f, 0f, 0f), new Vector3(0.16f, 0f, 0f), new Vector3(9f, 0f, 0f)), smoothing);

        Assert.Equal(1 + 3 + 1 + 4, curve.Length);
        Assert.All(curve, point => Assert.Equal(0f, point.Position.Y));
        Assert.Equal(curve.OrderBy(point => point.Position.X).Select(point => point.Position), curve.Select(point => point.Position));
        Assert.Equal(new[] { 0f, 1f / 3f, 2f / 3f, 1f, 1f, 0.25f, 0.5f, 0.75f, 1f }, curve.Select(point => point.Part));
    }

    [Fact]
    public void TheCurve_MakesNoLoop_AndStaysWithinHalfASegment_WhateverTheSpacing()
    {
        var random = new Random(3);
        for (int draw = 0; draw < 2000; draw++)
        {
            var positions = new Vector3[4];
            for (int index = 1; index < 4; index++)
            {
                double angle = random.NextDouble() * Math.Tau;
                float length = MathF.Pow(10f, (float)(random.NextDouble() * 3.0 - 2.0));
                positions[index] = positions[index - 1] + new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0f) * length;
            }

            RibbonPoint[] curve = Smooth(Samples(positions), new RibbonSmoothing { MaxSegmentLength = 1e-5f, MaxSubdivisions = 16 });

            Vector3[] middle = curve[16..33].Select(point => point.Position).ToArray();
            float half = Vector3.Distance(positions[1], positions[2]) * 0.5f;
            foreach (Vector3 point in middle)
            {
                Assert.True(DistanceToSegment(point, positions[1], positions[2]) <= half * 1.0001f);
            }
            for (int first = 0; first + 1 < middle.Length; first++)
            {
                for (int second = first + 2; second + 1 < middle.Length; second++)
                {
                    Assert.False(Cross(middle[first], middle[first + 1], middle[second], middle[second + 1]), $"loop at draw {draw}");
                }
            }
        }

        static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            float place = Math.Clamp(Vector3.Dot(point - start, end - start) / (end - start).LengthSquared(), 0f, 1f);
            return Vector3.Distance(point, Vector3.Lerp(start, end, place));
        }

        static bool Cross(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            => Turn(a, b, c) * Turn(a, b, d) < 0.0 && Turn(c, d, a) * Turn(c, d, b) < 0.0;

        static double Turn(Vector3 a, Vector3 b, Vector3 c)
            => ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);
    }

    [Fact]
    public void TwoSamples_OrSamplesInOnePlace_StayStraight()
    {
        RibbonPoint[] two = Smooth(Samples(Vector3.Zero, Vector3.UnitX), Fine);
        Assert.Equal(9, two.Length);
        Assert.All(two, point => Near(new Vector3(point.Position.X, 0f, 0f), point.Position));
        Near(new Vector3(0.5f, 0f, 0f), two[4].Position);

        RibbonPoint[] stopped = Smooth(Samples(Vector3.UnitX, Vector3.Zero, Vector3.Zero, -Vector3.UnitX), Fine);
        Assert.Equal(1 + 8 + 1 + 8, stopped.Length);
        Assert.All(stopped, point => Near(new Vector3(point.Position.X, 0f, 0f), point.Position));

        Assert.All(Smooth(Samples(Vector3.One, Vector3.One, Vector3.One), Fine), point => Assert.Equal(Vector3.One, point.Position));
    }

    [Fact]
    public void ThePartPastTheLifetime_IsCutOnTheCurve_WithoutMovingTheRest()
    {
        RibbonPoint[] samples = Samples(OnCircle(0f), OnCircle(30f), OnCircle(60f), OnCircle(90f));
        RibbonPoint[] whole = Smooth(samples, Fine);
        (samples[0].Age, samples[1].Age, samples[2].Age, samples[3].Age) = (0.25f, 0.5f, 1.5f, 2.5f);

        RibbonPoint[] cut = Smooth(samples, Fine);

        // The age reaches 1 in the middle of the second segment.
        Assert.Equal(1 + 8 + 4, cut.Length);
        for (int index = 0; index < cut.Length; index++)
        {
            Near(whole[index].Position, cut[index].Position);
        }
        Assert.Equal(1f, cut[^1].Age, 1e-5f);
        Assert.Equal(0.5f, cut[^1].Part);
        // The width and the colour of the sample past the end are those of the end.
        Assert.Equal(samples[2].Width, cut[^1].Width, 1e-5f);
        Assert.Equal(samples[2].Color, cut[^1].Color);
    }

    [Fact]
    public void ARepeatedTexture_RunsOncePerSample_NotPerPiece()
    {
        var smoothing = new RibbonSmoothing { MaxSegmentLength = 0.5f, MaxSubdivisions = 2 };
        RibbonPoint[] samples = Samples(Vector3.Zero, Vector3.UnitX, Vector3.UnitX * 2f);
        (samples[1].Age, samples[2].Age) = (0.6f, 1.4f);
        RibbonPoint[] curve = Smooth(samples, smoothing);

        Assert.Equal(new[] { 0f, 0.5f, 0.5f, 1f, 0f, 0.5f }, Edges(true), Close);
        Assert.Equal(new[] { 0f, 0.3f, 0.3f, 0.6f, 0.6f, 1f }, Edges(false), Close);

        bool Close(float expected, float actual) => MathF.Abs(expected - actual) < 1e-5f;

        // The texture coordinate of the newer edge then of the older edge of each quad.
        IEnumerable<float> Edges(bool repeat)
        {
            var vertices = new VertexPositionColorTexture[(curve.Length - 1) * 4];
            RibbonGeometry.WriteCurveQuads(curve, repeat, vertices);
            return Enumerable.Range(0, curve.Length - 1).SelectMany(quad => new[] { vertices[quad * 4].TextureCoordinate.X, vertices[quad * 4 + 1].TextureCoordinate.X });
        }
    }
}
