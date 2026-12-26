using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The shape of a ribbon, without state (ADR-0409).</summary>
public sealed class RibbonGeometryTests
{
    private static readonly ParticleView Front = ParticleView.At(new Vector3(0f, 0f, 100f));

    private static RibbonPoint[] Points(params Vector3[] positions)
        => positions.Select((position, index) => new RibbonPoint
        {
            Position = position, Width = 0.5f, Age = index / (float)(positions.Length - 1), Color = new Color(255 - index, 0, index),
        }).ToArray();

    private static VertexPositionColorTexture[] Quads(RibbonPoint[] points, in ParticleView view, Vector3? axis = null, bool repeat = false, float part = 1f)
    {
        RibbonGeometry.Orient(points, in view, axis);
        var vertices = new VertexPositionColorTexture[(points.Length - 1) * 4];
        RibbonGeometry.WriteQuads(points, repeat, part, vertices);
        Assert.All(vertices, vertex => Assert.True(float.IsFinite(vertex.Position.LengthSquared())));
        return vertices;
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void AStraightRibbon_HasItsWidthAcrossTheLineAndTheSight_AndSharedCorners()
    {
        RibbonPoint[] points = Points(new Vector3(2, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 0));
        points[1].Width = 0.2f;

        VertexPositionColorTexture[] quads = Quads(points, new ParticleView(new Vector3(0, 0, 100), Quaternion.Identity, true));

        Near(new Vector3(2, 0.25f, 0), quads[0].Position);
        Near(new Vector3(1, 0.1f, 0), quads[1].Position);
        Near(new Vector3(1, -0.1f, 0), quads[2].Position);
        Near(new Vector3(2, -0.25f, 0), quads[3].Position);
        // The older edge of a segment is the newer edge of the next one.
        Assert.Equal(quads[1], quads[4]);
        Assert.Equal(quads[2], quads[7]);
        Assert.Equal(new[] { 0f, 0.5f, 0.5f, 0f, 0.5f, 1f, 1f, 0.5f }, quads.Select(vertex => vertex.TextureCoordinate.X));
        Assert.Equal(new[] { 0f, 0f, 1f, 1f }, quads.Take(4).Select(vertex => vertex.TextureCoordinate.Y));
        Assert.Equal(points[2].Color, quads[5].Color);
    }

    [Fact]
    public void ATextureRepeated_RunsOncePerSegment_AndIsCutWithTheTail()
    {
        VertexPositionColorTexture[] quads = Quads(Points(Vector3.UnitX, Vector3.Zero, -Vector3.UnitX), Front, repeat: true, part: 0.25f);
        Assert.Equal(new[] { 0f, 1f, 1f, 0f, 0f, 0.25f, 0.25f, 0f }, quads.Select(vertex => vertex.TextureCoordinate.X));
    }

    [Fact]
    public void InATurn_TheSideIsBetweenThoseOfTheTwoSegments_AndDoesNotJumpToTheOtherSide()
    {
        RibbonPoint[] points = Points(new Vector3(1, 1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 0));
        Quads(points, new ParticleView(new Vector3(0, 0, 100), Quaternion.Identity, true));
        Near(Vector3.UnitX, points[0].Side);
        Near(Vector3.Normalize(new Vector3(1, -1, 0)), points[1].Side);
        Near(-Vector3.UnitY, points[2].Side);
    }

    [Theory]
    [InlineData(0f, 0f, 10f)]
    [InlineData(10f, 0f, 0f)]
    [InlineData(1f, 10f, 1f)]
    public void AGivenAxis_IsTheSideFromAnyCamera(float x, float y, float z)
    {
        RibbonPoint[] points = Points(new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(-1, 0, 0));
        points[2].Width = 0f;
        VertexPositionColorTexture[] quads = Quads(points, ParticleView.At(new Vector3(x, y, z)), Vector3.UnitY);
        Near(new Vector3(1, -0.25f, 0), quads[0].Position);
        Near(new Vector3(1, 0.25f, 0), quads[3].Position);
        Near(new Vector3(-1, 0, 0), quads[5].Position);
        Near(new Vector3(-1, 0, 0), quads[6].Position);
    }

    [Fact]
    public void PointsWithoutASide_TakeTheOneOfTheirNeighbour()
    {
        // The two first points are at the same place, and the line then comes straight from the eye.
        var view = new ParticleView(new Vector3(0, 0, 100), Quaternion.Identity, true);
        RibbonPoint[] points = Points(new Vector3(0, 0, 4), new Vector3(0, 0, 4), new Vector3(0, 0, 2), new Vector3(0, 0, 0), new Vector3(0, -2, 0), new Vector3(0, -2, 0));
        Quads(points, in view);
        // The line of the last points goes from (0, -2) up: its side is +X.
        Assert.All(points, point => Near(Vector3.UnitX, point.Side));

        // No point has a side: the right of the view.
        RibbonPoint[] endOn = Points(new Vector3(0, 0, 4), new Vector3(0, 0, 2));
        Quads(endOn, in view);
        Assert.All(endOn, point => Near(Vector3.UnitX, point.Side));
        RibbonPoint[] still = Points(Vector3.One, Vector3.One, Vector3.One);
        Quads(still, new ParticleView(Vector3.One, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2), false));
        Assert.All(still, point => Near(-Vector3.UnitZ, point.Side));
    }

    [Fact]
    public void TheOffset_MovesAPointAlongItsSide_WithoutTurningItsNeighbours()
    {
        RibbonPoint[] points = Points(new Vector3(2, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 0));
        points[1].Offset = 0.5f;
        Quads(points, new ParticleView(new Vector3(0, 0, 100), Quaternion.Identity, true));
        Near(new Vector3(2, 0, 0), points[0].Position);
        Near(new Vector3(1, -0.5f, 0), points[1].Position);
        Near(-Vector3.UnitY, points[0].Side);
        Near(-Vector3.UnitY, points[2].Side);
    }

    [Fact]
    public void TheJitter_IsAFunctionOfItsNumbers_SpreadFromMinusOneToOne()
    {
        var values = new HashSet<float>();
        double sum = 0;
        for (int point = 0; point < 1000; point++)
        {
            for (int draw = 0; draw < 4; draw++)
            {
                float value = RibbonGeometry.GetJitter(7u, point, draw);
                Assert.Equal(value, RibbonGeometry.GetJitter(7u, point, draw));
                Assert.InRange(value, -1f, 1f);
                values.Add(value);
                sum += value;
            }
        }

        Assert.True(values.Count > 3950, $"{values.Count} different values");
        Assert.InRange(sum / 4000, -0.05, 0.05);
        Assert.Contains(values, value => value < -0.95f);
        Assert.Contains(values, value => value > 0.95f);
        Assert.NotEqual(RibbonGeometry.GetJitter(7u, 3, 0), RibbonGeometry.GetJitter(8u, 3, 0));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    public void TheDraw_ChangesAtTheStepThatReachesTheInterval(int cadence)
    {
        // An interval of three fifteenths of a second.
        int stepsPerDraw = cadence / 5;
        for (int step = 0; step < 10 * stepsPerDraw; step++)
        {
            Assert.Equal(step / stepsPerDraw, RibbonGeometry.GetJitterDraw(step / (double)cadence, 0.2));
            Assert.Equal(0, RibbonGeometry.GetJitterDraw(step / (double)cadence, 0.0));
        }
    }
}
